using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Forms=System.Windows.Forms;
using Opt=ChatWallpaper.Options;

// All controls are created off screen. Neither the tray nor the players are
// started. No calls to Show, Open (video), or Play are needed for this suite.
static class IntroChoiceTests
{
    static int count;
    internal static void Check(bool ok,string reason){
        if(!ok)throw new InvalidOperationException("Intro choice: "+reason);
        count++;
    }
    static object Field(object target,string key){
        return target.GetType().GetField(key,BindingFlags.NonPublic|BindingFlags.Instance).GetValue(target);
    }
    static void Media(bool first){
        string path=IntroFilms.Source(first);
        string folder=Path.GetDirectoryName(path);
        Check(IntroFilms.Available(first)&&(first?folder.EndsWith("FirstLight"):path==DragonContext.IntroPath),"movie location");
        Check(new FileInfo(path).Length==(first?22756449L:58215591L),"silent movie identity");
        using(var stream=typeof(DragonStudio).Assembly.GetManifestResourceStream(IntroFilms.Cover(first))){
            var frame=BitmapFrame.Create(stream,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
            Check(frame.PixelWidth==(first?1920:960)&&frame.PixelHeight==(first?1080:540),"film cover");
        }
        string[] stems={"intro-bgm.wav","intro-whoosh.wav","intro-voice-en.wav"};
        foreach(string stem in stems){
            using(var reader=new BinaryReader(File.OpenRead(Path.Combine(folder,stem)))){
                reader.BaseStream.Position=20;
                Check(reader.ReadUInt16()==1&&reader.ReadUInt16()==2&&reader.ReadUInt32()==48000,"PCM stereo 48 kHz");
                reader.BaseStream.Position=34;
                int bits=reader.ReadUInt16();
                Check(bits==(first?16:24)&&reader.BaseStream.Length==44+552000*2*bits/8,"11.5 second film stem");
            }
        }
        foreach(string sound in new[]{"all","music","mute"}){
            var value=new Opt{IntroMode="full",FirstLight=first,AudioMode=sound,Music=21,Effects=54,Voice=87};
            var intro=new VideoIntro(path,DragonContext.PortraitPath,DragonContext.StillPath,
                IntPtr.Zero,"full",sound,true,s=>{},value);
            try{
                Check(((Uri)Field(intro,"video")).LocalPath==path,"selected silent plate");
                var audio=Field(intro,"audio");
                if(sound=="mute"){Check(audio==null,"muted movie has no stem players");continue;}
                var group=(Array)Field(audio,"stems");
                for(int i=0;i<3;i++){
                    var player=(MediaPlayer)Field(group.GetValue(i),"Player");
                    if(i==2&&sound=="music")Check(player.Source==null,"music without voice");
                    else Check(player.Source!=null&&player.Source.LocalPath==Path.Combine(folder,stems[i])&&
                        Math.Abs(player.Volume-new[]{.21,.54,.87}[i])<.0001,"film-specific stem and gain "+stems[i]);
                }
            }finally{intro.Close();}
        }
    }
    static void Legacy(string folder){
        var prefs=new DragonContext.Preferences();
        var store=new ChatWallpaper(folder,DragonContext.StillPath);
        string film=Path.Combine(folder,"legacy.dragon"),local=Path.Combine(folder,"chat-wallpaper.json");
        foreach(string mode in new[]{"full","short","still","off"}){
            string json="{\"AppearanceVersion\":2,\"IntroMode\":\""+mode+"\",\"AudioMode\":\"all\",\"ShortenRepeats\":true,\"RepeatMinutes\":7}";
            File.WriteAllText(film,json);File.WriteAllText(local,json);
            foreach(var look in new[]{store.Read(prefs),ThemeFile.Read(film,store)}){
                Check(look.IntroMode==(mode=="full"?"full":"off")&&!look.FirstLight,"safe old mode "+mode);
                Check(look.RemovedIntroMode==(mode=="short"||mode=="still"),"migration hint "+mode);
                Check(look.ShortenRepeats&&look.RepeatMinutes==7,"legacy repeat settings retained");
            }
            Check(File.ReadAllText(local)==json&&File.ReadAllText(film)==json,"no implicit migration write");
        }
        File.WriteAllText(local,"{\"NativeLaunch\":true,\"IntroMode\":\"off\",\"IntroBeforeNative\":\"short\"}");
        var old=store.Read(prefs);
        DragonStudio.ApplyPreset(old,"eye",old.IntroMode);
        Check(old.IntroMode=="off","old suspended short cannot turn into a movie");
    }
    static void Runtime(Opt look){
        var now=DateTime.UtcNow;
        var schedule=new IntroSchedule(now);
        var handle=new IntPtr(37);
        for(int k=0;k<2;k++){
            long t=2000*k;
            if(k==1)Check(schedule.Request(t,true,false,now),"repeat accepted");
            Check(schedule.Observe(t,now,handle,false,true,false,look)==null,"settle");
            Check(schedule.Observe(t+170,now,handle,false,true,false,look)=="full","automatic and repeat full");
            schedule.Completed();
        }
        var off=look.Copy();IntroFilms.Choose(off,"off");
        var quiet=new IntroSchedule(now);
        Check(quiet.Observe(0,now,handle,false,true,false,off)==null&&!quiet.Pending,"off at startup");
        var demo=IntroFilms.Create(IntPtr.Zero,off,true,s=>{});
        try{
            bool animate=SystemParameters.ClientAreaAnimation;
            Check((string)Field(demo,"mode")==IntroFilms.PlaybackMode(animate),"preview respects motion settings");
            if(animate)Check(((Uri)Field(demo,"video")).LocalPath==IntroFilms.Source(look.FirstLight),"disabled preview remembers choice");
            else Check(Field(demo,"audio")==null&&Field(demo,"video")==null,"reduced motion silent");
        }finally{demo.Close();}
    }
    static void Run(string root){
        Check(IntroFilms.PlaybackMode(false)=="still"&&IntroFilms.PlaybackMode(true)=="full","system fallback");
        Media(false);Media(true);
        Legacy(Directory.CreateDirectory(Path.Combine(root,"legacy")).FullName);
        string config=Path.Combine(root,"desktop.toml");
        File.WriteAllText(config,"[desktop]\nappearanceTheme='dark'\n");
        var prefs=new DragonContext.Preferences();
        var store=new ChatWallpaper(root,DragonContext.StillPath);
        var start=store.Read(prefs);
        start.AppearanceVersion=2;start.IntroMode="full";start.AudioMode="mute";
        start.ShortenRepeats=true;start.RepeatMinutes=17;
        DragonStudio.ApplyPreset(start,"eye","full");
        store.Save(start);
        var previews=new List<Opt>();
        var applied=new List<Opt>();
        var studio=new DragonStudio(store,start,()=>"隔离预览",(h,o)=>previews.Add(o),new ClientColors(config,root));
        studio.ApplySaved=applied.Add;
        studio.CheckIntroChoices(previews,applied);
        studio.Close();
        var saved=store.Read(prefs);
        Check(saved.FirstLight&&saved.IntroMode=="full"&&saved.AudioMode=="mute","saved First Light");
        Runtime(saved);Runtime(start);
        var off=DragonContext.SaveIntroToggle(store,saved);
        Check(off.FirstLight&&off.IntroMode=="off","toggle off remembers film");
        var resumed=DragonContext.SaveIntroToggle(store,off);
        Check(resumed.FirstLight&&resumed.IntroMode=="full","toggle resumes selected film");
        var suspended=resumed.Copy();
        DragonStudio.ApplyPreset(suspended,"native","full");
        DragonStudio.ApplyPreset(suspended,"eye","off");
        Check(suspended.FirstLight&&suspended.IntroMode=="full","native recovery");
        string file=Path.Combine(root,"first.dragon");
        ThemeFile.Write(file,saved);
        var imported=ThemeFile.Read(file,store);
        Check(imported.FirstLight&&imported.IntroMode=="full"&&imported.ShortenRepeats&&imported.RepeatMinutes==17,"portable choice and legacy metadata");
        Check(!File.ReadAllText(file).Contains("intro-plate.mp4"),"film selection carries no paths");
        var entry=store.Library.Save("First Light",imported);
        Check(store.Library.Load(entry).FirstLight,"personal collection retains choice");
        Check(!ThemeAutomation.Overlay(start,"#"+entry.Id,store.Library).FirstLight,"scheduled theme cannot replace chosen film");
        Check(ThemeAutomation.Overlay(saved,"eye",store.Library).FirstLight,"builtin rotation retains film");
        store.TestLegacyIntroDialog(start);
        int clicks=0;
        using(var menu=new DragonMenu(()=>{},page=>{},()=>clicks++,()=>{},()=>{})){
            foreach(bool first in new[]{false,true}){
                menu.UpdateState(true,false,"full",first);
                var item=menu.Items.OfType<Forms.ToolStripMenuItem>().Single(x=>(x.AccessibleName??"").StartsWith("预览片头"));
                Check(item.AccessibleName.Contains(IntroFilms.Title(first)),"tray preview label");
                item.PerformClick();
            }
            Check(clicks==2,"one click tray preview");
        }
    }
    [STAThread] static int Main(){
        var temp=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"DragonFilms-"+Guid.NewGuid().ToString("N")));
        try{
            Run(temp.FullName);
            Console.WriteLine("PASS "+count+" film selection, paired stems, launch, preview, saves, legacy modes and portable themes");
            return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
        finally{temp.Delete(true);}
    }
}

