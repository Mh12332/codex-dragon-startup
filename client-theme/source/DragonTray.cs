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

[assembly: System.Reflection.AssemblyVersion("2.3.1.0")]
[assembly: System.Reflection.AssemblyFileVersion("2.3.1.0")]
[assembly: System.Reflection.AssemblyProduct("Codex Dragon")]

static class DragonTray
{
    internal const string GlassesEvent = @"Local\CodexDragon.Rayneo";
    internal const string ToggleEvent = @"Local\CodexDragon.Launcher.Toggle";
    internal const string LaunchEvent = @"Local\CodexDragon.Launch";
    internal const string SettingsEvent = @"Local\CodexDragon.Studio";

    [STAThread]
    static int Main(string[] args)
    {
        if(args.Contains("--shortcuts")){try{Launcher.Create();return 0;}catch(Exception){return 1;}}
        if (args.Contains("--check-assets"))
            return CheckAssets();

        try {
            if(args.Contains("--skydive")){ClientEntry.OpenSky();return 0;}
            if(args.Contains("--client-update")){ClientEntry.Updates();return 0;}
            if(args.Contains("--native")){ClientEntry.OpenNative();return 0;}
        } catch(Exception ex) { MessageBox.Show(ex.Message,"Codex Dragon");return 1; }
        bool glasses=args.Contains("--rayneo");
        var action = Startup.Parse(args);
        bool firstInstance;
        using (var gate = new Mutex(true, @"Local\CodexDragon.Launcher", out firstInstance))
        {
            if (!firstInstance) return Forward(action,glasses);

            NativeWindowApi.SetProcessDpiAwarenessContext(new IntPtr(-4));
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            var context=new DragonContext();
            RayPanel.Boot(glasses);
            if (action == StartupAction.Launch) context.OpenCodex();
            if (action == StartupAction.Settings) context.RequestSettings();
            if (action == StartupAction.Toggle) context.RequestToggle();
            Application.Run(context);
        }
        return 0;
    }

