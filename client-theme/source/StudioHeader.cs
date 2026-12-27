using System;
using System.Windows;
using System.Windows.Media;

sealed partial class StudioPreview
{
    DrawingGroup headerDrawing;
    double headerWidth;
    string headerStyle,headerHue;
    bool headerBright;

    void PaintHeader(DrawingContext d,Rect chat,Color paper){
        bool bright=.213*paper.R+.715*paper.G+.072*paper.B>140;
        if(headerDrawing==null || chat.Width!=headerWidth || headerStyle!=Value.Crown ||
           headerHue!=Value.CrownHue || bright!=headerBright){
            headerDrawing=HeaderArt(chat.Width,Value.Crown,Value.CrownHue,bright);
            headerWidth=chat.Width;headerStyle=Value.Crown;headerHue=Value.CrownHue;headerBright=bright;
        }
        d.PushTransform(new TranslateTransform(chat.X,chat.Y));
        d.PushOpacity(Math.Min(1,Value.Light*.01));
        d.DrawDrawing(headerDrawing);
        string stamp=Value.HeaderMotif??Value.Motif;
        if(stamp!="classic"&&ChatDecorated&&chat.Width>=420){
            var colors=HeaderColors.Palette(Value.CrownHue,bright);
            var stroke=new SolidColorBrush(colors.Tint);
            var metal=new SolidColorBrush(colors.Metal);
            StudioMotifs.Mark(d,stamp,new Point(chat.Width*.53,44),8,stroke,metal);
        }
        d.Pop();d.Pop();
    }

    // Match paintHeader in chat-wallpaper.js. The transparent plate is always
    // drawn at full strength so the intensity slider only changes compositing.
    internal static DrawingGroup HeaderArt(double w,string style,string hue,bool bright){
        var drawing=new DrawingGroup();
        if(w>0 && !double.IsInfinity(w) && (style=="aurora"||style=="lunar"||style=="line")){
            using(var d=drawing.Open())DrawHeader(d,w,style,hue,bright);
        }
        drawing.Freeze();
        return drawing;
    }

    struct HeaderColors
    {
        internal readonly Color Tint,Second,Metal;
        internal HeaderColors(uint tint,uint second,uint metal){
            Tint=Rgb(tint);Second=Rgb(second);Metal=Rgb(metal);
        }
        internal static Color Rgb(uint rgb){
            return Color.FromRgb((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb);
        }
        internal static HeaderColors Palette(string hue,bool bright){
            switch(hue){
                case "violet":return bright?new HeaderColors(0x7C4DCF,0x9178DC,0x603D92):new HeaderColors(0x8E67EE,0xCEAAFF,0xF2E4FF);
                case "glacier":return bright?new HeaderColors(0x1E69AB,0x139792,0x046968):new HeaderColors(0x4089DB,0x4EDEDA,0xB2FFF1);
                case "rose":return bright?new HeaderColors(0xBC3D85,0xBB5A4C,0x90422D):new HeaderColors(0xD579B1,0xFF96A4,0xFFD49E);
                case "petal":return bright?new HeaderColors(0xAD3967,0xBF4B5E,0x8B502B):new HeaderColors(0xE577A1,0xFFA1AC,0xFFE0B3);
                case "lagoon":return bright?new HeaderColors(0x146F6A,0x187578,0x27634C):new HeaderColors(0x299E94,0x64D7CD,0xB2F8DC);
                case "ember":return bright?new HeaderColors(0xA9461C,0xAE5731,0x875511):new HeaderColors(0xD96B3A,0xFFAB5F,0xFFE89F);
                case "frost":return bright?new HeaderColors(0x4059A3,0x38699F,0x394F85):new HeaderColors(0x748FE4,0x99CAFF,0xE0F5FF);
                default:return bright?new HeaderColors(0x7956D3,0xBC608D,0x9D5B20):new HeaderColors(0x8A70EA,0xF7B998,0xFFE3AC);
            }
        }
    }

