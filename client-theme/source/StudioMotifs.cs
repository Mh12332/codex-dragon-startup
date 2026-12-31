using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Automation;

// The settings file only stores a name. Render and cache our local vectors
// per motif and palette. No picture or SVG is deserialized from preferences.
static partial class StudioMotifs {
    internal static readonly string[] Keys={"classic","sakura","ripple","leaf","crystal","voyage","radio","luna","soda","koi","kite","paper","duet"};
    internal static readonly string[] Names={"星图","樱花","雨滴","枫叶","雪晶","航线","电台","星航","苏打","金鱼","纸鸢","折纸","日月"};
    internal static readonly string[] SeasonHues={"petal","lagoon","ember","frost"};
    internal static readonly string[] SeasonCrowns={"aurora","lunar","line","lunar"};
    internal static readonly string[] JourneyHues={"glacier","violet","lagoon","frost","ember","rose"};
    internal static readonly string[] JourneyCrowns={"aurora","line","line","lunar","line","aurora"};
    internal static readonly string[] JourneyMotifs={"voyage","radio","soda","luna","koi","kite"};
    internal static string Override(string key){return Array.IndexOf(Keys,key)<0?null:key;}
    internal static string Valid(string key){return Array.IndexOf(Keys,key)<0?"classic":key;}
    static readonly Brush[,,] plates=new Brush[Keys.Length,CrownArt.Hues.Length,2];
    static readonly Geometry[] shapes={
        Geometry.Parse("M0 -10 Q1 -1 8 0 Q1 1 0 10 Q-1 1 -8 0 Q-1 -1 0 -10Z"),
        Geometry.Parse("M0 0 C-4 -1 -5 -7 -1.4 -10 L0 -8.3 1.4 -10 C5 -7 4 -1 0 0Z"),
        Geometry.Parse("M0 -10 C-1 -7 -6.5 -3 -6.5 1 A6.5 6.5 0 0 0 6.5 1 C6.5 -3 1 -7 0 -10Z"),
        Geometry.Parse("M0 -10 L2 -4 4 -6 3 0 7 -4 7 -1 10 -2 9 1 10 2 5 5 6 7 0 6 -6 7 -5 5 -10 2 -9 1 -10 -2 -7 -1 -7 -4 -3 0 -4 -6 -2 -4Z"),
        Geometry.Parse("M0 0 V-10 M-2 -8 L0 -6 2 -8 M-2.6 -5 L0 -3.5 2.6 -5 M0 -1 L-1.6 -3 0 -4 1.6 -3Z"),
        Geometry.Parse("M-.9 -10 V2 H-8 Q-3 -3 -.9 -10 Z M1 -7 L8 2 H1 Z M-10 3.4 Q-1 4 10 3 L5.8 7.2 H-6Z"),
        Geometry.Parse("M-9 2 V-1 A9 9 0 0 1 9 -1 V2 H7 V-1 A7 7 0 0 0 -7 -1 V2Z M-10 1 Q-10 -.5 -6 -.5 H-4 V8 H-6 Q-10 8 -10 5 Z M10 1 Q10 -.5 6 -.5 H4 V8 H6 Q10 8 10 5Z"),
        Geometry.Parse("M-6.3 1.5 A6.5 6.5 0 0 1 5.4 -3.6 Q1 .5 -6.3 1.5Z M6.3 -1.5 A6.5 6.5 0 0 1 -5.4 3.6 Q-1 -.5 6.3 -1.5Z"),
        Geometry.Parse("M-8 -2H8 Q7 4 1 5V8L6 9V10H-6V9L-1 8V5Q-7 4 -8 -2Z M-6 -3.4A5 4 0 0 1 4 -3.4Z M4.5 -3.4L6.5 -10H8L6 -3.4Z"),
        Geometry.Parse("M9 -8C1 -10 -4 -4 -4 2Q-9 1 -10 4Q-5 4 -4 6Q-3 9 -1 10Q0 6 -1.5 4C5 3 10 -2 9 -8Z M7 -5A1.1 1.1 0 1 0 4.8 -5A1.1 1.1 0 1 0 7 -5Z M-4 -3Q-3 -5 0 -7Q-5 -7 -6 -5Z M3 4L7 5L7 1Z"),
        Geometry.Parse("M-9 -2Q-7 -7 -.8 -10L-1 -4Z M.8 -10Q7 -7 9 -2L1 -4Z M-9 -.5L-1 -2.5V3L-5 5Z M9 -.5L1 -2.5V3L5 5Z"),
        Geometry.Parse("M-10 -1L10 -9L-4 2Z M10 -9L4 9L-2 3Z M-4 3L-.5 5L-3.5 8Z"),
        Geometry.Parse("M-1 -8.2 C-12 -8.1 -12 7.3 -1 7.9 C-6 4.6 -6 -4.8 -1 -8.2Z")
    };
    static readonly Geometry rippleBase=Geometry.Parse("M-7 6 C-17 11 17 11 7 6");
    static readonly Geometry wake=Geometry.Parse("M-8 9 Q-6 8 -4 9 T0 9 T4 9 T8 9");
    static readonly Geometry audio=Geometry.Parse("M-2 3 V5 M0 1V7 M2 3V5");
    static readonly Geometry planetRing=Geometry.Parse("M5 -4 Q11 -6 10 -4 Q9 -1 0 2 Q-9 5 -10 4 Q-11 2 -5 0");
    static readonly Geometry tassels=Geometry.Parse("M-4 4Q-9 6 -5 10 M4 4Q2 6 8 9 M0 2Q-2 7 1 8");
    static readonly Geometry sunRays=Geometry.Parse("M3.8 -5.6 V-8.5 M7.8 -4.3 L9.3 -6.2 M3.8 6.6 V9.3 M7.8 5.3 L9.3 7.2");
    static StudioMotifs(){
        foreach(var g in shapes)g.Freeze();
        rippleBase.Freeze();wake.Freeze();audio.Freeze();planetRing.Freeze();tassels.Freeze();sunRays.Freeze();
    }
    internal static void Mark(DrawingContext d,string key,Point center,double radius,Brush fill,Brush glint,double angle=0){
        int n=Array.IndexOf(Keys,Valid(key));
        double s=radius*.1;
        d.PushTransform(new MatrixTransform(s,0,0,s,center.X,center.Y));
        d.PushTransform(new RotateTransform(angle));
        var pen=new Pen(fill,radius<15?1.4:.74){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};
        int count=n==1?5:n==4?6:1;
        for(int i=0;i<count;i++){
            d.PushTransform(new RotateTransform(i*360.0/count));
            d.DrawGeometry(n==4?null:fill,n==4?pen:null,shapes[n]);
            if(n==1 && radius>=12)d.DrawLine(new Pen(glint,.48),new Point(),new Point(-1,-4));
            d.Pop();
        }
        if(n==1||n==4)d.DrawEllipse(glint,null,new Point(),1.5,1.5);
        if(n==2)d.DrawGeometry(null,pen,rippleBase);
        if(n==3)d.DrawLine(pen,new Point(0,5),new Point(-1,10));
        if(n==5&&radius>7)d.DrawGeometry(null,pen,wake);
        if(n==6&&radius>7)d.DrawGeometry(null,pen,audio);
        if(n==7){
            d.DrawGeometry(null,pen,planetRing);
            if(radius>8)d.DrawEllipse(fill,null,new Point(5,-8),1.15,1.15);
        }
        if(n==8)d.DrawEllipse(fill,null,new Point(-1,-9),1.7,1.7);
        if(n==10)d.DrawGeometry(null,pen,tassels);
        if(key=="duet"){
            d.DrawEllipse(glint,null,new Point(3.8,.5),5.1,5.1);
            if(radius>=9)d.DrawGeometry(null,pen,sunRays);
        }
        d.Pop();d.Pop();
    }
    internal static Brush Plate(string key,string hue,bool day){
        int m=Array.IndexOf(Keys,Valid(key)),h=Array.IndexOf(CrownArt.Hues,CrownArt.Hue(hue)),k=day?1:0;
        if(m==0)return StudioChart.For(hue,day);
        var brush=plates[m,h,k];
        if(brush!=null)return brush;
        var p=CrownArt.Palette(hue);
        var a=new SolidColorBrush(p.Accent(day));
        var b=new SolidColorBrush(p.Foil(day));
        var fill=new LinearGradientBrush(a.Color,b.Color,22);
        var line=new Pen(fill,1.6){LineJoin=PenLineJoin.Round};
        var dot=new Pen(a,1.4){DashStyle=new DashStyle(new[]{1.7,5.0},0)};
        var drawing=new DrawingGroup();
        using(var d=drawing.Open()){
            Action<double,double,double,double> mark=(x,y,r,rot)=>Mark(d,key,new Point(x,y),r,fill,b,rot);
            if(m==1){
                d.DrawEllipse(null,dot,new Point(57,244),151,151);
                d.DrawGeometry(fill,null,Geometry.Parse("M-8 307Q48 264 63 225L98 201Q102 186 121 167Q107 188 104 205L70 230Q55 270 -8 322Z M33 274Q72 279 122 248L158 247Q178 242 199 213Q179 246 159 250L121 252Q86 277 25 282Z M-6 183Q43 195 69 231Q36 199 -6 189Z"));
                d.DrawGeometry(null,line,Geometry.Parse("M-12 387Q44 462 177 352T308 271 M-16 411Q103 466 232 299 M-5 112C77 65 182 92 199 167"));
                mark(119,163,29,-14);mark(71,220,37,9);mark(29,183,21,40);mark(110,247,18,31);
                mark(194,218,23,19);mark(155,248,16,-17);mark(49,284,21,-10);mark(18,318,26,0);
                foreach(var q in new[]{new Point(203,136),new Point(155,338),new Point(248,297),new Point(56,400),new Point(115,443)}){
                    d.PushTransform(new TranslateTransform(q.X,q.Y));d.DrawGeometry(b,null,Geometry.Parse("M0 0Q-4 -12 12 -13L10 -9 15 -10Q11 1 0 0Z"));d.Pop();
                }
            }else if(m==2){
                d.DrawEllipse(null,dot,new Point(82,190),92,92);
                d.DrawGeometry(null,line,Geometry.Parse("M17 142L-10 198M52 88L32 129M104 65L72 129M142 80L114 135M208 75L154 183M219 111L184 181M278 169L224 277 M-8 406Q128 365 290 368"));
                foreach(var q in new[]{new Point(86,304),new Point(193,248),new Point(191,403),new Point(35,444)}){
                    double f=q.X==86?1.65:.84;
                    for(int j=1;j<4;j++)d.DrawEllipse(null,j==3?dot:line,q,j*25*f,j*5*f);
                }
                d.DrawGeometry(a,line,Geometry.Parse("M14 269L89 282 163 269 124 304 54 304Z"));
                d.DrawGeometry(b,line,Geometry.Parse("M89 231L89 282 127 274Z"));
                d.DrawGeometry(null,line,Geometry.Parse("M89 231V282L54 304M89 282L124 304 M60 310H119M53 315H122M69 321H110"));
                mark(193,216,13,0);mark(191,382,10,0);mark(35,421,8,0);
            }else if(m==3){
                d.DrawGeometry(null,line,Geometry.Parse("M-8 65Q252 82 160 196T-7 393 M-18 81Q192 83 185 164C174 244 -6 271 52 401Q93 484 282 345"));
                d.DrawGeometry(null,dot,Geometry.Parse("M-20 85C182 65 200 186 124 220S-63 371 78 403Q174 421 257 360"));
                d.PushTransform(new TranslateTransform(93,297));d.PushTransform(new RotateTransform(-13));
                d.DrawRoundedRectangle(null,line,new Rect(-64,-42,128,82),4,4);
                d.DrawGeometry(null,line,Geometry.Parse("M-62 -39L0 7 62 -39M-61 38L-16 -5M16 -5L61 38 M-58 -35L0 -78 58 -35 M-53 -33V-58H53V-33 M-42 -45H8M-42 -37H27"));
                d.DrawEllipse(b,null,new Point(0,6),10,10);d.Pop();d.Pop();
                d.DrawEllipse(null,dot,new Point(174,176),31,31);
                mark(173,176,16,21);mark(68,171,34,-32);mark(212,288,22,55);mark(158,399,31,105);mark(35,430,20,-40);
            }else if(m==4){
                d.DrawGeometry(null,line,Geometry.Parse("M-27 331L90 399 231 317V154L90 73 -26 139 M22 122L90 84 222 160V314L145 359 M-19 439 L44 375 105 445 153 410 180 431 242 384 300 429 M-21 465L56 413 136 469 219 404 304 450 M-26 451Q94 400 223 466"));
                d.DrawEllipse(null,dot,new Point(90,236),101,101);
                d.DrawEllipse(null,line,new Point(90,236),94,94);
                mark(90,236,84,0);mark(226,131,24,15);mark(178,358,31,-11);mark(48,105,18,-18);
            }else if(key=="duet")DrawDuet(d,p,day);
            else DrawJourney(d,key,fill,b,line,dot);
        }
        brush=new DrawingBrush(drawing){ViewboxUnits=BrushMappingMode.Absolute,Viewbox=new Rect(0,0,330,540),Stretch=Stretch.Fill};
        brush.Freeze();
        return plates[m,h,k]=brush;
    }
}

