using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Opt=ChatWallpaper.Options;

// Compiled only into this test. Exercise the same cards, search and gallery
// that the shipping editor uses, without opening a window or a user profile.
sealed partial class DragonStudio
{
    internal void CheckMotionShelf(Action<bool,string> check,Action<string,int,int> layout,Action<FrameworkElement> snapshot){
        layout("welcome",1165,712);
        check(WelcomeCover&&!Dirty&&heroTitle.Text=="日月背靠背","welcome is a recommendation only");
        check(seriesStarts.Length==9&&seriesStarts.Distinct().Count()==9&&seriesStarts.Sum(s=>SeriesLength(s))==51,"bounded catalogue");
        check(seriesNames.SequenceEqual(new[]{"精选主题","龙语来信","无界艺境","奇遇放映","工作日记","漫游手记","四季来信","角色新作","风格特辑"}),"series menu order");
        check(DispatchStart==35&&LandscapeStart==43&&PerPage==4&&
            SeriesLength(DispatchStart)==2*PerPage&&SeriesLength(LandscapeStart)==2*PerPage,"two pages per expanded series");
        check(GalleryKeys.Take(DispatchStart).SequenceEqual(AutomaticKeys.Take(DispatchStart))&&
            GalleryKeys.Skip(DispatchStart).SequenceEqual(new[]{
                "bell","sumi","pop","wick","relay","seal","echo","volt",
                "prism","folio","orrery","rosette","arcade","karst","loom","orbit"
            }),"new cards lead both series without moving earlier shelves");
        for(int i=0;i<galleryKeys.Length;i++){
            check(seriesStarts.Contains(CollectionFor(i))&&thumbnailIndex[i]>=0,"known series and cover "+galleryKeys[i]);
            check(!String.IsNullOrWhiteSpace(galleryNames[i])&&!String.IsNullOrWhiteSpace(galleryHints[i]),"catalogue labels "+galleryKeys[i]);
        }
        check(collection==0&&seriesPage==0&&galleryGrid.Children.Count==4,"first shelf");
        var old=o.Copy();
        OpenSearch();
        foreach(string query in new[]{"动态","视频","MP4","循环","动态壁纸"}){
            searchBox.Text=query;
            check(matchesLabel.Text=="2 项"&&galleryGrid.Children.Count==2,"two movies: "+query);
        }
        layout("motion",1165,712);
        searchBox.Text="静态";
        check(matchesLabel.Text=="49 项"&&galleryGrid.Children.Count==4&&nextPage.IsEnabled,"still art pages");
        foreach(string query in new[]{"日月","Luna","Sol","lUnA Sol","日月 动态","8秒","Luna 与 Sol"}){
            searchBox.Text=query;
            check(matchesLabel.Text=="1 项"&&galleryGrid.Children.Count==1,"single result: "+query);
        }
        layout("result",858,512);
        check(o.SameAs(old),"search must not change a draft");
        var tile=(Button)((Grid)galleryGrid.Children[0]).Children[0];
        check(AutomationProperties.GetName(tile)=="日月背靠背"&&tile.IsEnabled,"search routes to built-in");
        tile.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        layout("selected",1165,712);
        check(!Searching&&collection==0&&seriesPage==0&&galleryGrid.Children.Count==4,"series restored");
        check(SelectedTheme()=="lunasol"&&eyebrow.Text.Contains("LUNA")&&eyebrow.Text.Contains("SOL"),"both names");
        check(o.DuoFrame&&!o.PortraitFrame&&!o.StillWallpaper&&o.Image==DragonContext.LunaSolPath,"paired source");
        check(o.Strength==68&&o.Reading==79&&o.ReadWidth==48&&o.Edge==115&&o.Frost==94&&o.Light==58,"visibility");
        check(o.CropX==50&&o.CropY==32&&o.Zoom==100&&o.Blur==0&&!o.Contain,"original crop");
        check(o.FadeMode=="auto"&&o.FadeColor=="#FFAB20"&&o.SidebarMode=="shared"&&o.FocusFade,"original treatment");
        check(o.Crown=="syzygy"&&o.CrownHue=="duet"&&o.Motif=="duet"&&o.DecorIntensity==86,"new coordination");
        foreach(var size in new[]{new Size(858,512),new Size(1570,740)}){
            layout(size.Width<900?"compact":"wide",(int)size.Width,(int)size.Height);
            if(!Contrast){
                Rect crop=heroArt.Viewbox;
                check(crop.Contains(.31,.245)&&crop.Contains(.69,.45),"both faces visible");
                check((.31-crop.Left)/crop.Width>.43,"title clear of Luna");
            }
        }
        var active=o.Copy();
        var viewer=CreateGalleryViewer();
        var shell=(Grid)viewer.Content;
        snapshot(shell);
        var image=(Image)shell.Children[0];
        check(image.Source!=null&&AutomationProperties.GetName(image)=="日月背靠背","F8 video poster");
        var controls=(DockPanel)((Border)((Viewbox)shell.Children[2]).Child).Child;
        var play=controls.Children.OfType<Button>().Single(b=>AutomationProperties.GetName(b)=="播放壁纸");
        check(play.Visibility==Visibility.Visible&&play.IsEnabled==(SystemParameters.ClientAreaAnimation&&!Contrast)&&
            AutomationProperties.GetAcceleratorKey(play)=="Space","playback policy");
        var next=controls.Children.OfType<Button>().Single(b=>AutomationProperties.GetName(b)=="下一幅");
        next.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        check(play.Visibility==Visibility.Collapsed&&shell.Children.OfType<Image>().Count()==1,"static slide no player");
        var back=controls.Children.OfType<Button>().Single(b=>AutomationProperties.GetName(b)=="上一幅");
        back.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        check(play.Visibility==Visibility.Visible&&AutomationProperties.GetName(image)=="日月背靠背","poster restored");
        viewer.Close();
        check(o.SameAs(active),"viewer does not change the theme");
        ToggleFavorite();
        check(Plan.Stars.Contains("lunasol"),"favorite by stable key");
        ToggleFavorite();
        check(!Plan.Stars.Contains("lunasol"),"remove favorite");
        o.StillWallpaper=true;
        UpdateSelection();
        check(SelectedTheme()==""&&selectedArt==welcomeIndex,"custom still retains both faces");
        ResetVisual("lunasol");
        check(!o.StillWallpaper&&SelectedTheme()=="lunasol","reselect returns to animation");
    }
    // Optional decoder test. Uses the real local media engine, but the window
    // stays offscreen, every stream is muted, and no desktop session is read.
    internal void CheckMotionDecoder(Action<bool,string> check,bool missing,bool natural){
        var canvas=new Grid();
        canvas.Children.Add(new Image());
        var detail=new TextBlock();
        var movie=new GalleryMotion(this,canvas,detail,()=>{});
        try{
            movie.SetForeground(true);
            foreach(string key in new[]{"lunasol","astra"}){
                int index=Array.IndexOf(galleryKeys,key);
                movie.SetSlide(index,key);
                if(Contrast||!SystemParameters.ClientAreaAnimation){
                    movie.Toggle();
                    check(!movie.Button.IsEnabled&&canvas.Children.Count==1,"system motion guard");
                    continue;
                }
                movie.Toggle();
                if(missing){
                    check(!movie.Button.IsEnabled&&canvas.Children.Count==1&&detail.Text.Contains("返回封面"),"no media fallback");
                    continue;
                }
                check(WaitMotion(()=>canvas.Children.Count==2,8000),key+" opening: "+detail.Text);
                var drawing=(VideoDrawing)((DrawingImage)((Image)canvas.Children[1]).Source).Drawing;
                var player=drawing.Player;
                check(player.IsMuted&&player.Volume==0&&player.NaturalVideoWidth>0,key+" silent");
                check(WaitMotion(()=>player.Position.TotalMilliseconds>100,3000),key+" advancing");
                movie.SetForeground(false);
                var paused=player.Position.TotalMilliseconds;
                WaitMotion(()=>false,310);
                check(Math.Abs(paused-player.Position.TotalMilliseconds)<95,key+" paused");
                movie.SetForeground(true);
                check(WaitMotion(()=>player.Position.TotalMilliseconds>paused+105,3000),key+" resumed");
                // Position can still refer to the old frame immediately after
                // a seek. Require the actual end event AND the next pass.
                var clock=System.Diagnostics.Stopwatch.StartNew();
                int ends=0;
                double duration=player.NaturalDuration.TimeSpan.TotalMilliseconds;
                double last=-1,maxGap=0,previous=0,ended=-1,earliest=duration;
                EventHandler note=(s,e)=>{ends++;ended=clock.Elapsed.TotalMilliseconds;};
                player.MediaEnded+=note;
                bool looped;
                try{
                    if(!natural)player.Position=player.NaturalDuration.TimeSpan-TimeSpan.FromMilliseconds(300);
                    looped=WaitMotion(()=>{
                        double now=clock.Elapsed.TotalMilliseconds;
                        maxGap=Math.Max(maxGap,now-previous);previous=now;
                        last=player.Position.TotalMilliseconds;
                        if(ends>0)earliest=Math.Min(earliest,last);
                        return ends>0&&last>60&&last<duration/2;
                    },(natural?(int)Math.Ceiling(duration):0)+3000);
                    Console.WriteLine("{0} {1}: duration={2:F0} ms end={3:F0} ms events={4} next={5:F0} ms min={6:F0} ms maxGap={7:F0} ms elapsed={8} ms",key,
                        natural?"natural":"seek",duration,ended,ends,last,earliest,maxGap,clock.ElapsedMilliseconds);
                }finally{player.MediaEnded-=note;}
                check(looped&&ends==1&&canvas.Children.Count==2,key+" loops");
                movie.Toggle();
                check(canvas.Children.Count==1&&AutomationProperties.GetName(movie.Button)=="播放壁纸",key+" return to poster");
                movie.Toggle();
                movie.SetSlide(Array.IndexOf(galleryKeys,"desk"),"desk");
                WaitMotion(()=>false,250);
                check(canvas.Children.Count==1&&movie.Button.Visibility==Visibility.Collapsed&&detail.Text=="desk",key+" cancelled");
            }
            if(!missing&&SystemParameters.ClientAreaAnimation&&!Contrast){
                movie.SetSlide(welcomeIndex,"lunasol");
                movie.Toggle();
                check(WaitMotion(()=>canvas.Children.Count==2,8000),"reopen");
            }
        }finally{movie.Close();}
        check(canvas.Children.Count==1,"release on close");
    }
    static bool WaitMotion(Func<bool> ready,int milliseconds){
        var frame=new DispatcherFrame();
        var clock=System.Diagnostics.Stopwatch.StartNew();
        var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(20)};
        timer.Tick+=delegate{if(ready()||clock.ElapsedMilliseconds>=milliseconds)frame.Continue=false;};
        try{timer.Start();Dispatcher.PushFrame(frame);}
        finally{timer.Stop();}
        return ready();
    }
}