    static int Forward(StartupAction action,bool glasses)
    {
        if (!glasses && action == StartupAction.Tray) return 0;
        string name = glasses ? GlassesEvent : action == StartupAction.Launch ? LaunchEvent :
                      action == StartupAction.Toggle ? ToggleEvent : SettingsEvent;
        // The first instance acquires the mutex before creating its events.
        // Let it own activation and playback even if a window already exists.
        for (int attempt = 0; attempt < 40; ++attempt)
        {
            EventWaitHandle signal;
            if (EventWaitHandle.TryOpenExisting(name, out signal))
            {
                using (signal)
                {
                    NativeWindowApi.AllowTrayActivation();
                    signal.Set();
                }
                return 0;
            }
            Thread.Sleep(40);
        }
        if (action == StartupAction.Settings)
        {
            NativeWindowApi.SetProcessDpiAwarenessContext(new IntPtr(-4));
            DragonContext.OfflineStudio();
        }
        else if (action == StartupAction.Launch)
        {
            try { if (!NativeWindowApi.Activate(NativeWindowApi.CodexHost(IntPtr.Zero))) NativeWindowApi.OpenStore(); }
            catch(Exception ex){ MessageBox.Show(ex.Message,"Codex Dragon");return 1; }
        }
        else return 1;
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
            ThemeFile.Validate(DragonContext.AstraPath);
            using (var file = new BinaryReader(File.OpenRead(DragonContext.IntroPath)))
                if (file.ReadBytes(4).Length != 4 || new string(file.ReadChars(4)) != "ftyp") return 1;
            foreach (var name in new[] { "intro-bgm", "intro-whoosh", "intro-voice-en" })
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
    internal static readonly string AstraPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets", "Astra.mp4");
    internal static readonly string StillPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets", "intro-eye.png");
    internal static readonly string PortraitPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets", "intro-portrait.png");
    readonly Stopwatch clock = Stopwatch.StartNew();
    readonly IntroSchedule schedule = new IntroSchedule(DateTime.UtcNow);
    readonly EventWaitHandle glassesSignal = new EventWaitHandle(false, EventResetMode.AutoReset, DragonTray.GlassesEvent);
    readonly EventWaitHandle toggleSignal = new EventWaitHandle(false, EventResetMode.AutoReset, DragonTray.ToggleEvent);
    readonly System.Windows.Forms.Timer poll = new System.Windows.Forms.Timer { Interval = 750 };
    readonly EventWaitHandle settingsSignal = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\CodexDragon.Appearance");
    readonly EventWaitHandle launchSignal=new EventWaitHandle(false,EventResetMode.AutoReset,DragonTray.LaunchEvent);
    readonly EventWaitHandle studioSignal=new EventWaitHandle(false,EventResetMode.AutoReset,DragonTray.SettingsEvent);
    readonly Control dispatcher = new Control();
    readonly RegisteredWaitHandle launchWait;
    bool exiting;
    public void RequestSettings(){studioSignal.Set();}
    public void RequestToggle(){toggleSignal.Set();}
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
    string identity="等待窗口";
    readonly DragonMenu menu;
    readonly ChatWallpaper wallpaper;
    readonly WallpaperSession session;
    ChatWallpaper.Options appearance;
    ChromeDecoration chrome;
    VideoIntro intro;
    IntPtr window;
    string lastIntro = "等待下次启动 Codex";
    DragonStudio settingsWindow;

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
        menu = new DragonMenu(OpenCodex, page => Configure(page), Preview,
            delegate { try { ToggleStartup(); } catch (Exception ex) { Warn(ex); } },
            delegate { ExitThread(); });
        RayPanel.Dark=appearance.DarkStudio;
        menu.LaunchNative=()=>RunEntry(ClientEntry.OpenNative);
        menu.Opening += delegate { UpdateMenu(); };
        tray = new NotifyIcon { Icon = trayIcon,
            ContextMenuStrip = menu, Text = "Codex 龙娘", Visible = true };
        tray.MouseDoubleClick += delegate(object sender,MouseEventArgs e) { if(e.Button==MouseButtons.Left) OpenCodex(); };
        MigrateLogin();
        dispatcher.CreateControl();
        launchWait = ThreadPool.RegisterWaitForSingleObject(launchSignal, delegate {
            try { dispatcher.BeginInvoke(new Action(() => { if (!exiting) OpenCodex(); })); }
            catch (InvalidOperationException) { } // Closing the tray.
        }, null, Timeout.Infinite, false);
        poll.Tick += delegate { Tick(); };
        poll.Start();
        Tick();
    }

