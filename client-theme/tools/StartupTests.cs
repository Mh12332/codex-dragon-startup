using System;
using System.IO;
using System.Web.Script.Serialization;
using Opt = ChatWallpaper.Options;

static class StartupTests
{
    static readonly DateTime start = DateTime.UtcNow;
    static readonly DateTime old = start.AddHours(-1);
    static readonly Opt full = new Opt { IntroMode = "full" };
    static int checks;

    static void Check(bool ok, string what)
    {
        if (!ok) throw new Exception(what);
        ++checks;
    }

    static string Observe(IntroSchedule s, long ms, int window = 1, bool focused = true,
                          Opt options = null, bool minimized = false, DateTime? started = null)
    {
        return s.Observe(ms, started ?? old, new IntPtr(window), minimized, focused, false, options ?? full);
    }

    static void Request(IntroSchedule s, long ms, string expected, Opt opt)
    {
        Check(s.Request(ms, true, false), "accepted explicit launch");
        Check(Observe(s, ms, options:opt) == null, "settle first");
        Check(Observe(s, ms+160, options:opt) == expected, "expected " + expected);
    }

    static void Probe()
    {
        NativeWindowApi.SetProcessDpiAwarenessContext(new IntPtr(-4));
        string path = WallpaperSession.StoreClient();
        var host = NativeWindowApi.CodexHost(IntPtr.Zero);
        Check(host != null && host.Window != IntPtr.Zero, "Could not identify live workspace");
        using (var process = System.Diagnostics.Process.GetProcessById(host.Pid))
        {
            Check(String.Equals(path, process.MainModule.FileName, StringComparison.OrdinalIgnoreCase), "manifest mismatch");
            Console.WriteLine("Default HWND {0}, detected bounds {1}", process.MainWindowHandle, NativeWindowApi.Frame(host.Window));
        }
        using (var ready = new IntroReadiness(host.Window))
        {
            for (int i=0; i<35 && !ready.IsReady; ++i) System.Threading.Thread.Sleep(100);
            Console.WriteLine("Composer detected: " + ready.IsReady);
        }
        var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"CodexDragonBackdrop");
        var settings = new ChatWallpaper(folder, "").Read(new DragonContext.Preferences());
        var palette = new ClientColors(ClientColors.ConfigFile());
        Check(palette.Error==null, palette.Error);
        Console.WriteLine("Mode {0}, light {1}/{2}/{3}, dark {4}/{5}/{6}",palette.Mode,
            palette.Get(false,"surface"),palette.Get(false,"ink"),palette.Get(false,"accent"),
            palette.Get(true,"surface"),palette.Get(true,"ink"),palette.Get(true,"accent"));
        Console.WriteLine("Verified {0} PID {1}, HWND {2}, intro={3}, shorten={4}, wallpaper={5}, systemAnimation={6}",
            path, host.Pid, host.Window, settings.IntroMode, settings.ShortenRepeats, settings.NeedsSession,
            System.Windows.SystemParameters.ClientAreaAnimation);
    }

    static void ColorChecks()
    {
        var file=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,Guid.NewGuid().ToString("N")+".toml");
        try {
            const string sample="[desktop]\r\nappearanceTheme = \"light\"\r\n[desktop.appearanceLightChromeTheme]\r\naccent = \"#a67df2\" # keep\r\naccentSource = \"chatgpt\"\r\nink = \"#334b6f\"\r\ncontrast = 45\r\nopaqueWindows = false\r\n[desktop.appearanceLightChromeTheme.fonts]\r\n[desktop.appearanceLightChromeTheme.semanticColors]\r\nskill = \"#924ff7\"\r\n[other]\r\nink = \"#010203\"\r\n";
            File.WriteAllText(file,sample,new System.Text.UTF8Encoding(true));
            var p=new ClientColors(file);
            Check(p.Error==null && !p.Dirty && p.Mode=="light" && p.Get(false,"ink")=="#334B6F","read palette");
            p.Set(false,"accent","#FF6633");
            Check(p.Dirty && p.Get(false,"accentSource")=="custom","accent override");
            p.Reset();p.Save();
            Check(File.ReadAllText(file)==sample,"undo without rewriting");
            p.Set(false,"accent","#FF6633");
            p.Set(false,"contrast","51");
            p.Set(false,"skill","#AA1133");
            p.Set(true,"surface","#252536");
            p.Set(true,"diffAdded","#BADA55");
            File.AppendAllText(file,"changed=true\r\n");
            p.Save();
            var expected=sample.Replace("#a67df2","#ff6633").Replace("\"chatgpt\"","\"custom\"").Replace("45","51").Replace("#924ff7","#aa1133");
            Check(File.ReadAllText(file).StartsWith(expected+"changed=true\r\n",StringComparison.Ordinal),"merge and preserve unrelated fields and comments");
            Check(File.ReadAllBytes(file)[0]==0xEF,"retain BOM");
            var next=new ClientColors(file);
            Check(next.Get(true,"surface")=="#252536" && next.Get(true,"diffAdded")=="#BADA55" && next.Get(false,"skill")=="#AA1133","two palettes");
            p.Set(false,"ink","#778899");
            next.Set(false,"ink","#998877");next.Save();
            bool conflict=false;
            try{p.Save();}catch(IOException){conflict=true;}
            Check(conflict && new ClientColors(file).Get(false,"ink")=="#998877","concurrent color edit");
            bool rejected=false;
            try{next.Set(true,"skill","#bad");}catch(ArgumentException){rejected=true;}
            Check(rejected,"invalid HEX");
            File.WriteAllText(file,"[desktop]\nappearanceDarkChromeTheme = { ink = '#654321' }\n");
            Check(new ClientColors(file).Error!=null,"do not duplicate inline tables");
            File.WriteAllText(file,"[desktop.appearanceDarkChromeTheme]\ncontrast = 50\n");
            var bare=new ClientColors(file);
            bare.Set(true,"ink","#445566");bare.Set(true,"accent","#BBBBCC");bare.Save();
            Check(new ClientColors(file).Get(true,"ink")=="#445566" && !File.ReadAllText(file).Contains("\r"),"missing keys and LF endings");
        } finally {if(File.Exists(file))File.Delete(file);}
    }

    [STAThread]
    static void Main(string[] args)
    {
        if (Array.IndexOf(args, "--probe") >= 0) { Probe(); return; }
        if(Array.IndexOf(args,"--probe-launch")>=0){
            string alias;
            var exe=WallpaperSession.StoreClient(out alias);
            using(new WallpaperPipe(exe,alias,true)) Console.WriteLine("PASS package identity, app ID, image and both pipe endpoints: "+alias);
            return;
        }
        Check(ClientEntry.MainId==ShellIdentity.Id && ClientEntry.SkyId==ClientEntry.Family+"!Skydive","separate registered entries");
        Check(ClientEntry.AliasPath("chatgpt-desktop.exe").EndsWith(@"\"+ClientEntry.Family+@"\chatgpt-desktop.exe"),"scoped alias");
        bool invalid=false;
        try{ ClientEntry.AliasPath(@"..\chatgpt-desktop.exe"); }catch(IOException){invalid=true;}
        Check(invalid,"reject alias outside package");
        ColorChecks();
        var orbit = new Opt { Enabled=true, Strength=44, SidebarMode="orbit" };
        Check(!WallpaperSession.Mounted(orbit,false,true),"sidebar cannot mask missing chat wallpaper");
        Check(WallpaperSession.Mounted(orbit,true,false),"collapsed sidebar with working chat");
        orbit.Enabled=false;
        Check(WallpaperSession.Mounted(orbit,false,true),"independent sidebar without chat");
        Check(Startup.Parse(new string[0]) == StartupAction.Launch, "double click");
        Check(Startup.Parse(new[]{"--launch"}) == StartupAction.Launch, "desktop");
        Check(Startup.Parse(new[]{"--settings"}) == StartupAction.Settings, "studio");
        Check(Startup.Parse(new[]{"--tray"}) == StartupAction.Tray, "login");
        Check(Startup.Parse(new[]{"--toggle"}) == StartupAction.Toggle, "toggle");
        var path = @"E:\A folder\CodexDragon.exe";
        Check(Startup.LegacyLogin("\"" + path.ToLowerInvariant() + "\"",path), "migrate same path");
        Check(!Startup.LegacyLogin(path + " --settings",path), "preserve custom command");
        Check(!Startup.LegacyLogin(@"C:\CodexDragon.exe",path), "preserve other installation");
        Check(Startup.LoginCommand(path) == "\"" + path + "\" --tray", "quote");
        const string root = @"C:\Program Files\WindowsApps\OpenAI.Codex_26.1212.2500.0_x64__2p2nqsd0c76g0\app\";
        Check(ShellIdentity.IsClient(root+"ChatGPT.exe") && ShellIdentity.IsClient(root+"Codex.exe"), "packaged client");
        Check(!ShellIdentity.IsClient(root+@"resources\codex.exe") && !ShellIdentity.IsClient(@"C:\Codex.exe"), "ignore helpers");
        Check(NativeWindowApi.WorkspaceStyle(0x240100), "active workspace");
        Check(!NativeWindowApi.WorkspaceStyle(0x2800A8), "ignore full-height helper");
        Check(!NativeWindowApi.WorkspaceStyle(0x08000000), "ignore nonactivating windows");

        var json = new JavaScriptSerializer();
        var legacy = json.Deserialize<Opt>("{\"IntroMode\":\"full\",\"RepeatMinutes\":10}");
        Check(!legacy.ShortenRepeats && !full.ShortenRepeats, "old and new defaults");
        Check(json.Deserialize<Opt>("{\"RepeatMinutes\":15}").ShortenRepeats, "custom interval");
        Check(!json.Deserialize<Opt>("{\"RepeatMinutes\":0}").ShortenRepeats, "disabled interval");
        var shortened = new Opt { IntroMode="full", ShortenRepeats=true };
        Check(json.Deserialize<Opt>(json.Serialize(shortened)).ShortenRepeats, "persist opt-in");
        var s = new IntroSchedule(start);
        Check(Observe(s,0) == null && !s.Pending, "resident startup ignores open workspace");
        Request(s,100,"full",legacy);
        Check(!s.Request(300,true,false) && !s.Request(2200,true,true), "coalesce launch bursts");
        s.Completed(5400,"full");
        Request(s,5800,"full",legacy);
        s.Completed(11000,"full");
        Request(s,12000,"short",shortened);
        s.Completed(13300,"short");
        Request(s,611001,"full",shortened);
        Observe(s,620000,focused:false);
        Check(Observe(s,621000,window:2)==null && !s.Pending, "no replay on focus or new window");
        Observe(s,623000,0,false,minimized:true);
        Check(Observe(s,630000)==null && !s.Pending, "no replay on taskbar restore");
        Observe(s,631000,0,false);
        Check(Observe(s,632000)==null && !s.Pending, "ignore transient gap");
        Observe(s,633000,0,false);
        Observe(s,637000);
        Check(Observe(s,637180)==null && !s.Pending,"official tray restore after long gap");
        Observe(s,638000,0,false,minimized:true);
        Check(s.Request(645000,true,false,old) && !s.Pending,"Dragon tray restores minimized client");
        Observe(s,645050,3);
        Check(Observe(s,645300,3)==null && !s.Pending,"restored window with new handle");
        s=new IntroSchedule(start);
        Observe(s,0,0,false);
        Check(Observe(s,4000)==null && !s.Pending,"client already hidden when tray started");
        Check(s.Request(5000,true,false,old) && !s.Pending,"running hidden client");
        Observe(s,5500,0,false);
        Observe(s,8000,2,started:start.AddSeconds(6));
        Check(Observe(s,8200,2,started:start.AddSeconds(6))=="full","real relaunch after tray restore");
        s=new IntroSchedule(start);
        s.Request(0,true,false);
        Observe(s,100,0,false,minimized:true);
        Check(!s.Pending && Observe(s,3000)==null && Observe(s,3200)==null,"minimize cancels queued intro");

        s = new IntroSchedule(start);
        Observe(s,0,0,false);
        Observe(s,55000,1,false,started:start.AddSeconds(1));
        Observe(s,68000);
        Observe(s,68100,2);
        Check(Observe(s,68200,2)==null && Observe(s,68300,2)=="full","slow official startup and splash switch");
        s.OwnerReplaced(68500);
        Observe(s,68800,3);
        Check(Observe(s,69000,3)=="full","recovery on early owner loss");
        s.OwnerReplaced(69200);
        Check(!s.Pending,"bounded retry");
        s.Observe(70000,start.AddMinutes(1),new IntPtr(4),false,true,false,full);
        Check(s.Observe(70200,start.AddMinutes(1),new IntPtr(4),false,true,false,full)=="full","new process without gap");
        s.Request(80000,true,false);
        Observe(s,150000,0,false);
        Observe(s,157000);
        Check(Observe(s,157200)=="full","long enhanced launch");
        s.Request(160000,true,false);
        Check(Observe(s,251000)==null && s.Expired && !s.Pending,"stale request");
        s.Request(252000,true,false);
        Check(Observe(s,252100,options:new Opt{IntroMode="off"})==null && !s.Pending,"disable while pending");
        Request(s,254000,"still",new Opt{IntroMode="still"});
        Request(s,256000,"short",new Opt{IntroMode="short"});
        s = new IntroSchedule(start);
        Observe(s,0);
        Request(s,2000,"full",shortened);
        Request(s,6000,"full",shortened);
        Console.WriteLine("PASS {0} startup and client color checks", checks);
    }
}
