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
    readonly string crown,hue;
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
    Bounds trackedFrame;
    uint trackedDpi;
    int frameRevision, probeRevision;
    DateTime nextProbe, lastValidated, lastMove;
    bool focused;
    bool lightSurface;
    internal bool LightSurface {
        set {
            if (lightSurface == value) return;
            lightSurface = value;
            var band = light == null || light.IsClosed ? null : light.Content as CrownBand;
            if (band != null) band.LightSurface = value;
        }
    }

    public ChromeDecoration(string imagePath, bool showArt, bool showLight, int lightLevel=62, bool animate=true,
        string crown="aurora",string hue="dawn")
    {
        this.imagePath = imagePath;
        this.showArt = showArt;
        this.showLight = showLight;
        intensity=Math.Max(0,Math.Min(100,lightLevel))*.01;glint=animate;
        this.crown=CrownArt.Style(crown);this.hue=CrownArt.Hue(hue);
        windowEvent = OnWindowEvent;
        refresh.Tick += delegate { Refresh(); };
        refresh.Start();
    }

    public void Follow(IntPtr window, bool introPlaying)
    {
        // A transient shell window or an unrecognized launcher must not displace a
        // recognized workspace. A candidate becomes the owner only after layout validation.
        candidate = introPlaying ? IntPtr.Zero : window;
        if (introPlaying || (owner != IntPtr.Zero && (!NativeWindowApi.IsWindow(owner) ||
            (candidate == IntPtr.Zero && !CanShow()))))
            Attach(IntPtr.Zero);
        refresh.Enabled = candidate != IntPtr.Zero || owner != IntPtr.Zero;
    }

    void Attach(IntPtr window)
    {
        if (window == owner) return;
        RemoveHooks();
        owner = window;
        layout = null;
        trackedFrame = Bounds.Empty;
        missedLayouts = 0;
        dragging = false;
        focused = false;
        refresh.Interval = 220;
        nextProbe = DateTime.MinValue;
        ResetWindows();
        if (owner == IntPtr.Zero) return;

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
        lastMove = DateTime.UtcNow;
        nextProbe = lastMove.AddMilliseconds(125);
        if (CanShow()) TrackPosition(NativeWindowApi.OuterFrame(owner));
        else Hide();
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
        // Snapping/maximizing can cancel a native move without MOVEEND.
        // Resume probing once the stream of position events has settled.
        if(dragging && (DateTime.UtcNow-lastMove).TotalMilliseconds>650){
            dragging=false;
            refresh.Interval=220;
            nextProbe=DateTime.MinValue;
        }
        var foreground = NativeWindowApi.GetForegroundWindow();
        bool active = owner != IntPtr.Zero && foreground == owner;
        if (active && !focused && (DateTime.UtcNow - lastValidated).TotalSeconds > 2)
            nextProbe = DateTime.MinValue;
        focused = active;
        if (probe != null && probe.IsCompleted)
        {
            var snapshot = probe.Status == TaskStatus.RanToCompletion ? probe.Result : null;
            bool current = probeRevision == frameRevision;
            if (current && !dragging && snapshot != null && snapshot.Owner == candidate &&
                snapshot.Owner == foreground && NativeWindowApi.OuterFrame(snapshot.Owner) == snapshot.Anchor &&
                snapshot.Dpi == GetDpiForWindow(snapshot.Owner))
            {
                Attach(snapshot.Owner);
                missedLayouts = 0;
                bool stable = layout != null && layout.Anchor == snapshot.Anchor &&
                    layout.Light == snapshot.Light && layout.Art == snapshot.Art &&
                    layout.MenuEnd == snapshot.MenuEnd && layout.Dpi == snapshot.Dpi &&
                    layout.Obstructed == snapshot.Obstructed;
                layout = snapshot;
                // Moving or resizing the workspace resets this deadline via
                // WinEvent. A stationary top bar needs fewer full UIA searches.
                lastValidated = DateTime.UtcNow;
                // A maximized Chromium window can expose both the old and new
                // button rows briefly. Confirm a split title before backing off.
                nextProbe = lastValidated.AddMilliseconds(snapshot.Obstructed ? (stable ? 1800 : 260) :
                    !stable ? 500 : !showArt ? 10000 : 1500);
            }
            else if (current && !dragging && snapshot == null && candidate == owner && owner == probeOwner && foreground == owner && ++missedLayouts >= 2)
            {
                layout = null;
                Hide();
            }
            if(!current || snapshot==null)nextProbe=DateTime.UtcNow.AddMilliseconds(!current || missedLayouts==1 ? 120 : 1200);
            probe = null;
        }

        if (CanShow()) TrackPosition(NativeWindowApi.OuterFrame(owner));
        else Hide();

        if (dragging || probe != null || candidate == IntPtr.Zero || candidate != foreground ||
            DateTime.UtcNow < nextProbe) return;
        var target = candidate;
        probeOwner = target;
        var outer = NativeWindowApi.OuterFrame(target);
        if (outer.IsEmpty || NativeWindowApi.IsIconic(target)) return;
        var frame = NativeWindowApi.Frame(target);
        uint dpi = GetDpiForWindow(target);
        if (dpi == 0) return;
        probeRevision=frameRevision;
        probe = Task.Run(() => {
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
        if (layout == null) return;
        if (outer.IsEmpty) { Hide(); return; }
        uint dpi = GetDpiForWindow(owner);
        if(trackedFrame!=outer || trackedDpi!=dpi){
            trackedFrame=outer;trackedDpi=dpi;
            frameRevision++;
            nextProbe=DateTime.UtcNow.AddMilliseconds(125);
        }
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
        return FitTitle(snapshot.Light, snapshot.Anchor, snapshot.Dpi, outer, dpi, snapshot.Obstructed);
    }

    internal static Bounds FitTitle(Bounds light, Bounds old, uint oldDpi, Bounds outer, uint dpi, bool obstructed)
    {
        if (light.IsEmpty || old.IsEmpty || outer.Width <= 0 || outer.Height <= 0 ||
            dpi == 0 || oldDpi == 0) return Bounds.Empty;
        // Extra controls in the middle may reflow on resize. Their anchors
        // are unknown until the next probe, so never paint across stale ones.
        if (obstructed && (old.Size != outer.Size || dpi != oldDpi)) return Bounds.Empty;
        double scale = (double)dpi / oldDpi;
        int x = outer.Left + Pixels((light.Left - old.Left) * scale);
        int right = outer.Right - Pixels((old.Right - light.Right) * scale);
        if (right - x < Pixels(126 * dpi / 96.0)) return Bounds.Empty;
        int y = outer.Top + Pixels((light.Top - old.Top) * scale);
        int height = Pixels(light.Height * scale);
        if (x < outer.Left || right > outer.Right || y < outer.Top || height <= 0 ||
            y + height > outer.Bottom) return Bounds.Empty;
        return new Bounds(x, y, right - x, height);
    }

    // UI Automation coordinates are screen pixels. Retain the entire clear
    // span, even when narrow: FitLight can use it again as the window grows.
    internal static Bounds TitleGap(Bounds frame, Bounds menu, Bounds caption,
        System.Collections.Generic.IList<Bounds> controls, uint dpi, out bool obstructed)
    {
        obstructed = false;
        if (dpi == 0 || frame.Width <= 0 || frame.Height <= 0) return Bounds.Empty;
        menu = Bounds.Intersect(menu, frame);
        caption = Bounds.Intersect(caption, frame);
        double scale = dpi / 96.0;
        if (menu.Width < 1 || menu.Height < 1 || caption.Width < 1 ||
            caption.Top > frame.Top + Pixels(10 * scale) ||
            caption.Height < Pixels(18 * scale) || caption.Height > Pixels(64 * scale) ||
            menu.Top >= caption.Bottom || menu.Bottom <= caption.Top) return Bounds.Empty;

        int pad = Pixels(16 * scale);
        int inset = Math.Max(1, Pixels(4 * scale / 3));
        int y = caption.Top + inset, height = caption.Height - 2 * inset;
        int left = menu.Right + pad, right = caption.Left - pad;
        if (right <= left || height <= 0) return Bounds.Empty;

        var obstacles = new System.Collections.Generic.List<Bounds>();
        foreach (var rect in controls)
        {
            if (rect.Width <= 0 || rect.Height <= 0 || rect.Right <= menu.Right ||
                rect.Left >= caption.Left || rect.Bottom <= y || rect.Top >= y + height) continue;
            obstacles.Add(rect);
        }
        if (obstacles.Count == 0) return new Bounds(left, y, right - left, height);
        obstructed = true;
        obstacles.Sort((a, b) => a.Left.CompareTo(b.Left));
        int center = frame.Left + frame.Width / 2;
        var best = Bounds.Empty;
        for (int i = 0; i <= obstacles.Count && left < right; i++)
        {
            int end = i < obstacles.Count ? Math.Min(right, obstacles[i].Left - pad) : right;
            int width = end - left;
            if (width > best.Width || (width == best.Width && width > 0 &&
                Math.Abs(left + width / 2 - center) < Math.Abs(best.Left + best.Width / 2 - center)))
                best = new Bounds(left, y, width, height);
            if (i < obstacles.Count) left = Math.Max(left, obstacles[i].Right + pad);
        }
        return best;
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
            layer = new DecorationWindow(owner, illustration ? ReadIllustration() : null, illustration, intensity,glint,crown,hue,lightSurface);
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

    static readonly Lazy<Brush> lightBrush = new Lazy<Brush>(() => CreateTopLight(false));
    static readonly Lazy<Brush> dayBrush = new Lazy<Brush>(() => CreateTopLight(true));
    internal static Brush TopLight(bool day=false) { return day ? dayBrush.Value : lightBrush.Value; }

    static Brush CreateTopLight(bool day)
    {
        var band = new Rect(0, 0, 1000, 20);
        var drawing = new DrawingGroup { ClipGeometry = new RectangleGeometry(band) };
        // A darker cut in the crystal on pale surfaces. Keep the original
        // geometry, white highlights and the low-opacity outer glow.
        Func<double,byte,byte,byte,byte,GradientStop> facet = (offset,a,r,g,b) =>
            day ? Stop(offset,a,(byte)(r*.56),(byte)(g*.56),(byte)(b*.82)) : Stop(offset,a,r,g,b);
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
                facet(0, 0, 124, 142, 234), facet(.25, 146, 104, 117, 209),
                facet(.60, 136, 169, 119, 225), facet(.76, 126, 157, 151, 240), facet(1, 0, 133, 151, 239)));
            Face(ink, "M167,18 L367,11 518,11 593,8 816,6 875,4 726,12 546,14 437,14 Z", Refraction(false,
                facet(0, 0, 116, 131, 230), facet(.52, 156, 139, 133, 222),
                facet(.72, 161, 205, 160, 233), facet(1, 0, 153, 156, 242)));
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

    // Chromium can report the *unclipped* bounds of scrolled web buttons
    // underneath the native caption. Only their visible ancestors' intersection
    // can occupy the title strip. Keep actual actions in the row protected.
    internal static Bounds TitleClip(Bounds control, Bounds viewport, Bounds strip)
    {
        return Bounds.Intersect(Bounds.Intersect(control, viewport),strip);
    }
    static Bounds VisibleTitleControl(AutomationElement element, Bounds control, Bounds strip, CacheRequest request)
    {
        var visible=Bounds.Intersect(control,strip);
        for(int depth=0;depth<24 && visible.Width>0 && visible.Height>0;depth++){
            element=TreeWalker.RawViewWalker.GetParent(element,request);
            if(element==null)break;
            var info=element.Cached;
            if(info.ControlType==ControlType.Window || info.ControlType==ControlType.Document)break;
            if(info.IsOffscreen)return Bounds.Empty;
            var bounds=info.BoundingRectangle;
            if(bounds.IsEmpty || bounds.Width<1 || bounds.Height<1)continue;
            visible=TitleClip(visible,Clip(bounds,strip),strip);
        }
        return visible;
    }

    // Collect only geometry. Text labels and content in the workspace are never read.
    static Layout ReadLayout(IntPtr owner, Bounds frame, bool includeRail)
    {
        try
        {
            uint dpi = GetDpiForWindow(owner);
            if (dpi == 0 || frame.Width <= 0 || frame.Height <= 0) return null;
            var root = AutomationElement.FromHandle(owner);
            var types = new System.Collections.Generic.List<System.Windows.Automation.Condition> {
                new PropertyCondition(AutomationElement.ClassNameProperty, "ChromeNodeCaptionButtonContainer")
            };
            foreach (var type in new[] { ControlType.MenuBar, ControlType.MenuItem, ControlType.Button,
                ControlType.Edit, ControlType.ComboBox, ControlType.SplitButton, ControlType.TabItem,
                ControlType.Hyperlink, ControlType.CheckBox, ControlType.RadioButton, ControlType.ToolBar })
                types.Add(new PropertyCondition(AutomationElement.ControlTypeProperty, type));
            if (includeRail) types.Add(new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Group));
            // Keep a reference only for this background pass. Extra ancestor
            // queries are limited to controls protruding into the clear gap.
            var request = new CacheRequest { TreeScope = TreeScope.Element, TreeFilter = Automation.RawViewCondition };
            request.Add(AutomationElement.IsOffscreenProperty);
            request.Add(AutomationElement.BoundingRectangleProperty);
            request.Add(AutomationElement.ControlTypeProperty);
            request.Add(AutomationElement.ClassNameProperty);
            AutomationElementCollection candidates;
            using (request.Activate()) candidates = root.FindAll(TreeScope.Descendants, new OrCondition(types.ToArray()));
            Bounds rail = Bounds.Empty, menu = Bounds.Empty, caption = Bounds.Empty;
            var controls = new System.Collections.Generic.List<Bounds>();
            var possible = new System.Collections.Generic.List<AutomationElement>();
            int rowLimit = frame.Top + Pixels(74 * dpi / 96.0);
            AutomationElement railElement = null;
            foreach (AutomationElement element in candidates)
            {
                var current = element.Cached;
                if (current.IsOffscreen) continue;
                var rect = current.BoundingRectangle;
                if (rect.IsEmpty || rect.Width < 1 || rect.Height < 1) continue;
                if (!includeRail && rect.Top >= rowLimit) continue;
                var type = current.ControlType;
                var css = current.ClassName ?? "";
                if (css == "ChromeNodeCaptionButtonContainer")
                {
                    var box = Clip(rect, frame);
                    if (!box.IsEmpty && (caption.IsEmpty || box.Right > caption.Right ||
                        box.Right==caption.Right && box.Top<caption.Top)) caption = box;
                }
                else if (type == ControlType.MenuBar)
                {
                    var box = Clip(rect, frame);
                    if (!box.IsEmpty && (menu.IsEmpty || box.Top < menu.Top)) menu = box;
                    controls.Add(box);
                }
                else if (rect.Top < rowLimit && type != ControlType.Group &&
                    !(type == ControlType.ToolBar && rect.Width >= frame.Width * .9))
                    possible.Add(element);
                if (includeRail && css.IndexOf("group/sidebar-rail ", StringComparison.Ordinal) == 0 &&
                    Math.Abs(rect.Left - frame.Left) <= 8 && rect.Width <= 120 && rect.Height >= 240)
                {
                    rail = Clip(rect, frame);
                    railElement = element;
                }
            }
            var result = new Layout { Owner = owner, Frame = frame, Anchor = frame, Dpi = dpi };
            if (!menu.IsEmpty && !caption.IsEmpty)
            {
                // Reject a stale caption container from the restored size.
                if(frame.Right-caption.Right>Pixels(20*dpi/96.0))return null;
                var strip=Bounds.FromLTRB(menu.Right,caption.Top,caption.Left,caption.Bottom);
                if(strip.Width>0)foreach(var element in possible){
                    var rect=Clip(element.Cached.BoundingRectangle,frame);
                    if(!rect.IntersectsWith(strip))continue;
                    var visible=VisibleTitleControl(element,rect,strip,request);
                    if(visible.Width>0 && visible.Height>0)controls.Add(visible);
                }
                result.MenuEnd = menu.Right;
                result.Light = TitleGap(frame, menu, caption, controls, dpi, out result.Obstructed);
            }
            if (railElement != null && rail.Width >= 38)
                result.Art = ArtBounds(railElement, rail, out result.RailSafeTop);
            // A recognized but occupied title row must hide an old drawing now.
            return (menu.IsEmpty || caption.IsEmpty) && result.Art.IsEmpty ? null : result;
        }
        catch (ElementNotAvailableException) { }
        catch (ArgumentException) { }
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
        public bool Obstructed;
        public uint Dpi;
        public int MenuEnd, RailSafeTop;
    }

    sealed class DecorationWindow : Window
    {
        Bounds placed;
        public bool IsClosed { get; private set; }

        public DecorationWindow(IntPtr owner, Brush brush, bool illustration,double intensity,bool animate,string crown,string hue,bool lightSurface)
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
            if (illustration)
            {
                var fill = new Rectangle { Fill = brush, IsHitTestVisible = false };
                fill.RadiusX = fill.RadiusY = 10;
                fill.OpacityMask = new LinearGradientBrush(new GradientStopCollection {
                    new GradientStop(Colors.Transparent, 0),
                    new GradientStop(Colors.Black, .13),
                    new GradientStop(Colors.Black, .82),
                    new GradientStop(Colors.Transparent, 1)
                }, new Point(0, 0), new Point(0, 1));
                Content=fill;
            }
            else
            {
                var band=new CrownBand{LightSurface=lightSurface};
                band.Set(crown,hue,intensity);
                Content=band;
                if(animate)Loaded+=delegate { band.Flash(); };
            }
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