    void RunEntry(Action action)
    {
        try { action(); }
        catch(Exception ex){Warn(ex);}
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

    void Configure(int page = -1)
    {
        if (settingsWindow != null)
        {
            if (page >= 0) settingsWindow.Build(page);
            if (settingsWindow.WindowState == System.Windows.WindowState.Minimized)
                settingsWindow.WindowState = System.Windows.WindowState.Normal;
            settingsWindow.Activate();
            return;
        }
        try
        {
            settingsWindow = new DragonStudio(wallpaper,appearance,
                () => WallpaperStatus+"  ·  "+identity+"\n"+lastIntro,
                (h,o)=>PlayWith(h,o.IntroMode=="off"?"full":o.IntroMode,o.AudioMode,true,o));
            settingsWindow.LaunchWorkspace = OpenCodex;
            if (page > 0) settingsWindow.Build(page);
            settingsWindow.ShowDialog();
            var next=settingsWindow.Result;
            if (next == null) return;
            Apply(next);
            tray.ShowBalloonTip(2500, "外观已保存", settingsWindow.ColorsSaved ?
                "已更新 Codex 配色。若未刷新，请重新打开客户端。" :
                next.NeedsSession ? WallpaperStatus : "已更新窗口外观", ToolTipIcon.Info);
        }
        catch (Exception ex) { Warn(ex); }
        finally { settingsWindow = null; }
    }

    void Apply(ChatWallpaper.Options next)
    {
        if (intro != null && (next.AudioMode != appearance.AudioMode || next.IntroMode == "off")) intro.Mute();
        if (next.IntroMode == "off") { schedule.Cancel(); CloseIntro(); }
        associated=IntPtr.Zero;
        appearance = next;
        RayPanel.Dark=next.DarkStudio;
        UpdateMenu();
        CloseDecoration();
        session.Update(next);
        Tick();
    }

    public void OpenCodex()
    {
        try
        {
            var host = NativeWindowApi.CodexHost(window, true);
            if (!schedule.Request(clock.ElapsedMilliseconds, appearance.IntroMode != "off", Playing,
                host == null ? (DateTime?)null : host.StartedUtc)) return;
            if (schedule.Pending) lastIntro = "龙娘启动 · 等待工作区";
            poll.Interval = 100;
            if (NativeWindowApi.Activate(host)) return;
            if (host != null || !appearance.NeedsSession) NativeWindowApi.OpenStore();
            else session.Launch();
        }
        catch (Exception ex) { schedule.Cancel(); lastIntro = ex.Message; Warn(ex); }
    }

    bool Playing { get { return intro != null && !intro.IsClosed; } }

    void Preview()
    {
        var host = NativeWindowApi.CodexHost(window);
        if (host == null || host.Window == IntPtr.Zero)
        {
            Configure(4);
            return;
        }
        NativeWindowApi.SetForegroundWindow(host.Window);
        schedule.Cancel();
        PlayWith(host.Window, appearance.IntroMode == "off" ? "full" : appearance.IntroMode, appearance.AudioMode, true);
    }

    void PlayWith(IntPtr target, string mode, string sound, bool preview, ChatWallpaper.Options draft=null)
    {
        CloseIntro();
        try
        {
            string origin = preview ? "预览" : schedule.Origin;
            if (!System.Windows.SystemParameters.ClientAreaAnimation) { mode = "still"; origin += " · 系统减弱动画"; }
            else if (!preview && mode == "short" && appearance.IntroMode == "full") origin += " · 重复启动";
            string label = mode == "full" ? "完整" : mode == "short" ? "短片头" : "静态";
            var current = new VideoIntro(IntroPath, PortraitPath, StillPath, target, mode, sound, preview,
                message => lastIntro = origin + " · " + label + " · " + message, draft ?? appearance);
            intro = current;
            current.Closed += delegate {
                if (preview || exiting || intro != current) return;
                if (current.Completed) schedule.Completed(clock.ElapsedMilliseconds, mode);
                else if (current.OwnerLost) schedule.OwnerReplaced(clock.ElapsedMilliseconds);
                poll.Interval = 100;
            };
            if (chrome != null) chrome.Follow(target,true);
            intro.Open();
        }
        catch (Exception ex) { lastIntro = ex.Message; CloseIntro(); Warn(ex); }
    }

    void Tick()
    {
        if (settingsSignal.WaitOne(0) || studioSignal.WaitOne(0)) Configure();
        if (exiting) return;
        if (glassesSignal.WaitOne(0)) RayPanel.Open();
        if (toggleSignal.WaitOne(0)) ToggleIntro();
        bool decorate = appearance.TopLight == true && appearance.Light > 0;

        var host = NativeWindowApi.CodexHost(window);
        window = host == null ? IntPtr.Zero : host.Window;
        if(window!=associated || (identity=="窗口未关联" && host!=null && session.LaunchedPid==host.Pid && appearance.RepairIcon && window!=IntPtr.Zero)) {
            associated=window;
            identity=ShellIdentity.Check(window,appearance.RepairIcon && host!=null && session.LaunchedPid==host.Pid);
        }
        if (Playing) intro.FollowWorkspace(window);
        var mode = schedule.Observe(clock.ElapsedMilliseconds, host == null ? DateTime.MinValue : host.StartedUtc,
            window, host != null && host.Minimized != IntPtr.Zero, NativeWindowApi.GetForegroundWindow() == window,
            Playing, appearance);
        if (schedule.Expired) lastIntro = "等待工作区焦点超时";
        else if (schedule.Pending) lastIntro = schedule.Origin + " · 等待工作区";
        if (decorate)
        {
            if (chrome == null && window != IntPtr.Zero)
                chrome = new ChromeDecoration(StillPath, false, true, appearance.Light, appearance.Glint);
            if (chrome != null) chrome.Follow(window, schedule.Pending || mode != null || Playing);
        }
        poll.Interval = Playing || mode != null ? 135 :
            schedule.Pending ? (window == IntPtr.Zero ? 250 : 90) : (window == IntPtr.Zero ? 900 : 600);
        if (mode != null) PlayWith(window, mode, appearance.AudioMode, false);
    }

    void ToggleIntro()
    {
        string previous = appearance.IntroMode;
        appearance.IntroMode = previous == "off" ? "full" : "off";
        try { wallpaper.Save(appearance); }
        catch (Exception ex) { appearance.IntroMode = previous; Warn(ex); return; }
        if (appearance.IntroMode == "off") { schedule.Cancel(); CloseIntro(); }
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
        var current = intro;
        intro = null;
        if (current != null) { current.Mute(); if (!current.IsClosed) current.Close(); }
    }

    string WallpaperStatus
    {
        get
        {
            string status = session.Status;
            if (window != IntPtr.Zero && appearance.NeedsSession && status == WallpaperSession.Waiting)
                return "当前窗口未连接壁纸，完全退出 Codex 后从龙娘启动可启用";
            return status;
        }
    }

    void UpdateMenu()
    {
        using (var key = Registry.CurrentUser.OpenSubKey(RunKey))
            menu.UpdateState(appearance.DarkStudio, key != null && key.GetValue(RunName) != null, appearance.IntroMode);
    }

    void MigrateLogin()
    {
        try
        {
            using (var key = Registry.CurrentUser.OpenSubKey(RunKey, true))
                if (key != null && Startup.LegacyLogin(key.GetValue(RunName) as string, Application.ExecutablePath))
                    key.SetValue(RunName, Startup.LoginCommand(Application.ExecutablePath));
        }
        catch (Exception ex) { Warn(ex); }
    }

    void ToggleStartup()
    {
        using (var key = Registry.CurrentUser.CreateSubKey(RunKey))
        {
            if (key.GetValue(RunName) != null) key.DeleteValue(RunName);
            else key.SetValue(RunName, Startup.LoginCommand(Application.ExecutablePath));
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
        exiting = true;
        RayPanel.Shutdown();
        launchWait.Unregister(null);
        dispatcher.Dispose();
        poll.Dispose();
        session.Dispose();
        CloseDecoration();
        CloseIntro();
        launchSignal.Dispose(); studioSignal.Dispose();
        glassesSignal.Dispose();
        toggleSignal.Dispose();
        settingsSignal.Dispose();
        tray.Visible = false;
        tray.Dispose();menu.Dispose();trayIcon.Dispose();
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
    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] static extern int GetWindowLong(IntPtr window, int index);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window, out int pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern int GetClassName(IntPtr window, System.Text.StringBuilder name, int capacity);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out Rect value, int size);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out int value, int size);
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
    [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int pid);
    delegate bool WindowCallback(IntPtr window, IntPtr data);
    [DllImport("user32.dll")] static extern bool EnumWindows(WindowCallback callback, IntPtr data);
    public static void AllowTrayActivation()
    {
        using (var self = Process.GetCurrentProcess())
        foreach (var p in Process.GetProcessesByName(self.ProcessName))
        using (p)
        {
            try
            {
                if (p.Id != self.Id && p.SessionId == self.SessionId &&
                    String.Equals(p.MainModule.FileName, Application.ExecutablePath, StringComparison.OrdinalIgnoreCase))
                    AllowSetForegroundWindow(p.Id);
            }
            catch (InvalidOperationException) { }
            catch (System.ComponentModel.Win32Exception) { }
        }
    }
    public static bool Activate(Host host)
    {
        if (host == null) return false;
        if (host.Window != IntPtr.Zero)
            return GetForegroundWindow() == host.Window || SetForegroundWindow(host.Window);
        if (host.Minimized == IntPtr.Zero) return false;
        ShowWindowAsync(host.Minimized, 9);
        return SetForegroundWindow(host.Minimized);
    }
    public static void OpenStore()
    {
        ClientEntry.OpenNative();
    }

