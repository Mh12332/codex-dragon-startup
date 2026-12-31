using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

sealed partial class DragonStudio
{
    void PortraitChoices(){
        bool movie=ThemeFile.IsMovie(o.Image);
        if(movie){
            Pick("壁纸播放","动态循环|静读封面","motion|still",o.StillWallpaper?"still":"motion",v=>o.StillWallpaper=v=="still");
            Note(o.StillWallpaper?"仅显示内嵌封面，保留原视频，随时可以切回动态。":
                DragonFinish.Economy(o)?"当前处于节能状态，聊天区将使用封面。":"聊天区静音循环。点预览区的播放按钮查看动画。");
        }
        Pick("壁纸构图",movie?"全景铺开|双人同框":"全景铺开|人物靠右|双人同框",
             movie?"panorama|duo":"panorama|portrait|duo",
             o.DuoFrame?"duo":o.PortraitFrame&&!movie?"portrait":"panorama",
             v=>{o.DuoFrame=v=="duo";o.PortraitFrame=v=="portrait";});
        if(o.DuoFrame)Note("适合左右各一人的横幅。窗口变窄时限制裁切，画面边缘渐隐。");
        if(o.PortraitFrame){
            Range("人物大小",o.PortraitScale,75,125,v=>o.PortraitScale=v);
            Note("横幅插画按可用空间缩放。窄窗、矮窗和竖图自动切回全景。");
        }
    }
    void WorkspaceSettings(){
        ReadingTools();
        if(o.NativeLaunch || !o.Enabled || o.Strength<=0){
            Note(o.NativeLaunch?"当前使用官方入口，聊天设计暂不显示。":"启用聊天壁纸才能装饰消息与输入框。");
            Row(Btn("选择主题",()=>Build(0)),Btn("聊天壁纸",()=>Build(1)));
        }
        Heading("装饰风格");
        var modes=new UniformGrid{Columns=3,Margin=new Thickness(0,0,0,6)};
        string[] styles={"full","quiet","off"},labels={"星辉","轻雾","关闭"};
        Action update=null;
        for(int i=0;i<3;i++){
            var mode=styles[i];
            var b=Btn(labels[i],()=>{comparing=false;o.WorkspaceStyle=mode;update();Refresh();});
            if(mode=="off")AutomationProperties.SetName(b,"关闭装饰");
            b.Margin=new Thickness(0,0,4,0);
            b.Padding=new Thickness(3,9,3,9);
            update+=delegate{CrownChoice(b,o.WorkspaceStyle==mode);};
            modes.Children.Add(b);
        }
        settings.Children.Add(modes);
        var hint=Text("",12,true);settings.Children.Add(hint);
        Action explain=()=>{
            hint.Text=o.WorkspaceStyle=="off"?"已隐藏聊天装饰，顶栏保持原样。":
                o.DecorIntensity==0?"已隐藏聊天装饰，增大浓度可恢复。":
                o.WorkspaceStyle=="quiet"?"减淡边线和光影，适合长时间阅读。":"在输入框、消息和侧栏展示所选纹样。";
        };
        var intensity=Range("装饰浓度",o.DecorIntensity,0,100,v=>{
            bool toggle=(v==0)!=(o.DecorIntensity==0);
            o.DecorIntensity=v;
            if(toggle)explain();
        });
        intensity.ToolTip="调整纹样、边线和光影。调至零仍可使用输入淡化，壁纸和顶栏保持原样。";
        AutomationProperties.SetHelpText(intensity,(string)intensity.ToolTip);
        MotifChoices(ref update);
        Heading("点缀配色");
        var tones=new UniformGrid{Columns=CrownArt.Hues.Length>8?3:4,Margin=new Thickness(0,0,0,2)};
        for(int i=0;i<CrownArt.Hues.Length;i++){
            string hue=CrownArt.Hues[i];
            var b=Btn("",()=>{comparing=false;o.CrownHue=hue;update();Refresh();});
            var line=new StackPanel();
            line.Children.Add(new Border{Background=CrownArt.Swatch(hue,23),Height=12,
                CornerRadius=new CornerRadius(6),Margin=new Thickness(10,2,10,5)});
            line.Children.Add(new TextBlock{Text=toneLabels[i],FontSize=12,HorizontalAlignment=HorizontalAlignment.Center});
            b.Content=line;b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            b.Margin=new Thickness(0,0,4,4);b.Padding=new Thickness(0,6,0,6);
            AutomationProperties.SetName(b,toneLabels[i]);
            update+=delegate{CrownChoice(b,hue==o.CrownHue);};
            tones.Children.Add(b);
        }
        settings.Children.Add(tones);
        Note("与顶栏共用，正文和代码保留客户端配色。");
        if(o.Enabled&&!o.NativeLaunch)PortraitChoices();
        Heading("装饰区域");
        var a=Flag("消息、引用与代码块",o.StyleMessages,v=>o.StyleMessages=v);
        var b2=Flag("输入框与聚焦光线",o.StyleComposer,v=>o.StyleComposer=v);
        var d=Flag("项目列表与选中提示",o.StyleNavigation,v=>o.StyleNavigation=v);
        var focus=Flag("输入时淡化壁纸",o.FocusFade,v=>o.FocusFade=v);
        focus.ToolTip="编辑区获得焦点时，将聊天壁纸减到原强度的 35%。切到别处立即恢复。";
        b2.Click+=delegate{focus.IsEnabled=o.StyleComposer&&o.WorkspaceStyle!="off";};
        update+=delegate{
            focus.IsEnabled=o.StyleComposer&&o.WorkspaceStyle!="off";
            intensity.IsEnabled=a.IsEnabled=b2.IsEnabled=d.IsEnabled=o.WorkspaceStyle!="off";
            explain();
        };
        update();
        if(o.SidebarMode=="off")Note("侧栏使用原生外观，选择侧栏壁纸后生效。");
        Row(Btn("分区搭配与托盘设置",()=>Build(10)));
        Heading("阅读舒适度");
        Range("正文阅读保护",o.Reading,0,100,v=>o.Reading=v);
        Range("保护区域宽度",o.ReadWidth,30,90,v=>o.ReadWidth=v);
        if(Contrast)Note("系统高对比度下暂停所有装饰。");
    }
}