sealed partial class DragonStudio
{
    void MotifChoices(ref Action update){
        Heading("聊天纹样");
        var row=new UniformGrid{Columns=4,Margin=new Thickness(0,1,0,1)};
        settings.Children.Add(row);
        Action repaint=null;
        for(int i=0;i<StudioMotifs.Keys.Length;i++){
            int n=i;
            string id=StudioMotifs.Keys[n],label=StudioMotifs.Names[n];
            var b=Btn("",()=>{comparing=false;o.Motif=id;repaint();Refresh();});
            var art=new System.Windows.Controls.Image{Width=20,Height=20,Margin=new Thickness(0,0,5,0)};
            var column=new StackPanel{Orientation=Orientation.Horizontal};
            column.Children.Add(art);
            column.Children.Add(new TextBlock{Text=label,FontSize=12,VerticalAlignment=VerticalAlignment.Center});
            if(id=="duet"){
                column.Children.Add(new TextBlock{Text="Luna  /  Sol",FontSize=12,Opacity=.84,
                    Margin=new Thickness(10,0,0,0),VerticalAlignment=VerticalAlignment.Center});
                b.ToolTip="用新月和太阳点缀消息、侧栏与输入框";
            }
            b.Content=column;b.Margin=new Thickness(0,0,4,4);b.Padding=new Thickness(0,7,0,7);
            AutomationProperties.SetName(b,label);
            repaint+=delegate{
                bool selected=o.Motif==id;
                CrownChoice(b,selected);
                b.IsEnabled=o.WorkspaceStyle!="off";
                var palette=CrownArt.Palette(o.CrownHue);
                var brush=Contrast?b.Foreground:new SolidColorBrush(o.DarkStudio?palette.Light:palette.Accent(true));
                Brush glint=id=="duet"?Contrast?b.Foreground:new SolidColorBrush(palette.Foil(!o.DarkStudio)):
                    selected?tint:surface;
                var vector=new DrawingGroup();
                using(var d=vector.Open()){
                    d.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,24,24));
                    StudioMotifs.Mark(d,id,new Point(12,12),10,brush,glint);
                }
                if(vector.CanFreeze)vector.Freeze();
                art.Source=new DrawingImage(vector);
            };
            // Reserve a full row for the paired seal to avoid a lone 13th cell.
            if(id=="duet")settings.Children.Add(b);
            else row.Children.Add(b);
        }
        update+=repaint;
    }
}
