using System;
using System.IO;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Text;
using System.Web.Script.Serialization;
using System.Security.Cryptography;
using System.Collections.Generic;
using System.Runtime.InteropServices;

sealed class RayPanel : Form
{
    static readonly string keyPath=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"OpenRayneo.key");
    static readonly string flag=Path.Combine(Path.GetDirectoryName(keyPath),"CodexDragonBackdrop","rayneo.enabled");
    static readonly System.Threading.EventWaitHandle show=new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.AutoReset,@"Local\Dragon.Rayneo.Show");
    static RayPanel panel;
    static bool dark;
    static string hue="dawn";
    internal static string Hue {
        set { if(value==hue)return;hue=value;if(panel!=null)panel.RenderState(); }
    }
    internal static bool Dark {
        get { return dark; }
        set { if(dark==value)return; dark=value; if(panel!=null)panel.RenderState(); }
    }

    readonly bool owner;
    readonly System.Threading.Mutex gate;
    readonly Timer timer=new Timer{Interval=700};
    readonly Label title=Caption(), subtitle=Caption(), badge=Caption();
    readonly Label summary=Caption(), detail=Caption(), note=Caption();
    readonly Label address=Caption(), fingerprint=Caption();
    readonly Button power=new ActionButton(), pause=new ActionButton();
    readonly Panel stage=new Surface();
    Process child;
    Image qr;
    string state="已关闭", mode="", failure="", activity="", count="", ack="";
    bool paused, pairing;
    Rectangle codeArea;
    Color paper, ink, muted, accent, statusColor, tile, line;
    float scale,fontScale;
    int titleTheme=-1;
    [DllImport("dwmapi")]static extern int DwmSetWindowAttribute(IntPtr h,int attribute,ref int value,int size);
    bool ShowingCode { get { return qr!=null && state=="等待扫码"; } }
    int Px(int n){return (int)Math.Round(n*scale);}
    static Label Caption(){
        return new Label{BackColor=Color.Transparent,UseMnemonic=false,
            TextAlign=ContentAlignment.MiddleCenter,AutoEllipsis=true};
    }
    readonly List<Font> fonts=new List<Font>();
    void Typography(float size, FontStyle style, string family, params Control[] controls){
        var font=new Font(family,size*scale,style,GraphicsUnit.Pixel);
        fonts.Add(font);
        foreach(var control in controls)control.Font=font;
    }
    void ApplyFonts(){
        if(scale==fontScale)return;
        var previous=fonts.ToArray();
        fonts.Clear();
        const string ui="Microsoft YaHei UI";
        Typography(22,FontStyle.Bold,ui,title);
        Typography(17,FontStyle.Bold,ui,summary);
        Typography(13,FontStyle.Bold,ui,badge);
        Typography(13,FontStyle.Regular,ui,subtitle,detail,note,address);
        Typography(14,FontStyle.Regular,"Consolas",fingerprint);
        Typography(14,FontStyle.Bold,ui,power,pause);
        foreach(var font in previous)font.Dispose();
        fontScale=scale;
    }
    static Color Tone(string day,string night,Color contrast){
        return SystemInformation.HighContrast?contrast:ColorTranslator.FromHtml(dark?night:day);
    }
    // Only explicit preferences enable the gateway. An empty or malformed
    // file (e.g. interrupted write) must never opt the user in.
    static string SavedMode(){
        try{
            string value=File.ReadAllText(flag).Trim();
            return value=="1"||value=="paused"?value:"";
        }catch{return "";}
    }
    static void SaveMode(bool pause){
        Directory.CreateDirectory(Path.GetDirectoryName(flag));
        File.WriteAllText(flag,pause?"paused":"1");
    }
    public static void Boot(bool visible){
        if(visible||SavedMode()!="")Open(visible);
    }
    internal static string Status {get{return panel==null?"已关闭":panel.paused?"已暂停":panel.state;}}
    internal static void PopulateMenu(ToolStripMenuItem root){
        root.DropDownItems.Clear();
        bool on=panel!=null&&panel.child!=null;
        root.DropDownItems.Add("连接与扫码…",null,delegate{Open();});
        if(on){
            root.DropDownItems.Add(panel.paused?"恢复推送":"暂停推送",null,delegate{if(panel!=null)panel.TogglePause();});
            root.DropDownItems.Add(new ToolStripSeparator());
        }
        if(!on)root.DropDownItems.Add(panel!=null&&panel.failure!=""?"重新开启联动":"开启眼镜联动",null,delegate{
            Open();if(panel!=null&&panel.child==null)panel.Start();
        });
        if(on || (panel!=null&&File.Exists(flag)))
            root.DropDownItems.Add(on?"关闭眼镜联动":"取消自动开启",null,delegate{if(panel!=null)panel.Disable();});
    }
    public static void Open(bool visible=true){
        if(panel==null){
            panel=new RayPanel();
            if(!panel.owner){panel.Dispose();panel=null;show.Set();return;}
            if(SavedMode()!="")panel.Start();
        }
        if(visible){panel.WindowState=FormWindowState.Normal;panel.Show();panel.Activate();}
    }
    public static void Shutdown(){if(panel!=null){panel.Dispose();panel=null;}}

    RayPanel(){
        gate=new System.Threading.Mutex(true,@"Local\Dragon.Rayneo.Owner",out owner);
        if(!owner)return;
        Text="雷鸟眼镜 · Codex Dragon";
        AutoScaleMode=AutoScaleMode.None;
        StartPosition=FormStartPosition.CenterScreen;
        FormBorderStyle=FormBorderStyle.FixedSingle;
        MaximizeBox=false;
        DoubleBuffered=true;
        KeyPreview=true;
        try{Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);}catch{}
        title.Text="雷鸟眼镜";
        title.TextAlign=subtitle.TextAlign=note.TextAlign=ContentAlignment.MiddleLeft;
        summary.AccessibleRole=AccessibleRole.StaticText;
        badge.AccessibleRole=AccessibleRole.StatusBar;
        stage.AccessibleRole=AccessibleRole.Grouping;
        stage.AccessibleName="连接状态";
        stage.Controls.AddRange(new Control[]{summary,detail,address,fingerprint});
        stage.Paint+=DrawStage;
        Controls.AddRange(new Control[]{title,subtitle,badge,stage,note,power,pause});
        power.TabIndex=0;pause.TabIndex=1;
        power.Click+=delegate{TogglePower();};
        pause.Click+=delegate{if(child==null)Disable();else TogglePause();};
        Resize+=delegate{if(WindowState==FormWindowState.Minimized)Hide();};
        FormClosing+=delegate(object sender,FormClosingEventArgs e){
            if(e.CloseReason==CloseReason.UserClosing || e.CloseReason==CloseReason.TaskManagerClosing){e.Cancel=true;Hide();}
        };
        KeyDown+=delegate(object sender,KeyEventArgs e){if(e.KeyCode==Keys.Escape){e.SuppressKeyPress=true;Hide();}};
        var handle=Handle;
        using(var g=CreateGraphics())scale=g.DpiX/96f;
        Arrange(Screen.FromHandle(handle).WorkingArea);
        RenderState();
        timer.Tick+=delegate{
            if(show.WaitOne(0))Open();
            if(child!=null&&child.HasExited)Stop("网关已经退出，请重新开启联动。");
        };timer.Start();
    }
    protected override void Dispose(bool disposing){
        if(disposing){
            timer.Dispose();
            if(owner&&!IsDisposed){
                CloseProcess();
                if(qr!=null)qr.Dispose();
                gate.ReleaseMutex();
            }
            if(gate!=null)gate.Dispose();
        }
        base.Dispose(disposing);
        if(disposing){foreach(var font in fonts)font.Dispose();fonts.Clear();}
    }
    protected override void WndProc(ref Message m){
        const int WM_DPICHANGED=0x02e0;
        base.WndProc(ref m);
        if(m.Msg==WM_DPICHANGED && scale>0){
            scale=(m.WParam.ToInt32()&65535)/96f;
            Arrange(Screen.FromHandle(Handle).WorkingArea);
        }
    }
    protected override void OnSystemColorsChanged(EventArgs e){
        base.OnSystemColorsChanged(e);
        if(scale>0)RenderState();
    }
    void ArrangeCode(){
        int w=stage.Width,h=stage.Height;
        // On a small display at 175–200% scaling, a vertical layout can
        // squeeze each module to a single pixel. Keep the full fingerprint.
        bool wide=h<Px(240)&&w>=Px(365);
        string digits=fingerprint.Text.Replace(" ","").Replace("\n","").Replace("\r","");
        if(digits.Length==64)fingerprint.Text=FormatFingerprint(digits,wide);
        if(wide){
            int qrWidth=Math.Min(h,w-Px(222));
            codeArea=new Rectangle(Px(9),Px(8),qrWidth-Px(10),h-Px(16));
            int right=w-qrWidth-Px(6);
            address.SetBounds(qrWidth,h/2-Px(52),right,Px(24));
            fingerprint.SetBounds(qrWidth,h/2-Px(26),right,Px(80));
        }else{
            codeArea=new Rectangle(Px(12),Px(12),w-Px(24),h-Px(96));
            address.SetBounds(Px(6),h-Px(77),w-Px(12),Px(23));
            fingerprint.SetBounds(Px(4),h-Px(55),w-Px(8),Px(42));
        }
    }
    void Arrange(Rectangle work){
        SuspendLayout();
        ApplyFonts();
        int w=Math.Min(Px(470),work.Width-SystemInformation.FixedFrameBorderSize.Width*2);
        int h=Math.Min(Px(558),work.Height-SystemInformation.CaptionHeight-SystemInformation.FixedFrameBorderSize.Height*2-Px(12));
        ClientSize=new Size(w,h);
        bool compact=h<Px(470);
        int gap=Px(compact?17:22), span=w-2*gap, foot=h-Px(compact?52:64);
        title.SetBounds(gap,Px(compact?6:17),span-Px(126),Px(36));
        badge.SetBounds(w-gap-Px(108),Px(compact?10:20),Px(108),Px(29));
        subtitle.SetBounds(gap,Px(compact?41:53),span,Px(24));
        int top=Px(compact?72:92),bottom=foot-Px(compact?54:72);
        stage.SetBounds(gap,top,span,Math.Max(1,bottom-top));
        artHeight=Math.Max(0,stage.Height-Px(compact?89:112));
        int center=artHeight;
        summary.SetBounds(Px(10),center+Px(compact?5:10),span-Px(20),Px(34));
        detail.SetBounds(Px(10),center+Px(compact?36:44),span-Px(20),Px(compact?43:48));
        ArrangeCode();
        note.SetBounds(gap+Px(2),bottom,span-Px(4),foot-bottom);
        int half=(span-Px(12))/2;
        pause.SetBounds(w-gap-half,foot,half,Px(42));
        power.SetBounds(gap,foot,child==null&&!File.Exists(flag)?span:half,Px(42));
        ResumeLayout();
        Invalidate(true);
    }

    void RenderState(){
        bool on=child!=null, connected=state=="已连接", problem=failure!=""||state.StartsWith("连接异常")||state=="协议不兼容";
        int night=dark&&!SystemInformation.HighContrast?1:0;
        if(titleTheme!=night){
            titleTheme=night;
            if(DwmSetWindowAttribute(Handle,20,ref night,4)!=0)DwmSetWindowAttribute(Handle,19,ref night,4);
        }
        paper=Tone("#F3F4F9","#10121D",SystemColors.Window);
        tile=Tone("#FFFFFF","#1B1E2E",SystemColors.Window);
        line=Tone("#D9DCEF","#35394F",SystemColors.WindowText);
        ink=Tone("#1D2038","#F2F3FC",SystemColors.WindowText);
        muted=Tone("#626781","#B3B8D1",SystemColors.WindowText);
        accent=SystemInformation.HighContrast?SystemColors.WindowText:DragonBrand.Accent(hue,dark);
        statusColor=problem?Tone("#A12D44","#FF9CB0",SystemColors.WindowText):
            paused?Tone("#8D5700","#F0C680",SystemColors.WindowText):
            connected?Tone("#006C55","#7DE2BD",SystemColors.WindowText):on?accent:muted;
        BackColor=stage.BackColor=paper;
        title.ForeColor=summary.ForeColor=ink;
        detail.ForeColor=note.ForeColor=subtitle.ForeColor=fingerprint.ForeColor=muted;
        address.ForeColor=accent;
        badge.ForeColor=statusColor;
        badge.Text=problem?state:paused?"推送已暂停":state;
        subtitle.Text=ShowingCode?"在 RayneoGenUI 中扫码，核对下方地址和 SHA-256 指纹。":
            !on?"通过 RayneoGenUI 同步 Codex 任务":mode==""?"正在建立连接…":
            mode+"  ·  "+(paused?state:connected?(count==""||count=="0"?"等待任务":count+" 个任务")+(ack==""?"":"  ·  "+ack):"等待手机连接");
        address.Visible=fingerprint.Visible=ShowingCode;
        summary.Visible=detail.Visible=!ShowingCode;
        if(failure!=""){
            summary.Text="无法继续联动";detail.Text=failure;
        }else if(!on){
            summary.Text="在眼镜上查看任务进度";detail.Text="让手机和电脑接入同一可信局域网。\n开启联动后，用 RayneoGenUI 扫码配对。";
        }else if(state=="协议不兼容"){
            summary.Text="手机与网关版本不兼容";detail.Text="请检查 RayneoGenUI 和网关版本后重新连接。";
        }else if(problem){
            summary.Text="正在尝试恢复连接";detail.Text="请确认手机和电脑在同一局域网，\n并检查网关是否正常运行。";
        }else if(paused){
            summary.Text="已暂停推送";detail.Text="已清空简报历史，恢复后继续同步任务。";
        }else if(connected){
            var parts=activity.Split(new[]{'/'},2);
            summary.Text=String.IsNullOrWhiteSpace(parts[0])?"等待 Codex 任务":parts[0].Trim();
            detail.Text=parts.Length>1?parts[1].Trim():"有新任务时，眼镜将自动显示进度。";
        }else if(mode=="外部网关"){
            summary.Text="请扫描外部网关的二维码";detail.Text="若关闭原扫码窗口，内置网关将自动接管。\n届时请重新扫码。";
        }else{
            summary.Text="正在连接网关";detail.Text="请保持手机和电脑在同一可信局域网。";
        }
        bool canDisable=on||File.Exists(flag);
        note.Text=paused?"暂停时不读取会话，恢复后仅推送新的简报。\n重启工具后仍保持暂停。":
            "眼镜会显示任务进展和结果摘要，每条最多 30 字。\n"+(on?"关闭窗口后联动仍会在后台运行。":
            canDisable?"已保留自动开启设置，可在下方取消。":"开启后，下次启动龙娘工具时会自动连接。");
        power.Text=on?"关闭联动":failure!=""?"重新开启联动":"开启眼镜联动";
        pause.Text=!on?"取消自动开启":paused?"恢复推送":"暂停推送";
        pause.Visible=pause.Enabled=canDisable;
        power.Width=canDisable?pause.Width:stage.Width;
        var primary=SystemInformation.HighContrast?SystemColors.Highlight:DragonBrand.Accent(hue,false);
        var primaryText=SystemInformation.HighContrast?SystemColors.HighlightText:Color.White;
        power.ForeColor=on?ink:primaryText;power.BackColor=on?tile:primary;
        pause.ForeColor=on?primaryText:ink;pause.BackColor=on?primary:tile;
        pause.AccessibleDescription=on?(paused?"继续接收新的任务进展和结果":"暂停读取会话并清空简报历史"):"下次启动工具时不再自动连接";
        power.AccessibleDescription=on?"停止连接并取消下次自动开启":"在可信局域网中配对，开启任务同步";
        Invalidate();stage.Invalidate();
    }

    static GraphicsPath Round(Rectangle box,int radius){
        var path=new GraphicsPath();
        int d=radius*2;
        path.AddArc(box.Left,box.Top,d,d,180,90);path.AddArc(box.Right-d,box.Top,d,d,270,90);
        path.AddArc(box.Right-d,box.Bottom-d,d,d,0,90);path.AddArc(box.Left,box.Bottom-d,d,d,90,90);
        path.CloseFigure();return path;
    }
    protected override void OnPaint(PaintEventArgs e){
        base.OnPaint(e);
        if(scale<=0 || SystemInformation.HighContrast)return;
        e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
        using(var shape=Round(badge.Bounds,badge.Height/2))
        using(var fill=new SolidBrush(Color.FromArgb(24,statusColor)))e.Graphics.FillPath(fill,shape);
    }
    sealed class Surface:Panel {public Surface(){DoubleBuffered=true;}}
    sealed class ActionButton:Button {
        public ActionButton(){
            Cursor=Cursors.Hand;FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;
        }
        protected override void OnPaint(PaintEventArgs e){
            if(SystemInformation.HighContrast){base.OnPaint(e);return;}
            var g=e.Graphics;g.Clear(Parent.BackColor);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            using(var path=Round(ClientRectangle,Height/4))
            using(var bg=new SolidBrush(BackColor))
            using(var hover=new SolidBrush(Color.FromArgb(Capture?45:21,ForeColor))){
                g.FillPath(bg,path);
                if(ClientRectangle.Contains(PointToClient(MousePosition)))g.FillPath(hover,path);
            }
            TextRenderer.DrawText(g,Text,Font,ClientRectangle,ForeColor,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
            if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(ClientRectangle,-6,-6),ForeColor,BackColor);
        }
    }
    int artHeight;
    void DrawStage(object sender,PaintEventArgs e){
        var g=e.Graphics;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        int w=stage.Width,h=stage.Height;
        using(var r=Round(new Rectangle(0,0,w-1,h-1),Px(14)))
        using(var b=new SolidBrush(tile))
        using(var outline=new Pen(line,Math.Max(1,scale))){
            g.FillPath(b,r);
            if(!ShowingCode&&artHeight>0&&e.ClipRectangle.Top<artHeight){
                var state=g.Save();
                g.SetClip(r,CombineMode.Intersect);
                var top=new Rectangle(0,0,w,artHeight);
                if(!SystemInformation.HighContrast){
                    DragonArtwork.Sky(g,top,dark);
                    using(var shade=new SolidBrush(Color.FromArgb(140,17,19,45)))g.FillRectangle(shade,top);
                }
                DrawLenses(g,top);
                g.Restore(state);
            }
            g.DrawPath(outline,r);
        }
        if(ShowingCode){
            // The bundled QR encoder renders eight pixels per module. Snap the
            // preview to whole modules and keep its white quiet zone intact.
            int room=Math.Min(codeArea.Width,codeArea.Height);
            if(room<=0)return;
            int modules=Math.Max(1,qr.Width/8);
            int side=room>=modules?room/modules*modules:room;
            int x=codeArea.X+(codeArea.Width-side)/2,y=codeArea.Y+(codeArea.Height-side)/2;
            g.InterpolationMode=InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode=PixelOffsetMode.Half;
            g.FillRectangle(Brushes.White,x-2,y-2,side+4,side+4);
            g.DrawImage(qr,new Rectangle(x,y,side,side),0,0,qr.Width,qr.Height,GraphicsUnit.Pixel);
        }
    }
    void DrawLenses(Graphics g,Rectangle area){
        // A pair of lenses drawn at device resolution, with an orbit and a four-point star.
        float z=Math.Min(area.Width/265f,Math.Min(1.2f*scale,area.Height/149f));
        if(z<=0)return;
        g.TranslateTransform(area.Width/2f,area.Height/2f);
        g.ScaleTransform(z,z);
        var rim=SystemInformation.HighContrast?ink:Color.FromArgb(227,223,255);
        var glint=SystemInformation.HighContrast?ink:Color.FromArgb(255,220,156);
        using(var orbit=new Pen(Color.FromArgb(96,rim),.85f))
        using(var lens=new LinearGradientBrush(new Rectangle(-50,-20,100,40),
            Color.FromArgb(115,178,163,255),Color.FromArgb(38,117,99,235),74f))
        using(var frame=new Pen(rim,2.7f))
        using(var star=new SolidBrush(glint)){
            var rotation=g.Save();g.RotateTransform(-17);
            g.DrawEllipse(orbit,-111,-36,222,72);g.DrawEllipse(orbit,-85,-51,170,102);
            g.FillEllipse(star,-99,-19,5,5);
            g.Restore(rotation);
            frame.StartCap=frame.EndCap=LineCap.Round;
            foreach(int dir in new[]{1,-1}){
                var mirror=g.Save();g.ScaleTransform(dir,1);
                using(var eye=new GraphicsPath()){
                    eye.AddBezier(5,-8,12,-14,41,-15,50,-11);
                    eye.AddBezier(50,-11,50,10,44,17,34,17);
                    eye.AddBezier(34,17,16,18,7,17,5,-8);
                    if(!SystemInformation.HighContrast)g.FillPath(lens,eye);
                    g.DrawPath(frame,eye);
                    g.DrawLine(orbit,16,5,22,-3);
                    g.DrawLine(orbit,20,5,24,0);
                }
                g.DrawLine(frame,50,-10,55,-10);
                g.Restore(mirror);
            }
            g.DrawBezier(frame,-5,-7,-4,-10,4,-10,5,-7);
            g.FillPolygon(star,new[]{new Point(61,-48),new Point(64,-37),new Point(74,-34),new Point(64,-31),new Point(61,-20),new Point(58,-31),new Point(48,-34),new Point(58,-37)});
            g.FillEllipse(star,-62,52,4,4);
            g.FillEllipse(star,91,22,3,3);
            g.FillEllipse(star,-68,-36,2.5f,2.5f);
            g.FillEllipse(star,-15,-42,2,2);
        }
    }

    void TogglePower(){
        if(child==null)Start();else Disable();
    }
    void Disable(){
        Stop();
        try{File.Delete(flag);}
        catch{failure="已停止本次联动，但未能保存关闭设置。\n下次启动工具时可能自动连接。";state="连接异常";}
        RenderState();
    }
    void TogglePause(){
        if(child==null)return;
        try{
            SaveMode(!paused);
            child.StandardInput.WriteLine(paused?"resume":"pause");
            paused=!paused;
            activity=count=ack="";
            RenderState();
        }catch {Stop("无法保存推送状态或与网关通信，联动已停止。\n请检查文件权限和自动开启设置。");}
    }
    void CloseProcess(){
        var p=child;child=null;
        if(p!=null){
            try{p.StandardInput.Close();}catch{}
            try{if(!p.WaitForExit(1300))p.Kill();}catch{}
            p.Dispose();
        }
    }
    void Stop(string error=""){
        CloseProcess();
        if(qr!=null){qr.Dispose();qr=null;}
        address.Text=fingerprint.Text=mode=activity=count=ack="";
        failure=error;
        state=error==""?"已关闭":"连接异常";
        pairing=paused=false;
        RenderState();
    }
    void Start(){
        try{
            var dir=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"rayneo");
            if(!File.Exists(Path.Combine(dir,"progress-bridge.mjs")))
                throw new FileNotFoundException();
            paused=SavedMode()=="paused";
            var info=new ProcessStartInfo(Path.Combine(dir,"node.exe"),paused?"live.mjs --paused":"live.mjs"){
                WorkingDirectory=dir,UseShellExecute=false,CreateNoWindow=true,
                RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8};
            var p=new Process{StartInfo=info};
            p.OutputDataReceived+=delegate(object o,DataReceivedEventArgs e){
                if(e.Data==null||!e.Data.StartsWith("{"))return;
                try{BeginInvoke(new Action(delegate{if(child==p)Receive(e.Data);}));}catch{}
            };
            child=p;p.Start();p.BeginOutputReadLine();p.BeginErrorReadLine();
            string key="";
            try{key=Encoding.Unicode.GetString(ProtectedData.Unprotect(Hex(File.ReadAllText(keyPath).Trim()),null,DataProtectionScope.CurrentUser));}catch{}
            SaveMode(paused);
            p.StandardInput.WriteLine(key);
            failure="";state="连接中";RenderState();
        }catch{Stop("请检查 rayneo 目录是否完整，并确认有权保存设置。");}
    }
    static byte[] Hex(string s){var b=new byte[s.Length/2];for(int i=0;i<b.Length;i++)b[i]=Convert.ToByte(s.Substring(i*2,2),16);return b;}
    static string Get(Dictionary<string,string> x,string field){
        string v;return x.TryGetValue(field,out v)&&v!=null?v:"";
    }
    static string FormatFingerprint(string fp,bool narrow=false){
        if(fp.Length!=64)throw new FormatException();
        var result=new StringBuilder();
        for(int i=0;i<64;i+=8){
            if(i!=0)result.Append(i%(narrow?16:32)==0?"\n":" ");
            result.Append(fp.Substring(i,8));
        }
        return result.ToString();
    }
    void Receive(string line){
        try{
            var x=new JavaScriptSerializer().Deserialize<Dictionary<string,string>>(line);
            if(x.ContainsKey("error")){Stop(x["error"]);return;}
            if(x.ContainsKey("key")){
                var bytes=ProtectedData.Protect(Encoding.Unicode.GetBytes(x["key"]),null,DataProtectionScope.CurrentUser);
                File.WriteAllText(keyPath,BitConverter.ToString(bytes).Replace("-","").ToLowerInvariant());
                var label=FormatFingerprint(x["fp"]);
                using(var ms=new MemoryStream(Convert.FromBase64String(x["png"])))
                using(var img=Image.FromStream(ms)){
                    var old=qr;qr=new Bitmap(img);
                    if(old!=null)old.Dispose();
                }
                address.Text=x["url"];fingerprint.Text=label;ArrangeCode();
                pairing=true;state="等待扫码";mode="内置网关";
            }else{
                string nextMode=x["mode"],nextState=x["state"].Trim();
                string nextActivity=paused?"":Get(x,"detail"),nextCount=paused?"":Get(x,"count"),nextAck=paused?"":Get(x,"ack");
                if(nextMode==mode&&nextState==state&&nextActivity==activity&&nextCount==count&&nextAck==ack)return;
                mode=nextMode;state=nextState;
                activity=nextActivity;count=nextCount;ack=nextAck;
                if(pairing&&state=="已连接"){pairing=false;Hide();}
            }
            RenderState();
        }catch{
            state="连接异常";RenderState();
            detail.Text="未能读取网关状态，请检查网络或重新开启联动。";
        }
    }
}
