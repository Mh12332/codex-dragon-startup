using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

static class CrownSeasonTests
{
    static readonly string[] seasons={"petal","lagoon","ember","frost"};
    static readonly string[] styles={"aurora","lunar","line","syzygy"};
    static void Showcase(){
        const int width=900,height=96,gap=10;
        var names=new[]{"樱粉","雨青","枫糖","雪蓝"};
        var designs=new[]{"星翼","月相","星弦","日月同辉"};
        var light=new SolidColorBrush(Color.FromRgb(245,245,251));
        var dark=new SolidColorBrush(Color.FromRgb(21,21,34));
        var group=new System.Windows.Controls.StackPanel();
        for(int i=0;i<seasons.Length;i++){
            string hue=StudioMotifs.SeasonHues[i],style=StudioMotifs.SeasonCrowns[i];
            int index=Array.IndexOf(styles,style);
            if(index<0||seasons[i]!=hue)throw new Exception("Missing seasonal style "+i);
            bool day=i==0||i==2;
            var row=new CrownStrip(style,hue,designs[index]+"  ·  "+names[i],day?light:dark,day?dark:light,.83,false);
            if(i>0)row.Margin=new Thickness(0,gap,0,0);
            group.Children.Add(row);
        }
        var size=new Size(width,(height+gap)*seasons.Length-gap);
        group.Measure(size);group.Arrange(new Rect(size));group.UpdateLayout();
        var image=new RenderTargetBitmap(width*2,(int)size.Height*2,192,192,PixelFormats.Pbgra32);
        image.Render(group);
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(image));
        using(var file=File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"title-seasons.png")))png.Save(file);
    }
    static void Render(int width,int height,double scale,string name){
        var dark=new SolidColorBrush(Color.FromRgb(22,21,37));
        var light=new SolidColorBrush(Color.FromRgb(243,242,250));
        var visual=new DrawingVisual();
        var seen=new HashSet<Brush>();
        foreach(var hue in CrownArt.Hues){
            if(CrownArt.Hue(hue)!=hue)throw new Exception("Unknown hue "+hue);
            foreach(var style in styles){
                var brush=CrownArt.Layer(style,hue,width,height);
                if(!brush.IsFrozen || !seen.Add(brush))throw new Exception("Shared layer key "+hue+" "+style);
                if(brush!=CrownArt.Layer(style,hue,width,height))throw new Exception("Uncached "+hue+" "+style);
                var day=CrownArt.Layer(style,hue,width,height,true);
                if(!day.IsFrozen||!seen.Add(day)||day!=CrownArt.Layer(style,hue,width,height,true))
                    throw new Exception("Missing light layer "+hue+" "+style);
            }
            if(CrownArt.Layer("classic",hue,width,height)!=ChromeDecoration.TopLight() ||
                CrownArt.Layer("classic",hue,width,height,true)!=ChromeDecoration.TopLight(true) ||
                ChromeDecoration.TopLight()==ChromeDecoration.TopLight(true))
                throw new Exception("Classic artwork changed");
        }
        int row=0;
        using(var d=visual.RenderOpen()){
            foreach(var hue in seasons)foreach(var style in styles){
                foreach(var background in new[]{dark,light}){
                    var brush=CrownArt.Layer(style,hue,width,height,background==light);
                    var rect=new Rect(0,row*height,width,height);
                    d.DrawRectangle(background,null,rect);
                    d.PushOpacity(.76);
                    d.DrawRectangle(brush,null,rect);
                    d.Pop();row++;
                }
            }
        }
        var image=new RenderTargetBitmap((int)(width*scale),(int)(height*row*scale),96*scale,96*scale,PixelFormats.Pbgra32);
        image.Render(visual);
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(image));
        using(var file=File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"seasons-"+name+".png")))png.Save(file);
    }
    [STAThread]static void Main(){
        Render(860,32,1,"wide");
        Render(338,32,1.5,"middle");
        Render(128,28,1,"compact");
        Showcase();
        if(CrownArt.Hue("unknown")!="dawn"||CrownArt.Hue(null)!="dawn")
            throw new Exception("Hue fallback");
        Console.WriteLine("PASS "+CrownArt.Hues.Length+" crown palettes, distinct frozen layers, classic fallback, "+
            (3*2*seasons.Length*styles.Length)+" seasonal swatches");
    }
}
