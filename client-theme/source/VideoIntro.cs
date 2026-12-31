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
    IntPtr owner;
    readonly Func<IntPtr> foreground;
    readonly Uri video;
    readonly MediaElement player;
    readonly Image restingFrame;
    readonly Grid viewport = new Grid { ClipToBounds = true };
    readonly Canvas artwork = new Canvas { IsHitTestVisible = false };
    readonly MatrixTransform camera = new MatrixTransform();
    readonly string stillImagePath, portraitImagePath;
    IntroOptics optics;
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
    bool escapeHeld;
    readonly Func<bool> escapeDown;
    double exitTime, pausedAt = -1, pausedSeconds;
    internal bool Paused { get { return pausedAt >= 0; } }
    internal double PlayedSeconds { get { return playing.Elapsed.TotalSeconds; } }
    internal int Interruptions { get; private set; }
    const double CinemaDuration = 11.5;
    double nextAudioSync;
    bool stoppedByUserOrTimeout;
    bool fallback;
    Vector exitDrift, exitDriftVelocity;
    byte opacity;
    public bool IsClosed { get; private set; }
    public bool IsPlaying { get; private set; }
    public bool Completed { get; private set; }
    public bool OwnerLost { get; private set; }

    public VideoIntro(string path, string portraitPath, string stillPath, IntPtr owner, string mode, string sound, bool preview, Action<string> status, ChatWallpaper.Options settings = null, Func<IntPtr> foreground = null, Func<bool> escapeDown = null)
    {
        settings = settings ?? new ChatWallpaper.Options();
        EarliestExit = Math.Min(9,Math.Max(2.8,settings.HoldMs/1000.0));
        this.mode = mode;
        this.preview = preview;
        this.status = status;
        stillImagePath = stillPath;
        portraitImagePath = portraitPath;
        if (mode == "full" && File.Exists(path)) video = new Uri(path);
        this.owner = owner;
        this.foreground = foreground ?? NativeWindowApi.GetForegroundWindow;
        this.escapeDown = escapeDown ?? EscapeDown;
        // The silent plate and its three synchronized stems always travel
        // together, including the portrait fallback for a damaged movie.
        if (sound != "mute" && mode == "full" && !String.IsNullOrEmpty(path))
            audio = new IntroAudio(Path.GetDirectoryName(path), sound == "all",settings);
        Title = "Codex 龙娘片头";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        ShowActivated = false;
        Background = new SolidColorBrush(Color.FromRgb(8,15,35));
        player = new MediaElement {
            LoadedBehavior = MediaState.Manual, UnloadedBehavior = MediaState.Close,
            Stretch = Stretch.UniformToFill, IsMuted = true, IsHitTestVisible = false
        };
        // The cinema normally never uses either PNG or the fallback optics.
        // Decode them only for a still intro or after a real playback failure.
        restingFrame = new Image { Stretch = Stretch.UniformToFill };
        RenderOptions.SetBitmapScalingMode(restingFrame, BitmapScalingMode.Linear);
        if (mode == "full") restingFrame.Visibility = Visibility.Hidden;
        else
        {
            if(settings.ThemeIntro)restingFrame.Source=ThemeFrame(settings.Image);
            if(restingFrame.Source==null)restingFrame.Source = TryLoad(stillPath) ?? TryLoad(portraitPath);
            if (restingFrame.Source == null) throw new IOException("片头静帧不可用，请检查素材。");
        }
        artwork.RenderTransform = camera;
        artwork.Children.Add(restingFrame);
        artwork.Children.Add(player);
        viewport.Children.Add(artwork);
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
        player.MediaOpened += delegate { if (!fallback) BeginPlayback(); };
        player.MediaEnded += delegate { if (!IsClosed && !fallback) Finish(); };
        player.MediaFailed += delegate { UsePortrait(); };
        monitor.Tick += delegate { MonitorPlayback(); };
        PreviewMouseLeftButtonDown += delegate(object sender, System.Windows.Input.MouseButtonEventArgs e) {
            e.Handled = true;
            Skip();
        };
        SourceInitialized += delegate
        {
            overlay = new WindowInteropHelper(this).Handle;
            HwndSource.FromHwnd(overlay).AddHook(HandleClick);
            int style = GetWindowLong(overlay, -20);
            // Consume an explicit skip click so it cannot activate hidden client controls.
            SetWindowLong(overlay, -20, style | 0x08080080); // no activation, layered, toolwindow
            SetLayeredWindowAttributes(overlay, 0, 0, 2);
            Position();
        };
        Closed += delegate
        {
            // A native owner can still pass IsWindow during WM_DESTROY.
            // Unrequested closes are eligible for one bounded recovery.
            if (!Completed && !preview && !stoppedByUserOrTimeout)
                OwnerLost = true;
            playing.Stop();
            LastStats=String.Format("播放 {0:F2} 秒   ·   暂停 {1} 次\n加载 {2:F0} ms   ·   最长帧间隔 {3:F0} ms\nWPF 帧回调  {4:F1} 次/秒",
                PlayedSeconds,Interruptions,startupMs,slowest*1000,previousFrame>0?frames/previousFrame:0);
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

    void BeginPlayback()
    {
        if (IsClosed || IsPlaying || stoppedByUserOrTimeout) return;
        startupMs = loading.Elapsed.TotalMilliseconds;
        if (!Paused) playing.Start();
        else if (!fallback) player.Pause();
        if (audio != null) audio.Start();
        IsPlaying = true;
        if (!Paused) status(fallback ? "视频不可用，使用立绘动画" : "正在播放");
    }

    void UsePortrait()
    {
        if (IsClosed || stoppedByUserOrTimeout || fallback || mode != "full") return;
        fallback = true;
        var still = TryLoad(stillImagePath);
        restingFrame.Source = TryLoad(portraitImagePath) ?? still;
        if (restingFrame.Source == null)
        {
            stoppedByUserOrTimeout = true;
            status("片头视频和静帧均不可用，已跳过");
            Close();
            return;
        }
        if (!preview && readiness == null) readiness = new IntroReadiness(owner);
        optics = new IntroOptics { RefractionImage = still ?? restingFrame.Source };
        RenderOptions.SetBitmapScalingMode(optics, BitmapScalingMode.Linear);
        viewport.Children.Add(optics);
        restingFrame.Visibility = Visibility.Visible;
        camera.Matrix = Matrix.Identity;
        FitArtwork();
        player.Visibility = Visibility.Collapsed;
        player.Close();
        BeginPlayback();
    }

    void Finish()
    {
        Completed = true;
        status(fallback ? "立绘动画已结束 · 请检查片头视频" : "片头已正常结束");
        Close();
    }

    public void Mute()
    {
        if (audio == null) return;
        audio.Stop();
        audio = null;
    }

    internal static BitmapSource ThemeFrame(string path){
        if(String.IsNullOrWhiteSpace(path))return null;
        try {
            ThemeFile.Validate(path);
            return TryLoad(path,2304);
        }catch(Exception error){
            if(!(error is IOException||error is UnauthorizedAccessException||error is InvalidDataException||
                 error is ArgumentException||error is NotSupportedException||error is FormatException))throw;
            return null;
        }
    }
    static BitmapSource TryLoad(string path,int maximum=0)
    {
        if (!File.Exists(path)) return null;
        try
        {
            var image = new BitmapImage();
            image.BeginInit();
            if(maximum>0){
                using(var stream=ThemeFile.PreviewStream(path)){
                    var decoder=BitmapDecoder.Create(stream,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None);
                    var frame=decoder.Frames[0];
                    if(frame.PixelWidth>maximum||frame.PixelHeight>maximum){
                        if(frame.PixelWidth>=frame.PixelHeight)image.DecodePixelWidth=maximum;
                        else image.DecodePixelHeight=maximum;
                    }
                    stream.Position=0;
                    image.StreamSource=stream;
                    image.CacheOption=BitmapCacheOption.OnLoad;
                    image.EndInit();
                }
            }else{
                image.UriSource = new Uri(path);
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.EndInit();
            }
            image.Freeze();
            return image;
        }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
        catch (NotSupportedException) { return null; }
        catch (InvalidOperationException) { return null; }
        catch (ArgumentException) { return null; }
        catch (FormatException) { return null; }
        catch (COMException) { return null; }
    }

    public void Open()
    {
        new WindowInteropHelper(this).Owner = owner;
        Show();
        if (IsClosed) return;
        positioned = System.Drawing.Rectangle.Empty;
        Position();
        escapeHeld = escapeDown();
        loading.Start();
        monitor.Start();
        CompositionTarget.Rendering += Render;
        if (mode == "full")
        {
            if (video == null) UsePortrait();
            else
            {
                try { player.Source = video; player.Play(); }
                catch (InvalidOperationException) { UsePortrait(); }
                catch (IOException) { UsePortrait(); }
            }
        }
        else
        {
            player.Visibility = Visibility.Collapsed;
            playing.Start();
            IsPlaying = true;
            status("正在播放");
        }
    }

    void FitArtwork()
    {
        double w = viewport.ActualWidth, h = viewport.ActualHeight;
        if (w <= 0 || h <= 0) return;
        if (mode == "full" && !fallback) {
            // Keep both the slogan and the reaching hand inside the window.
            double fit = Math.Min(w / 1920, h / 1080);
            artworkBounds = new Rect((w - 1920 * fit) * .5, (h - 1080 * fit) * .5, 1920 * fit, 1080 * fit);
        } else artworkBounds = CoverViewport(new Size(w,h));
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
        if (!IsPlaying || Paused || artworkBounds.IsEmpty || stamp == lastRendering) return;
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
            if (t >= 1) Finish();
            return;
        }
        if (!fallback)
        {
            // Titles and lens effects are baked into the AE render.
            double clock = player.Position.TotalSeconds;
            if (clock <= 0 || clock > CinemaDuration + .1) clock = elapsed;
            if (audio != null && elapsed >= nextAudioSync) {
                audio.Sync(clock);
                nextAudioSync = elapsed + .42;
            }
            // Full cinema ends on a fixed frame. Fade the overlay in place,
            // independently of workspace layout and composer position.
            double alpha = IntroOptics.Ease(Math.Min(1,clock/.18)) *
                (1-IntroOptics.Ease(Math.Max(0,Math.Min(1,(clock-10.84)/.65))));
            SetOpacity((byte)Math.Round(alpha*255));
            if (clock >= CinemaDuration || elapsed >= CinemaDuration+1.5) Finish();
            return;
        }
        // The still-image fallback can start before the WAV decoders do.
        // Anchor late streams to the illustration's pausable clock too.
        if (audio != null && elapsed >= nextAudioSync) {
            audio.Sync(elapsed);
            nextAudioSync = elapsed + .26;
        }
        if (exitStarted < 0) SetOpacity((byte)Math.Round(255 * IntroOptics.Ease(Math.Min(1, elapsed / .18))));
        if (exitStarted >= 0) exitTime = elapsed - exitStarted;
        if (exitStarted < 0 && elapsed >= EarliestExit && (preview || readiness.IsReady || elapsed >= MaxWaitForWorkspace) && IntroOptics.CanFocus(elapsed))
        {
            exitStarted = elapsed;
            DriftAt(elapsed, out exitDrift, out exitDriftVelocity);
        }
        double progress = Math.Min(1, exitTime / ExitDuration);
        if (progress >= 1)
        {
            SetOpacity(0);
            Finish();
            return;
        }

        Point iris;
        Vector drift, driftVelocity;
        DriftAt(elapsed, out drift, out driftVelocity);
        var transform = LensAt(artworkBounds, viewport.RenderSize, progress, drift,
            exitStarted < 0 ? driftVelocity : exitDriftVelocity, exitDrift, out iris);
        camera.Matrix = transform;
        if (exitStarted >= 0)
        {
            double fade = ExitAlpha(progress);
            SetOpacity((byte)Math.Round(255 * fade));
            if (audio != null && fade < 1) audio.Fade(fade);
        }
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
        // Let the fallback illustration settle with its existing velocity.
        var movement = p == 0 ? drift : initialDrift + initialVelocity * (.15 * (1 - Math.Exp(-seconds / .15)));
        var transform = Matrix.Identity;
        transform.Translate(movement.X, movement.Y);
        iris = origin + movement;
        return transform;
    }

    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    static bool EscapeDown() { return GetAsyncKeyState(0x1B) < 0; }

    IntPtr HandleClick(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        // Keep Codex focused and accept clicks anywhere on the video surface.
        if (message == 0x0021) { handled = true; return new IntPtr(3); } // MA_NOACTIVATE
        if (message == 0x0201 || message == 0x0203) // left down / double click
        {
            handled = true;
            Skip();
        }
        return IntPtr.Zero;
    }

    internal bool SkipPreview(IntPtr handle)
    {
        if (!preview || IsClosed || handle != owner) return false;
        Skip();
        return true;
    }

    void Skip()
    {
        if (IsClosed || stoppedByUserOrTimeout) return;
        stoppedByUserOrTimeout = true;
        SetOpacity(0);
        monitor.Stop();
        CompositionTarget.Rendering -= Render;
        Mute();
        status("已手动跳过片头");
        // Let Windows finish dispatching the click before tearing down WPF media.
        Dispatcher.BeginInvoke(DispatcherPriority.Send, new Action(() => { if (!IsClosed) Close(); }));
    }

    // Electron may hand focus to the shell and replace its initial window well
    // after decoding begins. Keep the video, animation clock and sound together.
    internal void FollowWorkspace(IntPtr window)
    {
        if (preview || IsClosed || window == owner || window == IntPtr.Zero || window != foreground()) return;
        try { new WindowInteropHelper(this).Owner = window; }
        catch (InvalidOperationException) { return; }
        catch (System.ComponentModel.Win32Exception) { return; }
        owner = window;
        if (readiness != null) { readiness.Dispose(); readiness = new IntroReadiness(window); }
        positioned = System.Drawing.Rectangle.Empty;
        Position();
    }

    void MonitorPlayback()
    {
        if (IsClosed) return;
        double now = loading.Elapsed.TotalSeconds;
        if (!NativeWindowApi.IsWindow(owner))
        {
            OwnerLost = !preview;
            status("工作区窗口已重建");
            Close();
            return;
        }
        if (!NativeWindowApi.IsWindowVisible(owner) || NativeWindowApi.IsIconic(owner))
        {
            stoppedByUserOrTimeout = true;
            status("工作区已最小化或隐藏，片头已停止");
            Close();
            return;
        }
        if (foreground() != owner)
        {
            if (!Paused)
            {
                pausedAt = now;
                Interruptions++;
                playing.Stop();
                SetOpacity(0);
                if (IsPlaying && mode == "full" && !fallback) player.Pause();
                if (audio != null) audio.Pause();
                status("已暂停，等待返回工作区");
            }
            if (now - pausedAt >= 12) { stoppedByUserOrTimeout = true; status("离开工作区超过 12 秒，已停止"); Close(); }
            return;
        }
        if (Paused)
        {
            pausedSeconds += now - pausedAt;
            pausedAt = -1;
            escapeHeld = escapeDown();
            if (IsPlaying)
            {
                if (mode == "full" && !fallback) player.Play();
                playing.Start();
            }
            if (audio != null) audio.Resume(fallback ? PlayedSeconds : player.Position.TotalSeconds);
            status("已返回工作区，继续播放");
        }
        bool escape = escapeDown();
        if (escape && !escapeHeld) { Skip(); return; }
        escapeHeld = escape;
        if (!IsPlaying && now - pausedSeconds > 4) UsePortrait();
        else if (now - pausedSeconds > 22) { stoppedByUserOrTimeout = true; status("渲染超时，片头已结束"); Close(); }
        else Position();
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
