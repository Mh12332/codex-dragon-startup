using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

sealed class DragonMenu : ContextMenuStrip
{
    readonly ToolStripLabel brand = new ToolStripLabel("Codex Dragon");
    readonly ToolStripMenuItem login;
    readonly MenuArt art;
    readonly float scale;
    int Px(int n) { return (int)Math.Round(n*scale); }

    public DragonMenu(Action launch, Action<int> settings, Action preview, Action toggle, Action quit)
    {
        using (var g=Graphics.FromHwnd(IntPtr.Zero)) scale=g.DpiX/96f;
        Font = new Font("Microsoft YaHei UI", 10f);
        ShowImageMargin=false;
        ShowCheckMargin=false;
        Padding=new Padding(Px(6),Px(6),Px(6),Px(6));
        art=new MenuArt(scale);
        if(!SystemInformation.HighContrast) Renderer=art;
        MinimumSize=new Size(Px(246),0);
        brand.AutoSize=false;
        brand.Size=new Size(Px(234),Px(46));
        brand.TextAlign=ContentAlignment.MiddleLeft;
        Items.Add(brand);
        Items.Add(new ToolStripSeparator());
        Entry("启动或唤回 Codex","\uE8A7",launch);
        Entry("外观设置","\uE713",()=>settings(0));
        Entry("客户端配色","\uE790",()=>settings(7));
        Entry("预览片头","\uE768",preview);
        Items.Add(new ToolStripSeparator());
        login=Entry("随 Windows 登录启动","\uE7E8",toggle);
        Entry("诊断与维护","\uE9D9",()=>settings(6));
        Items.Add(new ToolStripSeparator());
        Entry("退出龙娘工具","\uE8BB",quit);
    }

    ToolStripMenuItem Entry(string text,string icon,Action action)
    {
        var item=new ToolStripMenuItem(text){Tag=icon,AutoSize=false,Size=new Size(Px(234),Px(36))};
        item.Click+=delegate { action(); };
        Items.Add(item);
        return item;
    }

    public void UpdateState(bool dark,bool startup,string mode)
    {
        login.Checked=startup;
        login.AccessibleName="随 Windows 登录启动，"+(startup?"已开启":"已关闭");
        if (SystemInformation.HighContrast) {login.Text=login.AccessibleName;return;}
        art.Palette(dark);
        BackColor=art.Paper;
        ForeColor=art.Text;
        brand.Tag=mode=="full"?"完整片头":mode=="short"?"日常短片头":mode=="still"?"静态淡出":"片头已关闭";
        Invalidate();
    }

    sealed class MenuArt : ToolStripRenderer
    {
        readonly float scale;
        public Color Paper,Text;
        Color muted,line,hover,accent;
        public MenuArt(float scale) { this.scale=scale; Palette(false); }
        int Px(int n) { return (int)Math.Round(n*scale); }
        public void Palette(bool dark)
        {
            Paper=ColorTranslator.FromHtml(dark?"#202132":"#FCFBFF");
            Text=ColorTranslator.FromHtml(dark?"#F2F1FC":"#282841");
            muted=ColorTranslator.FromHtml(dark?"#BDBBD2":"#666583");
            line=ColorTranslator.FromHtml(dark?"#3D3E53":"#E7E5F1");
            hover=ColorTranslator.FromHtml(dark?"#37354D":"#ECE8FA");
            accent=ColorTranslator.FromHtml(dark?"#C1B2FF":"#6445B1");
        }
        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) { e.Graphics.Clear(Paper); }
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            using(var pen=new Pen(line))e.Graphics.DrawRectangle(pen,0,0,e.ToolStrip.Width-1,e.ToolStrip.Height-1);
        }
        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            if(!e.Item.Selected) return;
            int w=e.Item.Width-1,h=e.Item.Height-1,r=Px(14);
            using(var path=new GraphicsPath())
            using(var brush=new SolidBrush(hover))
            {
                path.AddArc(0,0,r,r,180,90);path.AddArc(w-r,0,r,r,270,90);
                path.AddArc(w-r,h-r,r,r,0,90);path.AddArc(0,h-r,r,r,90,90);
                path.CloseFigure();
                var state=e.Graphics.Save();
                e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
                e.Graphics.FillPath(brush,path);
                e.Graphics.Restore(state);
            }
        }
        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            int y=e.Item.Height/2;
            using(var pen=new Pen(line))e.Graphics.DrawLine(pen,Px(10),y,e.Item.Width-Px(10),y);
        }
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            var item=e.Item;
            int h=item.Height,w=item.Width;
            var flags=TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding;
            if(item is ToolStripLabel)
            {
                using(var title=new Font(item.Font,FontStyle.Bold))
                using(var small=new Font(item.Font.FontFamily,8.75f))
                {
                    TextRenderer.DrawText(e.Graphics,item.Text,title,new Rectangle(Px(12),0,w-Px(24),h),Text,flags);
                    TextRenderer.DrawText(e.Graphics,(string)item.Tag,small,new Rectangle(0,0,w-Px(12),h),accent,flags|TextFormatFlags.Right);
                }
                return;
            }
            using(var glyph=new Font("Segoe MDL2 Assets",11f))
            {
                TextRenderer.DrawText(e.Graphics,(string)item.Tag,glyph,new Rectangle(Px(11),0,Px(19),h),item.Selected?accent:muted,flags|TextFormatFlags.HorizontalCenter);
                if(((ToolStripMenuItem)item).Checked)
                    TextRenderer.DrawText(e.Graphics,"\uE73E",glyph,new Rectangle(w-Px(33),0,Px(22),h),accent,flags|TextFormatFlags.HorizontalCenter);
            }
            TextRenderer.DrawText(e.Graphics,item.Text,item.Font,new Rectangle(Px(42),0,w-Px(75),h),Text,flags);
        }
    }
}
