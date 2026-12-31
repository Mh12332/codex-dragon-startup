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

[assembly: System.Reflection.AssemblyVersion("4.8.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("4.8.0.0")]
[assembly: System.Reflection.AssemblyProduct("Codex Dragon")]

static class DragonTray
{
    internal const string GlassesEvent = @"Local\CodexDragon.Rayneo";
    internal const string ToggleEvent = @"Local\CodexDragon.Launcher.Toggle";
    internal const string LaunchEvent = @"Local\CodexDragon.Launch";
    internal const string TrayEvent = @"Local\CodexDragon.Tray.V401";
    internal const string SettingsEvent = @"Local\CodexDragon.Studio";
    // Keep accepting older shortcuts. New shortcuts must reach an editor that
    // understands the title design and hue fields, even with a legacy tray.
    internal const string GalleryEvent = @"Local\CodexDragon.Studio.Gallery";

    internal const string StudioEvent = @"Local\CodexDragon.Studio.V27";
    internal const string TitleEvent = @"Local\CodexDragon.Studio.Title";

    internal const string Workspace40 = @"Local\CodexDragon.Studio.Workspace.V40";
    internal const string Editor40 = @"Local\CodexDragon.Studio.V40";
    internal const string Design40 = @"Local\CodexDragon.Studio.Title.V40";
    internal const string Workspace41 = @"Local\CodexDragon.Studio.Workspace.V41";
    internal const string Editor41 = @"Local\CodexDragon.Studio.V41";
    internal const string Design41 = @"Local\CodexDragon.Studio.Title.V41";
    internal const string Workspace42 = @"Local\CodexDragon.Studio.Workspace.V42";
    internal const string Editor42 = @"Local\CodexDragon.Studio.V42";
    internal const string Design42 = @"Local\CodexDragon.Studio.Title.V42";
    internal const string Workspace43 = @"Local\CodexDragon.Studio.Workspace.V43";
    internal const string Editor43 = @"Local\CodexDragon.Studio.V43";
    internal const string Design43 = @"Local\CodexDragon.Studio.Title.V43";
    internal const string Workspace44 = @"Local\CodexDragon.Studio.Workspace.V44";
    internal const string Editor44 = @"Local\CodexDragon.Studio.V44";
    internal const string Design44 = @"Local\CodexDragon.Studio.Title.V44";
    internal const string Workspace441 = @"Local\CodexDragon.Studio.Workspace.V441";
    internal const string Editor441 = @"Local\CodexDragon.Studio.V441";
    internal const string Design441 = @"Local\CodexDragon.Studio.Title.V441";
    internal const string Workspace45 = @"Local\CodexDragon.Studio.Workspace.V45";
    internal const string Editor45 = @"Local\CodexDragon.Studio.V45";
    internal const string Design45 = @"Local\CodexDragon.Studio.Title.V45";
    internal const string Optimization45 = @"Local\CodexDragon.Studio.Optimization.V45";
    internal const string Workspace451 = @"Local\CodexDragon.Studio.Workspace.V451";
    internal const string Workspace46 = @"Local\CodexDragon.Studio.Workspace.V46";
    internal const string Editor451 = @"Local\CodexDragon.Studio.V451";
    internal const string Editor46 = @"Local\CodexDragon.Studio.V46";
    internal const string Design451 = @"Local\CodexDragon.Studio.Title.V451";
    internal const string Design46 = @"Local\CodexDragon.Studio.Title.V46";
    internal const string Optimization451 = @"Local\CodexDragon.Studio.Optimization.V451";
    internal const string Optimization46 = @"Local\CodexDragon.Studio.Optimization.V46";
    internal const string Workspace47 = @"Local\CodexDragon.Studio.Workspace.V47";
    internal const string WorkspaceEvent = @"Local\CodexDragon.Studio.Workspace.V48";
    internal const string Editor47 = @"Local\CodexDragon.Studio.V47";
    internal const string EditorEvent = @"Local\CodexDragon.Studio.V48";
    internal const string Design47 = @"Local\CodexDragon.Studio.Title.V47";
    internal const string DesignEvent = @"Local\CodexDragon.Studio.Title.V48";
    internal const string Optimization47 = @"Local\CodexDragon.Studio.Optimization.V47";
    internal const string OptimizationEvent = @"Local\CodexDragon.Studio.Optimization.V48";
    internal static string ListeningVersion(){
        try{return HasListener(EditorEvent)?typeof(DragonTray).Assembly.GetName().Version.ToString(3):
            HasListener(Editor47)?"4.7.0":
            HasListener(Editor46)?"4.6.0":
            HasListener(Editor451)?"4.5.1":HasListener(Editor45)?"4.5.0":HasListener(Editor441)?"4.4.1":HasListener(Editor44)?"4.4.0":HasListener(Editor43)?"4.3":HasListener(Editor42)?"4.2":
            HasListener(Editor41)?"4.1":HasListener(Editor40)?"4.0":"未知";}
        catch(UnauthorizedAccessException){return "未知";}
    }

    static bool HasListener(string name){
        EventWaitHandle signal;
        if(!EventWaitHandle.TryOpenExisting(name,out signal))return false;
        signal.Dispose();return true;
    }

    [STAThread]
    static int Main(string[] args)
    {
        var startup=System.Diagnostics.Stopwatch.StartNew();
        int startPage=args.Contains("--optimize")?DragonStudio.OptimizePage:args.Contains("--workspace")?8:args.Contains("--titlebar")?3:0;
        if(args.Contains("--showcase"))return StudioShowcase.Run(args.Contains("--sidebar")?2:args.Contains("--intro")?4:startPage,args.Contains("--new-themes"));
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
        using (var gate = new LauncherGate())
        {
            if (!gate.IsOwner)
            {
                string name = glasses ? GlassesEvent : action == StartupAction.Tray ? TrayEvent :
                    action == StartupAction.Launch ? LaunchEvent : action == StartupAction.Toggle ? ToggleEvent :
                    startPage==DragonStudio.OptimizePage ? OptimizationEvent : startPage==8 ? WorkspaceEvent : startPage==3 ? DesignEvent : EditorEvent;
                // Older trays lack the new gallery and native appearance settings.
                if(!glasses && action==StartupAction.Settings && !HasListener(name) && HasListener(Editor40)){
                    gate.Dispose();
                    return ForwardLegacy(action,false,startPage,name);
                }
                var result=gate.Forward(name,NativeWindowApi.AllowTrayActivation);
                if(result==LauncherGate.Result.Delivered)return 0;
                if(result==LauncherGate.Result.Legacy){
                    gate.Dispose();
                    return ForwardLegacy(action,glasses,startPage,name);
                }
                if(result==LauncherGate.Result.Timeout){
                    if(!glasses && action==StartupAction.Settings && !HasListener(name) && HasListener(Editor40)){
                        gate.Dispose();
                        return ForwardLegacy(action,false,startPage,name);
                    }
                    if(action!=StartupAction.Tray)MessageBox.Show("龙娘托盘暂未响应，请稍后再试。","Codex Dragon");
                    return 1;
                }
            }

            NativeWindowApi.SetProcessDpiAwarenessContext(new IntPtr(-4));
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            var context=new DragonContext(gate);
            RayPanel.Boot(glasses);
            gate.MarkReady();
            context.StartupMs=startup.ElapsedMilliseconds;
            if (action == StartupAction.Launch) context.OpenCodex();
            if (action == StartupAction.Settings) context.RequestSettings(startPage);
            if (action == StartupAction.Toggle) context.RequestToggle();
            Application.Run(context);
        }
        return 0;
    }

    static int ForwardLegacy(StartupAction action,bool glasses,int startPage,string name)
    {
        if (!glasses && action == StartupAction.Tray) return 0;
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
            if(action==StartupAction.Settings && attempt>=3 && EventWaitHandle.TryOpenExisting(SettingsEvent,out signal)){
                signal.Dispose();
                break;
            }
            Thread.Sleep(40);
        }
        if (action == StartupAction.Settings)
        {
            NativeWindowApi.SetProcessDpiAwarenessContext(new IntPtr(-4));
            DragonContext.OfflineStudio(startPage);
        }
        else {
            MessageBox.Show("旧版托盘正在退出或未响应。请等它退出后重新打开龙娘版。","Codex Dragon");
            return 1;
        }
        return 0;
    }
    internal static int CheckAssets()
    {
        try
        {
            using (var js = typeof(DragonTray).Assembly.GetManifestResourceStream("dragon.wallpaper.js"))
                if (js == null || js.Length == 0) return 1;
            // Check the same files the cards open. The eye and reading presets
            // share one illustration, so only decode it once.
            foreach (var path in DragonStudio.GalleryKeys.Select(DragonStudio.BuiltInAsset).Distinct())
            {
                if (Path.GetExtension(path).Equals(".mp4", StringComparison.OrdinalIgnoreCase))
                    ThemeFile.Validate(path);
                else
                    using (var image = Image.FromFile(path)) { if (image.Width < 1 || image.Height < 1) return 1; }
            }
            foreach(var film in DragonStudio.SidebarFilmKeys)
                ThemeFile.Validate(DragonStudio.SidebarFilmPath(film));
            foreach(bool firstLight in new[]{false,true}){
                string source=IntroFilms.Source(firstLight);
                if(typeof(DragonTray).Assembly.GetManifestResourceInfo(IntroFilms.Cover(firstLight))==null)return 1;
                using (var file = new BinaryReader(File.OpenRead(source)))
                    if (file.ReadBytes(4).Length != 4 || new string(file.ReadChars(4)) != "ftyp") return 1;
                foreach (var name in IntroAudio.Files)
                    using (var wav = new BinaryReader(File.OpenRead(Path.Combine(Path.GetDirectoryName(source),name))))
                    {
                        if (new string(wav.ReadChars(4)) != "RIFF") return 1;
                        wav.ReadUInt32();
                        if (new string(wav.ReadChars(4)) != "WAVE") return 1;
                    }
            }
            return 0;
        }
        catch (Exception) { return 1; }
    }

}

sealed partial class DragonContext : ApplicationContext
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    // Retain the value name so existing sign-in startup settings keep working.
    const string RunName = "CodexDragonBackdrop";
    static readonly JavaScriptSerializer Json = new JavaScriptSerializer();
    static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CodexDragonBackdrop");
    static readonly string Config = Path.Combine(Folder, "config.json");
    internal static readonly string IntroPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets", "intro-plate.mp4");
    internal static readonly string AstraPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets", "Astra.mp4");
    internal static readonly string LunaSolPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets", "LunaSol.mp4");
    internal static readonly string StillPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets", "intro-eye.png");
    internal static readonly string PortraitPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets", "intro-portrait.png");
    readonly Stopwatch clock = Stopwatch.StartNew();
    readonly IntroSchedule schedule = new IntroSchedule(DateTime.UtcNow);
    readonly EventWaitHandle glassesSignal = new EventWaitHandle(false, EventResetMode.AutoReset, DragonTray.GlassesEvent);
    readonly EventWaitHandle toggleSignal = new EventWaitHandle(false, EventResetMode.AutoReset, DragonTray.ToggleEvent);
    readonly System.Windows.Forms.Timer poll = new System.Windows.Forms.Timer { Interval = 750 };
    readonly EventWaitHandle settingsSignal = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\CodexDragon.Appearance");
    readonly EventWaitHandle launchSignal=new EventWaitHandle(false,EventResetMode.AutoReset,DragonTray.LaunchEvent);
    readonly EventWaitHandle traySignal=new EventWaitHandle(false,EventResetMode.AutoReset,DragonTray.TrayEvent);
    readonly LauncherGate gate;
    readonly TrayHealth trayHealth;
    readonly EventWaitHandle studioSignal=new EventWaitHandle(false,EventResetMode.AutoReset,DragonTray.SettingsEvent);
    readonly EventWaitHandle gallerySignal=new EventWaitHandle(false,EventResetMode.AutoReset,DragonTray.GalleryEvent);
    readonly EventWaitHandle currentStudioSignal=new EventWaitHandle(false,EventResetMode.AutoReset,DragonTray.StudioEvent);
    readonly EventWaitHandle titleSignal=new EventWaitHandle(false,EventResetMode.AutoReset,DragonTray.TitleEvent);
    readonly EventWaitHandle editorSignal=new EventWaitHandle(false,EventResetMode.AutoReset,DragonTray.EditorEvent);
    readonly EventWaitHandle designSignal=new EventWaitHandle(false,EventResetMode.AutoReset,DragonTray.DesignEvent);
    readonly EventWaitHandle workspaceSignal=new EventWaitHandle(false,EventResetMode.AutoReset,DragonTray.WorkspaceEvent);
    readonly EventWaitHandle optimizationSignal=new EventWaitHandle(false,EventResetMode.AutoReset,DragonTray.OptimizationEvent);
    readonly EventWaitHandle editor40=new EventWaitHandle(false,EventResetMode.AutoReset,DragonTray.Editor40);
    readonly EventWaitHandle design40=new EventWaitHandle(false,EventResetMode.AutoReset,DragonTray.Design40);
    readonly EventWaitHandle workspace40=new EventWaitHandle(false,EventResetMode.AutoReset,DragonTray.Workspace40);
    readonly EventWaitHandle editor41=new EventWaitHandle(false,EventResetMode.AutoReset,DragonTray.Editor41);
    readonly EventWaitHandle design41=new EventWaitHandle(false,EventResetMode.AutoReset,DragonTray.Design41);
    readonly EventWaitHandle workspace41=new EventWaitHandle(false,EventResetMode.AutoReset,DragonTray.Workspace41);
    readonly EventWaitHandle editor42=new EventWaitHandle(false,EventResetMode.AutoReset,DragonTray.Editor42);
    readonly EventWaitHandle design42=new EventWaitHandle(false,EventResetMode.AutoReset,DragonTray.Design42);
    readonly EventWaitHandle workspace42=new EventWaitHandle(false,EventResetMode.AutoReset,DragonTray.Workspace42);
    readonly EventWaitHandle editor43=new EventWaitHandle(false,EventResetMode.AutoReset,DragonTray.Editor43);
    readonly EventWaitHandle design43=new EventWaitHandle(false,EventResetMode.AutoReset,DragonTray.Design43);
    readonly EventWaitHandle workspace43=new EventWaitHandle(false,EventResetMode.AutoReset,DragonTray.Workspace43);
    readonly EventWaitHandle editor44=new EventWaitHandle(false,EventResetMode.AutoReset,DragonTray.Editor44);
    readonly EventWaitHandle design44=new EventWaitHandle(false,EventResetMode.AutoReset,DragonTray.Design44);
    readonly EventWaitHandle workspace44=new EventWaitHandle(false,EventResetMode.AutoReset,DragonTray.Workspace44);
    readonly EventWaitHandle editor441=new EventWaitHandle(false,EventResetMode.AutoReset,DragonTray.Editor441);
    readonly EventWaitHandle design441=new EventWaitHandle(false,EventResetMode.AutoReset,DragonTray.Design441);
    readonly EventWaitHandle workspace441=new EventWaitHandle(false,EventResetMode.AutoReset,DragonTray.Workspace441);
    readonly EventWaitHandle editor45=new EventWaitHandle(false,EventResetMode.AutoReset,DragonTray.Editor45);
    readonly EventWaitHandle design45=new EventWaitHandle(false,EventResetMode.AutoReset,DragonTray.Design45);
    readonly EventWaitHandle workspace45=new EventWaitHandle(false,EventResetMode.AutoReset,DragonTray.Workspace45);
    readonly EventWaitHandle optimization45=new EventWaitHandle(false,EventResetMode.AutoReset,DragonTray.Optimization45);
    readonly EventWaitHandle editor451=new EventWaitHandle(false,EventResetMode.AutoReset,DragonTray.Editor451);
    readonly EventWaitHandle editor46=new EventWaitHandle(false,EventResetMode.AutoReset,DragonTray.Editor46);
    readonly EventWaitHandle editor47=new EventWaitHandle(false,EventResetMode.AutoReset,DragonTray.Editor47);
    readonly EventWaitHandle design451=new EventWaitHandle(false,EventResetMode.AutoReset,DragonTray.Design451);
    readonly EventWaitHandle design46=new EventWaitHandle(false,EventResetMode.AutoReset,DragonTray.Design46);
    readonly EventWaitHandle design47=new EventWaitHandle(false,EventResetMode.AutoReset,DragonTray.Design47);
    readonly EventWaitHandle workspace451=new EventWaitHandle(false,EventResetMode.AutoReset,DragonTray.Workspace451);
    readonly EventWaitHandle workspace46=new EventWaitHandle(false,EventResetMode.AutoReset,DragonTray.Workspace46);
    readonly EventWaitHandle workspace47=new EventWaitHandle(false,EventResetMode.AutoReset,DragonTray.Workspace47);
    readonly EventWaitHandle optimization451=new EventWaitHandle(false,EventResetMode.AutoReset,DragonTray.Optimization451);
    readonly EventWaitHandle optimization46=new EventWaitHandle(false,EventResetMode.AutoReset,DragonTray.Optimization46);
    readonly EventWaitHandle optimization47=new EventWaitHandle(false,EventResetMode.AutoReset,DragonTray.Optimization47);
    readonly Control dispatcher = new Control();
    readonly RegisteredWaitHandle[] waits;
    volatile bool exiting;
    // Local startup actions do not share the auto-reset events or receipts
    // with concurrent processes forwarding their own commands.
    public void RequestSettings(int page=0){Post(()=>Configure(page));}
    public void RequestToggle(){Post(ToggleIntro);}
    void Post(Action action){
        dispatcher.BeginInvoke(new Action(()=>{if(!exiting)RunEntry(action);}));
    }
    readonly NotifyIcon tray;
    readonly Icon trayIcon=LoadTrayIcon();
    static Icon LoadTrayIcon()
    {
        try {
            return DragonBrand.Status(DragonBrand.LightTaskbar(),Math.Max(16,SystemInformation.SmallIconSize.Width),Color.Empty);
        }catch(Exception){return Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? (Icon)SystemIcons.Application.Clone();}
    }
    IntPtr associated;
    string identity="等待窗口";
    readonly DragonMenu menu;
    readonly ChatWallpaper wallpaper;
    readonly WallpaperSession session;
    internal long StartupMs=-1;
    ChatWallpaper.Options appearance;
    ChromeDecoration chrome;
    VideoIntro intro;
    IntPtr window;
    string lastIntro = "等待下次启动 Codex";
    DragonStudio settingsWindow;
    ClientAppearance.Follow clientAppearance=new ClientAppearance.Follow(ClientColors.ConfigFile());
    readonly TrayAppearance trayAppearance=new TrayAppearance(ClientColors.ConfigFile());

    public DragonContext(LauncherGate gate)
    {
        this.gate=gate;
        wallpaper = new ChatWallpaper(Folder, StillPath);
        session = new WallpaperSession(StillPath, Folder);
        var legacy = ReadPreferences();
        try { appearance = wallpaper.Read(legacy); }
        catch (Exception ex)
        {
            appearance = new ChatWallpaper.Options { Enabled = false, IntroMode = legacy.Animate ? "full" : "off", AudioMode = legacy.SoundEnabled ? "all" : "mute", TopLight = legacy.DecorateChrome };
            lastIntro = "外观配置读取失败 · " + ex.Message;
        }
        appearance.DarkStudio=clientAppearance.Read(appearance.DarkStudio);
        PublishAppearance();
        menu = new DragonMenu(OpenCodex, page => Configure(page), Preview,
            delegate { try { ToggleStartup(); } catch (Exception ex) { Warn(ex); } },
            RequestExit);
        RayPanel.Dark=appearance.DarkStudio;
        menu.FocusAction=ToggleFocus;
        menu.TasksAction=()=>RunEntry(OpenTasks);
        menu.LaunchNative=()=>RunEntry(ClientEntry.OpenNative);
        menu.ClientModeAction=mode=>RunEntry(()=>SetTrayClientMode(mode));
        menu.Opening += delegate { menu.SetClientMode(trayAppearance.Read());UpdateMenu(); };
        tray = new NotifyIcon { Icon = trayIcon,
            ContextMenuStrip = menu, Text = "Codex 龙娘", Visible = true };
        trayHealth=new TrayHealth(tray);
        BindTasks();
        MigrateLogin();
        dispatcher.CreateControl();
        waits = new[] {
            Listen(launchSignal, OpenCodex,DragonTray.LaunchEvent),
            Listen(traySignal, () => trayHealth.Check(clock.ElapsedMilliseconds,false),DragonTray.TrayEvent),
            Listen(settingsSignal, () => Configure()),
            Listen(studioSignal, () => Configure()),
            Listen(gallerySignal, () => Configure()),
            Listen(currentStudioSignal, () => Configure()),
            Listen(titleSignal, () => Configure(3)),
            Listen(editorSignal, () => Configure(),DragonTray.EditorEvent),
            Listen(designSignal, () => Configure(3),DragonTray.DesignEvent),
            Listen(workspaceSignal, () => Configure(8),DragonTray.WorkspaceEvent),
            Listen(optimizationSignal, () => Configure(DragonStudio.OptimizePage),DragonTray.OptimizationEvent),
            Listen(editor40, () => Configure(),DragonTray.Editor40),
            Listen(design40, () => Configure(3),DragonTray.Design40),
            Listen(workspace40, () => Configure(8),DragonTray.Workspace40),
            Listen(editor41, () => Configure(),DragonTray.Editor41),
            Listen(design41, () => Configure(3),DragonTray.Design41),
            Listen(workspace41, () => Configure(8),DragonTray.Workspace41),
            Listen(editor42, () => Configure(),DragonTray.Editor42),
            Listen(design42, () => Configure(3),DragonTray.Design42),
            Listen(workspace42, () => Configure(8),DragonTray.Workspace42),
            Listen(editor43, () => Configure(),DragonTray.Editor43),
            Listen(design43, () => Configure(3),DragonTray.Design43),
            Listen(workspace43, () => Configure(8),DragonTray.Workspace43),
            Listen(editor44, () => Configure(),DragonTray.Editor44),
            Listen(design44, () => Configure(3),DragonTray.Design44),
            Listen(workspace44, () => Configure(8),DragonTray.Workspace44),
            Listen(editor441, () => Configure(),DragonTray.Editor441),
            Listen(design441, () => Configure(3),DragonTray.Design441),
            Listen(workspace441, () => Configure(8),DragonTray.Workspace441),
            Listen(editor45, () => Configure(),DragonTray.Editor45),
            Listen(design45, () => Configure(3),DragonTray.Design45),
            Listen(workspace45, () => Configure(8),DragonTray.Workspace45),
            Listen(optimization45, () => Configure(DragonStudio.OptimizePage),DragonTray.Optimization45),
            Listen(editor451, () => Configure(),DragonTray.Editor451),
            Listen(editor46, () => Configure(),DragonTray.Editor46),
            Listen(editor47, () => Configure(),DragonTray.Editor47),
            Listen(design451, () => Configure(3),DragonTray.Design451),
            Listen(design46, () => Configure(3),DragonTray.Design46),
            Listen(design47, () => Configure(3),DragonTray.Design47),
            Listen(workspace451, () => Configure(8),DragonTray.Workspace451),
            Listen(workspace46, () => Configure(8),DragonTray.Workspace46),
            Listen(workspace47, () => Configure(8),DragonTray.Workspace47),
            Listen(optimization451, () => Configure(DragonStudio.OptimizePage),DragonTray.Optimization451),
            Listen(optimization46, () => Configure(DragonStudio.OptimizePage),DragonTray.Optimization46),
            Listen(optimization47, () => Configure(DragonStudio.OptimizePage),DragonTray.Optimization47),
            Listen(glassesSignal, () => RayPanel.Open(),DragonTray.GlassesEvent),
            Listen(toggleSignal, ToggleIntro,DragonTray.ToggleEvent)
        };
        poll.Tick += delegate { Tick(); };
        poll.Start();
        Tick();
    }

    RegisteredWaitHandle Listen(EventWaitHandle signal, Action action, string name=null)
    {
        return ThreadPool.RegisterWaitForSingleObject(signal, delegate {
            if (exiting) return;
            try { dispatcher.BeginInvoke(new Action(() => {
                if(exiting)return;
                gate.Accept(name);
                RunEntry(action);
            })); }
            catch (InvalidOperationException) { } // The tray dispatcher closed before the callback ran.
        }, null, Timeout.Infinite, false);
    }

    void RequestExit()
    {
        if (exiting) return;
        if (settingsWindow != null && settingsWindow.IsVisible)
        {
            settingsWindow.Close(); // Honor the editor's unsaved-changes prompt.
            if (settingsWindow != null && settingsWindow.IsVisible) return;
        }
        ExitThread();
    }

    void RunEntry(Action action)
    {
        try { action(); }
        catch(Exception ex){Warn(ex);}
    }
    void Warn(Exception ex) { if (!exiting) tray.ShowBalloonTip(4500, "龙娘外观", ex.Message, ToolTipIcon.Warning); }

    internal static void OfflineStudio(int page=0)
    {
        var w = new ChatWallpaper(Folder,StillPath);
        try {
            var v=w.Read(ReadPreferences());
            VideoIntro intro=null;
            var panel=new DragonStudio(w,v,()=> "旧版托盘正在运行 · 保存后重启龙娘工具生效", (h,o)=>{
                if(intro!=null && !intro.IsClosed) intro.Close();
                intro=IntroFilms.Create(h,o,true,m=>{});
                intro.Open();
            },offline:true);
            panel.Title="Codex Dragon  ·  外观中心  ·  旧版托盘运行中，保存后重启龙娘工具生效";
            panel.SkipIntro=h=>intro!=null&&intro.SkipPreview(h);
            if(page>0)panel.Build(page);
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
            settingsWindow = new DragonStudio(wallpaper,ManualAppearance,
                () => WallpaperStatus+"  ·  "+identity+"\n"+lastIntro,
                (h,o)=>PlayWith(h,o,true));
            settingsWindow.LaunchWorkspace = OpenCodex;
            settingsWindow.ApplySaved = next => {
                ResetAutomationClock();
                nextPowerCheck=0;
                Apply(next);
            };
            nextPowerCheck=0;
            settingsWindow.Live=()=>{
                string reason,mode,project;
                var feedback=session.Feedback(out reason,out mode,out project);
                return new DragonStudio.LiveLook{
                    StartupMs=StartupMs,Performance=feedback,
                    Dark=appearance.DarkStudio,Key=project??scheduledLook.Active,
                    Library=appearance.LibraryId,Mode=clientAppearance.Mode,PageMode=mode,
                    Source=project!=null?"工作区":scheduledLook.Active==null?"手动":timetable!=null&&timetable.Pinned!=null?"固定项目":"轮换",
                    Reason=focusQuiet?"quiet":!appearance.NeedsSession?"off":reason,
                    Connected=feedback.Sample!=null&&feedback.Sample.Expired?"反馈已过期，等待页面回应":WallpaperStatus,
                    Native=appearance.NativeLaunch
                };
            };
            settingsWindow.RefreshLive();
            settingsWindow.TrayCheck = force => trayHealth.Check(clock.ElapsedMilliseconds,force);
            settingsWindow.SkipIntro=h=>intro!=null&&intro.SkipPreview(h);
            if (page > 0) settingsWindow.Build(page);
            settingsWindow.ShowDialog();
            if(settingsWindow.LibraryRulesRemoved && !exiting)RefreshAfterDeletion();
        }
        catch (Exception ex) { Warn(ex); }
        finally { settingsWindow = null; }
    }

    bool focusQuiet,economy;
    long nextPowerCheck;
    void PublishAppearance(){
        lastBadge=-1;economy=DragonFinish.Economy(appearance);
        session.Update(focusQuiet?new ChatWallpaper.Options{Enabled=false,NativeLaunch=true}:appearance);
        RayPanel.Hue=appearance.CrownHue;
    }
    void ToggleFocus(){
        focusQuiet=!focusQuiet;
        if(focusQuiet)CloseDecoration();
        PublishAppearance();UpdateMenu();Tick();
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
        PublishAppearance();
        Tick();
    }

    public void OpenCodex()
    {
        try
        {
            trayHealth.Check(clock.ElapsedMilliseconds,false);
            var host = NativeWindowApi.CodexHost(window, true);
            if(Playing && host!=null){NativeWindowApi.Activate(host);return;}
            if (!schedule.Request(clock.ElapsedMilliseconds, appearance.IntroMode != "off", Playing,
                host == null ? (DateTime?)null : host.StartedUtc)) return;
            if (schedule.Pending) lastIntro = schedule.Origin+" · 等待工作区";
            else if(appearance.IntroMode=="off")lastIntro="片头已关闭 · 可在「片头与声音」重新开启";
            poll.Interval = 100;
            if (NativeWindowApi.Activate(host)) return;
            if (host != null || (!appearance.NeedsSession && !AutomationNeedsSession)) NativeWindowApi.OpenStore();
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
        PlayWith(host.Window,appearance,true);
    }

    void PlayWith(IntPtr target, ChatWallpaper.Options value, bool preview)
    {
        CloseIntro();
        try
        {
            string origin = preview ? "预览" : schedule.Origin;
            string label=System.Windows.SystemParameters.ClientAreaAnimation?IntroFilms.Title(value.FirstLight):"系统减弱动画";
            var current=IntroFilms.Create(target,value,preview,
                message => lastIntro = origin + " · " + label + " · " + message);
            intro = current;
            current.Closed += delegate {
                if (preview || exiting || intro != current) return;
                if (current.Completed) schedule.Completed();
                else if (current.OwnerLost) schedule.OwnerReplaced(clock.ElapsedMilliseconds);
                poll.Interval = 100;
            };
            if (chrome != null) chrome.Follow(target,true);
            intro.Open();
        }
        catch (Exception ex) { lastIntro = ex.Message; CloseIntro(); Warn(ex); }
    }

    void SetTrayClientMode(string mode)
    {
        if(exiting)return;
        bool changed=trayAppearance.Save(mode,settingsWindow!=null&&settingsWindow.ClientAppearanceDraft);
        // Refresh even for replacements of equal size and timestamp. Use
        // the same non-destructive follow path as an external client edit.
        clientAppearance=new ClientAppearance.Follow(ClientColors.ConfigFile());
        SyncClientAppearance();
        if(clientAppearance.Mode!=mode)throw new IOException("Codex 的外观设置已变化，请重新查看。");
        menu.SetClientMode(mode);
        if(changed&&!exiting)tray.ShowBalloonTip(2600,"已保存 Codex 外观",
            "若当前窗口未自动刷新，可在工作结束后重新打开 Codex。",ToolTipIcon.Info);
    }

    void SyncClientAppearance()
    {
        bool dark=clientAppearance.Read(appearance.DarkStudio);
        if(settingsWindow!=null && settingsWindow.IsVisible && settingsWindow.IsEnabled)
            settingsWindow.FollowClient(clientAppearance.Mode,dark,clientAppearance.Current);
        if(dark==appearance.DarkStudio)return;
        appearance.DarkStudio=dark;
        if(manualLook!=null)manualLook.DarkStudio=dark;
        if(chrome!=null)chrome.LightSurface=!dark;
        RayPanel.Dark=dark;
        if(!String.IsNullOrEmpty(appearance.LocalProfiles))PublishAppearance();
        UpdateMenu();
    }

    void Tick()
    {
        if (exiting) return;
        trayHealth.Tick(clock.ElapsedMilliseconds);
        if(AutomationTick())return;
        if(clock.ElapsedMilliseconds>=nextPowerCheck){
            nextPowerCheck=clock.ElapsedMilliseconds+(settingsWindow!=null&&settingsWindow.IsVisible?1500:12000);
            SyncClientAppearance();
            if(economy!=DragonFinish.Economy(appearance)){CloseDecoration();PublishAppearance();}
            if(settingsWindow!=null&&settingsWindow.IsVisible)settingsWindow.RefreshLive();
        }
        bool decorate = !focusQuiet && appearance.TopLight == true && appearance.Light > 0 && !SystemInformation.HighContrast;
        if (!decorate && chrome != null) CloseDecoration();

        var host = NativeWindowApi.CodexHost(window);
        if(host!=null)ObserveAutomationClient(host.StartedUtc);
        RefreshTasks(host==null ? IntPtr.Zero : host.Window);
        UpdateBadge();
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
                chrome = new ChromeDecoration(StillPath, false, true, appearance.Light, appearance.Glint&&!economy&&appearance.Policy!="still",appearance.Crown,appearance.CrownHue);
            if (chrome != null){
                chrome.LightSurface=!appearance.DarkStudio;
                chrome.Follow(window, schedule.Pending || mode != null || Playing);
            }
        }
        poll.Interval = Playing || mode != null ? 135 :
            schedule.Pending ? (window == IntPtr.Zero ? 250 : 90) : (window == IntPtr.Zero ? 900 : 600);
        if (mode != null) PlayWith(window,appearance,false);
    }

    void ToggleIntro()
    {
        if (settingsWindow != null)
        {
            Configure(4);
            return;
        }
        ChatWallpaper.Options next;
        try { next=SaveIntroToggle(wallpaper,ManualAppearance); }
        catch(Exception ex) { Warn(ex);return; }
        ResetAutomationClock();
        Apply(next);
    }

    internal static ChatWallpaper.Options SaveIntroToggle(ChatWallpaper store,ChatWallpaper.Options current){
        var next=current.Copy();
        next.IntroMode=next.IntroMode=="off"?"full":"off";
        next.IntroBeforeNative=next.NativeLaunch&&next.IntroMode=="off"?"off":null;
        string before=store.RecoveryPending?null:store.RevisionStamp;
        store.Save(next);
        store.RecordRevision(before,null);
        return next;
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
        bool enabled=false;
        try
        {
            using (var key = Registry.CurrentUser.OpenSubKey(RunKey))
                enabled=key != null && Startup.OwnLogin(key.GetValue(RunName) as string,Application.ExecutablePath);
        }
        catch (System.Security.SecurityException) { }
        catch (UnauthorizedAccessException) { }
        catch (IOException) { }
        menu.SetLook(appearance.CrownHue,focusQuiet);
        UpdateBadge();
        menu.UpdateState(appearance.DarkStudio,enabled,appearance.IntroMode,appearance.FirstLight);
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
            var prior = key.GetValue(RunName);
            var command = prior as string;
            if (Startup.OwnLogin(command,Application.ExecutablePath)) key.DeleteValue(RunName);
            else
            {
                if (prior != null)
                {
                    if (!Startup.OtherDragonLogin(command))
                        throw new IOException("已有同名自定义登录项，已保留。请在 Windows 启动设置中检查。");
                    if (MessageBox.Show("登录项指向另一份 Codex Dragon。要改用当前版本吗？\n\n"+command,
                            "随 Windows 登录启动",MessageBoxButtons.YesNo,MessageBoxIcon.Question,
                            MessageBoxDefaultButton.Button2)!=DialogResult.Yes) return;
                    if (!Object.Equals(key.GetValue(RunName),prior)) throw new IOException("登录项已更改，请重试。");
                }
                key.SetValue(RunName, Startup.LoginCommand(Application.ExecutablePath));
            }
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
        if (exiting) return;
        exiting = true;
        gate.BeginExit();
        poll.Dispose();
        DisposeTasks();
        foreach(var wait in waits) wait.Unregister(null);
        dispatcher.Dispose();
        tray.Visible = false;
        CloseIntro();
        CloseDecoration();
        RayPanel.Shutdown();
        session.Dispose();
        launchSignal.Dispose();traySignal.Dispose();studioSignal.Dispose();gallerySignal.Dispose();currentStudioSignal.Dispose();titleSignal.Dispose();
        editorSignal.Dispose();designSignal.Dispose();workspaceSignal.Dispose();
        optimizationSignal.Dispose();
        editor40.Dispose();design40.Dispose();workspace40.Dispose();
        editor41.Dispose();design41.Dispose();workspace41.Dispose();
        editor42.Dispose();design42.Dispose();workspace42.Dispose();
        editor43.Dispose();design43.Dispose();workspace43.Dispose();
        editor44.Dispose();design44.Dispose();workspace44.Dispose();
        editor441.Dispose();design441.Dispose();workspace441.Dispose();
        editor45.Dispose();design45.Dispose();workspace45.Dispose();optimization45.Dispose();
        editor451.Dispose();design451.Dispose();workspace451.Dispose();optimization451.Dispose();
        editor46.Dispose();design46.Dispose();workspace46.Dispose();optimization46.Dispose();
        editor47.Dispose();design47.Dispose();workspace47.Dispose();optimization47.Dispose();
        glassesSignal.Dispose();
        toggleSignal.Dispose();
        settingsSignal.Dispose();
        tray.Dispose();menu.Dispose();if(badge!=null)badge.Dispose();trayIcon.Dispose();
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
