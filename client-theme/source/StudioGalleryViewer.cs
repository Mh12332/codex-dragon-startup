using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

sealed partial class DragonStudio
{
    void OpenGallery(){
        if(libraryBusy)return;
        if(preview.PlayingMovie){preview.StopMovie();UpdateMovieButton();}
        var viewer=CreateGalleryViewer();
        viewer.Owner=this;
        viewer.ShowDialog();
        if(!(viewer.Tag is int))return;
        int chosen=(int)viewer.Tag;
        if(Searching)CloseSearch(-1);
        collection=CollectionFor(chosen);
        seriesPage=(chosen-collection)/PerPage;showLibrary=false;
        ResetVisual(galleryKeys[chosen]);
        RefreshGallery();inspector.ScrollToTop();
        int pos=(chosen-collection)%PerPage;
        var tile=(Button)((Grid)galleryGrid.Children[pos]).Children[0];tile.Focus();tile.BringIntoView();
    }

    static BitmapSource GalleryOriginal(string path){
        // Only bundled artwork can enter this viewer. Never parse an arbitrary
        // theme file as a full-resolution bitmap.
        try{
            using(var stream=ThemeFile.PreviewStream(path)){
                var source=BitmapFrame.Create(stream,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
                source.Freeze();return source;
            }
        }catch(Exception){return null;}
    }

    internal Window CreateGalleryViewer(){
        var order=new List<int>();
        foreach(int start in seriesStarts)
            for(int n=start;n<start+SeriesLength(start);n++)order.Add(n);
        int pos=Math.Max(0,order.IndexOf(WelcomeCover?welcomeIndex:selectedArt));
        var viewer=new Window{Title="沉浸画册  ·  Codex Dragon",Icon=Icon,
            Background=Contrast?SystemColors.WindowBrush:B("#0A0D16"),FontFamily=FontFamily,FontSize=14,
            WindowStartupLocation=WindowStartupLocation.CenterOwner,WindowState=WindowState.Maximized,
            WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,ShowInTaskbar=false,
            UseLayoutRounding=true,Width=Width,Height=Height};
        viewer.Resources[typeof(Button)]=Resources[typeof(Button)];
        viewer.Resources["FocusRing"]=Resources["FocusRing"];
        viewer.Resources["FocusInset"]=Resources["FocusInset"];
        var canvas=new Grid{ClipToBounds=true,Background=viewer.Background};
        var painting=new Image{Stretch=Stretch.Uniform};
        RenderOptions.SetBitmapScalingMode(painting,BitmapScalingMode.HighQuality);
        canvas.Children.Add(painting);
        var tray=new DockPanel{Height=65,MinWidth=432};
        var bar=new Border{Background=Contrast?surface:B("#EA151927"),BorderThickness=new Thickness(1),
            BorderBrush=Contrast?ink:B("#49FFFFFF"),CornerRadius=new CornerRadius(16),Padding=new Thickness(10,0,10,0),Child=tray};
        var controls=new Viewbox{Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,
            VerticalAlignment=VerticalAlignment.Bottom,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(18,18,18,22),Child=bar};
        var title=Text("",18);title.Margin=new Thickness(0,1,0,0);title.Foreground=Contrast?ink:Brushes.White;
        var detail=Text("",12);detail.Margin=new Thickness(0,0,0,1);detail.Foreground=Contrast?ink:B("#D0D6EA");
        var labels=new StackPanel{Width=225,Margin=new Thickness(14,0,12,0),VerticalAlignment=VerticalAlignment.Center};
        labels.Children.Add(detail);labels.Children.Add(title);
        var tools=new Grid{IsHitTestVisible=false};
        tools.Children.Add(new Border{VerticalAlignment=VerticalAlignment.Bottom,Height=168,Background=Wash("#0010111C","#8810111C",true)});
        canvas.Children.Add(tools);canvas.Children.Add(controls);
        viewer.Content=canvas;
        var clock=new DispatcherTimer{Interval=TimeSpan.FromSeconds(3)};
        bool ended=false,loading=false,keyboardNavigation=false;
        Action wake=()=>{
            if(ended)return;
            controls.Opacity=tools.Opacity=1;
            viewer.Cursor=Cursors.Arrow;
            clock.Stop();if(viewer.IsVisible&&!Contrast)clock.Start();
        };
        clock.Tick+=delegate{
            clock.Stop();
            if(controls.IsMouseOver||keyboardNavigation&&controls.IsKeyboardFocusWithin||Contrast)return;
            controls.Opacity=tools.Opacity=0;viewer.Cursor=Cursors.None;
        };
        Action<int> move=null;
        Func<string,string,Action,Button> arrow=(icon,label,click)=>{
            var b=ShelfAction(icon,label,click,true);b.Width=b.Height=39;b.Margin=new Thickness(2,0,2,0);
            b.Background=Contrast?soft:Brushes.Transparent;b.Foreground=Contrast?ink:Brushes.White;return b;
        };
        Add(tray,arrow("\uE76B","上一幅",()=>move(-1)),Dock.Left);
        Add(tray,labels,Dock.Left);
        Add(tray,arrow("\uE76C","下一幅",()=>move(1)),Dock.Left);
        var movie=new GalleryMotion(this,canvas,detail,wake);
        Add(tray,movie.Button,Dock.Left);
        var select=CommandButton("\uE73E","试用这套",()=>{viewer.Tag=order[pos];viewer.Close();},true);
        select.Margin=new Thickness(18,0,12,0);select.VerticalAlignment=VerticalAlignment.Center;
        select.ToolTip="回到主题总览试用，不会自动保存    Ctrl+Enter";
        Add(tray,select,Dock.Left);
        tray.Children.Add(arrow("\uE711","退出画册",viewer.Close));

        // At most one original is decoding. Repeated key presses can skip
        // every intermediate large file and always display the latest choice.
        Action load=null;
        load=()=>{
            if(loading||ended||!viewer.IsVisible)return;
            int target=order[pos];
            string path=GalleryAsset(thumbnailIndex[target]);
            loading=true;
            Task.Run(()=>GalleryOriginal(path)).ContinueWith(task=>{
                if(ended||viewer.Dispatcher.HasShutdownStarted)return;
                viewer.Dispatcher.BeginInvoke(new Action(()=>{
                    loading=false;
                    if(ended)return;
                    if(order[pos]!=target){load();return;}
                    if(!task.IsFaulted&&task.Result!=null){
                        painting.Source=task.Result;
                        select.IsEnabled=true;
                    }else if(painting.Source==null)detail.Text="缺少素材，请检查运行包";
                }));
            });
        };
        move=delta=>{
            pos=(pos+delta+order.Count)%order.Count;
            int n=order[pos],start=CollectionFor(n);
            string chapter=seriesNames[Array.IndexOf(seriesStarts,start)];
            title.Text=galleryNames[n];
            movie.SetSlide(n,(pos+1).ToString("00")+" / "+order.Count+"     "+chapter+
                (n>=StoriesStart?"  ·  "+StoryStyles[n-StoriesStart]:""));
            AutomationProperties.SetName(painting,title.Text);
            painting.Source=Thumbnail(thumbnailIndex[n],true);
            select.IsEnabled=painting.Source!=null;
            if(viewer.IsVisible)FadeArtwork(painting,OpacityProperty,.7);
            wake();load();
        };
        viewer.Loaded+=delegate{if(!ended){wake();load();}};
        viewer.Activated+=delegate{movie.SetForeground(viewer.WindowState!=WindowState.Minimized);wake();};
        viewer.Deactivated+=delegate{movie.SetForeground(false);clock.Stop();};
        viewer.StateChanged+=delegate{movie.SetForeground(viewer.IsActive&&viewer.WindowState!=WindowState.Minimized);};
        viewer.Closed+=delegate{ended=true;clock.Stop();movie.Close();painting.Source=null;};
        viewer.MouseMove+=delegate{keyboardNavigation=false;wake();};
        viewer.PreviewMouseDown+=delegate{keyboardNavigation=false;wake();};
        controls.MouseLeave+=delegate{wake();};
        controls.GotKeyboardFocus+=delegate{wake();};
        viewer.PreviewKeyDown+=delegate(object sender,KeyEventArgs e){
            if(e.Key==Key.Tab)keyboardNavigation=true;
            wake();
            if(e.Key==Key.Left||e.Key==Key.PageUp)move(-1);
            else if(e.Key==Key.Right||e.Key==Key.PageDown)move(1);
            else if(e.Key==Key.Space&&Keyboard.Modifiers==ModifierKeys.None&&movie.Button.Visibility==Visibility.Visible){
                if(!e.IsRepeat)movie.Toggle();
            }
            else if(e.Key==Key.Home)move(-pos);
            else if(e.Key==Key.End)move(order.Count-pos-1);
            else if(e.Key==Key.Escape||e.Key==Key.F8||e.Key==Key.F11){
                if(!e.IsRepeat)viewer.Close();
            }else if(e.Key==Key.Enter&&Keyboard.Modifiers==ModifierKeys.Control&&select.IsEnabled)
                select.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            else return;
            e.Handled=true;
        };
        move(0);
        return viewer;
    }
}
