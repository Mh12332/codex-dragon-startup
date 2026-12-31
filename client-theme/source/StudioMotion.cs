using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using Pic=ChatWallpaper.PictureOptions;

// A live window must hear both directions of an accessibility change, even
// while the player is stopped. Never resume a video without a fresh request.
sealed class PreviewMotionWatch : IDisposable
{
    readonly Dispatcher dispatcher;
    readonly Action<bool> update;
    bool closed;
    internal static bool Allowed {get{return !SystemParameters.HighContrast&&SystemParameters.ClientAreaAnimation;}}
    internal PreviewMotionWatch(Dispatcher dispatcher,Action<bool> update){
        this.dispatcher=dispatcher;this.update=update;
        SystemParameters.StaticPropertyChanged+=Changed;
    }
    void Changed(object sender,System.ComponentModel.PropertyChangedEventArgs e){
        if(!String.IsNullOrEmpty(e.PropertyName)&&e.PropertyName!="HighContrast"&&e.PropertyName!="ClientAreaAnimation")return;
        if(dispatcher.HasShutdownStarted)return;
        if(dispatcher.CheckAccess())Refresh();
        else dispatcher.BeginInvoke(new Action(Refresh));
    }
    void Refresh(){if(!closed)update(Allowed);}
    public void Dispose(){
        if(closed)return;
        closed=true;SystemParameters.StaticPropertyChanged-=Changed;
    }
}

