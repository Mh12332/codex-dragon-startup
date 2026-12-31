using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

sealed class WallpaperSession : IDisposable
{
    readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = 64 * 1024 * 1024 };
    readonly string image;
    readonly AutoResetEvent changed = new AutoResetEvent(false);
    readonly CancellationTokenSource shutdown = new CancellationTokenSource();
    readonly Func<IWallpaperPipe> openPipe;
    readonly Func<long> projectClock;
    readonly object gate = new object();
    readonly string metricsFile;
    ChatWallpaper.Options options;
    int revision;
    public volatile int LaunchedPid;
    sealed class Cached {
        public string path, hash;
        public object data;
        public DateTime modified;
        public bool posterOnly;
    }
    readonly Cached[] images={new Cached(),new Cached()};
    Thread worker;
    bool relaunch;
    volatile bool stopping;
    internal const string Waiting = "等待从龙娘启动 Codex";
    volatile string status = Waiting;
    // Short-lived matches from already connected windows. Never serialize
    // session identifiers to layout diagnostics or return any task to a page.
    internal volatile TaskView[] TaskViews = new TaskView[0];
    internal sealed class TaskView {
        internal readonly string Id;
        internal readonly bool Waiting,Focused;
        internal readonly long SeenAt;
        internal TaskView(string id,bool waiting,long now,bool focused=false){Id=id;Waiting=waiting;SeenAt=now;Focused=focused;}
    }
    internal static TaskView ExtractTask(IDictionary<string,object> metrics,bool enabled){
        object id,state,focused;
        metrics.TryGetValue("TaskSession",out id);
        metrics.TryGetValue("TaskWaiting",out state);
        metrics.TryGetValue("TaskFocused",out focused);
        metrics.Remove("TaskSession");metrics.Remove("TaskWaiting");metrics.Remove("TaskFocused");
        Guid g;
        if(!enabled || !(state is bool) || !Guid.TryParseExact(id as string,"D",out g) || g==Guid.Empty)return null;
        return new TaskView(g.ToString("D"),(bool)state,TaskActivity.Now,true.Equals(focused));
    }
    public string Status { get { return status; } }
    internal volatile string MotionReason, ProjectKey, PageMode;
    readonly DragonPerformanceMeter performance=new DragonPerformanceMeter();
    internal DragonPerformance Performance {get{return performance.Latest;}}
    // Read a single generation, including the selected window's project.
    // An unresponsive page must not keep reporting "playing" in the footer
    // after its counters have expired in the performance panel.
    internal DragonPerformance Feedback(out string reason,out string mode,out string project){
        lock(gate){
            var current=performance.Latest;
            bool stale=current.Sample!=null&&current.Sample.Expired;
            reason=stale?null:MotionReason;
            mode=stale?null:PageMode;
            project=stale?null:ProjectKey;
            return current;
        }
    }
    public WallpaperSession(string image, string folder) : this(image,folder,null) { }
    internal WallpaperSession(string image,string folder,Func<IWallpaperPipe> openPipe,Func<long> projectClock=null)
    {
        this.image = image;
        metricsFile = Path.Combine(folder,"chat-wallpaper-layout.json");
        this.openPipe = openPipe;
        this.projectClock = projectClock;
    }
    public void Update(ChatWallpaper.Options value)
    {
        lock (gate) {
            if (stopping) return;
            options = value; revision++;
            performance.Editing(worker!=null&&value.NeedsSession&&!value.NativeLaunch,DragonPerformanceMeter.Now);
            MotionReason=ProjectKey=PageMode=null;
            TaskViews=new TaskView[0];
            if (worker == null) status = value.NeedsSession ? Waiting : "页面壁纸已关闭";
            changed.Set();
        }
    }
    public void Launch()
    {
        lock (gate)
        {
            if (stopping) return;
            if (worker != null)
            {
                // A new launch can arrive while the previous pipe is still
                // winding down. Coalesce requests during package discovery.
                if (LaunchedPid != 0) { relaunch = true; changed.Set(); }
                return;
            }
            status = "正在连接聊天壁纸…";
            performance.Begin(DragonPerformanceMeter.Now);
            changed.Reset(); // The first poll already sees all pre-launch updates.
            worker = new Thread(Watch) { IsBackground = true, Name = "Dragon wallpaper" };
            worker.Start();
        }
    }
    internal static string StoreClient() { string alias; return StoreClient(out alias); }
    internal static string StoreClient(out string alias)
    {
        const string probe = "$ErrorActionPreference='Stop';$ProgressPreference='SilentlyContinue';$p=Get-AppxPackage -Name OpenAI.Codex;" +
            "if($p.SignatureKind -ne 'Store' -or $p.PackageFamilyName -ne 'OpenAI.Codex_2p2nqsd0c76g0'){exit 2};" +
            "$app=($p | Get-AppxPackageManifest).Package.Applications.Application | Where-Object Id -eq 'App';" +
            "$entry=$app.SelectNodes('.//*[@Alias]') | ForEach-Object {$_.GetAttribute('Alias').ToLowerInvariant()} | Where-Object {$_ -in @('chatgpt-desktop.exe','codex-desktop.exe')} | Select-Object -First 1;" +
            "[Console]::OutputEncoding=[Text.Encoding]::UTF8;[Console]::WriteLine((Join-Path $p.InstallLocation $app.Executable));[Console]::Write($entry)";
        var path = Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe");
        using (var proc = Process.Start(new ProcessStartInfo(path, "-NoProfile -NonInteractive -EncodedCommand " + Convert.ToBase64String(Encoding.Unicode.GetBytes(probe))) {
            UseShellExecute = false, RedirectStandardOutput = true, StandardOutputEncoding = Encoding.UTF8, CreateNoWindow = true }))
        {
            var read = proc.StandardOutput.ReadToEndAsync();
            if (!proc.WaitForExit(15000)) { proc.Kill(); throw new IOException("商店包查询超时"); }
            var lines = read.Result.Trim().Split('\n');
            string result = lines[0].Trim();
            alias = lines.Length==2 ? lines[1].Trim() : "";
            if (proc.ExitCode != 0 || !Path.IsPathRooted(result)) throw new IOException("未找到 Codex 商店版");
            var exe = Path.GetFullPath(result);
            if (!ShellIdentity.IsClient(exe) || !File.Exists(exe)) throw new IOException("客户端安装路径已变更");
            return exe;
        }
    }
    object Picture(ChatWallpaper.PictureOptions p,int index,bool posterOnly)
    {
        if (p == null || !p.Enabled || p.Strength <= 0) return new { enabled = false };
        var path = File.Exists(p.Image) ? p.Image : image;
        var chat=index==0?p as ChatWallpaper.Options:null;
        bool still=posterOnly&&ThemeFile.IsMovie(path);
        var cache=images[index];
        var modified=File.GetLastWriteTimeUtc(path);
        if(cache.path!=path || cache.modified!=modified || cache.posterOnly!=still){
            // The cover has its own cache identity. Never allocate or transmit
            // the movie when a user has requested a still or is saving power.
            byte[] bytes;
            using(var file=still?ThemeFile.PreviewStream(path):File.OpenRead(path)){
                if(file.Length>12*1024*1024||file.Length<8)throw new IOException("图片大小超出范围");
                using(var reader=new BinaryReader(file))bytes=reader.ReadBytes((int)file.Length);
            }
            var kind=bytes[0]==137&&bytes[1]==80?"png":bytes[0]==255&&bytes[1]==216?"jpeg":ThemeFile.IsMp4(bytes)?"mp4":null;
            if(kind==null)throw new IOException("请选择 PNG、JPEG 或 MP4 壁纸");
            if(kind=="mp4"){
                var poster="data:image/jpeg;base64,"+Convert.ToBase64String(ThemeFile.MovieCover(bytes));
                cache.data=new {poster,movie="data:video/mp4;base64,"+Convert.ToBase64String(bytes)};
            }else cache.data="data:image/"+kind+";base64,"+Convert.ToBase64String(bytes);
            using(var sha=System.Security.Cryptography.SHA256.Create())cache.hash=Convert.ToBase64String(sha.ComputeHash(bytes));
            cache.path=path;cache.modified=modified;cache.posterOnly=still;
        }
        return new { enabled = true, strength = Limit(p.Strength,0,100), blur = Limit(p.Blur,0,16),
            duo=chat!=null && chat.DuoFrame, still=still,
            fit = p.Contain ? "contain" : "cover", x = Limit(p.CropX,0,100), y = Limit(p.CropY,0,100), zoom = Limit(p.Zoom,100,250),
            fadeMode = p.FadeMode, fadeColor = p.FadeColor, hash=cache.hash };
    }
    static int Limit(int value,int min,int max) { return Math.Max(min,Math.Min(value,max)); }
    static Dictionary<string,object> Map(object value) { return (Dictionary<string,object>)value; }
    internal sealed class Page
    {
        public string session,chat,side,frame,loader;
        internal ChatWallpaper.Options rendered;
        internal readonly ThemeActivation project=new ThemeActivation();
        public int context, revision = -1, failures;
        // Kept even when an interrupted apply hasn't returned a revision yet.
        internal int cleanupContext;
        internal bool Matches(string frameId,string loaderId)
        {
            return context > 0 && !String.IsNullOrEmpty(loaderId) && frame == frameId && loader == loaderId;
        }
    }

    internal static int LayoutPriority(bool chat, bool side, bool previous)
    {
        return (chat ? 4 : 0) + (side ? 2 : 0) + (previous ? 1 : 0);
    }

    static int PreviewPriority(Dictionary<string,object> layout,bool mounted,bool chat,bool side,bool previous)
    {
        // Pick one source for the preview geometry, project, mode and timing.
        // Opening the editor itself briefly leaves all clients unfocused.
        object flag;
        bool visible=layout.TryGetValue("DragonVisible",out flag)&&true.Equals(flag);
        bool focused=visible&&layout.TryGetValue("DragonFocused",out flag)&&true.Equals(flag);
        return (mounted?32:0)+(visible?16:0)+(focused?8:0)+LayoutPriority(chat,side,previous);
    }

    internal static bool Mounted(ChatWallpaper.Options value, bool chat, bool side)
    {
        if (!value.NeedsSession) return true;
        return value.Enabled && value.Strength > 0 ? chat : side;
    }

    internal static string ConnectionLabel(ChatWallpaper.Options look,bool chat,bool side,bool timedOut){
        if(!look.NeedsSession)return "聊天壁纸已关闭";
        if(look.Enabled&&look.Strength>0&&!chat&&side)return "侧栏已挂载，等待聊天壁纸";
        if(look.SidebarMode=="orbit"||look.SidebarMode=="art"){
            if(!side)return chat?"聊天壁纸已连接，等待固定侧栏":"等待固定侧栏";
            return look.SidebarMode=="orbit"?"星轨观测仪已挂载":"紫瞳插画已挂载";
        }
        if(Mounted(look,chat,side))return "聊天壁纸已连接";
        return timedOut?"当前布局未识别，原生界面仍可使用":"等待兼容的聊天页面";
    }

    internal sealed class RenderPlan
    {
        internal ChatWallpaper.Options Value;
        internal int Version;
        internal bool SideEnabled, Economy;
        internal string Payload, Error;
    }

    internal RenderPlan Prepare(ChatWallpaper.Options value, int version)
    {
        var original=value;
        var day=DayNight.Resolve(original,false);
        var night=DayNight.Resolve(original,true);
        value=original.DarkStudio?night:day;
        var sidePicture = value.SidebarMode == "art"
            ? new ChatWallpaper.PictureOptions { Strength=Limit(value.ArtOpacity,10,85), Blur=0, Zoom=Limit(value.ArtScale,120,250) }
            : value.SidebarMode == "independent" ? value.Sidebar : null;
        var plan = new RenderPlan {
            Value = original, Version = version, Economy=DragonFinish.Economy(value),
            SideEnabled = sidePicture != null && sidePicture.Enabled && sidePicture.Strength > 0
        };
        try
        {
            // StillWallpaper belongs to the chat picture. Only global policy
            // and economy mode also replace an independent film with its JPEG.
            bool posters=plan.Economy||value.Policy=="still";
            plan.Payload = json.Serialize(new { mode = value.SidebarMode, chat = Picture(value,0,posters||value.StillWallpaper), sidebar = value.SidebarMode=="orbit"
                ? (object)new { enabled=true, strength=Limit(value.OrbitOpacity,10,100) } : Picture(sidePicture,1,posters),
                // Only the active theme's presentation numbers cross the bridge.
                // Supply a complete fallback even if only one scheme is customised.
                schemes=day==night?null:new {light=DayNight.Values(day),dark=DayNight.Values(night)},
                reading=Limit(value.Reading,0,100), readWidth=Limit(value.ReadWidth,30,90),
                workspace=new { mode=value.NativeLaunch ? "off" : value.WorkspaceStyle,
                    framing=value.PortraitFrame && !value.DuoFrame && !value.NativeLaunch,
                    portraitScale=Limit(value.PortraitScale,75,125),motif=StudioMotifs.Valid(value.Motif),
                    tones=value.NativeLaunch || !value.Enabled ? null : ThemeTones.Resolve(original),
                    energyMetrics=true, economy=plan.Economy, pixel=value.PixelTrim,
                    motionPolicy=value.Policy, autoMotion=value.AllowAdaptive&&!plan.Economy,
                    boostMuted=value.BoostMuted,codeGuard=value.CodeGuard,longRead=value.LongRead,
                    taskOverview=value.TaskOverview && value.NeedsSession,
                    headerMotif=value.HeaderMotif, navigationMotif=value.NavigationMotif,
                    composerMotif=value.ComposerMotif, messageMotif=value.MessageMotif,
                    focusFade=value.FocusFade && !value.NativeLaunch,
                    decorIntensity=Limit(value.DecorIntensity,0,100),
                    messages=value.StyleMessages, composer=value.StyleComposer, sidebar=value.StyleNavigation },
                crown=new { design=value.Crown, hue=value.CrownHue,
                    level=value.TopLight==true && !value.NativeLaunch ? Limit(value.Light,0,100) : 0 },
                edge=Limit(value.Edge,60,200),frost=Limit(value.Frost,0,100) });
        }
        catch (Exception ex)
        {
            if (!(ex is IOException || ex is InvalidDataException || ex is UnauthorizedAccessException)) throw;
            // Clear the previous artwork on every attached page. A separate
            // revision retries the original settings without a client restart.
            var off = new { enabled = false };
            plan.Value = new ChatWallpaper.Options { Enabled = false };
            plan.Version = -3;
            plan.SideEnabled = false;
            plan.Payload = json.Serialize(new { mode = "off", chat = off, sidebar = off });
            plan.Error = "壁纸不可用，请重新选择 · " + ex.Message;
        }
        if (!plan.Value.Enabled || plan.Value.Strength == 0) images[0] = new Cached();
        if (!plan.SideEnabled) images[1] = new Cached();
        return plan;
    }

    void SaveMetrics(string next, ref string last)
    {
        if (next == last) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(metricsFile));
            File.WriteAllText(metricsFile+".tmp",next);
            if (File.Exists(metricsFile)) File.Replace(metricsFile+".tmp",metricsFile,null);
            else File.Move(metricsFile+".tmp",metricsFile);
            last = next;
        }
        // The settings preview can hold the file briefly. Retry next poll
        // without losing the live client connection.
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    void Watch()
    {
        while (true)
        {
            WatchClient();
            lock (gate)
            {
                LaunchedPid = 0;
                if (stopping || !relaunch)
                {
                    worker = null;
                    if (stopping) ReleaseSignals();
                    return;
                }
                relaunch = false;
                performance.Begin(DragonPerformanceMeter.Now);
                status = "正在重新连接聊天壁纸…";
            }
        }
    }

    IWallpaperPipe Connect()
    {
        shutdown.Token.ThrowIfCancellationRequested();
        if (openPipe != null) return openPipe();
        string alias;
        string executable = StoreClient(out alias);
        shutdown.Token.ThrowIfCancellationRequested();
        return new WallpaperPipe(executable,alias);
    }

    // Never rediscover or attach to a target while quitting. Disable only the
    // isolated worlds this session actually painted (or was about to paint).
    // Stop waiting for a suspended renderer before trying the next window.
    static void ClearPages(IWallpaperPipe pipe,IEnumerable<Page> pages)
    {
        var active = pages.Where(p => p.cleanupContext > 0).ToArray();
        if (active.Length == 0) return;
        const string off = "globalThis.__codexDragonWallpaper?.set?.({mode:'off',chat:{enabled:false},sidebar:{enabled:false}})";
        int budget = Math.Max(1,Math.Min(300,1300 / active.Length));
        foreach (var page in active)
        {
            try
            {
                using (var deadline = new CancellationTokenSource(budget))
                    pipe.Call("Runtime.evaluate",new { contextId=page.cleanupContext,expression=off,
                        awaitPromise=true,returnByValue=true },page.session,deadline.Token);
            }
            catch (OperationCanceledException) { }
            catch (TimeoutException) { }
            catch (InvalidOperationException) { }
            catch (IOException) { break; } // The client closed its pipe.
        }
    }

    void WatchClient()
    {
        bool started = false;
        try
        {
            string code;
            using (var stream = typeof(WallpaperSession).Assembly.GetManifestResourceStream("dragon.wallpaper.js"))
            using (var reader = new StreamReader(stream)) code = reader.ReadToEnd();
            using (var pipe = Connect())
            {
                started = true;
                LaunchedPid=pipe.ClientId;
                pipe.PageChanged=()=>{try{changed.Set();}catch(ObjectDisposedException){}};
                var pages = new Dictionary<string,Page>();
                try {
                    Observe(pipe,pages,code,shutdown.Token);
                }
                finally
                {
                    TaskViews=new TaskView[0];
                    lock(gate){MotionReason=ProjectKey=PageMode=null;performance.Invalidate();}
                    pipe.PageChanged = null;
                    if (stopping) ClearPages(pipe,pages.Values);
                }
                status = Waiting;
            }
        }
        catch (Exception ex)
        {
            if (stopping) { status = Waiting; return; }
            status = "壁纸连接失败 · " + ex.Message;
            if (!started && openPipe == null)
            {
                try { NativeWindowApi.OpenStore(); status = "已改用官方入口，壁纸暂停 · " + ex.Message; }
                catch (Exception error) { status += " · " + error.Message; }
            }
        }
        finally { images[0]=new Cached();images[1]=new Cached();try { File.Delete(metricsFile); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    }

    // Prepare on the existing worker only when this page changes its bound
    // project. Keep the two global image slots intact, and release temporary
    // data immediately after sending the delta instead of caching it per tab.
    RenderPlan ProjectRender(RenderPlan fallback,ref string key,out Cached chat,out Cached side)
    {
        chat=images[0];side=images[1];
        if(key==null)return fallback;
        var normalChat=chat;var normalSide=side;
        bool saved=ThemeAutomation.UserKey(key);
        if(saved&&!Monitor.TryEnter(ThemeAutomation.MediaGate,220)){
            key=null; // Keep the base this pass and retry after cache maintenance.
            return fallback;
        }
        try
        {
            var library=saved?new ChatWallpaper(Path.GetDirectoryName(metricsFile),image).Library:null;
            var draft=ThemeAutomation.Overlay(fallback.Value,key,library);
            images[0]=new Cached();images[1]=new Cached();
            var scoped=Prepare(draft,fallback.Version);
            if(scoped.Error!=null)return fallback;
            chat=images[0];side=images[1];
            return scoped;
        }
        catch(Exception){return fallback;}
        finally {
            images[0]=normalChat;images[1]=normalSide;
            if(saved)Monitor.Exit(ThemeAutomation.MediaGate);
        }
    }

    void Observe(IWallpaperPipe pipe,Dictionary<string,Page> pages,string code,CancellationToken cancellation)
    {
        try{pipe.Call("Target.setDiscoverTargets",new {discover=true},null,cancellation);}
        catch(InvalidOperationException){}
        catch(TimeoutException){}
        RenderPlan plan = null;
        ThemeAutomation projects=null;
        string lastMetrics = null, previousTarget = null;
        var waiting = Stopwatch.StartNew();
        Func<long> projectNow = projectClock ?? (() => waiting.ElapsedMilliseconds);
        do
        {
            ChatWallpaper.Options value;
            int version;
            lock (gate)
            {
                if (relaunch && !pipe.Running) break;
                value = options; version = revision; relaunch = false;
            }
            cancellation.ThrowIfCancellationRequested();
            var generation = version;
            if (value.NativeLaunch) { value = new ChatWallpaper.Options { Enabled = false }; version = -2; }
            if (plan == null || plan.Version != version) {
                plan = Prepare(value,version);
                projects = null;
                if (value.NeedsSession && !String.IsNullOrEmpty(value.LocalPlan)) {
                    var rules=ThemeAutomation.Unpack(value.LocalPlan);
                    if(rules.Projects.Count!=0)rules.CheckProjects(new ChatWallpaper(Path.GetDirectoryName(metricsFile),image).Library);
                    if(rules.Pinned==null && rules.Projects.Count!=0)projects=rules;
                }
            }
            value = plan.Value;
            version = plan.Version;
            if (generation != Volatile.Read(ref revision)) continue;
            if (!value.NeedsSession && pages.Values.All(p => p.cleanupContext == 0))
            {
                // All previous layers have been cleared. Keep the existing
                // client connection available without querying its windows.
                status = plan.Error ?? "聊天壁纸已关闭";
                changed.WaitOne(6500);
                continue;
            }
            IEnumerable targets;
            try { targets = (IEnumerable)pipe.Call("Target.getTargets",null,null,cancellation)["targetInfos"]; }
            catch (Exception ex)
            {
                if (!(ex is TimeoutException || ex is InvalidOperationException)) throw;
                if (stopping) break;
                lock(gate){if(generation==revision){
                    MotionReason=ProjectKey=PageMode=null;
                    performance.Invalidate();
                    TaskViews=new TaskView[0];
                }}
                status = "等待客户端回应，正在重试…";
                changed.WaitOne(1500);
                continue;
            }
            var seen = new HashSet<string>();
            bool applied = !value.NeedsSession, selectedSide=false, selectedChat=false;
            var selectedLook=value;
            var observed=new List<TaskView>();
            var timing=new DragonPageSample();
            const string layoutQuery="globalThis.__codexDragonWallpaper?.layout ? (globalThis.__codexDragonWallpaper.layout() ?? null) : false";
            object selectedLayout = null;
            int bestPriority = -1;
            string selectedTarget = null;
            string observedMotion=null,observedKey=null,observedMode=null;
            foreach (var item in targets)
            {
                cancellation.ThrowIfCancellationRequested();
                if (generation != Volatile.Read(ref revision)) break;
                var t = Map(item);
                if ((string)t["type"] != "page" || !Workspace(t["url"])) continue;
                var id = (string)t["targetId"];
                seen.Add(id);
                Page page = null;
                try
                {
                    if (!pages.TryGetValue(id,out page))
                    {
                        if (!value.NeedsSession) continue;
                        page = new Page { session = (string)pipe.Call("Target.attachToTarget",new { targetId=id, flatten=true },null,cancellation)["sessionId"] };
                        pages.Add(id,page);
                        try{pipe.Call("Page.enable",null,page.session,cancellation);}catch(InvalidOperationException){}
                    }
                    if (!value.NeedsSession && page.revision == version) continue;
                    var tree = Map(pipe.Call("Page.getFrameTree",null,page.session,cancellation)["frameTree"]);
                    var frame = Map(tree["frame"]);
                    if (!Workspace(frame["url"])) continue;
                    object loader;
                    frame.TryGetValue("loaderId",out loader);
                    string frameId = (string)frame["id"];
                    int context = page.Matches(frameId, loader as string) ? page.context :
                        Convert.ToInt32(pipe.Call("Page.createIsolatedWorld",new { frameId,worldName="CodexDragon.ChatWallpaper" },page.session,cancellation)["executionContextId"]);
                    bool fresh = page.context != context || page.frame != frameId || page.loader != (string)loader;
                    string projectKey=null;
                    if(projects!=null && value.NeedsSession){
                        try {
                            var reply=pipe.Call("Runtime.evaluate",new { contextId=context,
                                expression=ThemeAutomation.ProjectProbe,returnByValue=true },page.session,cancellation);
                            object result,root;
                            if(reply.TryGetValue("result",out result) && result is Dictionary<string,object> &&
                               Map(result).TryGetValue("value",out root)){
                                if(false.Equals(root)&&!fresh&&page.revision==version)projectKey=page.project.Active;
                                else projectKey=projects.Match(root as string);
                            }
                        }
                        catch(InvalidOperationException){/* A missing project signal leaves the base theme usable. */}
                    }
                    if(fresh||page.revision!=version)page.project.Reset();
                    projectKey=page.project.Candidate(projectKey,projectNow());
                    if (fresh || page.revision != version || page.project.Active!=projectKey)
                    {
                        if (generation != Volatile.Read(ref revision)) break;
                        Cached chatImage,sideImage;
                        var render=ProjectRender(plan,ref projectKey,out chatImage,out sideImage);
                        var chat=render.Value.Enabled && render.Value.Strength>0 ? chatImage.hash:null;
                        var side=render.SideEnabled ? sideImage.hash:null;
                        var delta=json.Serialize(new {
                            chat=chat!=null && (fresh||page.chat!=chat)?chatImage.data:null,
                            sidebar=side!=null && (fresh||page.side!=side)?sideImage.data:null
                        });
                        var expression=fresh ? "("+code+")" : "globalThis.__codexDragonWallpaper.set";
                        if (generation != Volatile.Read(ref revision)) break;
                        if (value.NeedsSession) page.cleanupContext = context;
                        var response = pipe.Call("Runtime.evaluate",new { contextId=context,expression=expression+"(Object.assign("+render.Payload+",{images:"+delta+"}))",awaitPromise=true,returnByValue=true },page.session,cancellation);
                        if (response.ContainsKey("exceptionDetails")) { page.context = 0; continue; }
                        if (!value.NeedsSession) page.cleanupContext = 0;
                        page.chat=chat;page.side=side;
                        page.rendered=render.Value;
                        page.project.Record(projectKey,projectKey==null||render!=plan,projectNow());
                        page.frame = frameId;
                        page.loader = (string)loader;
                        page.context = context; page.revision = version;
                    }
                    if (generation != Volatile.Read(ref revision)) break;
                    // Once both panes have been removed, a lagging layout
                    // reply can only refer to the last, now inactive, look.
                    if (!value.NeedsSession) { page.failures=0;continue; }
                    var metrics = Map(pipe.Call("Runtime.evaluate", new { contextId=context, expression=layoutQuery,returnByValue=true },page.session,cancellation)["result"]);
                    page.failures = 0;
                    object layout;
                    if (!metrics.TryGetValue("value", out layout) || false.Equals(layout))
                    {
                        page.context = 0;
                        continue;
                    }
                    if (layout is Dictionary<string,object>)
                    {
                        var dimensions = Map(layout);
                        object visible;
                        bool hasChat = dimensions.TryGetValue("ChatPainted",out visible) && Convert.ToBoolean(visible);
                        bool hasSide = dimensions.TryGetValue("SidebarPainted",out visible) && Convert.ToBoolean(visible);
                        var view=ExtractTask(dimensions,value.TaskOverview && value.NeedsSession);
                        if(view!=null)observed.Add(view);
                        var look=page.rendered??value;
                        bool mounted=Mounted(look,hasChat,hasSide);
                        applied |= mounted;
                        int priority = PreviewPriority(dimensions,mounted,hasChat,hasSide,id == previousTarget);
                        timing.Include(dimensions,mounted,priority>bestPriority,DragonPerformanceMeter.Now);
                        if (priority > bestPriority)
                        {
                            bestPriority = priority;
                            selectedLayout = layout;
                            selectedTarget = id;
                            selectedLook=look;
                            selectedChat=hasChat;
                            selectedSide=hasSide;
                            object reason;
                            observedMotion=dimensions.TryGetValue("MotionReason",out reason)?reason as string:null;
                            observedMode=hasChat&&dimensions.TryGetValue("DragonDay",out reason)&&reason is bool
                                ? ((bool)reason?"light":"dark") : null;
                            observedKey=page.project.Active;
                        }
                    }
                }
                catch (TimeoutException) { status = "等待页面回应，正在重试…"; }
                catch (InvalidOperationException)
                {
                    if (page != null) page.context = 0;
                    if (page != null && ++page.failures >= 2)
                    {
                        pages.Remove(id);
                        try { pipe.Call("Target.detachFromTarget",new { sessionId=page.session },null,cancellation); }
                        catch (InvalidOperationException) { }
                        catch (TimeoutException) { }
                    }
                }
            }
            // A newer draft invalidated this pass. No partially scanned
            // targets should be pruned and no stale geometry published.
            if (generation != Volatile.Read(ref revision)) continue;
            // Avoid alternating writes for each open workspace. Keep
            // the same preview source when equally suitable pages exist.
            lock(gate){if(generation==revision){
                TaskViews=observed.ToArray();MotionReason=observedMotion;ProjectKey=observedKey;PageMode=observedMode;
                performance.Report(timing);
            }}
            if (selectedLayout != null)
            {
                SaveMetrics(json.Serialize(selectedLayout),ref lastMetrics);
                previousTarget = selectedTarget;
            }
            else if((!value.NeedsSession||seen.Count==0)&&lastMetrics!=null)
            {
                // A client can remain in the tray with no windows. Do not
                // reuse obsolete dimensions or skip an identical later save.
                try { File.Delete(metricsFile); } catch(IOException){} catch(UnauthorizedAccessException){}
                lastMetrics=previousTarget=null;
            }
            foreach (var id in pages.Keys.Where(key => !seen.Contains(key)).ToArray()) pages.Remove(id);
            status = plan.Error ?? ConnectionLabel(selectedLook,selectedChat,selectedSide,waiting.Elapsed.TotalSeconds>25);
            if (stopping) break;
            changed.WaitOne(applied ? (value.TaskOverview ? 2600 : 6500) : waiting.Elapsed.TotalSeconds > 25 ? 4000 : 1050);
        } while (pipe.Running);
    }
    static bool Workspace(object url)
    {
        Uri address;
        return Uri.TryCreate(url as string, UriKind.Absolute,out address) && address.Scheme=="app" && address.Authority=="-" && address.AbsolutePath=="/index.html";
    }
    void ReleaseSignals()
    {
        changed.Dispose();
        shutdown.Dispose();
    }
    public void Dispose()
    {
        Thread current;
        lock (gate)
        {
            if (stopping) return;
            stopping = true;
            current = worker;
            if (current == null) { ReleaseSignals(); return; }
            shutdown.Cancel();
            changed.Set();
        }
        // The worker owns both handles until it exits, even if a slow
        // package lookup or a blocked OS write outlives our UI wait.
        if (current != Thread.CurrentThread) current.Join(2200);
    }
}
