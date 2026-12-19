using System;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Effects;
using Pic=ChatWallpaper.PictureOptions;

sealed class StudioPreview:FrameworkElement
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
    double dx,dy;
    BitmapSource orbit;
    readonly Brush top=ChromeDecoration.TopLight();
    readonly string[] keys=new string[2];
    readonly BitmapSource[] images=new BitmapSource[2];
    readonly string[] paths=new string[2];
    readonly BitmapSource[] originals=new BitmapSource[2];
    readonly System.Windows.Threading.DispatcherTimer wheel=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(420)};
    public StudioPreview(){
        Cursor=Cursors.Hand;
        MouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e){
            start=e.GetPosition(this);x=Target.CropX;y=Target.CropY;CaptureMouse();
        };
        MouseMove+=delegate(object sender,MouseEventArgs e){
            if(!IsMouseCaptured)return;
            var v=e.GetPosition(this)-start;
            if(dx>1)Target.CropX=Math.Max(0,Math.Min(100,x-(int)(v.X*100/Math.Max(1,dx))));
            if(dy>1)Target.CropY=Math.Max(0,Math.Min(100,y-(int)(v.Y*100/Math.Max(1,dy))));InvalidateVisual();
        };
        MouseLeftButtonUp+=delegate{if(IsMouseCaptured){ReleaseMouseCapture();Changed();}};
        wheel.Tick+=delegate{wheel.Stop();Changed();};
        MouseWheel+=delegate(object sender,MouseWheelEventArgs e){
            Target.Zoom=Math.Max(100,Math.Min(250,Target.Zoom+Math.Sign(e.Delta)*5));
            InvalidateVisual();wheel.Stop();wheel.Start();e.Handled=true;
        };
        Unloaded+=delegate{wheel.Stop();};
    }
    static Brush B(string s){return (Brush)new BrushConverter().ConvertFromString(s);}
    void Label(DrawingContext d,string text,double x,double y,double size,Brush b){
        d.DrawText(new FormattedText(text,CultureInfo.CurrentUICulture,FlowDirection.LeftToRight,new Typeface("Microsoft YaHei UI"),size,b,1),new Point(x,y));
    }
    BitmapSource ImageFor(Pic p,int i){
        try{
            var fileInfo = String.IsNullOrEmpty(p.Image) ? null : new FileInfo(p.Image);
            if (fileInfo == null || !fileInfo.Exists) fileInfo = new FileInfo(DragonContext.StillPath);
            string source = fileInfo.FullName + "#" + fileInfo.LastWriteTimeUtc.Ticks;
            var key=source+"#"+p.Blur;
            if(keys[i]==key)return images[i];
            // Keep only the two current preview sources. Dragging the blur
            // slider or switching tabs should not decode a large PNG again.
            if (paths[i] != source)
            {
                using (var file = ThemeFile.PreviewStream(fileInfo.FullName))
                {
                    var decoder = BitmapDecoder.Create(file, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
                    var frame = decoder.Frames[0];
                    int width = frame.PixelWidth, height = frame.PixelHeight;
                    file.Position = 0;
                    var decoded = new BitmapImage();
                    decoded.BeginInit();
                    decoded.CacheOption = BitmapCacheOption.OnLoad;
                    if (height > width * 2L) decoded.DecodePixelHeight = Math.Min(1480, height);
                    else decoded.DecodePixelWidth = Math.Min(740, width);
                    decoded.StreamSource = file;
                    decoded.EndInit();
                    decoded.Freeze();
                    originals[i] = decoded;
                    paths[i] = source;
                }
            }
            var img = originals[i];
            BitmapSource finished=img;
            if(p.Blur>0 && img.PixelHeight<3000){
                var v=new DrawingVisual{Effect=new BlurEffect{Radius=p.Blur*.74}};
                using(var d=v.RenderOpen())d.DrawImage(img,new Rect(-12,-12,img.PixelWidth+24,img.PixelHeight+24));
                var bmp=new RenderTargetBitmap(img.PixelWidth,img.PixelHeight,96,96,PixelFormats.Pbgra32);
                bmp.Render(v);bmp.Freeze();finished=bmp;
            }
            images[i]=finished;keys[i]=key;return finished;
        }catch(Exception){return null;}
    }
    void Paint(DrawingContext d,Pic p,Rect region,Rect bounds,bool side){
        if(!p.Enabled)return;
        var img=ImageFor(p,p==Value?0:1);
        if(img==null)return;
        double a=bounds.Width/img.PixelWidth,b=bounds.Height/img.PixelHeight;
        double scale=(p.Contain && Value.SidebarMode!="shared"?Math.Min(a,b):Math.Max(a,b))*p.Zoom/100;
        double w=img.PixelWidth*scale,h=img.PixelHeight*scale;
        if(p==Target){dx=w-bounds.Width;dy=h-bounds.Height;}
        var dest=new Rect(bounds.X+(bounds.Width-w)*(w>bounds.Width?p.CropX*.01:.5),bounds.Y+(bounds.Height-h)*(h>bounds.Height?p.CropY*.01:.5),w,h);
        d.PushClip(new RectangleGeometry(region));
        d.PushOpacity(p.Strength*.01*(side?1-Value.Frost*.0036:1));
        d.DrawImage(img,dest);d.Pop();d.Pop();
    }
    protected override void OnRender(DrawingContext d){
        var o=Value;if(o==null||ActualWidth<10||ActualHeight<10)return;
        double w=ActualWidth,h=ActualHeight;
        Color paper=(Color)ColorConverter.ConvertFromString(Palette.Get(Dark,"surface"));
        var surface=new SolidColorBrush(paper);
        var ink=B(Palette.Get(Dark,"ink"));var quiet=ink.Clone();
        quiet.Opacity=.55+Int32.Parse(Palette.Get(Dark,"contrast"))*.004;
        var accent=B(Palette.Get(Dark,"accent"));var selection=accent.Clone();selection.Opacity=.19;
        double sw=w*SideFraction,lh=34;
        var side=new Rect(0,lh,sw,h-lh);var chat=new Rect(sw,lh,w-sw,h-lh);var all=new Rect(0,lh,w,h-lh);
        d.PushClip(new RectangleGeometry(new Rect(0,0,w,h),9,9));
        d.DrawRectangle(surface,null,new Rect(0,0,w,h));
        dx=dy=0;
        if(!o.NativeLaunch){
            bool shared=o.SidebarMode=="shared";
            Paint(d,o,chat,shared?all:chat,false);
            if(shared||o.SidebarMode=="independent")Paint(d,shared?o:o.Sidebar,side,shared?all:side,true);
            if(o.Enabled){
                Color clear=paper;clear.A=0;Color protect=paper;protect.A=(byte)(o.Reading*2.55);
                double span=o.ReadWidth*.005;
                var veil=new LinearGradientBrush(new GradientStopCollection{new GradientStop(clear,0),new GradientStop(protect,.5-span),new GradientStop(protect,.5+span),new GradientStop(clear,1)},new Point(),new Point(1,0));
                d.DrawRectangle(veil,null,chat);
                var depth=46*LayoutScale+Math.Min(160*LayoutScale,Math.Max(78*LayoutScale,chat.Height*.125))*o.Edge*.01;
                var fade=new LinearGradientBrush(paper,clear,90);
                fade.GradientStops.Add(new GradientStop(paper,46*LayoutScale/depth));
                if(o.FadeMode=="custom" && System.Text.RegularExpressions.Regex.IsMatch(o.FadeColor??"","^#[a-fA-F0-9]{6}$")){
                    var tint=(Color)ColorConverter.ConvertFromString(o.FadeColor);
                    tint.A=70;fade.GradientStops.Add(new GradientStop(tint,.48));
                }
                d.DrawRectangle(fade,null,new Rect(sw,lh,w-sw,depth));
            }
        }
        if(!o.NativeLaunch && o.SidebarMode=="orbit"){
            if(orbit==null){
                using(var stream=typeof(StudioPreview).Assembly.GetManifestResourceStream("dragon.orbit.png"))
                    orbit=BitmapFrame.Create(stream,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
            }
            d.PushOpacity(o.OrbitOpacity*.01);
            d.DrawImage(orbit,side);
            d.Pop();
        }
        if(!o.NativeLaunch && o.SidebarMode=="art"){
            var image=ImageFor(new Pic{Blur=0},1);
            if(image!=null){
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
        if(o.TopLight==true){d.PushOpacity(o.Light*.01);d.DrawRectangle(top,null,new Rect(w*.29,6,w*.56,21));d.Pop();}
        Label(d,"Codex",12,7,13,ink);Label(d,"−    □    ×",w-67,9,10,quiet);
        d.DrawLine(new Pen(B("#24767598"),1),new Point(sw,lh),new Point(sw,h));
        d.PushClip(new RectangleGeometry(side));
        Label(d,"＋  新聊天",10,55,12,ink);Label(d,"项目",12,107,11,quiet);
        d.DrawRoundedRectangle(selection,null,new Rect(5,136,sw-10,32),6,6);
        Label(d,"龙娘外观",12,143,12,ink);Label(d,"摄影诗",12,185,12,quiet);Label(d,"角色设定",12,220,12,quiet);
        d.Pop();
        d.PushClip(new RectangleGeometry(chat));
        double left=sw+chat.Width*.11;
        Label(d,"工作区",sw+12,46,12,ink);
        if(ColorSample){
            double y=h*.27;
            d.DrawRoundedRectangle(surface,null,new Rect(left-10,y-10,chat.Width*.78,134),9,9);
            Label(d,"工作区配色",left+8,y,18,ink);
            Label(d,"$  设计助手",left+8,y+33,15,B(Palette.Get(Dark,"skill")));
            Label(d,"+  新增代码",left+8,y+63,15,B(Palette.Get(Dark,"diffAdded")));
            Label(d,"−  删除代码",left+8,y+91,15,B(Palette.Get(Dark,"diffRemoved")));
        }else{
            Label(d,"今天想做点什么？",left,h*.33,Math.Min(21,chat.Width*.074),ink);
            Label(d,"从一个想法开始。",left,h*.33+40,13,quiet);
        }
        d.DrawRoundedRectangle(surface,new Pen(B("#387775A9"),1),new Rect(left,h-96,chat.Width*.78,76),14,14);
        Label(d,"和 Codex 一起工作",left+12,h-85,12,quiet);
        Label(d,"＋",left+11,h-53,17,quiet);
        d.DrawEllipse(accent,null,new Point(w-chat.Width*.11-22,h-41),11,11);
        Label(d,"↑",w-chat.Width*.11-27,h-51,12,Brushes.White);
        d.Pop();d.Pop();
    }
}
