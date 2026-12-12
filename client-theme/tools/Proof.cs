using System;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;

class Proof
{
    static Process Pipe(string exe,string args,bool write)
    {
        var info = new ProcessStartInfo(exe,"-loglevel error -y "+args);
        info.UseShellExecute=false; info.CreateNoWindow=true;
        info.RedirectStandardInput=write; info.RedirectStandardOutput=!write;
        return Process.Start(info);
    }
    const int W=1280,H=720;
    [STAThread] static void Main(string[] args)
    {
        var size=new Size(W,H);
        var bounds=VideoIntro.CoverViewport(size);
        var bg=new WriteableBitmap(W,H,96,96,PixelFormats.Bgra32,null);
        var art=new Image{Source=bg,Width=bounds.Width,Height=bounds.Height,Stretch=Stretch.Fill};
        Canvas.SetLeft(art,bounds.X);Canvas.SetTop(art,bounds.Y);
        var optics=new IntroOptics{OfflineProof=true,RefractionImage=new BitmapImage(new Uri(Path.GetFullPath("client-theme/assets/intro-eye.png")))};
        var layer=new Canvas();
        layer.Children.Add(art);
        var viewport=new Grid{ClipToBounds=true};
        viewport.Children.Add(layer);viewport.Children.Add(optics);
        var root=new Grid{Background=new SolidColorBrush(Color.FromRgb(239,236,248))};
        root.Children.Add(viewport);
        root.Measure(size);root.Arrange(new Rect(size));root.UpdateLayout();
        var buffer=new byte[W*H*4];
        Vector drift,velocity,start,tangent;
        VideoIntro.DriftAt(3,out start,out tangent);
        using(var reader=Pipe(args[0],"-i client-theme/assets/intro-plate.mp4 -frames:v 309 -vf scale=1280:720 -pix_fmt bgra -f rawvideo -",false))
        using(var writer=Pipe(args[0],"-f rawvideo -pix_fmt bgra -s 1280x720 -r 60 -i - -pix_fmt yuv420p -c:v libx264 -preset veryfast -crf 15 client-theme/bin/proof.mp4",true)){
            using(var output=writer.StandardInput.BaseStream)
            for(int i=0;i<309;i++){
                int offset=0;
                while(offset<buffer.Length){
                    int n=reader.StandardOutput.BaseStream.Read(buffer,offset,buffer.Length-offset);
                    if(n==0)throw new EndOfStreamException();
                    offset+=n;
                }
                bg.WritePixels(new Int32Rect(0,0,W,H),buffer,W*4,0);
                double t=i/60.0,p=Math.Max(0,t-3)/VideoIntro.ExitDuration;
                VideoIntro.DriftAt(t,out drift,out velocity);
                Point iris;
                var camera=VideoIntro.LensAt(bounds,size,p,drift,tangent,start,out iris);
                layer.RenderTransform=new MatrixTransform(camera);
                optics.DrawFrame(t,p,iris,bounds,camera);
                viewport.Opacity=IntroOptics.Ease(t/.18)*VideoIntro.ExitAlpha(p);
                var bmp=new RenderTargetBitmap(W,H,96,96,PixelFormats.Pbgra32);
                bmp.Render(root);bmp.CopyPixels(buffer,W*4,0);
                output.Write(buffer,0,buffer.Length);
                if(i%40==0)GC.Collect();
            }
            writer.WaitForExit();reader.WaitForExit();
            if(writer.ExitCode!=0||reader.ExitCode!=0)throw new IOException();
        }
    }
}
