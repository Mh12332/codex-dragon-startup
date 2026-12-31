using System;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

sealed partial class DragonStudio
{
    // Full-screen artwork stays on its poster until the user requests
    // playback. Only the two packaged movies are eligible. A VideoDrawing
    // updates on the media clock without a rendering loop or per-frame work.
    sealed class GalleryMotion
    {
        readonly Grid canvas;
        readonly TextBlock detail,icon,label;
        readonly Action wake;
        internal readonly Button Button;
        MediaPlayer player;
        DispatcherTimer timeout;
        Image overlay;
        string path,caption;
        bool foreground,closed,failed;
        readonly bool stillOnly;
        PreviewMotionWatch motionWatch;
        bool motionAvailable=true;

        internal GalleryMotion(DragonStudio studio,Grid canvas,TextBlock detail,Action wake){
            stillOnly=studio.o.Policy=="still";
            this.canvas=canvas;this.detail=detail;this.wake=wake;
            Button=studio.CommandButton("\uE768","播放壁纸",Toggle);
            Button.Background=studio.soft;Button.Foreground=studio.ink;
            Button.Margin=new Thickness(14,0,0,0);Button.MinWidth=101;
            Button.VerticalAlignment=VerticalAlignment.Center;
            var row=(StackPanel)Button.Content;
            icon=(TextBlock)row.Children[0];label=(TextBlock)row.Children[1];
            AutomationProperties.SetAcceleratorKey(Button,"Space");
            ToolTipService.SetShowOnDisabled(Button,true);
            canvas.Loaded+=delegate{if(!closed){WatchMotion();Refresh();}};
        }
        void WatchMotion(){
            if(motionWatch==null)motionWatch=new PreviewMotionWatch(canvas.Dispatcher,MotionChanged);
        }
        bool AllowsMotion {get{return !stillOnly&&motionAvailable&&PreviewMotionWatch.Allowed;}}
        internal void SetSlide(int index,string text){
            if(closed)return;
            Stop();failed=false;
            string key=galleryKeys[index];
            path=key=="lunasol"?DragonContext.LunaSolPath:key=="astra"?DragonContext.AstraPath:null;
            Button.Visibility=path==null?Visibility.Collapsed:Visibility.Visible;
            caption=text+(path==null?"":"  ·  "+MotionSeconds(key)+" 秒");
            Refresh();
        }
        void Refresh(){
            detail.Text=caption;
            if(path==null)return;
            bool playing=player!=null;
            icon.Text=playing?"\uE71A":"\uE768";
            label.Text=playing?"返回封面":"播放壁纸";
            AutomationProperties.SetName(Button,label.Text);
            Button.IsEnabled=AllowsMotion&&File.Exists(path);
            string hint=stillOnly?"已开启始终静读，请在聊天设计中调整全局动态。":!AllowsMotion?"系统已减少动态或开启高对比度，仅展示封面。":
                !Button.IsEnabled?"未找到视频，请检查运行包。":
                playing?"停止壁纸并返回封面    空格":"静音循环播放这套壁纸    空格";
            Button.ToolTip=hint;
            AutomationProperties.SetHelpText(Button,hint);
            detail.Text+=!Button.IsEnabled?"  ·  静态封面":!playing?"  ·  空格播放":
                overlay==null?"  ·  载入中":foreground?"  ·  静音循环":"  ·  已暂停";
            if(failed)detail.Text="播放失败，已返回封面";
        }
        internal void Toggle(){
            if(closed||path==null)return;
            wake();failed=false;
            if(player!=null||!AllowsMotion){Stop();Refresh();return;}
            try{
                var uri=new Uri(Path.GetFullPath(path),UriKind.Absolute);
                if(!uri.IsFile||uri.IsUnc||!File.Exists(path))throw new IOException();
                ThemeFile.Validate(path);
                WatchMotion();
                player=new MediaPlayer();
                player.IsMuted=true;player.Volume=0;player.ScrubbingEnabled=true;
                player.MediaOpened+=Opened;
                player.MediaFailed+=Failed;
                player.MediaEnded+=Loop;
                timeout=new DispatcherTimer{Interval=TimeSpan.FromSeconds(6)};
                timeout.Tick+=TimedOut;
                timeout.Start();
                Refresh();
                player.Open(uri);
            }catch(Exception){Fallback();}
        }
        void Opened(object sender,EventArgs e){
            if(closed||player==null||sender!=player||overlay!=null)return;
            if(!AllowsMotion){Stop();Refresh();return;}
            try{
                if(player.NaturalVideoWidth<1||player.NaturalVideoHeight<1){Fallback();return;}
                ClearTimeout();
                var video=new VideoDrawing{Player=player,
                    Rect=new Rect(0,0,player.NaturalVideoWidth,player.NaturalVideoHeight)};
                // The still and media have identical proportions. Keep the
                // poster underneath for a clean first frame and fast fallback.
                overlay=new Image{Source=new DrawingImage(video),Stretch=Stretch.Uniform,IsHitTestVisible=false};
                canvas.Children.Insert(1,overlay);
                if(foreground)player.Play();
                Refresh();
            }catch(Exception){Fallback();}
        }
        internal void SetForeground(bool active){
            if(closed||path==null){foreground=active;return;}
            foreground=active;
            if(!AllowsMotion)Stop();
            if(player!=null&&overlay!=null){
                try{if(active)player.Play();else player.Pause();}
                catch(Exception){Fallback();return;}
            }
            Refresh();
        }
        void Loop(object sender,EventArgs e){
            if(closed||player==null||sender!=player||overlay==null)return;
            if(!AllowsMotion){Stop();Refresh();return;}
            try{
                player.Position=TimeSpan.Zero;
                if(foreground)player.Play();
            }catch(Exception){Fallback();}
        }
        void MotionChanged(bool allowed){
            if(closed)return;
            motionAvailable=allowed;
            if(path==null)return;
            if(!AllowsMotion)Stop();
            Refresh();wake();
        }
        void Failed(object sender,ExceptionEventArgs e){if(player!=null&&sender==player)Fallback();}
        void TimedOut(object sender,EventArgs e){if(timeout!=null&&sender==timeout)Fallback();}
        void Fallback(){
            if(closed||failed)return;
            Stop();failed=true;Refresh();
            wake();
        }
        void ClearTimeout(){
            if(timeout==null)return;
            timeout.Stop();timeout.Tick-=TimedOut;timeout=null;
        }
        void Stop(){
            var old=player;
            if(old==null)return;
            player=null;
            ClearTimeout();
            old.MediaOpened-=Opened;old.MediaFailed-=Failed;old.MediaEnded-=Loop;
            if(overlay!=null){
                canvas.Children.Remove(overlay);overlay.Source=null;overlay=null;
            }
            try{old.Close();}catch(InvalidOperationException){}catch(System.Runtime.InteropServices.COMException){}
        }
        internal void Close(){
            closed=true;Stop();
            if(motionWatch!=null){motionWatch.Dispose();motionWatch=null;}
        }
    }
}