    static void HeaderHaze(DrawingContext d,double x,double y,double rx,double ry,Color color,double opacity){
        var halo=new RadialGradientBrush{Opacity=opacity};
        halo.GradientStops.Add(Stop(color,1,0));
        halo.GradientStops.Add(Stop(color,101.0/255,.42));
        halo.GradientStops.Add(Stop(color,0,1));
        d.DrawRectangle(halo,null,new Rect(x-rx,y-ry,rx*2,ry*2));
    }
    static Geometry MakeHeaderStar(){
        var g=Geometry.Parse("M0,-1 C.07,-.21 .13,-.1 1,0 C.13,.1 .07,.21 0,1 C-.07,.21 -.13,.1 -1,0 C-.13,-.1 -.07,-.21 0,-1 Z");
        g.Freeze();return g;
    }
    static readonly Geometry HeaderStar=MakeHeaderStar();
    static void HeaderSpark(DrawingContext d,double x,double y,double radius,Color color,double opacity){
        d.PushTransform(new MatrixTransform(radius,0,0,radius*1.32,x,y));
        d.DrawGeometry(new SolidColorBrush(color){Opacity=opacity},null,HeaderStar);
        d.Pop();
    }
    static void HeaderRibbon(DrawingContext d,Brush brush,double opacity,double thickness,params Point[] points){
        var path=new StreamGeometry();
        using(var g=path.Open()){
            g.BeginFigure(points[0],false,false);
            for(int i=1;i<points.Length;i+=3)g.BezierTo(points[i],points[i+1],points[i+2],true,false);
        }
        d.PushOpacity(opacity);
        d.DrawGeometry(null,new Pen(brush,thickness),path);
        d.Pop();
    }
    static void DrawHeader(DrawingContext d,double w,string style,string hue,bool bright){
        const double h=46,edge=h-1.5;
        bool lunar=style=="lunar",accent=style!="line";
        double offset=lunar?.62:.70,x=Math.Floor(w*offset+.5);
        var colors=HeaderColors.Palette(hue,bright);
        Color tint=colors.Tint,second=colors.Second,metal=colors.Metal;
        if(accent){
            var band=new Rect(0,0,w,h);
            d.PushClip(new RectangleGeometry(band));
            var fill=new LinearGradientBrush{StartPoint=new Point(),EndPoint=new Point(0,1),Opacity=bright?.73:.95};
            fill.GradientStops.Add(Stop(tint,0,0));
            fill.GradientStops.Add(Stop(tint,33.0/255,.62));
            fill.GradientStops.Add(Stop(tint,83.0/255,1));
            d.DrawRectangle(fill,null,band);
            HeaderHaze(d,x,h*.95,w*.44,h*.95,second,bright?.28:.35);
            HeaderHaze(d,w*.27,h,w*.39,h*1.28,tint,bright?.23:.37);
            d.Pop();
            var dark=HeaderColors.Rgb(bright?0x5B456Eu:0x0C0A20u);
            var shade=new LinearGradientBrush{StartPoint=new Point(),EndPoint=new Point(0,1),Opacity=bright?.4:.6};
            shade.GradientStops.Add(Stop(dark,76.0/255,0));shade.GradientStops.Add(Stop(dark,0,1));
            d.DrawRectangle(shade,null,new Rect(0,h,w,16));
        }

        // All curves sample the same horizontal gradient in toolbar coordinates.
        var contour=new LinearGradientBrush{MappingMode=BrushMappingMode.Absolute,StartPoint=new Point(),EndPoint=new Point(w,0)};
        contour.GradientStops.Add(Stop(tint,0,0));contour.GradientStops.Add(Stop(tint,71.0/255,.08));
        contour.GradientStops.Add(Stop(tint,217.0/255,.32));contour.GradientStops.Add(Stop(second,177.0/255,.53));
        contour.GradientStops.Add(Stop(metal,1,offset));contour.GradientStops.Add(Stop(tint,133.0/255,.91));
        contour.GradientStops.Add(Stop(tint,0,1));
        d.PushOpacity(.96);
        d.DrawLine(new Pen(contour,1),new Point(0,edge),new Point(w,edge));
        d.Pop();
        if(!accent||w<420)return;
        HeaderRibbon(d,contour,.58,.85,new Point(w*.08,h-.75),
            new Point(w*.37,h-1),new Point(w*.37,h-20),new Point(x,h-4),
            new Point(w*.82,h+2),new Point(w*.85,h-3),new Point(w*.93,h-5));
        HeaderRibbon(d,contour,.63,.8,new Point(w*.13,h-8),
            new Point(w*.32,h+2),new Point(w*.50,h-1),new Point(x,h-4),
            new Point(w*.78,h-6),new Point(w*.82,h-5),new Point(w*.93,h-2));
        if(lunar){
            HeaderRibbon(d,contour,.51,.8,new Point(w*.32,h-1),
                new Point(w*.56,h-5),new Point(w*.61,h-17),new Point(w*.77,h-2));
            var tick=new Pen(new SolidColorBrush(metal){Opacity=.55},.75);
            for(int i=-8;i<=8;i++)if(i!=0){
                double u=x+i*9;
                d.DrawLine(tick,new Point(u,edge),new Point(u,edge-(i%4!=0?2.4:4.4)));
            }
        }
        for(int i=1;i<30;i++){
            double u=(.618033988*i)%1,y=(i*37)%21,r=i%4==0?.94:.56;
            var fleck=new SolidColorBrush(i%3==0?metal:second){Opacity=(1-y*.04)*.76};
            d.DrawEllipse(fleck,null,new Point(w*(.1+.8*u),h-3-y*.64),r,r);
        }
        HeaderHaze(d,x,edge-2,Math.Min(100,w*.16),8,metal,.72);
        HeaderSpark(d,x,h-4.5,5.5,metal,1);
        HeaderSpark(d,x+24,h-5.6,2.2,metal,.86);
        HeaderSpark(d,w*.32,h-9,2.9,metal,.92);
    }
}
