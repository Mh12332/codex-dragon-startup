using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

sealed partial class DragonStudio
{
    void CheckStudioContrast(){
        if(Contrast)return;
        var backdrop=((SolidColorBrush)tint).Color;
        foreach(string property in new[]{"TrackOn","TrackOff","FocusRing"}){
            var color=((SolidColorBrush)Resources[property]).Color;
            if(CrownTrial.Ratio(color,backdrop)<3 ||
                (property!="FocusRing" && CrownTrial.Ratio(color,Colors.White)<3))
                throw new Exception("Control contrast "+property+" on "+backdrop);
        }
    }
    internal void CrownControlTest(){
        Action layout=()=>{
            var root=(FrameworkElement)Content;
            var size=new Size(1165,712);
            root.Measure(size);root.Arrange(new Rect(size));root.UpdateLayout();
        };
        Build(3);layout();
        CheckStudioContrast();
        CrownTrial.CheckFocus(detailScale,"Ring","Inset");
        if(!Contrast){
            CrownTrial.CheckFocus(CrownTrial.First<Slider>(settings),"Focus");
            CrownTrial.CheckFocus(CrownTrial.First<CheckBox>(settings),"Focus");
        }
        ChooseMode("light");Build(3);layout();
        CheckStudioContrast();
        if(!Contrast&&!crownSample.LightSurface)throw new Exception("Light detail not linked");
        ToggleCompare();layout();
        if(!Contrast&&crownSample.LightSurface)throw new Exception("Detail ignored dark comparison");
        ToggleCompare();layout();
        if(!Contrast&&!crownSample.LightSurface)throw new Exception("Detail ignored light draft");
        if(colors.Mode!="light"||!colors.ModeDirty)throw new Exception("Comparing changed the draft");
    }
}

