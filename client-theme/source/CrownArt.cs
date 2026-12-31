using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

// The transparent title ornament has its own coordinate system in units of
// caption height. Width changes extend the filaments, not the central stone.
// Frozen drawings are shared by the window, detail viewer and style swatches.
static partial class CrownArt
{
    internal static readonly string[] Styles={"aurora","lunar","line","classic","syzygy"};
    internal static readonly string[] Hues={"dawn","violet","glacier","rose","petal","lagoon","ember","frost","duet"};
    internal static string Style(string value){return Array.IndexOf(Styles,value)<0?"aurora":value;}
    internal static string Hue(string value){return Array.IndexOf(Hues,value)<0?"dawn":value;}
    internal sealed class Pigment
    {
        internal readonly Color Ink,Shadow,Body,Light,Gold,Brass,Pearl;
        internal Pigment(uint ink,uint shadow,uint body,uint light,uint gold,uint brass,uint pearl){
            Ink=Rgb(ink);Shadow=Rgb(shadow);Body=Rgb(body);Light=Rgb(light);
            Gold=Rgb(gold);Brass=Rgb(brass);Pearl=Rgb(pearl);
        }
        static Color Rgb(uint bits){return Color.FromRgb((byte)(bits>>16),(byte)(bits>>8),(byte)bits);}
        // Thin, exposed strokes need greater separation from the paper than
        // highlights inside an opaque gemstone. Keep their original hue.
        internal Color Accent(bool day){return day?Mix(Shadow,Ink,.25):Mix(Body,Light,.32);}
        internal Color Foil(bool day){return day?Mix(Brass,Ink,.24):Gold;}
        internal Color Sun(bool day){return day?Mix(Body,Ink,.36):Mix(Body,Gold,.27);}
    }
    static Color Mix(Color a,Color b,double ratio){
        return Color.FromRgb((byte)(a.R+(b.R-a.R)*ratio),(byte)(a.G+(b.G-a.G)*ratio),(byte)(a.B+(b.B-a.B)*ratio));
    }
    static readonly Pigment[] palettes={
        new Pigment(0x241A48,0x53438E,0x9983E7,0xDAC3FF,0xFFD78F,0xAD7338,0xFFFAE6),
        new Pigment(0x201D56,0x504DC7,0x9870F9,0xF2CAFF,0xDCDFFF,0x8270BD,0xFFFBFF),
        new Pigment(0x082B50,0x146590,0x3DB1DB,0xB4F5FF,0x86FFE4,0x258889,0xF5FFFF),
        new Pigment(0x521D43,0xA45076,0xE17895,0xFFD6DD,0xFFD6A6,0xB76150,0xFFFAF3),
        new Pigment(0x511E3A,0xB53B6F,0xF491B0,0xFFD5E8,0xFFE0B3,0xBC7553,0xFFFCF2),
        new Pigment(0x0C3246,0x167373,0x3CB4A3,0xA7EDFF,0xB2F8DC,0x257D73,0xF3FFFB),
        new Pigment(0x4A1C29,0xAB4234,0xF48948,0xFFC58F,0xFFE89F,0xA9651F,0xFFF8E4),
        new Pigment(0x192751,0x4A64A4,0x84A1F2,0xBCDFFF,0xE0F5FF,0x6284B6,0xF8FDFF),
        new Pigment(0x23143F,0x5D419B,0xED392C,0xC4B1F4,0xFFE081,0x8D5014,0xFFF4D5)
    };
    internal static Pigment Palette(string hue){return palettes[Array.IndexOf(Hues,Hue(hue))];}
    // Match the conversation header when users supply their own surface colour.
    internal static bool OnLight(Color c){return .213*c.R+.715*c.G+.072*c.B>140;}
    static double Luminance(Color c){return .2126*c.ScR+.7152*c.ScG+.0722*c.ScB;}
    internal static SolidColorBrush LabelInk(Color paper,SolidColorBrush proposed,SolidColorBrush overlay=null){
        if(overlay!=null)paper=Mix(paper,overlay.Color,overlay.Color.A/255.0);
        double a=Luminance(paper),b=Luminance(proposed.Color);
        if((Math.Max(a,b)+.05)/(Math.Min(a,b)+.05)>=4.5)return proposed;
        return a>.179?Brushes.Black:Brushes.White;
    }
    internal static LinearGradientBrush Swatch(string hue,double angle){
        var p=Palette(hue);
        var sample=hue=="duet"?new LinearGradientBrush(new GradientStopCollection{
            Stop(p.Light,0),Stop(p.Shadow,.42),Stop(p.Body,.43),Stop(p.Body,.71),Stop(p.Gold,1)
        },angle):new LinearGradientBrush(new GradientStopCollection{
            Stop(p.Shadow,0),Stop(p.Body,.4),Stop(p.Gold,1)
        },angle);
        sample.Freeze();
        return sample;
    }
    static readonly Dictionary<int,Brush> layers=new Dictionary<int,Brush>();
    static readonly Queue<int> recent=new Queue<int>();
    internal static Brush Layer(string style,string hue,double width,double height,bool lightSurface=false){
        if(!(width>0&&height>0))return Brushes.Transparent;
        style=Style(style);
        if(style=="classic")return ChromeDecoration.TopLight(lightSurface);
        int units=(int)Math.Round(Math.Max(1,Math.Min(256,width/height))*4);
        int tone=Array.IndexOf(Hues,Hue(hue));
        int id=((Array.IndexOf(Styles,style)*Hues.Length+tone)*2048+units)*2+(lightSurface?1:0);
        lock(layers){
            Brush brush;
            if(layers.TryGetValue(id,out brush))return brush;
            brush=new Engraving(units*8,palettes[tone],Hues[tone],lightSurface).Draw(style);
            if(recent.Count>=48)layers.Remove(recent.Dequeue());
            recent.Enqueue(id);layers.Add(id,brush);
            return brush;
        }
    }
    static Color A(Color c,byte opacity){c.A=opacity;return c;}
    static GradientStop Stop(Color c,double t,byte opacity=255){return new GradientStop(A(c,opacity),t);}
    static Brush Fill(Color c,byte opacity=255){return new SolidColorBrush(A(c,opacity));}
    static LinearGradientBrush Ramp(bool vertical,params GradientStop[] stops){
        return new LinearGradientBrush(new GradientStopCollection(stops),new Point(0,0),vertical?new Point(0,1):new Point(1,0));
    }

