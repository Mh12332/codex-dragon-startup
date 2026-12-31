using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using Row = System.Collections.Generic.Dictionary<string,object>;
using Opt = ChatWallpaper.Options;

// Uses the real session worker and reply wait against synthetic page metadata.
// A supplied pipe factory bypasses both package discovery and client fallback.
static class SessionShutdownTests
{
    static int checks;
    static void Check(bool condition,string message)
    {
        if (!condition) throw new Exception(message);
        checks++;
    }
    static void Until(Func<bool> ready,string message)
    {
        Check(SpinWait.SpinUntil(ready,4000),message);
    }

    sealed class MockPipe : IWallpaperPipe
    {
        public int ClientId { get { return 1234; } }
        public bool Running { get { Interlocked.Increment(ref loops); return !disposed; } }
        public Action PageChanged { get; set; }
        internal readonly List<string> clear = new List<string>();
        internal readonly List<string> applications = new List<string>();
        internal volatile bool disposed,blocked,cancelled;
        internal volatile int scans,paints,disabled;
        internal int loops;
        internal volatile int windows=1,foreground=1;
        internal string pause,slow,failed,error;
        internal Action beforeFirstPaint;

        static object Parameter(object value,string name)
        {
            return value.GetType().GetProperty(name).GetValue(value,null);
        }
        void Block(string phase,CancellationToken cancel)
        {
            if (phase!=pause) return;
            blocked=true;
            using (var empty = new BlockingCollection<Row>())
            {
                // Invoke the same cancellable reply wait as the resident tray.
                try { WallpaperPipe.AwaitReply(empty,99,cancel); }
                catch (OperationCanceledException) { cancelled=true; throw; }
            }
        }
        Row Reject(string message)
        {
            error=message;
            throw new InvalidOperationException(message);
        }
        public Row Call(string method,object parameters,string session,CancellationToken cancel)
        {
            cancel.ThrowIfCancellationRequested();
            if (disposed) return Reject("request after dispose");
            switch (method)
            {
                case "Target.setDiscoverTargets": return new Row();
                case "Target.getTargets":
                    scans++;
                    Block(scans==1?"discovery":"refresh",cancel);
                    var targets=new List<Row> {
                        new Row {{"type","page"},{"url","https://example.invalid/"},{"targetId","external"}},
                        new Row {{"type","worker"},{"url","app://-/index.html"},{"targetId","worker"}}
                    };
                    for (int i=1;i<=windows;i++)
                        targets.Add(new Row {{"type","page"},{"url","app://-/index.html"},{"targetId",i.ToString()}});
                    return new Row {{"targetInfos",targets}};
                case "Target.attachToTarget":
                    string id=(string)Parameter(parameters,"targetId");
                    if (id=="external" || id=="worker") return Reject("touched an unrelated target");
                    return new Row {{"sessionId",id}};
                case "Page.enable": return new Row();
                case "Page.getFrameTree":
                    var frame=new Row {{"id","frame"+session},{"loaderId","loader"},{"url","app://-/index.html"}};
                    return new Row {{"frameTree",new Row {{"frame",frame}}}};
                case "Page.createIsolatedWorld":
                    Block("world",cancel);
                    var update=beforeFirstPaint;
                    beforeFirstPaint=null;
                    if (update!=null) update();
                    return new Row {{"executionContextId",100+Int32.Parse(session)}};
                case "Runtime.evaluate":
                    if ((int)Parameter(parameters,"contextId")!=100+Int32.Parse(session))
                        return Reject("wrong context");
                    string script=(string)Parameter(parameters,"expression");
                    if (script.StartsWith("globalThis.__codexDragonWallpaper?.set?.(",StringComparison.Ordinal))
                    {
                        if (!script.Contains("chat:{enabled:false}") || !script.Contains("sidebar:{enabled:false}") ||
                            script.Contains("data:") || script.Contains("images:") || script.Length>240)
                            return Reject("shutdown sent media or left a layer on");
                        clear.Add(session);
                        if (failed==session) throw new InvalidOperationException("mock closed window");
                        if (slow==session) Block("slow cleanup",cancel);
                        return new Row();
                    }
                    if (script.StartsWith("globalThis.__codexDragonWallpaper?.layout",StringComparison.Ordinal))
                    {
                        Block("layout",cancel);
                        var metrics=new Row {{"ChatPainted",true},{"SidebarPainted",true},
                            {"DragonDay",session=="1"},{"MotionReason",session=="1"?"unavailable":"playing"},
                            {"DragonVideos",session=="1"?0:1},{"DragonPlaying",session!="1"},
                            {"DragonVisible",foreground!=-Int32.Parse(session)},{"DragonFocused",session==foreground.ToString()},
                            {"DragonPaintMs",session=="1"?1.7:2.6}};
                        return new Row {{"result",new Row {{"value",metrics}}}};
                    }
                    if (!script.Contains("Object.assign(")) return Reject("unexpected renderer command");
                    applications.Add(script);
                    if (script.Contains("\"chat\":{\"enabled\":false")) disabled++;
                    else paints++;
                    Block("apply",cancel);
                    return new Row();
                default: return Reject("unexpected method "+method);
            }
        }
        public void Dispose() { disposed=true; }
    }