static class CrownTrial
{
    internal static double Ratio(Color first,Color second){
        Func<Color,double> value=c=>.05+.2126*c.ScR+.7152*c.ScG+.0722*c.ScB;
        double a=value(first),b=value(second);
        return Math.Max(a,b)/Math.Min(a,b);
    }
    static void CheckContrast(){
        var light=Color.FromRgb(231,235,255);
        var dark=Color.FromRgb(51,57,84);
        foreach(bool day in new[]{false,true}){
            var paper=day?light:dark;
            if(CrownArt.OnLight(paper)!=day)throw new Exception("Surface polarity");
            foreach(string hue in CrownArt.Hues){
                var p=CrownArt.Palette(hue);
                foreach(var ink in new[]{p.Accent(day),p.Foil(day),p.Sun(day)})
                    if(Ratio(ink,paper)<3)throw new Exception("Low-contrast motif "+hue+" on "+paper);
                var accent=DragonBrand.Accent(hue,!day);
                if(Ratio(Color.FromRgb(accent.R,accent.G,accent.B),paper)<4.5)throw new Exception("Tray label "+hue);
                foreach(string key in StudioMotifs.Keys){
                    var plate=(DrawingBrush)StudioMotifs.Plate(key,hue,day);
                    if(!plate.IsFrozen||plate!=StudioMotifs.Plate(key,hue,day)||
                       plate==StudioMotifs.Plate(key,hue,!day)||plate.Drawing.Bounds.IsEmpty)
                        throw new Exception("Missing motif plate "+key+" "+hue);
                }
            }
        }
        for(int i=0;i<256;i++){
            byte b=(byte)i;
            var paper=Color.FromRgb(b,b,b);
            foreach(var ink in new[]{Brushes.AliceBlue,Brushes.DarkSlateBlue,new SolidColorBrush(paper)})
                if(Ratio(paper,CrownArt.LabelInk(paper,ink).Color)<4.5)throw new Exception("Unreadable title label "+i);
        }
    }
    // Visual regression at actual preset opacity, including the two quiet
    // modes. Test the full and compact decorations separately, before text.
    static void PresetSheet(){
        const int wide=408,small=128,h=32,pad=120,side=wide+small;
        var keys=DragonStudio.AutomaticKeys;
        var size=new Size(pad+side*2,h*keys.Count);
        var visual=new DrawingVisual();
        var surfaces=new Color[keys.Count,2];
        var face=new Typeface("Microsoft YaHei UI");
        using(var d=visual.RenderOpen()){
            d.DrawRectangle(Brushes.WhiteSmoke,null,new Rect(size));
            for(int i=0;i<keys.Count;i++){
                var p=new ChatWallpaper.Options();
                DragonStudio.ApplyPreset(p,keys[i],"off");
                var name=new FormattedText(DragonStudio.BuiltInName(keys[i]),System.Globalization.CultureInfo.CurrentUICulture,
                    FlowDirection.LeftToRight,face,12,Brushes.DarkSlateBlue,1);
                d.DrawText(name,new Point(10,h*i+(h-name.Height)/2));
                for(int j=0;j<2;j++){
                    int left=pad+j*side;
                    var scheme=ThemeTones.ByKey(keys[i]).Pick(j==0);
                    var paper=surfaces[i,j]=(Color)ColorConverter.ConvertFromString(scheme.surface);
                    if(CrownArt.OnLight(paper)!=(j==1))throw new Exception("Unexpected surface "+keys[i]);
                    d.DrawRectangle(new SolidColorBrush(paper),null,new Rect(left,i*h,side,h));
                    d.PushOpacity(p.Light*.01);
                    foreach(int width in new[]{wide,small}){
                        d.DrawRectangle(CrownArt.Layer(p.Crown,p.CrownHue,width,h,j==1),null,new Rect(left,i*h,width,h));
                        left+=width;
                    }
                    d.Pop();
                }
            }
        }
        var image=new RenderTargetBitmap((int)size.Width,(int)size.Height,96,96,PixelFormats.Pbgra32);
        image.Render(visual);
        var pixels=new byte[wide*h*4];
        for(int i=0;i<keys.Count;i++)for(int j=0;j<2;j++){
            var c=surfaces[i,j];
            int left=pad+j*side;
            foreach(int width in new[]{wide,small}){
                image.CopyPixels(new Int32Rect(left,i*h,width,h),pixels,width*4,0);
                int visible=0;
                for(int k=0;k<width*h*4;k+=4){
                    if(Math.Abs(c.B-pixels[k])+Math.Abs(c.G-pixels[k+1])+Math.Abs(c.R-pixels[k+2])>90)visible++;
                }
                if(visible<12)throw new Exception("Missing crown "+keys[i]+" "+j+" "+width+"px ("+visible+")");
                left+=width;
            }
        }
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(image));
        using(var output=File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"title-all-presets.png")))png.Save(output);
        Console.WriteLine("PASS "+(keys.Count*4)+" visible preset captions and "+(StudioMotifs.Keys.Length*CrownArt.Hues.Length*2)+" motif plates");
    }
    internal static T First<T>(DependencyObject root) where T:Control{
        if(root is T)return (T)root;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){
            var child=First<T>(VisualTreeHelper.GetChild(root,i));
            if(child!=null)return child;
        }
        return null;
    }
    internal static void CheckFocus(Control control,params string[] names){
        if(control==null||!control.Focusable||control.Template==null)throw new Exception("Missing focusable control");
        foreach(string name in names){
            var outline=control.Template.FindName(name,control) as Border;
            if(outline==null||outline.IsHitTestVisible||outline.ActualWidth<=0)
                throw new Exception("Missing noninteractive focus outline "+name);
        }
    }
    static void CheckControls(){
        string folder=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,Guid.NewGuid().ToString("N"));
        var store=new ChatWallpaper(folder,DragonContext.StillPath);
        var colors=new ClientColors(Path.Combine(folder,"example.toml"));
        var theme=new ChatWallpaper.Options{DarkStudio=true,AppearanceVersion=2};
        DragonStudio.ApplyPreset(theme,"lunasol","off");
        var studio=new DragonStudio(store,theme,()=>"配色测试",(h,v)=>{},colors,true);
        try{studio.CrownControlTest();}finally{studio.Close();}
        Console.WriteLine("PASS linked crown detail, read-only colour comparisons and keyboard focus templates");
    }
    static void Render(int width,int height,double scale,string name){
        var visual=new DrawingVisual();
        string[] variants={"aurora","lunar","line","classic","aurora","lunar","line","aurora","syzygy","syzygy"};
        string[] hues={"dawn","violet","glacier","dawn","rose","glacier","dawn","violet","duet","frost"};
        using(var d=visual.RenderOpen()){
            for(int i=0;i<variants.Length;i++){
                for(int j=0;j<2;j++){
                    var brush=CrownArt.Layer(variants[i],hues[i],width,height,j==1);
                    if(!brush.IsFrozen)throw new Exception("Unfrozen layer");
                    int top=(2*i+j)*height;
                    d.DrawRectangle(j==0?new SolidColorBrush(Color.FromRgb(21,20,34)):Brushes.White,null,new Rect(0,top,width,height));
                    d.PushOpacity(.74);
                    d.DrawRectangle(brush,null,new Rect(0,top,width,height));d.Pop();
                }
            }
        }
        var image=new RenderTargetBitmap((int)(width*scale),(int)(height*2*variants.Length*scale),96*scale,96*scale,PixelFormats.Pbgra32);
        image.Render(visual);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(image));
        using(var file=File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"title-"+name+".png")))png.Save(file);
    }
    static void Showcase(){
        const int w=910,h=96,gap=10;
        string[] names={"星翼  ·  晨金","月相  ·  冰川","星弦  ·  蔷薇","经典","日月同辉  ·  日月双色"};
        string[] tones={"dawn","glacier","rose","dawn","duet"};
        if(names.Length!=CrownArt.Styles.Length)throw new Exception("Missing comparison style");
        var rows=new System.Windows.Controls.StackPanel();
        var dark=new SolidColorBrush(Color.FromRgb(22,21,37));
        var light=new SolidColorBrush(Color.FromRgb(243,242,250));
        for(int i=0;i<names.Length;i++){
            var row=new CrownStrip(CrownArt.Styles[i],tones[i],names[i],i==2?light:dark,i==2?dark:light,.83,false);
            if(i>0)row.Margin=new Thickness(0,gap,0,0);
            rows.Children.Add(row);
        }
        var size=new Size(w,(h+gap)*names.Length-gap);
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
    static void CheckDuet(){
        if(CrownArt.Style("syzygy")!="syzygy" || CrownArt.Hue("duet")!="duet" ||
           StudioMotifs.Valid("duet")!="duet" || StudioMotifs.Override("duet")!="duet" ||
           StudioMotifs.Valid("luna")!="luna" || StudioMotifs.Keys.Length!=StudioMotifs.Names.Length)
            throw new Exception("Missing day/night pairing or existing planet motif");
        foreach(var day in new[]{true,false}){
            foreach(string hue in CrownArt.Hues){
                var accent=DragonBrand.Accent(hue,!day);
                if(accent.A!=255)throw new Exception("Missing taskbar accent "+hue);
                var chart=StudioMotifs.Plate("duet",hue,day);
                if(!chart.IsFrozen||chart!=StudioMotifs.Plate("duet",hue,day))
                    throw new Exception("Duet plate cache "+hue);
            }
            foreach(double width in new[]{88.0,419,420,860,1840}){
                var title=StudioPreview.HeaderArt(width,"syzygy","duet",day);
                if(!title.IsFrozen||title.Bounds.IsEmpty||title.Bounds.Left<-.5||title.Bounds.Right>width+.5)
                    throw new Exception("Clipped duet header at "+width);
                if(width<420 && title.Bounds.Height>2)throw new Exception("Compact duet title");
            }
        }
        var group=new DrawingGroup();
        using(var d=group.Open()){
            foreach(string key in StudioMotifs.Keys)
                StudioMotifs.Mark(d,key,new Point(),10,Brushes.Black,Brushes.Gold);
        }
        group.Freeze();
        if(group.Bounds.IsEmpty)throw new Exception("Missing motif vector");
    }
    [STAThread]static void Main(){
        CheckContrast();
        PresetSheet();
        CheckControls();
        CheckDuet();
        Render(1213,33,1.5,"wide");
        Render(430,32,1.5,"medium");
        Render(134,30,1,"compact");
        Render(860,32,1,"normal");
        Showcase();
        Console.WriteLine("PASS day/night header, tray colors, motif and plate caches, four title widths and full caption comparison");
    }
}
