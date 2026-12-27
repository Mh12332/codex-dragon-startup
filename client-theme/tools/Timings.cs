using System;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using Forms=System.Windows.Forms;

class Timings {
    // Mute only the three test players. Exercise decoder clocks and resume
    // without changing the system mixer or emitting sound during tests.
    static object Field(object target, string key) {
        return target.GetType().GetField(key, System.Reflection.BindingFlags.NonPublic |
            System.Reflection.BindingFlags.Instance).GetValue(target);
    }
    static MediaPlayer[] SilentStems(VideoIntro intro) {
        var players = new MediaPlayer[3];
        var items = (Array)Field(Field(intro,"audio"),"stems");
        for (int i=0;i<3;i++) {
            players[i]=(MediaPlayer)Field(items.GetValue(i),"Player");
            players[i].IsMuted=true;
        }
        return players;
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern IntPtr SendMessage(IntPtr hwnd,int msg,IntPtr wParam,IntPtr lParam);
    sealed class TestWindow : Forms.Form {
        protected override bool ShowWithoutActivation { get { return true; } }
    }
    static void EarlyExitChecks(IntPtr host)
    {
        bool escape=false;
        string status="";
        var clip=new VideoIntro(DragonContext.IntroPath,DragonContext.PortraitPath,DragonContext.StillPath,
            host,"full","mute",true,x=>status=x,null,()=>host,()=>escape);
        clip.Open();
        // No message pump yet, so no decoder callbacks. Drive only this
        // window's monitor without synthesizing keyboard events on Windows.
        if (clip.IsPlaying || Field(clip,"optics")!=null ||
            ((System.Windows.Controls.Image)Field(clip,"restingFrame")).Source!=null)
            throw new Exception("Unexpected eager fallback initialization");
        escape=true;
        typeof(VideoIntro).GetMethod("MonitorPlayback",System.Reflection.BindingFlags.NonPublic |
            System.Reflection.BindingFlags.Instance).Invoke(clip,null);
        var watch=System.Diagnostics.Stopwatch.StartNew();
        while(!clip.IsClosed && watch.ElapsedMilliseconds<1000)Forms.Application.DoEvents();
        if(!clip.IsClosed || clip.Completed || clip.OwnerLost || status!="已手动跳过片头")
            throw new Exception("Could not skip before the decoder opened: "+status);
        var missing=new VideoIntro(null,null,null,host,"full","mute",false,x=>status=x,null,()=>host,()=>false);
        missing.Open();
        if(!missing.IsClosed || missing.OwnerLost || missing.Completed || !status.Contains("已跳过"))
            throw new Exception("Missing movie and stills must release workspace");
        Console.WriteLine("PASS Esc during loading, lazy fallback and missing assets");
    }
    static void Live()
    {
        NativeWindowApi.SetProcessDpiAwarenessContext(new IntPtr(-4));
        var host=NativeWindowApi.CodexHost(IntPtr.Zero);
        if(host==null || host.Window==IntPtr.Zero || host.Window!=NativeWindowApi.GetForegroundWindow()){
            Console.WriteLine("No foreground Codex workspace. Left desktop untouched.");
            Environment.ExitCode=2;return;
        }
        var intro=new VideoIntro(DragonContext.IntroPath,DragonContext.PortraitPath,DragonContext.StillPath,
            host.Window,"full","mute",false,Console.WriteLine);
        intro.Open();
        var watch=System.Diagnostics.Stopwatch.StartNew();
        long next=0;
        while(!intro.IsClosed && watch.ElapsedMilliseconds<28000){
            Forms.Application.DoEvents();
            if(!intro.IsClosed && watch.ElapsedMilliseconds>next){
                host=NativeWindowApi.CodexHost(host==null?IntPtr.Zero:host.Window);
                if(host!=null)intro.FollowWorkspace(host.Window);
                next=watch.ElapsedMilliseconds+135;
            }
            Thread.Sleep(3);
        }
        Console.WriteLine(VideoIntro.LastStats);
        if(!intro.Completed || intro.PlayedSeconds<5.14)Environment.ExitCode=1;
    }
    static void MoviePreview(){
        var sample=StudioShowcase.Create((h,o)=>{});
        var preview=(StudioPreview)Field(sample,"preview");
        if(preview.PlayingMovie)throw new Exception("unexpected autoplay");
        // The welcome gallery opens on a still. Select the video explicitly
        // so this test exercises the movie decoder regardless of the cover.
        DragonStudio.ApplyPreset(preview.Value,"astra","full");
        if(!ThemeFile.IsMovie(preview.Value.Image))throw new Exception("Missing movie preset");
        string message=null;
        preview.StartMovie(text=>message=text);
        var sw=System.Diagnostics.Stopwatch.StartNew();
        while(preview.PlayingMovie && sw.ElapsedMilliseconds<7200){
            Forms.Application.DoEvents();
            if(preview.MovieReady&&((MediaPlayer)Field(preview,"player")).Position.TotalMilliseconds>=250)break;
            Thread.Sleep(5);
        }
        var video=(MediaPlayer)Field(preview,"player");
        if(!preview.MovieReady||video==null||!video.IsMuted||video.Position.TotalMilliseconds<250)
            throw new Exception("Wallpaper preview failed "+message);
        preview.Value.SidebarMode="shared";preview.Value.Blur=4;
        preview.Measure(new Size(760,456));preview.Arrange(new Rect(0,0,760,456));preview.UpdateLayout();
        if(Field(preview,"blurred")==null)throw new Exception("Blurred movie path missing");
        sample.Build(1);
        if(preview.PlayingMovie)throw new Exception("Preview did not stop on navigation");
        preview.StartMovie(text=>{});
        sample.Close();
        if(preview.PlayingMovie)throw new Exception("Preview still alive after closing");
        Console.WriteLine("PASS on-demand silent wallpaper playback, blur and decoder release");
    }

    [STAThread] static int Main(string[] args){
        try { Run(args);return Environment.ExitCode; }
        catch(Exception error) {
            Console.Error.WriteLine("FAIL "+error.GetType().Name+" / "+error.Message);
            Console.Error.WriteLine(error.StackTrace);
            return 1;
        }
    }
    static void Run(string[] args){
        if(Array.IndexOf(args,"--live")>=0){Live();return;}
        MoviePreview();
        int samples=0;
        foreach(var size in new[]{new Size(1280,720),new Size(2560,1440),new Size(3840,2160),new Size(720,960),new Size(800,600),new Size(3440,1440)}){
            var rect=VideoIntro.CoverViewport(size);
            for(int i=0;i<=130;i++){
                Vector drift,v;VideoIntro.DriftAt(3+i*.068,out drift,out v);
                for(int j=0;j<=129;j++){
                    Point iris;
                    var m=VideoIntro.LensAt(rect,size,j/129.0,drift,v,drift,out iris);
                    m.Invert();
                    foreach(var point in new[]{new Point(),new Point(size.Width,0),new Point(0,size.Height),new Point(size.Width,size.Height)})
                        if(!rect.Contains(m.Transform(point)))throw new Exception("Uncovered corner "+size+" "+i+" "+j);
                    samples++;
                }
            }
        }
        Console.WriteLine("Covered viewport, samples "+samples);
        using(var host=new TestWindow{Width=1280,Height=720,ShowInTaskbar=false,StartPosition=Forms.FormStartPosition.Manual,Location=new System.Drawing.Point(-20000,-20000)}){
            host.Show();
            EarlyExitChecks(host.Handle);
            foreach(var delay in new[]{0,120,750}){
                string result="";
                var clip=new VideoIntro(DragonContext.IntroPath,DragonContext.PortraitPath,DragonContext.StillPath,
                    host.Handle,"full","mute",true,x=>result=x,null,()=>host.Handle,()=>false);
                clip.Open();
                var timer=System.Diagnostics.Stopwatch.StartNew();
                while(clip.PlayedSeconds*1000<delay && timer.ElapsedMilliseconds<6000){
                    Forms.Application.DoEvents();Thread.Sleep(3);
                }
                var hwnd=new System.Windows.Interop.WindowInteropHelper(clip).Handle;
                timer.Restart();
                SendMessage(hwnd,0x0201,new IntPtr(1),new IntPtr(0x00640064));
                while(!clip.IsClosed && timer.ElapsedMilliseconds<1000)Forms.Application.DoEvents();
                if(!clip.IsClosed || clip.OwnerLost || result!="已手动跳过片头" || timer.ElapsedMilliseconds>=1000)
                    throw new Exception("click skip failed: "+result);
                Console.WriteLine("PASS click at {0} ms, closed in {1} ms",delay,timer.ElapsedMilliseconds);
            }
            foreach(var mode in new[]{"short","still","full","fallback","focus"}){
                Console.WriteLine("Testing "+mode);
                string folder=Path.GetFullPath("client-theme/assets"),status="";
                // The tall startup window letterboxes the movie. Check the
                // actual startup path here, and a wide preview after resume.
                host.ClientSize=mode=="full" ? new System.Drawing.Size(1038,1110) : new System.Drawing.Size(1280,720);
                bool fallback=mode=="fallback";
                bool focus=mode=="focus", away=false;
                var intro=new VideoIntro(folder+(fallback?"/missing.mp4":"/intro-plate.mp4"),folder+"/intro-portrait.png",folder+"/intro-eye.png",host.Handle,
                    fallback||focus?"full":mode,focus||fallback?"all":"mute",mode!="full",x=>status=x,null,()=>away?IntPtr.Zero:host.Handle,()=>false);
                var stems=focus||fallback?SilentStems(intro):null;
                bool checkedAudio=false,rewound=false;
                var sw=System.Diagnostics.Stopwatch.StartNew();
                intro.Open();
                if(fallback && (Field(intro,"audio")==null || Field(intro,"optics")==null))
                    throw new Exception("Fallback lost selected soundtrack or optics");
                // Keep the real playback monitor running. Simulate focus changing
                // 1.44 s into playback, well beyond the old 850 ms cutoff.
                int fixedFrames=0;
                double finalClock=0;
                long left=-1; double paused=-1;
                while(!intro.IsClosed && sw.ElapsedMilliseconds<19000){
                    Forms.Application.DoEvents();
                    if((mode=="full" || focus) && !intro.IsClosed && intro.PlayedSeconds>=9.45){
                        var clock=((System.Windows.Controls.MediaElement)Field(intro,"player")).Position.TotalSeconds;
                        if(!((MatrixTransform)Field(intro,"camera")).Matrix.IsIdentity || Field(intro,"readiness")!=null)
                            throw new Exception("Cinema moved or tracked the composer at "+clock);
                        var box=(Rect)Field(intro,"artworkBounds");
                        var view=((FrameworkElement)Field(intro,"viewport")).RenderSize;
                        if(box.IsEmpty || Math.Abs(box.X*2+box.Width-view.Width)>.5 || Math.Abs(box.Y*2+box.Height-view.Height)>.5)
                            throw new Exception("Cinema lost its center at "+clock);
                        if(clock>=10.72 && clock>finalClock){fixedFrames++; finalClock=clock;}
                    }
                    if(focus && left<0 && intro.PlayedSeconds>=1.44){left=sw.ElapsedMilliseconds;away=true;}
                    // Force one muted stem out of sync, simulating a decoder
                    // which starts from zero after the portrait is on screen.
                    if(fallback && !rewound && !intro.IsClosed && intro.PlayedSeconds>=1.25){
                        stems[0].Position=TimeSpan.Zero;
                        rewound=true;
                    }
                    if(fallback && !checkedAudio && !intro.IsClosed && intro.PlayedSeconds>=2.8){
                        for(int i=0;i<stems.Length;i++){
                            var p=stems[i];
                            Console.WriteLine("Fallback track {0}, position {1:F3} at {2:F3}s",i,p.Position.TotalSeconds,intro.PlayedSeconds);
                            if(!rewound || !p.IsMuted || p.Position.TotalSeconds<1 || Math.Abs(p.Position.TotalSeconds-intro.PlayedSeconds)>.32)
                                throw new Exception("Fallback soundtrack did not advance on track "+i);
                        }
                        checkedAudio=true;
                    }
                    if(focus && !checkedAudio && intro.PlayedSeconds>=7.45 && !intro.IsClosed) {
                        double film=((System.Windows.Controls.MediaElement)Field(intro,"player")).Position.TotalSeconds;
                        foreach(var p in stems) {
                            double offset=p.Position.TotalSeconds-film;
                            Console.WriteLine("Stem offset vs video after resume: {0:F3}s",offset);
                            if(Math.Abs(offset)>.16 || film<7)throw new Exception("stem sync");
                        }
                        checkedAudio=true;
                    }
                    if(away && intro.Paused){
                        if(paused<0)paused=intro.PlayedSeconds;
                        if(intro.PlayedSeconds!=paused)throw new Exception("clock advanced while paused");
                        if(sw.ElapsedMilliseconds-left>1800)away=false;
                    }
                    Thread.Sleep(3);
                }
                if(mode=="full" || focus) {
                    if(finalClock<11.2 || fixedFrames<3)throw new Exception("Missed the cinema fade");
                    Console.WriteLine("PASS fixed fade ({0}), {1} samples through {2:F3}s",mode,fixedFrames,finalClock);
                }
                if(focus && (!checkedAudio || intro.Interruptions!=1 || paused<1.44 || intro.PlayedSeconds<11.2))throw new Exception("resume failed");
                if(fallback && !checkedAudio)throw new Exception("Missing fallback audio sample");
                Console.WriteLine(VideoIntro.LastStats);Console.WriteLine(mode+" "+sw.ElapsedMilliseconds+" "+status);
                if(!intro.IsClosed || !intro.Completed || (fallback ? !status.Contains("立绘") : status!="片头已正常结束"))throw new Exception(status);
                if(sw.ElapsedMilliseconds<(mode=="still"?840:mode=="short"?1140:fallback?5140:focus?13000:11200))throw new Exception("premature exit: "+mode);
            }
        }
    }
}
