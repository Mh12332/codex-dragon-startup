using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Opt=ChatWallpaper.Options;
using Review=DragonStudio.ReadingReview;

sealed partial class DragonStudio {
    internal void CommitReadingTest(){Commit();}
    internal Opt ReadingTestDraft {get{return o;}}
}

// Test the same offscreen WPF compositor as the editor. No real Codex profile,
// trigger, player, connected page, desktop capture or network is required.
static class ReadabilityTests
{
    static int checks;
    static string folder;
    static void Check(bool value,string message){if(!value)throw new Exception(message);++checks;}
    static IEnumerable<T> Find<T>(DependencyObject element) where T:DependencyObject{
        if(element is T)yield return (T)element;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(element);i++)
            foreach(var item in Find<T>(VisualTreeHelper.GetChild(element,i)))yield return item;
    }
    static void Layout(Window sheet,string shot=null,int width=936,int height=654){
        var root=(FrameworkElement)sheet.Content;
        var size=new Size(width,height);
        for(int i=0;i<2;i++){root.Measure(size);root.Arrange(new Rect(size));root.UpdateLayout();}
        foreach(var button in Find<Button>(root).Where(b=>b.Visibility==Visibility.Visible)){
            Check(button.ActualWidth>0 && button.ActualWidth<=width,"button width "+button.Content);
            var origin=button.TranslatePoint(new Point(),root);
            Check(origin.X>=-1 && origin.X+button.ActualWidth<=width+1,"horizontal clipping "+button.Content);
        }
        if(shot==null)return;
        var surface=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
        surface.Render(root);
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(surface));
        using(var file=File.Create(Path.Combine(folder,shot+".png")))png.Save(file);
    }
    static Button ButtonFor(Window sheet,string name){
        return Find<Button>((FrameworkElement)sheet.Content).FirstOrDefault(b=>b.Visibility==Visibility.Visible&&
            (name.Equals(b.Content)||AutomationProperties.GetName(b)==name||AutomationProperties.GetName(b).StartsWith(name+"  ")));
    }
    static void Click(Window sheet,string name){
        var control=ButtonFor(sheet,name);
        Check(control!=null&&control.IsEnabled,"missing "+name);
        control.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Layout(sheet);
    }
    static ClientColors ColorsFor(bool night){
        string file=Path.Combine(folder,night?"example-night.toml":"example-day.toml");
        File.WriteAllText(file,"[desktop]\nappearanceTheme='"+(night?"dark":"light")+"'\n"+
            "[desktop.appearanceLightChromeTheme]\nsurface='#fff8ea'\nink='#251b40'\n"+
            "[desktop.appearanceDarkChromeTheme]\nsurface='#19142d'\nink='#fff5df'\n");
        return new ClientColors(file);
    }
    static Opt Look(string key){
        var value=new Opt{IntroMode="off",AudioMode="mute",AppearanceVersion=2,Energy="quality"};
        DragonStudio.ApplyPreset(value,key,"off");
        return value;
    }
    static void CompareBand(Opt value,ClientColors colors,bool dark){
        var view=new StudioPreview();
        var full=Readability.Measure(view.ReadLayer(value,colors,dark,false),value,0);
        var band=Readability.Measure(view.ReadLayer(value,colors,dark,false,true),value,0);
        Check(full.Available && band.Available && band.Layer.Image.PixelHeight==20,"text probe height");
        Check(Math.Abs(full.Minimum-band.Minimum)<.02 && full.Count==band.Count,"band/full parity "+full.Number+" vs "+band.Number);
    }
    static void Measure(){
        var palette=ColorsFor(false);
        Check(Math.Abs(Readability.Ratio(Colors.Black,Colors.White)-21)<.00001,"white on black");
        Check(Readability.Ratio(Colors.Red,Colors.Red)==1,"identical colors");
        var value=Look("lunasol");
        value.Reading=14;value.ReadWidth=45;value.Strength=88;
        var night=value.Copy();night.Strength=38;night.Reading=76;
        value.LocalProfiles=DayNight.Write(null,"lunasol",null,night);
        string start=value.LocalProfiles;
        var rc=new Review(value,palette,"lunasol",false,false,false);rc.Select(0);
        Check(rc.Current.Layer.Poster&&!rc.Current.Layer.MissingChat&&rc.Current.Layer.Image!=null,"actual embedded movie poster");
        Check(rc.Current.Minimum<4.5 && rc.Current.Low>0 && rc.Current.Count==12160,"low body sample counted");
        Check(rc.Current.Profile.Max()>rc.Current.Profile.Min(),"actual cropped artwork");
        Check(rc.CanApply&&rc.Proposed.Minimum>rc.Current.Minimum,"body proposal");
        CompareBand(value,palette,false);
        Console.WriteLine("Luna/Sol body {0} to {1}, {2}/{3} below guide",rc.Current.Number,rc.Proposed.Number,rc.Current.Low,rc.Current.Count);
        rc.Apply();
        Check(rc.Changed && rc.CanUndo && rc.Effective.Reading>value.Reading && !rc.CanApply,"body correction");
        Check(rc.Previous!=null&&rc.Previous.Low>0 && rc.Current.Low==0,"staged comparison retained");
        Check(rc.Effective.Reading<=65 && rc.Effective.ReadWidth==value.ReadWidth,"avoid washing out the illustration");
        Check(value.LocalProfiles==start&&!palette.Dirty&&palette.Mode=="light","preview isolation");
        rc.SetMode(true);
        Check(rc.Previous==null && rc.Effective.Reading==76&&rc.Effective.Strength==38&&!palette.Dirty,"opposite profile retained");
        rc.Undo();
        Check(!rc.CanUndo && !rc.Changed && rc.Draft.LocalProfiles==start&&!rc.Dark,"exactly one undo");
        rc.Select(1);
        Check(rc.Current.Count==11640&&rc.CanApply&&rc.Proposed.Solid,"code candidate");
        var guarded=rc.Proposed.Minimum;rc.Apply();
        Check(rc.Draft.CodeGuard && !rc.Draft.BoostMuted && rc.Current.Minimum==guarded && !value.CodeGuard,"only code changed");
        rc.Select(2);
        Check(rc.Current.Count>9000&&rc.CanApply,"sidebar candidate");
        rc.Apply();rc.Undo();
        Check(rc.Draft.CodeGuard && !rc.Draft.BoostMuted,"undo leaves prior accepted suggestion");
        var result=value.Copy();result.TaskOverview=true;rc.Keep(result);
        Check(result.CodeGuard && result.TaskOverview && !value.CodeGuard,"keep only owned fields");
        value.LongRead=true;value.Reading=10;value.ReadWidth=35;value.SidebarMode="off";
        rc=new Review(value,palette,"lunasol",false,false,false);
        Check(rc.Effective.Reading==90 && rc.Effective.ReadWidth==72 && value.Reading==10,"long read floors");
        rc.Select(2);Check(!rc.Current.Layer.Side&&rc.Current.Available,"native sidebar uses pure preview background");
        value.Enabled=false;
        rc=new Review(value,palette,null,false,false,false);
        for(int i=0;i<3;i++){rc.Select(i);Check(!rc.CanApply&&rc.Current.Available,"native only");}
        Check(rc.Regions[0].Minimum==Readability.Ratio(rc.Current.Layer.Ink,rc.Current.Layer.Paper),"plain color reference");
        value.Enabled=true;value.SidebarMode="independent";value.Sidebar.Image=Path.Combine(folder,"missing.jpg");
        rc=new Review(value,palette,"lunasol",false,false,false);rc.Select(2);
        Check(!rc.CanApply&&!rc.Current.Available && rc.Regions[0].Available,"missing independent image never scored");
        value=Look("astra");
        rc=new Review(value,palette,"astra",true,true,false);
        Check(rc.ReadOnly && rc.Regions[2].Available && rc.Regions[2].Layer.Side,"orbit read-only");
        rc.Apply();Check(!rc.Changed,"read-only cannot stage edits");
        value=Look("pixel");
        rc=new Review(value,palette,"pixel",false,false,true);
        Check(rc.Unavailable && rc.ReadOnly && rc.Regions.All(r=>!r.Available),"system contrast bypass");
        rc=new Review(value,palette,"pixel",false,false,false);
        Check(!rc.Current.Layer.Poster && rc.Regions.All(r=>r.Available),"PNG sampling");
        value.PortraitFrame=true;value.Blur=1;
        CompareBand(value,palette,true);
        value=Look("lunasol");value.Strength=87;value.Reading=19;
        value.LocalProfiles="{bad";
        rc=new Review(value,palette,"lunasol",false,false,false);rc.Select(0);
        Check(!rc.CanApply && rc.Proposed==null && !rc.Changed,"malformed local profile cannot be overwritten");
        value.LibraryId=new string('c',32);
        value.LocalProfiles=DayNight.Write(null,"#"+value.LibraryId,night,null);
        rc=new Review(value,palette,null,false,false,false);rc.Select(0);
        Check(rc.Effective.Reading==value.Reading&&rc.CanApply,"unsaved custom image ignores stale library reference");
        rc.Apply();
        Check(rc.Draft.LocalProfiles==value.LocalProfiles && rc.Draft.Reading>value.Reading,"custom image only edits shared base");
        rc.SetMode(true);Check(rc.Effective.Reading==rc.Draft.Reading,"base adjustment in both modes");
        value=Look("pixel");value.SidebarMode="independent";value.Sidebar.Image=value.Image;
        value.Sidebar.Enabled=true;value.Sidebar.Strength=70;value.Enabled=false;
        rc=new Review(value,palette,null,false,false,false);rc.Select(2);
        Check(!rc.Current.Layer.Chat && rc.Current.Layer.Side && rc.Current.Available,"standalone sidebar sample");
        value.NativeLaunch=true;value.Enabled=true;
        rc=new Review(value,palette,null,false,false,false);
        for(int i=0;i<3;i++){rc.Select(i);Check(!rc.CanApply && rc.Current.Available && !rc.Current.Layer.Side,"native launch");}
        palette.Set(false,"ink",palette.Get(false,"surface"));
        rc=new Review(value,palette,null,false,false,false);
        Check(rc.Current.Minimum==1&&!rc.CanApply,"low contrast palette is not scored as safe");
    }
    static string WritePicture(string root,bool disguised){
        string path=Path.Combine(root,disguised?"bad.png":"astra-pixel.png");
        var image=BitmapSource.Create(240,150,96,96,PixelFormats.Bgr32,null,new byte[240*150*4],240*4);
        BitmapEncoder encoder=disguised?(BitmapEncoder)new BmpBitmapEncoder():new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        using(var file=File.Create(path))encoder.Save(file);
        return path;
    }
    static void CustomImage(){
        string root=Directory.CreateDirectory(Path.Combine(folder,"manual-"+Guid.NewGuid().ToString("N").Substring(0,8))).FullName;
        try{
            var colors=ColorsFor(false);
            var store=new ChatWallpaper(root,DragonContext.StillPath);store.Read(new DragonContext.Preferences());
            var raw=Look("pixel");
            raw.PortraitFrame=false;raw.SidebarMode="off";raw.Reading=72;raw.Strength=95;
            string source=raw.Image=WritePicture(root,false);
            Check(DayNight.Key(raw)==null,"manual art sharing an asset name has no preset identity");
            var first=raw.Copy();store.Save(first);
            string id=DayNight.Key(first);
            Check(id!=null&&id.StartsWith("@"),"saved custom image uses content address");
            var light=raw.Copy();light.Reading=5;light.CropX=63;
            var dark=raw.Copy();dark.Reading=93;dark.Strength=31;
            raw.LocalProfiles=DayNight.Write(DayNight.Write(null,"pixel",dark,null),id,light,dark);
            Check(DayNight.Key(raw)==id,"reselecting an original recognizes the cached profile before save");
            var model=new Review(raw,colors,DayNight.Key(raw),false,false,false);model.Select(0);
            Check(model.Effective.Reading==5&&model.CanApply&&model.Effective.CropX==63,"recommendation uses selected profile");
            double expected=model.Proposed.Minimum;
            var studio=new DragonStudio(store,raw,()=>"测试",(h,o)=>{},colors);
            var panel=studio.ReadingSheet();Layout(panel);Click(panel,"正文");Click(panel,"采用建议");
            Layout(panel,null,528,382);Click(panel,"保留到草稿");panel.Close();
            var staged=studio.ReadingTestDraft;
            var active=DayNight.Resolve(staged,false);
            Check(active.Reading>5&&active.CropX==63&&staged.Reading==72&&staged.Image==source,"draft writes just one side, no early cache");
            Check(DayNight.Resolve(staged,true).Strength==31&&DayNight.Resolve(staged,false,"pixel").Reading==93,"unrelated and opposite modes retained");
            studio.CommitReadingTest();
            var saved=store.Read(new DragonContext.Preferences());
            var again=new Review(saved,colors,DayNight.Key(saved),false,false,false);again.Select(0);
            Check(saved.Image==first.Image&&saved.LocalProfiles==staged.LocalProfiles&&again.Effective.Reading==active.Reading,
                "custom edit survives save, cache and reopen");
            Check(Math.Abs(again.Current.Minimum-expected)<.001,"saved appearance matches suggestion");
            using(var runtime=new WallpaperSession(DragonContext.StillPath,root)){
                var render=runtime.Prepare(saved,1);
                Check(render.Error==null&&render.Payload.Contains("\"light\":["+String.Join(",",DayNight.Values(active))+"]")
                    &&render.Payload.Contains("\"dark\":["+String.Join(",",DayNight.Values(dark))+"]"),"renderer uses exact accepted values");
                var corrupt=raw.Copy();corrupt.Image=WritePicture(root,true);
                Check(runtime.Prepare(corrupt,2).Error!=null,"runtime rejects bitmap disguised as PNG");
                var bad=new Review(corrupt,colors,null,false,false,false);bad.Select(0);
                Check(!bad.Current.Available&&!bad.CanApply&&!bad.Regions[1].Available,"never score unsupported bitmaps");
                corrupt.SidebarMode="independent";corrupt.Sidebar.Image=corrupt.Image;
                corrupt.Sidebar.Enabled=true;corrupt.Sidebar.Strength=80;corrupt.Image=source;
                bad=new Review(corrupt,colors,null,false,false,false);bad.Select(2);
                Check(runtime.Prepare(corrupt,3).Error!=null&&bad.Unavailable&&!bad.CanApply&&
                    bad.Regions.All(x=>!x.Available)&&bad.Heading.Contains("侧栏"),"invalid sidebar disables runtime and all scores");
            }
        }finally{if(Path.GetDirectoryName(root)==folder)Directory.Delete(root,true);}
    }
    static void Inspect(bool dark){
        var colors=ColorsFor(dark);
        var store=new ChatWallpaper(folder,DragonContext.StillPath);store.Read(new DragonContext.Preferences());
        // Non-default, deliberately busy artwork for the two manual examples.
        // The editor runs with its normal controls, using the private fixture above.
        var value=Look("lunasol");value.Strength=dark?80:89;value.Reading=dark?48:20;value.ReadWidth=56;
        var studio=new DragonStudio(store,value,()=>"示例",(h,o)=>{},colors);
        var panel=studio.ReadingSheet();Layout(panel);Click(panel,"正文");
        Layout(panel,dark?"night":"day");
        Click(panel,"代码");
        Layout(panel,dark?"code-night":"code-day");
        Click(panel,"侧栏小字");Layout(panel,dark?"compact-dark":"compact",560,545);
        Layout(panel,null,540,420);
        Click(panel,dark?"浅色":"深色");Click(panel,"正文");
        Check(colors.Mode==(dark?"dark":"light")&&!colors.Dirty,"mode switch only inside review");
        Click(panel,"采用建议");
        Check(ButtonFor(panel,"保留到草稿").IsEnabled && ButtonFor(panel,"撤回上一步").IsEnabled,"draft and undo actions");
        Layout(panel,dark?"accepted-dark":"accepted");
        Click(panel,"撤回上一步");
        Check(!ButtonFor(panel,"保留到草稿").IsEnabled && !ButtonFor(panel,"撤回上一步").IsEnabled,"no edit after undo");
        Check(value.LocalProfiles==null&&!value.CodeGuard&&!value.BoostMuted,"window changes not leaked");
        panel.Close();studio.Close();
    }
    [STAThread] static int Main(){
        try{
            folder=Directory.CreateDirectory(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Readability45")).FullName;
            if(SystemParameters.HighContrast){
                var read=new Review(Look("lunasol"),ColorsFor(false),"lunasol",false,false,true);
                Check(read.Unavailable&&read.Regions.All(s=>!s.Available),"forced colors");
            }else{Measure();Inspect(false);Inspect(true);CustomImage();}
            Check(!File.Exists(Path.Combine(folder,"chat-wallpaper.json")),"no profile write");
            Console.WriteLine("PASS {0} reading checks, actual WPF poster, modes, scope, undo, layout and contrast",checks);
            return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}
