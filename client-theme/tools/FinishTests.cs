using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Collections.Generic;
using Opt=ChatWallpaper.Options;

static class FinishTests {
    static readonly string[] Keys={"pudding","whale","friday","bug","soda","cat","office","enter","quest","roof"};
    static readonly string[] Titles={"深夜便利店","云端列车","星期五下班","BUG 捕获计划","夏日弹珠汽水","猫与键盘","龙娘事务所","无限回车","像素冒险家","黄昏天台"};
    static void Check(bool yes,string problem){if(!yes)throw new Exception(problem);}
    static IEnumerable<T> Find<T>(DependencyObject root) where T:DependencyObject{
        if(root is T)yield return (T)root;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)
            foreach(var node in Find<T>(VisualTreeHelper.GetChild(root,i)))yield return node;
    }
    static void View(DragonStudio win,string path,int width,int height){
        var root=(FrameworkElement)win.Content;
        var s=new Size(width,height);
        root.Measure(s);root.Arrange(new Rect(s));root.UpdateLayout();
        var b=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
        b.Render(root);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(b));
        using(var file=File.Create(path))png.Save(file);
    }
    static void CheckNativeIntro(string root){
        var folder=Path.Combine(root,"native");
        var prefs=new DragonContext.Preferences();
        var store=new ChatWallpaper(folder,DragonContext.StillPath);
        store.Read(prefs);
        foreach(var mode in new[]{"full","short","still","off"}){
            var look=new Opt{IntroMode=mode,AudioMode="mute",AppearanceVersion=2};
            DragonStudio.ApplyPreset(look,"native",mode);
            DragonStudio.ApplyPreset(look,"native","off");
            Check(look.IntroMode=="off"&&look.IntroBeforeNative==mode,"native suspension "+mode);
            store.Save(look);
            store=new ChatWallpaper(folder,DragonContext.StillPath);
            var reopened=store.Read(prefs);
            Check(reopened.IntroBeforeNative==mode,"native persistence "+mode);
            DragonStudio.ApplyPreset(reopened,"pudding",reopened.IntroMode);
            Check(!reopened.NativeLaunch&&reopened.IntroMode==mode&&reopened.IntroBeforeNative==null,"native resume "+mode);
            var previous=new ThemeAutomation();
            previous.Push(reopened,"preview",DateTime.Now);
            var legacy=look.Copy();legacy.IntroBeforeNative=null;legacy.LocalPlan=previous.Pack();
            DragonStudio.ApplyPreset(legacy,"pudding","off");
            Check(legacy.IntroMode==mode,"4.0.0 native history "+mode);
        }
        var manual=new Opt{IntroMode="off",AudioMode="mute",AppearanceVersion=2};
        DragonStudio.ApplyPreset(manual,"pudding","full");
        Check(manual.IntroMode=="off","explicitly disabled intro");
        var file=Path.Combine(root,"native.dragon");
        var native=new Opt{IntroMode="short",AudioMode="mute",AppearanceVersion=2};
        DragonStudio.ApplyPreset(native,"native","short");
        ThemeFile.Write(file,native);
        var json=File.ReadAllText(file);
        Check(!json.Contains("\"short\""),"private intro in exported theme");
        File.WriteAllText(file,json.Replace("\"IntroBeforeNative\":null","\"IntroBeforeNative\":\"still\""));
        var portable=ThemeFile.Read(file,store);
        Check(portable.IntroBeforeNative==null,"imported intro suspension");
        DragonStudio.ApplyPreset(portable,"pudding","off");
        Check(portable.IntroMode=="full","legacy native recovery without history");
        Console.WriteLine("PASS native intro persistence, history, explicit off and portable isolation");
    }
    [STAThread] static void Main(){
        var checks=AppDomain.CurrentDomain.BaseDirectory;
        string root=Directory.CreateDirectory(Path.Combine(checks,"finish-"+Guid.NewGuid().ToString("N"))).FullName;
        string output=Directory.CreateDirectory(Path.Combine(checks,"..","themes40")).FullName;
        try{
            CheckNativeIntro(root);
            var store=new ChatWallpaper(root,DragonContext.StillPath);
            store.Read(new DragonContext.Preferences());
            var o=new Opt{IntroMode="short",AudioMode="mute",AppearanceVersion=2};
            for(int i=0;i<Keys.Length;i++){
                DragonStudio.ApplyPreset(o,Keys[i],"short");
                Check(o.PortraitFrame&&o.Image.EndsWith("astra-"+Keys[i]+".png")&&o.StyleMessages,Keys[i]);
                var tone=DragonFinish.Extract(o.Image);Check(CrownArt.Hues.Contains(tone),"sampling");
                o.LocalPlan="private-workspace-name";
                string path=Path.Combine(output,Titles[i]+".dragon");
                ThemeFile.Write(path,o);
                var contents=File.ReadAllText(path);
                Check(!contents.Contains("private-workspace-name")&&!contents.Contains(@":\\"),"local metadata leak");
                var copy=ThemeFile.Read(path,store);
                Check(copy.LocalPlan==null&&ThemeFile.SameAsset(copy.Image,o.Image),"portable contents");
                copy.Image=o.Image;Check(o.SameAs(copy),"preset export");
                var item=store.Library.Save(Titles[i],copy);
                var loaded=store.Library.Load(item);loaded.Image=copy.Image;
                Check(copy.SameAs(loaded),"restore saved");
                store.Library.Delete(item);Check(File.Exists(path)&&!store.Library.List().Any(),"delete");
            }
            o.NavigationMotif="koi";o.MessageMotif="radio";o.HeaderMotif="sakura";o.ComposerMotif="soda";
            o.Energy="save";o.Companion="static";o.PixelTrim=true;o.ThemeIntro=true;
            o.ActivityPosition="right";o.TaskOverview=true;o.TaskToolOnly=true;o.TaskAlerts=false;
            o.LocalPlan=null;store.Save(o);
            var reload=store.Read(new DragonContext.Preferences());
            Check(o.SameAs(reload)&&DragonFinish.Economy(reload),"persistence");
            using(var session=new WallpaperSession(DragonContext.StillPath,root)){
                var p=session.Prepare(o,19);
                foreach(var key in new[]{"navigationMotif","messageMotif","headerMotif","composerMotif","taskOverview","economy","pixel"})
                    Check(p.Payload.Contains(key),key);
                Check(!p.Payload.Contains("companion")&&!p.Payload.Contains("activityPosition")&&!p.Payload.Contains("taskOnly"),"no visible task tool");
            }
            var invalid=o.Copy();invalid.HeaderMotif="invalid";invalid.Energy="invalid";invalid.Companion="invalid";
            ThemeFile.Normalize(invalid);
            Check(invalid.HeaderMotif==null&&invalid.Energy=="auto"&&invalid.Companion=="off","malformed options");
            invalid.ActivityPosition="arbitrary";ThemeFile.Normalize(invalid);
            Check(invalid.ActivityPosition=="auto","fallback position");
            var portable=Path.Combine(root,"task-status.dragon");
            ThemeFile.Write(portable,o);
            var isolated=ThemeFile.Read(portable,store);
            Check(!isolated.TaskOverview&&!isolated.TaskToolOnly&&isolated.TaskAlerts,"local consent not portable");
            File.WriteAllText(portable,"{\"AppearanceVersion\":2,\"IntroMode\":\"full\",\"AudioMode\":\"mute\",\"TaskOverview\":true,\"TaskToolOnly\":true}");
            isolated=ThemeFile.Read(portable,store);
            Check(!isolated.TaskOverview&&!isolated.TaskToolOnly,"untrusted file cannot enable scanning or attachment");
            var plain=new ChatWallpaper.Options{Enabled=false,TaskToolOnly=true};
            Check(!plain.NeedsSession,"old task-only flag cannot attach to a page");
            plain.TaskOverview=true;
            Check(!plain.NeedsSession,"tray monitoring requires no chat injection");
            plain.NativeLaunch=true;Check(!plain.NeedsSession,"no attachment to native launch");
            plain.NativeLaunch=false;plain.Companion="off";Check(!plain.NeedsSession,"off disables tool-only session");
            var win=StudioShowcase.Create((h,v)=>{});
            win.Build(10); View(win,Path.Combine(checks,"mix40.png"),1250,790);
            var tree=(FrameworkElement)win.Content;
            var combo=Find<ComboBox>(tree).Where(b=>AutomationProperties.GetName(b).EndsWith("纹样")).ToArray();
            Check(combo.Length==4,"mix selectors");
            for(int i=0;i<4;i++)combo[i].SelectedIndex=6+i;
            var preview=Find<StudioPreview>(tree).First();
            Check(preview.Value.NavigationMotif=="radio"&&preview.Value.MessageMotif=="luna"&&preview.Value.ComposerMotif=="soda"&&preview.Value.HeaderMotif=="voyage","live mixing");
            View(win,Path.Combine(checks,"mix-compact40.png"),910,610);
            win.Build(9);View(win,Path.Combine(checks,"clock40.png"),1250,790);
            win.Close();
            Console.WriteLine("PASS 10 stories, archive safety, local library, color sampling, overrides, energy and WPF scene");
        }finally{Directory.Delete(root,true);}
    }
}
