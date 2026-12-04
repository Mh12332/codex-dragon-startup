using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

sealed class VideoIntro : Window
{
    const double EarliestExit = 3.0;
    const double MaxWaitForWorkspace = 12.0;
    const double ExitDuration = 1.2;
    static readonly Point IrisInArtwork = new Point(.748, .399);
    readonly IntPtr owner;
    readonly Uri video;
    readonly MediaElement player;
    readonly Image restingFrame;
    readonly Grid viewport = new Grid { ClipToBounds = true };
    readonly Canvas artwork = new Canvas { IsHitTestVisible = false };
    readonly MatrixTransform camera = new MatrixTransform();
    readonly IntroOptics optics = new IntroOptics();
    readonly Stopwatch loading = new Stopwatch();
    readonly Stopwatch playing = new Stopwatch();
    readonly DispatcherTimer monitor = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(65) };
    IntroReadiness readiness;
    IntPtr overlay;
    Rect artworkBounds = Rect.Empty;
    TimeSpan lastRendering = TimeSpan.MinValue;
    double exitStarted = -1;
    byte opacity;
    public bool IsClosed { get; private set; }
    public bool IsPlaying { get; private set; }

    public VideoIntro(string path, string stillPath, IntPtr owner)
    {
        if (!File.Exists(path)) throw new FileNotFoundException("找不到 60 FPS 片头", path);
        if (!File.Exists(stillPath)) throw new FileNotFoundException("找不到片头的紫瞳画面", stillPath);
        video = new Uri(path);
        this.owner = owner;
        Title = "Codex 龙娘片头";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        ShowActivated = false;
        Background = Brushes.Black;
        player = new MediaElement {
            LoadedBehavior = MediaState.Manual, UnloadedBehavior = MediaState.Close,
            Stretch = Stretch.UniformToFill, IsMuted = true, IsHitTestVisible = false
        };
        var still = new BitmapImage();
        still.BeginInit();
        still.UriSource = new Uri(stillPath);
        still.CacheOption = BitmapCacheOption.OnLoad;
        still.EndInit();
        still.Freeze();
        restingFrame = new Image { Source = still, Stretch = Stretch.UniformToFill, Visibility = Visibility.Hidden };
        RenderOptions.SetBitmapScalingMode(restingFrame, BitmapScalingMode.Linear);
        optics.RefractionImage = still;
        RenderOptions.SetBitmapScalingMode(optics, BitmapScalingMode.Linear);
        artwork.RenderTransform = camera;
        artwork.Children.Add(player);
        artwork.Children.Add(restingFrame);
        viewport.Children.Add(artwork);
        viewport.Children.Add(optics);
        viewport.SizeChanged += delegate { FitArtwork(); };
        Content = viewport;
        player.MediaOpened += delegate
        {
            playing.Start();
            SetOpacity(255);
            IsPlaying = true;
        };
        player.MediaEnded += delegate
        {
            restingFrame.Visibility = Visibility.Visible;
            player.Visibility = Visibility.Hidden;
            player.Close();
        };
        player.MediaFailed += delegate { Close(); };
        monitor.Tick += delegate
        {
            if (!NativeWindowApi.IsWindowVisible(owner) || NativeWindowApi.IsIconic(owner) ||
                NativeWindowApi.GetForegroundWindow() != owner || (!IsPlaying && loading.ElapsedMilliseconds > 6000))
                Close();
            else Position();
        };
        SourceInitialized += delegate
        {
            overlay = new WindowInteropHelper(this).Handle;
            int style = GetWindowLong(overlay, -20);
            SetWindowLong(overlay, -20, style | 0x080800A0); // no activation, layered, toolwindow, click-through
            SetLayeredWindowAttributes(overlay, 0, 0, 2);
            Position();
        };
        Closed += delegate
        {
            IsClosed = true;
            IsPlaying = false;
            monitor.Stop();
            CompositionTarget.Rendering -= Render;
            if (readiness != null) readiness.Dispose();
            player.Close();
        };
    }

    public void Open()
    {
        new WindowInteropHelper(this).Owner = owner;
        Show();
        if (IsClosed) return;
        positioned = System.Drawing.Rectangle.Empty;
        Position();
        loading.Start();
        monitor.Start();
        readiness = new IntroReadiness(owner);
        CompositionTarget.Rendering += Render;
        player.Source = video;
        player.Play();
    }

    void FitArtwork()
    {
        double w = viewport.ActualWidth, h = viewport.ActualHeight;
        if (w <= 0 || h <= 0) return;
        artworkBounds = CoverViewport(new Size(w, h));
        foreach (FrameworkElement layer in artwork.Children)
        {
            layer.Width = artworkBounds.Width;
            layer.Height = artworkBounds.Height;
            Canvas.SetLeft(layer, artworkBounds.X);
            Canvas.SetTop(layer, artworkBounds.Y);
        }
    }

    internal static Rect CoverViewport(Size viewportSize)
    {
        double w = viewportSize.Width, h = viewportSize.Height;
        double width = Math.Max(w, h * 16 / 9), height = width * 9 / 16;
        // Reframe tall windows around the visible eye, even when a centered crop would hide it.
        double x = Math.Max(w - width, Math.Min(0, w * .72 - width * IrisInArtwork.X));
        return new Rect(x, (h - height) / 2, width, height);
    }

    void Render(object sender, EventArgs args)
    {
        var stamp = ((RenderingEventArgs)args).RenderingTime;
        if (!IsPlaying || artworkBounds.IsEmpty || stamp == lastRendering) return;
        lastRendering = stamp;
        double elapsed = playing.Elapsed.TotalSeconds;
        if (exitStarted < 0 && elapsed >= EarliestExit && (readiness.IsReady || elapsed >= MaxWaitForWorkspace))
            exitStarted = elapsed;
        double progress = exitStarted < 0 ? 0 : Math.Min(1, (elapsed - exitStarted) / ExitDuration);
        if (progress >= 1)
        {
            SetOpacity(0);
            Close();
            return;
        }

        Point iris;
        var transform = LensAt(artworkBounds, viewport.RenderSize, progress, out iris);
        if (progress > 0)
        {
            camera.Matrix = transform;
            SetOpacity((byte)Math.Round(255 * (1 - IntroOptics.Ease((progress - .26) / .74))));
        }
        optics.DrawFrame(elapsed, progress, iris, artworkBounds, transform);
    }

    internal static Matrix LensAt(Rect artwork, Size viewportSize, double progress, out Point iris)
    {
        var origin = new Point(artwork.X + artwork.Width * IrisInArtwork.X, artwork.Y + artwork.Height * IrisInArtwork.Y);
        double push = IntroOptics.Ease(progress);
        double zoom = 1 + 2.35 * Math.Pow(push, 1.15);
        var movement = new Vector((viewportSize.Width * .53 - origin.X) * push,
            (viewportSize.Height * .46 - origin.Y - Math.Sin(Math.PI * progress) * viewportSize.Height * .016) * push);
        var transform = Matrix.Identity;
        transform.ScaleAt(zoom, zoom, origin.X, origin.Y);
        transform.RotateAt(-4.6 * push, origin.X, origin.Y);
        transform.Translate(movement.X, movement.Y);
        iris = origin + movement;
        return transform;
    }

    void SetOpacity(byte value)
    {
        if (value == opacity) return;
        if (SetLayeredWindowAttributes(overlay, 0, value, 2)) opacity = value;
    }

    System.Drawing.Rectangle positioned;
    void Position()
    {
        var bounds = NativeWindowApi.Frame(owner);
        if (bounds == positioned || bounds.Width <= 0 || bounds.Height <= 0) return;
        if (SetWindowPos(new WindowInteropHelper(this).Handle, IntPtr.Zero,
            bounds.X, bounds.Y, bounds.Width, bounds.Height, 0x0014)) positioned = bounds;
    }

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] static extern int GetWindowLong(IntPtr hwnd, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongW")] static extern int SetWindowLong(IntPtr hwnd, int index, int value);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int width, int height, uint flags);
    [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr hwnd, uint key, byte alpha, uint flags);
}
