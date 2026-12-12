using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

static class DragonTray
{
    internal const string ToggleEvent = @"Local\CodexDragon.Launcher.Toggle";

    [STAThread]
    static int Main(string[] args)
    {
        if(args.Contains("--shortcuts")){try{Launcher.Create();return 0;}catch(Exception){return 1;}}
        if (args.Contains("--check-assets"))
            return CheckAssets();

        bool launch = args.Contains("--launch");
        bool edit = args.Contains("--settings");
        bool firstInstance;
        using (var gate = new Mutex(true, @"Local\CodexDragon.Launcher", out firstInstance))
        {
            if (!firstInstance)
            {
                if(launch) {
                    var host=NativeWindowApi.CodexHost(IntPtr.Zero);
                    if(host!=null && host.Window!=IntPtr.Zero && NativeWindowApi.SetForegroundWindow(host.Window))return 0;
                    if(host!=null && NativeWindowApi.Restore(host.Pid))return 0;
                }
                if (launch || edit)
                {
                    try { using (var signal = EventWaitHandle.OpenExisting(launch ? @"Local\CodexDragon.Launch" : @"Local\CodexDragon.Studio")) signal.Set(); }
                    catch (WaitHandleCannotBeOpenedException) {
                        // A previous tray build may still own the wallpaper pipe.
                        if(launch) {
                            var active=NativeWindowApi.CodexHost(IntPtr.Zero);
                            if(active!=null && active.Window!=IntPtr.Zero) NativeWindowApi.SetForegroundWindow(active.Window);
                            else NativeWindowApi.OpenStore();
                        } else {
                            NativeWindowApi.SetProcessDpiAwarenessContext(new IntPtr(-4));
                            DragonContext.OfflineStudio();
                        }
                    }
                }
                else if (args.Contains("--toggle"))
                {
                    using (var signal = EventWaitHandle.OpenExisting(ToggleEvent)) signal.Set();
                }
                else
                {
                    try { using (var open = EventWaitHandle.OpenExisting(@"Local\CodexDragon.Appearance")) open.Set(); }
                    catch (WaitHandleCannotBeOpenedException) { MessageBox.Show("请先在旧版托盘中选择退出，再打开新版。","龙娘外观"); }
                }
                return 0;
            }

            NativeWindowApi.SetProcessDpiAwarenessContext(new IntPtr(-4));
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            var context=new DragonContext();
            if(launch) context.OpenCodex();
            if(edit) context.RequestSettings();
            Application.Run(context);
        }
        return 0;
    }
    static int CheckAssets()
    {
        try
        {
            using (var js = typeof(DragonTray).Assembly.GetManifestResourceStream("dragon.wallpaper.js"))
                if (js == null || js.Length == 0) return 1;
            foreach (var path in new[] { DragonContext.StillPath, DragonContext.PortraitPath })
                using (var image = Image.FromFile(path)) { if (image.Width < 1 || image.Height < 1) return 1; }
            using (var file = new BinaryReader(File.OpenRead(DragonContext.IntroPath)))
                if (file.ReadBytes(4).Length != 4 || new string(file.ReadChars(4)) != "ftyp") return 1;
            foreach (var name in new[] { "intro-bgm", "intro-whoosh", "intro-voice-en", "intro-voice-welcome" })
                using (var wav = new BinaryReader(File.OpenRead(Path.Combine(Path.GetDirectoryName(DragonContext.IntroPath), name + ".wav"))))
                {
                    if (new string(wav.ReadChars(4)) != "RIFF") return 1;
                    wav.ReadUInt32();
                    if (new string(wav.ReadChars(4)) != "WAVE") return 1;
                }
            return 0;
        }
        catch (Exception) { return 1; }
    }

}

