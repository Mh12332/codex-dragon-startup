using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// Scalable, static vector details. No timers, effects or bitmap captures.
sealed partial class DragonStudio
{
    static void Glimmer(DrawingContext dc,double x,double y,double r,Brush brush){
        dc.PushTransform(new TranslateTransform(x,y));
        dc.PushTransform(new ScaleTransform(r/10,r/10));
        dc.DrawGeometry(brush,null,Geometry.Parse("M0,-10 Q1,-1 8,0 Q1,1 0,10 Q-1,1 -8,0 Q-1,-1 0,-10Z"));
        dc.Pop();dc.Pop();
    }
    static ImageBrush Starfield(bool night){
        var group=new DrawingGroup();
        using(var dc=group.Open()){
            var area=new Rect(0,0,800,560);
            dc.DrawRectangle(Wash(night?"#191B30":"#FDFDFF",night?"#222039":"#F5F2FF",true),null,area);
            dc.PushClip(new RectangleGeometry(area));
            var cloud=new RadialGradientBrush(ColorOf(night?"#805E478F":"#50B29DFF"),ColorOf(night?"#005E478F":"#00B29DFF"));
            dc.DrawEllipse(cloud,null,new Point(215,228),412,238);
            dc.DrawEllipse(cloud,null,new Point(720,390),372,210);
            var arc=B(night?"#325F73C4":"#238675D2");
            var fine=B(night?"#3ABDA4ED":"#43A799CE");
            var star=B(night?"#CFEBCC98":"#B39272BF");
            dc.PushTransform(new RotateTransform(-16,400,280));
            dc.DrawEllipse(null,new Pen(arc,1),new Point(404,280),598,179);
            dc.DrawEllipse(null,new Pen(arc,1),new Point(404,280),598,185);
            dc.DrawEllipse(null,new Pen(fine,1),new Point(404,280),510,245);
            dc.Pop();
            var rand=new Random(42);
            for(int i=0;i<68;i++){
                var x=rand.Next(800);var y=rand.Next(62,510);double r=rand.Next(3)==0?1.45:.9;
                dc.DrawEllipse(fine,null,new Point(x,y),r,r);
            }
            Glimmer(dc,90,97,6,star);Glimmer(dc,705,463,6,star);
            Glimmer(dc,681,477,3,fine);Glimmer(dc,78,83,3,fine);dc.Pop();
        }
        // Render the fixed stars and soft light once per color mode. Sliders,
        // navigation and video frames can reuse the same small texture.
        var drawing=new DrawingVisual();
        using(var dc=drawing.RenderOpen())dc.DrawDrawing(group);
        var image=new RenderTargetBitmap(800,560,96,96,PixelFormats.Pbgra32);
        image.Render(drawing);image.Freeze();
        var art=new ImageBrush(image){Stretch=Stretch.Fill};
        art.Freeze();return art;
    }
    ImageBrush nightStage,dayStage;
    Border PreviewFrame(UIElement child){
        var frame=Card(child,new Thickness(15,12,15,13));
        if(!Contrast){
            frame.Background=o.DarkStudio?(nightStage??(nightStage=Starfield(true))):(dayStage??(dayStage=Starfield(false)));
            frame.BorderBrush=Wash(o.DarkStudio?"#4A4566":"#D8D3EF",o.DarkStudio?"#343550":"#DDD7F2",true);
        }
        return frame;
    }
    FrameworkElement SectionTitle(StackPanel title){
        var root=new Grid();
        if(!Contrast){
            // Only the free space between the heading and the page action gets ornament.
            var image=new Border{IsHitTestVisible=false,Margin=new Thickness(252,0,25,0)};
            var layer=new DrawingGroup();
            using(var dc=layer.Open()){
                dc.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,460,56));
                var trace=Wash("#008E7CEE","#008E7CEE",false);
                trace.GradientStops.Add(new GradientStop(ColorOf(o.DarkStudio?"#948F74DA":"#70826CC9"),.68));
                dc.DrawGeometry(null,new Pen(trace,1),Geometry.Parse("M0,31 C168,52 276,3 450,31 M0,42 C220,55 253,0 450,31 M74,23 C197,36 302,51 460,23"));
                Glimmer(dc,314,19,8,B(o.DarkStudio?"#F1CF97":"#AD7951"));
                Glimmer(dc,270,38,4,B(o.DarkStudio?"#CFB9FF":"#8D73CF"));
                Glimmer(dc,355,26,3,B(o.DarkStudio?"#CFB9FF":"#8D73CF"));
            }
            layer.Freeze();image.Background=new DrawingBrush(layer){Stretch=Stretch.Fill};
            root.Children.Add(image);
        }
        root.Children.Add(title);
        return root;
    }
    FrameworkElement Compass(){
        var group=new DrawingGroup();
        using(var dc=group.Open()){
            var gold=B("#F6D9A4");
            dc.DrawEllipse(Wash("#735DCF","#45347B",true),new Pen(B("#A296DE"),.9),new Point(21,21),16,16);
            dc.PushTransform(new RotateTransform(-30,21,21));
            dc.DrawEllipse(null,new Pen(gold,1),new Point(21,21),23,7.4);
            dc.DrawEllipse(gold,null,new Point(43.5,21),2,2);dc.Pop();
            dc.DrawEllipse(null,new Pen(B("#9ECDC3FF"),.8),new Point(21,21),12.8,12.8);
            Glimmer(dc,21,21,14,Brushes.White);
            Glimmer(dc,9,8,4,gold);
        }
        group.Freeze();
        return new Image{Width=36,Height=40,Source=new DrawingImage(group),Margin=new Thickness(0,0,9,0)};
    }
}
