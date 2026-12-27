using System;
using System.Drawing;
using System.IO;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using System.Windows.Media;

// Examine the actual native handle Explorer receives. Checking just the
// .ico file misses the .NET Framework DrawIcon/PNG compositing failure.
internal static class TrayIconTests
{
    [STAThread] static int Main()
    {
        try { Verify(); return 0; }
        catch(Exception ex) {
            Console.Error.WriteLine(ex.GetType().FullName+" "+ex.Message);
            Console.Error.WriteLine(ex.StackTrace);
            return 1;
        }
    }
    static void Verify()
    {
        var directory=Directory.CreateDirectory(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Tray")).FullName;
        int checks=0;
        foreach(bool light in new[]{false,true})
        foreach(int size in new[]{16,20,24,28,32,40,48,64}) {
            int[] basis=null;
            foreach(var dot in new[]{System.Drawing.Color.Empty,System.Drawing.Color.SkyBlue,
                System.Drawing.Color.Coral,System.Drawing.Color.MediumSpringGreen,System.Drawing.Color.Gold})
            using(var icon=DragonBrand.Status(light,size,dot)){
                var raw=Imaging.CreateBitmapSourceFromHIcon(icon.Handle,System.Windows.Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
                if(raw.PixelWidth!=size||raw.PixelHeight!=size)throw new Exception("Wrong HICON size");
                var frame=new FormatConvertedBitmap(raw,PixelFormats.Bgra32,null,0);
                int[] pixels=new int[size*size];
                frame.CopyPixels(pixels,size*4,0);
                int solid=0,noise=0,changed=0,tail=0;
                for(int i=0;i<pixels.Length;i++){
                    int x=i%size,y=i/size;
                    if(x>=size*.55 && y>=size*.55){
                        if(basis!=null && pixels[i]!=basis[i])changed++;
                        continue;
                    }
                    var c=System.Drawing.Color.FromArgb(pixels[i]);
                    if(x<size*.55 && y>=size*.70 && c.A>=100)tail++;
                    if(c.A>=208){
                        solid++;
                        // Native HICON edges may premultiply color by alpha.
                        if(light ? (c.R>100||c.G>100||c.B>130) : (c.R<c.A-12||c.G<c.A-12||c.B<c.A-12))noise++;
                    }
                }
                if(dot.IsEmpty)basis=pixels;
                if(size==16 || size==24 || size==48) {
                    var png=new PngBitmapEncoder();
                    png.Frames.Add(BitmapFrame.Create(frame));
                    using(var stream=File.Create(Path.Combine(directory,(light?"day-":"night-")+size+"-"+dot.Name+".png")))png.Save(stream);
                }
                if(solid<size*size/10||noise>solid/12||tail<size*size/75||(!dot.IsEmpty&&changed<size*size/24))
                    throw new Exception("Tray raster "+size+" light="+light+" solid="+solid+" noise="+noise+" changed="+changed+" tail="+tail);
                checks++;
            }
        }
        Console.WriteLine("PASS {0} tray HICON checks, 8 sizes, 2 taskbar styles, 5 states",checks);
    }
}
