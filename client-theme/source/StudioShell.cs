using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using System.Windows.Automation;
using System.Runtime.InteropServices;
using System.Windows.Controls.Primitives;

sealed partial class DragonStudio
{
    internal Action LaunchWorkspace;
    Brush edge, tint, link;
    BitmapSource filmCover;
    bool coverIsFirstLight;
    Border banner;
    Button previewAction;
    StackPanel navTabs;
    static readonly int[] navOrder={0,9,10,8,7,1,2,3,OptimizePage,4,5,6};
    static readonly int[] shortcuts={0,7,1,2,3,4,5,6,8};
    TextBlock previewCaption;
    TextBlock brandName;
    DockPanel brandBlock;
    Button compactToggle;
    StackPanel nightToggle;
    FrameworkElement brandMark,brandCaption;
    bool compactRail;
    FrameworkElement panel, rail, previewCard;
    TextBlock footerTip;
    bool railNight,railContrast;
    TextBlock subtitle;
    Button compareButton,collectButton;
    Border railArt;
    bool expanded, comparing, retainComparison;
    double panelOffset;
    bool restoreOffset;
    ClientColors baseline;
    static bool Contrast {get{return SystemParameters.HighContrast;}}
    static Brush NavInk {get{return Contrast?SystemColors.WindowTextBrush:B("#E1E4F8");}}
    readonly string[] subtitles={
        "选择一套外观，在预览中查看变化。","调整背景构图与文字可读性。","单独装饰项目列表，或与聊天区共用全景。","搭配窗口纹样和会话标题下的光线。",
        "选择开场动画，分别调整音乐、配音和音效。","选择客户端启动方式，管理桌面与托盘入口。","查看运行状态，检查外观与启动问题。","分别调整客户端的浅色与深色方案。","统一消息、输入框与项目列表的配色和细节。",
        "收藏常用主题，安排日夜、轮换与项目外观。","设置托盘任务提醒，搭配各区域的纹样和配色。","阅读建议、主题体检和本机性能。"
    };
    [DllImport("dwmapi")]static extern int DwmSetWindowAttribute(IntPtr h,int attr,ref int value,int size);
    void FrameTheme(){
        var h=new WindowInteropHelper(this).Handle;
        if(h==IntPtr.Zero || SystemParameters.HighContrast)return;
        int night=o.DarkStudio?1:0;
        if(DwmSetWindowAttribute(h,20,ref night,4)!=0)DwmSetWindowAttribute(h,19,ref night,4);
    }
    static TextBlock Symbol(string icon,double size=15){
        return new TextBlock{Text=icon,FontFamily=new FontFamily("Segoe MDL2 Assets"),FontSize=size,VerticalAlignment=VerticalAlignment.Center};
    }
    Button CommandButton(string icon,string label,Action run,bool primary=false){
        var b=Btn("",run,primary);
        var line=new StackPanel{Orientation=Orientation.Horizontal};
        var glyph=Symbol(icon,14);glyph.Margin=new Thickness(0,0,8,0);
        line.Children.Add(glyph);line.Children.Add(new TextBlock{Text=label,VerticalAlignment=VerticalAlignment.Center});
        b.Content=line;AutomationProperties.SetName(b,label);
        return b;
    }
    void PlayPreview(){preview.StopMovie();UpdateMovieButton();play(new WindowInteropHelper(this).Handle,Copy(o));}
    void OpenWorkspace(){preview.StopMovie();UpdateMovieButton();if(LaunchWorkspace!=null)LaunchWorkspace();else ClientEntry.OpenNative();}
    Border Card(UIElement child,Thickness pad){
        return new Border{Background=surface,BorderThickness=new Thickness(1),BorderBrush=edge,CornerRadius=new CornerRadius(16),Child=child,Padding=pad};
    }
    FrameworkElement Navigation(){
        var nav=new DockPanel();
        railArt=null;railHue=null;
        var frame=new Grid{Background=Contrast?(Brush)SystemColors.WindowBrush:new LinearGradientBrush(
            (Color)ColorConverter.ConvertFromString(o.DarkStudio?"#1A1E2E":"#23283E"),
            (Color)ColorConverter.ConvertFromString("#101525"),90)};
        if(!Contrast){
            var veil=new LinearGradientBrush(Colors.Transparent,Colors.White,90);
            veil.GradientStops.Add(new GradientStop(Color.FromArgb(27,255,255,255),.36));
            veil.GradientStops.Add(new GradientStop(Colors.White,.72));
            railArt=new Border{IsHitTestVisible=false,VerticalAlignment=VerticalAlignment.Bottom,
                OpacityMask=veil,Opacity=.7};
            frame.Children.Add(railArt);
        }
        frame.Children.Add(nav);
        brandBlock=new DockPanel();
        var brand=brandBlock;
        compactToggle=Btn("",ToggleNavigation);
        compactToggle.Content=Symbol("\uE700",16);
        compactToggle.Background=Brushes.Transparent;compactToggle.Foreground=NavInk;
        compactToggle.Margin=new Thickness();compactToggle.Padding=new Thickness(7);
        AutomationProperties.SetAcceleratorKey(compactToggle,"Ctrl+B");
        Add(brand,compactToggle,Dock.Right);
        brandMark=Compass();brandMark.Width=30;brandMark.Margin=new Thickness(0,0,7,0);
        Add(brand,brandMark,Dock.Left);
        var label=new StackPanel{VerticalAlignment=VerticalAlignment.Center};brandCaption=label;
        var title=Text("Codex Dragon",16);brandName=title;title.TextWrapping=TextWrapping.NoWrap;
        title.Foreground=Contrast?NavInk:Brushes.White;title.FontFamily=new FontFamily("Segoe UI Semibold");title.Margin=new Thickness(0);
        var tag=Text("外观中心  ·  "+typeof(DragonStudio).Assembly.GetName().Version.ToString(3),11,true);tag.Margin=new Thickness(0,3,0,0);tag.Foreground=Contrast?NavInk:B("#BDC1DC");
        label.Children.Add(title);label.Children.Add(tag);brand.Children.Add(label);Add(nav,brand,Dock.Top);
        nightToggle=ClientModeRail();
        Add(nav,nightToggle,Dock.Bottom);
        var tabs=new StackPanel{Margin=new Thickness(12,0,10,0)};
        navTabs=tabs;
        foreach(int i in navOrder){
            if(i==0||i==OptimizePage){
                var group=Text(i==0?"外观":"启动与管理",11,true);
                group.Foreground=Contrast?NavInk:B("#AFB4D4");group.Margin=new Thickness(13,i==0?5:22,0,7);tabs.Children.Add(group);
            }
            int k=i;
            var b=CommandButton(icons[k],titles[k],()=>Build(k));
            b.ToolTip=titles[k]+(k==10?"":k==OptimizePage?"    Ctrl+K":"    Ctrl+"+(Array.IndexOf(shortcuts,k)+1));
            if(k==OptimizePage)AutomationProperties.SetAcceleratorKey(b,"Ctrl+K");
            var symbol=(TextBlock)((StackPanel)b.Content).Children[0];
            symbol.Width=20;symbol.Margin=new Thickness(0,0,10,0);symbol.FontSize=16;
            b.HorizontalContentAlignment=HorizontalAlignment.Left;b.Padding=new Thickness(12,11,3,11);
            b.Margin=new Thickness(0,1,0,1);b.FontSize=14;b.Foreground=NavInk;
            b.Background=Brushes.Transparent;
            b.Tag=k;tabs.Children.Add(b);
        }
        PreviewKeyDown-=NavigationShortcut;PreviewKeyDown+=NavigationShortcut;
        nav.Children.Add(new ScrollViewer{Content=tabs,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});
        return new Border{BorderThickness=new Thickness(0,0,1,0),BorderBrush=Contrast?edge:B("#303149"),Child=frame};
    }
    void NavigationShortcut(object sender,KeyEventArgs e){
        if(e.Handled||libraryBusy||expanded||e.Key!=Key.B||Keyboard.Modifiers!=ModifierKeys.Control)return;
        e.Handled=true;if(!e.IsRepeat)ToggleNavigation();
    }
    void ToggleNavigation(){
        compactRail=!compactRail;
        var root=(FrameworkElement)Content;
        Adapt(root.ActualWidth,root.ActualHeight);
    }
    void StyleNav(Button b){
        int k=(int)b.Tag;
        bool active=k==page;
        b.FontWeight=active?FontWeights.SemiBold:FontWeights.Normal;
        b.Foreground=active?(Contrast?SystemColors.HighlightTextBrush:Brushes.White):NavInk;
        var symbol=(TextBlock)((StackPanel)b.Content).Children[0];
        var palette=CrownArt.Palette(railHue);
        symbol.Foreground=!Contrast && active?new SolidColorBrush(palette.Gold):b.Foreground;
        var baseColor=ColorOf("#1B203A");
        b.Background=active?(Contrast?accent:new LinearGradientBrush(
            GalleryBlend(baseColor,palette.Body,.46),GalleryBlend(baseColor,palette.Shadow,.35),0)):Brushes.Transparent;
        b.BorderBrush=active&&!Contrast?new SolidColorBrush(WithOpacity(palette.Light,59)):Brushes.Transparent;
        b.BorderThickness=new Thickness(1);
        AutomationProperties.SetHelpText(b,active?"当前页面":subtitles[k]);
    }
    Border Film(){
        bool first=o.FirstLight;
        if(filmCover==null||coverIsFirstLight!=first){
            using(var stream=typeof(DragonStudio).Assembly.GetManifestResourceStream(IntroFilms.Cover(first)))
                filmCover=BitmapFrame.Create(stream,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
            filmCover.Freeze();
            coverIsFirstLight=first;
        }
        var cover=filmCover;
        var frame=new Grid();
        var art=new ImageBrush(cover){Stretch=Stretch.UniformToFill,AlignmentY=AlignmentY.Top};
        var rect=new Border{Background=art,CornerRadius=new CornerRadius(13)};
        frame.Children.Add(rect);
        var shade=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(1,0)};
        shade.GradientStops.Add(new GradientStop(Color.FromArgb(247,13,18,43),0));
        shade.GradientStops.Add(new GradientStop(Color.FromArgb(218,16,22,52),.28));
        shade.GradientStops.Add(new GradientStop(Color.FromArgb(0,21,23,50),.54));
        frame.Children.Add(new Border{Background=shade,CornerRadius=new CornerRadius(13)});
        var copy=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(24,0,0,0)};
        var over=Text(first?"A S T R A     /     初光":"A S T R A     /     超新星",11);over.Foreground=B("#F1D49B");over.FontWeight=FontWeights.SemiBold;
        over.Margin=new Thickness(0,0,0,4);copy.Children.Add(over);
        var film=Text(first?"First Light":"Genesis III",30);film.FontFamily=new FontFamily("Georgia");film.FontStyle=FontStyles.Italic;
        film.FontWeight=FontWeights.Normal;film.Foreground=Brushes.White;film.Margin=new Thickness(0,0,0,11);
        copy.Children.Add(film);
        var playButton=CommandButton("\uE768","预览片头",PlayPreview);playButton.Background=B("#F5FFFFFF");playButton.Foreground=B("#272643");playButton.FontWeight=FontWeights.SemiBold;
        playButton.Padding=new Thickness(13,7,13,7);playButton.Margin=new Thickness();playButton.HorizontalAlignment=HorizontalAlignment.Left;
        playButton.ToolTip="按当前声音设置预览，单击或按 Esc 跳过";copy.Children.Add(playButton);
        frame.Children.Add(copy);
        // Keep the face in frame for both compact and wide previews.
        frame.SizeChanged+=delegate{
            double w=frame.ActualWidth,h=frame.ActualHeight;
            if(w<1||h<1)return;
            // Keep the eyes and the star ring in frame during the dive.
            double cropWidth=first?.90:.97;
            double portion=Math.Min(1,cropWidth*(h/w)*cover.PixelWidth/cover.PixelHeight);
            art.Viewbox=new Rect(0,Math.Max(0,Math.Min(1-portion,(first?.40:.46)-portion*.53)),cropWidth,portion);
            film.FontSize=w<355?21:h<130?22:w>620?34:30;
            copy.Margin=new Thickness(w<355?17:24,0,0,0);
        };
        return new Border{Child=frame,Height=134,Margin=new Thickness(0,0,0,14)};
    }
    void Adapt(double w,double h){
        if(rail==null||w<300)return;
        bool narrow=w<980,shortWindow=h<590;
        rail.Width=compactRail?68:narrow?174:202;
        brandMark.Visibility=brandCaption.Visibility=compactRail?Visibility.Collapsed:Visibility.Visible;
        string toggleTitle=compactRail?"展开导航":"收起导航";
        AutomationProperties.SetName(compactToggle,toggleTitle);
        compactToggle.ToolTip=toggleTitle+"    Ctrl+B";
        compactToggle.Width=compactRail?40:30;
        compactToggle.Height=compactRail?38:31;
        AdaptClientMode(shortWindow);
        navTabs.Margin=compactRail?new Thickness(9,0,9,0):new Thickness(12,0,10,0);
        if(railArt!=null){
            double room=h-536;
            railArt.Height=room<144?0:Math.Min(rail.Width*1.63,room);
            railArt.Opacity=Math.Min(.68,Math.Max(0,(room-126)*.007));
        }
        if(subtitle!=null)subtitle.Visibility=h<560?Visibility.Collapsed:Visibility.Visible;
        brandBlock.Margin=compactRail?new Thickness(13,shortWindow?7:15,13,10):
            new Thickness(narrow?10:15,shortWindow?8:16,8,shortWindow?5:14);
        brandName.FontSize=narrow?13:15;
        foreach(var item in navTabs.Children){
            var tab=item as Button;
            if(tab==null){
                var group=(TextBlock)item;
                group.Visibility=compactRail?Visibility.Collapsed:Visibility.Visible;
                group.Margin=new Thickness(13,group.Text=="外观"?3:shortWindow?6:14,0,shortWindow?3:6);
                continue;
            }
            var row=(StackPanel)tab.Content;
            var glyph=(TextBlock)row.Children[0];
            glyph.TextAlignment=TextAlignment.Center;glyph.Margin=new Thickness(0,0,compactRail?0:10,0);
            row.Children[1].Visibility=compactRail?Visibility.Collapsed:Visibility.Visible;
            tab.HorizontalContentAlignment=compactRail?HorizontalAlignment.Center:HorizontalAlignment.Left;
            double pad=shortWindow?3:h<650?5:h<720?7:9;
            tab.Padding=new Thickness(compactRail?0:11,pad,compactRail?0:3,pad);
        }
        if(galleryHero!=null){AdaptHome(w-rail.Width,h);return;}
        if(page==OptimizePage)return;
        if(browseCrown)return;
        // A small desktop work area can be narrower than the usual minimum
        // window. Keep the action bar usable and let the inspector scroll.
        bool stacked=!expanded && w<825;
        DockPanel.SetDock(panel,stacked?Dock.Bottom:Dock.Right);
        panel.Width=stacked?double.NaN:Math.Max(293,Math.Min(372,w*.30));
        double body=h-(h<560?125:153);
        double minimum=page==3?344:page==7?290:250;
        panel.Height=stacked?Math.Max(132,Math.Min(body*.51,body-minimum)):double.NaN;
        if(previewCaption!=null&&!SamplePicker)previewCaption.Text=w<945&&!expanded?"预览":"工作区预览";
        if(footerTip!=null)footerTip.Visibility=!expanded&&(h<570||w<956||page==0||page==4)?Visibility.Collapsed:Visibility.Visible;
        if(crownDetail!=null){
            crownDetail.Height=h<650||stacked?112:126;
            crownDetail.Margin=new Thickness(0,0,0,h<585?7:12);
            ScaleDetail();
        }
        if(banner!=null){
            banner.Height=w<980||h<650?114:Math.Min(211,h*.211);
            banner.Visibility=h<585||w<910||expanded?Visibility.Collapsed:Visibility.Visible;
            if(previewAction!=null)previewAction.Visibility=banner.Visibility==Visibility.Visible?Visibility.Collapsed:Visibility.Visible;
        }
        if(previewCard!=null)previewCard.Margin=stacked?new Thickness(0,0,0,10):
            new Thickness(0,0,expanded?0:w<980?11:16,0);
    }
    bool paletteApplied,paletteDark,paletteContrast;
    void Appearance(){
        bool d=o.DarkStudio;
        if(paletteApplied && paletteDark==d && paletteContrast==Contrast)return;
        paletteDark=d;paletteContrast=Contrast;paletteApplied=true;
        Background=B(d?"#141723":"#F5F6FA");ink=B(d?"#F3F5FA":"#1B2236");
        muted=B(d?"#B6BDCF":"#5F6780");soft=B(d?"#292E40":"#ECEFF5");
        surface=B(d?"#1C2130":"#FFFFFF");edge=B(d?"#333A4C":"#DDE2ED");
        tint=B(d?"#333954":"#E7EBFF");link=B(d?"#C0CBFF":"#4656AC");
        accent=B(d?"#5263BE":"#4858B0");
        if(SystemParameters.HighContrast){
            Background=surface=SystemColors.WindowBrush;ink=muted=link=SystemColors.WindowTextBrush;
            soft=tint=SystemColors.ControlBrush;edge=SystemColors.WindowTextBrush;accent=SystemColors.HighlightBrush;
        }
        Resources["TrackOn"]=B(d?"#977FF7":"#6654C9");
        Resources["TrackOff"]=B(d?"#7F839C":"#7A7E95");
        Resources["TrackWell"]=B(d?"#41455D":"#E1E3EF");
        Resources["FocusRing"]=Contrast?SystemColors.HighlightBrush:B(d?"#FFDC9C":"#7965D9");
        Resources["FocusInset"]=Contrast?SystemColors.WindowTextBrush:B(d?"#191630":"#FFFFFF");
        Foreground=ink;
        FrameTheme();
    }
    FrameworkElement LaunchPane(NativeWindowApi.Host host){
        var content=new StackPanel();
        if(page==5){
            var film=Film();film.Height=148;film.Margin=new Thickness(0,0,4,22);content.Children.Add(film);
        }
        var line=new DockPanel{Margin=new Thickness(0,0,0,7)};
        var sign=Symbol(page==5?"\uE7F4":"\uE9D9",18);sign.Foreground=link;
        Add(line,new Border{Background=tint,CornerRadius=new CornerRadius(9),Padding=new Thickness(10),Child=sign,Margin=new Thickness(0,0,11,0)},Dock.Left);
        var top=Text(showcase?"独立体验":host==null?"客户端未运行":"Codex 已运行",17);top.VerticalAlignment=VerticalAlignment.Center;
        line.Children.Add(top);content.Children.Add(line);
        if(showcase){
            content.Children.Add(Text("可以切换主题、试用配色和预览片头。体验模式不连接客户端或眼镜，也不会保存你的设置。",13,true));
            content.Children.Add(Text("要应用外观，请退出旧版龙娘托盘，再启动新版 Codex Dragon。",13,true));
            return Card(new ScrollViewer{Content=content,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled},new Thickness(20,19,12,15));
        }
        string note=ClientEntry.Describe(host);
        bool missing=note.Contains("缺少商店身份");
        var info=Text(note,13,true);
        if(host==null)info.Text="启动后将自动识别 Microsoft Store 版 Codex。";
        if(missing){
            info.Foreground=B(o.DarkStudio?"#FFE1A5":"#7C4603");info.Margin=new Thickness();
            content.Children.Add(new Border{Background=B(o.DarkStudio?"#413425":"#FFF2D8"),CornerRadius=new CornerRadius(8),
                Padding=new Thickness(12,9,12,9),Margin=new Thickness(0,2,4,11),Child=info});
        }else{info.Margin=new Thickness(0,0,0,13);content.Children.Add(info);}
        if(page==5){
            var open=CommandButton("\uE7F4",offline?"打开 Codex":host==null?"启动客户端":"返回客户端",OpenWorkspace,true);
            open.HorizontalAlignment=HorizontalAlignment.Left;
            content.Children.Add(open);
            content.Children.Add(Text(offline?"旧版托盘仍在运行，此处使用官方入口。保存并重启龙娘工具后，新装饰生效。":"已运行时会唤回现有窗口。更改启动方式后，保存并完全退出客户端，下次启动生效。",12,true));
        }else{
            content.Children.Add(Text(status().Split('\n')[0]));
            var refresh=new WrapPanel();
            refresh.Children.Add(CommandButton("\uE72C","刷新状态",()=>Build(page)));
            if(host!=null && host.Window!=IntPtr.Zero)
                refresh.Children.Add(Btn("修复任务栏图标",()=>{MessageBox.Show(this,ShellIdentity.Check(host.Window,true),Title);Build(page);}));
            content.Children.Add(refresh);
            content.Children.Add(new Border{Height=1,Background=edge,Margin=new Thickness(0,19,0,15)});
            content.Children.Add(Text("本机资源检查",16));
            var progress=Text("检查壁纸脚本、图片、视频封面与片头分轨。",13,true);
            content.Children.Add(progress);
            Button inspect=null;
            inspect=CommandButton("\uE73E","检查资源",()=>{
                inspect.IsEnabled=false;progress.Text="正在检查本地文件…";
                System.Threading.Tasks.Task.Factory.StartNew(()=>DragonTray.CheckAssets()).ContinueWith(result=>{
                    inspect.IsEnabled=true;
                    progress.Text=result.Status==System.Threading.Tasks.TaskStatus.RanToCompletion&&result.Result==0?
                        "资源检查通过。视频播放效果可在「片头与声音」中确认。":"部分资源缺失或无法读取，请完整解压运行包。";
                },System.Threading.Tasks.TaskScheduler.FromCurrentSynchronizationContext());
            });
            inspect.HorizontalAlignment=HorizontalAlignment.Left;content.Children.Add(inspect);
        }
        content.Children.Add(new Border{Height=1,Background=edge,Margin=new Thickness(0,19,0,15)});
        content.Children.Add(Text("本次使用官方入口",15));
        content.Children.Add(Text(host==null?"保留片头和顶栏，暂不连接聊天壁纸。":"当前客户端仍在运行，使用官方入口只会唤回窗口。",12,true));
        var official=CommandButton("\uE8A7","从官方入口启动",ClientEntry.OpenNative);official.HorizontalAlignment=HorizontalAlignment.Left;
        content.Children.Add(official);
        return Card(new ScrollViewer{Content=content,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled},new Thickness(20,19,12,15));
    }
    void TogglePreview(){
        if(page==5||page==6||page==OptimizePage)return;
        if(!expanded)panelOffset=inspector.VerticalOffset;
        else restoreOffset=true;
        expanded=!expanded;
        if(!expanded && page==0)comparing=false;
        RebuildPreview();
    }
    void RebuildPreview(){
        retainComparison=comparing;
        try{Build(page);}finally{retainComparison=false;}
    }
    void ToggleCompare(){
        comparing=!comparing;
        comparisonMode=null;
        if(comparing)baseline=colors.OriginalCopy();
        RebuildPreview();
    }
    int lastNav=-1,layoutVersion;
    void FrameLayout(int index,double offset){
        refreshOptimization=null;
        collectButton=null;compareButton=null;previewCaption=null;subtitle=null;galleryHero=null;
        if(restoreOffset){offset=panelOffset;restoreOffset=false;}
        Appearance();
        layoutVersion++;
        // Keep the navigation and its automation tree attached across page
        // changes. A palette change rebuilds them with the new contrast.
        var root=Content as DockPanel;
        if(root==null || rail==null || railNight!=o.DarkStudio || railContrast!=Contrast){
            root=new DockPanel{Background=Background};
            railNight=o.DarkStudio;railContrast=Contrast;rail=Navigation();
            Add(root,rail,Dock.Left);
            lastNav=-1;
        }else if(root.Children.Count>1){
            root.Children.RemoveAt(1);
        }
        // Switching between a fixed mode and system can keep the same palette.
        // Update the selection even when the navigation itself was reused.
        SyncClientModeRail();
        rail.Visibility=Visibility.Visible;
        if(lastNav!=page){
            foreach(var child in navTabs.Children){
                var tab=child as Button;
                if(tab!=null&&(lastNav<0 || (int)tab.Tag==lastNav || (int)tab.Tag==page))StyleNav(tab);
            }
            lastNav=page;
        }
        var main=new DockPanel{Margin=new Thickness(20,17,20,12)};
        var footer=new DockPanel{Margin=new Thickness(0,11,0,0)};
        save=Btn(offline?"保存设置":"保存并应用",Commit,true);
        save.ToolTip=offline?"保存后重启龙娘工具生效  (Ctrl+S)":"立即应用，留在当前页继续调整  (Ctrl+S)";
        save.Padding=new Thickness(18,10,18,10);save.Margin=new Thickness(6,3,0,3);Add(footer,save,Dock.Right);
        if(showcase)save.Visibility=Visibility.Collapsed;
        var cancel=Btn(showcase?"退出体验":"关闭",Close,showcase);cancel.IsCancel=true;cancel.ToolTip="关闭外观中心  (Esc)";Add(footer,cancel,Dock.Right);
        undo=Btn("撤销修改",()=>{pendingPaletteToken=null;o=Copy(initial);RememberSelection(o);ResetClientColors(false);ResetAutomation();Build(page);});
        undo.Background=Brushes.Transparent;Add(footer,undo,Dock.Right);
        state=Text("",13,true);state.VerticalAlignment=VerticalAlignment.Center;
        state.TextWrapping=TextWrapping.NoWrap;state.TextTrimming=TextTrimming.CharacterEllipsis;
        FooterTools(footer);Add(main,footer,Dock.Bottom);
        banner=null;footerTip=null;crownDetail=null;crownSample=null;detailScale=null;sampleName=null;sampleFlash=null;
        syncChoices=null;sampleSurface=null;
        if(preview==null)preview=new StudioPreview{Changed=SyncPicture};
        else if(stage!=null)stage.Child=null;
        preview.Value=o;preview.Palette=colors;preview.Dark=darkPreview;preview.ColorSample=page==7;preview.Conversation=page>=8||page==0;
        preview.SidebarEditor=page==2;
        preview.Side=preview.SidebarEditor&&o.SidebarMode=="independent";
        preview.IsHitTestVisible=(page==1||page==2&&(o.SidebarMode=="shared"||preview.Side))&&!o.NativeLaunch&&(preview.Side?o.Sidebar.Enabled:o.Enabled);
        preview.InvalidateVisual();stats=null;
        if(page==OptimizePage){
            settings=null;panel=null;previewCard=null;stage=null;movieButton=null;
            inspector=OptimizationCenter(offset);
            main.Children.Add(inspector);
            Mount(root,main);
            return;
        }
        if(page==0&&!expanded){
            main.Margin=new Thickness();
            footer.Margin=new Thickness(22,7,22,10);
            settings=null;panel=null;previewCard=null;
            stage=new Viewbox{Child=preview,Visibility=Visibility.Collapsed};
            Add(main,stage,Dock.Top);
            main.Children.Add(Home(offset));
            Mount(root,main);
            return;
        }
        var head=new DockPanel{Margin=new Thickness(1,0,0,15)};
        previewAction=null;

        if(page!=5 && page!=6 && !expanded){
            var play=page>=8?CommandButton("\uEB9F","挑选壁纸",()=>Build(0)):
                page==3?CommandButton(browseCrown?"\uE72B":"\uE8FD",browseCrown?"返回编辑":"对比纹样",ToggleCrownBoard):
                CommandButton("\uE768","预览片头",PlayPreview);
            previewAction=play;
            play.VerticalAlignment=VerticalAlignment.Center;play.Margin=new Thickness(0,0,page==0?9:0,0);play.Background=surface;Add(head,play,Dock.Right);
        }
        var title=new StackPanel();
        var heading=Text(titles[index],25);heading.Margin=new Thickness(0,0,0,4);title.Children.Add(heading);
        var sub=Text(browseCrown?"选择一行试用，按 Esc 返回编辑。":subtitles[page],13,true);subtitle=sub;sub.Margin=new Thickness();title.Children.Add(sub);
        if(!expanded)head.Children.Add(SectionTitle(title));Add(main,head,Dock.Top);
        if(browseCrown){
            settings=null;panel=null;previewCard=null;
            stage=null;movieButton=null;inspector=null;
            main.Children.Add(CrownBoard());
            Mount(root,main);return;
        }
        settings=new StackPanel{Margin=new Thickness(18,8,14,11)};
        var scroll=new ScrollViewer{Content=settings,Margin=new Thickness(0,7,0,7),VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        inspector=scroll;
        scroll.Loaded+=delegate{scroll.ScrollToVerticalOffset(offset);};
        panel=Card(scroll,new Thickness());Add(main,panel,Dock.Right);
        if(page==5||page==6){
            previewCard=LaunchPane(showcase?null:NativeWindowApi.CodexHost(IntPtr.Zero,true));
        }else{
            var col=new DockPanel();
            if(page==3&&!expanded)Add(col,Detail(),Dock.Top);
            if(page==4&&!expanded){banner=Film();Add(col,banner,Dock.Top);}
            var metrics=store.ReadMetrics();
            SizeSample(metrics);
            // The actual dock may be collapsed. Keep a local sample for the
            // sidebar editor, including its full-screen preview without cards.
            if(preview.SidebarEditor&&preview.SideFraction<=0)preview.SideFraction=.20;
            stage=new Viewbox{Child=preview,Stretch=Stretch.Uniform};
            var stagePanel=new DockPanel();
            var bar=new DockPanel{Margin=new Thickness(0,0,0,9)};
            var zoom=CommandButton(expanded?"\uE73F":"\uE740",expanded?"还原预览":"放大预览",TogglePreview);
            zoom.Content=Symbol(expanded?"\uE73F":"\uE740",15);
            zoom.ToolTip=(expanded?"还原预览":"放大预览")+"  (F11)";
            zoom.Padding=new Thickness(8);zoom.Margin=new Thickness(7,0,0,0);zoom.Background=soft;Add(bar,zoom,Dock.Right);
            movieButton=Btn("",ToggleMovie);movieButton.Padding=new Thickness(8);movieButton.Margin=new Thickness(7,0,0,0);
            Add(bar,movieButton,Dock.Right);
            var choices=new UniformGrid{Columns=2};
            foreach(bool night in new[]{false,true}){
                var change=Btn(night?"深色":"浅色",()=>ToggleClientMode(night));
                change.ToolTip=comparing?"仅对照原样，不改动设置":showcase?"仅切换体验外观":("保存后 Codex 也将使用"+(night?"深色":"浅色")+"。按 Ctrl+2 可选跟随系统。");
                change.Padding=new Thickness(12,4,12,4);change.Margin=new Thickness(0);change.FontSize=12;
                if(PreviewDark!=night){change.Background=Brushes.Transparent;change.Foreground=muted;}
                else {change.FontWeight=FontWeights.SemiBold;change.Background=surface;change.Foreground=link;}
                choices.Children.Add(change);
            }
            Add(bar,new Border{CornerRadius=new CornerRadius(9),Padding=new Thickness(3),Background=soft,Child=choices},Dock.Right);
            compareButton=Btn("查看原样",ToggleCompare);
            compareButton.ToolTip="在上次保存的外观和当前修改之间切换";
            compareButton.FontSize=12;compareButton.Padding=new Thickness(9,6,9,6);compareButton.Margin=new Thickness(0,0,7,0);
            Add(bar,compareButton,Dock.Right);
            if(page==0 && expanded && !showcase){
                collectButton=CommandButton("\uE74E","保存为主题",SaveAsTheme);
                collectButton.ToolTip="将当前外观存入「我的主题」";
                collectButton.Margin=new Thickness(0,0,7,0);collectButton.Padding=new Thickness(11,6,11,6);
                collectButton.Background=tint;collectButton.Foreground=link;
                Add(bar,collectButton,Dock.Right);
            }
            var caption=Text("工作区预览",15);previewCaption=caption;caption.TextWrapping=TextWrapping.NoWrap;caption.TextTrimming=TextTrimming.CharacterEllipsis;caption.FontWeight=FontWeights.SemiBold;caption.VerticalAlignment=VerticalAlignment.Center;
            if(metrics.SharedWidth>0)caption.ToolTip="最近窗口 "+metrics.SharedWidth+" × "+metrics.SharedHeight;
            bar.Children.Add(caption);Add(stagePanel,bar,Dock.Top);
            var labels=new UniformGrid{Columns=3,Margin=new Thickness(0,10,0,0)};
            for(int i=0;i<3;i++){
                var text=Text("",12,true);text.Margin=new Thickness(0,2,0,0);
                text.HorizontalAlignment=i==0?HorizontalAlignment.Left:i==1?HorizontalAlignment.Center:HorizontalAlignment.Right;
                labels.Children.Add(text);
            }
            stats=labels;
            if(page!=0&&page!=3&&page!=4&&page!=7&&page<8&&!expanded)Add(stagePanel,labels,Dock.Bottom);
            if(page==7&&!expanded&&colors.Error==null)Add(stagePanel,ToneSelector(),Dock.Bottom);
            if(SamplePicker)Add(stagePanel,SceneBar(metrics),Dock.Bottom);
            stagePanel.Children.Add(stage);
            footerTip=Text(page==7?"当前配色单独保存在客户端，不随龙娘主题导出。":
                page==10?"在龙娘托盘的「任务中心」查看进度。":
                page>=8?"对话为本地示例，按 F11 放大或还原预览。":
                page==3?"顶栏自动适应窗口宽度，空间不足时收起。":
                page==4?"按当前设置试听，单击画面或按 Esc 退出预览。":
                preview.IsHitTestVisible?"拖动预览调整构图，滚动鼠标缩放。":
                page==0?"选择主题后可对照原样，保存后生效。":showcase?"体验模式不会修改 Codex。":"保存后同步 Codex 深浅外观。按 Ctrl+2 可选跟随系统。",12,true);
            footerTip.Margin=new Thickness(2,10,0,0);Add(col,footerTip,Dock.Bottom);
            col.Children.Add(PreviewFrame(stagePanel));
            previewCard=col;
        }
        if(expanded){
            rail.Visibility=panel.Visibility=footer.Visibility=head.Visibility=Visibility.Collapsed;
            if(footerTip!=null)footerTip.Text="按 Esc 或 F11 返回编辑。";
        }
        main.Children.Add(previewCard);Mount(root,main);
    }
    void Mount(DockPanel root,DockPanel main){
        root.Children.Add(main);
        if(!ReferenceEquals(Content,root)){
            Content=root;
            root.SizeChanged+=delegate{if(ReferenceEquals(Content,root))Adapt(root.ActualWidth,root.ActualHeight);};
        }
        Adapt(root.ActualWidth>0?root.ActualWidth:Width,root.ActualHeight>0?root.ActualHeight:Height);
    }
}