    static Host cached;
    static IntPtr lastForeground;
    static readonly Stopwatch lastScan = new Stopwatch();
    public sealed class Host
    {
        public int Pid;
        public DateTime StartedUtc;
        public IntPtr Window;
        public IntPtr Minimized;
    }

    internal static bool WorkspaceStyle(int style)
    {
        // The updated client also has a large ownerless Chrome_WidgetWin_1
        // overlay. It can be returned as Process.MainWindowHandle.
        const int toolWindow = 0x80, transparent = 0x20, noActivate = 0x08000000;
        return (style & (toolWindow | transparent | noActivate)) == 0;
    }

    static bool IsWorkspace(IntPtr window, int pid, bool includeMinimized = false)
    {
        if (window == IntPtr.Zero || !IsWindowVisible(window) || GetWindow(window, 4) != IntPtr.Zero)
            return false;
        int owner;
        if (GetWindowThreadProcessId(window, out owner) == 0 || owner != pid) return false;
        var name = new System.Text.StringBuilder(64);
        GetClassName(window, name, name.Capacity);
        if (name.ToString() != "Chrome_WidgetWin_1" || !WorkspaceStyle(GetWindowLong(window, -20))) return false;
        int cloaked;
        if (DwmGetWindowAttribute(window, 14, out cloaked, sizeof(int)) == 0 && cloaked != 0) return false;
        if (IsIconic(window)) return includeMinimized;
        var rect = Frame(window);
        return rect.Width >= 480 && rect.Height >= 320;
    }

