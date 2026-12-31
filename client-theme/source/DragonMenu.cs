using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Reuse the same chart and orbit mark as the appearance center. The chart
// is small enough to keep decoded while the tray is resident.
static class DragonArtwork
{
    static readonly Lazy<Bitmap> chart=new Lazy<Bitmap>(delegate {
        using(var stream=typeof(DragonArtwork).Assembly.GetManifestResourceStream("dragon.orbit.png")){
            if(stream==null)return null;
            using(var image=Image.FromStream(stream))return new Bitmap(image);
        }
    });
    internal static void Sky(Graphics g,Rectangle area,bool dark)
    {
        if(area.Width<=0||area.Height<=0)return;
        var left=ColorTranslator.FromHtml(dark?"#151728":"#242545");
        var right=ColorTranslator.FromHtml("#0D1124");
        using(var bg=new LinearGradientBrush(area,left,right,0f))g.FillRectangle(bg,area);
        var art=chart.Value;
        if(art==null)return;
        int w=Math.Max(1,Math.Min((int)(area.Width*.62f),(int)(area.Height*1.55f)));
        var box=new Rectangle(area.Right-w,area.Y,w,area.Height);
        int h=Math.Min(art.Height,Math.Max(1,area.Height*art.Width/w));
        int y=Math.Max(0,Math.Min(art.Height-h,(int)(art.Height*.833f)-h/2));
        g.InterpolationMode=InterpolationMode.HighQualityBicubic;
        g.DrawImage(art,box,0,y,art.Width,h,GraphicsUnit.Pixel);
        float t=(float)w/area.Width;
        var join=Color.FromArgb((int)(left.R*t+right.R*(1-t)),(int)(left.G*t+right.G*(1-t)),(int)(left.B*t+right.B*(1-t)));
        using(var fade=new LinearGradientBrush(area,left,Color.FromArgb(8,join),0f)){
            fade.WrapMode=WrapMode.TileFlipX;
            fade.InterpolationColors=new ColorBlend {
                Colors=new[]{left,join,Color.FromArgb(8,join)},
                Positions=new[]{0f,1f-t,1f}
            };
            g.FillRectangle(fade,area);
        }
    }
    internal static void Mark(Graphics g,int x,int y,float scale)
    {
        var state=g.Save();
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.TranslateTransform(x,y);
        g.ScaleTransform(scale,scale);
        using(var disk=new SolidBrush(Color.FromArgb(98,83,203)))
        using(var orbit=new Pen(Color.FromArgb(206,202,255),1.05f))
        using(var gold=new SolidBrush(Color.FromArgb(255,220,156)))
        using(var star=new GraphicsPath()){
            g.FillEllipse(disk,-15.5f,-15.5f,31,31);
            star.AddBezier(0,-11.5f,1.5f,-3.5f,3.5f,-1.5f,9.5f,0);
            star.AddBezier(9.5f,0,3.5f,1.5f,1.5f,3.5f,0,11.5f);
            star.AddBezier(0,11.5f,-1.5f,3.5f,-3.5f,1.5f,-9.5f,0);
            star.AddBezier(-9.5f,0,-3.5f,-1.5f,-1.5f,-3.5f,0,-11.5f);
            g.FillPath(Brushes.White,star);
            g.RotateTransform(-28);
            g.DrawEllipse(orbit,-18,-6,36,12);
            g.FillEllipse(gold,13.5f,-5,4,4);
        }
        g.Restore(state);
    }
}

sealed class DragonMenu : ContextMenuStrip
{
    sealed class Masthead : ToolStripMenuItem
    {
        public override bool CanSelect { get { return false; } }
        protected override void OnClick(EventArgs e) { }
    }
    readonly Masthead brand = new Masthead { Text = "Codex Dragon", AccessibleRole = AccessibleRole.StaticText };
    readonly ToolStripMenuItem focus,primary, native, previewItem, clientMode, glasses, login, exit;
    static readonly string[] clientModes={"light","dark","system"};
    static readonly string[] clientLabels={"浅色","深色","跟随系统"};
    static readonly string[] clientIcons={"\uE706","\uE708","\uE7F4"};
    readonly MenuArt art;
    string modeText = "", rayText = "", clientText = "";
    float scale;
    Font body, emphasis, title, detail, glyph;
    bool darkMode, highContrast, compact;
    int Px(int n) { return (int)Math.Round(n * scale); }

