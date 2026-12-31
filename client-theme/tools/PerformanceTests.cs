using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Opt=ChatWallpaper.Options;

sealed partial class DragonStudio
{
    internal bool PerfDirty{get{return Dirty;}}
    internal string PerfId{get{return CurrentLibraryId;}}
    internal void PerfClose(){
        if(Dirty)undo.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
        if(Dirty)throw new InvalidOperationException("Undo did not discard performance changes");
        Close();
    }
    internal void PerfCommit(){Commit();}
    internal void PerfBuild(){Build(OptimizePage);}
    internal void PerfMode(bool dark){ToggleClientMode(dark);Build(OptimizePage);}
    internal void PerfToggleRail(){ToggleNavigation();}
}

static class PerformanceTests
{
    static int count;
    static string root;
    static void Check(bool valid,string why){
        if(!valid)throw new Exception("4.5: "+why);
        count++;
    }
    static IEnumerable<T> All<T>(DependencyObject node) where T:DependencyObject{
        if(node is T)yield return (T)node;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++)
            foreach(var item in All<T>(VisualTreeHelper.GetChild(node,i)))yield return item;
    }
    static FrameworkElement Draw(DragonStudio studio,int w,int h,string name){
        var rootPanel=(FrameworkElement)studio.Content;
        var size=new Size(w,h);
        rootPanel.Measure(size);rootPanel.Arrange(new Rect(size));rootPanel.UpdateLayout();
        if(name!=null){
            var bmp=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);bmp.Render(rootPanel);
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
            using(var f=File.Create(Path.Combine(root,name+".png")))png.Save(f);
        }
        return rootPanel;
    }
    static Button Find(FrameworkElement rootPanel,string title){
        return All<Button>(rootPanel).First(b=>AutomationProperties.GetName(b)==title||title.Equals(b.Content));
    }
    static void Click(FrameworkElement panel,string title){
        var b=Find(panel,title);Check(b.IsEnabled,"disabled "+title);
        b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }
    static Dictionary<string,object> Metric(object videos,object ms,bool playing,bool visible){
        return new Dictionary<string,object>{{"DragonVideos",videos},{"DragonVisible",visible},{"DragonPlaying",playing},
            {"DragonFocused",true},{"DragonPaintMs",ms},{"MotionReason","playing"},{"ChatWidth",783}};
    }
    static void TestMeter(){
        long second=Stopwatch.Frequency;
        var meter=new DragonPerformanceMeter();
        meter.Begin(0);meter.Editing(true,second/2);
        var a=new DragonPageSample();
        var reply=Metric(1,2.3,true,true);a.Include(reply,true,true,second);
        Check(reply.Count==2&&reply.ContainsKey("ChatWidth")&&reply.ContainsKey("MotionReason"),"remove transient data");
        meter.Report(a);
        Check(meter.Latest.FirstMs==1000&&meter.Latest.ApplyMs<0,"startup measured once");
        meter.Editing(true,second*2);
        Check(meter.Latest.Sample==null,"old count cleared");
        var b=new DragonPageSample();
        b.Include(Metric(1,1.7,true,false),true,true,second*3);
        b.Include(Metric(0,3.8,true,true),true,true,second*4);
        b.Include(Metric(1,0.6m,true,true),true,false,second*5);
        b.Include(Metric(1,13.1,true,true),false,false,second*6);
        meter.Report(b);
        Check(meter.Latest.FirstMs==1000&&meter.Latest.ApplyMs==1000,"measure first page, not last");
        Check(b.Videos==2&&b.Visible==2&&b.Playing==1&&b.Pages==3&&b.PaintMs==3.8,"no double counting, selected timing");
        Check(b.BackgroundVideos==1&&b.BackgroundPlaying==0,"hidden videos retained, not playing");
        var side=Metric(1,1.2,true,true);side["DragonFocused"]=false;
        var unfocused=new DragonPageSample();unfocused.Include(side,true,true,101);
        Check(unfocused.BackgroundVideos==1&&unfocused.BackgroundPlaying==1,"nonfocused visible video");
        foreach(int count in new[]{0,1,2}){
            var both=Metric(2,1.6,count>0,true);both["DragonFocused"]=false;both["DragonPlayingCount"]=count;
            var pair=new DragonPageSample();pair.Include(both,true,true,102);
            Check(pair.Pages==1&&pair.Videos==2&&pair.Playing==count&&pair.BackgroundVideos==2&&
                pair.BackgroundPlaying==count&&!both.ContainsKey("DragonPlayingCount"),"independent film counters "+count);
        }
        var history=new MemoryTrace();
        for(int i=0;i<250;i++)history.Record(second*i,80000+i);
        Check(history.Count==61,"one minute history limit");
        history.Record(second*312,140000);history.Record(second*312,140000);
        Check(history.Count==1,"expire history after pause and skip duplicate timestamp");
        foreach(var bad in new object[]{null,true,-1,double.NaN,double.PositiveInfinity,"1",new object(),3.4,999}){
            var invalid=new DragonPageSample();invalid.Include(Metric(bad,0.5,true,true),true,true,123);
            Check(invalid.Pages==0&&invalid.Videos==0&&invalid.Playing==0,"bad sample");
        }
        var missing=new DragonPageSample();
        missing.Include(Metric(0,Double.NaN,false,true),true,true,543);
        Check(missing.PaintMs<0,"bad time");
        meter.Begin(second);Check(meter.Latest.Sample==null&&meter.Latest.FirstMs<0&&meter.Latest.ApplyMs<0,"relaunch resets");
    }
    static void TestWindows(){
        var scratch=Directory.CreateDirectory(Path.Combine(root,Guid.NewGuid().ToString("N").Substring(0,7))).FullName;
        string config=Path.Combine(scratch,"local.toml");
        File.WriteAllText(config,"[desktop]\nappearanceTheme = 'dark'\n");
        var legacy=new DragonContext.Preferences();
        var store=new ChatWallpaper(scratch,DragonContext.StillPath);
        var seed=store.Read(legacy);
        DragonStudio.ApplyPreset(seed,"lunasol","off");
        seed.Energy="auto";seed.LibraryId=store.Library.Save("观察室",seed).Id;
        var dim=seed.Copy();dim.Strength=19;
        seed.LocalProfiles=DayNight.Write(null,"#"+seed.LibraryId,dim,null);
        store.Save(seed);
        var ui=new DragonStudio(store,seed,()=>"未连接",(h,v)=>{},new ClientColors(config,scratch));
        var mock=new DragonPageSample();
        mock.Include(Metric(1,1.6,true,true),true,true,1);
        var view=new DragonStudio.LiveLook{Mode="dark",Dark=true,Reason="playing",Source="手动",StartupMs=370,
            Performance=new DragonPerformance(1359,61,mock)};
        ui.Live=()=>view;
        ui.PerfBuild();
        foreach(int w in new[]{1180,875,754,1350}){
            var panel=Draw(ui,w,w==875?550:w==754?494:750,"simulated-"+w);
            foreach(string name in new[]{"优化中心","阅读建议","主题体检","运行偏好 · 自动","运行偏好 · 精细","运行偏好 · 节能"}){
                var item=Find(panel,name);
                Check(item.ActualWidth>23&&item.ActualHeight>15,w+" layout "+name);
            }
            Check(!ui.PerfDirty,"opening and resizing does not edit");
            Check(All<TextBlock>(panel).Any(t=>t.Text.Contains("播放中 1 个")),"real video counters");
        }
        var rootPanel=Draw(ui,1180,750,null);
        view.Reason="buffering";mock.Playing=0;ui.RefreshLive();
        Check(All<TextBlock>(rootPanel).Any(t=>t.Text=="壁纸正在缓冲")&&
            All<TextBlock>(rootPanel).Any(t=>t.Text.Contains("播放中 0 个")),"buffering is not reported as playing");
        view.Performance=new DragonPerformance(1359,61,null);ui.RefreshLive();
        Check(!All<TextBlock>(rootPanel).Any(t=>t.Text.Contains("播放中 1 个")),"stale feedback cleared");
        view.Reason="quiet";ui.RefreshLive();
        Check(All<TextBlock>(rootPanel).Any(t=>t.Text=="临时关闭装饰"),"focus pause is not waiting for a reply");
        view.Reason="off";ui.RefreshLive();
        Check(All<TextBlock>(rootPanel).Any(t=>t.Text=="壁纸已关闭"),"disabled wallpaper");
        var toggle=All<CheckBox>(rootPanel).Single(c=>(c.Content as string??"").Contains("繁忙"));
        Click(rootPanel,"运行偏好 · 精细");
        Check(!toggle.IsEnabled&&ui.PerfDirty&&ui.PerfId==seed.LibraryId,"quality preference and retained named theme");
        Click(rootPanel,"运行偏好 · 节能");Check(!toggle.IsEnabled,"saving preference");
        Check(All<TextBlock>(rootPanel).Any(t=>t.Text.StartsWith("节能模式使用静态封面")),"power explanation in manual economy");
        Click(rootPanel,"运行偏好 · 自动");Check(toggle.IsEnabled&&!ui.PerfDirty,"return to starting state");
        toggle.IsChecked=false;toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(ui.PerfDirty&&ui.PerfId==seed.LibraryId,"opt-out in draft only");
        ui.PerfCommit();
        var saved=store.Read(legacy);
        Check(saved.DisableAdaptiveMotion&&saved.LibraryId==seed.LibraryId&&DayNight.Resolve(saved,false).Strength==19,"save and reload");
        var scheduled=ThemeAutomation.Overlay(saved,"astra",null);
        Check(scheduled.DisableAdaptiveMotion&&!scheduled.AllowAdaptive,"opt-out applies to other workspaces");
        string location=Path.Combine(scratch,"share.dragon");
        ThemeFile.Write(location,saved);
        Check(!ThemeFile.Read(location,store).DisableAdaptiveMotion,"local choice not exported");
        string token;
        Check(!store.PreviousRevision(out token).DisableAdaptiveMotion,"undo snapshot");
        using(var session=new WallpaperSession(DragonContext.StillPath,scratch)){
            for(int i=0;i<12;i++){
                var v=seed.Copy();v.Energy=new[]{"auto","save","quality"}[i%3];
                v.DisableAdaptiveMotion=(i&1)>0;v.MotionPolicy=i>=6?"still":"theme";
                var plan=session.Prepare(v,i);
                bool expected=v.Energy=="auto"&&!plan.Economy&&!v.DisableAdaptiveMotion&&i<6;
                Check(plan.Error==null&&plan.Payload.Contains("\"autoMotion\":"+(expected?"true":"false")),"policy "+i);
            }
        }
        var sample=StudioShowcase.Create((h,v)=>{});
        sample.PerfMode(true);Draw(sample,1190,762,"dark");
        sample.PerfMode(false);var light=Draw(sample,1190,762,"light");
        Check(!All<TextBlock>(light).Any(t=>t.Text.Contains("播放中 1 个")),"no fake telemetry in showcase");
        sample.PerfToggleRail();Draw(sample,875,550,"compact");
        sample.Build(0);Draw(sample,1190,762,"home");
        sample.Build(8);Draw(sample,1000,615,"chat");
        sample.Build(6);Draw(sample,1050,650,"diagnostics");
        sample.PerfBuild();Draw(sample,1060,686,null);
        sample.PerfClose();
    }
    [STAThread]static int Main(){
        try{
            root=Directory.CreateDirectory(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Studio45")).FullName;
            TestMeter();TestWindows();
            Console.WriteLine("PASS "+count+" performance, local opt-out, shell, timing, policy and recovery checks");return 0;
        }catch(Exception e){Console.WriteLine(e.GetType().Name+" "+e.Message);Console.WriteLine(e.StackTrace);return 1;}
    }
}