sealed partial class StudioPreview
{
    internal bool Conversation,Typing;
    // The focus option can still dim the artwork when ornaments are at zero.
    double FocusDepth {get{return Typing&&WorkspaceOn&&Value.Enabled&&Value.FocusFade&&Value.StyleComposer?.35:1;}}
    bool WorkspaceOn {get{return !SystemParameters.HighContrast && !Value.NativeLaunch && Value.WorkspaceStyle!="off";}}
    bool Decorated {get{return WorkspaceOn&&Value.DecorIntensity>0;}}
    bool ChatDecorated {get{return Decorated&&Value.Enabled&&Value.Strength>0;}}
    bool RailDecorated {get{return Decorated&&Value.StyleNavigation&&(Value.SidebarMode=="shared"?
        ChatDecorated:Value.SidebarMode=="independent"?Value.Sidebar.Enabled&&Value.Sidebar.Strength>0:
        Value.SidebarMode=="orbit"||Value.SidebarMode=="art");}}
    double Intensity {get{return Math.Min(100,Math.Max(0,Value.DecorIntensity))*.01;}}
    double Finish {get{return Intensity*(Value.WorkspaceStyle=="quiet" ? .45 : 1);}}
    HeaderColors pigments;
    Color iris,reflected,secondary;
    void Tones(){
        var c=surface.Color;
        bool light=.213*c.R+.715*c.G+.072*c.B>140;
        pigments=HeaderColors.Palette(Value.CrownHue,light);
        iris=light?pigments.Tint:HeaderColors.Rgb(Value.CrownHue=="duet"?0xC4B1F4u:Value.CrownHue=="petal"?0xFFAAC6u:
             Value.CrownHue=="lagoon"?0x7FE2CDu:Value.CrownHue=="ember"?0xFFB57Fu:
             Value.CrownHue=="frost"?0xAFBDFFu:Value.CrownHue=="rose"?0xF39BCEu:
             Value.CrownHue=="glacier"?0x77C6FFu:Value.CrownHue=="violet"?0xB79AFFu:0xB7A2FFu);
        // The illustration supplies a secondary light, while the manually
        // chosen hue still defines line art and the primary emblem.
        var tone=ThemeTones.Resolve(Value).Pick(!light);
        reflected=Mix(iris,(Color)ColorConverter.ConvertFromString(tone.accent),.42);
        secondary=Mix(pigments.Second,(Color)ColorConverter.ConvertFromString(tone.skill),.34);
    }
    Brush Tint(Color c,double amount){return new SolidColorBrush(c){Opacity=amount*Finish};}
    LinearGradientBrush Sheen(double power){
        return new LinearGradientBrush(new GradientStopCollection{Stop(reflected,power,0),Stop(reflected,power*.28,.54),
            Stop(secondary,power*.72,1)},new Point(),new Point(1,.28)){Opacity=Finish};
    }
    void Silver(DrawingContext d,double x,double y,double width,double strength){
        var b=new LinearGradientBrush(new GradientStopCollection{Stop(reflected,0,0),Stop(reflected,.68,.3),
            Stop(pigments.Metal,.96,.72),Stop(secondary,0,1)},new Point(),new Point(1,0));
        b.Opacity=strength*Finish;d.DrawRectangle(b,null,new Rect(x,y,width,1.1));
    }
    string SidePattern {get{return Value.NavigationMotif??Value.Motif;}}
    string InputPattern {get{return Value.ComposerMotif??Value.Motif;}}
    string MessagePattern {get{return Value.MessageMotif??Value.Motif;}}
    void Insignia(DrawingContext d,double x,double y,double radius,string pattern=null){
        pattern=pattern??InputPattern;
        if(pattern=="classic")HeaderSpark(d,x,y,radius,pigments.Metal,Finish);
        else StudioMotifs.Mark(d,pattern,new Point(x,y),radius*1.16,Tint(iris,1),Tint(pigments.Metal,1));
    }
    void MessageSample(DrawingContext d,Rect chat,double left,double right,double bottom,Brush ink,Brush quiet){
        bool styled=ChatDecorated && Value.StyleMessages;
        double width=right-left,top=chat.Top+62;
        string prompt=width<358?"设计一套终端配色。":"帮我设计一套终端配色。";
        var box=new Rect(right-Math.Min(width,203),top,Math.Min(width,203),44);
        d.DrawRoundedRectangle(surface,edge,box,15,15);
        if(styled){
            d.DrawRoundedRectangle(Sheen(.22),new Pen(Tint(iris,.44),1),box,15,15);
            Silver(d,right-130,top,110,.91);
        }
        Label(d,prompt,box.X+box.Width*.5,top+22,16,ink,Normal,true);
        double y=top+(bottom-top<304?70:81);
        var emphasis=styled?new SolidColorBrush(Mix(((SolidColorBrush)ink).Color,iris,Finish*.27)):ink;
        if(styled){
            if(MessagePattern=="radio"||MessagePattern=="luna"){
                d.PushTransform(new TranslateTransform(left-12,y));
                if(MessagePattern=="radio")d.DrawGeometry(null,new Pen(Tint(iris,1),1.65){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round},RadioWave);
                else d.DrawGeometry(Tint(iris,1),null,LunarBadge);
                d.Pop();
            }else Insignia(d,left-12,y,5,MessagePattern);
            Silver(d,left-10,y+17,182,.52);
        }
        Label(d,"先让代码清晰可读",left,y,20,emphasis,Bold);
        if(bottom-y<56)return;
        Label(d,width<348?"保留语法色，降低背景亮度。":"保留语法高亮，降低背景亮度。",left,y+41,15.5,ink);
        if(bottom-y<117)return;
        var quote=new Rect(left,y+67,width,41);
        if(styled)d.DrawRectangle(Sheen(.13),null,quote);
        var quoteRule=new Rect(left,quote.Y,3,quote.Height);
        if(!styled||Intensity<1){
            d.PushOpacity(styled?1-Intensity:1);d.DrawRectangle(quiet,null,quoteRule);d.Pop();
        }
        if(styled)d.DrawRectangle(Tint(iris,.73),null,quoteRule);
        Label(d,"用强调色标记当前行和光标。",left+17,y+87,15,ink);
        if(bottom-y>=207){
            var code=new Rect(left,y+121,width,80);
            d.DrawRoundedRectangle(surface,null,code,10,10);
            if(Value.CodeGuard)d.DrawRoundedRectangle(Tint(iris,.045),new Pen(Tint(iris,.7),1.4),code,10,10);
            if(!styled||Intensity<1){
                d.PushOpacity(styled?1-Intensity:1);d.DrawRoundedRectangle(null,edge,code,10,10);d.Pop();
            }
            if(styled)d.DrawRoundedRectangle(null,new Pen(Tint(iris,.45),1),code,10,10);
            d.PushClip(new RectangleGeometry(code,10,10));
            var codeHead=new Rect(left,code.Top,width,33);
            if(!styled||Intensity<1){
                d.PushOpacity(styled?1-Intensity:1);d.DrawRectangle(new SolidColorBrush(Color.FromArgb(20,120,120,120)),null,codeHead);d.Pop();
            }
            if(styled)d.DrawRectangle(Sheen(.16),null,codeHead);
            d.DrawLine(edge,new Point(left,code.Top+33),new Point(right,code.Top+33));
            Label(d,"JavaScript",left+13,code.Top+17,14,quiet,Latin);
            Label(d,"\uE8C8",right-25,code.Top+17,13,quiet,Glyph);
            var mono=new Typeface("Consolas");
            var keyword=B(Palette.Get(Dark,"skill"));
            Label(d,"const",left+13,code.Top+56,15,keyword,mono);
            Label(d,"accent =",left+63,code.Top+56,15,ink,mono);
            Label(d,"\""+Palette.Get(Dark,"accent")+"\"",left+138,code.Top+56,15,B(Palette.Get(Dark,"diffAdded")),mono);
            d.Pop();
        }
    }
    void Welcome(DrawingContext d,double center,double top,double column,double y,Brush ink){
        bool styled=ChatDecorated&&Value.StyleComposer;
        double size=Math.Min(26,column*.071);
        if(styled&&y-top>110){
            double cy=y-size-31;
            HeaderHaze(d,center,cy,84,31,iris,.19*Finish);
            Silver(d,center-104,cy,82,.84);Silver(d,center+22,cy,82,.84);
            if(StudioMotifs.IsJourney(InputPattern))WelcomeJourney(d,center,cy);
            else{
                d.DrawEllipse(null,new Pen(Tint(iris,.75),1),new Point(center,cy),16,16);
                d.PushTransform(new RotateTransform(-17,center,cy));
                d.DrawEllipse(null,new Pen(Tint(pigments.Second,.81),1.15),new Point(center,cy),32,5);
                d.Pop();
                Insignia(d,center,cy,11);
                HeaderSpark(d,center+21,cy-15,3.5,pigments.Metal,Finish);
                HeaderSpark(d,center-26,cy+13,4,pigments.Metal,Finish);
            }
        }
        var color=styled?new SolidColorBrush(Mix(((SolidColorBrush)ink).Color,iris,.16*Finish)):ink;
        Label(d,"今天想做点什么？",center,y,size,color,Bold,true);
    }
    // Freeze the small repeat paths separately. They are re-used as the
    // intensity slider updates brush opacity without reparsing the artwork.
    static Geometry JourneyPath(string path){
        var shape=Geometry.Parse(path);shape.Freeze();return shape;
    }
    static readonly Geometry RadioWave=JourneyPath("M-5 -1V1 M-2.5 -3V3 M0 -5V5 M2.5 -2V2 M5 -1V1");
    static readonly Geometry LunarBadge=JourneyPath("M0 -6Q4 -4 3.2 0L5 2.1V4L2 3.2L0 6L-2 3.2L-5 4V2.1L-3.2 0Q-4 -4 0 -6Z");
    static readonly Geometry SeaWake=JourneyPath("M-73 6Q-58 2 -43 6T-13 6 M13 6Q28 2 43 6T73 6 M-58 13Q-37 8 -18 13 M18 13Q31 9 60 13");
    static readonly Geometry SeaGulls=JourneyPath("M-39 -13Q-33 -14 -29 -10Q-26 -15 -20 -14Q-26 -12 -29 -8Q-34 -12 -39 -13 M31 -7Q37 -8 41 -4Q44 -9 50 -8Q44 -6 41 -2Q36 -6 31 -7");
    static readonly Geometry RadioPulse=JourneyPath("M17 0H26L30 -5L34 6L39 -12L43 12L48 -5L52 4L55 0H81");
    static readonly Geometry SeaTrim=JourneyPath("M-4 2Q106 9 186 4T334 6T521 4T645 3M44 3Q92 6 124 3M194 8Q240 4 269 8M435 11Q478 10 523 6");
    static readonly Geometry RadioTrim=JourneyPath("M0 3H126M160 3H317L322 1L326 9L332 3L338 6L341 3H429M463 3H644M130 9H159M421 8H443M461 8H498");
    static readonly Geometry LunaTrim=JourneyPath("M0 4Q120 1 227 6T440 3T644 3M127 8Q168 7 213 3M390 4Q462 10 523 3M254 6H355");
    static readonly Geometry SodaTrim=JourneyPath("M-1 4H115M133 4H147M179 4Q235 8 308 4T435 4M461 4H656M281 8H344M468 9H480");
    static readonly Geometry KiteTrim=JourneyPath("M-1 4Q116 12 187 4T383 5Q413 8 443 5M456 4Q558 -1 645 4M348 10Q407 7 443 8");
    static readonly Geometry PlaneTrim=JourneyPath("M-1 4Q118 -1 204 5C303 12 345 -1 417 6M471 4Q559 9 646 3");
    static readonly Geometry SodaLeaf=JourneyPath("M-16 -2Q-12 -9 -2 -8Q-2 -1 -16 -2ZM-16 -2Q-19 -9 -29 -10Q-29 -1 -16 -2Z");
    static readonly Geometry KoiRings=JourneyPath("M-68 8C-63 1 -25 0 -21 7C-22 13 -59 15 -68 8 M21 -6C29 -12 64 -12 66 -6C65 0 26 -1 21 -6");
    static readonly Geometry KiteTails=JourneyPath("M-8 8C-28 25 -52 -17 -73 -8 M6 8C32 21 59 -11 79 3 M-37 8Q-49 5 -58 10 M41 4Q53 -6 67 -8");
    static readonly Geometry PaperTrail=JourneyPath("M-105 1C-54 -21 2 25 45 11C68 -1 39 -14 34 2C30 18 83 10 101 -4");
    static readonly Geometry SidebarSteam=JourneyPath("M10 172Q66 160 157 161M39 178Q97 172 123 174");
    static readonly Geometry SidebarRipples=JourneyPath("M-18 158Q58 131 142 151T287 154 M-5 167Q36 158 93 165");
    static readonly Geometry SidebarRibbons=JourneyPath("M17 169C78 153 100 127 136 79M69 157Q96 138 110 114M77 186Q135 143 152 105");
    static readonly Geometry SidebarArcs=JourneyPath("M10 184C88 160 91 113 58 115C33 122 69 154 123 133Q173 106 176 87");
    static readonly Geometry TwinOrbits=JourneyPath("M-83 1 Q-60 -9 -21 -3 M21 3 Q60 9 83 -1 M-66 7 Q-38 12 -16 4 M16 -4 Q38 -12 66 -7");
    static readonly Geometry TwinThread=JourneyPath("M0 4H94 Q165 13 259 4L290 4 M350 4L381 4 Q475 13 546 4H640 M272 8L306 5 M334 5L368 8");
    void PostcardSidebar(DrawingContext d,Brush mark,Brush metal,Pen line){
        var dotted=new Pen(mark,2){DashStyle=DashStyles.Dot};
        if(SidePattern=="duet"){
            d.DrawEllipse(null,line,new Point(96,122),74,26);
            d.DrawEllipse(null,dotted,new Point(96,122),87,33);
            StudioMotifs.Mark(d,"duet",new Point(96,122),29,mark,metal);
            d.DrawEllipse(Tint(pigments.Second,.86),null,new Point(149,104),5,5);
            HeaderSpark(d,38,83,7,pigments.Metal,Finish);
        }else if(SidePattern=="soda"){
            d.DrawGeometry(null,line,SidebarSteam);
            d.DrawEllipse(null,line,new Point(83,102),16,16);
            d.DrawEllipse(metal,null,new Point(95,71),5,5);
            d.DrawEllipse(null,line,new Point(57,67),9,9);
            d.DrawEllipse(mark,null,new Point(66,134),4,4);
        }else if(SidePattern=="koi"){
            d.DrawGeometry(null,line,SidebarRipples);
            d.DrawEllipse(null,line,new Point(59,111),32,6);
            d.DrawEllipse(null,dotted,new Point(59,111),49,10);
            d.DrawEllipse(metal,null,new Point(59,111),9,1.4);
        }else if(SidePattern=="kite"){
            d.DrawGeometry(null,line,SidebarRibbons);
            d.DrawGeometry(null,dotted,SidebarArcs);
            StudioMotifs.Mark(d,"kite",new Point(57,84),24,metal,mark,-19);
        }else{
            d.DrawGeometry(null,dotted,SidebarArcs);
            StudioMotifs.Mark(d,"paper",new Point(86,85),19,metal,mark,-20);
            HeaderSpark(d,62,152,6,pigments.Metal,Finish);
        }
    }
    void WelcomeJourney(DrawingContext d,double x,double y){
        d.PushTransform(new TranslateTransform(x,y));
        var line=new Pen(Tint(iris,.86),1.35){LineJoin=PenLineJoin.Round};
        if(InputPattern=="duet"){
            d.DrawGeometry(null,line,TwinOrbits);
            HeaderSpark(d,-52,-4,4,pigments.Metal,Finish);
            d.DrawEllipse(Tint(pigments.Second,.95),null,new Point(52,5),3.2,3.2);
            Insignia(d,0,0,20);
        }else if(InputPattern=="voyage"){
            d.DrawGeometry(null,line,SeaWake);
            d.DrawGeometry(Tint(pigments.Metal,1),null,SeaGulls);
            Insignia(d,0,-2,14);
        }else if(InputPattern=="radio"){
            for(int sign=-1;sign<=1;sign+=2){
                d.PushTransform(new ScaleTransform(sign,1));
                d.DrawGeometry(null,line,RadioPulse);
                d.Pop();
            }
            Insignia(d,0,0,15);
        }else if(InputPattern=="luna"){
            Insignia(d,0,0,17);
            HeaderSpark(d,-32,-7,4,pigments.Metal,Finish);
            HeaderSpark(d,36,6,4,pigments.Metal,Finish);
            HeaderSpark(d,65,-6,3,pigments.Metal,Finish);
            HeaderSpark(d,-58,7,3,pigments.Metal,Finish);
        }else{
            Insignia(d,0,0,16);
            if(InputPattern=="soda"){
                d.DrawEllipse(null,line,new Point(-32,-6),4,4);
                d.DrawEllipse(null,line,new Point(41,-8),6,6);
                d.DrawEllipse(Tint(pigments.Metal,1),null,new Point(-53,5),3,3);
                d.DrawEllipse(Tint(iris,1),null,new Point(29,7),2.2,2.2);
                d.PushTransform(new TranslateTransform(-36,1));
                d.DrawGeometry(Tint(iris,1),null,SodaLeaf);
                d.Pop();
            }else if(InputPattern=="koi"){
                d.DrawGeometry(null,line,KoiRings);
                d.DrawEllipse(null,line,new Point(-45,8),14,2.6);
                d.DrawEllipse(null,line,new Point(43,-6),12,2);
            }else if(InputPattern=="kite"){
                d.DrawGeometry(null,line,KiteTails);
                HeaderSpark(d,-30,-5,3,pigments.Metal,Finish);
                HeaderSpark(d,59,8,3,pigments.Metal,Finish);
            }else{
                line.DashStyle=DashStyles.Dot;
                d.DrawGeometry(null,line,PaperTrail);
                HeaderSpark(d,-47,-8,4,pigments.Metal,Finish);
            }
        }
        d.Pop();
    }
    double InputRadius{get{return Value.PixelTrim?4:InputPattern=="soda"?28:InputPattern=="luna"?10:19;}}
    void InputSkin(DrawingContext d,Rect box){
        double corner=InputRadius;
        var clip=new RectangleGeometry(box,corner,corner);
        d.PushClip(clip);
        d.DrawRectangle(Tint(iris,.09),null,box);
        d.DrawRectangle(Sheen(.13),null,box);
        HeaderHaze(d,box.X,box.Bottom,box.Width*.34,46,iris,.23*Finish);
        HeaderHaze(d,box.Right,box.Bottom,box.Width*.42,44,pigments.Second,.2*Finish);
        if(Value.PixelTrim)for(double px=box.X+10;px<box.Right-9;px+=8)
            d.DrawRectangle(Tint(iris,.63),null,new Rect(px,box.Top+2,3,2));
        var x=box.X+.7*box.Width;
        HeaderHaze(d,x,box.Top,box.Width*.34,19,pigments.Second,.18*Finish);
        Silver(d,box.X,box.Top,box.Width,1);
        if(InputPattern=="duet"){
            d.PushTransform(new MatrixTransform(box.Width/640,0,0,1,box.X,box.Top));
            d.DrawGeometry(null,new Pen(Sheen(.96),1.25),TwinThread);
            d.Pop();
            x=box.X+box.Width*.5;
            HeaderSpark(d,x-12,box.Top+5,2.7,pigments.Metal,Finish);
            d.DrawEllipse(Tint(pigments.Second,.92),null,new Point(x+12,box.Top+5),1.7,1.7);
        }else if(StudioMotifs.IsJourney(InputPattern)){
            bool sea=InputPattern=="voyage",sound=InputPattern=="radio";
            bool soda=InputPattern=="soda",koi=InputPattern=="koi",kite=InputPattern=="kite",paper=InputPattern=="paper";
            d.PushTransform(new MatrixTransform(box.Width/640,0,0,1,box.X,box.Top));
            var ribbon=new Pen(Tint(iris,.75),1);
            if(paper)ribbon.DashStyle=DashStyles.Dash;
            d.DrawGeometry(null,ribbon,sea||koi?SeaTrim:sound?RadioTrim:soda?SodaTrim:kite?KiteTrim:paper?PlaneTrim:LunaTrim);
            d.Pop();
            double trim=box.X+box.Width*.23;
            if(sea){
                d.PushTransform(new MatrixTransform(.45,0,0,.45,trim,box.Top+10));
                d.DrawGeometry(Tint(pigments.Metal,1),null,SeaGulls);
                d.Pop();
            }else if(sound){
                d.PushTransform(new TranslateTransform(trim,box.Top+6));
                d.DrawGeometry(null,new Pen(Tint(pigments.Metal,.88),1.4),RadioWave);
                d.Pop();
            }else if(soda){
                var bubbles=new Pen(Tint(iris,.84),1);
                d.DrawEllipse(null,bubbles,new Point(trim-7,box.Top+7),3,3);
                d.DrawEllipse(null,bubbles,new Point(trim+3,box.Top+4),2,2);
                d.DrawEllipse(Tint(pigments.Metal,.9),null,new Point(trim+11,box.Top+6),1.6,1.6);
            }else if(koi){
                var ring=new Pen(Tint(iris,.84),1);
                d.DrawEllipse(null,ring,new Point(trim,box.Top+6),13,3.4);
                d.DrawEllipse(null,ring,new Point(trim,box.Top+6),7,1.6);
            }else if(kite||paper){
                StudioMotifs.Mark(d,InputPattern,new Point(trim,box.Top+5),5,Tint(pigments.Metal,1),Tint(iris,1),-24);
            }else{
                HeaderSpark(d,trim,box.Top+6,4,pigments.Second,Finish);
                HeaderSpark(d,trim+12,box.Top+4,2,pigments.Metal,Finish);
            }
        }else{
            Silver(d,box.X+box.Width*.19,box.Top+5,box.Width*.52,.82);
            HeaderSpark(d,box.X+box.Width*.25,box.Top+5,2.8,pigments.Second,Finish);
        }
        Insignia(d,x,box.Top+6,5);
        d.Pop();
        d.DrawRoundedRectangle(null,new Pen(InputPattern=="duet"?(Brush)Sheen(Typing?.98:.7):Tint(iris,Typing?.96:.56),Typing?1.9:1.3),box,corner,corner);
    }
}