    internal static void Paint(DrawingContext dc,Rect area,string style,string hue,double level,Brush sheen,bool lightSurface=false){
        if(area.Width<1 || area.Height<1 || level<=0 || SystemParameters.HighContrast)return;
        if(style=="classic")area.Inflate(-area.Width*.088,-area.Height*.144);
        var brush=Layer(style,hue,area.Width,area.Height,lightSurface);
        dc.PushOpacity(Math.Min(1,level));
        dc.DrawRectangle(brush,null,area);
        if(sheen!=null){
            dc.PushOpacityMask(brush);
            dc.DrawRectangle(sheen,null,area);
            dc.Pop();
        }
        dc.Pop();
    }
    internal static void StopSweep(ref LinearGradientBrush sheen){
        if(sheen==null)return;
        var move=sheen.RelativeTransform as TranslateTransform;
        if(move!=null)move.BeginAnimation(TranslateTransform.XProperty,null);
        sheen=null;
    }
    internal static LinearGradientBrush Sweep(Action<LinearGradientBrush> ended){
        var move=new TranslateTransform(.78,0);
        var shine=Ramp(false,Stop(Colors.White,0,0),Stop(Colors.White,.344,0),
            Stop(Colors.White,.462,40),Stop(Color.FromRgb(255,245,212),.51,222),
            Stop(Colors.White,.544,33),Stop(Colors.White,.61,0),Stop(Colors.White,1,0));
        shine.RelativeTransform=move;
        var motion=new DoubleAnimation(-.70,.78,TimeSpan.FromMilliseconds(1050)){
            BeginTime=TimeSpan.FromMilliseconds(90),FillBehavior=FillBehavior.Stop,
            AccelerationRatio=.22,DecelerationRatio=.28
        };
        motion.Completed+=delegate{
            move.BeginAnimation(TranslateTransform.XProperty,null);
            ended(shine);
        };
        move.BeginAnimation(TranslateTransform.XProperty,motion);
        return shine;
    }
    sealed partial class Engraving
    {
        readonly Pigment p;
        readonly string hue;
        readonly double half;
        DrawingContext dc;
        readonly Brush metal,opal;
        readonly bool day;
        readonly Color accent,foil;
        internal Engraving(double width,Pigment pigment,string hue,bool lightSurface){
            p=pigment;half=width/2;this.hue=hue;day=lightSurface;
            accent=p.Accent(day);foil=p.Foil(day);
            metal=Ramp(true,Stop(p.Gold,0),Stop(p.Pearl,.29),Stop(p.Brass,.51),Stop(p.Gold,.78),Stop(p.Pearl,1));
            opal=Ramp(true,Stop(p.Light,0),Stop(p.Body,.36),Stop(p.Shadow,.68),Stop(p.Light,1));
        }
        internal Brush Draw(string style){
            var bounds=new Rect(-half,-16,half*2,32);
            var drawing=new DrawingGroup{ClipGeometry=new RectangleGeometry(bounds)};
            using(dc=drawing.Open()){
                if(style=="syzygy")Syzygy();
                else DrawStone(style);
            }
            var result=new DrawingBrush(drawing){Viewbox=bounds,ViewboxUnits=BrushMappingMode.Absolute,Stretch=Stretch.Fill};
            result.Freeze();return result;
        }
        void DrawStone(string style){
            var haze=style=="line"?p.Light:p.Body;
            Halo(0,0,half*.96,15.8,haze,style=="line"?(byte)26:(byte)64);
            Halo(0,0,Math.Min(half*.73,132),14,p.Shadow,style=="line"?(byte)23:(byte)68);
            double fit=Math.Min(1,half/64);
            dc.PushTransform(new ScaleTransform(fit,fit));
            for(int side=-1;side<=1;side+=2){
                dc.PushTransform(new ScaleTransform(side,1));
                double edge=half/fit;
                if(style=="aurora")Wing(edge);
                else if(style=="lunar")Sky(edge);
                else Thread(edge);
                if(Seasonal)SeasonTrail(edge,style,side);
                dc.Pop();
            }
            if(Seasonal)SeasonSeal(style);
            else if(style=="aurora")Jewel();
            else if(style=="lunar")Moon();
            else {
                Halo(0,0,20,12,p.Light,119);
                Path("M0,-9 L6,0 0,9 -6,0 Z",Fill(p.Ink,day?(byte)222:(byte)155),metal,1.1);
                Flare(0,0,4.9,p.Pearl);
            }
            dc.Pop();
        }
        void Path(string data,Brush fill,Brush stroke=null,double weight=1){
            dc.DrawGeometry(fill,stroke==null?null:new Pen(stroke,weight),Geometry.Parse(data));
        }
        void Halo(double x,double y,double rx,double ry,Color c,byte opacity){
            var gradient=new RadialGradientBrush(A(c,opacity),A(c,0));
            gradient.GradientStops.Add(Stop(c,.48,(byte)(opacity*.4)));
            dc.DrawEllipse(gradient,null,new Point(x,y),rx,ry);
        }
        void Flare(double x,double y,double r,Color color){
            dc.PushTransform(new TranslateTransform(x,y));
            dc.PushTransform(new ScaleTransform(r/10,r/10));
            Path("M0,-10 C.94,-2.2 1.5,-1.1 8.8,0 C1.5,1.1 .94,2.2 0,10 C-.94,2.2 -1.5,1.1 -8.8,0 C-1.5,-1.1 -.94,-2.2 0,-10Z",Fill(color));
            dc.Pop();dc.Pop();
        }
        void Star(double x,double y,double radius){
            Halo(x,y,radius*2.6,radius*1.8,p.Gold,96);
            Flare(x,y,radius*1.36,day?p.Ink:p.Brass);
            Flare(x,y,radius,day?p.Brass:p.Gold);
            dc.DrawEllipse(Fill(p.Pearl),null,new Point(x,y),radius*.28,radius*.28);
        }
        void Curve(Brush stroke,double size,double x,double y,double a,double b,double c,double e,double ex,double ey){
            var curve=new StreamGeometry();
            using(var g=curve.Open()){
                g.BeginFigure(new Point(x,y),false,false);
                g.BezierTo(new Point(a,b),new Point(c,e),new Point(ex,ey),true,false);
            }
            dc.DrawGeometry(null,new Pen(stroke,size),curve);
        }
        void Wing(double edge){
            double length=Math.Min(188,edge*.60);
            double tip=length*.9;
            var trail=Ramp(false,Stop(accent,0,204),Stop(accent,.32,216),Stop(foil,.60,185),Stop(accent,1,0));
            Curve(trail,1.11,10,4,edge*.37,-15,edge*.55,10,edge,0);
            Curve(Ramp(false,Stop(accent,0,178),Stop(accent,.58,131),Stop(accent,1,0)),.89,
                12,6,edge*.34,17,edge*.55,-11,edge*.96,-2);
            Curve(Ramp(false,Stop(p.Body,0,0),Stop(p.Body,.4,111),Stop(p.Light,1,0)),.58,
                tip*.55,-9,edge*.50,-12,edge*.69,13,edge*.91,4);
            // Translucent feather vanes, with a fine metallic leading edge.
            dc.PushTransform(new ScaleTransform(length/142,1));
            Path("M9,4 C31,-13 54,2 87,-5 L141,-12 L118,-5 L88,-1 L109,-2 L76,3 L49,4 L64,6 L28,8 Z",
                Ramp(false,Stop(p.Shadow,0,200),Stop(p.Body,.33,174),Stop(p.Light,.62,103),Stop(p.Shadow,1,6)));
            Path("M12,4 C31,-11 48,1 84,-5 L141,-12 C93,0 67,-6 39,2 L25,6Z",
                Ramp(false,Stop(p.Body,0,199),Stop(p.Light,.34,240),Stop(p.Gold,.52,210),Stop(p.Pearl,1,38)));
            Path("M17,6 L34,1 69,-2 116,-5 83,.3 48,2 36,6 Z",
                Ramp(false,Stop(p.Light,0,207),Stop(p.Body,.30,149),Stop(p.Light,.71,212),Stop(p.Body,1,53)));
            Path("M23,7 L83,1 60,4 39,7 Z",Fill(p.Shadow,184));
            Path("M25,5 L43,-1 80,-3 51,0 Z",Fill(p.Pearl,143));
            Path("M42,3 L62,2 82,0 67,3 Z",Fill(p.Pearl,102));
            Path("M58,3 L97,-1 80,3 64,5 Z",Fill(p.Body,128));
            Path("M32,8 L68,5 56,8 38,9 Z",Fill(p.Light,138));
            Path("M17,5 C42,15 64,3 88,1 C69,4 53,13 23,8 Z",Fill(p.Body,151));
            Path("M32,6 L53,1 78,0 56,3 Z",Fill(p.Light,166));
            dc.Pop();
            Curve(Ramp(false,Stop(p.Brass,0),Stop(foil,.16),Stop(day?p.Brass:p.Pearl,.34),Stop(foil,.72,206),Stop(p.Brass,1,0)),1.13,
                10,1,31,-11,tip*.61,-.8,length,-12);
            Curve(Ramp(false,Stop(foil,0,245),Stop(p.Brass,.23,185),Stop(day?accent:p.Pearl,.54,203),Stop(p.Body,1,0)),.87,
                8,5,length*.38,17,tip*.83,-6,length*.98,-2);
            if(edge>=98){
                Star(length*.49,-3.6,3.5);
                Flare(tip*.81,3.4,1.7,p.Light);
            }
            if(edge>=147){
                Star(length+(.22*(edge-length)),0.5,3.6);
                dc.DrawEllipse(Fill(p.Body,207),null,new Point(length*.83,-6),1.15,1.15);
            }
            Dust(edge,17);
        }
        void Dust(double edge,int start){
            var dots=new Random(start);
            for(int j=0;j<Math.Min(25,edge/17);j++){
                double x=18+(edge-22)*dots.NextDouble(),y=dots.NextDouble()*18-9;
                double size=j%5==0?1.05:.55;
                dc.DrawEllipse(Fill((j%3==0?foil:accent),(byte)(175*(1-x/edge)+44)),null,new Point(x,y),size,size);
            }
        }
        void Jewel(){
            Halo(0,0,36,15,p.Light,143);Halo(0,0,20,15,p.Gold,104);
            dc.DrawEllipse(Fill(p.Ink,204),new Pen(opal,.88),new Point(),12.6,12.6);
            dc.DrawEllipse(null,new Pen(metal,.9),new Point(),10.6,10.6);
            dc.PushTransform(new RotateTransform(-12));
            dc.DrawEllipse(null,new Pen(metal,1),new Point(),26,5.1);dc.Pop();
            Path("M0,-13.8 L9,0 0,13.8 -9,0 Z",opal,metal,1.15);
            Path("M0,-13 L-7,0 0,-3 Z",Fill(p.Pearl,240));
            Path("M0,-13 L7,0 0,-3 Z",Fill(p.Body));
            Path("M-7,0 L0,-3 0,12 Z",Fill(p.Shadow));
            Path("M7,0 L0,-3 0,12 Z",Fill(p.Light));
            Path("M-7,0 L0,3 7,0 0,12Z",Fill(p.Ink,147));
            Halo(0,0,11,11,p.Gold,108);Flare(0,0,7,p.Gold);Flare(0,0,4.4,p.Pearl);
            Star(-19,4,2.35);Star(19,-4,2.35);
        }
        void Sky(double edge){
            double orbit=Math.Min(130,edge*.59);
            Curve(Ramp(false,Stop(accent,0,230),Stop(accent,.27,185),Stop(accent,.62,145),Stop(accent,1,0)),1.05,
                10,-7,edge*.24,-20,edge*.42,16,edge,-2);
            Curve(Ramp(false,Stop(foil,0,199),Stop(foil,.28,193),Stop(foil,.54,224),Stop(foil,1,0)),.95,
                7,7,edge*.31,21,edge*.61,-14,edge,0);
            Curve(Ramp(false,Stop(p.Body,0,199),Stop(p.Body,.38,75),Stop(p.Light,1,0)),.74,
                12,-5,edge*.21,-18,edge*.58,18,edge*.95,3);
            var axis=Ramp(false,Stop(accent,0),Stop(accent,.37,165),Stop(accent,1,0));
            dc.DrawLine(new Pen(axis,.78),new Point(18,0),new Point(edge*.96,0));
            for(int i=1;i<6;i++){
                double x=14+(orbit-14)*i/6;
                if(i==3 || i==5)continue;
                double r=i==1?4.4:i==2?3.1:1.7;
                dc.DrawEllipse(Fill(p.Ink,226),new Pen(i==1?metal:opal,.93),new Point(x,0),r,r);
                if(i<=2){
                    dc.PushClip(new EllipseGeometry(new Point(x,0),r-.25,r-.25));
                    dc.DrawEllipse(Fill(i==1?p.Gold:p.Light),null,new Point(x+r*.85,0),r*1.1,r*1.07);dc.Pop();
                }
            }
            Star(orbit,0,4.8);
            if(edge>174)Star(orbit+(edge-orbit)*.48,-2.5,2.15);
            Dust(edge,27);
        }
        void Moon(){
            Halo(0,0,39,16,p.Light,145);
            dc.DrawEllipse(null,new Pen(Fill(p.Body,168),.76),new Point(),14.5,14.5);
            dc.DrawEllipse(Ramp(true,Stop(p.Ink,0),Stop(p.Shadow,.69),Stop(p.Body,1)),new Pen(metal,1.1),new Point(),11.45,11.45);
            Path("M-3,-9.8 C-13,0 0,13 9,3 C5.3,14 -12,11 -10,-2 Q-9,-8 -3,-9.8Z",metal);
            dc.PushTransform(new RotateTransform(-22));
            Path("M-11,-4 C-34,4 -16,10 9,5 C24,2 26,-3 13,-4 C28,-2 15,5 0,5 C-14,5 -24,2 -11,-4Z",Fill(p.Gold,224));
            dc.Pop();
            Star(3.5,-3.5,3.7);Flare(-1,-6,1.5,p.Pearl);
        }
        void Thread(double edge){
            double a=Math.Min(edge*.48,97);
            dc.DrawLine(new Pen(Ramp(false,Stop(foil,0),Stop(foil,.23),Stop(accent,.51,224),Stop(accent,1,0)),1.18),new Point(12,0),new Point(edge*.98,0));
            Path("M9,0 L15,-1.7 19,0 15,1.7 Z",metal);
            Star(a,0,3.4);
            if(edge>158){
                dc.DrawEllipse(Fill(accent,200),null,new Point(a+9,0),1.2,1.2);
                dc.DrawEllipse(Fill(accent,132),null,new Point(a+15,0),.8,.8);
            }
        }
    }
}

