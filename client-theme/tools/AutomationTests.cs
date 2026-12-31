using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Collections.Generic;
using Row=System.Collections.Generic.Dictionary<string,object>;
using Opt=ChatWallpaper.Options;

sealed partial class DragonStudio
{
    internal void ExerciseSoft(Action<bool,string> check)
    {
        check(ChoiceKey()=="soft","soft preset selected");
        o.Light=54;
        check(galleryKeys[CoverIndex(-1)]=="soft","adjusted soft hero");
        var eye=o.Copy();ApplyPreset(eye,"eye","off");eye.Light=53;
        check(galleryKeys[CoverIndexFor(eye)]=="eye","adjusted purple eye hero");
        var custom=o.Copy();custom.Image=@"C:\not-present\example-test.png";
        check(CoverIndexFor(custom)==-1,"unrelated custom wallpaper is not a preset");
        SaveAutomation();
        var entry=ThemeAutomation.Unpack(o.LocalPlan).History.Single();
        check(entry.Name=="轻雾阅读","adjusted soft history caption");
        RestoreSnapshot(entry);
        check(SelectedTheme()=="soft"&&o.Light==35,"soft history restores look and original light");
    }
    internal void ExercisePlan(Action<bool,string> check,Action<Window,string> render)
    {
        check(!Dirty&&CanFavorite&&!IsFavorite,"home preset");
        ToggleFavorite();
        check(IsFavorite&&Dirty&&save.IsEnabled,"starred");
        ShowTheme("bug");
        check(visits.Contains("bug"),"record draft visit");
        undo.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        check(!IsFavorite&&!Dirty&&!visits.Contains("bug"),"undo stars and draft visits");
        ToggleFavorite();
        OpenFavorites();render(this,null);
        check(page==9&&planView=="stars"&&Plan.Stars.Count==1,"stars page");
        ShowTheme("radio");ToggleFavorite();
        Plan.Mode="clock";Plan.OnlyFavorites=true;
        Plan.Bind(@"D:\Example\Design","mint");
        Plan.Bind(@"D:\Example\Editor","radio");
        PlanChanged();
        ShowPlan("schedule");render(this,"clock");
        check(settings.Children.OfType<ComboBox>().Count()==2,"two clock themes");
        Audition(Plan.DayKey);
        check(preview.Value.Motif=="voyage"&&o.Motif=="radio","day audition preserves manual look");
        var actual=o.Copy();actual.CropX=58;actual.Reading=45;
        o.LocalProfiles=DayNight.Write(null,Plan.DayKey,actual,actual);o.LongRead=true;
        Audition(Plan.DayKey);
        check(preview.Value.CropX==58&&preview.Value.Reading>=90&&o.Motif=="radio","schedule preview applies local profile and long read");
        o.LocalProfiles=null;o.LongRead=false;
        Audition(null);
        check(ReferenceEquals(preview.Value,o),"audition reset");
        ShowPlan("project");render(this,"projects");
        OpenRecents();render(this,null);
        check(page==9&&planView=="recent","recent page");
        RandomTheme();render(this,null);
        check(ChoiceKey()=="coast","shuffle excludes current");
        ShowTheme("radio");
        Commit();
    }
    internal void ExerciseImport(Opt imported,Action<bool,string> check)
    {
        o=imported;RememberSelection(o);
        check(o.LocalPlan==null&&!AutomationDirty&&Dirty,"imported draft contains no plan");
        Commit();
    }
    internal void ExerciseRevert(Action<bool,string> check,Action<Window,string> render)
    {
        check(IsFavorite&&!Dirty&&Plan.Stars.Count==2&&Plan.History.Count==1,"settings reloaded");
        OpenRecents();render(this,"recent");
        RestoreSnapshot(Plan.History[0]);
        check(ChoiceKey()=="coast"&&Dirty&&Plan.Mode=="clock","history draft preserved plan");
        Commit();
    }
}

