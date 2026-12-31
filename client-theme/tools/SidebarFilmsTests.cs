using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Opt=ChatWallpaper.Options;

// No shell or real client. The optional --movies pass opens a silent WPF
// decoder off screen, one film at a time, in the disposable test process.
sealed partial class StudioPreview
{
    internal void TestSidebarPlayer(){
        string error=null;
        StartMovie(message=>error=message);
        try{
            var timer=Stopwatch.StartNew();
            while(PlayingMovie&&timer.ElapsedMilliseconds<7200){
                System.Windows.Forms.Application.DoEvents();
                if(MovieReady&&player.Position.TotalMilliseconds>=200)break;
                Thread.Sleep(6);
            }
            if(!MovieReady||!playingSide||!player.IsMuted||player.Volume!=0||player.Position.TotalMilliseconds<200||
                player.NaturalVideoHeight<=player.NaturalVideoWidth||playingFile!=Value.Sidebar.Image)
                throw new Exception("sidebar decoder "+error);
            Value.Sidebar.Enabled=false;CheckPlayer();
            if(PlayingMovie||MovieReady||videoFrame!=null||opening!=null||notify!=null)
                throw new Exception("sidebar player not released");
            Value.Sidebar.Enabled=true;
        }finally{StopMovie();}
    }
}

sealed partial class DragonStudio
{
    static IEnumerable<T> SidebarElements<T>(DependencyObject parent) where T:DependencyObject {
        foreach(var child in LogicalTreeHelper.GetChildren(parent).OfType<DependencyObject>()){
            if(child is T)yield return (T)child;
            foreach(var nested in SidebarElements<T>(child))yield return nested;
        }
    }