    string hue="dawn";
    bool quiet;
    public Action FocusAction;
    public Action TasksAction;
    public Action<string> ClientModeAction;
    public void SetLook(string tone,bool paused){
        hue=tone;quiet=paused;
        focus.Checked=paused;
        focus.Text=focus.AccessibleName=paused?"恢复聊天外观":"专注阅读";
        focus.Enabled=FocusAction!=null;
    }
    Action launchNative;
    public Action LaunchNative {
        get { return launchNative; }
        set { launchNative = value; native.Enabled = value != null; }
    }

    public DragonMenu(Action launch, Action<int> settings, Action preview, Action toggle, Action quit)
    {
        art = new MenuArt(this);
        AccessibleName = "Codex Dragon";
        ShowImageMargin = false;
        ShowItemToolTips = false;
        brand.AutoSize = false;
        brand.TextAlign = ContentAlignment.MiddleLeft;
        Items.Add(brand);
        primary = Entry("启动或唤回客户端", "\uE7F4", launch);
        Entry("任务中心", "\uE9D5", delegate{if(TasksAction!=null)TasksAction();});
        native = Entry("从官方入口启动", "\uE8A7", delegate { if (LaunchNative != null) LaunchNative(); });
        LaunchNative = null;
        Items.Add(new ToolStripSeparator());
        focus=Entry("专注阅读","\uE890",delegate{if(FocusAction!=null)FocusAction();});
        Entry("外观设置", "\uE713", () => settings(0));
        clientMode=Entry("Codex 外观","\uE793",null);
        for(int i=0;i<clientModes.Length;i++){
            string mode=clientModes[i];
            var option=new ToolStripMenuItem(clientLabels[i]){
                Name=mode,AccessibleName=clientLabels[i],AccessibleDescription="立即保存到 Codex 桌面端，不更改 Windows 设置。"
            };
            // Keep the old checkmark until the saved file has been read back.
            option.Click+=delegate{if(ClientModeAction!=null)ClientModeAction(mode);};
            clientMode.DropDownItems.Add(option);
        }
        Entry("聊天设计", "\uE8BD", () => settings(8));
        Entry("主题管家", "\uE823", () => settings(9));
        Entry("优化中心", "\uE9D2", () => settings(DragonStudio.OptimizePage));
        Entry("自由搭配", "\uE790", () => settings(10));
        previewItem = Entry("预览片头", "\uE768", preview);
        Items.Add(new ToolStripSeparator());
        glasses = Entry("雷鸟眼镜", null, null);
        login = Entry("随 Windows 登录启动", "\uE7E8", toggle);
        Entry("诊断与维护", "\uE9D9", () => settings(6));
        Items.Add(new ToolStripSeparator());
        exit = Entry("退出龙娘工具", "\uE8BB", quit);
        SetMetrics();
        RefreshGlasses();
        SetClientMode(null);
        UpdateState(false, false, "off");
    }

    ToolStripMenuItem Entry(string text, string icon, Action action)
    {
        var item = new ToolStripMenuItem(text) { Tag = icon, AutoSize = false, AccessibleName=text };
        if (action != null) item.Click += delegate { action(); };
        Items.Add(item);
        return item;
    }