// No live client, preferences, registry writes or real project folders.
static class AutomationTests
{
    static int n;
    static readonly string output=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Automation");
    static void Check(bool ok,string label)
    {
        if(!ok)throw new Exception("Automation: "+label);
        n++;
    }
    static void Render(Window window,string name)
    {
        var root=(FrameworkElement)window.Content;
        var size=new Size(1190,762);
        root.Measure(size);root.Arrange(new Rect(size));root.UpdateLayout();
        if(name==null)return;
        var bitmap=new RenderTargetBitmap((int)size.Width,(int)size.Height,96,96,PixelFormats.Pbgra32);
        var bg=new DrawingVisual();
        using(var dc=bg.RenderOpen())dc.DrawRectangle(window.Background,null,new Rect(size));
        bitmap.Render(bg);bitmap.Render(root);
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));
        using(var file=File.Create(Path.Combine(output,name+".png")))png.Save(file);
    }
    static void Schedule()
    {
        var plan=new ThemeAutomation{Mode="clock"};
        var date=new DateTime(2026,1,1);
        Check(plan.Resolve(date.AddHours(6).AddMinutes(59),0,null)=="radio","dawn -1");
        Check(plan.Resolve(date.AddHours(7),0,null)=="coast","dawn");
        Check(plan.Resolve(date.AddHours(19),0,null)=="radio","night");
        plan.DayAt=21;plan.NightAt=4;
        Check(plan.InDay(22)&&plan.InDay(0)&&!plan.InDay(4),"overnight");
        plan.Mode="daily";plan.OnlyFavorites=true;
        Check(plan.Resolve(date,1,null)==null,"empty favorites");
        plan.Stars.Add("radio");plan.Stars.Add("coast");
        Check(plan.Resolve(date,1,null)!=plan.Resolve(date.AddDays(1),1,null)&&
            plan.Resolve(date,1,null)==plan.Resolve(date.AddHours(21),9,null),"stable daily");
        plan.Mode="launch";
        Check(plan.Resolve(date,0,null)=="radio"&&plan.Resolve(date,1,null)=="coast","startup rotation");
        plan.Bind(@"C:\repo","mint");plan.Bind(@"c:\REPO\","bloom");
        Check(plan.Projects.Count==1&&plan.Match(@"\\?\C:\repo")=="bloom","canonical path");
        Check(plan.Match(@"c:\repo2")==null && plan.Match(@"\\outside\repo")==null&&plan.Match("repo")==null,"no guessing");
        plan.Pinned=@"C:\repo";
        Check(plan.Resolve(date,0,null)=="bloom","pin overrides schedule");
        Check(ThemeAutomation.Unpack(plan.Pack()).Resolve(date,0,null)=="bloom","pin persisted");
        Check(ThemeAutomation.Unpack("{").Broken&&ThemeAutomation.Unpack("{\"Version\":29}").Broken,"broken and future");
        var look=new Opt{IntroMode="off",AudioMode="mute",LocalPlan=plan.Pack()};
        for(int i=0;i<30;i++){look.Reading=i;plan.Push(look,"snapshot",date);}
        var read=ThemeAutomation.Unpack(plan.Pack());
        Check(read.History.Count==ThemeAutomation.MaxHistory&&read.History.All(x=>x.Look.LocalPlan==null),"bounded history");
        Check(!ThemeAutomation.ProjectProbe.Contains("textContent")&&!ThemeAutomation.ProjectProbe.Contains("innerText"),"no text probe");
        var state=new ThemeActivation();
        state.Record("coast",true,0);
        state.Record("radio",false,500);
        Check(state.Active==null&&state.Candidate("radio",501)==null,"failed rotation keeps manual look");
        Check(state.Candidate("coast",502)!=state.Active,"returning to previous theme requires reapplication");
        state.Record("coast",true,502);
        Check(state.Candidate("radio",499+ThemeActivation.RetryMs)==null,"blocked key stays throttled");
        Check(state.Candidate("radio",500+ThemeActivation.RetryMs)=="radio","failed key becomes eligible");
        state.Record("radio",true,500+ThemeActivation.RetryMs);
        Check(state.Active=="radio","successful retry becomes active");
        state.Record("coast",false,100000);state.Reset();
        Check(state.Candidate("coast",100001)=="coast","new settings reset cooldown");
    }
    sealed class Pipe:IWallpaperPipe
    {
        public Action PageChanged{get;set;}
        public bool Running{get{return true;}}
        public int ClientId{get{return 8;}}
        public volatile string first,second;
        public volatile bool change;
        public volatile int calls,firstWrites;
        public void Dispose(){}
        static object Param(object parameters,string name){return parameters.GetType().GetProperty(name).GetValue(parameters,null);}
        public Row Call(string method,object parameters,string session,CancellationToken cancel)
        {
            cancel.ThrowIfCancellationRequested();
            switch(method){
                case "Target.getTargets":return new Row{{"targetInfos",new[]{
                    new Row{{"type","page"},{"url","app://-/index.html"},{"targetId","1"}},
                    new Row{{"type","page"},{"url","app://-/index.html"},{"targetId","2"}}}}};
                case "Target.attachToTarget":return new Row{{"sessionId",Param(parameters,"targetId")}};
                case "Page.getFrameTree":return new Row{{"frameTree",new Row{{"frame",
                    new Row{{"id","f"+session},{"loaderId","l"},{"url","app://-/index.html"}}}}}};
                case "Page.createIsolatedWorld":return new Row{{"executionContextId",Int32.Parse(session)}};
                case "Runtime.evaluate":
                    string expression=(string)Param(parameters,"expression");
                    if(expression==ThemeAutomation.ProjectProbe){
                        calls++;
                        return new Row{{"result",new Row{{"value",session=="1"&&!change?@"D:\Example\Design":null}}}};
                    }
                    if(expression.StartsWith("globalThis.__codexDragonWallpaper?.layout"))
                        return new Row{{"result",new Row{{"value",new Row{{"ChatPainted",true}}}}}};
                    if(expression.Contains("Object.assign(")){
                        if(session=="1"){firstWrites++;first=expression;}else second=expression;
                    }
                    break;
            }
            return new Row();
        }
    }
    static void RetryProject(string folder,Opt baseline,ThemeLibrary.Entry item)
    {
        var local=baseline.Copy();
        var rules=new ThemeAutomation();
        rules.Bind(@"D:\Example\Design","#"+item.Id);
        local.LocalPlan=rules.Pack();
        string path=Directory.GetFiles(item.Folder,item.Id+".*.dragon").Single();
        var pipe=new Pipe();
        int elapsed=0;
        using(var session=new WallpaperSession(DragonContext.StillPath,folder,()=>pipe,()=>Volatile.Read(ref elapsed))){
            using(var held=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.None)){
                session.Update(local);session.Launch();
                Check(SpinWait.SpinUntil(()=>pipe.first!=null&&pipe.second!=null,9000),"busy project loaded fallback");
                Check(pipe.first.Contains("\"motif\":\"voyage\""),"fallback uses base theme");
            }
            Volatile.Write(ref elapsed,ThemeActivation.RetryMs-1);
            int calls=pipe.calls;pipe.PageChanged();
            Check(SpinWait.SpinUntil(()=>pipe.calls>=calls+2,9000)&&pipe.firstWrites==1,"no repeated load or repaint during cooldown");
            Volatile.Write(ref elapsed,ThemeActivation.RetryMs);pipe.PageChanged();
            Check(SpinWait.SpinUntil(()=>pipe.first.Contains("\"motif\":\"radio\""),9000),"unlocked project recovers without settings change");
            Check(pipe.firstWrites==2&&pipe.second.Contains("\"motif\":\"voyage\""),"retry isolated to failed page");
        }
    }
    static void DeleteRules(string folder)
    {
        var archive=new ChatWallpaper(folder,DragonContext.StillPath);
        var look=archive.Read(new DragonContext.Preferences());
        DragonStudio.ApplyPreset(look,"soft","off");
        archive.Save(look);
        var window=new DragonStudio(archive,look,()=>"测试",(h,v)=>{},new ClientColors(Path.Combine(folder,"offline.toml")));
        window.ExerciseSoft(Check);window.Close();
        var entry=archive.Library.Save("待清理",look);
        string gone="#"+entry.Id;
        var plan=new ThemeAutomation{Mode="daily",OnlyFavorites=true,DayKey=gone,NightKey=gone,Pinned=@"D:\Example"};
        plan.Bind(plan.Pinned,gone);plan.Bind(@"D:\Stable","mint");
        plan.Stars.Add(gone);plan.Stars.Add("lunasol");plan.Recent.Add(gone);
        look.LocalProfiles="{}";look.LibraryId=entry.Id;
        plan.Push(look,"原主题",DateTime.Now);
        string previous=plan.Pack();
        Check(plan.History.Single().Look.LocalProfiles==null&&look.LocalProfiles=="{}","history excludes resident day/night map");
        Check(plan.Missing(archive.Library.List()).Length==0,"existing item still linked");
        var swap=ThemeAutomation.Unpack(previous);
        Check(swap.Retire(gone,"lunasol") && swap.DayKey=="lunasol"&&swap.NightKey=="lunasol"&&
            swap.Pinned!=null&&swap.Match(swap.Pinned)=="lunasol"&&swap.Stars.Single()=="lunasol"&&swap.Recent.Count==0,
            "retarget pinned project, clock and favorites without duplicating");
        archive.Library.Delete(entry);
        try{ThemeAutomation.Overlay(look,gone,archive.Library);Check(false,"removed overlay should throw");}
        catch(ThemeAutomation.RemovedTheme removed){
            var runtime=ThemeAutomation.Unpack(previous);
            runtime.Stars.Add("#"+Guid.NewGuid().ToString("N"));
            Check(runtime.RepairMissing(removed.Available)==2&&runtime.Resolve(DateTime.Now,0,null)=="lunasol",
                "one successful inventory retires every missing candidate");
        }
        var active=ThemeAutomation.Unpack(previous);
        active.CheckProjects(archive.Library);
        Check(active.Pinned==null&&active.Projects.Count==1&&active.Match(@"D:\Stable")=="mint","stale pin cannot block other projects");
        Check(active.Resolve(DateTime.Now,0,null)=="lunasol"&&active.DayKey=="coast"&&active.NightKey=="radio",
            "stale rule yields to valid rotation");
        Check(plan.Pack()==previous&&active.History.Single().Look.LibraryId==entry.Id,"runtime skip leaves original and history intact");
        Check(plan.RepairMissing(archive.Library.List())==1&&!plan.References(gone)&&plan.RepairMissing(archive.Library.List())==0,
            "durable cleanup is idempotent");
        var blocked=Path.Combine(folder,"blocked");
        Directory.CreateDirectory(blocked);
        File.WriteAllText(Path.Combine(blocked,"themes"),"unreadable");
        var pending=ThemeAutomation.Unpack(previous);
        pending.CheckProjects(new ChatWallpaper(blocked,DragonContext.StillPath).Library);
        Check(pending.Pinned!=null&&pending.Match(pending.Pinned)==gone,"unavailable library does not retire a rule");
    }
    static void Integration(string folder)
    {
        var eye=DragonContext.StillPath;
        var store=new ChatWallpaper(folder,eye);
        var baseline=store.Read(new DragonContext.Preferences());
        baseline.DarkStudio=true;
        DragonStudio.ApplyPreset(baseline,"coast","full");store.Save(baseline);
        var previous=baseline.Image;
        var studio=new DragonStudio(store,baseline,()=>"测试",(h,o)=>{},new ClientColors(Path.Combine(folder,"offline.toml")));
        Render(studio,null);studio.ExercisePlan(Check,Render);
        var current=store.Read(new DragonContext.Preferences());
        var plan=ThemeAutomation.Unpack(current.LocalPlan);
        Check(plan.Stars.Contains("radio")&&plan.History[0].Look.Image==previous&&plan.Projects.Count==2,"saved complete plan");
        Check(!plan.Recent.Contains("bug"),"undone preview excluded from saved recents");
        var file=Path.Combine(folder,"test.dragon");
        ThemeFile.Write(file,current);
        Check(!File.ReadAllText(file).Contains("Example")&&ThemeFile.Read(file,store).LocalPlan==null,"no plan in export");
        var chosen=store.Library.Save("只读示例",current);
        var manual=baseline.Copy();manual.AudioMode="mute";manual.Companion="off";manual.Energy="save";
        var overlay=ThemeAutomation.Overlay(manual,"#"+chosen.Id,store.Library);
        Check(overlay.Motif=="radio"&&overlay.AudioMode=="mute"&&overlay.Energy=="save"&&overlay.Companion=="off"&&
            manual.Image==previous,"overlay and local preferences");
        string active=store.CacheImage(DragonStudio.ArtPath("mint"));
        string pending=store.CacheImage(DragonStudio.ArtPath("bloom"));
        ThemeAutomation.ActiveMedia=new[]{active};
        ThemeAutomation.PendingMedia=new[]{pending};
        store.CleanCache(current,current,true);
        Check(File.Exists(active)&&File.Exists(pending),"active and pending overlays protected");
        ThemeAutomation.ActiveMedia=ThemeAutomation.PendingMedia=null;
        store.CleanCache(current,current,true);
        Check(!File.Exists(active)&&!File.Exists(pending),"inactive overlays reclaimable");
        RetryProject(folder,baseline,chosen);
        store.Library.Delete(chosen);
        var pipe=new Pipe();
        using(var session=new WallpaperSession(eye,folder,()=>pipe)){
            session.Update(current);session.Launch();
            Check(SpinWait.SpinUntil(()=>pipe.first!=null&&pipe.second!=null,9000),"dual workspace");
            Check(pipe.first.Contains("\"motif\":\"soda\"")&&pipe.second.Contains("\"motif\":\"radio\""),"independent pages");
            Check(!pipe.first.Contains("Example")&&!pipe.second.Contains("Example"),"no path in payload");
            session.Update(new Opt{Enabled=false,NativeLaunch=true});
            Check(SpinWait.SpinUntil(()=>pipe.first.Contains("\"chat\":{\"enabled\":false")&&pipe.second.Contains("\"chat\":{\"enabled\":false"),9000),"focus hides bound pages");
            session.Update(current);
            Check(SpinWait.SpinUntil(()=>pipe.first.Contains("\"motif\":\"soda\"")&&pipe.second.Contains("\"motif\":\"radio\""),9000),"focus release restores projects");
            pipe.change=true;pipe.PageChanged();
            Check(SpinWait.SpinUntil(()=>pipe.first.Contains("\"motif\":\"radio\""),9000),"page returns to base");
        }
        var saved=store.Read(new DragonContext.Preferences());
        // Move the backup forward without changing the selected preset.
        store.Save(saved);
        store.CleanCache(saved,saved,true);
        Check(File.Exists(previous),"history survives cache cleaning beyond backup");
        studio=new DragonStudio(store,saved,()=>"测试",(h,o)=>{},new ClientColors(Path.Combine(folder,"offline.toml")));
        Render(studio,null);studio.ExerciseRevert(Check,Render);
        Check(ThemeAutomation.Unpack(studio.Result.LocalPlan).History.Count==2&&studio.Result.Image==previous,"history committed");
        studio=new DragonStudio(store,store.Read(new DragonContext.Preferences()),()=>"测试",(h,o)=>{},new ClientColors(Path.Combine(folder,"offline.toml")));
        studio.ExerciseImport(ThemeFile.Read(file,store),Check);
        plan=ThemeAutomation.Unpack(store.Read(new DragonContext.Preferences()).LocalPlan);
        Check(plan.Mode=="clock"&&plan.History.Count==3&&plan.Projects.Count==2&&plan.Stars.Count==2,"import preserves local plan");
    }
    [STAThread]static int Main()
    {
        Directory.CreateDirectory(output);
        string folder=Path.Combine(output,Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try{
            Schedule();DeleteRules(Path.Combine(folder,"retire"));Integration(folder);
            Console.WriteLine("PASS "+n+" automation checks: calendar, favorites, workspace isolation, overlay, history, WPF.");
            return 0;
        }catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
        finally{Directory.Delete(folder,true);}
    }
}