sealed class CrownBand : FrameworkElement
{
    string style,hue;
    double level;
    LinearGradientBrush sheen;
    bool lightSurface;
    internal bool LightSurface{
        get{return lightSurface;}
        set{if(value!=lightSurface){lightSurface=value;InvalidateVisual();}}
    }

    internal CrownBand(){
        IsHitTestVisible=false;Focusable=false;ClipToBounds=true;
        Unloaded+=delegate{StopFlash();};
    }
    internal void Set(string style,string hue,double level){
        if(this.style==style && this.hue==hue && this.level==level)return;
        this.style=style;this.hue=hue;this.level=level;
        if(level<=0)CrownArt.StopSweep(ref sheen);
        InvalidateVisual();
    }
    internal void StopFlash(){
        if(sheen==null)return;
        CrownArt.StopSweep(ref sheen);
        InvalidateVisual();
    }
    internal void Flash(){
        if(!SystemParameters.ClientAreaAnimation||SystemParameters.HighContrast||level<=0)return;
        CrownArt.StopSweep(ref sheen);
        sheen=CrownArt.Sweep(brush=>{if(sheen==brush){sheen=null;InvalidateVisual();}});
        InvalidateVisual();
    }
    protected override void OnRender(DrawingContext dc){
        CrownArt.Paint(dc,new Rect(RenderSize),style,hue,level,sheen,lightSurface);
    }
}
