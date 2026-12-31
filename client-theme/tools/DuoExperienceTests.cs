using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Reflection;
using System.Windows.Threading;
using Opt=ChatWallpaper.Options;

sealed partial class DragonStudio {
    internal object TestMovieViewer(Grid surface,TextBlock detail,Action wake){
        var movie=new GalleryMotion(this,surface,detail,wake);
        movie.SetForeground(true);movie.SetSlide(welcomeIndex,"Luna × Sol");return movie;
    }
}

// Offline integration tests. Never load the current user's configuration.
static class DuoExperienceTests
{
    static int checks;
    static void Check(bool value,string problem){
        if(!value)throw new Exception(problem);
        checks++;
    }
    static IEnumerable<T> Find<T>(DependencyObject root) where T:DependencyObject{
        if(root is T)yield return (T)root;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)
            foreach(var x in Find<T>(VisualTreeHelper.GetChild(root,i)))yield return x;
    }
    static void Layout(DragonStudio w,string shot=null,int width=1240,int height=760){
        var root=(FrameworkElement)w.Content;
        var size=new Size(width,height);
        root.Measure(size);root.Arrange(new Rect(size));root.UpdateLayout();
        if(shot==null)return;
        var bitmap=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
        bitmap.Render(root);
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));
        string folder=Directory.CreateDirectory(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Duo43")).FullName;
        using(var output=File.Create(Path.Combine(folder,shot+".png")))png.Save(output);
    }
    static Button Control(DragonStudio w,string label){
        return Find<Button>((FrameworkElement)w.Content).FirstOrDefault(b=>b.Visibility==Visibility.Visible&&
            (label.Equals(b.Content)||label==AutomationProperties.GetName(b)));
    }
    static void Press(DragonStudio w,string label){
        var b=Control(w,label);
        Check(b!=null&&b.IsEnabled,"Missing button "+label);
        b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if(w.Result==null)Layout(w);
    }
    static StudioPreview Scene(DragonStudio w){return Find<StudioPreview>((FrameworkElement)w.Content).Single();}
    static Opt FromPreset(){
        var value=new Opt{IntroMode="short",AudioMode="mute",AppearanceVersion=2,Energy="quality",DarkStudio=true};
        DragonStudio.ApplyPreset(value,"lunasol","short");
        return value;
    }
    const BindingFlags Private=BindingFlags.NonPublic|BindingFlags.Instance;
    static object Field(object self,string name){return self.GetType().GetField(name,Private).GetValue(self);}
    static void Call(object self,string name,params object[] args){self.GetType().GetMethod(name,Private).Invoke(self,args);}
    static bool Pump(Func<bool> ready,int timeout=7400){
        var frame=new DispatcherFrame();
        var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(20)};
        var watch=System.Diagnostics.Stopwatch.StartNew();
        timer.Tick+=delegate{if(ready()||watch.ElapsedMilliseconds>=timeout)frame.Continue=false;};
        timer.Start();try{Dispatcher.PushFrame(frame);}finally{timer.Stop();}
        return ready();
    }
    static void MotionLifecycle(string folder,bool decode){
        var store=new ChatWallpaper(folder,DragonContext.StillPath);
        store.Read(new DragonContext.Preferences());
        var editor=Editor(store,FromPreset(),new ClientColors(Path.Combine(folder,"preview.toml")));
        editor.Build(1);Layout(editor);
        var preview=Scene(editor);
        var canvas=new Grid();canvas.Children.Add(new Image());
        var detail=new TextBlock();int wakes=0,opens=0,failures=0;
        var gallery=editor.TestMovieViewer(canvas,detail,()=>wakes++);
        var button=(Button)Field(gallery,"Button");
        Action<string> report=message=>{if(message==null)opens++;else failures++;};
        try{
            // Deliver only local policy callbacks. Do not touch Windows settings.
            Call(preview,"WatchWindow");
            Call(preview,"MotionChanged",false);Call(gallery,"MotionChanged",false);
            preview.StartMovie(report);Call(gallery,"Toggle");
            Check(!preview.PlayingMovie&&Control(editor,"播放壁纸")==null&&!button.IsEnabled&&
                Field(gallery,"player")==null,"reduced motion blocks both launch paths");
            Call(preview,"MotionChanged",true);Call(gallery,"MotionChanged",true);
            if(!PreviewMotionWatch.Allowed)return;
            Check(Control(editor,"播放壁纸")!=null&&button.IsEnabled&&!preview.PlayingMovie&&canvas.Children.Count==1,
                "motion allowed again restores controls without autoplay");
            var file=preview.Value.Image;preview.Value.Image=Path.Combine(folder,"broken.mp4");
            File.WriteAllText(preview.Value.Image,"bad");preview.StartMovie(report);
            Check(failures==1&&!preview.PlayingMovie&&Field(preview,"notify")==null&&Field(preview,"opening")==null,
                "failed validation releases callback");
            preview.Value.Image=file;
            if(!decode)return;
            preview.StartMovie(report);
            var old=(MediaPlayer)Field(preview,"player");var timer=Field(preview,"opening");
            Check(old!=null&&timer!=null,"opening");
            Call(preview,"MotionChanged",false);
            Check(!preview.PlayingMovie&&Field(preview,"opening")==null&&Field(preview,"notify")==null,
                "cancel opening on policy change");
            Call(preview,"MotionChanged",true);preview.SetPreviewFocus(false);preview.StartMovie(report);
            var player=(MediaPlayer)Field(preview,"player");
            Call(preview,"MovieOpened",old,EventArgs.Empty);Call(preview,"MovieFailed",old,null);
            Call(preview,"MovieTimedOut",timer,EventArgs.Empty);
            Check(preview.PlayingMovie&&player!=old&&opens==0&&failures==1,"stale opening callbacks ignored");
            Check(Pump(()=>preview.MovieReady),"editor video opened");
            Pump(()=>false,220);
            Check(player.IsMuted&&player.Volume==0&&player.Position.TotalMilliseconds<95&&opens==1,"inactive opening remains silent and paused");
            preview.SetPreviewFocus(true);
            Check(Pump(()=>player.Position.TotalMilliseconds>=180),"editor preview advances");
            preview.SetPreviewFocus(false);
            double paused=player.Position.TotalMilliseconds;
            Pump(()=>false,310);
            Check(Math.Abs(paused-player.Position.TotalMilliseconds)<95,"unfocused preview pauses even with default policy");
            preview.SetPreviewFocus(true);
            Check(Pump(()=>player.Position.TotalMilliseconds>paused+100),"editor resume");
            Call(preview,"MotionChanged",false);
            Check(!preview.PlayingMovie&&!preview.MovieReady&&Control(editor,"停止壁纸")==null,"playing decoder released on policy change");
            Call(preview,"MotionChanged",true);preview.StartMovie(report);
            var timeout=Field(preview,"opening");
            Call(preview,"MovieTimedOut",timeout,EventArgs.Empty);
            Call(preview,"MovieTimedOut",timeout,EventArgs.Empty);
            Check(failures==2&&!preview.PlayingMovie,"timeout reports once");
            Call(gallery,"Toggle");
            Check(Pump(()=>canvas.Children.Count==2),"gallery video opened");
            var last=Field(gallery,"player");
            Call(gallery,"MotionChanged",false);
            Check(canvas.Children.Count==1&&Field(gallery,"player")==null&&!button.IsEnabled,"gallery releases on policy change");
            Call(gallery,"MotionChanged",true);
            Check(button.IsEnabled&&canvas.Children.Count==1,"gallery re-enabled without autoplay");
            Call(gallery,"Toggle");
            var replacement=Field(gallery,"player");
            Call(gallery,"Failed",last,null);
            Check(Field(gallery,"player")==replacement,"stale failure ignored");
            Call(gallery,"Failed",replacement,null);Call(gallery,"SetForeground",false);
            Check(detail.Text.Contains("播放失败")&&Field(gallery,"timeout")==null&&Field(gallery,"player")==null,
                "gallery error retained after focus loss");
            Call(gallery,"Toggle");preview.StartMovie(report);
        }finally{
            Call(gallery,"Close");editor.Close();
            int count=wakes;Call(gallery,"MotionChanged",true);
            Check(count==wakes&&Field(gallery,"motionWatch")==null&&Field(preview,"motionWatch")==null&&
                Field(gallery,"timeout")==null&&Field(preview,"opening")==null&&!preview.PlayingMovie&&canvas.Children.Count==1,
                "closing detaches callbacks, decoders and timers");
        }
    }
    static void Layouts(){
        foreach(int width in new[]{360,740,980,1366,1540,2560,3840})
        foreach(int height in new[]{498,720,900,1280})
        foreach(int side in new[]{0,270,346})
        foreach(int zoom in new[]{100,125,250}){
            if(width-side<300)continue;
            Rect area=new Rect(0,42,width,height-42),chat=new Rect(side,42,width-side,height-42);
            var p=FromPreset();p.Zoom=zoom;p.CropX=zoom==100?50:zoom==125?0:100;p.CropY=p.CropX;
            var bounds=StudioPreview.DuoBounds(area,chat,16.0/9,p);
            Check(bounds.Left+.20*bounds.Width>=chat.Left&&bounds.Right-.20*bounds.Width<=chat.Right&&
                bounds.Top+.14*bounds.Height>=chat.Top&&bounds.Top+.70*bounds.Height<=chat.Bottom,"profiles clipped "+area);
            Check(Math.Abs(bounds.Width/bounds.Height-16.0/9)<1e-6,"distorted");
        }
    }
    static void Payload(string folder){
        var value=FromPreset();
        var pic=VideoIntro.ThemeFrame(value.Image);
        Check(pic!=null&&pic.PixelWidth==1664&&pic.PixelHeight==936&&pic.IsFrozen,"silent intro poster");
        Check(VideoIntro.ThemeFrame(DragonContext.AstraPath)!=null,"orbit intro poster");
        Check(VideoIntro.ThemeFrame(Path.Combine(folder,"absent.mp4"))==null,"missing intro");
        Check(DragonFinish.Extract(value.Image)=="duet","two-tone extraction");
        var old=value.Copy();
        var images=typeof(WallpaperSession).GetField("images",BindingFlags.NonPublic|BindingFlags.Instance);
        using(var session=new WallpaperSession(DragonContext.StillPath,folder)){
            Func<object> data=()=>{
                var cached=((Array)images.GetValue(session)).GetValue(0);
                return cached.GetType().GetField("data").GetValue(cached);
            };
            var live=session.Prepare(value,1);
            Check(live.Error==null&&live.Payload.Contains("\"duo\":true")&&live.Payload.Contains("\"still\":false"),"live options");
            var item=data();
            Check(!(item is string)&&item.GetType().GetProperty("movie").GetValue(item,null).ToString().StartsWith("data:video/mp4;"),"movie data");
            session.Prepare(value,2);
            Check(ReferenceEquals(item,data()),"cached motion");
            value.StillWallpaper=true;
            Check(!old.SameAs(value),"poster draft dirty");
            var quiet=session.Prepare(value,3);
            string cover=data() as string;
            Check(quiet.Error==null&&quiet.Payload.Contains("\"still\":true")&&quiet.Payload!=live.Payload&&
                cover!=null&&cover.StartsWith("data:image/jpeg;base64,")&&cover.Length<650000,"poster-only payload");
            session.Prepare(value,4);
            Check(ReferenceEquals(cover,data()),"cached poster");
            value.StillWallpaper=false;value.Energy="save";
            Check(session.Prepare(value,5).Payload.Contains("\"economy\":true")&&ReferenceEquals(cover,data()),"economy reuses poster");
            value.Energy="quality";
            Check(live.Payload==session.Prepare(value,6).Payload&&!(data() is string),"movie restored");
            value.Enabled=false;session.Prepare(value,7);
            Check(data()==null,"release movie after disabling");
        }
    }
    static DragonStudio Editor(ChatWallpaper store,Opt value,ClientColors colors){
        var w=new DragonStudio(store,value,()=>"本地示例",(h,v)=>{},colors);
        Layout(w);return w;
    }
    static void Edit(string folder){
        var store=new ChatWallpaper(folder,DragonContext.StillPath);
        store.Read(new DragonContext.Preferences());
        string file=Path.Combine(folder,"desktop.toml");
        const string text="[desktop]\nappearanceTheme = \"dark\" # local\n[other]\nenabled = true\n";
        File.WriteAllText(file,text);
        var external=new ClientAppearance.Follow(file);
        Check(external.Read(false),"initial desktop dark");
        var original=FromPreset();
        original.DarkStudio=false;
        original.TaskOverview=true;original.TaskAlerts=false;
        var colors=new ClientColors(file);
        var w=Editor(store,original,colors);
        Check(!Control(w,"保存并应用").IsEnabled,"opening is not an edit");
        File.WriteAllText(file,text.Replace("\"dark\"","\"light\""));
        var dark=external.Read(true);w.FollowClient(external.Mode,dark);Layout(w);
        Check(!Scene(w).Dark&&!colors.Dirty&&!Control(w,"保存并应用").IsEnabled,"external mode followed cleanly");
        File.WriteAllText(file,text);
        dark=external.Read(false);w.FollowClient(external.Mode,dark);Layout(w);
        Check(Scene(w).Dark&&colors.Mode=="dark"&&!colors.Dirty,"external mode restored");
        Layout(w,"welcome-dark");
        Press(w,"浅色界面");
        w.FollowClient("dark",true);
        Check(colors.Mode=="light"&&colors.ModeDirty&&!Scene(w).Value.DarkStudio&& !Scene(w).Dark,"rail linked");
        Check(File.ReadAllText(file)==text&&!original.DarkStudio,"unsaved");
        Layout(w,"welcome-light");
        Press(w,"撤销修改");
        Check(!colors.Dirty&&Scene(w).Dark&&Scene(w).Value.DarkStudio,"undo theme mode");
        w.Build(8);Layout(w,"chat-dark");
        Press(w,"日月双色");Press(w,"日月");
        Press(w,"预览宽屏");Press(w,"放大预览");Layout(w,"preview-dark",1490,872);
        Press(w,"预览新对话");Layout(w,"home-dark",1490,872);
        Press(w,"预览输入中");Layout(w,"typing-dark",1490,872);
        Press(w,"预览对话");Press(w,"预览窄窗");Layout(w,"narrow-dark",1024,810);
        Press(w,"浅色");Check(!Scene(w).Value.DarkStudio&&colors.Mode=="light","preview linked");
        Press(w,"查看原样");
        Check(Scene(w).Dark,"comparison starts with saved mode");
        Press(w,"浅色");Check(!Scene(w).Dark&&!Control(w,"保存并应用").IsEnabled,"compare light");
        Press(w,"深色");Check(Scene(w).Dark&&colors.Mode=="light","compare never edits");
        Press(w,"返回修改");Check(!Scene(w).Dark,"resume draft");
        Layout(w,"narrow-light",1000,800);
        Press(w,"还原预览");w.Build(1);Layout(w,"wallpaper-light");
        Press(w,"静读封面");
        Check(Scene(w).Value.StillWallpaper&&Control(w,"播放壁纸")==null,"still does not open decoder");
        Press(w,"动态循环");Press(w,"全景铺开");
        Check(!Scene(w).Value.StillWallpaper&&!Scene(w).Value.DuoFrame,"restore motion");
        Press(w,"双人同框");
        Check(Scene(w).Value.DuoFrame,"active frame");
        Press(w,"星轨 · 动态壁纸");
        Check(!Scene(w).Value.DuoFrame&&!Scene(w).Value.StillWallpaper,"panorama after changing wallpaper");
        Press(w,"日月背靠背");
        Check(Scene(w).Value.DuoFrame,"motion quick entry");
        w.Build(3);Layout(w,"crown-light");
        Press(w,"日月同辉");Press(w,"日月双色");
        Press(w,"对比纹样");Layout(w,"crown-board",1240,760);Press(w,"预览深色");Press(w,"试色日月双色");Press(w,"选择日月同辉");
        Check(!Scene(w).Dark&&colors.Mode=="light","temporary crown preview stays local");
        Check(Scene(w).Value.Crown=="syzygy"&&Scene(w).Value.CrownHue=="duet","new crown");
        Press(w,"客户端配色");Layout(w,"client-light");Press(w,"应用配色日月");
        Check(colors.Get(false,"ink")=="#251B40"&&colors.Get(true,"ink")=="#ECECEC","light scheme isolated");
        Press(w,"外观模式 · 深色");Press(w,"应用配色日月");Layout(w,"client-night");
        Check(colors.Get(true,"surface")=="#19142D"&&colors.Get(false,"surface")=="#FFF8EA","dark scheme isolated");
        Press(w,"外观模式 · 跟随系统");Check(colors.Mode=="system"&&colors.ModeDirty,"system");
        Press(w,"撤销修改");Check(!colors.Dirty&&colors.Mode=="dark","reset");
        Press(w,"外观模式 · 跟随系统");
        var dual=Find<CheckBox>((FrameworkElement)w.Content).Single(c=>"深浅成套".Equals(c.Content));
        dual.IsChecked=true;Press(w,"应用配色日月");
        Check(colors.Mode=="system"&&colors.Get(true,"accent")=="#FFE081"&&colors.Get(false,"accent")=="#943326"&&
            colors.Get(false,"contrast")=="45"&&colors.Get(true,"contrast")=="60","paired without switching");
        Check(!Find<CheckBox>((FrameworkElement)w.Content).Single(c=>"深浅成套".Equals(c.Content)).IsChecked.Value,"paired only once");
        Press(w,"外观模式 · 浅色");Layout(w,"client-day");Layout(w,"client-compact",875,550);
        Press(w,"撤销配色");Check(!colors.Dirty&&colors.Mode=="dark","reset both palettes and mode");
        Press(w,"套用主题深浅配色");
        Check(colors.Get(false,"surface")=="#FFF8EA"&&colors.Get(true,"surface")=="#19142D"&&
            colors.Mode=="dark"&&!colors.ModeDirty,"one-button pair preserves mode");
        Press(w,"查看原样");
        Check(!Control(w,"套用主题深浅配色").IsEnabled&&!Control(w,"应用配色暖砂").IsEnabled&&
              !Control(w,"浅色界面").IsEnabled,"no palette, rail or inspector edits during comparison");
        Press(w,"返回修改");Press(w,"撤销配色");
        File.WriteAllText(file,text.Replace("\"dark\"","\"light\""));
        Press(w,"重新读取");Press(w,"深色");Press(w,"查看原样");
        Check(!Scene(w).Dark,"reload refreshes comparison baseline");
        Press(w,"返回修改");Press(w,"撤销配色");
        File.WriteAllText(file,text);Press(w,"重新读取");
        Press(w,"浅色");Check(colors.ModeDirty,"mode staged");
        Press(w,"保存并应用");
        Check(w.ColorsSaved&&w.Result!=null&&!w.Result.DarkStudio&&w.Result.TaskOverview&&!w.Result.TaskAlerts,"save mode, preserve consent");
        Check(File.ReadAllText(file)==text.Replace("\"dark\"","\"light\""),"only appearanceTheme changes");
        Check(!external.Read(true),"sees external change");
        Check(!File.Exists(Path.Combine(folder,"chat-wallpaper.json")),"mode change alone must not create history");
        var updated=new ClientColors(file);
        var again=Editor(store,w.Result,updated);
        again.Build(7);Layout(again);
        Press(again,"外观模式 · 跟随系统");Press(again,"保存并应用");
        Check(new ClientColors(file).Mode=="system"&&File.ReadAllText(file)==text.Replace("\"dark\"","\"system\""),"save system");
        Console.WriteLine("PASS light, dark and system mode, save, compare and consent");
    }
    [STAThread] static int Main(string[] args){
        var folder=Directory.CreateDirectory(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"duo"+Guid.NewGuid().ToString("N").Substring(0,8))).FullName;
        try{
            bool video=args.Contains("--video");
            MotionLifecycle(folder,video);
            if(video){Console.WriteLine("PASS {0} motion lifecycle checks",checks);return 0;}
            Layouts();Payload(folder);Edit(folder);
            if(args.Length==1){
                var read=ThemeFile.Read(args[0],new ChatWallpaper(folder,DragonContext.StillPath));
                Check(ThemeFile.SameAsset(read.Image,DragonContext.LunaSolPath),"original media unchanged");
                Check(ThemeTones.Resolve(read).Key=="lunasol","reimported movie matches both palettes");
                Check(!read.DuoFrame&&!read.StillWallpaper&&read.Crown=="lunar"&&read.CrownHue=="ember"&&read.Motif=="classic","4.2 file keeps original styling");
                Console.WriteLine("PASS unmodified 4.2 original theme and byte-equivalent movie");
            }
            Console.WriteLine("PASS {0} dual composition, palette, decoder, UI and power checks",checks);return 0;
        }catch(Exception e){Console.Error.WriteLine(e.GetType().Name+" "+e.Message);Console.Error.WriteLine(e.StackTrace);return 1;}
        finally{Directory.Delete(folder,true);}
    }
}
