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

sealed class RayPanel : Form
{
    static readonly string keyPath=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"OpenRayneo.key");
    static readonly string flag=Path.Combine(Path.GetDirectoryName(keyPath),"CodexDragonBackdrop","rayneo.enabled");
    static readonly System.Threading.EventWaitHandle show=new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.AutoReset,@"Local\Dragon.Rayneo.Show");
    static RayPanel panel;
    static bool dark;
    internal static bool Dark {
        get { return dark; }
        set { if(dark==value)return; dark=value; if(panel!=null)panel.RenderState(); }
    }

    readonly bool owner;
    readonly System.Threading.Mutex gate;
    readonly Timer timer=new Timer{Interval=700};
    readonly Label title=Caption(16,FontStyle.Bold), subtitle=Caption(9.5f), badge=Caption(9.5f,FontStyle.Bold);
    readonly Label summary=Caption(13,FontStyle.Bold), detail=Caption(10), note=Caption(9.5f);
    readonly Label address=Caption(9.5f), fingerprint=Caption(10,FontStyle.Regular,"Consolas");
    readonly Button power=new ActionButton(), pause=new ActionButton();
    readonly Panel stage=new Surface();
    Process child;
    Image qr;
    string state="已关闭", mode="", failure="", activity="", count="", ack="";
    bool paused, pairing;
    Color paper, ink, muted, accent, statusColor, tile;
    float scale;
    bool ShowingCode { get { return qr!=null && state=="等待扫码"; } }
    int Px(int n){return (int)Math.Round(n*scale);}
    static Label Caption(float size, FontStyle style=FontStyle.Regular,string family="Microsoft YaHei UI"){
        return new Label{Font=new Font(family,size,style),BackColor=Color.Transparent,UseMnemonic=false,
            TextAlign=ContentAlignment.MiddleCenter,AutoEllipsis=true};
    }
    static Color Tone(string day,string night,Color contrast){
        return SystemInformation.HighContrast?contrast:ColorTranslator.FromHtml(dark?night:day);
    }
    public static void Boot(bool visible){
        if(visible||File.Exists(flag))Open(visible);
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
        root.DropDownItems.Add(on?"关闭眼镜联动":"开启眼镜联动",null,delegate{
            if(on){if(panel!=null&&panel.child!=null)panel.TogglePower();}
            else{Open();if(panel!=null&&panel.child==null)panel.Start();}
        });
    }
    public static void Open(bool visible=true){
        if(panel==null){
            panel=new RayPanel();
            if(!panel.owner){panel.Dispose();panel=null;show.Set();return;}
            if(File.Exists(flag))panel.Start();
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
        stage.Controls.AddRange(new Control[]{summary,detail,address,fingerprint});
        stage.Paint+=DrawStage;
        Controls.AddRange(new Control[]{title,subtitle,badge,stage,note,power,pause});
        power.TabIndex=0;pause.TabIndex=1;
        power.Click+=delegate{TogglePower();};
        pause.Click+=delegate{TogglePause();};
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
    }
    protected override void WndProc(ref Message m){
        const int WM_DPICHANGED=0x02e0;
        base.WndProc(ref m);
        if(m.Msg==WM_DPICHANGED && scale>0){
            scale=(m.WParam.ToInt32()&65535)/96f;
            Arrange(Screen.FromHandle(Handle).WorkingArea);
        }
    }
    void Arrange(Rectangle work){
        SuspendLayout();
        int w=Math.Min(Px(470),work.Width-SystemInformation.FixedFrameBorderSize.Width*2);
        int h=Math.Min(Px(578),work.Height-SystemInformation.CaptionHeight-SystemInformation.FixedFrameBorderSize.Height*2-Px(12));
        ClientSize=new Size(w,h);
        bool compact=h<Px(470);
        int gap=Px(22), span=w-2*gap, foot=h-Px(compact?52:64);
        title.SetBounds(gap,Px(compact?6:17),span-Px(126),Px(36));
        badge.SetBounds(w-gap-Px(112),Px(compact?8:19),Px(112),Px(30));
        subtitle.SetBounds(gap,Px(compact?41:53),span,Px(24));
        stage.SetBounds(gap,Px(compact?72:92),span,foot-Px(compact?130:164));
        int center=Math.Min(stage.Height/2,stage.Height-Px(102));
        summary.SetBounds(Px(10),center+Px(compact?6:14),span-Px(20),Px(36));
        detail.SetBounds(Px(10),center+Px(compact?42:52),span-Px(20),Px(compact?50:58));
        address.SetBounds(Px(6),stage.Height-Px(77),span-Px(12),Px(23));
        fingerprint.SetBounds(Px(4),stage.Height-Px(55),span-Px(8),Px(42));
        note.SetBounds(gap,foot-Px(compact?52:64),span,Px(compact?46:54));
        int half=(span-Px(12))/2;
        pause.SetBounds(w-gap-half,foot,half,Px(42));
        power.SetBounds(gap,foot,child==null?span:half,Px(42));
        ResumeLayout();
    }

    void RenderState(){
        bool on=child!=null, connected=state=="已连接", problem=failure!=""||state.StartsWith("连接异常")||state=="协议不兼容";
        paper=Tone("#FAFBFF","#161924",SystemColors.Window);
        tile=Tone("#F0F1FC","#222638",SystemColors.Window);
        ink=Tone("#20223B","#F4F4FD",SystemColors.WindowText);
        muted=Tone("#565F7C","#B5BDD3",SystemColors.WindowText);
        accent=Tone("#594BC8","#B6ACFF",SystemColors.WindowText);
        statusColor=problem?Tone("#A12D44","#FF9CB0",SystemColors.WindowText):
            paused?Tone("#8D5700","#F0C680",SystemColors.WindowText):
            connected?Tone("#006C55","#7DE2BD",SystemColors.WindowText):on?accent:muted;
        BackColor=stage.BackColor=paper;
        title.ForeColor=summary.ForeColor=ink;
        detail.ForeColor=note.ForeColor=subtitle.ForeColor=fingerprint.ForeColor=muted;
        address.ForeColor=accent;
        badge.ForeColor=statusColor;
        badge.Text=problem?state:paused?"推送已暂停":state;
        subtitle.Text=ShowingCode?"用 RayneoGenUI 扫码，核对下方地址和 SHA-256 指纹":
            !on?"通过 RayneoGenUI 同步 Codex 任务":mode==""?"正在建立连接…":
            mode+"  ·  "+(paused?state:connected?(count==""?"等待任务":count+" 个任务")+(ack==""?"":"  ·  "+ack):"等待手机连接");
        address.Visible=fingerprint.Visible=ShowingCode;
        summary.Visible=detail.Visible=!ShowingCode;
        if(failure!=""){
            summary.Text="无法继续联动";detail.Text=failure;
        }else if(!on){
            summary.Text="在眼镜上查看任务进度";detail.Text="手机和电脑接入同一可信局域网后，\n开启联动，用 RayneoGenUI 扫码配对。";
        }else if(state=="协议不兼容"){
            summary.Text="手机与网关版本不兼容";detail.Text="请检查 RayneoGenUI 和网关版本后重新连接。";
        }else if(problem){
            summary.Text="正在尝试恢复连接";detail.Text="请确认手机和电脑在同一局域网，\n并检查网关是否正常运行。";
        }else if(paused){
            summary.Text="已暂停推送";detail.Text="连接保持开启，恢复推送后继续同步任务。";
        }else if(connected){
            var parts=activity.Split(new[]{'/'},2);
            summary.Text=String.IsNullOrWhiteSpace(parts[0])?"等待 Codex 任务":parts[0].Trim();
            detail.Text=parts.Length>1?parts[1].Trim():"有新任务时，眼镜将自动显示进度。";
        }else if(mode=="外部网关"){
            summary.Text="请扫描外部网关的二维码";detail.Text="若关闭原扫码窗口，内置网关将自动接管。\n届时请重新扫码。";
        }else{
            summary.Text="正在连接网关";detail.Text="请保持手机和电脑在同一可信局域网。";
        }
        note.Text="眼镜会显示任务进展和结果摘要，每条最多 30 字。\n"+(on?"关闭窗口后联动仍会在后台运行。":"开启后，下次启动龙娘工具时会自动连接。");
        power.Text=on?"关闭联动":failure!=""?"重新开启联动":"开启眼镜联动";
        pause.Text=paused?"恢复推送":"暂停推送";
        pause.Visible=pause.Enabled=on;
        power.Width=on?pause.Width:stage.Width;
        power.ForeColor=on?ink:paper;power.BackColor=on?tile:accent;
        pause.ForeColor=paper;pause.BackColor=accent;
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
            Font=new Font("Microsoft YaHei UI",10,FontStyle.Bold);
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
    void DrawStage(object sender,PaintEventArgs e){
        var g=e.Graphics;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        int w=stage.Width,h=stage.Height;
        using(var r=Round(stage.ClientRectangle,Px(16)))
        using(var b=new SolidBrush(tile))g.FillPath(b,r);
        if(ShowingCode){
            // The bundled QR encoder renders eight pixels per module. Snap the
            // preview to whole modules and keep its white quiet zone intact.
            int room=Math.Min(w-Px(30),h-Px(96));
            if(room<=0)return;
            int modules=Math.Max(1,qr.Width/8);
            int side=room>=modules?room/modules*modules:room;
            int x=(w-side)/2,y=(room-side)/2+Px(13);
            g.InterpolationMode=InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode=PixelOffsetMode.Half;
            g.FillRectangle(Brushes.White,x-2,y-2,side+4,side+4);
            g.DrawImage(qr,new Rectangle(x,y,side,side),0,0,qr.Width,qr.Height,GraphicsUnit.Pixel);
            return;
        }
        // A pair of lenses drawn at device resolution, with an orbit and a four-point star.
        float z=Math.Min(scale,summary.Top/126f);
        if(z<=0)return;
        g.TranslateTransform(w/2f,summary.Top-63*z);
        g.ScaleTransform(z,z);
        using(var line=new Pen(Color.FromArgb(76,accent),1.25f))
        using(var lens=new SolidBrush(Color.FromArgb(34,accent)))
        using(var frame=new Pen(accent,3.2f))
        using(var star=new SolidBrush(accent)){
            var rotation=g.Save();g.RotateTransform(-17);
            g.DrawEllipse(line,-107,-36,214,72);g.DrawEllipse(line,-85,-51,170,102);
            g.Restore(rotation);
            frame.StartCap=frame.EndCap=LineCap.Round;
            foreach(int dir in new[]{1,-1}){
                var mirror=g.Save();g.ScaleTransform(dir,1);
                using(var eye=new GraphicsPath()){
                    eye.AddBezier(5,-8,12,-14,41,-15,50,-11);
                    eye.AddBezier(50,-11,50,10,44,17,34,17);
                    eye.AddBezier(34,17,16,18,7,17,5,-8);
                    g.FillPath(lens,eye);g.DrawPath(frame,eye);
                }
                g.DrawLine(frame,50,-10,55,-10);
                g.Restore(mirror);
            }
            g.DrawBezier(frame,-5,-7,-4,-10,4,-10,5,-7);
            g.FillPolygon(star,new[]{new Point(61,-48),new Point(64,-37),new Point(74,-34),new Point(64,-31),new Point(61,-20),new Point(58,-31),new Point(48,-34),new Point(58,-37)});
            g.FillEllipse(star,-78,10,6,6);
        }
    }

    void TogglePower(){
        if(child==null)Start();
        else{
            Stop();
            try{File.Delete(flag);}
            catch{failure="已停止本次联动，但未能保存关闭设置。\n下次启动工具时可能自动连接。";RenderState();}
        }
    }
    void TogglePause(){
        if(child==null)return;
        try{
            child.StandardInput.WriteLine(paused?"resume":"pause");
            paused=!paused;
            RenderState();
        }catch {Stop("无法与网关通信，请重新开启联动。");}
    }
    void CloseProcess(){
        var p=child;child=null;
        if(p!=null){
            try{p.StandardInput.Close();if(!p.WaitForExit(1300))p.Kill();}catch{}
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
            var info=new ProcessStartInfo(Path.Combine(dir,"node.exe"),"live.mjs"){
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
            p.StandardInput.WriteLine(key);
            Directory.CreateDirectory(Path.GetDirectoryName(flag));File.WriteAllText(flag,"1");
            failure="";state="连接中";RenderState();
        }catch{Stop("请检查 rayneo 目录是否完整，并确认有权保存设置。");}
    }
    static byte[] Hex(string s){var b=new byte[s.Length/2];for(int i=0;i<b.Length;i++)b[i]=Convert.ToByte(s.Substring(i*2,2),16);return b;}
    static string Get(Dictionary<string,string> x,string field){
        string v;return x.TryGetValue(field,out v)&&v!=null?v:"";
    }
    static string FormatFingerprint(string fp){
        if(fp.Length!=64)throw new FormatException();
        var result=new StringBuilder();
        for(int i=0;i<64;i+=8){
            if(i!=0)result.Append(i==32?"\n":" ");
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
                address.Text=x["url"];fingerprint.Text=label;
                pairing=true;state="等待扫码";mode="内置网关";
            }else{
                mode=x["mode"];state=x["state"].Trim();
                activity=Get(x,"detail");count=Get(x,"count");ack=Get(x,"ack");
                if(pairing&&state=="已连接"){pairing=false;Hide();}
            }
            RenderState();
        }catch{
            state="连接异常";RenderState();
            detail.Text="未能读取网关状态，请检查网络或重新开启联动。";
        }
    }
}
