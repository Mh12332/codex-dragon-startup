using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Opt=ChatWallpaper.Options;

// A detached WPF scene. One RGB sample per background pixel, before drawing
// glyphs. Alpha is blended in sRGB, then linearized for relative luminance.
internal static class Readability
{
    internal const int Width=1040,Height=648,Rail=240;
    internal const double Scale=.8,Target=4.5;
    // Same geometry as StudioPreview.PrepareForeground/MessageSample at the
    // dimensions above. The unprotected code mat is deliberately transparent.
    static readonly Int32Rect[][] Regions={
        new[]{new Int32Rect(336,210,608,20)},
        new[]{new Int32Rect(349,346,582,20)},
        new[]{new Int32Rect(17,149,204,18),new Int32Rect(44,225,177,18),new Int32Rect(44,264,177,18)}
    };
    internal static Int32Rect TextBand {get{return Regions[0][0];}}
    static readonly double[] linear=ChannelTable();
    static double[] ChannelTable(){
        var result=new double[256];
        for(int n=0;n<256;n++){
            double channel=n/255.0;
            result[n]=channel<=.04045?channel/12.92:Math.Pow((channel+.055)/1.055,2.4);
        }
        return result;
    }
    static double Light(Color color){
        return .2126*linear[color.R]+.7152*linear[color.G]+.0722*linear[color.B];
    }
    internal static double Ratio(Color ink,Color paper){
        var a=Light(ink);var b=Light(paper);
        return (Math.Max(a,b)+.05)/(Math.Min(a,b)+.05);
    }
    static Color Blend(Color fg,Color bg,double opacity){
        return Color.FromRgb((byte)Math.Round(fg.R*opacity+bg.R*(1-opacity)),
            (byte)Math.Round(fg.G*opacity+bg.G*(1-opacity)),(byte)Math.Round(fg.B*opacity+bg.B*(1-opacity)));
    }
    internal sealed class Layer
    {
        internal BitmapSource Image;
        internal Color Paper,Ink;
        internal bool Chat,Side,Poster,MissingChat,MissingSide;
        internal string InvalidSource;
        internal Int32Rect Bounds;
        internal double Quiet;
    }
    internal sealed class Sample
    {
        internal Layer Layer;
        internal int Section,X,Y,Count,Low;
        internal double Minimum=Double.PositiveInfinity;
        internal readonly double[] Profile=new double[32];
        internal Color Foreground;
        internal double Opacity;
        internal bool Solid;
        internal bool Available {get{return Count>0;}}
        internal string Number{get{return Available?(Math.Floor(Minimum*100)/100).ToString("0.00",System.Globalization.CultureInfo.InvariantCulture)+" ∶ 1":"—";}}
        internal Brush BackgroundAt(Sample position){
            if(Solid||Layer.Image==null)return new SolidColorBrush(Layer.Paper);
            int width=Section==2?224:352,height=104;
            int x=Section==2?8:Math.Max(Rail,Math.Min(Width-width,position.X-width/2));
            int y=Math.Max(36,Math.Min(Height-height,position.Y-height/2));
            var piece=new CroppedBitmap(Layer.Image,new Int32Rect(x,y,width,height));
            piece.Freeze();
            return new ImageBrush(piece){Stretch=Stretch.UniformToFill};
        }
    }
    internal static Sample Measure(Layer layer,Opt value,int section){
        var s=new Sample{Section=section,Layer=layer,Foreground=layer.Ink,Opacity=1};
        if(layer.Image==null || (section==2?layer.MissingSide:layer.MissingChat))return s;
        if(section==2){
            if(value.BoostMuted&&value.NeedsSession)
                s.Foreground=Blend(layer.Ink,layer.Paper,.89); // renderer rail metadata
            else s.Opacity=layer.Quiet; // WPF estimate of native muted text
        }
        s.Solid=section==1 && layer.Chat && value.CodeGuard;
        var span=Regions[section][0];
        foreach(var area in Regions[section]){
            int stride=area.Width*4;
            var pixels=new byte[stride*area.Height];
            if(!s.Solid)layer.Image.CopyPixels(new Int32Rect(area.X-layer.Bounds.X,area.Y-layer.Bounds.Y,
                area.Width,area.Height),pixels,stride,0);
            for(int y=0;y<area.Height;y++)for(int x=0;x<area.Width;x++){
                int i=y*stride+x*4;
                var bg=s.Solid?layer.Paper:Color.FromRgb(pixels[i+2],pixels[i+1],pixels[i]);
                var fg=s.Opacity==1?s.Foreground:Blend(s.Foreground,bg,s.Opacity);
                var ratio=Ratio(fg,bg);
                if(ratio<s.Minimum){
                    s.Minimum=ratio;s.X=area.X+x;s.Y=area.Y+y;
                }
                if(ratio<Target)++s.Low;
                int column=(area.X+x-span.X)*s.Profile.Length/span.Width;
                if(s.Profile[column]==0||ratio<s.Profile[column])s.Profile[column]=ratio;
                ++s.Count;
            }
        }
        return s;
    }
}

