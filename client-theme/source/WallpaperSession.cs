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
    readonly object gate = new object();
    readonly string metricsFile;
    ChatWallpaper.Options options;
    int revision;
    public volatile int LaunchedPid;
    sealed class Cached {
        public string path, hash;
        public object data;
        public DateTime modified;
    }
    readonly Cached[] images={new Cached(),new Cached()};
    Thread worker;
    bool relaunch;
    volatile bool stopping;
    internal const string Waiting = "等待从龙娘启动 Codex";
    volatile string status = Waiting;
    public string Status { get { return status; } }
    public WallpaperSession(string image, string folder) { this.image = image; metricsFile = Path.Combine(folder,"chat-wallpaper-layout.json"); }
    public void Update(ChatWallpaper.Options value)
    {
        lock (gate) {
            options = value; revision++;
            if (worker == null) status = value.NeedsSession ? Waiting : "页面壁纸已关闭";
        }
        changed.Set();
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
    object Picture(ChatWallpaper.PictureOptions p,int index)
    {
        if (p == null || !p.Enabled || p.Strength <= 0) return new { enabled = false };
        var path = File.Exists(p.Image) ? p.Image : image;
        var cache=images[index];
        var modified=File.GetLastWriteTimeUtc(path);
        if(cache.path!=path || cache.modified!=modified){
        byte[] bytes;
        using (var file = File.OpenRead(path))
        {
            if (file.Length > 12 * 1024 * 1024 || file.Length < 8) throw new IOException("图片大小超出范围");
            using (var reader = new BinaryReader(file)) bytes = reader.ReadBytes((int)file.Length);
        }
        var kind = bytes[0] == 137 && bytes[1] == 80 ? "png" : bytes[0] == 255 && bytes[1] == 216 ? "jpeg" : ThemeFile.IsMp4(bytes) ? "mp4" : null;
        if (kind == null) throw new IOException("请选择 PNG、JPEG 或 MP4 壁纸");
        if(kind=="mp4"){
            var poster="data:image/jpeg;base64,"+Convert.ToBase64String(ThemeFile.MovieCover(bytes));
            cache.data=index==0 ? (object)new {poster, movie="data:video/mp4;base64,"+Convert.ToBase64String(bytes)} : poster;
        }else cache.data="data:image/" + kind + ";base64," + Convert.ToBase64String(bytes);
        using(var sha=System.Security.Cryptography.SHA256.Create())cache.hash=Convert.ToBase64String(sha.ComputeHash(bytes));
        cache.path=path;cache.modified=modified;
        }
        return new { enabled = true, strength = Limit(p.Strength,0,100), blur = Limit(p.Blur,0,16),
            fit = p.Contain ? "contain" : "cover", x = Limit(p.CropX,0,100), y = Limit(p.CropY,0,100), zoom = Limit(p.Zoom,100,250),
            fadeMode = p.FadeMode, fadeColor = p.FadeColor, hash=cache.hash };
    }
    static int Limit(int value,int min,int max) { return Math.Max(min,Math.Min(value,max)); }
    static Dictionary<string,object> Map(object value) { return (Dictionary<string,object>)value; }
    sealed class Page { public string session,chat,side,loader; public int context, revision = -1, failures; }

    internal static bool Mounted(ChatWallpaper.Options value, bool chat, bool side)
    {
        if (!value.NeedsSession) return true;
        return value.Enabled && value.Strength > 0 ? chat : side;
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
                if (stopping || !relaunch) { worker = null; return; }
                relaunch = false;
                status = "正在重新连接聊天壁纸…";
            }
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
            string alias;
            string executable = StoreClient(out alias);
            if (stopping) return;
            using (var pipe = new WallpaperPipe(executable,alias))
            {
                started = true;
                LaunchedPid=pipe.ClientId;
                pipe.PageChanged=()=>{try{changed.Set();}catch(ObjectDisposedException){}};
                try{pipe.Call("Target.setDiscoverTargets",new {discover=true},null);}
                catch(InvalidOperationException){}
                catch(TimeoutException){}
                var pages = new Dictionary<string,Page>();
                int previous = -1;
                string payload = null, lastMetrics = null;
                var waiting = Stopwatch.StartNew();
                do
                {
                    ChatWallpaper.Options value;
                    int version;
                    lock (gate)
                    {
                        if (relaunch && !pipe.Running) break;
                        value = options; version = revision; relaunch = false;
                    }
                    if (stopping || value.NativeLaunch) { value = new ChatWallpaper.Options { Enabled = false }; version = -2; }
                    var sidePicture = value.SidebarMode == "art"
                        ? new ChatWallpaper.PictureOptions { Strength=Limit(value.ArtOpacity,10,85), Blur=0, Zoom=Limit(value.ArtScale,120,250) }
                        : value.SidebarMode == "independent" ? value.Sidebar : null;
                    bool sideEnabled = sidePicture!=null && sidePicture.Enabled && sidePicture.Strength>0;
                    if (previous != version)
                    {
                        payload = json.Serialize(new { mode = value.SidebarMode, chat = Picture(value,0), sidebar = value.SidebarMode=="orbit"
                            ? (object)new { enabled=true, strength=Limit(value.OrbitOpacity,10,100) } : Picture(sidePicture,1),
                            reading=Limit(value.Reading,0,100), readWidth=Limit(value.ReadWidth,30,90),
                            edge=Limit(value.Edge,60,200),frost=Limit(value.Frost,0,100) });
                        if(!value.Enabled||value.Strength==0)images[0]=new Cached();
                        if(!sideEnabled)images[1]=new Cached();
                        previous = version;
                    }
                    IEnumerable targets;
                    try { targets = (IEnumerable)pipe.Call("Target.getTargets",null,null)["targetInfos"]; }
                    catch (Exception ex)
                    {
                        if (!(ex is TimeoutException || ex is InvalidOperationException)) throw;
                        if (stopping) break;
                        status = "等待客户端回应，正在重试…";
                        changed.WaitOne(1500);
                        continue;
                    }
                    var seen = new HashSet<string>();
                    bool applied = false, artVisible=false;
                    foreach (var item in targets)
                    {
                        var t = Map(item);
                        if ((string)t["type"] != "page" || !Workspace(t["url"])) continue;
                        var id = (string)t["targetId"];
                        seen.Add(id);
                        Page page = null;
                        try
                        {
                            if (!pages.TryGetValue(id,out page))
                            {
                                page = new Page { session = (string)pipe.Call("Target.attachToTarget",new { targetId=id, flatten=true },null)["sessionId"] };
                                pages.Add(id,page);
                                try{pipe.Call("Page.enable",null,page.session);}catch(InvalidOperationException){}
                            }
                            var tree = Map(pipe.Call("Page.getFrameTree",null,page.session)["frameTree"]);
                            var frame = Map(tree["frame"]);
                            if (!Workspace(frame["url"])) continue;
                            int context = Convert.ToInt32(pipe.Call("Page.createIsolatedWorld",new { frameId=frame["id"],worldName="CodexDragon.ChatWallpaper" },page.session)["executionContextId"]);
                            object loader;
                            frame.TryGetValue("loaderId",out loader);
                            bool fresh = page.context != context || page.loader != (string)loader;
                            if (fresh || page.revision != version)
                            {
                                var chat=value.Enabled && value.Strength>0 ? images[0].hash:null;
                                var side=sideEnabled ? images[1].hash:null;
                                var delta=json.Serialize(new {
                                    chat=chat!=null && (fresh||page.chat!=chat)?images[0].data:null,
                                    sidebar=side!=null && (fresh||page.side!=side)?images[1].data:null
                                });
                                var expression=fresh ? "("+code+")" : "globalThis.__codexDragonWallpaper.set";
                                var response = pipe.Call("Runtime.evaluate",new { contextId=context,expression=expression+"(Object.assign("+payload+",{images:"+delta+"}))",awaitPromise=true,returnByValue=true },page.session);
                                if (response.ContainsKey("exceptionDetails")) { page.context = 0; continue; }
                                page.chat=chat;page.side=side;
                                page.loader = (string)loader;
                                page.context = context; page.revision = version;
                            }
                            var metrics = Map(pipe.Call("Runtime.evaluate", new { contextId=context, expression="globalThis.__codexDragonWallpaper?.layout ? (globalThis.__codexDragonWallpaper.layout() ?? null) : false",returnByValue=true },page.session)["result"]);
                            page.failures = 0;
                            object layout;
                            if (!metrics.TryGetValue("value", out layout) || false.Equals(layout))
                            {
                                page.context = 0;
                                continue;
                            }
                            if (layout is Dictionary<string,object>)
                            {
                                SaveMetrics(json.Serialize(layout),ref lastMetrics);
                                var dimensions = Map(layout);
                                object visible;
                                bool hasChat = dimensions.TryGetValue("ChatPainted",out visible) && Convert.ToBoolean(visible);
                                bool hasSide = dimensions.TryGetValue("SidebarPainted",out visible) && Convert.ToBoolean(visible);
                                artVisible |= hasSide;
                                applied |= Mounted(value,hasChat,hasSide);
                            }
                            if (!value.NeedsSession) applied = true;
                        }
                        catch (TimeoutException) { status = "等待页面回应，正在重试…"; }
                        catch (InvalidOperationException)
                        {
                            if (page != null && ++page.failures >= 2)
                            {
                                pages.Remove(id);
                                try { pipe.Call("Target.detachFromTarget",new { sessionId=page.session },null); }
                                catch (InvalidOperationException) { }
                                catch (TimeoutException) { }
                            }
                        }
                    }
                    foreach (var id in pages.Keys.Where(key => !seen.Contains(key)).ToArray()) pages.Remove(id);
                    status = applied ? (value.NeedsSession ? "聊天壁纸已连接" : "聊天壁纸已关闭") : "等待兼容的聊天页面";
                    if (value.Enabled && value.Strength>0 && !applied && artVisible)
                        status="侧栏已挂载，等待聊天壁纸";
                    else if (value.SidebarMode=="orbit")
                        status=artVisible ? "星轨观测仪已挂载" : "等待固定侧栏";
                    else if (value.SidebarMode=="art")
                        status=artVisible ? "紫瞳插画已挂载" : "等待固定侧栏";
                    else if (!applied && waiting.Elapsed.TotalSeconds > 25) status = "当前布局未识别，原生界面仍可使用";
                    if (stopping) break;
                    changed.WaitOne(applied ? 6500 : 1050);
                } while (pipe.Running);
                status = Waiting;
            }
        }
        catch (Exception ex)
        {
            status = "壁纸连接失败 · " + ex.Message;
            if (!started && !stopping)
            {
                try { NativeWindowApi.OpenStore(); status = "已改用官方入口，壁纸暂停 · " + ex.Message; }
                catch (Exception error) { status += " · " + error.Message; }
            }
        }
        finally { images[0]=new Cached();images[1]=new Cached();try { File.Delete(metricsFile); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    }
    static bool Workspace(object url)
    {
        Uri address;
        return Uri.TryCreate(url as string, UriKind.Absolute,out address) && address.Scheme=="app" && address.Authority=="-" && address.AbsolutePath=="/index.html";
    }
    public void Dispose()
    {
        Thread current;
        lock (gate) { stopping = true; current = worker; changed.Set(); }
        if (current == null || current.Join(2200)) changed.Dispose();
    }
}
