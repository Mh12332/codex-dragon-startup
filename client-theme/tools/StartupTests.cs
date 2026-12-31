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

    static void ExplicitLaunches()
    {
        var s = new IntroSchedule(start);
        Observe(s,0);
        Check(s.Request(100,true,false,old) && s.Pending,"explicitly reopen resident workspace");
        Check(Observe(s,200,focused:false)==null && Observe(s,500)==null,"wait for resident focus");
        Check(!s.Request(600,true,false,old) && s.Pending,"coalesce resident double click");
        Check(Observe(s,650)=="full" && !s.Pending,"resident intro fires once after stable focus");
        Check(!s.Request(700,true,false,old) && !s.Request(2000,true,true,old) && !s.Pending,
              "no replay during launch burst or playback");
        Check(Observe(s,2500,2)==null && !s.Pending,"resident window replacement is passive");

        s = new IntroSchedule(start);
        Check(s.Request(0,true,false) && s.Pending,"cold request");
        Check(!s.Request(50,true,false,start) && s.Pending,"new process cannot cancel cold launch");
        Check(Observe(s,200,started:start)==null && !s.Request(300,true,false,start),
              "duplicate does not reset cold focus");
        Check(Observe(s,350,started:start)=="full" && !s.Pending,"one cold intro");
        Check(Observe(s,3000,started:start)==null && !s.Pending,"no second automatic intro");

        s = new IntroSchedule(start);
        Check(s.Request(0,true,false,old) && s.Pending,"explicitly reopen hidden client");
        Observe(s,100,0,false);
        Observe(s,500,2);
        Check(Observe(s,700,2)=="full" && !s.Pending,"hidden client keeps process identity");
        Check(s.Request(2000,true,false,old),"resident request before minimize");
        Observe(s,2100,2);
        Observe(s,2200,0,false,minimized:true);
        Check(!s.Pending && Observe(s,2400,2)==null && Observe(s,2600,2)==null,
              "minimize after visible cancels explicit request");
        Check(s.Request(4000,true,false,old),"request before stalled restore");
        Observe(s,4050,0,false,minimized:true);
        Check(Observe(s,9000,0,false,minimized:true)==null && s.Expired && !s.Pending,
              "minimized restore timeout is bounded");
        Check(Observe(s,9100,2)==null && Observe(s,9300,2)==null && !s.Pending,
              "late manual restore cannot replay expired request");
        Check(s.Request(10000,false,false,start) && !s.Pending,"disabled explicit reopen");
        Check(Observe(s,10100,started:start)==null && !s.Pending,"disabled host already observed");
        Check(s.Request(12000,true,false,start) && s.Pending,"re-enable explicit intro");
        Check(!s.Request(12010,false,false,start) && !s.Pending,"disable during burst clears queue");
    }

    static void DraftEquality()
    {
        // Keep the no-allocation comparison in sync with future controls.
        var sample = new Opt { IntroMode = "full", AudioMode = "all", TopLight = true, AppearanceVersion = 2 };
        Check(sample.SameAs(sample.Copy()),"identical draft");
        foreach(bool side in new[]{false,true})
        {
            var picture = side ? sample.Sidebar : sample;
            foreach(var p in picture.GetType().GetProperties())
            {
                // LocalPlan is managed by the scheduler, independent from the visual draft.
                if(p.Name=="LocalPlan"){
                    var scheduled=sample.Copy();scheduled.LocalPlan="local only";
                    Check(sample.SameAs(scheduled)&&sample.LocalPlan==null,"local plan must not affect visual equality");
                    continue;
                }
                if(!p.CanWrite || p.Name=="Sidebar" || p.Name=="LibraryId")continue;
                var copy = sample.Copy();
                object obj=side ? copy.Sidebar : copy;
                object old=p.GetValue(obj,null);
                object next;
                if(old is bool) next=!(bool)old;
                else if(old is int) next=(int)old+1;
                else if(p.PropertyType==typeof(string))next="changed";
                else throw new Exception("Unhandled option type "+p.Name);
                p.SetValue(obj,next,null);
                Check(!sample.SameAs(copy),"draft ignores "+p.Name);
                Check(Object.Equals(old,p.GetValue(picture,null)),"draft shares "+p.Name);
            }
        }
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
            var before=p.OriginalCopy();
            Check(!before.Dirty && before.Get(false,"accent")=="#A67DF2" && p.Dirty,"before/after palette isolation");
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
            const string nested="[desktop.appearanceLightChromeTheme]\nother = [ # ]\n  [1,2],\n  [3]\n]\nink = \"#123456\" # keep\n"+
                "[unrelated]\nitems = [\n  ['[', ']'], # [\n  [\"a\\\"#]\", \"desktop.appearanceLightChromeTheme\"],\n]\nink = '#999999'\n"+
                "[desktop.appearanceDarkChromeTheme]\nink = \"#112233\"\n";
            File.WriteAllText(file,nested);
            var matrix=new ClientColors(file);
            Check(matrix.Error==null && matrix.Get(false,"ink")=="#123456" && matrix.Get(true,"ink")=="#112233",
                  "nested arrays and quoted brackets preserve table boundaries");
            matrix.Set(false,"ink","#AA1122");
            matrix.Save();
            Check(File.ReadAllText(file)==nested.Replace("#123456","#aa1122"),
                  "edit existing key after nested array without changing unrelated TOML");
            foreach(var unsupported in new[]{
                "[desktop.appearanceLightChromeTheme]\nother = [\n  [1,2]\n",
                "[desktop.appearanceLightChromeTheme]\nink = [\n  [1,2]\n]\n",
                "desktop = { appearanceLightChromeTheme = { ink = '#654321' } }",
                "'desktop' . 'appearanceLightChromeTheme' . accent = '#654321'",
                "[desktop]\n\"appearanceLightChromeTheme\" = { ink = '#654321' }",
                "[desktop.appearanceLightChromeTheme]\n'semanticColors' = { skill = '#654321' }"
            }) {
                File.WriteAllText(file,unsupported);
                var guarded=new ClientColors(file);
                guarded.Set(false,"ink","#556677");
                bool refused=false;
                try{guarded.Save();}catch(InvalidDataException){refused=true;}
                Check(refused && File.ReadAllText(file)==unsupported,"preserve unsupported TOML");
            }
            File.WriteAllText(file,"[desktop.appearanceDarkChromeTheme]\ncontrast = 50\n");
            var bare=new ClientColors(file);
            bare.Set(true,"ink","#445566");bare.Set(true,"accent","#BBBBCC");bare.Save();
            Check(new ClientColors(file).Get(true,"ink")=="#445566" && !File.ReadAllText(file).Contains("\r"),"missing keys and LF endings");
        } finally {if(File.Exists(file))File.Delete(file);}
    }

    static void AppearanceChecks()
    {
        var folder=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"appearance-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var settings=Path.Combine(folder,"chat-wallpaper.json");
            var legacy=new DragonContext.Preferences();
            var eye=Path.Combine(folder,"sample.png");
            using(var image=typeof(StartupTests).Assembly.GetManifestResourceStream("dragon.orbit.png"))
            using(var output=File.Create(eye))image.CopyTo(output);
            using(var session=new WallpaperSession(eye,folder))
            {
                var good=session.Prepare(new Opt{Enabled=true,Image=eye,SidebarMode="shared"},1);
                Check(good.Error==null && good.Value.NeedsSession,"initial wallpaper projection");
                var bad=Path.Combine(folder,"damaged.png");
                File.WriteAllText(bad,"damaged image");
                var requested=new Opt{Enabled=false,SidebarMode="independent"};
                requested.Sidebar.Image=bad;
                var clear=session.Prepare(requested,2);
                dynamic payload=new JavaScriptSerializer().DeserializeObject(clear.Payload);
                Check(clear.Error!=null && !clear.Value.NeedsSession && !clear.SideEnabled &&
                      payload["mode"]=="off" && !payload["chat"]["enabled"] && !payload["sidebar"]["enabled"],
                      "bad replacement clears both previously mounted layers");
                Check(clear.Version!=1 && clear.Version!=2 && requested.NeedsSession,
                      "failed media remains retryable without editing the draft");
                File.Copy(eye,bad,true);
                var retry=session.Prepare(requested,2);
                Check(retry.Error==null && retry.Version==2 && retry.SideEnabled && retry.Value.NeedsSession,
                      "repaired sidebar recovers on the same revision");
            }
            var source=new ChatWallpaper(folder,eye);
            var a=source.Read(legacy);
            Check(!a.Enabled && !source.HasBackup,"new installation");
            a.Enabled=true;a.Image=eye;a.Strength=27;
            source.Save(a);
            Check(ThemeFile.SameAsset(a.Image,eye) && a.Image!=eye,"content match for cached wallpaper");
            var cached=a.Image;
            var another=new ChatWallpaper(folder,eye);
            var stale=another.Read(legacy);
            a.Strength=49;a.Image=null;
            using(File.Create(settings+".lock"))
            {
                bool locked=false;
                try{source.Save(a);}catch(IOException){locked=true;}
                Check(locked && source.Read(legacy).Strength==27,"concurrent writer does not replace primary");
            }
            File.Delete(settings+".lock");
            source.Save(a);
            Check(source.HasBackup && source.ReadBackup().Strength==27 && source.ReadBackup().Image==cached,"previous settings retained");
            source.CleanCache(a,a,true);
            Check(File.Exists(cached),"cache retains backup artwork");
            bool conflict=false;
            try{another.Save(stale);}catch(IOException){conflict=true;}
            Check(conflict && source.Read(legacy).Strength==49,"reject competing appearance edits");
            File.WriteAllText(settings,"{broken-json");
            a=source.Read(legacy);
            Check(a.Strength==27 && source.RecoveryPending && File.ReadAllText(settings)=="{broken-json","non-destructive fallback to backup");
            a.Strength=32;
            source.Save(a);
            Check(!source.RecoveryPending && File.ReadAllText(Directory.GetFiles(folder,"*.damaged")[0])=="{broken-json" &&
                  source.ReadBackup().Strength==27 && source.Read(legacy).Strength==32,"damaged original retained");
            var export=Path.Combine(folder,"test.dragon");
            a.SidebarMode="orbit";a.Sidebar.Image="hidden-photo.png";
            ThemeFile.Write(export,a);
            var imported=ThemeFile.Read(export,source);
            Check(a.Sidebar.Image=="hidden-photo.png" && imported.Sidebar.Image==null && imported.Image==cached,
                  "export only active pictures without changing draft");
            Check(ThemeFile.Read(export,source).Image==cached && Directory.GetFiles(Path.GetDirectoryName(cached)).Length==1,
                  "repeated imports do not duplicate files");
            a.Enabled=false;a.Image="hidden-photo.png";a.SidebarMode="independent";a.Sidebar.Image=eye;
            ThemeFile.Write(export,a);
            var side=ThemeFile.Read(export,source);
            Check(side.Image==null && side.Sidebar.Image==cached,"export independent sidebar only");
            a.NativeLaunch=true;
            ThemeFile.Write(export,a);
            var native=ThemeFile.Read(export,source);
            Check(native.Sidebar.Image==null && native.Image==null,"native entry excludes inactive artwork");
            File.WriteAllText(settings,"null");
            File.WriteAllText(settings+".bak","null");
            Check(!source.Read(legacy).Enabled && File.ReadAllText(settings)=="null","corrupt backup and primary use safe defaults");
            File.WriteAllText(settings,"{\"AppearanceVersion\":99}");
            bool newer=false;
            try{source.Read(legacy);}catch(NotSupportedException){newer=true;}
            bool protectedFile=false;
            try{source.Save(a);}catch(IOException){protectedFile=true;}
            Check(newer && protectedFile && File.ReadAllText(settings)=="{\"AppearanceVersion\":99}","newer schema is not rewritten");
        }
        finally { Directory.Delete(folder,true); }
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
        AppearanceChecks();
        var cached=new WallpaperSession.Page{context=8,frame="main",loader="one"};
        Check(cached.Matches("main","one"),"reuse isolated context on unchanged frame");
        Check(!cached.Matches("main","two") && !cached.Matches("other","one") && !cached.Matches("main",null),"refresh after navigation or missing loader");
        cached.context=0;
        Check(!cached.Matches("main","one"),"invalidated context must be recreated");
        Check(WallpaperSession.LayoutPriority(true,false,false)>WallpaperSession.LayoutPriority(false,true,true) &&
              WallpaperSession.LayoutPriority(true,true,true)>WallpaperSession.LayoutPriority(true,true,false),"prefer chat and stable preview source");
        Check(ChromeDecoration.TopLight().IsFrozen && Object.ReferenceEquals(ChromeDecoration.TopLight(),ChromeDecoration.TopLight()),"reuse immutable title bar drawing");
        var emptySession=new WallpaperSession("","");
        emptySession.Dispose(); emptySession.Update(full); emptySession.Dispose();
        Check(emptySession.LaunchedPid==0,"idempotent session shutdown");
        var orbit = new Opt { Enabled=true, Strength=44, SidebarMode="orbit" };
        Check(!WallpaperSession.Mounted(orbit,false,true),"sidebar cannot mask missing chat wallpaper");
        Check(WallpaperSession.Mounted(orbit,true,false),"collapsed sidebar with working chat");
        Check(WallpaperSession.ConnectionLabel(orbit,true,false,false).Contains("聊天壁纸已连接"),"do not hide mounted chat when sidebar collapsed");
        orbit.Enabled=false;
        Check(WallpaperSession.Mounted(orbit,false,true),"independent sidebar without chat");
        Check(Startup.Parse(new string[0]) == StartupAction.Launch, "double click");
        Check(Startup.Parse(new[]{"--launch"}) == StartupAction.Launch, "desktop");
        Check(Startup.Parse(new[]{"--settings"}) == StartupAction.Settings, "studio");
        Check(Startup.Parse(new[]{"--titlebar"}) == StartupAction.Settings, "direct title editor");
        Check(Startup.Parse(new[]{"--workspace"}) == StartupAction.Settings, "direct workspace editor");
        Check(Startup.Parse(new[]{"--optimize"}) == StartupAction.Settings, "direct optimization center");
        Check(Startup.Parse(new[]{"--tray"}) == StartupAction.Tray, "login");
        Check(Startup.Parse(new[]{"--toggle"}) == StartupAction.Toggle, "toggle");
        var path = @"E:\A folder\CodexDragon.exe";
        Check(Startup.LegacyLogin("\"" + path.ToLowerInvariant() + "\"",path), "migrate same path");
        Check(!Startup.LegacyLogin(path + " --settings",path), "preserve custom command");
        Check(!Startup.LegacyLogin(@"C:\CodexDragon.exe",path), "preserve other installation");
        Check(Startup.LoginCommand(path) == "\"" + path + "\" --tray", "quote");
        Check(Startup.OwnLogin(Startup.LoginCommand(path),path) && !Startup.OwnLogin(Startup.LoginCommand(path),@"F:\CodexDragon.exe"),"login ownership");
        Check(Startup.OtherDragonLogin(Startup.LoginCommand(path)) && !Startup.OtherDragonLogin("\""+path+"\" --settings"),"recognize generated startup commands only");
        Check(Launcher.CanUpdate(path,@"F:\CodexDragon.exe","--launch","--launch","Codex · 龙娘版","Codex · 龙娘版"),"migrate generated links");
        Check(!Launcher.CanUpdate(path,@"F:\CodexDragon.exe","--native","--launch","Codex · 龙娘版","Codex · 龙娘版"),"retain customized links");
        Check(!Launcher.CanUpdate(path,path,"--native","--launch","custom","Codex · 龙娘版"),"preserve custom arguments for same installation");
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
        s.Completed();
        Request(s,5800,"full",legacy);
        s.Completed();
        Request(s,12000,"full",shortened);
        s.Completed();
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
        Check(s.Request(645000,true,false,old) && s.Pending,"Dragon tray requests minimized client");
        Check(Observe(s,645050,0,false,minimized:true)==null && s.Pending,"wait for async restore");
        Observe(s,645100,3);
        Check(Observe(s,645300,3)=="full" && !s.Pending,"explicitly restored window with new handle");
        s=new IntroSchedule(start);
        Observe(s,0,0,false);
        Check(Observe(s,4000)==null && !s.Pending,"client already hidden when tray started");
        Check(s.Request(5000,true,false,old) && s.Pending,"hidden client replaced on launch");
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
        Request(s,254000,null,new Opt{IntroMode="still"});
        Check(!s.Pending,"old static mode cannot arm a movie");
        Request(s,256000,null,new Opt{IntroMode="short"});
        Check(!s.Pending,"old short mode cannot arm a movie");
        s = new IntroSchedule(start);
        Observe(s,0);
        Request(s,2000,"full",shortened);
        Request(s,6000,"full",shortened);
        ExplicitLaunches();
        DraftEquality();
        Console.WriteLine("PASS {0} startup, appearance, wallpaper and client color checks", checks);
    }
}
