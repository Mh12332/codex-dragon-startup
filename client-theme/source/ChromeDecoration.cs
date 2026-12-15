using System;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Bounds = System.Drawing.Rectangle;

sealed class ChromeDecoration : IDisposable
{
    const uint MoveStart = 0x000a, MoveEnd = 0x000b, LocationChange = 0x800b;
    const uint MoveFlags = 0x0214; // Keep both window and owner Z order, and leave focus alone.
    readonly string imagePath;
    readonly bool showArt, showLight,glint;
    readonly double intensity;
    readonly System.Windows.Forms.Timer refresh = new System.Windows.Forms.Timer { Interval = 220 };
    readonly WinEventCallback windowEvent;
    DecorationWindow light;
    DecorationWindow art;
    IntPtr owner, candidate, locationHook, dragHook;
    bool dragging;
    Task<Layout> probe;
    IntPtr probeOwner;
    int missedLayouts;
    Layout layout;
    DateTime nextProbe;

    public ChromeDecoration(string imagePath, bool showArt, bool showLight, int lightLevel=62, bool animate=true)
    {
        this.imagePath = imagePath;
        this.showArt = showArt;
        this.showLight = showLight;
        intensity=Math.Max(0,Math.Min(100,lightLevel))*.01;glint=animate;
        windowEvent = OnWindowEvent;
        refresh.Tick += delegate { Refresh(); };
        refresh.Start();
    }

    public void Follow(IntPtr window, bool introPlaying)
    {
        // A transient shell window or an unrecognized launcher must not displace a
        // recognized workspace. A candidate becomes the owner only after layout validation.
        candidate = introPlaying ? IntPtr.Zero : window;
        if (introPlaying || (owner != IntPtr.Zero && !NativeWindowApi.IsWindow(owner)))
            Attach(IntPtr.Zero);
        refresh.Enabled = candidate != IntPtr.Zero || owner != IntPtr.Zero;
    }

    void Attach(IntPtr window)
    {
        if (window == owner) return;
        RemoveHooks();
        owner = window;
        layout = null;
        missedLayouts = 0;
        dragging = false;
        refresh.Interval = 220;
        nextProbe = DateTime.MinValue;
        ResetWindows();

        uint pid;
        uint thread = GetWindowThreadProcessId(owner, out pid);
        if (thread == 0 || pid == 0) return;
        locationHook = SetWinEventHook(LocationChange, LocationChange, IntPtr.Zero, windowEvent, pid, thread, 0);
        dragHook = SetWinEventHook(MoveStart, MoveEnd, IntPtr.Zero, windowEvent, pid, thread, 0);
    }

    void OnWindowEvent(IntPtr hook, uint kind, IntPtr window, int objectId, int childId, uint thread, uint time)
    {
        if (window != owner || window == IntPtr.Zero || objectId != 0 || childId != 0) return;
        if (kind == MoveStart) { dragging = true; refresh.Interval = 24; }
        if (kind == MoveEnd) { dragging = false; refresh.Interval = 220; }
        nextProbe = DateTime.UtcNow.AddMilliseconds(125);
        if (CanShow()) TrackPosition(NativeWindowApi.OuterFrame(owner));
    }

    bool CanShow()
    {
        if (owner == IntPtr.Zero || !NativeWindowApi.IsWindowVisible(owner) ||
            NativeWindowApi.IsIconic(owner)) return false;
        // Menus can take foreground without hiding the workspace. Windows stacks both
        // non-topmost decorations with their owner, including while the tray menu is open.
        int cloaked;
        return DwmGetWindowAttribute(owner, 14, out cloaked, sizeof(int)) != 0 || cloaked == 0;
    }