    internal void CheckSidebarShelf(string output,bool movies,Action<bool,string> check){
        Build(2);
        const string dial="星轨观测仪";
        Func<Button,string> name=b=>AutomationProperties.GetName(b);
        Func<Button[]> cards=()=>SidebarElements<Button>(settings)
            .Where(b=>name(b)==dial||sideNames.Contains(name(b))).ToArray();
        Action<string> pick=label=>{
            var button=SidebarElements<Button>(settings).Single(b=>name(b)==label||b.Content as string==label);
            check(button.IsEnabled,"disabled choice "+label);
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        };
        Action verifyGroup=()=>{
            var choices=cards();
            check(choices.Length==SidebarFilmKeys.Count+1&&choices.All(b=>b.IsEnabled)&&
                choices.Select(name).Distinct().Count()==choices.Length,"each film and one live dial");
            check(name(choices[0])==dial&&choices.All(b=>b.Parent==choices[0].Parent),"dial first on one shelf");
            check(!SidebarElements<Button>(settings).Any(b=>b.Content as string==dial),"dial removed from fixed choices");
        };
        verifyGroup();
        var before=o.Copy();
        check(!o.FollowSidebar&&preview.SidebarEditor&&!preview.MovieAvailable,"custom still blocks chat movie");
        pick("水母浮游");
        check(o.SidebarMode=="independent"&&preview.Side&&preview.SidebarMovie&&!preview.PlayingMovie,"manual side preview only");
        foreach(var size in new[]{new Size(858,512),new Size(1165,712)}){
            var content=(FrameworkElement)Content;
            content.Measure(size);content.Arrange(new Rect(size));content.UpdateLayout();
            verifyGroup();
            check(cards().All(b=>b.ActualWidth>=56&&b.ActualHeight>=78),"usable sidebar covers at "+size.Width);
            var grid=cards()[0].Parent as UniformGrid;
            check(grid!=null&&grid.Columns==3,"three-column shelf at "+size.Width);
            var frame=new RenderTargetBitmap((int)size.Width,(int)size.Height,96,96,PixelFormats.Pbgra32);
            frame.Render(content);
            var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(frame));
            using(var file=File.Create(Path.Combine(output,"sidebar-"+size.Width+".png")))enc.Save(file);
        }
        if(PreviewMotionWatch.Allowed)
            check(movieButton.Visibility==Visibility.Visible&&AutomationProperties.GetName(movieButton)=="播放侧栏壁纸","play button targets sidebar");
        pick(dial);
        verifyGroup();
        check(o.SidebarMode=="orbit"&&preview.OrbitPreviewTarget&&!preview.SidebarMovie&&!preview.PlayingMovie&&
            !preview.MovieAvailable&&movieButton.Visibility==Visibility.Collapsed,"live dial has a static studio preview");
        pick("独立壁纸");
        check(o.SidebarMode=="independent"&&preview.SidebarMovie&&SidebarFilmIndex(o.Sidebar.Image)==
            SidebarFilmKeys.IndexOf("jelly"),"restore via existing picker");
        if(movies&&PreviewMotionWatch.Allowed){
            movieButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var timer=Stopwatch.StartNew();
            while(preview.PlayingMovie&&!preview.MovieReady&&timer.ElapsedMilliseconds<7200){
                System.Windows.Forms.Application.DoEvents();
                Thread.Sleep(5);
            }
            check(preview.MovieReady&&AutomationProperties.GetName(movieButton)=="停止侧栏壁纸","start rail preview from existing button");
            movieButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            check(!preview.PlayingMovie&&AutomationProperties.GetName(movieButton)=="播放侧栏壁纸","stop rail preview");
        }
        for(int i=0;i<SidebarFilmKeys.Count;i++){
            pick(sideNames[i]);
            check(SidebarFilmIndex(o.Sidebar.Image)==i&&o.SidebarMode=="independent"&&
                preview.SidebarMovie&&!preview.PlayingMovie&&!preview.OrbitPreviewTarget,"card binding "+sideNames[i]);
        }
        pick("恢复自选壁纸");
        check(before.SameAs(o),"custom image and crop restored");
        var follow=SidebarElements<CheckBox>(settings).Single(b=>b.Content as string=="跟随主题"||
            AutomationProperties.GetName(b)=="跟随主题");
        check(follow.IsEnabled&&follow.IsChecked==false,"follow is opt-in");
        follow.IsChecked=true;
        follow.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        check(o.FollowSidebar&&o.SidebarMode=="independent"&&SidebarFilmIndex(o.Sidebar.Image)==
            SidebarFilmKeys.IndexOf("equinox"),"follow applies current theme immediately");
        Build(0);ResetVisual("sumi");Build(2);
        check(o.FollowSidebar&&SidebarFilmIndex(o.Sidebar.Image)==SidebarFilmKeys.IndexOf("swallow"),"follow next theme");
        pick(dial);
        check(!o.FollowSidebar&&o.SidebarMode=="orbit"&&preview.OrbitPreviewTarget,"manual dial takes precedence");
        Build(1);
        check(!preview.SidebarEditor&&!preview.Side&&!preview.PlayingMovie&&!preview.OrbitPreviewTarget,"leaving sidebar frees decoder");
    }
}

