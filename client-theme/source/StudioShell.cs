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
using Shapes=System.Windows.Shapes;

sealed partial class DragonStudio
{
    internal Action LaunchWorkspace;
    Brush edge, tint, link;
    BitmapSource cover;
    Border banner;
    Button previewAction;
    StackPanel navTabs;
    TextBlock brandName;
    DockPanel brandBlock;
    FrameworkElement panel, rail, previewCard;
    TextBlock footerTip;
    readonly string[] subtitles={
        "选择主题，或从当前工作区开始调整。","调整背景构图与文字可读性。","单独装饰项目列表，或与聊天区共用全景。","调整窗口顶部的光线和壁纸过渡。",
        "选择开场动画，分别调整音乐、配音和音效。","选择客户端启动方式，管理桌面与托盘入口。","查看运行状态，检查外观与启动问题。","分别调整客户端的浅色与深色方案。"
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
    void PlayPreview(){play(new WindowInteropHelper(this).Handle,o);}
    void OpenWorkspace(){if(LaunchWorkspace!=null)LaunchWorkspace();else ClientEntry.OpenNative();}
    Border Card(UIElement child,Thickness pad){
        return new Border{Background=surface,BorderThickness=new Thickness(1),BorderBrush=edge,CornerRadius=new CornerRadius(14),Child=child,Padding=pad};
    }
    FrameworkElement Mark(){
        var g=new Grid{Width=35,Height=35,Margin=new Thickness(0,0,10,0),VerticalAlignment=VerticalAlignment.Center};
        g.Children.Add(new Shapes.Ellipse{Fill=B("#6253CB"),Margin=new Thickness(2)});
        g.Children.Add(new Shapes.Ellipse{Width=37,Height=13,Stroke=o.DarkStudio?B("#D0C6FF"):B("#AEA4ED"),StrokeThickness=1.1,
            RenderTransformOrigin=new Point(.5,.5),RenderTransform=new RotateTransform(-28)});
        g.Children.Add(new Shapes.Path{Data=Geometry.Parse("M17.5,6 C19,14 21,16 27,17.5 C21,19 19,21 17.5,29 C16,21 14,19 8,17.5 C14,16 16,14 17.5,6 Z"),Fill=Brushes.White});
        g.Children.Add(new Shapes.Ellipse{Width=4,Height=4,Fill=B("#F4CD83"),HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(0,6,3,0)});
        return g;
    }
    FrameworkElement Navigation(){
        var nav=new DockPanel();
        brandBlock=new DockPanel();
        var brand=brandBlock;
        Add(brand,Mark(),Dock.Left);
        var label=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        var title=Text("Codex Dragon",16);brandName=title;title.TextWrapping=TextWrapping.NoWrap;
        title.FontFamily=new FontFamily("Segoe UI Semibold");title.Margin=new Thickness(0);
        var tag=Text("外观中心  ·  "+typeof(DragonStudio).Assembly.GetName().Version.ToString(3),11,true);tag.Margin=new Thickness(0,2,0,0);
        label.Children.Add(title);label.Children.Add(tag);brand.Children.Add(label);Add(nav,brand,Dock.Top);
        var toggle=CommandButton(o.DarkStudio?"\uE706":"\uE708",o.DarkStudio?"浅色界面":"深色界面",()=>{o.DarkStudio=!o.DarkStudio;Build(page);});
        toggle.Margin=new Thickness(13,9,13,18);toggle.Background=soft;Add(nav,toggle,Dock.Bottom);
        var tabs=new StackPanel{Margin=new Thickness(12,0,10,0)};
        navTabs=tabs;
        foreach(int i in new[]{0,7,1,2,3,4,5,6}){
            if(i==0||i==4){
                var group=Text(i==0?"外观":"启动与管理",11,true);
                group.Margin=new Thickness(13,i==0?3:19,0,6);tabs.Children.Add(group);
            }
            int k=i;
            var b=CommandButton(icons[k],titles[k],()=>Build(k));
            var symbol=(TextBlock)((StackPanel)b.Content).Children[0];
            symbol.Width=20;symbol.Margin=new Thickness(0,0,10,0);symbol.FontSize=16;
            b.HorizontalContentAlignment=HorizontalAlignment.Left;b.Padding=new Thickness(12,11,3,11);
            b.Margin=new Thickness(0,1,0,1);b.Background=k==page?tint:Brushes.Transparent;
            if(k==page){b.FontWeight=FontWeights.SemiBold;b.Foreground=link;}
            AutomationProperties.SetHelpText(b,k==page?"当前页面":subtitles[k]);tabs.Children.Add(b);
        }
        nav.Children.Add(new ScrollViewer{Content=tabs,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});
        return new Border{BorderThickness=new Thickness(0,0,1,0),BorderBrush=edge,Background=surface,Child=nav};
    }
    Border Film(){
        if(cover==null){
            using(var stream=typeof(DragonStudio).Assembly.GetManifestResourceStream("dragon.astra.jpg"))
                cover=BitmapFrame.Create(stream,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
            cover.Freeze();
        }
        var frame=new Grid();
        var art=new ImageBrush(cover){Stretch=Stretch.UniformToFill,AlignmentY=AlignmentY.Top};
        var rect=new Border{Background=art,CornerRadius=new CornerRadius(13)};
        frame.Children.Add(rect);
        var shade=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(1,0)};
        shade.GradientStops.Add(new GradientStop(Color.FromArgb(247,13,18,43),0));
        shade.GradientStops.Add(new GradientStop(Color.FromArgb(218,16,22,52),.28));
        shade.GradientStops.Add(new GradientStop(Color.FromArgb(0,21,23,50),.54));
        frame.Children.Add(new Border{Background=shade,CornerRadius=new CornerRadius(13)});
        var copy=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(20,0,0,0)};
        var over=Text("A S T R A    /    6.3",10);over.Foreground=B("#F1D49B");over.FontWeight=FontWeights.SemiBold;
        over.Margin=new Thickness(0,0,0,4);copy.Children.Add(over);
        var film=Text("First Light",23);film.FontFamily=new FontFamily("Georgia");film.FontStyle=FontStyles.Italic;
        film.FontWeight=FontWeights.Normal;film.Foreground=Brushes.White;film.Margin=new Thickness(0,0,0,9);
        copy.Children.Add(film);
        var playButton=CommandButton("\uE768","预览片头",PlayPreview);playButton.Background=B("#2FFFFFFF");playButton.Foreground=Brushes.White;
        playButton.Padding=new Thickness(11,6,11,6);playButton.Margin=new Thickness();playButton.HorizontalAlignment=HorizontalAlignment.Left;
        playButton.ToolTip="按当前声音设置预览，单击或按 Esc 跳过";copy.Children.Add(playButton);
        frame.Children.Add(copy);
        // Keep the face in frame for both compact and wide previews.
        frame.SizeChanged+=delegate{
            double w=frame.ActualWidth,h=frame.ActualHeight;
            if(w<1||h<1)return;
            // Keep Astra's gaze and outstretched hand above the clouds.
            const double cropWidth=.92;
            double portion=Math.Min(1,cropWidth*(h/w)*cover.PixelWidth/cover.PixelHeight);
            art.Viewbox=new Rect(0,Math.Max(0,Math.Min(1-portion,.41-portion*.46)),cropWidth,portion);
            film.FontSize=w<388?18:23;
        };
        return new Border{Child=frame,Height=134,Margin=new Thickness(0,0,0,14)};
    }
    void Adapt(double w,double h){
        if(panel==null||rail==null||w<300)return;
        bool narrow=w<980,shortWindow=h<590;
        rail.Width=narrow?166:189;
        brandBlock.Margin=new Thickness(narrow?10:16,shortWindow?13:22,2,shortWindow?10:23);
        brandName.FontSize=narrow?14:16;
        foreach(var item in navTabs.Children){
            var tab=item as Button;
            if(tab!=null)tab.Padding=new Thickness(12,shortWindow?7:11,3,shortWindow?7:11);
        }
        panel.Width=Math.Max(293,Math.Min(360,w*.305));
        if(footerTip!=null)footerTip.Visibility=h<570||w<956?Visibility.Collapsed:Visibility.Visible;
        if(banner!=null){
            banner.Height=w<980||h<650?111:137;
            banner.Visibility=h<560||w<910?Visibility.Collapsed:Visibility.Visible;
            if(previewAction!=null)previewAction.Visibility=banner.Visibility==Visibility.Visible?Visibility.Collapsed:Visibility.Visible;
        }
        if(previewCard!=null)previewCard.Margin=new Thickness(0,0,w<980?11:16,0);
    }
    void Appearance(){
        bool d=o.DarkStudio;
        Background=B(d?"#161924":"#F3F5FA");ink=B(d?"#F2F3FC":"#20243A");
        muted=B(d?"#AFB6CF":"#5F667D");soft=B(d?"#2B3042":"#F0F2F8");
        surface=B(d?"#1E2230":"#FFFFFF");edge=B(d?"#32384C":"#E2E6F0");
        tint=B(d?"#363252":"#ECEAFF");link=B(d?"#B6ACFF":"#594BC8");
        accent=B(d?"#6958CE":"#594BC8");
        if(SystemParameters.HighContrast){
            Background=surface=SystemColors.WindowBrush;ink=muted=link=SystemColors.WindowTextBrush;
            soft=tint=SystemColors.ControlBrush;edge=SystemColors.WindowTextBrush;accent=SystemColors.HighlightBrush;
        }
        Foreground=ink;
        FrameTheme();
    }
    FrameworkElement LaunchPane(NativeWindowApi.Host host){
        var content=new StackPanel();
        var top=Text("客户端",16);top.Margin=new Thickness(0,0,0,7);content.Children.Add(top);
        string note=ClientEntry.Describe(host);
        bool missing=note.Contains("缺少商店身份");
        var info=Text(note,13,true);
        if(missing){
            info.Foreground=B(o.DarkStudio?"#FFE1A5":"#7C4603");info.Margin=new Thickness();
            content.Children.Add(new Border{Background=B(o.DarkStudio?"#413425":"#FFF2D8"),CornerRadius=new CornerRadius(8),
                Padding=new Thickness(12,9,12,9),Margin=new Thickness(0,2,4,11),Child=info});
        }else{info.Margin=new Thickness(0,0,0,13);content.Children.Add(info);}
        if(page==5){
            var open=CommandButton("\uE7F4",host==null?"启动客户端":"返回客户端",OpenWorkspace,true);
            open.HorizontalAlignment=HorizontalAlignment.Left;
            content.Children.Add(open);
            content.Children.Add(Text("已运行时会唤回现有窗口。更改启动方式后，保存并完全退出客户端，下次启动生效。",12,true));
        }else{
            content.Children.Add(Text(status().Split('\n')[0]));
            var refresh=new WrapPanel();
            refresh.Children.Add(CommandButton("\uE72C","刷新状态",()=>Build(page)));
            if(host!=null && host.Window!=IntPtr.Zero)
                refresh.Children.Add(Btn("检查任务栏图标",()=>{MessageBox.Show(this,ShellIdentity.Check(host.Window,true),Title);Build(page);}));
            content.Children.Add(refresh);
        }
        content.Children.Add(new Border{Height=1,Background=edge,Margin=new Thickness(0,19,0,15)});
        content.Children.Add(Text("本次使用官方入口",15));
        content.Children.Add(Text(host==null?"保留片头和顶栏，暂不连接聊天壁纸。":"当前客户端仍在运行，使用官方入口只会唤回窗口。",12,true));
        var official=CommandButton("\uE8A7","从官方入口启动",ClientEntry.OpenNative);official.HorizontalAlignment=HorizontalAlignment.Left;
        content.Children.Add(official);
        return Card(new ScrollViewer{Content=content,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled},new Thickness(20,19,12,15));
    }
    void FrameLayout(int index,double offset){
        Appearance();
        var root=new DockPanel{Background=Background};
        rail=Navigation();Add(root,rail,Dock.Left);
        var main=new DockPanel{Margin=new Thickness(19,17,19,12)};
        var footer=new DockPanel{Margin=new Thickness(0,11,0,0)};
        save=Btn("保存并应用",Commit,true);save.ToolTip="保存并应用当前修改  (Ctrl+S)";
        save.Padding=new Thickness(18,10,18,10);save.Margin=new Thickness(6,3,0,3);Add(footer,save,Dock.Right);
        var cancel=Btn("关闭",Close);cancel.IsCancel=true;cancel.ToolTip="关闭外观中心  (Esc)";Add(footer,cancel,Dock.Right);
        undo=Btn("撤销修改",()=>{o=Copy(initial);colors.Reset();Build(page);});
        undo.Background=Brushes.Transparent;Add(footer,undo,Dock.Right);
        state=Text("",12,true);state.VerticalAlignment=VerticalAlignment.Center;
        state.TextWrapping=TextWrapping.NoWrap;state.TextTrimming=TextTrimming.CharacterEllipsis;
        footer.Children.Add(state);Add(main,footer,Dock.Bottom);
        var head=new DockPanel{Margin=new Thickness(1,0,0,15)};
        previewAction=null;
        if(page==0){
            var open=CommandButton("\uE7F4","启动客户端",OpenWorkspace,true);
            open.VerticalAlignment=VerticalAlignment.Center;open.Margin=new Thickness(0);
            open.ToolTip="使用已保存的设置启动或唤回客户端";Add(head,open,Dock.Right);
        }else if(page!=5 && page!=6){
            var play=CommandButton("\uE768","预览片头",PlayPreview);
            previewAction=play;
            play.VerticalAlignment=VerticalAlignment.Center;play.Margin=new Thickness(0);play.Background=surface;Add(head,play,Dock.Right);
        }
        var title=new StackPanel();
        var heading=Text(titles[index],23);heading.Margin=new Thickness(0,0,0,4);title.Children.Add(heading);
        var sub=Text(subtitles[page],12,true);sub.Margin=new Thickness();title.Children.Add(sub);
        head.Children.Add(title);Add(main,head,Dock.Top);
        settings=new StackPanel{Margin=new Thickness(18,8,14,11)};
        var scroll=new ScrollViewer{Content=settings,Margin=new Thickness(0,7,0,7),VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        inspector=scroll;
        scroll.Loaded+=delegate{scroll.ScrollToVerticalOffset(offset);};
        panel=Card(scroll,new Thickness());Add(main,panel,Dock.Right);
        banner=null;footerTip=null;
        if(preview==null)preview=new StudioPreview{Changed=()=>Build(page)};
        else if(stage!=null)stage.Child=null;
        preview.Value=o;preview.Palette=colors;preview.Dark=darkPreview;preview.ColorSample=page==7;
        preview.Side=page==2&&o.SidebarMode=="independent";
        preview.IsHitTestVisible=(page==1||page==2&&(o.SidebarMode=="shared"||preview.Side))&&!o.NativeLaunch&&(preview.Side?o.Sidebar.Enabled:o.Enabled);
        preview.InvalidateVisual();stats=null;
        if(page==5||page==6){
            previewCard=LaunchPane(NativeWindowApi.CodexHost(IntPtr.Zero,true));
        }else{
            var col=new DockPanel();
            if(page==0||page==4){banner=Film();Add(col,banner,Dock.Top);}
            var metrics=store.ReadMetrics();
            double ratio=metrics.SharedHeight>0?metrics.SharedWidth/(double)metrics.SharedHeight:1.8;
            if(metrics.SharedWidth>0){
                preview.LayoutScale=760.0/metrics.SharedWidth;
                if(metrics.SideWidth>0)preview.SideFraction=Math.Min(.5,Math.Max(.10,metrics.SideWidth/(double)metrics.SharedWidth));
            }
            preview.Width=760;preview.Height=Math.Max(350,Math.Min(660,760/ratio+34));
            stage=new Viewbox{Child=preview,Stretch=Stretch.Uniform};
            var stagePanel=new DockPanel();
            var bar=new DockPanel{Margin=new Thickness(0,0,0,9)};
            var choices=new UniformGrid{Columns=2};
            foreach(bool night in new[]{false,true}){
                var change=Btn(night?"深色":"浅色",()=>{darkPreview=night;Build(page);});
                change.Padding=new Thickness(12,4,12,4);change.Margin=new Thickness(0);change.FontSize=12;
                if(darkPreview!=night){change.Background=Brushes.Transparent;change.Foreground=muted;}
                else {change.FontWeight=FontWeights.SemiBold;change.Background=surface;change.Foreground=link;}
                choices.Children.Add(change);
            }
            Add(bar,new Border{CornerRadius=new CornerRadius(9),Padding=new Thickness(3),Background=soft,Child=choices},Dock.Right);
            var caption=Text("工作区预览",14);caption.FontWeight=FontWeights.SemiBold;caption.VerticalAlignment=VerticalAlignment.Center;
            if(metrics.SharedWidth>0)caption.ToolTip=metrics.SharedWidth+" × "+metrics.SharedHeight;
            bar.Children.Add(caption);Add(stagePanel,bar,Dock.Top);
            var labels=new UniformGrid{Columns=3,Margin=new Thickness(0,10,0,0)};
            for(int i=0;i<3;i++){
                var text=Text("",12,true);text.Margin=new Thickness(0,2,0,0);
                text.HorizontalAlignment=i==0?HorizontalAlignment.Left:i==1?HorizontalAlignment.Center:HorizontalAlignment.Right;
                labels.Children.Add(text);
            }
            stats=labels;Add(stagePanel,labels,Dock.Bottom);
            stagePanel.Children.Add(stage);
            footerTip=Text(page==7?"当前配色单独保存在客户端，不随龙娘主题导出。":
                page==4?"按当前设置试听，单击画面或按 Esc 退出预览。":
                preview.IsHitTestVisible?"拖动预览调整构图，滚动鼠标缩放。":
                page==0?"主题与配色可分别调整，保存后生效。":"深浅切换仅用于预览，不改变客户端当前模式。",12,true);
            footerTip.Margin=new Thickness(2,10,0,0);Add(col,footerTip,Dock.Bottom);
            col.Children.Add(Card(stagePanel,new Thickness(15,12,15,13)));
            previewCard=col;
        }
        main.Children.Add(previewCard);root.Children.Add(main);Content=root;
        Adapt(ActualWidth>0?ActualWidth:Width,ActualHeight>0?ActualHeight:Height);
        root.SizeChanged+=delegate{if(ReferenceEquals(Content,root))Adapt(root.ActualWidth,root.ActualHeight);};
    }
}