    static Host Identify(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return null;
        int pid;
        if (GetWindowThreadProcessId(hwnd, out pid) == 0 || !IsWorkspace(hwnd, pid, true)) return null;
        try
        {
            using (var p = Process.GetProcessById(pid))
            {
                if (!ShellIdentity.IsClient(p.MainModule.FileName)) return null;
                var host = new Host { Pid = pid, StartedUtc = p.StartTime.ToUniversalTime() };
                if (IsIconic(hwnd)) host.Minimized = hwnd;
                else host.Window = hwnd;
                return host;
            }
        }
        catch (Exception) { return null; }
    }

    public static Host CodexHost(IntPtr previous, bool includeBackground = false)
    {
        IntPtr foreground = GetForegroundWindow();
        bool foregroundChanged = foreground != lastForeground;
        lastForeground = foreground;
        if (cached != null && IsWorkspace(cached.Window, cached.Pid))
        {
            if (foregroundChanged && foreground != cached.Window) cached = Identify(foreground) ?? cached;
            return cached;
        }
        if (!includeBackground && !foregroundChanged && lastScan.IsRunning && lastScan.ElapsedMilliseconds < 4000 &&
            (cached == null || (IsIconic(cached.Minimized) && IsWindowVisible(cached.Minimized)))) return cached;
        lastScan.Restart();
        cached = Identify(foreground) ?? Identify(previous);
        if (cached == null || cached.Window == IntPtr.Zero)
        {
            // Electron can create multiple top-level windows. MainWindowHandle
            // may be a splash window or a hidden helper after an update.
            EnumWindows(delegate(IntPtr hwnd, IntPtr data) {
                if (!IsWindowVisible(hwnd)) return true;
                var found = Identify(hwnd);
                if (found == null) return true;
                if (cached == null || found.Window != IntPtr.Zero) cached = found;
                return found.Window == IntPtr.Zero;
            }, IntPtr.Zero);
        }
        if (cached != null || !includeBackground) return cached;
        // Only explicit launches need to distinguish a hidden tray client
        // from a completely stopped client.
        Host oldest = null;
        foreach (var name in new[] { "ChatGPT", "Codex" })
        foreach (var process in Process.GetProcessesByName(name))
        using (process)
        {
            try
            {
                if (!ShellIdentity.IsClient(process.MainModule.FileName)) continue;
                var started = process.StartTime.ToUniversalTime();
                if (oldest == null || started < oldest.StartedUtc)
                    oldest = new Host { Pid = process.Id, StartedUtc = started };
            }
            catch (Exception) { }
        }
        return oldest;
    }
}
