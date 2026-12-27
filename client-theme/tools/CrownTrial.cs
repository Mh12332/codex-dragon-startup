using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

static class CrownTrial
{
    static void Render(int width,int height,double scale,string name){
        var visual=new DrawingVisual();
        string[] variants={"aurora","lunar","line","classic","aurora","lunar","line","aurora"};
        string[] hues={"dawn","violet","glacier","dawn","rose","glacier","dawn","violet"};
        using(var d=visual.RenderOpen()){
            for(int i=0;i<variants.Length;i++){
                var brush=CrownArt.Layer(variants[i],hues[i],width,height);
                if(!brush.IsFrozen)throw new Exception("Unfrozen layer");
                for(int j=0;j<2;j++){
                    int top=(2*i+j)*height;
                    d.DrawRectangle(j==0?new SolidColorBrush(Color.FromRgb(21,20,34)):Brushes.White,null,new Rect(0,top,width,height));
                    d.PushOpacity(.74);
                    d.DrawRectangle(brush,null,new Rect(0,top,width,height));d.Pop();
                }
            }
        }
        var image=new RenderTargetBitmap((int)(width*scale),(int)(height*16*scale),96*scale,96*scale,PixelFormats.Pbgra32);
        image.Render(visual);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(image));
        using(var file=File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"title-"+name+".png")))png.Save(file);
    }
    static void Showcase(){
        const int w=910,h=96,gap=10;
        string[] names={"星翼  ·  晨金","月相  ·  冰川","星弦  ·  蔷薇","经典"};
        string[] tones={"dawn","glacier","rose","dawn"};
        var rows=new System.Windows.Controls.StackPanel();
        var dark=new SolidColorBrush(Color.FromRgb(22,21,37));
        var light=new SolidColorBrush(Color.FromRgb(243,242,250));
        for(int i=0;i<names.Length;i++){
            var row=new CrownStrip(CrownArt.Styles[i],tones[i],names[i],i==2?light:dark,i==2?dark:light,.83,false);
            if(i>0)row.Margin=new Thickness(0,gap,0,0);
            rows.Children.Add(row);
        }
        var size=new Size(w,(h+gap)*4-gap);
        rows.Measure(size);rows.Arrange(new Rect(size));rows.UpdateLayout();
        var image=new RenderTargetBitmap(w*2,(int)size.Height*2,192,192,PixelFormats.Pbgra32);
        image.Render(rows);
        for(int i=0;i<names.Length;i++){
            var px=new byte[4];
            image.CopyPixels(new Int32Rect(40,2*i*(h+gap)+20,1,1),px,4,0);
            if(px[3]!=255)throw new Exception("Missing caption row "+i);
        }
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(image));
        using(var file=File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"titlebar-detail.png")))png.Save(file);
    }
    [STAThread]static void Main(){
        Render(1213,33,1.5,"wide");
        Render(430,32,1.5,"medium");
        Render(134,30,1,"compact");
        Render(860,32,1,"normal");
        Showcase();
        Console.WriteLine("PASS frozen title layers at four widths and full caption comparison");
    }
}