    static Opt Active(int level=57)
    {
        return new Opt { Enabled=true, SidebarMode="shared", Strength=level };
    }
    static void FollowForeground(string root)
    {
        var pipe=new MockPipe { windows=2 };
        var cache=Path.Combine(root,"chat-wallpaper-layout.json");
        using(var session=new WallpaperSession(Path.Combine(root,"sample.png"),root,()=>pipe)){
            session.Update(Active());
            session.Launch();
            Until(()=>session.Status=="聊天壁纸已连接"&&session.PageMode=="light","first window");
            foreach(int focus in new[]{2,0,-2,2}){
                var old=session.Performance;
                pipe.foreground=focus;
                pipe.PageChanged();
                Until(()=>session.Performance!=old,"rescan on focus");
                bool first=focus==-2;
                string feedbackReason,feedbackMode,project;
                var stats=session.Feedback(out feedbackReason,out feedbackMode,out project).Sample;
                Check(feedbackReason==session.MotionReason&&feedbackMode==session.PageMode&&project==null,"selected page feedback matches counters");
                Check(stats!=null&&stats.Pages==2&&stats.Visible==(first?1:2),"account for all connected windows");
                Check(stats.PaintMs==(first?1.7:2.6)&&session.PageMode==(first?"light":"dark")&&
                    session.MotionReason==(first?"unavailable":"playing"),"preview must follow foreground and avoid hidden windows, focus="+focus);
                Check(pipe.paints==2,"no media reload on focus");
            }
            pipe.windows=0;pipe.PageChanged();
            Until(()=>session.Performance.Sample==null&&session.Status!="聊天壁纸已连接","empty client");
            Check(!File.Exists(cache)&&session.PageMode==null,"last window closed left stale layout");
            pipe.windows=1;pipe.PageChanged();
            Until(()=>session.Status=="聊天壁纸已连接"&&File.Exists(cache),"same geometry after reopening");
        }
    }
    static void Scenario(string root,string phase,int windows=1)
    {
        var pipe=new MockPipe { pause=phase,windows=windows };
        var session=new WallpaperSession(Path.Combine(root,"sample.png"),root,()=>pipe);
        var elapsed=new Stopwatch();
        using (session)
        {
            if (phase=="slow cleanup") pipe.slow="1";
            if (phase=="closed window") pipe.failed="1";
            if (phase=="newer revision") pipe.beforeFirstPaint=()=>session.Update(Active(24));
            session.Update(Active());
            session.Launch();
            if (phase=="refresh")
            {
                Until(()=>session.Status=="聊天壁纸已连接","initial connection");
                pipe.PageChanged();
            }
            if (new[]{"discovery","world","apply","layout","refresh"}.Contains(phase))
                Until(()=>pipe.blocked,"did not reach "+phase);
            else
                Until(()=>session.Status=="聊天壁纸已连接","initial mount: "+phase+" / "+session.Status);
            if (phase=="disable" || phase=="re-enable")
            {
                Check(session.PageMode=="light"&&session.MotionReason=="unavailable","do not mix status from two pages");
                var load=session.Performance;
                Check(load.FirstMs>=0&&load.Sample!=null&&load.Sample.Pages==2&&load.Sample.Videos==1&&
                    load.Sample.Playing==1&&load.Sample.Visible==2&&load.Sample.Focused==1&&load.Sample.PaintMs==1.7,"aggregate active pages, selected timing");
                Check(!File.ReadAllText(Path.Combine(root,"chat-wallpaper-layout.json")).Contains("DragonPaintMs"),"no performance log in preview");
                session.Update(new Opt {NativeLaunch=true,Enabled=false});
                Until(()=>pipe.disabled==windows && session.Status=="聊天壁纸已关闭","disable both layers");
                Check(session.PageMode==null&&session.MotionReason==null,"disable drops stale page status");
                Check(session.Performance.Sample==null,"no stale counters in off state");
                Check(!File.Exists(Path.Combine(root,"chat-wallpaper-layout.json")),"disable retires preview layout");
                int count=pipe.scans,loops=Volatile.Read(ref pipe.loops);
                pipe.PageChanged();
                Until(()=>Volatile.Read(ref pipe.loops)>loops,"idle wake");
                Check(count==pipe.scans,"disabled session still queries targets");
                if (phase=="re-enable")
                {
                    session.Update(Active());
                    Until(()=>pipe.paints==windows*2 && session.Status=="聊天壁纸已连接","re-enable");
                    Check(session.PageMode=="light"&&session.MotionReason=="unavailable","re-enabled page status");
                    Check(session.Performance.ApplyMs>=0&&session.Performance.Sample.Playing==1,"re-enabled timing");
                    Check(File.Exists(Path.Combine(root,"chat-wallpaper-layout.json")),"re-enabled preview layout");
                }
            }
            if (phase=="delta")
            {
                session.Update(Active(33));
                Until(()=>pipe.paints==windows*2,"apply without retransmitting imagery");
            }
            elapsed.Start();
        }
        elapsed.Stop();
        session.Dispose(); // repeat disposal must be harmless
        session.Update(Active());
        session.Launch();
        Check(pipe.error==null,pipe.error);
        Check(pipe.disposed && session.LaunchedPid==0 && pipe.PageChanged==null,"worker survived shutdown");
        if (pipe.blocked) Check(pipe.cancelled,"reply wait was not interrupted");
        var expected=phase=="discovery"||phase=="world"||phase=="disable"?0:windows;
        Check(pipe.clear.OrderBy(x=>x).SequenceEqual(Enumerable.Range(1,expected).Select(n=>n.ToString())),"missed or duplicate cleanup: "+phase);
        if (phase=="newer revision")
            Check(pipe.applications.Count==1 && pipe.applications[0].Contains("\"strength\":24"),"obsolete image was sent");
        if (phase=="delta")
            Check(pipe.applications[0].Contains("data:image/png;base64,") && !pipe.applications.Last().Contains("data:image/png;base64,"),"duplicate image transfer");
        if (phase=="slow cleanup") Check(pipe.blocked && pipe.cancelled,"missing cleanup deadline");
        Check(!File.Exists(Path.Combine(root,"chat-wallpaper-layout.json")),"stale metrics file");
        Console.WriteLine("PASS shutdown {0}: {1} ms, cleared {2} page(s)",phase,elapsed.ElapsedMilliseconds,pipe.clear.Count);
    }