    void Refresh()
    {
        var foreground = NativeWindowApi.GetForegroundWindow();
        if (probe != null && probe.IsCompleted)
        {
            var snapshot = probe.Status == TaskStatus.RanToCompletion ? probe.Result : null;
            if (!dragging && snapshot != null && snapshot.Owner == candidate &&
                snapshot.Owner == foreground && NativeWindowApi.OuterFrame(snapshot.Owner) == snapshot.Anchor)
            {
                Attach(snapshot.Owner);
                missedLayouts = 0;
                layout = snapshot;
                nextProbe = DateTime.UtcNow.AddMilliseconds(1500);
            }
            else if (!dragging && snapshot == null && candidate == owner && owner == probeOwner && foreground == owner && ++missedLayouts >= 2)
            {
                layout = null;
                Hide();
            }
            probe = null;
        }

        if (CanShow()) TrackPosition(NativeWindowApi.OuterFrame(owner));
        else Hide();

        if (dragging || probe != null || candidate == IntPtr.Zero || candidate != foreground ||
            DateTime.UtcNow < nextProbe) return;
        var target = candidate;
        probeOwner = target;
        var outer = NativeWindowApi.OuterFrame(target);
        if (outer.IsEmpty) return;
        var frame = NativeWindowApi.Frame(target);
        uint dpi = GetDpiForWindow(target);
        probe = Task.Factory.StartNew(() => {
            var snapshot = ReadLayout(target, frame, showArt);
            // A query during a layout transition is not a reason to hide the last good drawing.
            if (snapshot == null || NativeWindowApi.OuterFrame(target) != outer ||
                GetDpiForWindow(target) != dpi) return null;
            snapshot.Anchor = outer;
            snapshot.Dpi = dpi;
            return snapshot;
        });
        nextProbe = DateTime.UtcNow.AddMilliseconds(1500);
    }

    void TrackPosition(Bounds outer)
    {
        if (layout == null || outer.IsEmpty) return;
        uint dpi = GetDpiForWindow(owner);
        var lightBounds = showLight ? FitLight(layout, outer, dpi) : Bounds.Empty;
        var artBounds = showArt ? FitArt(layout, outer, dpi) : Bounds.Empty;
        Prepare(ref light, lightBounds, false);
        Prepare(ref art, artBounds, true);
        if (light != null && art != null && light.NeedsMove(lightBounds) && art.NeedsMove(artBounds))
        {
            var batch = BeginDeferWindowPos(2);
            if (batch != IntPtr.Zero) batch = light.QueueMove(batch, lightBounds);
            if (batch != IntPtr.Zero) batch = art.QueueMove(batch, artBounds);
            if (batch != IntPtr.Zero && EndDeferWindowPos(batch))
            {
                light.CompleteMove(lightBounds);
                art.CompleteMove(artBounds);
                return;
            }
        }
        if (!lightBounds.IsEmpty) light.Place(lightBounds);
        if (!artBounds.IsEmpty) art.Place(artBounds);
    }

    static Bounds FitLight(Layout snapshot, Bounds outer, uint dpi)
    {
        var light = snapshot.Light;
        if (light.IsEmpty) return Bounds.Empty;
        var old = snapshot.Anchor;
        double scale = (double)Math.Max(1u, dpi) / Math.Max(1u, snapshot.Dpi);
        int x = Math.Max(outer.Left + outer.Width / 3,
            outer.Left + Pixels((snapshot.MenuEnd - old.Left) * scale));
        int right = outer.Right - Pixels((old.Right - light.Right) * scale);
        if (right - x < Pixels(126 * scale)) return Bounds.Empty;
        int y = outer.Top + Pixels((light.Top - old.Top) * scale);
        return new Bounds(x, y, right - x, Pixels(light.Height * scale));
    }

    static Bounds FitArt(Layout snapshot, Bounds outer, uint dpi)
    {
        var art = snapshot.Art;
        if (art.IsEmpty || outer.Width < 460 * Math.Max(1u, dpi) / 96.0) return Bounds.Empty;
        var old = snapshot.Anchor;
        double scale = (double)Math.Max(1u, dpi) / Math.Max(1u, snapshot.Dpi);
        int y = outer.Bottom - Pixels((old.Bottom - art.Bottom) * scale);
        int minTop = outer.Top + Pixels((snapshot.RailSafeTop - old.Top) * scale);
        int height = Math.Min(Pixels(art.Height * scale), y - minTop);
        if (height < Pixels(48 * scale)) return Bounds.Empty;
        return new Bounds(outer.Left + Pixels((art.Left - old.Left) * scale),
            y - height, Pixels(art.Width * scale), height);
    }

