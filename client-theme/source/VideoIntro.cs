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
    readonly double EarliestExit;
    const double MaxWaitForWorkspace = 12.0;
    internal static string LastStats="本次尚无片头采样";
    int frames;
    double previousFrame, slowest, startupMs;
    internal const double ExitDuration = 2.15;
    static readonly Point IrisInArtwork = new Point(.753, .386);
    readonly IntPtr owner;
    readonly Uri video;
    readonly MediaElement player;
    readonly Image restingFrame;
    readonly Grid viewport = new Grid { ClipToBounds = true };
    readonly Canvas artwork = new Canvas { IsHitTestVisible = false };
    readonly MatrixTransform camera = new MatrixTransform();
    readonly IntroOptics optics;
    readonly System.Windows.Shapes.Path eyeGlint;
    IntroAudio audio;
    readonly Stopwatch loading = new Stopwatch();
    readonly Stopwatch playing = new Stopwatch();
    readonly DispatcherTimer monitor = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(65) };
    IntroReadiness readiness;
    IntPtr overlay;
    Rect artworkBounds = Rect.Empty;
    TimeSpan lastRendering = TimeSpan.MinValue;
    double exitStarted = -1;
    readonly string mode;
    readonly bool preview;
    readonly Action<string> status;
    uint initialInput;
    System.Drawing.Point lastPointer;
    double exitTime, lostFocusAt = -1;
    bool holdingPortrait;
    Vector exitDrift, exitDriftVelocity;
    byte opacity;
    public bool IsClosed { get; private set; }
    public bool IsPlaying { get; private set; }

    public VideoIntro(string path, string portraitPath, string stillPath, IntPtr owner, string mode, string sound, bool preview, Action<string> status, ChatWallpaper.Options settings = null)
    {
        settings = settings ?? new ChatWallpaper.Options();
        EarliestExit = Math.Min(9,Math.Max(2.8,settings.HoldMs/1000.0));
        this.mode = mode;
        this.preview = preview;
        this.status = status;
        if (mode == "full" && !File.Exists(path)) throw new FileNotFoundException("找不到 60 FPS 片头", path);
        if (!File.Exists(stillPath)) throw new FileNotFoundException("找不到片头的紫瞳画面", stillPath);
        video = new Uri(path);
        this.owner = owner;
        if (sound != "mute" && mode == "full")
            audio = new IntroAudio(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets"), sound == "all",settings);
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
        restingFrame = new Image { Source = mode == "full" ? LoadFrame(portraitPath) : still, Stretch = Stretch.UniformToFill };
        RenderOptions.SetBitmapScalingMode(restingFrame, BitmapScalingMode.Linear);
        if (mode == "full")
        {
            optics = new IntroOptics { RefractionImage = still };
            RenderOptions.SetBitmapScalingMode(optics, BitmapScalingMode.Linear);
        }
        artwork.RenderTransform = camera;
        artwork.Children.Add(restingFrame);
        artwork.Children.Add(player);
        viewport.Children.Add(artwork);
        if (optics != null) viewport.Children.Add(optics);
        if (mode == "short")
        {
            var glintBrush = new LinearGradientBrush(new GradientStopCollection {
                new GradientStop(Colors.Transparent,0), new GradientStop(Color.FromArgb(120,201,184,249),.38),
                new GradientStop(Color.FromArgb(196,255,240,222),.61), new GradientStop(Colors.Transparent,1)
            },new Point(0,1),new Point(1,0));
            glintBrush.Freeze();
            eyeGlint = new System.Windows.Shapes.Path {
                Data = Geometry.Parse("M0,17 L44,8 110,0 69,7 42,11 Z"), Stretch = Stretch.Fill,
                Width = 110, Height = 17, Fill = glintBrush, Opacity = 0, IsHitTestVisible = false
            };
            artwork.Children.Add(eyeGlint);
        }
        viewport.SizeChanged += delegate { FitArtwork(); };
        Content = viewport;
        player.MediaOpened += delegate
        {
            startupMs=loading.Elapsed.TotalMilliseconds;
            playing.Start();
            if (audio != null) audio.Start();
            status("正在播放完整片头");
            IsPlaying = true;
        };
        player.MediaEnded += delegate { HoldPortrait(); };
        player.MediaFailed += delegate { status("视频解码失败，请检查片头素材"); Close(); };
        monitor.Tick += delegate
        {
            bool focused = NativeWindowApi.GetForegroundWindow() == owner;
            double now = loading.Elapsed.TotalSeconds;
            if (focused) lostFocusAt = -1;
            else if (lostFocusAt < 0) lostFocusAt = now;
            if (!NativeWindowApi.IsWindowVisible(owner) || NativeWindowApi.IsIconic(owner) ||
                (!focused && now - lostFocusAt >= .65) || (!IsPlaying && now > 6))
            {
                status(!IsPlaying && now > 6 ? "视频加载超时" : "窗口已切换，片头已结束");
                Close();
            }
            else if (focused && StartedInteraction())
            {
                status("已跟随输入结束片头");
                Close();
            }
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
            if(frames>1 && previousFrame>0)
                LastStats=String.Format("WPF 帧回调  {0:F1} 次/秒   ·   最长间隔 {1:F0} ms\n视频打开  {2:F0} ms   ·   播放 {3:F2} 秒",frames/previousFrame,slowest*1000,startupMs,previousFrame);
            IsClosed = true;
            IsPlaying = false;
            monitor.Stop();
            CompositionTarget.Rendering -= Render;
            if (readiness != null) readiness.Dispose();
            if (audio != null) audio.Stop();
            player.Close();
            player.Source = null;
            restingFrame.Source = null;
            if (optics != null) optics.RefractionImage = null;
            artwork.Children.Clear();
            viewport.Children.Clear();
            Content = null;
        };
    }

    public void Mute()
    {
        if (audio == null) return;
        audio.StopImmediately();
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
        initialInput = LastInput();
        lastPointer = System.Windows.Forms.Cursor.Position;
        loading.Start();
        monitor.Start();
        if (mode == "full" && !preview) readiness = new IntroReadiness(owner);
        CompositionTarget.Rendering += Render;
        if (mode == "full")
        {
            player.Source = video;
            player.Play();
        }
        else
        {
            player.Visibility = Visibility.Collapsed;
            playing.Start();
            IsPlaying = true;
            status(mode == "short" ? "正在播放日常短片头" : "正在播放静态片头");
        }
    }

    void FitArtwork()
    {
        double w = viewport.ActualWidth, h = viewport.ActualHeight;
        if (w <= 0 || h <= 0) return;
        artworkBounds = CoverViewport(new Size(w, h));
        foreach (FrameworkElement layer in artwork.Children)
        {
            if (layer == eyeGlint)
            {
                double size = Math.Max(36,artworkBounds.Width * .072);
                layer.Width = size;
                layer.Height = size * .15;
                Canvas.SetLeft(layer,artworkBounds.X + artworkBounds.Width * IrisInArtwork.X - size * .53);
                Canvas.SetTop(layer,artworkBounds.Y + artworkBounds.Height * IrisInArtwork.Y - size * .08);
                continue;
            }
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
        double y = Math.Max((h - height) / 2, .345 * h - height * IrisInArtwork.Y);
        return new Rect(x, y, width, height);
    }

    void Render(object sender, EventArgs args)
    {
        var stamp = ((RenderingEventArgs)args).RenderingTime;
        if (!IsPlaying || artworkBounds.IsEmpty || stamp == lastRendering) return;
        lastRendering = stamp;
        double elapsed = playing.Elapsed.TotalSeconds;
        if(frames>0)slowest=Math.Max(slowest,elapsed-previousFrame);
        ++frames;previousFrame=elapsed;
        if (mode != "full")
        {
            double total = mode == "still" ? .85 : 1.15;
            double t = Math.Min(1, elapsed / total);
            if (mode == "short")
            {
                double pass = Math.Max(0,Math.Min(1,(t-.17)/.43));
                eyeGlint.Opacity = .56 * Math.Pow(Math.Sin(Math.PI * pass),2);
                var lens = Matrix.Identity;
                lens.ScaleAt(1 + .035 * IntroOptics.Ease(t), 1 + .035 * IntroOptics.Ease(t),
                    artworkBounds.X + artworkBounds.Width * IrisInArtwork.X, artworkBounds.Y + artworkBounds.Height * IrisInArtwork.Y);
                camera.Matrix = lens;
            }
            SetOpacity((byte)Math.Round(255 * IntroOptics.Ease(Math.Min(1, t / .13)) * (1 - IntroOptics.Ease(Math.Max(0,(t-.44)/.56)))));
            if (t >= 1) { status("片头已正常结束"); Close(); }
            return;
        }
        if (exitStarted < 0) SetOpacity((byte)Math.Round(255 * IntroOptics.Ease(Math.Min(1, elapsed / .18))));
        if (exitStarted >= 0) exitTime = elapsed - exitStarted;
        if (exitStarted < 0 && elapsed >= EarliestExit && (preview || readiness.IsReady || elapsed >= MaxWaitForWorkspace) && IntroOptics.CanFocus(elapsed))
        {
            exitStarted = elapsed;
            DriftAt(elapsed, out exitDrift, out exitDriftVelocity);
        }
        double progress = Math.Min(1, exitTime / ExitDuration);
        if (audio != null) audio.Update(elapsed, exitStarted >= 0, progress);
        if (progress >= 1)
        {
            if (audio != null) audio.AllowWelcomeTail();
            status("片头已正常结束");
            SetOpacity(0);
            Close();
            return;
        }

        Point iris;
        Vector drift, driftVelocity;
        DriftAt(elapsed, out drift, out driftVelocity);
        var transform = LensAt(artworkBounds, viewport.RenderSize, progress, drift,
            exitStarted < 0 ? driftVelocity : exitDriftVelocity, exitDrift, out iris);
        camera.Matrix = transform;
        if (exitStarted >= 0) SetOpacity((byte)Math.Round(255 * ExitAlpha(progress)));
        optics.DrawFrame(elapsed, progress, iris, artworkBounds, transform);
    }

    internal static double ExitAlpha(double progress)
    {
        return 1 - IntroOptics.Ease((progress * ExitDuration - 1.49) / .66);
    }

    internal static void DriftAt(double elapsed, out Vector drift, out Vector velocity)
    {
        double t = elapsed * .79;
        drift = new Vector(7 * Math.Sin(t), 3.5 * Math.Cos(t));
        velocity = new Vector(5.53 * Math.Cos(t), -2.765 * Math.Sin(t));
    }

    internal static Matrix LensAt(Rect artwork, Size viewportSize, double progress, Vector drift,
        Vector initialVelocity, Vector initialDrift, out Point iris)
    {
        var origin = new Point(artwork.X + artwork.Width * IrisInArtwork.X, artwork.Y + artwork.Height * IrisInArtwork.Y);
        double p = Math.Max(0, Math.Min(1, progress));
        double seconds = p * ExitDuration;
        double push = IntroOptics.Ease((seconds - .32) / 1.63);
        double zoom = 1 + .055 * IntroOptics.Ease(seconds / .85) + 1.08 * push * (.65 + .35 * push);
        var target = new Vector(viewportSize.Width * .55 - origin.X, viewportSize.Height * .47 - origin.Y);
        var movement = p == 0 ? drift : target * push + (initialDrift + initialVelocity * seconds) * (1 - push);
        var transform = Matrix.Identity;
        transform.ScaleAt(zoom, zoom, origin.X, origin.Y);
        transform.RotateAt(-1.1 * push, origin.X, origin.Y);
        transform.Translate(movement.X, movement.Y);
        iris = origin + movement;
        return transform;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct InputStamp { public uint Size, Tick; }
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref InputStamp stamp);
    static uint LastInput()
    {
        var stamp = new InputStamp { Size = (uint)Marshal.SizeOf(typeof(InputStamp)) };
        return GetLastInputInfo(ref stamp) ? stamp.Tick : 0;
    }

    bool StartedInteraction()
    {
        uint latest = LastInput();
        if (latest == initialInput) return false;
        var pointer = System.Windows.Forms.Cursor.Position;
        bool moved = pointer != lastPointer;
        lastPointer = pointer;
        initialInput = latest;
        return !moved || System.Windows.Forms.Control.MouseButtons != System.Windows.Forms.MouseButtons.None;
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
