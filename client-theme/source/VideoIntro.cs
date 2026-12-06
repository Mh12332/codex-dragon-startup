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
    internal const double ExitDuration = 1.2;
    static readonly Point IrisInArtwork = new Point(.748, .399);
    readonly IntPtr owner;
    readonly Uri video;
    readonly MediaElement player;
    readonly Image restingFrame;
    readonly Grid viewport = new Grid { ClipToBounds = true };
    readonly Canvas artwork = new Canvas { IsHitTestVisible = false };
    readonly MatrixTransform camera = new MatrixTransform();
    readonly IntroOptics optics = new IntroOptics();
    IntroAudio audio;
    readonly Stopwatch loading = new Stopwatch();
    readonly Stopwatch playing = new Stopwatch();
    readonly DispatcherTimer monitor = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(65) };
    IntroReadiness readiness;
    IntPtr overlay;
    Rect artworkBounds = Rect.Empty;
    TimeSpan lastRendering = TimeSpan.MinValue;
    double exitStarted = -1;
    double exitTime, previousRender, lostFocusAt = -1;
    bool holdingPortrait;
    Vector exitDrift, exitDriftVelocity;
    byte opacity;
    public bool IsClosed { get; private set; }
    public bool IsPlaying { get; private set; }

    public VideoIntro(string path, string portraitPath, string stillPath, IntPtr owner, bool soundEnabled)
    {
        if (!File.Exists(path)) throw new FileNotFoundException("找不到 60 FPS 片头", path);
        if (!File.Exists(stillPath)) throw new FileNotFoundException("找不到片头的紫瞳画面", stillPath);
        video = new Uri(path);
        this.owner = owner;
        if (soundEnabled)
            audio = new IntroAudio(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets"));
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
        var still = LoadFrame(stillPath);
        restingFrame = new Image { Source = LoadFrame(portraitPath), Stretch = Stretch.UniformToFill };
        RenderOptions.SetBitmapScalingMode(restingFrame, BitmapScalingMode.Linear);
        optics.RefractionImage = still;
        RenderOptions.SetBitmapScalingMode(optics, BitmapScalingMode.Linear);
        artwork.RenderTransform = camera;
        artwork.Children.Add(restingFrame);
        artwork.Children.Add(player);
        viewport.Children.Add(artwork);
        viewport.Children.Add(optics);
        viewport.SizeChanged += delegate { FitArtwork(); };
        Content = viewport;
        player.MediaOpened += delegate
        {
            playing.Start();
            if (audio != null) audio.Start();
            SetOpacity(255);
            IsPlaying = true;
        };
        player.MediaEnded += delegate { HoldPortrait(); };
        player.MediaFailed += delegate { Close(); };
        monitor.Tick += delegate
        {
            bool focused = NativeWindowApi.GetForegroundWindow() == owner;
            double now = loading.Elapsed.TotalSeconds;
            if (focused) lostFocusAt = -1;
            else if (lostFocusAt < 0) lostFocusAt = now;
            if (!NativeWindowApi.IsWindowVisible(owner) || NativeWindowApi.IsIconic(owner) ||
                (!focused && now - lostFocusAt >= .65) || (!IsPlaying && now > 6))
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
            if (audio != null) audio.Stop();
            player.Close();
        };
    }

    public void Mute()
    {
        if (audio == null) return;
        audio.Stop();
        audio = null;
    }

    void HoldPortrait()
    {
        if (holdingPortrait) return;
        holdingPortrait = true;
        player.Opacity = 0;
        player.Pause();
    }

    static BitmapSource LoadFrame(string path)
    {
        var image = new BitmapImage();
        image.BeginInit();
        image.UriSource = new Uri(path);
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.EndInit();
        image.Freeze();
        return image;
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
        const double overscan = 24;
        double width = Math.Max(w + overscan * 2, (h + overscan * 2) * 16 / 9);
        double height = width * 9 / 16;
        // Keep a true safety margin on all four edges while retaining the eye-led crop.
        double desiredX = w * .72 - width * IrisInArtwork.X;
        double x = Math.Max(w + overscan - width, Math.Min(-overscan, desiredX));
        return new Rect(x, (h - height) / 2, width, height);
    }

    void Render(object sender, EventArgs args)
    {
        var stamp = ((RenderingEventArgs)args).RenderingTime;
        if (!IsPlaying || artworkBounds.IsEmpty || stamp == lastRendering) return;
        lastRendering = stamp;
        double elapsed = playing.Elapsed.TotalSeconds;
        double frameTime = elapsed - previousRender;
        previousRender = elapsed;
        if (!holdingPortrait && elapsed >= 3.50)
        {
            // Blend to the already-painted copy before the decoder reaches EOF.
            double handoff = IntroOptics.Ease((elapsed - 3.50) / .20);
            player.Opacity = 1 - handoff;
            if (handoff >= 1) HoldPortrait();
        }
        if (exitStarted >= 0) exitTime += Math.Min(.05, frameTime);
        if (exitStarted < 0 && elapsed >= EarliestExit && (readiness.IsReady || elapsed >= MaxWaitForWorkspace))
        {
            exitStarted = elapsed;
            DriftAt(elapsed, out exitDrift, out exitDriftVelocity);
        }
        double progress = Math.Min(1, exitTime / ExitDuration);
        if (audio != null) audio.Update(elapsed, exitStarted >= 0, progress);
        if (progress >= 1)
        {
            if (audio != null) audio.AllowWelcomeTail();
            SetOpacity(0);
            Close();
            return;
        }

        Point iris;
        Vector drift, driftVelocity;
        DriftAt(elapsed, out drift, out driftVelocity);
        var transform = LensAt(artworkBounds, viewport.RenderSize, progress, drift,
            exitStarted < 0 ? driftVelocity : exitDriftVelocity, exitDrift, out iris);
        if (exitStarted >= 0)
        {
            camera.Matrix = transform;
            SetOpacity((byte)Math.Round(255 * (1 - IntroOptics.Ease((progress - .7083333333) / .2916666667))));
        }
        else camera.Matrix = transform;
        optics.DrawFrame(elapsed, progress, iris, artworkBounds, transform);
    }

    static void DriftAt(double elapsed, out Vector drift, out Vector velocity)
    {
        const double frequency = .62;
        drift = new Vector(1.7 * Math.Sin(elapsed * frequency), .9 * Math.Cos(elapsed * frequency));
        velocity = new Vector(1.7 * frequency * Math.Cos(elapsed * frequency), -.9 * frequency * Math.Sin(elapsed * frequency));
    }

    internal static Matrix LensAt(Rect artwork, Size viewportSize, double progress, Vector drift,
        Vector initialVelocity, Vector initialDrift, out Point iris)
    {
        var origin = new Point(artwork.X + artwork.Width * IrisInArtwork.X, artwork.Y + artwork.Height * IrisInArtwork.Y);
        double p = Math.Max(0, Math.Min(1, progress));
        // A single acceleration curve carries the push into the fade.
        double cameraTime = 1 - Math.Pow(1 - p, 1.42);
        double push = IntroOptics.Ease(cameraTime);
        double zoom = 1 + 1.4 * push;
        var target = new Vector(viewportSize.Width * .56 - origin.X,
            viewportSize.Height * .47 - origin.Y);
        var movement = p == 0
            ? (initialDrift.LengthSquared > 0 ? initialDrift : drift)
            : target * push;
        if (p > 0 && p < 1)
        {
            double remaining = 1 - push;
            movement += initialDrift * remaining;
            // Hermite tangent carries the pre-trigger velocity into the push and
            // reaches zero velocity at the final framing without a camera snap.
            movement += initialVelocity * (ExitDuration * p * (1 - p) * (1 - p));
        }
        var transform = Matrix.Identity;
        transform.ScaleAt(zoom, zoom, origin.X, origin.Y);
        transform.RotateAt(-2.2 * push, origin.X, origin.Y);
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