static class LunaSolCatalogTests
{
    static int count;
    static void Check(bool ok,string name){
        if(!ok)throw new Exception("Luna/Sol: "+name);
        count++;
    }
    static Opt Sample(){
        return new Opt{IntroMode="off",AudioMode="mute",Energy="save",TaskOverview=true,TaskAlerts=false};
    }
    static void Presets(){
        var keys=DragonStudio.AutomaticKeys;
        Check(keys.Distinct().Count()==51&&keys.Count==51,"unique key for each built-in");
        Check(keys.SequenceEqual(new[]{
            "astra","lunasol","invitation","eclipse","portrait","eye","soft","desk","white","codex","pair",
            "manga","pencil","pixel","tide","bloom","rain","maple","snow","coast","radio","mint","shuttle","press","kite",
            "pudding","whale","friday","bug","soda","cat","office","enter","quest","roof",
            "relay","seal","echo","volt","arcade","karst","loom","orbit",
            "bell","sumi","pop","wick","prism","folio","orrery","rosette"
        }),"preserve rotation order and append new artwork");
        foreach(var key in keys.Concat(new[]{"native"})){
            var value=Sample();
            value.StillWallpaper=value.DuoFrame=true;
            DragonStudio.ApplyPreset(value,key,"off");
            Check(!value.StillWallpaper&&value.DuoFrame==(key=="lunasol"),"motion reset: "+key);
            Check(value.Image==null||File.Exists(value.Image),"asset: "+key);
            Check(value.TaskOverview&&!value.TaskAlerts&&value.IntroMode=="off"&&value.Energy=="save","local settings: "+key);
        }
        var date=new DateTime(2026,12,31,11,0,0);
        var rotation=new ThemeAutomation{Mode="launch"};
        Check(rotation.Resolve(date,34,null)=="roof"&&rotation.Resolve(date,35,null)=="relay"&&
            rotation.Resolve(date,42,null)=="orbit"&&rotation.Resolve(date,43,null)=="bell"&&
            rotation.Resolve(date,50,null)=="rosette"&&rotation.Resolve(date,51,null)=="astra","rotation boundaries");
        rotation.Stars.AddRange(new[]{"lunasol","relay","orbit","sumi","prism"});
        rotation.OnlyFavorites=true;
        rotation=ThemeAutomation.Unpack(rotation.Pack());
        var prior=Sample();
        int launch=0;
        foreach(string key in new[]{"lunasol","relay","orbit","sumi","prism","lunasol"}){
            string next=rotation.Resolve(date,launch++,null);
            prior=ThemeAutomation.Overlay(prior,next,null);
            Check(next==key&&prior.DuoFrame==(key=="lunasol")&&prior.PortraitFrame==(key=="relay"||key=="sumi")&&
                ThemeTones.Resolve(prior).Key==key,"switch between saved favorites: "+key);
        }
        var plan=new ThemeAutomation{Mode="clock",DayKey="lunasol",NightKey="astra"};
        plan.Stars.Add("desk");plan.Stars.Add("lunasol");
        plan.Bind(@"C:\sample","lunasol");
        var loaded=ThemeAutomation.Unpack(plan.Pack());
        Check(!loaded.Broken&&loaded.Stars.SequenceEqual(plan.Stars),"old and new favorites");
        Check(loaded.Resolve(date,0,null)=="lunasol"&&loaded.Resolve(date.AddHours(10),0,null)=="astra","scheduled pair");
        Check(loaded.Resolve(date.AddHours(10),0,@"C:\sample")=="lunasol","workspace override");
        var overlay=ThemeAutomation.Overlay(Sample(),"lunasol",null);
        Check(overlay.DuoFrame&&overlay.TaskOverview&&!overlay.TaskAlerts&&overlay.IntroMode=="off"&&overlay.Energy=="save","overlay privacy");
    }
    static void RoundTrip(ChatWallpaper store,string folder){
        var value=Sample();
        DragonStudio.ApplyPreset(value,"lunasol","off");
        var path=Path.Combine(folder,"portable.dragon");
        ThemeFile.Write(path,value);
        var read=ThemeFile.Read(path,store);
        Check(read.DuoFrame&&!read.StillWallpaper&&read.Motif=="duet"&&read.Crown=="syzygy"&&read.CrownHue=="duet","portable pairing");
        Check(ThemeFile.SameAsset(read.Image,value.Image)&&!read.TaskOverview&&read.TaskAlerts,"media identical, preferences local");
        read.StillWallpaper=true;
        var entry=store.Library.Save("日月静读",read);
        using(var cover=store.Library.OpenCover(entry))Check(cover!=null&&cover.Length>0,"saved cover");
        var copy=store.Library.Load(entry);
        Check(copy.StillWallpaper&&copy.DuoFrame&&ThemeFile.SameAsset(copy.Image,value.Image),"saved still and source");
        store.Library.Delete(entry);
        Check(File.Exists(value.Image)&&File.Exists(copy.Image),"delete preserves media");
        File.WriteAllText(path,"{\"AppearanceVersion\":2,\"IntroMode\":\"off\",\"AudioMode\":\"mute\",\"SidebarMode\":\"shared\",\"Motif\":\"classic\"}");
        var legacy=ThemeFile.Read(path,store);
        Check(!legacy.StillWallpaper&&!legacy.DuoFrame&&legacy.Motif=="classic","4.2 defaults");
    }
    static void SaveFrame(FrameworkElement content,int width,int height,string path){
        var size=new Size(width,height);
        content.Measure(size);content.Arrange(new Rect(size));content.UpdateLayout();
        var bitmap=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
        bitmap.Render(content);
        var encoder=new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using(var file=File.Create(path))encoder.Save(file);
    }
    [STAThread] static int Main(string[] args){
        try{Run(args);return 0;}
        catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
    static void Run(string[] args){
        string root=AppDomain.CurrentDomain.BaseDirectory;
        string folder=Directory.CreateDirectory(Path.Combine(root,"ls-"+Guid.NewGuid().ToString("N").Substring(0,12))).FullName;
        string output=Directory.CreateDirectory(Path.Combine(root,"LunaSolGallery")).FullName;
        try{
            if(args.Contains("--video")||args.Contains("--missing")){
                var view=StudioShowcase.Create((h,v)=>{});
                try{view.CheckMotionDecoder(Check,args.Contains("--missing"),args.Contains("--natural"));}finally{view.Close();}
                Console.WriteLine("PASS "+count+" gallery playback checks");
                return;
            }
            Presets();
            var store=new ChatWallpaper(folder,DragonContext.StillPath);
            store.Read(new DragonContext.Preferences());
            RoundTrip(store,folder);
            foreach(bool night in new[]{true,false}){
                var theme=Sample();theme.Enabled=false;theme.DarkStudio=night;
                var studio=new DragonStudio(store,theme,()=>"测试",(h,v)=>{},new ClientColors(Path.Combine(folder,"test.toml")),true);
                try{
                    string prefix=Path.Combine(output,night?"dark-":"light-");
                    studio.CheckMotionShelf(Check,
                        (name,width,height)=>SaveFrame((FrameworkElement)studio.Content,width,height,prefix+name+".png"),
                        content=>SaveFrame(content,1200,675,prefix+"viewer.png"));
                }finally{studio.Close();}
            }
            Console.WriteLine("PASS "+count+" motion catalogue, dual framing, local automation and theme library checks");
        }finally{Directory.Delete(folder,true);}
    }
}