sealed class DragonContext : ApplicationContext
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    // Retain the value name so existing sign-in startup settings keep working.
    const string RunName = "CodexDragonBackdrop";
    static readonly JavaScriptSerializer Json = new JavaScriptSerializer();
    static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CodexDragonBackdrop");
    static readonly string Config = Path.Combine(Folder, "config.json");
    internal static readonly string IntroPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets", "intro-plate.mp4");
    internal static readonly string StillPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets", "intro-eye.png");
    internal static readonly string PortraitPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets", "intro-portrait.png");
    static readonly TimeSpan StartupWindow = TimeSpan.FromSeconds(25);
    readonly EventWaitHandle toggleSignal = new EventWaitHandle(false, EventResetMode.AutoReset, DragonTray.ToggleEvent);
    readonly System.Windows.Forms.Timer poll = new System.Windows.Forms.Timer { Interval = 750 };
    readonly EventWaitHandle settingsSignal = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\CodexDragon.Appearance");
    readonly EventWaitHandle launchSignal=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\CodexDragon.Launch");
    readonly EventWaitHandle studioSignal=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\CodexDragon.Studio");
    public void RequestSettings(){studioSignal.Set();}
    readonly NotifyIcon tray;
    readonly Icon trayIcon=LoadTrayIcon();
    static Icon LoadTrayIcon()
    {
        try {
            var light=Convert.ToInt32(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","SystemUsesLightTheme",0))==1;
            using(var stream=typeof(DragonTray).Assembly.GetManifestResourceStream(light?"dragon.dark.ico":"dragon.tray.ico"))
            using(var icon=new Icon(stream,SystemInformation.SmallIconSize))return (Icon)icon.Clone();
        }catch(Exception){return Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? (Icon)SystemIcons.Application.Clone();}
    }
    IntPtr associated;
    DateTime lastLaunch;
    DateTime launching;
    string identity="等待窗口";
    readonly ToolStripMenuItem startup = new ToolStripMenuItem("随 Windows 登录启动");
    readonly ToolStripMenuItem status = new ToolStripMenuItem { Enabled = false };
    readonly ToolStripMenuItem wallStatus = new ToolStripMenuItem { Enabled = false };
    readonly ChatWallpaper wallpaper;
    readonly WallpaperSession session;
    ChatWallpaper.Options appearance;
    readonly DateTime watchingSince = DateTime.UtcNow;
    ChromeDecoration chrome;
    VideoIntro intro;
    IntPtr window;
    DateTime hostStarted;
    bool pendingIntro;
    string lastIntro = "等待下次启动 Codex";
    bool configuring;

    public DragonContext()
    {
        wallpaper = new ChatWallpaper(Folder, StillPath);
        session = new WallpaperSession(StillPath, Folder);
        var legacy = ReadPreferences();
        try { appearance = wallpaper.Read(legacy); }
        catch (Exception ex)
        {
            appearance = new ChatWallpaper.Options { Enabled = false, IntroMode = legacy.Animate ? "full" : "off", AudioMode = legacy.SoundEnabled ? "all" : "mute", TopLight = legacy.DecorateChrome };
            lastIntro = "外观配置读取失败 · " + ex.Message;
        }
        session.Update(appearance);
        var menu = new ContextMenuStrip();
        menu.Items.Add("打开 Codex", null, delegate { OpenCodex(); });
        menu.Items.Add("外观设置…", null, delegate { Configure(); });
        menu.Items.Add("预览一次片头", null, delegate { Preview(); });
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(status);
        menu.Items.Add(wallStatus);
        menu.Items.Add(startup);
        startup.Click += delegate { try { ToggleStartup(); } catch (Exception ex) { Warn(ex); } };
        menu.Items.Add("退出龙娘工具", null, delegate { ExitThread(); });
        menu.Opening += delegate { UpdateMenu(); };
        tray = new NotifyIcon { Icon = trayIcon,
            ContextMenuStrip = menu, Text = "Codex 龙娘", Visible = true };
        tray.DoubleClick += delegate { Preview(); };
        poll.Tick += delegate { Tick(); };
        poll.Start();
        Tick();
    }

    void Warn(Exception ex) { tray.ShowBalloonTip(4500, "龙娘外观", ex.Message, ToolTipIcon.Warning); }

    internal static void OfflineStudio()
    {
        var w = new ChatWallpaper(Folder,StillPath);
        try {
            var v=w.Read(ReadPreferences());
            VideoIntro intro=null;
            var panel=new DragonStudio(w,v,()=> "旧版托盘正在运行 · 保存后重启龙娘工具生效", (h,o)=>{
                if(intro!=null && !intro.IsClosed) intro.Close();
                intro=new VideoIntro(IntroPath,PortraitPath,StillPath,h,o.IntroMode=="off"?"full":o.IntroMode,o.AudioMode,true,m=>{},o);
                intro.Open();
            });
            panel.ShowDialog();
            if(intro!=null && !intro.IsClosed)intro.Close();
        }catch(Exception e){MessageBox.Show(e.Message);}
    }

    void Configure()
    {
        if (configuring) return;
        configuring = true;
        try
        {
            var panel = new DragonStudio(wallpaper,appearance,
                () => session.Status+"  ·  "+identity+"\n"+lastIntro,
                (h,o)=>PlayWith(h,o.IntroMode=="off"?"full":o.IntroMode,o.AudioMode,true,o));
            panel.ShowDialog();
            var next=panel.Result;
            if (next == null) return;
            Apply(next);
            tray.ShowBalloonTip(2500, "外观已保存", next.NeedsSession ? session.Status : "已更新窗口外观", ToolTipIcon.Info);
        }
        catch (Exception ex) { Warn(ex); }
        finally { configuring = false; }
    }

    void Apply(ChatWallpaper.Options next)
    {
        if (intro != null && (next.AudioMode != appearance.AudioMode || next.IntroMode == "off")) intro.Mute();
        if (next.IntroMode == "off") { pendingIntro = false; CloseIntro(); }
        associated=IntPtr.Zero;
        appearance = next;
        CloseDecoration();
        session.Update(next);
        Tick();
    }

    public void OpenCodex()
    {
        try
        {
            var host = NativeWindowApi.CodexHost(window);
            if (host != null && host.Window != IntPtr.Zero && NativeWindowApi.SetForegroundWindow(host.Window)) return;
            if (DateTime.UtcNow-launching<TimeSpan.FromSeconds(3)) return;
            launching=DateTime.UtcNow;
            if(host!=null && NativeWindowApi.Restore(host.Pid))return;
            if (host != null || !appearance.NeedsSession || appearance.NativeLaunch) NativeWindowApi.OpenStore();
            else session.Launch();
        }
        catch (Exception ex) { Warn(ex); }
    }

    void Preview()
    {
        var host = NativeWindowApi.CodexHost(window);
        if (host == null || host.Window == IntPtr.Zero)
        {
            Configure();
            return;
        }
        NativeWindowApi.SetForegroundWindow(host.Window);
        pendingIntro = false;
        Play(host.Window, true);
    }

    void Play(IntPtr target, bool preview = false)
    {
        PlayWith(target, appearance.IntroMode == "off" ? "full" : appearance.IntroMode, appearance.AudioMode, preview);
    }

    void PlayPreview(IntPtr target, string mode, string sound)
    {
        PlayWith(target, mode, sound, true);
    }

    void PlayWith(IntPtr target, string mode, string sound, bool preview, ChatWallpaper.Options draft=null)
    {
        CloseIntro();
        try
        {
            if (!System.Windows.SystemParameters.ClientAreaAnimation) mode = "still";
            intro = new VideoIntro(IntroPath, PortraitPath, StillPath, target, mode, sound, preview, message => lastIntro = message, draft ?? appearance);
            if (chrome != null) chrome.Follow(target,true);
            intro.Open();
        }
        catch (Exception ex) { lastIntro = ex.Message; CloseIntro(); Warn(ex); }
    }

    void Tick()
    {
        if (launchSignal.WaitOne(0)) OpenCodex();
        if (settingsSignal.WaitOne(0) || studioSignal.WaitOne(0)) Configure();
        if (toggleSignal.WaitOne(0)) ToggleIntro();
        bool decorate = appearance.TopLight == true;

        var host = NativeWindowApi.CodexHost(window);
        window = host == null ? IntPtr.Zero : host.Window;
        if(window!=associated || (identity=="窗口未关联" && host!=null && session.LaunchedPid==host.Pid && appearance.RepairIcon && window!=IntPtr.Zero)) {
            associated=window;
            identity=ShellIdentity.Check(window,appearance.RepairIcon && host!=null && session.LaunchedPid==host.Pid);
        }
        if (host != null && window != IntPtr.Zero && host.StartedUtc != hostStarted)
        {
            hostStarted = host.StartedUtc;
            pendingIntro = appearance.IntroMode != "off" && hostStarted > watchingSince && DateTime.UtcNow - hostStarted < StartupWindow;
        }
        if (decorate)
        {
            if (chrome == null) chrome = new ChromeDecoration(StillPath, false, appearance.TopLight == true,appearance.Light,appearance.Glint);
            chrome.Follow(window, pendingIntro || (intro != null && !intro.IsClosed));
        }
        poll.Interval = pendingIntro ? 160 : (window == IntPtr.Zero ? 750 : 600);
        if (!pendingIntro) return;
        if (DateTime.UtcNow - hostStarted >= StartupWindow)
        {
            lastIntro = "等待工作区焦点超时";
            pendingIntro = false;
            return;
        }
        if (window == IntPtr.Zero || NativeWindowApi.GetForegroundWindow() != window) return;
        pendingIntro = false;
        var recent=(DateTime.UtcNow-lastLaunch).TotalMinutes < appearance.RepeatMinutes;
        lastLaunch=DateTime.UtcNow;
        if(recent && appearance.IntroMode=="full")PlayWith(window,"short",appearance.AudioMode,false);
        else Play(window);
    }

    void ToggleIntro()
    {
        string previous = appearance.IntroMode;
        appearance.IntroMode = previous == "off" ? "full" : "off";
        try { wallpaper.Save(appearance); }
        catch (Exception ex) { appearance.IntroMode = previous; Warn(ex); return; }
        if (appearance.IntroMode == "off") { pendingIntro = false; CloseIntro(); }
        UpdateMenu();
    }

    void CloseDecoration()
    {
        if (chrome == null) return;
        chrome.Dispose();
        chrome = null;
    }

    void CloseIntro()
    {
        if (intro != null) { intro.Mute(); if (!intro.IsClosed) intro.Close(); }
        intro = null;
    }

    void UpdateMenu()
    {
        status.Text = "片头 · " + lastIntro;
        wallStatus.Text = "壁纸 · " + session.Status;
        using (var key = Registry.CurrentUser.OpenSubKey(RunKey))
            startup.Checked = key != null && key.GetValue(RunName) != null;
    }

    void ToggleStartup()
    {
        using (var key = Registry.CurrentUser.CreateSubKey(RunKey))
        {
            if (key.GetValue(RunName) != null) key.DeleteValue(RunName);
            else key.SetValue(RunName, "\"" + Application.ExecutablePath + "\"");
        }
        UpdateMenu();
    }

    static Preferences ReadPreferences()
    {
        if (!File.Exists(Config)) return new Preferences();
        try { return Json.Deserialize<Preferences>(File.ReadAllText(Config)) ?? new Preferences(); }
        catch (Exception) { return new Preferences(); }
    }

    protected override void ExitThreadCore()
    {
        poll.Dispose();
        session.Dispose();
        CloseDecoration();
        CloseIntro();
        launchSignal.Dispose(); studioSignal.Dispose();
        toggleSignal.Dispose();
        settingsSignal.Dispose();
        tray.Visible = false;
        tray.Dispose();trayIcon.Dispose();
        base.ExitThreadCore();
    }

    public sealed class Preferences
    {
        public bool Animate { get; set; }
        public bool SoundEnabled { get; set; }
        public bool DecorateChrome { get; set; }
        public Preferences()
        {
            Animate = true;
            SoundEnabled = true;
        }

    }
}

