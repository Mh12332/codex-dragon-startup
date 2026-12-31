using System;
using System.Globalization;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Effects;
using Pic=ChatWallpaper.PictureOptions;

sealed partial class StudioPreview:FrameworkElement
{
    public ChatWallpaper.Options Value;
    public ClientColors Palette;
    public bool Dark,ColorSample;
    public bool Side;
    public double SideFraction=.238;
    public double LayoutScale=.58;
    public Action Changed;
    Pic Target{get{return Side?Value.Sidebar:Value;}}
    Point start;int x,y;
    Rect viewport,artwork;
    BitmapSource orbit,dayOrbit;
    const int SampleWidth=24,SampleHeight=16;
    sealed class SourceImage {
        internal string Path;
        internal long Ticks,Length;
        internal double Aspect;
        internal BitmapSource Source,Soft,Alternate;
        internal int Blur,AlternateBlur;
        internal void PrepareBlur(int radius){
            if(radius<=0||radius==Blur)return;
            // Independent chat and sidebar may share a photo with different
            // blur radii. Keep both layers hot while panning either one.
            var next=radius==AlternateBlur?Alternate:Soften(Source,radius);
            Alternate=Soft;AlternateBlur=Blur;
            Soft=next;Blur=radius;
        }
        internal byte[] Pixels;
        internal int Cost {
            get { return Source.PixelWidth*Source.PixelHeight+(Soft==null?0:Soft.PixelWidth*Soft.PixelHeight)
                +(Alternate==null?0:Alternate.PixelWidth*Alternate.PixelHeight); }
        }
    }
    // Per-window LRU. Keep decoded posters and two blur levels per picture, not
    // a bitmap for every slider position. All streams close before insertion.
    const int MaxPixels=9*1024*1024;
    readonly List<SourceImage> recent=new List<SourceImage>();
    static int ClampAnchor(double value){return Math.Min(100,Math.Max(0,(int)Math.Round(value)));}
    static int ZoomAnchor(double cursor,double span,double origin,double length,double factor,int fallback){
        double overflow=length*factor-span;
        return overflow<1?fallback:ClampAnchor(100*((cursor-origin)*factor-cursor)/overflow);
    }
    public StudioPreview(){
        Cursor=Cursors.SizeAll;
        RenderOptions.SetBitmapScalingMode(this,BitmapScalingMode.HighQuality);
        System.Windows.Automation.AutomationProperties.SetName(this,"Codex 工作区预览");
        MouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e){
            start=e.GetPosition(this);
            if(!viewport.Contains(start))return;
            x=Target.CropX;y=Target.CropY;
            e.Handled=CaptureMouse();
        };
        MouseMove+=delegate(object sender,MouseEventArgs e){
            if(!IsMouseCaptured)return;
            var v=e.GetPosition(this)-start;
            double dx=artwork.Width-viewport.Width,dy=artwork.Height-viewport.Height;
            int nx=dx>1?ClampAnchor(x-v.X*100/dx):x;
            int ny=dy>1?ClampAnchor(y-v.Y*100/dy):y;
            if(nx==Target.CropX&&ny==Target.CropY)return;
            Target.CropX=nx;Target.CropY=ny;InvalidateVisual();
            if(Changed!=null)Changed();
        };
        MouseLeftButtonUp+=delegate{if(IsMouseCaptured)ReleaseMouseCapture();};
        MouseWheel+=delegate(object sender,MouseWheelEventArgs e){
            var cursor=e.GetPosition(this);
            if(IsMouseCaptured||!viewport.Contains(cursor))return;
            e.Handled=true;
            int zoom=Math.Max(100,Math.Min(250,Target.Zoom+Math.Sign(e.Delta)*5));
            if(zoom==Target.Zoom)return;
            double factor=zoom/(double)Target.Zoom;
            Target.CropX=ZoomAnchor(cursor.X-viewport.X,viewport.Width,artwork.X-viewport.X,artwork.Width,factor,Target.CropX);
            Target.CropY=ZoomAnchor(cursor.Y-viewport.Y,viewport.Height,artwork.Y-viewport.Y,artwork.Height,factor,Target.CropY);
            Target.Zoom=zoom;
            // Keep subsequent wheel messages anchored even before the next render.
            artwork=Position(viewport,artwork.Width*factor,artwork.Height*factor,Target);
            InvalidateVisual();
            if(Changed!=null)Changed();
        };
    }
    static Brush B(string s){return (Brush)new BrushConverter().ConvertFromString(s);}
    static readonly Typeface Normal=new Typeface("Microsoft YaHei UI");
    static readonly Typeface Bold=new Typeface(new FontFamily("Microsoft YaHei UI"),FontStyles.Normal,FontWeights.SemiBold,FontStretches.Normal);
    static readonly Typeface Glyph=new Typeface("Segoe MDL2 Assets");
    static readonly Typeface Latin=new Typeface("Segoe UI Semibold");
    void Label(DrawingContext d,string text,double x,double y,double size,Brush b,Typeface face=null,bool centered=false){
        var f=new FormattedText(text,CultureInfo.CurrentUICulture,FlowDirection.LeftToRight,face??Normal,size,b,VisualTreeHelper.GetDpi(this).PixelsPerDip);
        d.DrawText(f,new Point(centered?x-f.Width*.5:x,y-f.Height*.5));
    }
    SourceImage ImageFor(Pic p,int blur){
        try{
            var fileInfo=String.IsNullOrEmpty(p.Image)?null:new FileInfo(p.Image);
            if(fileInfo==null||!fileInfo.Exists)fileInfo=new FileInfo(DragonContext.StillPath);
            long ticks=fileInfo.LastWriteTimeUtc.Ticks,length=fileInfo.Length;
            SourceImage current=null;
            for(int i=0;i<recent.Count;i++){
                var item=recent[i];
                if(!String.Equals(item.Path,fileInfo.FullName,StringComparison.OrdinalIgnoreCase))continue;
                if(item.Ticks==ticks&&item.Length==length)current=item;
                if(i==0&&current!=null&&(blur==0||current.Blur==blur))return current;
                recent.RemoveAt(i);break;
            }
            if(current==null){
                using(var file=ThemeFile.PreviewStream(fileInfo.FullName)){
                    var decoder=BitmapDecoder.Create(file,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None);
                    var frame=decoder.Frames[0];
                    int width=frame.PixelWidth,height=frame.PixelHeight;
                    if(width<1||height<1||width*(long)height>50000000)return null;
                    file.Position=0;
                    var decoded=new BitmapImage();
                    decoded.BeginInit();
                    decoded.CacheOption=BitmapCacheOption.OnLoad;
                    if(height>width*2L)decoded.DecodePixelHeight=Math.Min(1920,height);
                    else decoded.DecodePixelWidth=Math.Min(1120,width);
                    decoded.StreamSource=file;
                    decoded.EndInit();decoded.Freeze();
                    current=new SourceImage{Path=fileInfo.FullName,Ticks=ticks,Length=length,
                        Aspect=(double)width/height,Source=decoded,Pixels=Sample(decoded)};
                }
            }
            current.PrepareBlur(blur);
            recent.Insert(0,current);
            int pixels=0;
            for(int i=0;i<recent.Count;i++){
                pixels+=recent[i].Cost;
                if(i<8&&pixels<=MaxPixels)continue;
                recent.RemoveRange(i,recent.Count-i);break;
            }
            return current;
        }catch(Exception){return null;}
    }
    static BitmapSource Soften(BitmapSource image,int radius){
        // Blur is a low-pass filter. As the radius grows we can shrink the
        // intermediate raster and scale the kernel proportionally, while the
        // original dimensions continue to determine zoom and crop.
        int kernel=(int)(radius*1.12);
        double width=image.PixelWidth,height=image.PixelHeight;
        double scale=width<300||height<168?1:Math.Min(1,Math.Max(3.0,Math.Ceiling(kernel/3.0))/kernel);
        int w=Math.Max(1,(int)Math.Round(width*scale)),h=Math.Max(1,(int)Math.Round(height*scale));
        var v=new DrawingVisual{Effect=new BlurEffect{Radius=radius*1.12*scale}};
        if(scale<1)RenderOptions.SetBitmapScalingMode(v,BitmapScalingMode.HighQuality);
        double bleed=Math.Ceiling(radius*1.3)*scale;
        using(var d=v.RenderOpen())d.DrawImage(image,new Rect(-bleed,-bleed,w+2*bleed,h+2*bleed));
        var bmp=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
        bmp.Render(v);bmp.Freeze();return bmp;
    }
    // Match the renderer's small, alpha-weighted color sampler. Never read back
    // a full-size wallpaper while the user adjusts the crop.
    static byte[] Sample(BitmapSource source){
        var v=new DrawingVisual();
        RenderOptions.SetBitmapScalingMode(v,BitmapScalingMode.HighQuality);
        using(var c=v.RenderOpen())c.DrawImage(source,new Rect(0,0,SampleWidth,SampleHeight));
        var bmp=new RenderTargetBitmap(SampleWidth,SampleHeight,96,96,PixelFormats.Pbgra32);
        bmp.Render(v);
        var data=new byte[SampleWidth*SampleHeight*4];
        bmp.CopyPixels(data,SampleWidth*4,0);
        return data;
    }
    static Color SampleColor(byte[] pixels,Rect crop,Rect bounds,double y,Color paper){
        if(pixels==null||y<crop.Top||y>crop.Bottom||crop.Width<1||crop.Height<1)return paper;
        int first=Math.Max(0,(int)((bounds.Left-crop.Left)*SampleWidth/crop.Width));
        int last=Math.Min(SampleWidth-1,(int)((bounds.Right-crop.Left)*SampleWidth/crop.Width));
        int row=Math.Min(SampleHeight-1,(int)((y-crop.Top)*SampleHeight/crop.Height));
        double r=0,g=0,b=0,a=0;
        for(int j=Math.Max(0,row-1);j<=Math.Min(row+1,SampleHeight-1);j++){
            for(int i=first;i<=last;i++){
                int k=4*(j*SampleWidth+i);
                // Pbgra32 channels have already been weighted by alpha.
                b+=pixels[k];g+=pixels[k+1];r+=pixels[k+2];a+=pixels[k+3];
            }
        }
        return a==0?paper:Color.FromRgb(Channel(r*255/a),Channel(g*255/a),Channel(b*255/a));
    }
    static byte Channel(double n){return (byte)Math.Max(0,Math.Min(255,Math.Round(n)));}
    static Color Mix(Color a,Color b,double t){
        return Color.FromRgb(Channel(a.R+(b.R-a.R)*t),Channel(a.G+(b.G-a.G)*t),Channel(a.B+(b.B-a.B)*t));
    }
    static GradientStop Stop(Color color,double alpha,double position){
        color.A=Channel(255*alpha);return new GradientStop(color,position);
    }
    static Rect Position(Rect bounds,double w,double h,Pic p){
        return new Rect(bounds.X+(bounds.Width-w)*(w>bounds.Width?p.CropX*.01:.5),
            bounds.Y+(bounds.Height-h)*(h>bounds.Height?p.CropY*.01:.5),w,h);
    }
    partial void DrawMovie(DrawingContext d,Pic p,Rect dest);
    void Paint(DrawingContext d,Pic p,Rect region,Rect bounds,bool side,Color paper){
        if(!p.Enabled)return;
        bool moving=MovieReady&&p==MovieLayer&&(p!=Value||!Value.StillWallpaper);
        var item=ImageFor(p,moving||p.Strength==0?0:p.Blur);
        if(item==null)return;
        var img=item.Source;
        double a=bounds.Width/img.PixelWidth,b=bounds.Height/img.PixelHeight;
        double scale=(p.Contain && Value.SidebarMode!="shared"?Math.Min(a,b):Math.Max(a,b))*p.Zoom/100;
        var dest=Position(bounds,img.PixelWidth*scale,img.PixelHeight*scale,p);
        bool pair=p==Value&&Value.DuoFrame;
        if(pair){
            var chat=bounds;
            if(Value.SidebarMode=="shared"){
                double sw=Math.Round(ActualWidth*SideFraction);
                chat=new Rect(bounds.X+sw,bounds.Y,Math.Max(1,bounds.Width-sw),bounds.Height);
            }
            dest=DuoBounds(bounds,chat,item.Aspect,p);
        }
        if(p==Target){viewport=bounds;artwork=dest;}
        if(p.Strength==0)return;
        double unit=Math.Max(.1,Math.Min(2,LayoutScale));
        if(!side&&!pair&&DrawPortrait(d,p,item,region,unit))return;
        d.PushClip(new RectangleGeometry(region));
        d.PushOpacity(p.Strength*.01*(side?1-Value.Frost*.0036:FocusDepth));
        int masks=pair?FeatherPair(d,bounds,dest):0;
        if(moving)DrawMovie(d,p,dest);
        else d.DrawImage(p.Blur==0?img:item.Soft,dest);
        while(masks-->0)d.Pop();
        d.Pop();
        if(!side&&Value.Reading>0){
            // Match readingMask in chat-wallpaper.js in unscaled chat units.
            double rim=(100-Value.ReadWidth)*.005,protect=Value.Reading*.01;
            double narrow=Math.Max(0,Math.Min(1,(1160-region.Width/unit)/360));
            double margin=protect*.94*narrow*(2-narrow);
            double shoulder=margin+(protect-margin)*(.5+Math.Max(0,Math.Min(.3,(p.Strength-50)*.01)));
            var veil=new LinearGradientBrush(new GradientStopCollection{
                Stop(paper,margin,0),Stop(paper,shoulder,rim/2),Stop(paper,protect,rim),
                Stop(paper,protect,1-rim),Stop(paper,shoulder,1-rim/2),Stop(paper,margin,1)
            },new Point(),new Point(1,0));
            d.DrawRectangle(veil,null,region);
        }
        // Use one continuous pair of gradients for a shared panorama. The
        // independent dock samples its own picture, including its own tint.
        double depth=46*unit+Math.Min(160*unit,Math.Max(78*unit,bounds.Height*.125))*Value.Edge*.01;
        double lower=Math.Min(184*unit,Math.Max(96*unit,bounds.Height*.165));
        Color tint=paper;
        if(p.FadeMode=="auto")tint=SampleColor(item.Pixels,dest,bounds,bounds.Top+depth*.45,paper);
        if(p.FadeMode=="custom"&&System.Text.RegularExpressions.Regex.IsMatch(p.FadeColor??"","^#[a-fA-F0-9]{6}$"))
            tint=(Color)ColorConverter.ConvertFromString(p.FadeColor);
        var upper=Mix(paper,tint,.11);
        var bottom=Mix(paper,SampleColor(item.Pixels,dest,bounds,bounds.Bottom-lower*.38,paper),pair&&p.FadeMode=="auto"?.18:p.Strength*.01);
        double t=46*unit/depth;
        var wash=new LinearGradientBrush(new GradientStopCollection{
            Stop(paper,1,0),Stop(Mix(paper,upper,.4),1,24*unit/depth),Stop(upper,.95,t),
            Stop(upper,.8,t+(1-t)*.24),Stop(upper,.44,t+(1-t)*.52),Stop(upper,.12,t+(1-t)*.80),Stop(upper,0,1)
        },new Point(),new Point(0,1));
        var fade=new LinearGradientBrush(new GradientStopCollection{
            Stop(bottom,.82,0),Stop(bottom,.6,.32),Stop(bottom,.2,.68),Stop(bottom,0,1)
        },new Point(0,1),new Point());
        d.DrawRectangle(fade,null,new Rect(bounds.X,bounds.Bottom-lower,bounds.Width,lower));
        if(pair){
            double strip=Math.Min(70*unit,bounds.Height*.19);
            var foot=new LinearGradientBrush(new GradientStopCollection{
                Stop(paper,1,0),Stop(paper,1,36.0/70),Stop(paper,0,1)
            },new Point(0,1),new Point());
            d.DrawRectangle(foot,null,new Rect(bounds.X,bounds.Bottom-strip,bounds.Width,strip));
        }else if(!side){
            // Match the protection beneath the workspace and status labels.
            double strip=Math.Min(148*unit,bounds.Height*.38);
            var foot=new LinearGradientBrush(new GradientStopCollection{
                Stop(paper,1,0),Stop(paper,1,37.0/148),Stop(paper,.88,52.0/148),
                Stop(paper,.43,80.0/148),Stop(paper,.09,116.0/148),Stop(paper,0,1)
            },new Point(0,1),new Point());
            d.DrawRectangle(foot,null,new Rect(bounds.X,bounds.Bottom-strip,bounds.Width,strip));
        }
        d.DrawRectangle(wash,null,new Rect(bounds.X,bounds.Top,bounds.Width,depth));
        d.Pop();
    }
    // Same daylight conversion as the CSS filter on the live orbit canvas.
    // Convert once and keep the dark raster intact for instant mode switches.
    BitmapSource Orbit(bool daylight){
        if(orbit==null){
            using(var stream=typeof(StudioPreview).Assembly.GetManifestResourceStream("dragon.orbit.png"))
                orbit=BitmapFrame.Create(stream,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
            orbit.Freeze();
        }
        if(!daylight)return orbit;
        if(dayOrbit==null){
            var bgra=new FormatConvertedBitmap(orbit,PixelFormats.Bgra32,null,0);
            int stride=bgra.PixelWidth*4;
            var data=new byte[stride*bgra.PixelHeight];
            bgra.CopyPixels(data,stride,0);
            for(int i=0;i<data.Length;i+=4){
                double k=255-2*(.213*data[i+2]+.715*data[i+1]+.072*data[i]);
                for(int j=0;j<3;j++)data[i+j]=Channel(k+data[i+j]);
            }
            dayOrbit=BitmapSource.Create(bgra.PixelWidth,bgra.PixelHeight,96,96,PixelFormats.Bgra32,null,data,stride);
            dayOrbit.Freeze();
        }
        return dayOrbit;
    }
    static readonly Geometry Folder=Geometry.Parse("M-8,-4.5 Q-8,-6.5 -6,-6.5 H-2 L1,-4 H6 Q8,-4 8,-2 V4.5 Q8,6.5 6,6.5 H-6 Q-8,6.5 -8,4.5 Z");
    void DrawFolder(DrawingContext d,double x,double y,Brush stroke,Brush fill=null){
        d.PushTransform(new TranslateTransform(x,y));
        d.DrawGeometry(fill,new Pen(stroke,1.65),Folder);
        d.Pop();
    }
    bool SharedStamp {
        get { return RailDecorated && SidePattern!="classic" && Value.SidebarMode=="shared" &&
            (SidePattern=="duet"||!ThemeFile.IsMovie(Value.Image)); }
    }
    // The shared sidebar's contrast veil is independent of ornament strength.
    // Keep both in the frozen foreground so dragging an image never redraws them.
    void SidebarStamp(DrawingContext d,Rect side){
        d.PushOpacity(.44);d.DrawRectangle(surface,null,side);d.Pop();
        double unit=Math.Max(.1,Math.Min(2,LayoutScale));
        if(side.Height/unit<680||side.Width<84)return;
        double h=Math.Min(220*unit,side.Height*.23);
        double factor=Math.Min(h/204,side.Width/280);
        d.PushTransform(new MatrixTransform(factor,0,0,factor,side.Right-factor*280,side.Bottom-44-factor*204));
        d.PushOpacity(.18);
        var mark=Tint(iris,1);
        var metal=Tint(pigments.Metal,1);
        var line=new Pen(mark,1.85);
        if(StudioMotifs.IsJourney(SidePattern)){
            var c=surface.Color;
            bool day=.213*c.R+.715*c.G+.072*c.B>140;
            var plate=StudioMotifs.Plate(SidePattern,Value.CrownHue,day);
            d.PushClip(new RectangleGeometry(new Rect(0,0,280,204)));
            d.PushOpacity(Finish);
            d.DrawRectangle(plate,null,new Rect(111,-38,198,324));
            d.Pop();
            if(SidePattern=="voyage"){
                d.DrawGeometry(null,line,Geometry.Parse("M-4 149Q36 137 77 145T161 147M18 166Q85 149 123 159 M54 118H79M71 111H114"));
                d.DrawGeometry(mark,null,Geometry.Parse("M45 96Q56 96 61 102Q66 94 80 93Q69 97 61 106Q54 98 45 96"));
            }else if(SidePattern=="radio"){
                d.DrawGeometry(null,line,Geometry.Parse("M0 124H24L30 114L35 134L41 101L48 148L56 114L61 127L65 124H91M29 155H88"));
                d.DrawLine(new Pen(mark,1.6){DashStyle=DashStyles.Dot},new Point(14,161),new Point(88,161));
            }else if(SidePattern=="luna"){
                d.DrawGeometry(null,line,Geometry.Parse("M-10 181Q117 170 224 57M15 160L57 131M35 167L63 149"));
                HeaderSpark(d,68,122,7,pigments.Metal,Finish);
                HeaderSpark(d,84,149,4,pigments.Metal,Finish);
            }else PostcardSidebar(d,mark,metal,line);
            d.Pop();
        }else if(SidePattern=="ripple"){
            foreach(var r in new[]{60,88})d.DrawEllipse(null,line,new Point(184,127),r,r*.17);
            d.DrawGeometry(mark,null,Geometry.Parse("M145 105L184 110L224 105L203 127H166ZM182 108L157 104L182 78ZM186 78V108L208 104Z"));
            d.DrawEllipse(null,line,new Point(75,172),45,8);
            StudioMotifs.Mark(d,"ripple",new Point(75,144),15,mark,metal);
        }else{
            string path=SidePattern=="sakura"?"M5 177Q197 165 285 39M146 148Q170 118 164 64M213 104L191 161":
                SidePattern=="leaf"?"M3 159Q155 218 228 94T292 32M0 143Q92 206 185 130 M110 90H163V126H110Z M110 90L136 111L163 90":
                "M-5 183L64 129L117 163L147 123L220 178L256 132L291 155 M2 197Q155 165 289 194 M156 102V61L201 35L248 61V102";
            d.DrawGeometry(null,line,Geometry.Parse(path));
            StudioMotifs.Mark(d,SidePattern,new Point(202,90),SidePattern=="crystal"?40:29,mark,metal,12);
            StudioMotifs.Mark(d,SidePattern,new Point(95,148),18,mark,metal,-14);
            StudioMotifs.Mark(d,SidePattern,new Point(162,66),11,metal,mark,24);
        }
        d.Pop();d.Pop();
    }
    void SidebarLayers(DrawingContext d,Rect side){
        double width=side.Width,start=side.Top+30;
        if(RailDecorated){
            if(SharedStamp)SidebarStamp(d,side);
            var veil=new LinearGradientBrush(new GradientStopCollection{
                Stop(surface.Color,.02,0),Stop(surface.Color,.36,.2),Stop(surface.Color,.36,.6),Stop(surface.Color,.03,1)
            },new Point(),new Point(1,0)){Opacity=Intensity};
            d.DrawRectangle(veil,null,side);
            d.DrawRectangle(Tint(iris,.29),null,new Rect(width-1,side.Top,1,side.Height));
            Silver(d,0,start+66,width,.57);
            d.DrawRoundedRectangle(Sheen(.1),null,new Rect(8,side.Bottom-44,width-16,36),8,8);
        }
    }
    void Sidebar(DrawingContext d,Rect side,Brush ink,Brush quiet,Brush accent,Brush selected){
        double width=side.Width;
        d.PushClip(new RectangleGeometry(side));
        bool rail=width<124;
        double icon=rail?width*.5:24;
        double start=side.Top+30;
        SidebarLayers(d,side);
        Label(d,"\uE70F",icon,start,17,ink,Glyph,true);
        Label(d,"\uE721",icon,start+38,17,ink,Glyph,true);
        if(!rail){
            Label(d,"新聊天",44,start,17,ink);
            Label(d,"搜索",44,start+38,17,ink);
        }
        if(!rail)Label(d,"项目",17,start+92,15,quiet);
        string[] titles=Conversation?new[]{"冬夜星图","观测手记","设计素材"}:new[]{"龙娘外观","星轨图鉴","角色设定"};
        for(int i=0;i<titles.Length;i++){
            double y=start+129+39*i;
            if(y>side.Bottom-65)break;
            if(i==0){
                var row=new Rect(9,y-18,width-18,36);
                d.DrawRoundedRectangle(selected,null,row,8,8);
                if(RailDecorated){
                    d.DrawRoundedRectangle(Sheen(.2),new Pen(Tint(iris,.28),1),row,8,8);
                    Insignia(d,13,y,4);
                    Silver(d,11,y-18,width-23,.7);
                }
                if(!RailDecorated||Intensity<1){
                    d.PushOpacity(RailDecorated?1-Intensity:1);
                    d.DrawRoundedRectangle(accent,null,new Rect(9,y-9,3,18),1.5,1.5);
                    d.Pop();
                }
            }
            DrawFolder(d,icon+3,y,ink,i==0?selected:null);
            if(!rail)Label(d,titles[i],44,y,17,ink,i==0?Bold:Normal);
        }
        Label(d,"\uE713",icon,side.Bottom-26,17,ink,Glyph,true);
        if(!rail)Label(d,"设置",44,side.Bottom-26,15,ink);
        d.Pop();
    }
    // Freeze the foreground separately so dragging, video updates and slider
    // ticks do not re-shape and measure the same UI text on every frame.
    DrawingGroup foreground;
    string lastColors,lastArtwork;
    double lastDpi;
    Rect lastSide,lastChat;
    SolidColorBrush surface;
    Pen edge;
    void PrepareForeground(Rect side,Rect chat){
        double dpi=VisualTreeHelper.GetDpi(this).PixelsPerDip;
        string colors=Palette.Get(Dark,"surface")+Palette.Get(Dark,"ink")+Palette.Get(Dark,"accent")
            +Palette.Get(Dark,"contrast")+"|"+LayoutScale+"|"+Conversation+Value.CrownHue+Value.WorkspaceStyle+ChatDecorated+
            RailDecorated+SharedStamp+Value.StyleMessages+Value.StyleComposer+SidePattern+"|"+InputPattern+"|"+MessagePattern+Value.PixelTrim+Typing+"|"+Value.DecorIntensity;
        colors+="|"+Value.BoostMuted+"|"+Value.CodeGuard;
        if(ColorSample||Conversation)colors+=Palette.Get(Dark,"skill")+Palette.Get(Dark,"diffAdded")+Palette.Get(Dark,"diffRemoved");
        if(foreground!=null&&lastSide==side&&lastChat==chat&&lastDpi==dpi&&lastColors==colors&&lastArtwork==Value.Image)return;
        lastArtwork=Value.Image;
        double w=chat.Right,h=chat.Bottom,lh=chat.Top,sw=side.Width;
        surface=new SolidColorBrush((Color)ColorConverter.ConvertFromString(Palette.Get(Dark,"surface")));
        Tones();
        var next=new DrawingGroup();
        using(var d=next.Open()){
            var ink=B(Palette.Get(Dark,"ink"));var quiet=ink.Clone();
            quiet.Opacity=Value.BoostMuted?.94:.68+Int32.Parse(Palette.Get(Dark,"contrast"))*.0025;
            var accent=B(Palette.Get(Dark,"accent"));var selection=accent.Clone();selection.Opacity=.2;
            var rule=ink.Clone();rule.Opacity=.16;
            edge=new Pen(rule,1.2);
            Label(d,"Codex",16,lh/2,17,ink,Latin);
            Label(d,"\uE921",w-98,lh/2,13,quiet,Glyph,true);
            Label(d,"\uE922",w-60,lh/2,13,quiet,Glyph,true);
            Label(d,"\uE8BB",w-22,lh/2,13,quiet,Glyph,true);
            d.DrawLine(edge,new Point(sw,lh),new Point(sw,h));
            d.DrawLine(edge,new Point(0,lh),new Point(w,lh));
            if(sw>=24)Sidebar(d,side,ink,quiet,accent,selection);
            d.PushClip(new RectangleGeometry(chat));
            double center=sw+chat.Width*.5;
            double column=Math.Min(chat.Width*.90,Math.Max(330,760*LayoutScale));
            double left=center-column*.5,right=center+column*.5;
            Label(d,Conversation?"终端配色":"新聊天",sw+19,lh+23,16,ink,Bold);
            Label(d,"\uE712",w-27,lh+23,19,quiet,Glyph,true);
            double composer=h-120;
            if(!Conversation&&!ColorSample)composer=Math.Min(composer,lh+chat.Height*.49);
            var input=new Rect(left,composer,right-left,96);
            if(ColorSample){
                double y=lh+48+Math.Max(0,(composer-lh-200)*.5);
                d.DrawRoundedRectangle(surface,edge,new Rect(left,y,right-left,139),14,14);
                Label(d,"工作区配色",left+17,y+24,18,ink,Bold);
                Label(d,"$  设计助手",left+17,y+56,16,B(Palette.Get(Dark,"skill")));
                Label(d,"+  新增代码",left+17,y+86,16,B(Palette.Get(Dark,"diffAdded")));
                Label(d,"−  删除代码",left+17,y+115,16,B(Palette.Get(Dark,"diffRemoved")));
            }else if(Conversation){
                MessageSample(d,chat,left,right,composer-9,ink,quiet);
            }else{
                Welcome(d,center,lh,column,composer-41,ink);
            }
            double corner=ChatDecorated&&Value.StyleComposer?InputRadius:19;
            d.DrawRoundedRectangle(surface,edge,input,corner,corner);
            if(ChatDecorated&&Value.StyleComposer)InputSkin(d,input);
            Label(d,Typing?"帮我检查这段代码。":"和 Codex 一起工作",left+18,composer+26,17,Typing?ink:quiet);
            if(Typing)d.DrawRectangle(accent,null,new Rect(left+174,composer+16,1.5,20));
            if(ChatDecorated&&Value.StyleComposer){
                d.DrawRoundedRectangle(Sheen(.14),new Pen(Tint(iris,.37),1),new Rect(left+10,composer+54,32,32),10,10);
                d.DrawRoundedRectangle(Sheen(.1),new Pen(Tint(iris,.22),1),new Rect(left+48,composer+54,114,32),10,10);
            }
            Label(d,"\uE710",left+26,composer+70,17,ink,Glyph,true);
            DrawFolder(d,left+60,composer+70,quiet);
            Label(d,"龙娘外观",left+76,composer+70,15.5,quiet);
            Label(d,"\uE70D",left+149,composer+70,12,quiet,Glyph,true);
            Label(d,"\uE720",right-73,composer+70,17,ink,Glyph,true);
            d.DrawEllipse(accent,null,new Point(right-29,composer+69),16,16);
            var button=((SolidColorBrush)accent).Color;
            var arrow=.213*button.R+.715*button.G+.072*button.B>156?Brushes.Black:Brushes.White;
            Label(d,"\uE74A",right-29,composer+69,16,arrow,Glyph,true);
            d.Pop();
        }
        next.Freeze();
        foreground=next;lastSide=side;lastChat=chat;lastDpi=dpi;lastColors=colors;
    }
    protected override void OnRender(DrawingContext d){
        var o=Value;if(o==null||Palette==null||ActualWidth<240||ActualHeight<200)return;
        double w=ActualWidth,h=ActualHeight;
        double sw=Math.Round(w*SideFraction),lh=36;
        var side=new Rect(0,lh,sw,h-lh);var chat=new Rect(sw,lh,w-sw,h-lh);var all=new Rect(0,lh,w,h-lh);
        PrepareForeground(side,chat);
        Color paper=surface.Color;
        var outer=new Rect(.6,.6,w-1.2,h-1.2);
        d.PushClip(new RectangleGeometry(outer,11,11));
        d.DrawRectangle(surface,null,new Rect(0,0,w,h));
        PaintBackdrop(d,side,chat,all,paper);
        if(o.TopLight==true&&!SystemParameters.HighContrast){
            if(o.Enabled&&o.Strength>0&&!o.NativeLaunch&&o.Light>0&&o.Crown!="classic")
                PaintHeader(d,chat,paper);
            var band=new Rect(w*.20,2,w*.638,lh-4);
            CrownArt.Paint(d,band,o.Crown,o.CrownHue,o.Light*.01,o.Glint?sheen:null,CrownArt.OnLight(paper));
        }
        d.DrawDrawing(foreground);
        d.Pop();
        d.DrawRoundedRectangle(null,edge,outer,11,11);
    }
    // Readability samples and the editor share every crop, blur and fade.
    // Keep text out of the sample, otherwise glyphs get counted as wallpaper.
    void PaintBackdrop(DrawingContext d,Rect side,Rect chat,Rect all,Color paper){
        var o=Value;
        double sw=side.Width,h=all.Bottom;
        viewport=artwork=Rect.Empty;
        if(!o.NativeLaunch&&!SystemParameters.HighContrast){
            bool shared=o.SidebarMode=="shared";
            Paint(d,o,chat,shared?all:chat,false,paper);
            if(sw>0&&(shared||o.SidebarMode=="independent"))Paint(d,shared?o:o.Sidebar,side,shared?all:side,true,paper);
            if(sw>0&&o.SidebarMode=="orbit"){
                d.PushOpacity(o.OrbitOpacity*.01);
                d.DrawImage(Orbit(.213*paper.R+.715*paper.G+.072*paper.B>140),side);
                d.Pop();
            }
            if(sw>0&&o.SidebarMode=="art"){
                var art=ImageFor(new Pic(),0);
                if(art!=null){
                    var image=art.Source;
                    double width=sw*o.ArtScale*.01,height=width*image.PixelHeight/image.PixelWidth;
                    double leftEdge=Math.Max(sw-width,Math.Min(0,sw*.62-width*.753));
                    var mask=new LinearGradientBrush(Colors.Transparent,Colors.Black,90);
                    mask.GradientStops.Add(new GradientStop(Colors.Black,.45));
                    d.PushClip(new RectangleGeometry(side));d.PushOpacity(o.ArtOpacity*.01);
                    d.PushOpacityMask(mask);
                    d.DrawImage(image,new Rect(leftEdge,h-height,width,height));
                    d.Pop();d.Pop();d.Pop();
                }
            }
        }
    }
}