    // A resident tray can move between monitors without the menu being visible.
    [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(Point point, uint flags);
    [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr monitor, int type, out uint x, out uint y);
    static float MonitorScale(Point at)
    {
        try {
            uint x, y;
            if (GetDpiForMonitor(MonitorFromPoint(at, 2), 0, out x, out y) == 0 && x > 0)
                return x / 96f;
        } catch (DllNotFoundException) { } catch (EntryPointNotFoundException) { }
        using (var g = Graphics.FromHwnd(IntPtr.Zero)) return g.DpiX / 96f;
    }

    void SetMetrics()
    {
        var point = Cursor.Position;
        float dpi = MonitorScale(point);
        bool dense = Screen.FromPoint(point).WorkingArea.Height < 700 * dpi;
        bool contrast = SystemInformation.HighContrast;
        if (scale == dpi && compact == dense && highContrast == contrast) return;
        scale = dpi;
        compact = dense;
        highContrast = contrast;
        var previous = body;
        SuspendLayout();
        try {
            FreeDrawingFonts();
            body = new Font("Microsoft YaHei UI", 13.5f * scale, GraphicsUnit.Pixel);
            emphasis = new Font(body, FontStyle.Bold);
            detail = new Font(body.FontFamily, 11.5f * scale, GraphicsUnit.Pixel);
            title = new Font("Segoe UI Semibold", 16.5f * scale, GraphicsUnit.Pixel);
            glyph = new Font("Segoe MDL2 Assets", 15 * scale, GraphicsUnit.Pixel);
            Font = body;
            glasses.DropDown.Font = body;
            StyleMenu(this, Px(contrast?298:272));
            StyleMenu((ToolStripDropDownMenu)clientMode.DropDown,Px(contrast?210:182));
        } finally {
            ResumeLayout(true);
            if (previous != null) previous.Dispose();
        }
    }

    void StyleMenu(ToolStripDropDownMenu menu, int width)
    {
        menu.Font = body;
        menu.ShowImageMargin = false;
        menu.ShowCheckMargin = highContrast;
        menu.Padding = new Padding(Px(6), Px(5), Px(6), Px(5));
        menu.MinimumSize = new Size(width, 0);
        if (highContrast) menu.RenderMode = ToolStripRenderMode.System;
        else menu.Renderer = art;
        foreach (ToolStripItem item in menu.Items) {
            int height = compact ? 29 : 37;
            if (item == brand) height = highContrast ? height : compact ? 53 : 69;
            else if (item == primary) height += 2;
            else if (item is ToolStripSeparator) height = compact ? 7 : 11;
            item.AutoSize = false;
            item.Margin = Padding.Empty;
            item.Size = new Size(width, Px(height));
        }
    }

    void RefreshGlasses()
    {
        rayText = RayPanel.Status;
        var menu = (ToolStripDropDownMenu)glasses.DropDown;
        menu.SuspendLayout();
        try {
            // RayPanel rebuilds all commands according to the current connection.
            while (menu.Items.Count > 0) menu.Items[0].Dispose();
            RayPanel.PopulateMenu(glasses);
            foreach (ToolStripItem item in menu.Items) {
                if (item is ToolStripSeparator) continue;
                item.Tag = item.Text.StartsWith("连接") ? "\uE9A6" :
                           item.Text.StartsWith("暂停") ? "\uE769" :
                           item.Text.StartsWith("恢复") ? "\uE768" : "\uE7E8";
            }
            StyleMenu(menu, Px(196));
        } finally {
            menu.ResumeLayout(true);
        }
        glasses.AccessibleName = "雷鸟眼镜，" + rayText;
        glasses.Text = highContrast ? glasses.AccessibleName : "雷鸟眼镜";
    }

    protected override void OnOpening(CancelEventArgs e)
    {
        SetMetrics();
        RefreshGlasses();
        SetPalette();
        base.OnOpening(e);
    }

    void SetPalette()
    {
        art.Palette(darkMode);
        BackColor = clientMode.DropDown.BackColor = glasses.DropDown.BackColor = highContrast ? SystemColors.Menu : art.Paper;
        ForeColor = clientMode.DropDown.ForeColor = glasses.DropDown.ForeColor = highContrast ? SystemColors.MenuText : art.Text;
    }

    public void SetClientMode(string mode)
    {
        int selected=Array.IndexOf(clientModes,mode);
        clientText=selected<0?"暂不可用":clientLabels[selected];
        clientMode.AccessibleName="Codex 外观，"+clientText;
        clientMode.Text=highContrast?clientMode.AccessibleName:"Codex 外观";
        for(int i=0;i<clientModes.Length;i++){
            var option=(ToolStripMenuItem)clientMode.DropDownItems[i];
            option.Checked=i==selected;
            option.Tag=option.Checked?"\uE73E":clientIcons[i];
        }
        clientMode.Invalidate();
    }

    public void UpdateState(bool dark, bool startup, string mode,bool firstLight=false)
    {
        darkMode = dark;
        login.Checked = startup;
        login.AccessibleName = "随 Windows 登录启动，" + (startup ? "已开启" : "已关闭");
        modeText = mode=="full"?IntroFilms.Title(firstLight):"已关闭";
        previewItem.AccessibleName = "预览片头，" + modeText;
        if(mode!="full")previewItem.AccessibleName+="，仅预览"+IntroFilms.Title(firstLight);
        previewItem.Text = highContrast ? previewItem.AccessibleName : "预览片头";
        SetPalette();
        Invalidate();
    }

    void FreeDrawingFonts()
    {
        if (title != null) title.Dispose();
        if (emphasis != null) emphasis.Dispose();
        if (glyph != null) glyph.Dispose();
        if (detail != null) detail.Dispose();
    }
    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) {
            FreeDrawingFonts();
            if (body != null) body.Dispose();
        }
    }

    sealed class MenuArt : ToolStripRenderer
    {
        readonly DragonMenu owner;
        public Color Paper, Text;
        Color muted, line, hover, accent, disabled, danger, dangerHover, rail;
        int Px(int n) { return owner.Px(n); }
        public MenuArt(DragonMenu owner) { this.owner = owner; }
        public void Palette(bool dark)
        {
            Paper = ColorTranslator.FromHtml(dark ? "#1B1E2E" : "#FFFFFF");
            Text = ColorTranslator.FromHtml(dark ? "#F2F3FC" : "#1D2038");
            muted = ColorTranslator.FromHtml(dark ? "#B3B8D1" : "#626781");
            line = ColorTranslator.FromHtml(dark ? "#35394F" : "#DFE1EF");
            hover = ColorTranslator.FromHtml(dark ? "#383451" : "#EFEDFC");
            accent=DragonBrand.Accent(owner.hue,dark);
            hover=DragonBrand.Blend(Paper,accent,dark?.18:.09);
            disabled = ColorTranslator.FromHtml(dark ? "#757B90" : "#9299B0");
            danger = ColorTranslator.FromHtml(dark ? "#FFA4AB" : "#B5304D");
            dangerHover = ColorTranslator.FromHtml(dark ? "#3D2734" : "#FCEAF0");
            rail = ColorTranslator.FromHtml(dark ? "#62697F" : "#8990A6");
        }

        static void Rounded(Graphics g, Color color, int x, int y, int w, int h, int d)
        {
            using (var path = new GraphicsPath())
            using (var brush = new SolidBrush(color)) {
                path.AddArc(x, y, d, d, 180, 90);
                path.AddArc(x+w-d, y, d, d, 270, 90);
                path.AddArc(x+w-d, y+h-d, d, d, 0, 90);
                path.AddArc(x, y+h-d, d, d, 90, 90);
                path.CloseFigure();
                g.FillPath(brush, path);
            }
        }

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) { e.Graphics.Clear(Paper); }
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            using (var pen = new Pen(line)) e.Graphics.DrawRectangle(pen, 0, 0, e.ToolStrip.Width-1, e.ToolStrip.Height-1);
        }
        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            if (!e.Item.Enabled || !(e.Item.Selected || e.Item.Pressed)) return;
            var state = e.Graphics.Save();
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Rounded(e.Graphics, e.Item == owner.exit ? dangerHover : hover, Px(6), 1,
                    e.Item.Width-Px(12), e.Item.Height-2, Px(13));
            e.Graphics.Restore(state);
        }
        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            int y = e.Item.Height / 2;
            using (var pen = new Pen(line)) e.Graphics.DrawLine(pen, Px(14), y, e.Item.Width-Px(14), y);
        }
        // Keep the WinForms submenu behavior. Paint the disclosure alongside its status.
        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            if (e.Item != owner.glasses && e.Item != owner.clientMode) base.OnRenderArrow(e);
        }

        const TextFormatFlags format = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
            TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis;

        void Header(Graphics g, int w, int h)
        {
            var state = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var box=new Rectangle(Px(7),Px(2),w-Px(14),h-Px(7));
            using(var clip=new GraphicsPath()){
                int d=Px(17);
                clip.AddArc(box.X,box.Y,d,d,180,90);clip.AddArc(box.Right-d,box.Y,d,d,270,90);
                clip.AddArc(box.Right-d,box.Bottom-d,d,d,0,90);clip.AddArc(box.X,box.Bottom-d,d,d,90,90);
                clip.CloseFigure();
                g.SetClip(clip,CombineMode.Intersect);
                DragonArtwork.Sky(g,box,owner.darkMode);
            }
            int y=box.Top+box.Height/2,x=Px(62);
            DragonArtwork.Mark(g,Px(34),y,owner.scale);
            TextRenderer.DrawText(g,owner.brand.Text,owner.title,new Rectangle(x,y-Px(21),w-x,Px(23)),Color.White,format);
            TextRenderer.DrawText(g,(owner.quiet?"专注阅读  ·  ":"外观中心  ·  ")+typeof(DragonMenu).Assembly.GetName().Version.ToString(3),owner.detail,
                new Rectangle(x,y+Px(2),w-x,Px(19)),Color.FromArgb(197,201,229),format);
            g.Restore(state);
        }

        void Switch(Graphics g, int w, int h)
        {
            bool on = owner.login.Checked;
            int x = w-Px(46), y = (h-Px(16))/2;
            var state = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rounded(g, on ? accent : rail, x, y, Px(30), Px(16), Px(16));
            using (var thumb = new SolidBrush(on && owner.darkMode ? Paper : Color.White))
                g.FillEllipse(thumb, x+Px(on ? 16 : 2), y+Px(2), Px(12), Px(12));
            g.Restore(state);
        }

        void Glasses(Graphics g, int h, Color color)
        {
            var state = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TranslateTransform(Px(23), h/2);
            g.ScaleTransform(owner.scale, owner.scale);
            using (var pen = new Pen(color, 1.25f)) {
                pen.LineJoin = LineJoin.Round;
                g.DrawPolygon(pen, new[] { new Point(-8,-3), new Point(-1,-3), new Point(-2,2), new Point(-6,2) });
                g.DrawPolygon(pen, new[] { new Point(8,-3), new Point(1,-3), new Point(2,2), new Point(6,2) });
                g.DrawLine(pen,-1,-2,1,-2);
            }
            g.Restore(state);
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            var item = e.Item;
            int h = item.Height, w = item.Width;
            var g = e.Graphics;
            if (item == owner.brand) { Header(g,w,h); return; }
            var menuItem = item as ToolStripMenuItem;
            if (menuItem == null) { base.OnRenderItemText(e); return; }
            bool selected = item.Selected || item.Pressed;
            bool main = item == owner.primary;
            Color ink = !item.Enabled ? disabled : item == owner.exit && selected ? danger :
                        main || selected ? accent : Text;
            Color icon = !item.Enabled ? disabled : main || selected ? ink : muted;
            if (item == owner.glasses) Glasses(g, h, icon);
            else TextRenderer.DrawText(g, item.Tag as string, owner.glyph,
                       new Rectangle(Px(12),0,Px(22),h),icon,format | TextFormatFlags.HorizontalCenter);
            int right = w-Px(16);
            if (item == owner.login) {
                Switch(g,w,h);
                right -= Px(40);
            } else if (item == owner.glasses || item == owner.previewItem || item == owner.clientMode) {
                string text = item == owner.glasses ? owner.rayText : item == owner.clientMode ? owner.clientText : owner.modeText;
                if (item == owner.glasses || item == owner.clientMode) {
                    var state = g.Save();
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    using (var pen = new Pen(icon, 1.3f * owner.scale)) {
                        int mid = h / 2;
                        g.DrawLines(pen, new[] { new Point(right-Px(6), mid-Px(4)),
                            new Point(right-Px(2),mid), new Point(right-Px(6),mid+Px(4)) });
                    }
                    g.Restore(state);
                    right -= Px(20);
                }
                int left = Px(item == owner.clientMode ? 143 : 116);
                Color hint=selected?accent:muted;
                if(item==owner.glasses){
                    if(text=="已连接")hint=ColorTranslator.FromHtml(owner.darkMode?"#7DE2BD":"#006C55");
                    else if(text=="已暂停")hint=ColorTranslator.FromHtml(owner.darkMode?"#FFDC9C":"#895716");
                    else if(text.StartsWith("连接异常")||text=="协议不兼容")hint=danger;
                }
                TextRenderer.DrawText(g, text, owner.detail, new Rectangle(left,0,right-left,h),
                    hint, format | TextFormatFlags.Right);
                right = left-Px(6);
            } else if (item.OwnerItem == owner.clientMode && selected && !menuItem.Checked) {
                TextRenderer.DrawText(g,"立即设置",owner.detail,new Rectangle(Px(104),0,right-Px(104),h),
                    accent,format | TextFormatFlags.Right);
                right=Px(103);
            }
            TextRenderer.DrawText(g, item.Text, main ? owner.emphasis : owner.body,
                new Rectangle(Px(42),0,right-Px(42),h), ink, format);
        }
    }
}
