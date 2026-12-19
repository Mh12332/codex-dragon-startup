using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

sealed class DragonMenu : ContextMenuStrip
{
    sealed class Masthead : ToolStripMenuItem
    {
        public override bool CanSelect { get { return false; } }
        protected override void OnClick(EventArgs e) { }
    }
    readonly Masthead brand = new Masthead { Text = "Codex Dragon", AccessibleRole = AccessibleRole.StaticText };
    readonly ToolStripMenuItem primary, native, previewItem, glasses, login, exit;
    readonly MenuArt art;
    string modeText = "", rayText = "";
    float scale;
    Font body, emphasis, title, detail, glyph;
    bool darkMode, highContrast, compact;
    int Px(int n) { return (int)Math.Round(n * scale); }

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
        native = Entry("从官方入口启动", "\uE8A7", delegate { if (LaunchNative != null) LaunchNative(); });
        LaunchNative = null;
        Items.Add(new ToolStripSeparator());
        Entry("外观设置", "\uE713", () => settings(0));
        Entry("客户端配色", "\uE790", () => settings(7));
        previewItem = Entry("预览片头", "\uE768", preview);
        Items.Add(new ToolStripSeparator());
        glasses = Entry("雷鸟眼镜", null, null);
        login = Entry("随 Windows 登录启动", "\uE7E8", toggle);
        Entry("诊断与维护", "\uE9D9", () => settings(6));
        Items.Add(new ToolStripSeparator());
        exit = Entry("退出龙娘工具", "\uE8BB", quit);
        SetMetrics();
        RefreshGlasses();
        UpdateState(false, false, "off");
    }

    ToolStripMenuItem Entry(string text, string icon, Action action)
    {
        var item = new ToolStripMenuItem(text) { Tag = icon, AutoSize = false };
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
        bool dense = Screen.FromPoint(point).WorkingArea.Height < 515 * dpi;
        bool contrast = SystemInformation.HighContrast;
        if (scale == dpi && compact == dense && highContrast == contrast) return;
        scale = dpi;
        compact = dense;
        highContrast = contrast;
        var previous = body;
        SuspendLayout();
        try {
            FreeDrawingFonts();
            body = new Font("Microsoft YaHei UI", 13.25f * scale, GraphicsUnit.Pixel);
            emphasis = new Font(body, FontStyle.Bold);
            detail = new Font(body.FontFamily, 11.5f * scale, GraphicsUnit.Pixel);
            title = new Font("Segoe UI Semibold", 16 * scale, GraphicsUnit.Pixel);
            glyph = new Font("Segoe MDL2 Assets", 15 * scale, GraphicsUnit.Pixel);
            Font = body;
            glasses.DropDown.Font = body;
            StyleMenu(this, Px(254));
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
            int height = compact ? 29 : 35;
            if (item == brand) height = compact ? 43 : 54;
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
            StyleMenu(menu, Px(186));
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
        BackColor = glasses.DropDown.BackColor = highContrast ? SystemColors.Menu : art.Paper;
        ForeColor = glasses.DropDown.ForeColor = highContrast ? SystemColors.MenuText : art.Text;
    }

    public void UpdateState(bool dark, bool startup, string mode)
    {
        darkMode = dark;
        login.Checked = startup;
        login.AccessibleName = "随 Windows 登录启动，" + (startup ? "已开启" : "已关闭");
        modeText = mode == "full" ? "完整片头" : mode == "short" ? "日常短片头" :
                   mode == "still" ? "静态淡出" : "片头已关闭";
        previewItem.AccessibleName = "预览片头，" + modeText;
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
            Paper = ColorTranslator.FromHtml(dark ? "#161924" : "#FAFBFF");
            Text = ColorTranslator.FromHtml(dark ? "#F1F2FA" : "#24263B");
            muted = ColorTranslator.FromHtml(dark ? "#B0B5CB" : "#616881");
            line = ColorTranslator.FromHtml(dark ? "#303445" : "#E3E6F1");
            hover = ColorTranslator.FromHtml(dark ? "#2D3048" : "#EBEAFE");
            accent = ColorTranslator.FromHtml(dark ? "#B6ACFF" : "#594BC8");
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
            if (e.Item != owner.glasses) base.OnRenderArrow(e);
        }

        const TextFormatFlags format = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
            TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis;

        void Header(Graphics g, int w, int h)
        {
            var state = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TranslateTransform(Px(26), h/2);
            g.ScaleTransform(owner.scale, owner.scale);
            using (var disk = new LinearGradientBrush(new Rectangle(-17,-17,34,34),
                       Color.FromArgb(130,112,235), Color.FromArgb(67,53,161), 50f))
            using (var orbit = new Pen(Color.FromArgb(198,217,213,255), 1.1f))
            using (var gold = new SolidBrush(Color.FromArgb(255,222,155))) {
                g.FillEllipse(disk, -16, -16, 32, 32);
                g.FillPolygon(Brushes.White, new[] { new Point(0,-11), new Point(3,-3), new Point(9,0),
                    new Point(3,3), new Point(0,11), new Point(-3,3), new Point(-9,0), new Point(-3,-3) });
                g.RotateTransform(-27);
                g.DrawArc(orbit, -19,-6,38,12, 335, 240);
                g.FillEllipse(gold, 15,-5,4,4);
            }
            g.Restore(state);
            int x = Px(50);
            TextRenderer.DrawText(g, owner.brand.Text, owner.title, new Rectangle(x,0,w-x,h), Text, format);
            TextRenderer.DrawText(g, "ASTRA  6.3", owner.detail, new Rectangle(0,0,w-Px(16),h), muted, format | TextFormatFlags.Right);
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
            } else if (item == owner.glasses || item == owner.previewItem) {
                string text = item == owner.glasses ? owner.rayText : owner.modeText;
                if (item == owner.glasses) {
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
                int left = Px(108);
                TextRenderer.DrawText(g, text, owner.detail, new Rectangle(left,0,right-left,h),
                    selected ? accent : muted, format | TextFormatFlags.Right);
                right = left-Px(6);
            }
            TextRenderer.DrawText(g, item.Text, main ? owner.emphasis : owner.body,
                new Rectangle(Px(42),0,right-Px(42),h), ink, format);
        }
    }
}