static class SidebarFilmsTests
{
    static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
    static Opt Sample(string key){
        var look=new Opt{AppearanceVersion=2,Energy="quality",IntroMode="off",AudioMode="mute"};
        DragonStudio.ApplyPreset(look,key,"off");
        return look;
    }
    static void CheckSuggestions(string root){
        var pairs=new Dictionary<string,string>{
            {"astra","orrery-live"},{"orbit","halo"},{"sumi","swallow"},
            {"lunasol","equinox"},{"folio","paper"},{"rosette","tracery"}
        };
        foreach(var pair in pairs){
            var value=Sample(pair.Key);
            var before=value.Copy();
            Check(!value.FollowSidebar&&DragonStudio.SuggestedSidebar(value)==pair.Value&&value.SameAs(before),
                "non-mutating suggestion for "+pair.Key);
            DragonStudio.ApplySidebarFilm(value,"mist");
            Check(DragonStudio.SuggestedSidebar(value)==pair.Value,"suggestion follows chat, not current rail: "+pair.Key);
        }
        var custom=Sample("folio");
        custom.Image=Path.Combine(root,"unlisted.jpg");
        using(var poster=ThemeFile.PreviewStream(DragonStudio.SidebarFilmPath("jelly")))
        using(var output=File.Create(custom.Image))poster.CopyTo(output);
        Check(DragonStudio.SuggestedSidebar(custom)==null,"unlisted artwork must not inherit a guessed match");
    }
    static void Verify(string root,bool movies){
        var store=new ChatWallpaper(root,DragonContext.StillPath);
        store.Read(new DragonContext.Preferences());
        var keys=DragonStudio.SidebarFilmKeys;
        Check(keys.Distinct().Count()==keys.Count&&keys.Take(4).SequenceEqual(new[]{"jelly","mist","halo","tide"})&&
            new[]{"swallow","equinox","paper","tracery"}.All(key=>keys.Contains(key))&&!keys.Contains("orrery-live"),
            "film catalogue, legacy order and separate native dial");
        CheckSuggestions(root);
        var manual=Sample("lunasol");
        manual.FollowSidebar=true;
        var seen=new HashSet<string>();
        foreach(string preset in DragonStudio.GalleryKeys){
            string expected=DragonStudio.SuggestedSidebar(Sample(preset));
            var themed=ThemeAutomation.Overlay(manual,preset,store.Library);
            int slot=DragonStudio.SidebarFilmIndex(themed.Sidebar.Image);
            string actual=themed.SidebarMode=="orbit"?"orrery-live":
                themed.SidebarMode=="independent"&&slot>=0?keys[slot]:null;
            Check(themed.FollowSidebar&&expected!=null&&expected==actual,"recommended rail on scheduled theme "+preset);
            seen.Add(actual);
        }
        Check(seen.Count==keys.Count+1,"all nine designs used");
        Check(manual.SidebarMode=="shared"&&manual.Sidebar.Image==null,"rotation does not alter saved settings");
        var portable=Path.Combine(root,"sidebar.dragon");
        var baseline=Sample("eye");
        foreach(var theme in DragonStudio.AutomaticKeys){
            var value=Sample(theme);
            var original=value.Copy();
            DragonStudio.ApplySidebarFilm(value,"jelly");
            Check(ThemeTones.Resolve(value).Key==ThemeTones.Resolve(original).Key,"palette changed for "+theme);
            value.Sidebar=original.Sidebar;value.SidebarMode=original.SidebarMode;
            Check(value.SameAs(original),"chat and preferences unchanged for "+theme);
        }
        for(int i=0;i<keys.Count;i++){
            string key=keys[i],path=DragonStudio.SidebarFilmPath(key);
            ThemeFile.Validate(path);
            using(var poster=ThemeFile.PreviewStream(path)){
                var image=BitmapFrame.Create(poster,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
                Check(image.PixelWidth==480&&image.PixelHeight==1440,"portrait cover "+key);
            }
            var value=baseline.Copy();
            value.Sidebar.Enabled=false;value.Sidebar.Strength=0;
            DragonStudio.ApplySidebarFilm(value,key);
            Check(value.SidebarMode=="independent"&&value.Sidebar.Image==path&&value.Sidebar.Strength>0&&value.Sidebar.Enabled,key);
            value.Sidebar.CropX=44;value.Sidebar.Zoom=115;
            store.Save(value);
            var saved=store.Read(new DragonContext.Preferences());
            Check(DragonStudio.SidebarFilmIndex(saved.Sidebar.Image)==i&&saved.Sidebar.Zoom==115&&saved.Sidebar.CropX==44,"saved cache "+key);
            DragonStudio.ApplySidebarFilm(saved,key);
            Check(saved.Sidebar.SamePicture(value.Sidebar),"reselect preserves custom crop "+key);
            ThemeFile.Write(portable,saved);
            var imported=ThemeFile.Read(portable,store);
            Check(ThemeFile.SameAsset(imported.Sidebar.Image,path)&&imported.SidebarMode=="independent"&&
                imported.Sidebar.CropX==44&&DragonStudio.SidebarFilmIndex(imported.Sidebar.Image)==i,"portable "+key);
            var scene=new StudioPreview{Value=imported,SidebarEditor=true,Side=true,SideFraction=.21};
            imported.Enabled=false;imported.StillWallpaper=true;
            Check(scene.MovieAvailable==PreviewMotionWatch.Allowed,"independent of chat visibility and still choice");
            if(movies&&scene.MovieAvailable)scene.TestSidebarPlayer();
            imported.MotionPolicy="still";Check(!scene.MovieAvailable,"global still policy");
            imported.MotionPolicy="theme";imported.Energy="save";Check(!scene.MovieAvailable,"battery");
            imported.Energy="quality";scene.SideFraction=0;Check(!scene.MovieAvailable,"hidden rail");
            scene.SideFraction=.21;imported.Sidebar.Enabled=false;Check(!scene.MovieAvailable,"disabled rail");
            ThemeFile.Write(portable,imported);
            Check(ThemeFile.Read(portable,store).Sidebar.Image==null,"hidden sidebar omitted from export");
        }
        var pair=Sample("lunasol");
        DragonStudio.ApplySidebarFilm(pair,"halo");
        var night=pair.Copy();night.Strength=51;
        pair.LocalProfiles=DayNight.Write(null,"lunasol",pair,night);
        var nightLook=DayNight.Resolve(pair,true);
        Check(nightLook.Strength==51&&nightLook.Sidebar.SamePicture(pair.Sidebar),"native profile with independent film");
        ThemeFile.Write(portable,pair);
        var copy=ThemeFile.Read(portable,store);
        Check(ThemeFile.SameAsset(copy.Image,pair.Image)&&ThemeFile.SameAsset(copy.Sidebar.Image,pair.Sidebar.Image)&&
            copy.LocalProfiles==null,"two MP4s, no local schedule");
        var entry=store.Library.Save("独立侧栏测试",pair);
        var customOverlay=ThemeAutomation.Overlay(manual,"#"+entry.Id,store.Library);
        Check(customOverlay.FollowSidebar&&DragonStudio.SidebarFilmIndex(customOverlay.Sidebar.Image)==keys.IndexOf("halo"),
            "saved combinations preserve their selected film even during rotation");
        var fromShelf=store.Library.Load(entry);
        Check(DragonStudio.SidebarFilmIndex(fromShelf.Sidebar.Image)==keys.IndexOf("halo")&&
            DragonStudio.SuggestedSidebar(fromShelf)=="equinox","saved library, suggested match after caching");
        store.Library.Delete(entry);
        Check(File.Exists(pair.Sidebar.Image)&&File.Exists(fromShelf.Sidebar.Image),"library removal leaves media");
        var linked=Sample("sumi");
        DragonStudio.ApplySidebarFilm(linked,"swallow");
        linked.FollowSidebar=true;
        store.Save(linked);
        var persisted=store.Read(new DragonContext.Preferences());
        Check(persisted.FollowSidebar&&DragonStudio.SuggestedSidebar(persisted)=="swallow","follow persists locally");
        ThemeFile.Write(portable,persisted);
        var unpacked=ThemeFile.Read(portable,store);
        Check(!unpacked.FollowSidebar&&unpacked.SidebarMode=="independent"&&
            DragonStudio.SidebarFilmIndex(unpacked.Sidebar.Image)==keys.IndexOf("swallow"),"portable appearance without local follow");
        pair.SidebarMode="orbit";pair.OrbitOpacity=47;
        ThemeFile.Write(portable,pair);
        var dial=ThemeFile.Read(portable,store);
        Check(dial.SidebarMode=="orbit"&&dial.OrbitOpacity==47&&dial.Sidebar.Image==null,"orbit opacity without hidden sidebar media");
        pair.SidebarMode="independent";pair.Sidebar.Image=DragonContext.PortraitPath;pair.Sidebar.CropY=76;
        var window=new DragonStudio(store,pair,()=>"测试",(h,v)=>{},new ClientColors(Path.Combine(root,"test.toml")),true);
        try{window.CheckSidebarShelf(Directory.CreateDirectory(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"SideFilms")).FullName,movies,Check);}
        finally{window.Close();}
    }
    [STAThread] static int Main(string[] args){
        string root=Directory.CreateDirectory(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"side-"+Guid.NewGuid().ToString("N").Substring(0,10))).FullName;
        try{
            Verify(root,args.Contains("--movies"));
            Console.WriteLine("PASS native dial and "+DragonStudio.SidebarFilmKeys.Count+
                " sidebar films, follow, manual override, cache, library, dual MP4, day/night profiles and preview");
            return 0;
        }catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
        finally{Directory.Delete(root,true);}
    }
}
