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
        if (args.Contains("--check-assets"))
            return File.Exists(DragonContext.IntroPath) && File.Exists(DragonContext.StillPath) &&
                File.Exists(DragonContext.PortraitPath) ? 0 : 1;

        bool firstInstance;
        using (var gate = new Mutex(true, @"Local\CodexDragon.Launcher", out firstInstance))
        {
            if (!firstInstance)
            {
                if (args.Contains("--toggle"))
                {
                    using (var signal = EventWaitHandle.OpenExisting(ToggleEvent)) signal.Set();
                }
                return 0;
            }

            NativeWindowApi.SetProcessDpiAwarenessContext(new IntPtr(-4));
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new DragonContext());
        }
        return 0;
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
    readonly System.Windows.Forms.Timer poll = new System.Windows.Forms.Timer { Interval = 120 };
    readonly ToolStripMenuItem animate = new ToolStripMenuItem("启动 Codex 时播放片头");
    readonly ToolStripMenuItem sound = new ToolStripMenuItem("播放片头声音");
    readonly ToolStripMenuItem decoration = new ToolStripMenuItem("侧栏插画与顶部淡光");
    readonly ToolStripMenuItem startup = new ToolStripMenuItem("随 Windows 登录启动");
    readonly NotifyIcon tray;
    readonly Preferences prefs = ReadPreferences();
    readonly DateTime watchingSince = DateTime.UtcNow;

    ChromeDecoration chrome;
    VideoIntro intro;
    IntPtr window;
    DateTime hostStarted;
    bool pendingIntro;

    public DragonContext()
    {
        var menu = new ContextMenuStrip();
        animate.Click += delegate { ToggleIntro(); };
        sound.Click += delegate {
            prefs.SoundEnabled = !prefs.SoundEnabled;
            if (!TrySave()) prefs.SoundEnabled = !prefs.SoundEnabled;
            if (!prefs.SoundEnabled && intro != null) intro.Mute();
            UpdateMenu();
        };
        decoration.Click += delegate {
            prefs.DecorateChrome = !prefs.DecorateChrome;
            if (!TrySave()) prefs.DecorateChrome = !prefs.DecorateChrome;
            if (!prefs.DecorateChrome) CloseDecoration();
            UpdateMenu();
            Tick();
        };
        startup.Click += delegate { ToggleStartup(); };
        menu.Items.AddRange(new ToolStripItem[] { animate, sound, decoration, startup, new ToolStripSeparator() });
        menu.Items.Add("打开 Codex", null, delegate {
            Process.Start("explorer.exe", @"shell:AppsFolder\OpenAI.Codex_2p2nqsd0c76g0!App");
        });
        menu.Items.Add("退出片头工具", null, delegate { ExitThread(); });

        tray = new NotifyIcon {
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? SystemIcons.Application,
            ContextMenuStrip = menu,
            Text = "Codex 龙娘片头",
            Visible = true,
        };
        tray.DoubleClick += delegate { ToggleIntro(); };
        poll.Tick += delegate { Tick(); };
        UpdateMenu();
        poll.Start();
        Tick();
    }

    void Tick()
    {
        if (toggleSignal.WaitOne(0)) ToggleIntro();

        var host = NativeWindowApi.CodexHost(window);
        window = host == null ? IntPtr.Zero : host.Window;
        if (host != null && host.StartedUtc > hostStarted)
        {
            CloseIntro();
            hostStarted = host.StartedUtc;
            pendingIntro = prefs.Animate && hostStarted > watchingSince &&
                DateTime.UtcNow - hostStarted < StartupWindow;
        }

        if (prefs.DecorateChrome)
        {
            if (chrome == null) chrome = new ChromeDecoration(StillPath);
            chrome.Follow(window, pendingIntro || (intro != null && !intro.IsClosed));
        }

        if (!pendingIntro) return;
        if (host == null || DateTime.UtcNow - hostStarted >= StartupWindow)
        {
            pendingIntro = false;
            return;
        }
        if (window == IntPtr.Zero || NativeWindowApi.GetForegroundWindow() != window) return;

        pendingIntro = false;
        try
        {
            intro = new VideoIntro(IntroPath, PortraitPath, StillPath, window, prefs.SoundEnabled);
            intro.Open();
        }
        catch (Exception ex)
        {
            CloseIntro();
            tray.ShowBalloonTip(4000, "Codex 龙娘片头", ex.Message, ToolTipIcon.Warning);
        }
    }

    void ToggleIntro()
    {
        prefs.Animate = !prefs.Animate;
        if (!TrySave())
        {
            prefs.Animate = !prefs.Animate;
            return;
        }

        if (!prefs.Animate)
        {
            pendingIntro = false;
            CloseIntro();
        }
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
        if (intro != null && !intro.IsClosed) intro.Close();
        intro = null;
    }

    void UpdateMenu()
    {
        animate.Checked = prefs.Animate;
        sound.Checked = prefs.SoundEnabled;
        decoration.Checked = prefs.DecorateChrome;
        using (var key = Registry.CurrentUser.OpenSubKey(RunKey))
            startup.Checked = key != null && key.GetValue(RunName) != null;
        tray.Text = "Codex 龙娘 · 片头" + (prefs.Animate ? "开启" : "关闭");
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
        catch (ArgumentException) { return new Preferences(); }
    }

    bool TrySave()
    {
        try { Save(prefs); return true; }
        catch (SystemException ex)
        {
            if (!(ex is IOException) && !(ex is UnauthorizedAccessException)) throw;
            MessageBox.Show(ex.Message, "无法保存片头设置", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }
    }

    static void Save(Preferences settings)
    {
        Directory.CreateDirectory(Folder);
        var temporary = Config + ".tmp";
        File.WriteAllText(temporary, Json.Serialize(settings));
        if (File.Exists(Config)) File.Replace(temporary, Config, null);
        else File.Move(temporary, Config);
    }

    protected override void ExitThreadCore()
    {
        poll.Dispose();
        CloseDecoration();
        CloseIntro();
        toggleSignal.Dispose();
        tray.Visible = false;
        tray.Dispose();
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

    public sealed class Host
    {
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
        foreach (var process in Process.GetProcessesByName("ChatGPT"))
        {
            using (process)
            {
                try
                {
                    if (process.MainModule.FileName.IndexOf(@"\WindowsApps\OpenAI.Codex_", StringComparison.OrdinalIgnoreCase) < 0)
                        continue;
                    var created = process.StartTime.ToUniversalTime();
                    if (oldest != null && created >= oldest.StartedUtc) continue;
                    var hwnd = IsWorkspace(foreground, process.Id) ? foreground :
                        IsWorkspace(previous, process.Id) ? previous : process.MainWindowHandle;
                    if (!IsWorkspace(hwnd, process.Id)) hwnd = IntPtr.Zero;
                    oldest = new Host { StartedUtc = created, Window = hwnd };
                }
                catch (Exception) { }
            }
        }
        return oldest;
    }
}

