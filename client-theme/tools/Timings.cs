using System;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using Forms=System.Windows.Forms;

class Timings {
    [STAThread] static void Main(){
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
        using(var host=new Forms.Form{Width=1280,Height=720,ShowInTaskbar=false,StartPosition=Forms.FormStartPosition.Manual,Location=new System.Drawing.Point(-20000,-20000)}){
            host.Show();
            foreach(var mode in new[]{"short","still","full"}){
                string folder=Path.GetFullPath("client-theme/assets"),status="";
                var intro=new VideoIntro(folder+"/intro-plate.mp4",folder+"/intro-portrait.png",folder+"/intro-eye.png",host.Handle,mode,"mute",true,x=>status=x);
                var sw=System.Diagnostics.Stopwatch.StartNew();
                intro.Open();
                // Offscreen windows cannot reliably keep Windows foreground focus.
                ((DispatcherTimer)typeof(VideoIntro).GetField("monitor",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(intro)).Stop();
                while(!intro.IsClosed && sw.ElapsedMilliseconds<9500){Forms.Application.DoEvents();Thread.Sleep(3);}
                Console.WriteLine(VideoIntro.LastStats);Console.WriteLine(mode+" "+sw.ElapsedMilliseconds+" "+status);
                if(!intro.IsClosed||status!="片头已正常结束")throw new Exception(status);
            }
        }
    }
}
