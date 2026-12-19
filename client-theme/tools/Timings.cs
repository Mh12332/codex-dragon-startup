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
    [STAThread] static void Main(string[] args){
        if(Array.IndexOf(args,"--live")>=0){Live();return;}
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
            foreach(var delay in new[]{0,120,750}){
                string result="";
                var clip=new VideoIntro(DragonContext.IntroPath,DragonContext.PortraitPath,DragonContext.StillPath,
                    host.Handle,"full","mute",true,x=>result=x,null,()=>host.Handle);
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
                string folder=Path.GetFullPath("client-theme/assets"),status="";
                // The tall startup window letterboxes the movie. Check the
                // actual startup path here, and a wide preview after resume.
                host.ClientSize=mode=="full" ? new System.Drawing.Size(1038,1110) : new System.Drawing.Size(1280,720);
                bool fallback=mode=="fallback";
                bool focus=mode=="focus", away=false;
                var intro=new VideoIntro(folder+(fallback?"/missing.mp4":"/intro-plate.mp4"),folder+"/intro-portrait.png",folder+"/intro-eye.png",host.Handle,
                    fallback||focus?"full":mode,focus?"all":"mute",mode!="full",x=>status=x,null,()=>away?IntPtr.Zero:host.Handle);
                var stems=focus?SilentStems(intro):null;
                bool checkedAudio=false;
                var sw=System.Diagnostics.Stopwatch.StartNew();
                intro.Open();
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
                Console.WriteLine(VideoIntro.LastStats);Console.WriteLine(mode+" "+sw.ElapsedMilliseconds+" "+status);
                if(!intro.IsClosed || !intro.Completed || (fallback ? !status.Contains("立绘") : status!="片头已正常结束"))throw new Exception(status);
                if(sw.ElapsedMilliseconds<(mode=="still"?840:mode=="short"?1140:fallback?5140:focus?13000:11200))throw new Exception("premature exit: "+mode);
            }
        }
    }
}