// One deliberate preview at a time. Side also controls crop handles, while
// SidebarEditor routes the player even for a non-draggable orbit or still.
sealed partial class StudioPreview
{
    LinearGradientBrush sheen;
    internal void StopFlash(){
        if(sheen==null)return;
        CrownArt.StopSweep(ref sheen);InvalidateVisual();
    }
    internal void Flash(){
        if(!SystemParameters.ClientAreaAnimation||SystemParameters.HighContrast)return;
        CrownArt.StopSweep(ref sheen);
        sheen=CrownArt.Sweep(brush=>{if(sheen==brush){sheen=null;InvalidateVisual();}});
        InvalidateVisual();
    }
    MediaPlayer player;
    string playingFile;
    bool playingSide;
    DrawingVisual videoFrame;
    VisualBrush blurred;
    int videoBlur;
    bool opened;
    bool previewFocused=true;
    PreviewMotionWatch motionWatch;
    bool motionAvailable=true;
    internal bool MotionAvailable {get{return motionAvailable&&PreviewMotionWatch.Allowed;}}
    Action refreshPlayer;
    bool watchingWindow;
    internal void ObserveMotion(Window host,Action refresh){
        if(refreshPlayer!=null)return;
        refreshPlayer=refresh;
        host.Loaded+=delegate{WatchWindow();};
        host.IsVisibleChanged+=delegate(object sender,DependencyPropertyChangedEventArgs e){
            if((bool)e.NewValue||!PlayingMovie)return;
            StopMovie();
            if(refreshPlayer!=null)refreshPlayer();
        };
        host.Closed+=delegate{
            watchingWindow=false;refreshPlayer=null;
            StopMovie();ReleaseWatch();
        };
        if(host.IsLoaded)WatchWindow();
    }
    void WatchWindow(){
        watchingWindow=true;WatchMotion();MotionChanged(PreviewMotionWatch.Allowed);
    }
    void WatchMotion(){
        if(motionWatch==null)motionWatch=new PreviewMotionWatch(Dispatcher,MotionChanged);
    }
    void ReleaseWatch(){
        if(motionWatch==null)return;
        motionWatch.Dispose();motionWatch=null;
    }
    void MotionChanged(bool allowed){
        motionAvailable=allowed;
        if(!allowed){StopMovie();StopFlash();}
        if(refreshPlayer!=null)refreshPlayer();
    }
    internal bool SidebarEditor;
    internal bool OrbitPreviewTarget {get{return SidebarEditor&&Value!=null&&Value.SidebarMode=="orbit";}}
    internal bool SidebarMovie {get{return (SidebarEditor||Side)&&Value!=null&&Value.SidebarMode=="independent"&&
        Value.Sidebar!=null&&ThemeFile.IsMovie(Value.Sidebar.Image);}}
    Pic MovieLayer {
        get{
            if(Value==null)return null;
            if(SidebarMovie)return Value.Sidebar;
            // Only a shared panorama actually draws the chat video on the rail.
            return (SidebarEditor||Side)&&Value.SidebarMode!="shared"?null:Value;
        }
    }
    bool CanPlay {
        get {
            if(Value==null||Value.NativeLaunch||Value.Policy=="still"||!MotionAvailable)return false;
            if((SidebarEditor||Side)&&(SideFraction<=0||DragonFinish.Economy(Value)))return false;
            var layer=MovieLayer;
            if(layer==null||!layer.Enabled||layer.Strength<=0||!ThemeFile.IsMovie(layer.Image))return false;
            // The chat's still-frame choice never suppresses an independent
            // sidebar. The global motion policy and battery saver still do.
            return layer!=Value||!Value.StillWallpaper;
        }
    }
    internal bool MovieAvailable {get{return CanPlay&&File.Exists(MovieLayer.Image);}}
    internal void SetPreviewFocus(bool active){
        previewFocused=active;
        CheckPlayer();
        if(!opened||player==null)return;
        // The preview is always foreground-only. The user's policy still
        // controls the applied wallpaper independently in the client.
        try {if(active)player.Play();else player.Pause();}
        catch(Exception){MovieError();}
    }
    Action<string> notify;
    DispatcherTimer opening;
    internal bool PlayingMovie { get { return player!=null; } }
    internal bool MovieReady { get { return opened; } }
    internal void StartMovie(Action<string> feedback){
        StopMovie();
        if(!CanPlay)return;
        notify=feedback;
        try{
            string path=Path.GetFullPath(MovieLayer.Image);
            var local=new Uri(path,UriKind.Absolute);
            if(!local.IsFile || local.IsUnc || !File.Exists(path)){
                MovieError("请先将视频存放在本机，再预览。");return;
            }
            ThemeFile.Validate(path);
            WatchMotion();
            player=new MediaPlayer();
            player.IsMuted=true;player.Volume=0;player.ScrubbingEnabled=true;
            playingFile=MovieLayer.Image;playingSide=SidebarMovie;
            player.MediaOpened+=MovieOpened;
            player.MediaFailed+=MovieFailed;
            player.MediaEnded+=MovieEnded;
            opening=new DispatcherTimer{Interval=TimeSpan.FromSeconds(6)};
            opening.Tick+=MovieTimedOut;
            opening.Start();
            player.Open(local);
        }catch(Exception){MovieError();}
    }
    void ClearOpeningTimer(){
        if(opening==null)return;
        opening.Stop();opening.Tick-=MovieTimedOut;opening=null;
    }
    void MovieOpened(object sender,EventArgs e){
        if(player==null||player!=sender||opened)return;
        CheckPlayer();if(player==null)return;
        try{
            if(player.NaturalVideoWidth<=0||player.NaturalVideoHeight<=0){MovieError();return;}
            ClearOpeningTimer();opened=true;
            if(previewFocused)player.Play();
        }catch(Exception){MovieError();return;}
        if(player!=sender)return;
        InvalidateVisual();if(notify!=null)notify(null);
    }
    void MovieTimedOut(object sender,EventArgs e){
        if(opening!=null&&opening==sender&&!opened)MovieError();
    }
    void MovieFailed(object sender,ExceptionEventArgs e){
        if(player!=null&&player==sender)MovieError();
    }
    void MovieEnded(object sender,EventArgs e){
        if(player==null||player!=sender||!opened)return;
        CheckPlayer();if(player==null)return;
        try{player.Position=TimeSpan.Zero;if(previewFocused)player.Play();}
        catch(Exception){MovieError();}
    }
    void MovieError(string text="视频无法解码，已切换到静态封面。"){
        var report=notify;
        StopMovie();if(report!=null)report(text);
    }
    internal void StopMovie(){
        var current=player;
        player=null;playingFile=null;opened=false;notify=null;videoFrame=null;blurred=null;
        ClearOpeningTimer();
        if(!watchingWindow)ReleaseWatch();
        if(current==null)return;
        current.MediaOpened-=MovieOpened;
        current.MediaFailed-=MovieFailed;
        current.MediaEnded-=MovieEnded;
        try{current.Close();}catch(InvalidOperationException){}catch(System.Runtime.InteropServices.COMException){}
        InvalidateVisual();
    }
    internal void CheckPlayer(){
        if(player!=null&&(!CanPlay||playingSide!=SidebarMovie||
                !String.Equals(MovieLayer.Image,playingFile,StringComparison.OrdinalIgnoreCase)))StopMovie();
    }
    partial void DrawMovie(DrawingContext d,Pic p,Rect dest){
        if(!opened||player==null||p!=MovieLayer)return;
        if(p.Blur==0){videoFrame=null;blurred=null;d.DrawVideo(player,dest);return;}
        if(blurred==null||videoBlur!=p.Blur){
            videoBlur=p.Blur;
            double w=960,h=w*player.NaturalVideoHeight/player.NaturalVideoWidth;
            if(h>1200){w*=1200/h;h=1200;}
            videoFrame=new DrawingVisual{Effect=new BlurEffect{Radius=videoBlur}};
            using(var frame=videoFrame.RenderOpen())frame.DrawVideo(player,new Rect(-16,-16,w+32,h+32));
            blurred=new VisualBrush(videoFrame){ViewboxUnits=BrushMappingMode.Absolute,Viewbox=new Rect(0,0,w,h),Stretch=Stretch.Fill};
        }
        d.DrawRectangle(blurred,null,dest);
    }
}