sealed partial class StudioPreview
{
    // Use an independent, bounded preview cache. No live page, user text or
    // video decoder is needed, even for a motion theme.
    internal Readability.Layer ReadLayer(Opt value,ClientColors palette,bool dark,bool highContrast,bool textBandOnly=false){
        Value=value;Palette=palette;Dark=dark;Conversation=true;
        const int w=Readability.Width,h=Readability.Height,sw=Readability.Rail;
        LayoutScale=Readability.Scale;SideFraction=(double)sw/w;
        var result=new Readability.Layer{
            Ink=(Color)ColorConverter.ConvertFromString(palette.Get(dark,"ink")),
            Paper=(Color)ColorConverter.ConvertFromString(palette.Get(dark,"surface")),
            Quiet=.68+Int32.Parse(palette.Get(dark,"contrast"))*.0025,
            Chat=!value.NativeLaunch&&value.Enabled&&value.Strength>0
        };
        if(highContrast || palette.Error!=null)return result;
        // The bisection checks only one 608 x 20 line. Use the same scene and
        // integer coordinates without allocating a full-screen raster per step.
        var bounds=result.Bounds=textBandOnly?Readability.TextBand:new Int32Rect(0,0,w,h);
        result.Poster=result.Chat && ThemeFile.IsMovie(value.Image);
        result.Side=!value.NativeLaunch&&(value.SidebarMode=="orbit"||value.SidebarMode=="art"||
            value.SidebarMode=="shared"&&result.Chat||value.SidebarMode=="independent"&&
            value.Sidebar.Enabled&&value.Sidebar.Strength>0);
        if(result.Chat)result.MissingChat=!HasSource(value,result,"聊天壁纸");
        if(result.Side&&!textBandOnly){
            if(value.SidebarMode=="shared")result.MissingSide=result.MissingChat;
            else if(value.SidebarMode=="independent"){
                result.MissingSide=!HasSource(value.Sidebar,result,"侧栏壁纸");
                result.Poster|=ThemeFile.IsMovie(value.Sidebar.Image);
            }
            else if(value.SidebarMode=="art")result.MissingSide=!HasSource(new ChatWallpaper.PictureOptions(),result,"侧栏插画");
        }
        // The runtime clears both panes if either active payload is invalid.
        // Missing paths are different: the runtime uses its default artwork.
        if(result.InvalidSource!=null)return result;
        Measure(new Size(w,h));Arrange(new Rect(0,0,w,h));
        var all=new Rect(0,36,w,h-36);var side=new Rect(0,36,sw,h-36);
        var chat=new Rect(sw,36,w-sw,h-36);
        surface=new SolidColorBrush(result.Paper);Tones();
        var visual=new DrawingVisual();
        RenderOptions.SetBitmapScalingMode(visual,BitmapScalingMode.HighQuality);
        using(var d=visual.RenderOpen()){
            d.PushTransform(new TranslateTransform(-bounds.X,-bounds.Y));
            d.DrawRectangle(surface,null,new Rect(0,0,w,h));
            PaintBackdrop(d,textBandOnly?new Rect():side,chat,all,result.Paper);
            if(!textBandOnly){
                d.PushClip(new RectangleGeometry(side));SidebarLayers(d,side);d.Pop();
            }
            d.Pop();
        }
        var bitmap=new RenderTargetBitmap(bounds.Width,bounds.Height,96,96,PixelFormats.Pbgra32);
        bitmap.Render(visual);bitmap.Freeze();result.Image=bitmap;
        return result;
    }
    // WIC also accepts GIF/BMP/TIFF and certain truncated images that cannot
    // be sent to Codex. Validate once per source version, not on each probe.
    readonly System.Collections.Generic.HashSet<string> readingSources=
        new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
    bool HasSource(ChatWallpaper.PictureOptions picture,Readability.Layer layer,string label){
        string path=String.IsNullOrEmpty(picture.Image)?DragonContext.StillPath:picture.Image;
        if(!File.Exists(path))return false;
        try{
            var file=new FileInfo(path);
            string id=file.FullName+"|"+file.Length+"|"+file.LastWriteTimeUtc.Ticks;
            if(!readingSources.Contains(id)){
                ThemeFile.Validate(path);
                if(readingSources.Count>=8)readingSources.Clear();
                readingSources.Add(id);
            }
            if(ImageFor(picture,picture.Blur)!=null)return true;
        }catch(Exception){}
        layer.InvalidSource=label;
        return false;
    }
}
