using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Opt=ChatWallpaper.Options;

// Exercise the actual palette command and a round trip through the client
// preference writer. Reuse a single preview so stale caches are visible.
static class ThemePairsTests
{
    internal static void Require(bool condition,string message){if(!condition)throw new Exception(message);}
    static void SaveFrame(string directory,string key,StudioPreview preview,bool night){
        const int width=1120,height=682;
        var rect=new Rect(0,0,width,height);
        preview.Dark=night;
        preview.InvalidateVisual();
        preview.Measure(rect.Size);preview.Arrange(rect);preview.UpdateLayout();
        var frame=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
        frame.Render(preview);frame.Freeze();
        var top=new byte[4];frame.CopyPixels(new Int32Rect(9,13,1,1),top,4,0);
        Require(top[3]==255&&(top[1]<130)==night,key+" background mismatch");
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(frame));
        using(var f=File.Create(Path.Combine(directory,key+(night?"-dark.png":"-light.png"))))png.Save(f);
    }
    static void CheckColors(string key,ClientColors colors,ThemeTones.Pair pair){
        Require(colors.Error==null && colors.Mode=="system" && !colors.ModeDirty,key+" lost system mode");
        foreach(bool dark in new[]{false,true}){
            var scheme=pair.Pick(dark);
            Require(colors.Get(dark,"surface")==scheme.surface&&colors.Get(dark,"ink")==scheme.ink&&
                colors.Get(dark,"accent")==scheme.accent&&colors.Get(dark,"skill")==scheme.skill&&
                colors.Get(dark,"accentSource")=="custom"&&colors.Get(dark,"diffAdded")==scheme.diffAdded&&
                colors.Get(dark,"diffRemoved")==scheme.diffRemoved&&colors.Get(dark,"contrast")==(dark?"73":"36"),
                key+" wrong palette");
        }
    }
    [STAThread] static int Main(){
        var root=AppDomain.CurrentDomain.BaseDirectory;
        var directory=Directory.CreateDirectory(Path.Combine(root,"ThemePairs43")).FullName;
        var folder=Directory.CreateDirectory(Path.Combine(root,"pair-"+Guid.NewGuid().ToString("N").Substring(0,8))).FullName;
        try{
            var preview=new StudioPreview{Width=1120,Height=682,Conversation=true,LayoutScale=.86,SideFraction=.213};
            var store=new ChatWallpaper(folder,DragonContext.StillPath);
            store.Read(new DragonContext.Preferences());
            string file=Path.Combine(folder,"sample.toml");
            int count=0;
            foreach(string key in DragonStudio.AutomaticKeys){
                var look=new Opt{AppearanceVersion=2,Energy="quality",IntroMode="short",AudioMode="mute"};
                DragonStudio.ApplyPreset(look,key,"short");
                var pair=ThemeTones.ByKey(key);
                const string initial="[desktop]\nappearanceTheme = 'system'  # unchanged\n[desktop.appearanceLightChromeTheme]\ncontrast = 36\n[desktop.appearanceDarkChromeTheme]\ncontrast = 73\n[other]\nkeep = 'yes'\n";
                File.WriteAllText(file,initial);
                var colors=new ClientColors(file);
                var w=new DragonStudio(store,look,()=>"本地示例",(h,v)=>{},colors);
                w.TestApplyPair();
                CheckColors(key,colors,pair);
                Require(File.ReadAllText(file)==initial,key+" preview wrote to disk");
                w.TestCommitPair();
                var saved=new ClientColors(file);
                CheckColors(key,saved,pair);
                string raw=File.ReadAllText(file);
                Require(raw.Contains("keep = 'yes'")&&raw.Contains("appearanceTheme = 'system'  # unchanged"),key+" collateral change");
                preview.Palette=saved;preview.Value=look;
                SaveFrame(directory,key,preview,false);
                SaveFrame(directory,key,preview,true);
                w.Close();
                count++;
            }
            Require(count==51,"wrong number of themes");
            Require(!File.Exists(Path.Combine(folder,"chat-wallpaper.json")),"unnecessary history item");
            Console.WriteLine("PASS {0} built-in theme commands, {1} native previews and unchanged system mode and contrast",count,count*2);
            return 0;
        }catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
        finally{Directory.Delete(folder,true);}
    }
}

sealed partial class DragonStudio
{
    internal void TestApplyPair(){
        Build(7);
        var command=settings.Children.OfType<Button>().Single(b=>AutomationProperties.GetName(b)=="套用主题深浅配色");
        ThemePairsTests.Require(command.IsEnabled&&!save.IsEnabled,"unexpected initial state");
        command.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        ThemePairsTests.Require(save.IsEnabled,"not staged");
    }
    internal void TestCommitPair(){
        Commit();
        ThemePairsTests.Require(ColorsSaved&&Result!=null&&!Dirty&&!save.IsEnabled,"pair not committed");
    }
}