static class NativeWindowApi
{
    [StructLayout(LayoutKind.Sequential)]
    struct Rect { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr context);
    [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr window);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr window);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr window, uint command);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window, out int pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern int GetClassName(IntPtr window, System.Text.StringBuilder name, int capacity);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out Rect value, int size);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window, out Rect value);

    public static Rectangle OuterFrame(IntPtr hwnd)
    {
        Rect r;
        return GetWindowRect(hwnd, out r) ? Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom) : Rectangle.Empty;
    }

    public static Rectangle Frame(IntPtr hwnd)
    {
        Rect r;
        if (DwmGetWindowAttribute(hwnd, 9, out r, Marshal.SizeOf(typeof(Rect))) != 0) GetWindowRect(hwnd, out r);
        return Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
    }

    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr hwnd,int command);
    public static bool Restore(int pid){
        try {using(var p=Process.GetProcessById(pid)){
            var h=p.MainWindowHandle;
            if(h==IntPtr.Zero || !IsIconic(h)) return false;
            ShowWindowAsync(h,9);SetForegroundWindow(h);return true;
        }}catch(Exception){return false;}
    }
    public static void OpenStore()
    {
        Process.Start("explorer.exe", @"shell:AppsFolder\OpenAI.Codex_2p2nqsd0c76g0!App");
    }

    static Host cached;
    static IntPtr lastForeground;
    public sealed class Host
    {
        public int Pid;
        public DateTime StartedUtc;
        public IntPtr Window;
    }

    static bool IsWorkspace(IntPtr window, int pid)
    {
        if (window == IntPtr.Zero || !IsWindowVisible(window) || IsIconic(window) || GetWindow(window, 4) != IntPtr.Zero)
            return false;
        int owner;
        if (GetWindowThreadProcessId(window, out owner) == 0 || owner != pid) return false;
        var name = new System.Text.StringBuilder(64);
        GetClassName(window, name, name.Capacity);
        if (name.ToString() != "Chrome_WidgetWin_1") return false;
        var rect = Frame(window);
        return rect.Width >= 480 && rect.Height >= 320;
    }

    public static Host CodexHost(IntPtr previous)
    {
        Host oldest = null;
        IntPtr foreground = GetForegroundWindow();
        bool foregroundChanged = foreground != lastForeground;
        lastForeground = foreground;
        if (cached != null && IsWorkspace(cached.Window, cached.Pid))
        {
            if (IsWorkspace(foreground, cached.Pid)) { cached.Window = foreground; return cached; }
            if (!foregroundChanged || foreground == IntPtr.Zero) return cached;
            int pid;
            GetWindowThreadProcessId(foreground,out pid);
            if (!IsWorkspace(foreground,pid)) return cached;
            try
            {
                using (var active = Process.GetProcessById(pid))
                {
                    if (!active.ProcessName.Equals("ChatGPT",StringComparison.OrdinalIgnoreCase) ||
                        active.MainModule.FileName.IndexOf(@"\WindowsApps\OpenAI.Codex_",StringComparison.OrdinalIgnoreCase)<0)
                        return cached;
                    cached = new Host { Pid=pid, Window=foreground, StartedUtc=active.StartTime.ToUniversalTime() };
                    return cached;
                }
            }
            catch (Exception) { return cached; }
        }
        cached = null;
        foreach (var process in Process.GetProcessesByName("ChatGPT"))
        {
            using (process)
            {
                try
                {
                    if (process.MainModule.FileName.IndexOf(@"\WindowsApps\OpenAI.Codex_", StringComparison.OrdinalIgnoreCase) < 0)
                        continue;
                    var created = process.StartTime.ToUniversalTime();
                    var hwnd = IsWorkspace(foreground, process.Id) ? foreground :
                        IsWorkspace(previous, process.Id) ? previous : process.MainWindowHandle;
                    if (!IsWorkspace(hwnd, process.Id)) hwnd = IntPtr.Zero;
                    if (oldest != null && (hwnd == IntPtr.Zero || hwnd != foreground))
                    {
                        if (oldest.Window == foreground && foreground != IntPtr.Zero) continue;
                        if (hwnd == IntPtr.Zero && oldest.Window != IntPtr.Zero) continue;
                        if ((hwnd == IntPtr.Zero) == (oldest.Window == IntPtr.Zero) && created >= oldest.StartedUtc) continue;
                    }
                    oldest = new Host { Pid = process.Id, StartedUtc = created, Window = hwnd };
                }
                catch (Exception) { }
            }
        }
        cached = oldest;
        return oldest;
    }
}

