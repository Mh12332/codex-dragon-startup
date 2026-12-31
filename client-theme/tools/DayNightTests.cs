using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Opt=ChatWallpaper.Options;

sealed partial class DragonStudio
{
    internal string InspectLocalKey(){return LocalKey(o);}
    internal bool IsPending{get{return Dirty;}}
    internal void SetDraftProfiles(string profiles){o.LocalProfiles=profiles;Refresh();}
    internal void ChangeIntroAndAudio(){
        o.IntroMode=o.IntroMode=="off"?"full":"off";
        o.AudioMode=o.AudioMode=="mute"?"all":"mute";o.Voice=31;o.Music=39;
        o.ShortenRepeats=!o.ShortenRepeats;o.RepeatMinutes=8;
        Refresh();
    }
    internal void TestApply(){Commit();}
    internal void TestUndo(){StagePrevious();}
    internal void TestCancel(){
        undo.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
        if(Dirty)throw new InvalidOperationException("Undo did not discard day/night changes");
        Close();
    }
    internal void SwitchTo(string key){ResetVisual(key);}
    internal Opt Displayed(){return DisplayedLook();}
    internal void OpenReading(){Build(8);}
    internal void AdjustReading(){o.LongRead=true;o.CodeGuard=true;o.BoostMuted=true;o.MotionPolicy="still";Build(8);}
}
static class DayNightTests
{
    static int count;
    static string root;
    static void Check(bool pass,string why){
        if(!pass)throw new Exception("Day/night: "+why);count++;
    }
    static IEnumerable<T> Find<T>(DependencyObject root) where T:DependencyObject{
        if(root is T)yield return (T)root;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)
            foreach(var child in Find<T>(VisualTreeHelper.GetChild(root,i)))yield return child;
    }
    static void Click(FrameworkElement panel,string label){
        var btn=Find<Button>(panel).First(b=>label.Equals(b.Content)||AutomationProperties.GetName(b)==label);
        if(!btn.IsEnabled)throw new Exception(label+" disabled");
        btn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }
    static FrameworkElement Render(Window dialog,string name,int w,int h){
        var panel=(FrameworkElement)dialog.Content;
        var size=new Size(w,h);panel.Measure(size);panel.Arrange(new Rect(size));panel.UpdateLayout();
        var bmp=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
        bmp.Render(panel);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
        using(var f=File.Create(Path.Combine(root,name+".png")))png.Save(f);
        return panel;
    }
    [STAThread]static int Main(){
        try{Test();Console.WriteLine("PASS "+count+" local profiles, status, two-mode composer, reading, still, undo and theme privacy");return 0;}
        catch(Exception e){Console.WriteLine(e.GetType().Name+" "+e.Message);Console.WriteLine(e.StackTrace);return 1;}
    }
    static void Test(){
        root=Directory.CreateDirectory(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Dawn44")).FullName;
        string scratch=Directory.CreateDirectory(Path.Combine(root,Guid.NewGuid().ToString("N").Substring(0,7))).FullName;
        string config=Path.Combine(scratch,"local.toml");
        File.WriteAllText(config,"[desktop]\nappearanceTheme = 'dark'\n");
        var legacy=new DragonContext.Preferences();
        var path=DragonContext.StillPath;
        var store=new ChatWallpaper(scratch,path);
        var seed=store.Read(legacy);
        foreach(var key in DragonStudio.AutomaticKeys){
            var t=seed.Copy();DragonStudio.ApplyPreset(t,key,"off");
            Check(DayNight.Key(t)==key,key+" identity");
            var a=t.Copy();a.Reading=72;a.Strength=18;var b=t.Copy();b.Reading=81;b.Strength=51;
            t.LocalProfiles=DayNight.Write(null,key,a,b);
            Check(DayNight.Resolve(t,false).Strength==18&&DayNight.Resolve(t,true).Reading==81,key+" dual");
            Check(DayNight.Write(t.LocalProfiles,key,null,null)==null,key+" revert");
        }
        DragonStudio.ApplyPreset(seed,"lunasol","off");seed.Energy="quality";
        store.Save(seed);
        var colors=new ClientColors(config,scratch);
        var studio=new DragonStudio(store,seed,()=>"聊天壁纸已连接", (h,o)=>{},colors);
        studio.Live=()=>new DragonStudio.LiveLook{Source="手动",Mode="dark",Dark=true,Reason="playing",Connected="聊天壁纸已连接"};
        studio.Build(0);
        var home=Render(studio,"studio44",1200,752);
        Check(Find<Button>(home).Any(b=>AutomationProperties.GetName(b)=="当前运行状态"),"live");
        studio.Live=()=>new DragonStudio.LiveLook{Source="工作区",Mode="dark",Dark=true,PageMode="light",Reason="unavailable"};
        studio.RefreshLive();
        Check(Find<TextBlock>(home).Any(t=>t.Text.Contains("浅色")&&t.Text.Contains("已显示封面")),"page color and failed motion in footer");
        Render(studio,"compact",875,552);
        string local=null;var sheet=studio.PairSheet("lunasol",s=>local=s);
        var body=Render(sheet,"daynight44",1140,722);
        Check(Find<StudioPreview>(body).Count(p=>p.Visibility==Visibility.Visible)==2,"both");
        Click(body,"调整日间");
        Find<Slider>(body).First(s=>AutomationProperties.GetName(s)=="日间壁纸可见度").Value=23;
        Click(body,"调整夜间");
        Find<Slider>(body).First(s=>AutomationProperties.GetName(s)=="夜间壁纸可见度").Value=46;
        Render(sheet,"daynight44",1140,722);
        Render(sheet,"compact-pair",645,620);
        Check(Find<Button>(body).Any(b=>"按住对照".Equals(b.Content)&&b.Visibility==Visibility.Visible),"hold");
        Check(!colors.Dirty&&!studio.IsPending&&local==null,"pair is independent");
        Click(body,"保留到草稿");
        Check(local!=null&&File.ReadAllText(config).Contains("'dark'")&&!colors.Dirty,"save to draft only");
        sheet.Close();
        studio.SetDraftProfiles(local);
        Check(studio.IsPending&&studio.Displayed().Strength==46,"night preview");
        studio.SwitchTo("pixel");Check(studio.InspectLocalKey()=="pixel","switch");
        studio.SwitchTo("lunasol");Check(studio.Displayed().Strength==46,"return");
        studio.OpenReading();studio.AdjustReading();Render(studio,"reading",1180,720);
        Check(studio.Displayed().Reading>=90&&studio.Displayed().ReadWidth>=72,"long read");
        studio.TestApply();var loaded=store.Read(legacy);
        Check(loaded.LocalProfiles==local&&loaded.Policy=="still"&&loaded.CodeGuard&&loaded.BoostMuted&&loaded.LongRead,"stored");
        var originalStrength=loaded.Strength;
        using(var session=new WallpaperSession(path,scratch)){
            foreach(var dark in new[]{true,false}){
                loaded.DarkStudio=dark;
                var p=session.Prepare(loaded,13);
                Check(p.Error==null&&p.Payload.Contains("\"motionPolicy\":\"still\"")&&p.Payload.Contains("\"still\":true")
                    &&p.Payload.Contains("\"strength\":"+(dark?46:23))&&p.Payload.Contains("\"boostMuted\":true")&&p.Payload.Contains("\"codeGuard\":true")
                    &&p.Payload.Contains("\"longRead\":true"),"profile and policy payload");
                Check(loaded.Strength==originalStrength,"base unchanged");
                Check(p.Payload.Contains("\"schemes\":{\"light\":[23,")&&p.Payload.Contains("\"dark\":[46,")
                    &&!p.Payload.Contains("lunasol-"),"active pair sent without identifiers");
            }
            var scheduled=ThemeAutomation.Overlay(loaded,"astra",null);
            Check(session.Prepare(scheduled,14).Payload.Contains("\"schemes\":null"),"unrelated scheme is private");
            var active=scheduled.Copy();active.SidebarMode="orbit";
            Check(WallpaperSession.ConnectionLabel(active,true,true,false)=="星轨观测仪已挂载","active orbit label");
            active.SidebarMode="shared";
            Check(WallpaperSession.ConnectionLabel(active,true,true,false)=="聊天壁纸已连接","active project label");
            Check(scheduled.Policy=="still"&&scheduled.LongRead&&session.Prepare(scheduled,14).Payload.Contains("\"still\":true"),"overlay");
        }
        var file=Path.Combine(scratch,"test.dragon");ThemeFile.Write(file,loaded);
        var portable=ThemeFile.Read(file,store);
        Check(portable.LocalProfiles==null&&portable.Policy=="theme"&&!portable.LongRead&&!portable.CodeGuard&&!portable.BoostMuted,"no machine options in package");
        var fresh=new DragonStudio(store,loaded,()=>"offline",(h,o)=>{},new ClientColors(config,scratch));
        fresh.TestUndo();Check(fresh.IsPending&&!fresh.Displayed().LongRead,"undo staged");
        fresh.TestApply();var back=store.Read(legacy);
        Check(back.Policy=="theme"&&back.LocalProfiles==null&&back.Strength==seed.Strength,"restored");
        var named=back.Copy();named.LibraryId=store.Library.Save("夜读副本",named).Id;
        Check(DayNight.Key(named)=="#"+named.LibraryId,"library key");
        var pair=back.Copy();pair.Strength=9;
        named.LocalProfiles=DayNight.Write(local,DayNight.Key(named),null,pair);
        Check(DayNight.Resolve(named,true).Strength==9,"independent saved copy");
        store.Save(named);
        var toggled=DragonContext.SaveIntroToggle(store,named);
        var reopened=store.Read(legacy);
        Check(toggled.IntroMode!=named.IntroMode&&reopened.IntroMode==toggled.IntroMode&&reopened.LibraryId==named.LibraryId
            && DayNight.Resolve(reopened,true).Strength==9,"tray intro keeps saved scheme");
        string undo;
        var restored=store.PreviousRevision(out undo);
        Check(restored.LibraryId==named.LibraryId&&restored.IntroMode==named.IntroMode&&undo=="","tray intro undo");
        var extra=new DragonStudio(store,reopened,()=>"offline",(h,o)=>{},new ClientColors(config,scratch));
        extra.Build(4);
        extra.ChangeIntroAndAudio();
        Check(extra.IsPending&&extra.InspectLocalKey()=="#"+named.LibraryId,"intro and audio edits keep saved scheme");
        extra.TestApply();
        var afterAudio=store.Read(legacy);
        Check(afterAudio.Voice==31&&afterAudio.LibraryId==named.LibraryId&&DayNight.Resolve(afterAudio,true).Strength==9,"intro and audio saved independently");
        var reopening=new DragonStudio(store,afterAudio,()=>"offline",(h,o)=>{},new ClientColors(config,scratch));
        using(var writer=new FileStream(Path.Combine(scratch,"themes",".library.lock"),FileMode.CreateNew,FileAccess.Write,FileShare.None,1,FileOptions.DeleteOnClose)){
            bool rejected=false;
            try{reopening.TestUndo();}catch(IOException){rejected=true;}
            Check(rejected&&!reopening.IsPending&&reopening.InspectLocalKey()=="#"+named.LibraryId,"locked shelf does not detach or stage a partial undo");
        }
        reopening.TestUndo();
        Check(reopening.IsPending&&reopening.InspectLocalKey()=="#"+named.LibraryId,"undo in editor preserves saved scheme");
        reopening.TestCancel();
        named.LibraryId=null;Check(DayNight.Resolve(named,true).Strength==46,"same art separate identity");
        named.Frost=31;Check(DayNight.Resolve(named,true).Frost==31,"sidebar frost is independent");
        named.LocalProfiles="{\"lunasol-\":[23]}";Check(DayNight.Resolve(named,true)==named,"short profile ignored");
        foreach(var bad in new[]{"{}","[]","null","true","[23,\"1\",30,10,100,50,50,100,0]","[23,1,30,10,100,50,50,100,87]"}){
            named.LocalProfiles="{\"other+\":"+bad+","+local.Substring(1);
            Check(!DayNight.Has(named.LocalProfiles,"other")&&DayNight.Resolve(named,true).Strength==46,"isolate invalid profile "+bad);
            named.LocalProfiles=DayNight.Write(named.LocalProfiles,"astra",pair,null);
            Check(DayNight.Resolve(named,true).Strength==46,"repair preserves sibling "+bad);
            Check(named.LocalProfiles.Contains("\"other+\":"+bad),"editing a different theme dropped "+bad);
            string missing="#"+Guid.NewGuid().ToString("N");
            var mixed=DayNight.Write(named.LocalProfiles,missing,pair,null);
            var cleaned=DayNight.CleanMissing(mixed,new System.Collections.Generic.HashSet<string>());
            Check(cleaned.Contains("\"other+\":"+bad)&&!DayNight.Has(cleaned,missing),"cleanup dropped unrelated invalid row "+bad);
        }
        named.LocalProfiles="{broken";Check(DayNight.Resolve(named,true)==named,"malformed fallback");
        bool refused=false;
        try{DayNight.Write(named.LocalProfiles,"astra",pair,null);}catch(InvalidOperationException){refused=true;}
        Check(refused,"do not silently overwrite unreadable scheme collection");
    }
}