    static int Pixels(double value) { return (int)Math.Round(value); }

    void Prepare(ref DecorationWindow layer, Bounds bounds, bool illustration)
    {
        if (layer != null && layer.IsClosed) layer = null;
        if (bounds.IsEmpty)
        {
            if (layer != null && layer.IsVisible) layer.Hide();
        }
        else if (layer == null)
            layer = new DecorationWindow(owner, illustration ? ReadIllustration() : TopLight(), illustration, intensity,glint);
    }

    void RemoveHooks()
    {
        if (locationHook != IntPtr.Zero) UnhookWinEvent(locationHook);
        if (dragHook != IntPtr.Zero) UnhookWinEvent(dragHook);
        locationHook = dragHook = IntPtr.Zero;
    }

    delegate void WinEventCallback(IntPtr hook, uint kind, IntPtr window, int objectId, int childId, uint thread, uint time);
    [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint minimum, uint maximum, IntPtr module,
        WinEventCallback callback, uint process, uint thread, uint flags);
    [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr window, int attribute,
        out int value, int size);
    [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr window);
    [DllImport("user32.dll")] static extern IntPtr BeginDeferWindowPos(int count);
    [DllImport("user32.dll")] static extern bool EndDeferWindowPos(IntPtr batch);
    [DllImport("user32.dll")] static extern IntPtr DeferWindowPos(IntPtr batch, IntPtr window, IntPtr after,
        int x, int y, int width, int height, uint flags);

    Brush ReadIllustration()
    {
        var image = new BitmapImage();
        image.BeginInit();
        image.UriSource = new Uri(imagePath);
        image.DecodePixelWidth = 640;
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.EndInit();
        image.Freeze();
        var crop = new ImageBrush(image) {
            Viewbox = new Rect(.681, .235, .15, .52),
            ViewboxUnits = BrushMappingMode.RelativeToBoundingBox,
            AlignmentX = AlignmentX.Center, AlignmentY = AlignmentY.Center,
            Stretch = Stretch.UniformToFill, Opacity = .81
        };

        var panel = new Rect(0, 0, 64, 230);
        var facet = Geometry.Parse("M8,18 L51,4 60,24 58,167 48,211 10,230 4,201 5,77 Z");
        var drawing = new DrawingGroup { ClipGeometry = new RectangleGeometry(panel) };
        using (var ink = drawing.Open())
        {
            ink.PushClip(facet);
            ink.DrawRectangle(crop, null, panel);
            Face(ink, "M0,97 L64,35 64,62 0,117 Z", Refraction(true,
                Stop(0, 0, 75, 88, 183), Stop(.46, 92, 184, 159, 243), Stop(1, 0, 226, 212, 255)));
            Face(ink, "M0,191 L64,145 64,151 0,194 Z", Refraction(true,
                Stop(0, 0, 131, 134, 232), Stop(.62, 170, 211, 192, 255), Stop(1, 25, 242, 221, 255)));
            Face(ink, "M46,230 L60,162 64,72 64,230 Z", Refraction(false,
                Stop(0, 0, 130, 156, 226), Stop(.62, 125, 172, 148, 244), Stop(1, 12, 224, 197, 247)));
            ink.Pop();
            var rim = new Pen(Refraction(true, Stop(0, 0, 143, 164, 235),
                Stop(.37, 132, 213, 190, 255), Stop(.61, 106, 251, 232, 243), Stop(1, 0, 133, 155, 226)), 1);
            ink.DrawGeometry(null, rim, facet);
        }
        return AsBrush(drawing, panel);
    }

