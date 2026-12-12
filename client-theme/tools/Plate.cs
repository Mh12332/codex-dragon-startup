using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;

// Offline renderer. Coordinates for the motion field are in 1024 x 576 artwork units.
class Plate {
    const int W=2560,H=1440,S=16;
    static byte[] source=new byte[W*H*4], frame=new byte[W*H*4];
    static double Bell(double x){return Math.Exp(-x*x);}
    static double Ease(double x){x=Math.Max(0,Math.Min(1,x));return x*x*(3-2*x);}
    static double Blink(double t){return Ease((t+.09)/.08)*(1-Ease((t-.02)/.155));}
    static PointF Offset(double x,double y,double t){
        double wind=1.68*t+x*.013;
        double tips=Ease((695-x)/175)*Ease((x-200)/170);
        double locks=tips*(7*Bell((y-335)/43)*Math.Sin(wind)+
            9*Bell((y-410)/45)*Math.Sin(wind-1.55)+4*Bell((y-277)/40)*Math.Sin(wind+.67));
        double fringe=Bell((x-619)/60)*Bell((y-237)/94);
        double body=Bell((x-751)/108)*Bell((y-413)/85);
        double veil=Ease((y+.56*(x-830)-397)/115);
        double breath=Math.Sin(t*1.46-.7);
        double dx=3.8*fringe*Math.Sin(wind+.9)+tips*3*Math.Cos(wind)+
            body*breath*.75+veil*4*Math.Sin(t*1.02+y*.012);
        double dy=locks+body*breath*2.45+veil*4*Math.Cos(t*1.31+x*.01);
        return new PointF((float)(dx*2.5),(float)(dy*2.5));
    }
    // Bilinear interpolation of BGRA pairs, with an independently sampled lattice per frame.
    static unsafe uint Mix(uint a,uint b,uint f){
        uint mask=0xff00ff;
        return ((((a&mask)*(256-f)+(b&mask)*f)>>8)&mask) |
            ((((a>>8)&mask)*(256-f)+((b>>8)&mask)*f)&0xff00ff00);
    }
    static unsafe void Render(double t){
        Parallel.For(0,H/S,j=>{
            fixed(byte* input=source,output=frame){
                uint* src=(uint*)input; uint* dst=(uint*)output;
                PointF a=Offset(0,j*S*.4,t),b=Offset(0,(j+1)*S*.4,t);
                for(int i=0;i<W;i+=S){
                    PointF c=Offset((i+S)*.4,j*S*.4,t),d=Offset((i+S)*.4,(j+1)*S*.4,t);
                    for(int k=0;k<S;k++){
                        int y=j*S+k;
                        float u=k/(float)S;
                        float ox=a.X+u*(b.X-a.X),oy=a.Y+u*(b.Y-a.Y);
                        int x0=(int)((i+ox)*65536),y0=(int)((y+oy)*65536);
                        int sx=65536+(int)((c.X+u*(d.X-c.X)-ox)*4096),sy=(int)((c.Y+u*(d.Y-c.Y)-oy)*4096);
                        for(int x=i;x<i+S;x++,x0+=sx,y0+=sy){
                            int X=x0>>16,Y=y0>>16;
                            if(X<0)X=0;if(X>=W-1)X=W-2;
                            if(Y<0)Y=0;if(Y>=H-1)Y=H-2;
                            uint* p=src+Y*W+X;
                            uint f=(uint)(x0>>8)&255;
                            dst[y*W+x]=Mix(Mix(p[0],p[1],f),Mix(p[W],p[W+1],f),(uint)(y0>>8)&255);
                        }
                    }
                    a=c;b=d;
                }
            }
        });
        double close=Blink(t-2.30)+Blink(t-6.92)+Blink(t-10.64);
        if(close>0){Eye(2213,2393,close,false);Eye(2021,2121,close,true);}
    }
    // Trace upper lashes and compress only the visible iris under the lowering eyelid.
    static unsafe void Eye(int left,int right,double close,bool far){
        fixed(byte* input=source,output=frame){
            uint* src=(uint*)input; uint* dst=(uint*)output;
            for(int x=(int)Math.Ceiling(left/1.2);x<right/1.2;x++){
                double u=(x*1.2-left)/(right-left), arch=4*u*(1-u);
                double line=far?760-9*u:687-45*u;
                double lid=line-(far?32:25)*arch;
                double lower=line+(far?39:44)*arch;
                double moved=(lower-lid)*close;
                for(int y=(int)((lid-32)/1.2);y<(lower+9)/1.2;y++){
                    double v=y*1.2;
                    double top=lid-30, edge=lid+moved;
                    uint orig=src[y*W+x],color=orig;
                    uint skin=Mix(0xffd4adbd,0xffeacbd3,(uint)(Ease((v-top)/62)*256));
                    double alpha=Ease((v-top)/15)*Ease((lower+11-v)/11);
                    double thickness=(far?5:6)*(0.45+.55*arch);
                    if(v<=edge+thickness+2){
                        double lash=Ease((thickness+1.5-Math.Abs(v-edge))/2.6);
                        color=Mix(skin,0xff503955,(uint)(lash*246));
                    }else{
                        color=Mix(orig,skin,(uint)(256*Ease((close-.68)/.28)));
                    }
                    dst[y*W+x]=Mix(orig,color,(uint)(256*alpha*Ease(arch*4)*Ease(close*4)));
                }
            }
        }
    }
    static unsafe void Main(string[] args){
        using(var img=new Bitmap("client-theme/assets/intro-portrait.png")){
            if(img.Width!=W||img.Height!=H)throw new InvalidDataException();
            var data=img.LockBits(new Rectangle(0,0,W,H),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
            System.Runtime.InteropServices.Marshal.Copy(data.Scan0,source,0,source.Length);
            img.UnlockBits(data);
        }
        if(args.Length==1){
            Render(2.30);
            fixed(byte* ptr=frame)using(var bmp=new Bitmap(W,H,W*4,PixelFormat.Format32bppArgb,(IntPtr)ptr))
                bmp.Clone(new Rectangle(1600,450,440,260),PixelFormat.Format32bppArgb).Save("client-theme/bin/blink.png");
            return;
        }
        var info=new ProcessStartInfo(args[0],"-loglevel error -y -f rawvideo -pix_fmt bgra -s 2560x1440 -r 60 -i - -pix_fmt yuv420p -c:v libx264 -threads 6 -preset veryfast -crf 15 -movflags +faststart client-theme/bin/awake.mp4");
        info.UseShellExecute=false;info.CreateNoWindow=true;info.RedirectStandardInput=true;
        using(var encoder=Process.Start(info)){
            using(var pipe=encoder.StandardInput.BaseStream){
                for(int i=0;i<864;i++){Render(i/60.0);pipe.Write(frame,0,frame.Length);if(i%120==0)Console.WriteLine(i);}
            }
            encoder.WaitForExit();Environment.ExitCode=encoder.ExitCode;
        }
    }
}