    static int Main()
    {
        try { Run();return 0; }
        catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
    static void Run()
    {
        var request = "{\"label\":\"星轨 🌙\",\"data\":\"" + new string('x',1024*1024) + "\"}";
        var packet = WallpaperPipe.Packet(request);
        Check(packet[packet.Length-1] == 0 && System.Text.Encoding.UTF8.GetString(packet,0,packet.Length-1) == request,"UTF-8 packet");
        using (var replies = new BlockingCollection<Row>())
        {
            var expected=new Row();
            replies.Add(new Row {{"id",1},{"error","stale"}});
            replies.Add(new Row {{"id",2},{"result",expected}});
            Check(ReferenceEquals(expected,WallpaperPipe.AwaitReply(replies,2,CancellationToken.None)),"late reply");
        }
        var root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"session-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var sample=Path.Combine(root,"sample.png");
        try
        {
            File.WriteAllBytes(sample,Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII="));
            foreach (string phase in new[]{"discovery","world","apply","layout","refresh","idle","delta","newer revision"})
                Scenario(root,phase);
            foreach (string phase in new[]{"slow cleanup","closed window","disable","re-enable"})
                Scenario(root,phase,2);
            FollowForeground(root);
        }
        finally
        {
            File.Delete(sample);
            if(!Directory.EnumerateFileSystemEntries(root).Any()) Directory.Delete(root);
        }
        Console.WriteLine("PASS "+checks+" session shutdown checks");
    }
}
