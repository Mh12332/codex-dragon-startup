using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using Pic=ChatWallpaper.PictureOptions;

// One silent decoder for a deliberate preview. The shared sidebar and chat
// viewport use the same video clock. Idle previews allocate no player.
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
    DrawingVisual videoFrame;
    VisualBrush blurred;
    int videoBlur;
    bool opened;
    Action<string> notify;
    DispatcherTimer opening;
    internal bool PlayingMovie { get { return player!=null; } }
    internal bool MovieReady { get { return opened; } }
    internal void StartMovie(Action<string> feedback){
        StopMovie();
        if(!Value.Enabled||Value.NativeLaunch||!ThemeFile.IsMovie(Value.Image))return;
        string path=Path.GetFullPath(Value.Image);
        var local=new Uri(path,UriKind.Absolute);
        if(!local.IsFile || local.IsUnc || !File.Exists(path))
            throw new IOException("请先将视频存放在本机，再预览。");
        ThemeFile.Validate(path);
        notify=feedback;
        var next=new MediaPlayer{IsMuted=true,Volume=0,ScrubbingEnabled=true};
        player=next;
        next.MediaOpened+=MovieOpened;
        next.MediaFailed+=MovieFailed;
        next.MediaEnded+=MovieEnded;
        opening=new DispatcherTimer{Interval=TimeSpan.FromSeconds(6)};
        opening.Tick+=MovieTimedOut;
        opening.Start();
        try{next.Open(local);}
        catch {StopMovie();throw;}
    }
    void ClearOpeningTimer(){
        if(opening==null)return;
        opening.Stop();opening.Tick-=MovieTimedOut;opening=null;
    }
    void MovieOpened(object sender,EventArgs e){
        if(player!=sender||opened)return;
        if(player.NaturalVideoWidth<=0||player.NaturalVideoHeight<=0){MovieError();return;}
        ClearOpeningTimer();opened=true;
        player.Play();InvalidateVisual();if(notify!=null)notify(null);
    }
    void MovieTimedOut(object sender,EventArgs e){
        if(opening==sender&&!opened)MovieError();
    }
    void MovieFailed(object sender,ExceptionEventArgs e){
        if(player==sender)MovieError();
    }
    void MovieEnded(object sender,EventArgs e){
        if(player!=sender)return;
        player.Position=TimeSpan.Zero;player.Play();
    }
    void MovieError(){
        var report=notify;
        StopMovie();if(report!=null)report("视频无法解码，已切换到静态封面。");
    }
    internal void StopMovie(){
        var current=player;
        if(current==null)return;
        player=null;opened=false;notify=null;videoFrame=null;blurred=null;
        ClearOpeningTimer();
        current.MediaOpened-=MovieOpened;
        current.MediaFailed-=MovieFailed;
        current.MediaEnded-=MovieEnded;
        current.Close();InvalidateVisual();
    }
    partial void DrawMovie(DrawingContext d,Pic p,Rect dest){
        if(!opened||player==null||p!=Value)return;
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
        // The wallpaper pane can be opened before the gallery ever loads
        // the orbit thumbnail. StartMovie validates the file before playback.
        bool available=!comparing&&!o.NativeLaunch&&o.Enabled&&o.Strength>0&&
            !Contrast&&SystemParameters.ClientAreaAnimation&&ThemeFile.IsMovie(o.Image)&&File.Exists(o.Image);
        if(!available)preview.StopMovie();
        movieButton.Visibility=available?Visibility.Visible:Visibility.Collapsed;
        string text=preview.PlayingMovie?"停止壁纸":"播放壁纸";
        string icon=preview.PlayingMovie?"\uE71A":"\uE768";
        var existing=movieButton.Content as TextBlock;
        if(existing==null||existing.Text!=icon)movieButton.Content=Symbol(icon,14);
        movieButton.Foreground=preview.PlayingMovie?link:ink;
        movieButton.Background=preview.PlayingMovie?tint:soft;
        movieButton.ToolTip=text+(preview.PlayingMovie&&!preview.MovieReady?" · 正在打开":"");
        System.Windows.Automation.AutomationProperties.SetName(movieButton,text);
    }
}
