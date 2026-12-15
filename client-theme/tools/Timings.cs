using System;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using Forms=System.Windows.Forms;

class Timings {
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
            foreach(var mode in new[]{"short","still","full","fallback","focus"}){
                string folder=Path.GetFullPath("client-theme/assets"),status="";
                bool fallback=mode=="fallback";
                bool focus=mode=="focus", away=false;
                var intro=new VideoIntro(folder+(fallback?"/missing.mp4":"/intro-plate.mp4"),folder+"/intro-portrait.png",folder+"/intro-eye.png",host.Handle,
                    fallback||focus?"full":mode,"mute",true,x=>status=x,null,()=>away?IntPtr.Zero:host.Handle);
                var sw=System.Diagnostics.Stopwatch.StartNew();
                intro.Open();
                // Keep the real playback monitor running. Simulate focus changing
                // 1.44 s into playback, well beyond the old 850 ms cutoff.
                long left=-1; double paused=-1;
                while(!intro.IsClosed && sw.ElapsedMilliseconds<13000){
                    Forms.Application.DoEvents();
                    if(focus && left<0 && intro.PlayedSeconds>=1.44){left=sw.ElapsedMilliseconds;away=true;}
                    if(away && intro.Paused){
                        if(paused<0)paused=intro.PlayedSeconds;
                        if(intro.PlayedSeconds!=paused)throw new Exception("clock advanced while paused");
                        if(sw.ElapsedMilliseconds-left>1800)away=false;
                    }
                    Thread.Sleep(3);
                }
                if(focus && (intro.Interruptions!=1 || paused<1.44 || intro.PlayedSeconds<5.14))throw new Exception("resume failed");
                Console.WriteLine(VideoIntro.LastStats);Console.WriteLine(mode+" "+sw.ElapsedMilliseconds+" "+status);
                if(!intro.IsClosed || !intro.Completed || (fallback ? !status.Contains("立绘") : status!="片头已正常结束"))throw new Exception(status);
                if(sw.ElapsedMilliseconds<(mode=="still"?840:mode=="short"?1140:5140))throw new Exception("premature exit: "+mode);
            }
        }
    }
}