sealed partial class DragonStudio
{
    internal void CheckIntroChoices(List<Opt> previews,List<Opt> applied){
        Action<bool,string> check=IntroChoiceTests.Check;
        Build(4);
        Action<string> pick=label=>{
            var button=settings.Children.OfType<Panel>().SelectMany(p=>p.Children.OfType<Button>()).Single(b=>label.Equals(b.Content));
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        };
        var cover=filmCover;
        pick("First Light");
        check(o.FirstLight&&!initial.FirstLight&&Dirty&&save.IsEnabled&&!ReferenceEquals(cover,filmCover),"pick and refresh cover");
        check(DraftLines().Any(line=>line.Contains("First Light")),"save preview");
        PlayPreview();
        pick("超新星");
        check(!Dirty&&previews.Single().FirstLight&&!o.FirstLight&&applied.Count==0,"preview independent of next edits");
        pick("First Light");
        Commit();
        check(applied.Single().FirstLight&&page==4&&!Dirty,"save in place");
        pick("关闭");
        PlayPreview();
        check(previews.Last().FirstLight&&o.IntroMode=="off"&&applied[0].IntroMode=="full","off keeps one-shot preview");
        Commit();
        check(applied[1].IntroMode=="off"&&!Dirty,"disabled preference applied");
        pick("First Light");
        Commit();
        check(applied.Count==3&&applied[2].FirstLight&&applied[2].IntroMode=="full","enabled again");
    }
}

sealed partial class ChatWallpaper
{
    internal void TestLegacyIntroDialog(Options look){
        var draft=look.Copy();
        Options demo=null;
        using(var dialog=new SettingsDialog(draft,defaultImage,ReadMetrics,()=>"test",(h,v)=>demo=v,remove=>"")){
            var panel=dialog.Controls.OfType<Forms.TableLayoutPanel>().Single().Controls.OfType<Forms.TabControl>().Single()
                .TabPages[0].Controls.OfType<Forms.FlowLayoutPanel>().Single();
            var controls=panel.Controls.Cast<Forms.Control>().SelectMany(row=>row.Controls.Cast<Forms.Control>()).ToArray();
            var choice=controls.OfType<Forms.ComboBox>().Single(c=>c.Items.Contains("First Light"));
            IntroChoiceTests.Check(choice.Items.Count==3,"three legacy choices");
            choice.SelectedIndex=1;
            var preview=controls.OfType<Forms.Button>().Single(b=>b.Text=="预览一次");
            typeof(Forms.Button).GetMethod("OnClick",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(preview,new object[]{EventArgs.Empty});
            IntroChoiceTests.Check(demo!=null&&demo.FirstLight&&!look.FirstLight,"legacy preview uses draft");
        }
    }
}