    internal static Brush TopLight()
    {
        var band = new Rect(0, 0, 1000, 20);
        var drawing = new DrawingGroup { ClipGeometry = new RectangleGeometry(band) };
        using (var ink = drawing.Open())
        {
            var glow = new RadialGradientBrush {
                Center = new Point(.56, .48), GradientOrigin = new Point(.55, .44),
                RadiusX = .44, RadiusY = .48,
                GradientStops = new GradientStopCollection {
                    Stop(0, 86, 174, 142, 228), Stop(.42, 58, 127, 108, 202),
                    Stop(.78, 38, 121, 139, 227), Stop(1, 0, 94, 118, 218)
                }
            };
            ink.DrawRectangle(glow, null, band);

            Face(ink, "M52,15 L300,6 505,7 728,2 948,3 744,8 545,13 342,11 Z", Refraction(false,
                Stop(0, 0, 124, 142, 234), Stop(.25, 146, 104, 117, 209),
                Stop(.60, 136, 169, 119, 225), Stop(.76, 126, 157, 151, 240), Stop(1, 0, 133, 151, 239)));
            Face(ink, "M167,18 L367,11 518,11 593,8 816,6 875,4 726,12 546,14 437,14 Z", Refraction(false,
                Stop(0, 0, 116, 131, 230), Stop(.52, 156, 139, 133, 222),
                Stop(.72, 161, 205, 160, 233), Stop(1, 0, 153, 156, 242)));
            Face(ink, "M364,8 L528,5 655,5 753,2 825,2 745,5 632,7 503,7 Z", Refraction(false,
                Stop(0, 0, 190, 197, 255), Stop(.38, 166, 230, 211, 254),
                Stop(.60, 181, 255, 239, 219), Stop(1, 0, 241, 219, 250)));
            Face(ink, "M512,13 L580,9 649,8 623,11 570,12 Z", Refraction(false,
                Stop(0, 0, 193, 183, 252), Stop(.51, 113, 238, 213, 253), Stop(1, 0, 238, 213, 253)));
        }
        return AsBrush(drawing, band);
    }

    static GradientStop Stop(double offset, byte alpha, byte red, byte green, byte blue)
    {
        return new GradientStop(Color.FromArgb(alpha, red, green, blue), offset);
    }

    static Brush Refraction(bool vertical, params GradientStop[] stops)
    {
        return new LinearGradientBrush(new GradientStopCollection(stops), new Point(0, 0),
            vertical ? new Point(0, 1) : new Point(1, 0));
    }

    static void Face(DrawingContext ink, string outline, Brush tint)
    {
        ink.DrawGeometry(tint, null, Geometry.Parse(outline));
    }

    static Brush AsBrush(DrawingGroup drawing, Rect view)
    {
        var brush = new DrawingBrush(drawing) {
            Viewbox = view, ViewboxUnits = BrushMappingMode.Absolute, Stretch = Stretch.Fill
        };
        brush.Freeze();
        return brush;
    }