sealed partial class DragonStudio
{
    Button movieButton;
    void ToggleMovie(){
        if(preview.PlayingMovie){
            preview.StopMovie();
            if(expanded && footerTip!=null)footerTip.Text="按 Esc 或 F11 返回编辑。";
        }
        else preview.StartMovie(message=>{
            UpdateMovieButton();
            if(message!=null)LibraryStatus(message,true);
            else if(expanded && footerTip!=null){
                footerTip.Text="正在静音预览动态壁纸。按 Esc 或 F11 返回编辑。";
                footerTip.Foreground=muted;footerTip.ToolTip=null;
            }
        });
        UpdateMovieButton();
    }
    void UpdateMovieButton(){
        if(movieButton==null)return;
        preview.ObserveMotion(this,RefreshMoviePolicy);
        // The wallpaper pane can be opened before the gallery ever loads
        // the orbit thumbnail. StartMovie validates the file before playback.
        preview.CheckPlayer();
        bool available=!comparing&&preview.MovieAvailable;
        if(!available)preview.StopMovie();
        movieButton.Visibility=available?Visibility.Visible:Visibility.Collapsed;
        string text=preview.PlayingMovie?"停止壁纸":"播放壁纸";
        if(preview.SidebarMovie)text=preview.PlayingMovie?"停止侧栏壁纸":"播放侧栏壁纸";
        else if(preview.SidebarEditor)text=preview.PlayingMovie?"停止共享壁纸":"播放共享壁纸";
        string icon=preview.PlayingMovie?"\uE71A":"\uE768";
        var existing=movieButton.Content as TextBlock;
        if(existing==null||existing.Text!=icon)movieButton.Content=Symbol(icon,14);
        movieButton.Foreground=preview.PlayingMovie?link:ink;
        movieButton.Background=preview.PlayingMovie?tint:soft;
        movieButton.ToolTip=text+(preview.PlayingMovie&&!preview.MovieReady?" · 正在打开":"");
        System.Windows.Automation.AutomationProperties.SetName(movieButton,text);
    }
    void RefreshMoviePolicy(){
        UpdateMovieButton();
        const string disabled="系统已减少动态或开启高对比度，仅展示封面。";
        if(!expanded||footerTip==null)return;
        if(!preview.MotionAvailable)footerTip.Text=disabled;
        else if(footerTip.Text==disabled)footerTip.Text="按 Esc 或 F11 返回编辑。";
    }
}