    // Collect only geometry. Text labels and content in the workspace are never read.
    static Layout ReadLayout(IntPtr owner, Bounds frame, bool includeRail)
    {
        try
        {
            var root = AutomationElement.FromHandle(owner);
            var match = new OrCondition(
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.MenuBar),
                new PropertyCondition(AutomationElement.ClassNameProperty, "ChromeNodeCaptionButtonContainer"));
            if (includeRail) match = new OrCondition(match,
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Group));
            var candidates = root.FindAll(TreeScope.Descendants, match);
            Bounds rail = Bounds.Empty, menu = Bounds.Empty, caption = Bounds.Empty;
            AutomationElement railElement = null;
            foreach (AutomationElement element in candidates)
            {
                var current = element.Current;
                if (current.IsOffscreen) continue;
                var rect = current.BoundingRectangle;
                if (rect.IsEmpty || rect.Width < 1 || rect.Height < 1) continue;
                if (current.ControlType == ControlType.MenuBar && rect.Top < frame.Top + 45) menu = Clip(rect, frame);
                var css = current.ClassName ?? "";
                if (css == "ChromeNodeCaptionButtonContainer") caption = Clip(rect, frame);
                if (css.IndexOf("group/sidebar-rail ", StringComparison.Ordinal) == 0 &&
                    Math.Abs(rect.Left - frame.Left) <= 8 && rect.Width <= 120 && rect.Height >= 240)
                {
                    rail = Clip(rect, frame);
                    railElement = element;
                }
            }
            var result = new Layout { Owner = owner, Frame = frame };
            if (!menu.IsEmpty && !caption.IsEmpty && caption.Top <= frame.Top + 10)
            {
                result.MenuEnd = menu.Right + 15;
                int right = caption.Left - 15;
                int height = (int)(caption.Height * .67);
                int y = caption.Top + (caption.Height - height) / 2;
                // Save both anchors even when the current narrow window has no usable gap.
                result.Light = new Bounds(result.MenuEnd, y, right - result.MenuEnd, height);
            }
            if (railElement != null && rail.Width >= 38)
                result.Art = ArtBounds(railElement, rail, out result.RailSafeTop);
            return result.Light.IsEmpty && result.Art.IsEmpty ? null : result;
        }
        catch (ElementNotAvailableException) { }
        catch (COMException) { }
        catch (InvalidOperationException) { }
        return null;
    }

    static Bounds ArtBounds(AutomationElement railElement, Bounds rail, out int safeTop)
    {
        safeTop = rail.Top;
        var buttons = railElement.FindAll(TreeScope.Descendants, new OrCondition(
            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button),
            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Hyperlink),
            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.MenuItem),
            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.TabItem)));
        if (buttons.Count == 0) return Bounds.Empty;

        int top = rail.Top + rail.Height / 2;
        int bottom = rail.Bottom - 12;
        foreach (AutomationElement button in buttons)
        {
            var current = button.Current;
            if (current.IsOffscreen) continue;
            var rect = current.BoundingRectangle;
            if (rect.IsEmpty || rect.Right <= rail.Left || rect.Left >= rail.Right) continue;
            if (rect.Top < top)
            {
                safeTop = Math.Max(safeTop, (int)Math.Ceiling(rect.Bottom) + 14);
                top = Math.Max(top, safeTop);
            }
            else if (rect.Top >= top) bottom = Math.Min(bottom, (int)Math.Floor(rect.Top) - 12);
        }
        if (bottom - top < 110) return Bounds.Empty;
        int height = Math.Min((int)Math.Round(rail.Width * 3.1), bottom - top);
        return Bounds.FromLTRB(rail.Left + 6, bottom - height, rail.Right - 6, bottom);
    }

    static Bounds Clip(Rect rect, Bounds frame)
    {
        return Bounds.Intersect(frame, Bounds.FromLTRB((int)Math.Ceiling(rect.Left), (int)Math.Ceiling(rect.Top),
            (int)Math.Floor(rect.Right), (int)Math.Floor(rect.Bottom)));
    }

    void Hide()
    {
        if (light != null && !light.IsClosed && light.IsVisible) light.Hide();
        if (art != null && !art.IsClosed && art.IsVisible) art.Hide();
    }

    void ResetWindows()
    {
        if (light != null && !light.IsClosed) light.Close();
        if (art != null && !art.IsClosed) art.Close();
        light = art = null;
    }

    public void Dispose()
    {
        refresh.Dispose();
        RemoveHooks();
        ResetWindows();
    }

    sealed class Layout
    {
        public IntPtr Owner;
        public Bounds Frame, Anchor, Light, Art;
        public uint Dpi;
        public int MenuEnd, RailSafeTop;
    }

    sealed class DecorationWindow : Window
    {
        Bounds placed;
        public bool IsClosed { get; private set; }

        public DecorationWindow(IntPtr owner, Brush brush, bool illustration,double intensity,bool animate)
        {
            Title = illustration ? "Codex Dragon Sidebar Art" : "Codex Dragon Top Light";
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            Background = Brushes.Transparent;
            AllowsTransparency = true;
            ShowInTaskbar = false;
            ShowActivated = false;
            Width = Height = 1;
            Opacity = 0;

            new WindowInteropHelper(this).Owner = owner;
            var fill = new Rectangle { Fill = brush, IsHitTestVisible = false };
            if (illustration)
            {
                fill.RadiusX = fill.RadiusY = 10;
                fill.OpacityMask = new LinearGradientBrush(new GradientStopCollection {
                    new GradientStop(Colors.Transparent, 0),
                    new GradientStop(Colors.Black, .13),
                    new GradientStop(Colors.Black, .82),
                    new GradientStop(Colors.Transparent, 1)
                }, new Point(0, 0), new Point(0, 1));
            }
            if(!illustration) {
                fill.Opacity=intensity;
                if(animate && SystemParameters.ClientAreaAnimation) {
                    var sheen=new LinearGradientBrush(new GradientStopCollection {
                        new GradientStop(Colors.Transparent,0),new GradientStop(Color.FromArgb(160,255,242,229),.54),
                        new GradientStop(Colors.Transparent,1)},new Point(0,.5),new Point(1,.45));
                    var move=new TranslateTransform(1.3,0);
                    sheen.RelativeTransform=move;
                    var flash=new Rectangle{Fill=sheen,OpacityMask=brush,Opacity=intensity,IsHitTestVisible=false};
                    var group=new System.Windows.Controls.Grid();
                    group.Children.Add(fill);group.Children.Add(flash);Content=group;
                    Loaded+=delegate { move.BeginAnimation(TranslateTransform.XProperty,
                        new System.Windows.Media.Animation.DoubleAnimation(-1.2,1.2,TimeSpan.FromMilliseconds(980))); };
                } else Content=fill;
            } else Content=fill;
            Closed += delegate { IsClosed = true; };
            SourceInitialized += delegate {
                var handle = new WindowInteropHelper(this).Handle;
                SetWindowLong(handle, -20, GetWindowLong(handle, -20) | 0x080000A0);
            };
        }

        public bool NeedsMove(Bounds bounds)
        {
            return IsVisible && !bounds.IsEmpty && bounds != placed;
        }

        public IntPtr QueueMove(IntPtr batch, Bounds bounds)
        {
            return DeferWindowPos(batch, new WindowInteropHelper(this).Handle, IntPtr.Zero,
                bounds.X, bounds.Y, bounds.Width, bounds.Height, FlagsFor(bounds));
        }

        uint FlagsFor(Bounds bounds)
        {
            return placed.Size == bounds.Size ? MoveFlags | 0x0401 : MoveFlags;
        }

        public void CompleteMove(Bounds bounds)
        {
            bool entering = placed.IsEmpty;
            placed = bounds;
            if (entering)
            {
                Opacity = 1;
                if (SystemParameters.ClientAreaAnimation)
                {
                    var reveal = new System.Windows.Media.Animation.DoubleAnimation(0,1,TimeSpan.FromMilliseconds(210)) {
                        FillBehavior = System.Windows.Media.Animation.FillBehavior.Stop, DecelerationRatio = .65
                    };
                    BeginAnimation(OpacityProperty,reveal);
                }
            }
        }

        public void Place(Bounds bounds)
        {
            if (!IsVisible)
            {
                Opacity = 0;
                placed = Bounds.Empty;
                Show();
            }
            if (bounds != placed &&
                SetWindowPos(new WindowInteropHelper(this).Handle, IntPtr.Zero,
                    bounds.X, bounds.Y, bounds.Width, bounds.Height, FlagsFor(bounds)))
                CompleteMove(bounds);
        }

        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] static extern int GetWindowLong(IntPtr window, int index);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongW")] static extern int SetWindowLong(IntPtr window, int index, int value);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);
    }
}
