using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using System.Windows.Markup;
using System.Web.Script.Serialization;
using Opt=ChatWallpaper.Options;
using Pic=ChatWallpaper.PictureOptions;
using Microsoft.Win32;

sealed class DragonStudio:Window
{
    readonly ChatWallpaper store;
    readonly Opt initial;
    Opt o;
    public Opt Result {get;private set;}
    readonly Func<string> status;
    readonly Action<IntPtr,Opt> play;
    readonly JavaScriptSerializer json=new JavaScriptSerializer();
    readonly string[] titles={"主题","聊天壁纸","侧边栏","顶栏光效","片头与声音","启动方式","诊断与维护"};
    readonly string[] icons={"\uE790","\uEB9F","\uE700","\uE706","\uE768","\uE7E8","\uE9D9"};
    Brush ink,soft,surface,muted,accent;
    StackPanel settings;
    StudioPreview preview;
    int page;
    ScrollViewer inspector;
    static Brush B(string hex){return (Brush)new BrushConverter().ConvertFromString(hex);}
    public DragonStudio(ChatWallpaper store,Opt value,Func<string> status,Action<IntPtr,Opt> play)
    {
        this.store=store;this.status=status;this.play=play;initial=value;o=Copy(value);
        Title="Codex Dragon   /   外观中心"; FontFamily=new FontFamily("Microsoft YaHei UI");FontSize=13;
        Width=Math.Min(1130,SystemParameters.WorkArea.Width);Height=Math.Min(730,SystemParameters.WorkArea.Height);
        MinWidth=Math.Min(875,Width);MinHeight=Math.Min(550,Height);
        WindowStartupLocation=WindowStartupLocation.CenterScreen;UseLayoutRounding=true;
        using(var icon=System.Drawing.Icon.ExtractAssociatedIcon(System.Windows.Forms.Application.ExecutablePath)) Icon=Imaging.CreateBitmapSourceFromHIcon(icon.Handle,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
        Resources.Add(typeof(Button),XamlReader.Parse(@"<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'>
        <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'>
        <Border Background='{TemplateBinding Background}' CornerRadius='8' Padding='{TemplateBinding Padding}'><ContentPresenter VerticalAlignment='Center' HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}'/></Border>
        <ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter Property='Opacity' Value='0.78'/></Trigger>
        <Trigger Property='IsPressed' Value='True'><Setter Property='Opacity' Value='0.58'/></Trigger></ControlTemplate.Triggers>
        </ControlTemplate></Setter.Value></Setter></Style>"));
        Resources.Add(typeof(CheckBox),XamlReader.Parse(@"<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='CheckBox'>
        <Setter Property='Cursor' Value='Hand'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='CheckBox'>
        <DockPanel><Border Name='Rail' Background='#9A9BAF' Width='36' Height='21' CornerRadius='11' Margin='0,0,9,0'>
        <Ellipse Name='Thumb' Fill='White' Width='15' Height='15' Margin='3' HorizontalAlignment='Left'/></Border>
        <ContentPresenter VerticalAlignment='Center'/></DockPanel>
        <ControlTemplate.Triggers><Trigger Property='IsChecked' Value='True'><Setter TargetName='Thumb' Property='HorizontalAlignment' Value='Right'/>
        <Setter TargetName='Rail' Property='Background' Value='#7964D8'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>"));
        Resources.Add(typeof(Slider),XamlReader.Parse(@"<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Slider'>
        <Setter Property='Height' Value='20'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Slider'>
        <Grid><Border Height='5' CornerRadius='3' Background='#357A7894'/>
        <Track Name='PART_Track'>
        <Track.DecreaseRepeatButton><RepeatButton Command='Slider.DecreaseLarge'><RepeatButton.Template><ControlTemplate><Border Height='5' Background='#8774DC' CornerRadius='3'/></ControlTemplate></RepeatButton.Template></RepeatButton></Track.DecreaseRepeatButton>
        <Track.Thumb><Thumb Width='16' Height='16' Cursor='Hand'><Thumb.Template><ControlTemplate><Ellipse Stroke='#7965C6' StrokeThickness='3' Fill='White'/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
        <Track.IncreaseRepeatButton><RepeatButton Command='Slider.IncreaseLarge' Opacity='0'/></Track.IncreaseRepeatButton>
        </Track></Grid></ControlTemplate></Setter.Value></Setter></Style>"));
        Build(0);
    }
    Opt Copy(Opt v){return json.Deserialize<Opt>(json.Serialize(v));}
    TextBlock Text(string s,double size=13,bool quiet=false){
        return new TextBlock{Text=s,Foreground=quiet?muted:ink,FontSize=size,TextWrapping=TextWrapping.Wrap,
            Margin=new Thickness(0,4,0,6),FontWeight=size>=16?FontWeights.SemiBold:FontWeights.Normal};
    }
    Button Btn(string label,Action action,bool primary=false){
        var b=new Button{Content=label,Cursor=Cursors.Hand,Margin=new Thickness(0,4,6,4),Padding=new Thickness(13,9,13,9),
            Background=primary?accent:soft,Foreground=primary?Brushes.White:ink,HorizontalContentAlignment=HorizontalAlignment.Center};
        b.Click+=delegate{try{action();}catch(Exception e){MessageBox.Show(this,e.Message,Title);}};
        return b;
    }
    static void Add(DockPanel parent,UIElement el,Dock dock){DockPanel.SetDock(el,dock);parent.Children.Add(el);}
    void Row(params UIElement[] elements){var row=new WrapPanel();foreach(var el in elements)row.Children.Add(el);settings.Children.Add(row);}
    void Note(string label){settings.Children.Add(Text(label,12,true));}
    void Heading(string label){var h=Text(label,16);h.Margin=new Thickness(0,16,0,6);settings.Children.Add(h);}
    void Flag(string name,bool value,Action<bool> set,bool rebuild=false){
        var b=new CheckBox{Content=name,IsChecked=value,Foreground=ink,Margin=new Thickness(0,9,0,8),VerticalContentAlignment=VerticalAlignment.Center};
        b.Click+=delegate{set(b.IsChecked==true);if(rebuild)Build(page);else Refresh();};settings.Children.Add(b);
    }
    void Range(string label,int val,int min,int max,Action<int> set,string unit="%",int step=1){
        var r=new DockPanel{Margin=new Thickness(0,5,0,0)};
        var n=Text(val+unit,12,true);Add(r,n,Dock.Right);r.Children.Add(Text(label));settings.Children.Add(r);
        var bar=new Slider{Minimum=min,Maximum=max,Value=val,TickFrequency=step,SmallChange=step,LargeChange=step*5,IsSnapToTickEnabled=true,IsMoveToPointEnabled=true};
        bar.ValueChanged+=delegate{set((int)bar.Value);n.Text=(int)bar.Value+unit;Refresh();};settings.Children.Add(bar);
    }
    void Pick(string label,string labels,string values,string value,Action<string> set){
        var names=labels.Split('|');var ids=values.Split('|');
        settings.Children.Add(Text(label,12,true));
        var choices=new WrapPanel{Margin=new Thickness(0,0,0,9)};
        for(int i=0;i<names.Length;i++){
            int k=i;
            var option=Btn(names[k],()=>{set(ids[k]);Build(page);},ids[i]==value);
            option.Padding=new Thickness(10,7,10,7);
            choices.Children.Add(option);
        }
        settings.Children.Add(choices);
    }
    Panel stats;
    void Refresh(){preview.Value=o;preview.InvalidateVisual();
        ((TextBlock)stats.Children[0]).Text="壁纸   "+(o.Enabled?o.Strength+"%":"关");
        ((TextBlock)stats.Children[1]).Text="阅读保护   "+o.Reading+"%";
        ((TextBlock)stats.Children[2]).Text="晶体   "+(o.TopLight==true?o.Light+"%":"关");
    }
    void ResetVisual(string preset){
        if(preset=="native"){o.Enabled=false;o.TopLight=false;o.SidebarMode="off";o.IntroMode="off";o.NativeLaunch=true;}
        else {
            if(o.NativeLaunch && o.IntroMode=="off")o.IntroMode=initial.IntroMode;
            o.NativeLaunch=false;o.Enabled=true;o.TopLight=true;o.Image=preset=="portrait"?DragonContext.PortraitPath:null;
            o.Strength=preset=="portrait"?44:preset=="soft"?24:40;
            o.Reading=preset=="soft"?81:68;o.ReadWidth=58;o.Edge=115;o.Light=preset=="soft"?35:62;
            o.SidebarMode=preset=="soft"?"off":"shared";o.Blur=preset=="portrait"?1:3;
            o.Zoom=100;o.CropX=50;o.CropY=50;o.Contain=false;o.FadeMode="native";
        }
        Build(0);
    }
    internal void Build(int index){
        double offset=index==page && inspector!=null ? inspector.VerticalOffset:0;
        page=index;bool dark=o.DarkStudio;
        Background=B(dark?"#171928":"#F4F4FA");ink=B(dark?"#F1EFFA":"#282942");
        muted=B(dark?"#BBBADA":"#696D89");soft=B(dark?"#373A55":"#ECEBF8");
        surface=B(dark?"#22253A":"#FFFFFF");accent=B("#6553B6");Foreground=ink;
        var root=new DockPanel{Background=Background};
        var nav=new DockPanel{Width=170,Background=surface};
        var brand=new StackPanel{Margin=new Thickness(20,24,8,20)};
        var mark=new StackPanel{Orientation=Orientation.Horizontal};
        mark.Children.Add(new Image{Source=Icon,Width=27,Height=27,Margin=new Thickness(0,0,7,0)});
        mark.Children.Add(Text("DRAGON",18));brand.Children.Add(mark);brand.Children.Add(Text("Codex  /  外观中心",12,true));Add(nav,brand,Dock.Top);
        var toggle=Btn(dark?"浅色界面":"深色界面",()=>{o.DarkStudio=!o.DarkStudio;Build(index);});
        toggle.Margin=new Thickness(16,8,16,18);Add(nav,toggle,Dock.Bottom);
        var tabs=new StackPanel{Margin=new Thickness(12,0,8,0)};
        for(int i=0;i<titles.Length;i++){
            int k=i;var b=Btn("",()=>Build(k));var line=new StackPanel{Orientation=Orientation.Horizontal};
            line.Children.Add(new TextBlock{FontFamily=new FontFamily("Segoe MDL2 Assets"),Text=icons[k],VerticalAlignment=VerticalAlignment.Center,FontSize=16,Margin=new Thickness(0,0,13,0)});
            line.Children.Add(new TextBlock{Text=titles[k]});b.Content=line;b.HorizontalContentAlignment=HorizontalAlignment.Left;
            b.Padding=new Thickness(13,12,4,12);b.Background=k==page?soft:Brushes.Transparent;
            if(k==page)b.FontWeight=FontWeights.Bold;
            tabs.Children.Add(b);
        }
        nav.Children.Add(new ScrollViewer{Content=tabs,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});Add(root,nav,Dock.Left);
        var main=new DockPanel{Margin=new Thickness(22,17,22,16)};
        var footer=new DockPanel{Margin=new Thickness(0,12,0,0)};
        var save=Btn("保存并应用",()=>{store.Save(o);Result=o;Close();},true);
        save.IsDefault=true;Add(footer,save,Dock.Right);
        var cancel=Btn("取消",Close);cancel.IsCancel=true;Add(footer,cancel,Dock.Right);
        var state=Text(status().Split('\n')[0],12,true);state.VerticalAlignment=VerticalAlignment.Center;
        footer.Children.Add(state);Add(main,footer,Dock.Bottom);
        var head=new DockPanel{Margin=new Thickness(0,0,0,12)};
        Add(head,Btn("预览片头",()=>play(new WindowInteropHelper(this).Handle,o)),Dock.Right);
        head.Children.Add(Text(titles[index],24));Add(main,head,Dock.Top);
        settings=new StackPanel{Margin=new Thickness(18,13,15,20)};
        var scroll=new ScrollViewer{Content=settings,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        inspector=scroll;
        scroll.Loaded+=delegate{scroll.ScrollToVerticalOffset(offset);};
        var panel=new Border{Width=310,Background=surface,CornerRadius=new CornerRadius(15),Child=scroll};
        Add(main,panel,Dock.Right);
        var col=new DockPanel{Margin=new Thickness(0,0,18,0)};
        var foot=new StackPanel{Margin=new Thickness(0,12,0,0)};
        foot.Children.Add(Text("构图预览   /   "+(dark?"深色":"浅色"),15));
        foot.Children.Add(Text("拖动壁纸调整位置，滚轮缩放。预览使用示例文字，实际效果随窗口尺寸和客户端配色变化。",12,true));
        Add(col,foot,Dock.Bottom);
        preview=new StudioPreview{Value=o,Side=page==2 && o.SidebarMode=="independent",Changed=()=>Build(page)};
        var metrics=store.ReadMetrics();
        double ratio=metrics.SharedHeight>0 ? metrics.SharedWidth/(double)metrics.SharedHeight:1.8;
        if(metrics.SharedWidth>0){
            preview.LayoutScale=760.0/metrics.SharedWidth;
            if(metrics.SideWidth>0)preview.SideFraction=Math.Min(.5,Math.Max(.10,metrics.SideWidth/(double)metrics.SharedWidth));
        }
        preview.Width=760;preview.Height=Math.Max(350,Math.Min(660,760/ratio+34));
        var stage=new Viewbox{Child=preview,Stretch=Stretch.Uniform};
        var stagePanel=new DockPanel();
        var bar=new DockPanel{Margin=new Thickness(4,3,4,9)};
        Add(bar,Text("布局    /    "+metrics.SharedWidth+" × "+metrics.SharedHeight,11,true),Dock.Right);
        bar.Children.Add(Text("工作区预览",14));
        Add(stagePanel,bar,Dock.Top);
        var labels=new System.Windows.Controls.Primitives.UniformGrid{Columns=3,Margin=new Thickness(4,14,4,0)};
        labels.Children.Add(Text("壁纸   "+(o.Enabled?o.Strength+"%":"关"),12,true));
        labels.Children.Add(Text("阅读保护   "+o.Reading+"%",12,true));
        labels.Children.Add(Text("晶体   "+(o.TopLight==true?o.Light+"%":"关"),12,true));
        stats=labels;
        Add(stagePanel,labels,Dock.Bottom);
        stagePanel.Children.Add(stage);
        col.Children.Add(new Border{Background=surface,Padding=new Thickness(14),CornerRadius=new CornerRadius(15),Child=stagePanel});
        main.Children.Add(col);root.Children.Add(main);Content=root;
        if(page==0){
            Heading("快速配色");Note("选择后先看预览，保存才会生效。");
            Row(Btn("紫瞳余像",()=>ResetVisual("eye")),Btn("轻雾阅读",()=>ResetVisual("soft")),Btn("龙娘原画",()=>ResetVisual("portrait")));
            Heading("我的主题");Note("主题文件包含所选壁纸和设置。导入后先预览，保存后生效。");
            Row(Btn("导出主题",Export),Btn("导入主题",Import));
            Heading("恢复");Row(Btn("撤销本次修改",()=>{o=Copy(initial);Build(0);}),Btn("原生外观",()=>ResetVisual("native")));
            Heading("个性化");Row(Btn("调整正文区域",()=>Build(1)),Btn("设置侧栏",()=>Build(2)));
        } else if(page==1){
            Flag("聊天壁纸",o.Enabled,v=>o.Enabled=v);
            Range("正文阅读保护",o.Reading,0,100,v=>o.Reading=v);
            Range("保护区域宽度",o.ReadWidth,30,90,v=>o.ReadWidth=v);
            Picture(o);
        } else if(page==2){
            Pick("固定侧栏","原生|全景共享|独立壁纸|紫瞳插画","off|shared|independent|art",o.SidebarMode,v=>o.SidebarMode=v);
            if(o.SidebarMode=="shared"||o.SidebarMode=="independent")Range("侧栏柔化",o.Frost,0,100,v=>o.Frost=v);
            if(o.SidebarMode=="art"){
                if(o.NativeLaunch)Note("请在启动方式中关闭强制原生启动，并通过龙娘版重新启动客户端。");
                else Note("插画固定在项目列表下方，滚动时保持原位。");
                Range("插画可见度",o.ArtOpacity,10,85,v=>o.ArtOpacity=v);
                Range("紫瞳特写",o.ArtScale,120,250,v=>o.ArtScale=v);
            }
            if(o.SidebarMode=="independent"){Flag("显示独立壁纸",o.Sidebar.Enabled,v=>o.Sidebar.Enabled=v);Picture(o.Sidebar);}
            if(o.SidebarMode=="shared"&&!o.Enabled)Note("启用聊天壁纸后才能使用全景共享。");
            Note("悬浮侧栏保留纯净磨砂效果。");
        } else if(page==3){
            Flag("顶部晶体淡光",o.TopLight==true,v=>o.TopLight=v);
            Flag("淡光出现时掠过一次",o.Glint,v=>o.Glint=v);
            Range("晶体亮度",o.Light,0,100,v=>o.Light=v);
            Range("壁纸顶部过渡长度",o.Edge,60,200,v=>o.Edge=v);
            Note("晶体随片头退场显现。系统关闭动画时自动停用掠光。");
        } else if(page==4){
            Pick("启动片头","龙之瞳 · 苏醒|日常短片头|静态淡出|关闭","full|short|still|off",o.IntroMode,v=>o.IntroMode=v);
            if(o.IntroMode=="full"){
                Range("完整片头最短停留",o.HoldMs,2800,9000,v=>o.HoldMs=v," ms",100);
                Range("再次启动时改用短片头",o.RepeatMinutes,0,60,v=>o.RepeatMinutes=v," 分钟");
                Pick("音轨","全部|音乐与音效|静音","all|music|mute",o.AudioMode,v=>o.AudioMode=v);
                Range("背景音乐",o.Music,0,100,v=>o.Music=v);
                Range("角色声音",o.Voice,0,100,v=>o.Voice=v);
                Range("掠过音效",o.Effects,0,100,v=>o.Effects=v);
            }else Note("日常和静态片头保持安静。关闭时可预览完整片头。");
        } else if(page==5){
            Flag("始终用商店原生入口启动",o.NativeLaunch,v=>o.NativeLaunch=v,true);
            Flag("自动修复任务栏图标关联",o.RepairIcon,v=>o.RepairIcon=v);
            Heading(o.NativeLaunch||!o.NeedsSession?"原生启动":"增强启动");
            Note(o.NativeLaunch?"聊天壁纸、独立侧栏和紫瞳插画需要增强启动，其他偏好会保留。":"需要壁纸时，通过本机私有管道启动；其余情况使用原生入口。");
            Note("启动方式在下次完全退出客户端后生效。正在运行时会优先唤回窗口。");
            Row(Btn("创建桌面启动入口",()=>{Launcher.Create();MessageBox.Show(this,"已创建「Codex · 龙娘版」和「龙娘外观中心」。");}));
            Note("随 Windows 登录启动可在托盘菜单中设置。");
        } else {
            Heading("运行状态");Note(status());Note("WPF 渲染等级  "+(RenderCapability.Tier>>16)+" / 2");
            Note(VideoIntro.LastStats);
            using(var process=System.Diagnostics.Process.GetCurrentProcess())Note("工具工作集   "+(process.WorkingSet64/1048576)+" MB");
            var host=NativeWindowApi.CodexHost(IntPtr.Zero);
            if(host!=null){
                Note(ShellIdentity.Check(host.Window,false));
                if(host.Window!=IntPtr.Zero)Row(Btn("检查并修复图标",()=>{MessageBox.Show(this,ShellIdentity.Check(host.Window,true));Build(6);}));
            }
            Note(File.Exists(DragonContext.IntroPath)&&File.Exists(DragonContext.PortraitPath)&&File.Exists(DragonContext.StillPath)?"片头画面文件齐全":"片头素材缺失");
            Row(Btn("刷新状态",()=>Build(6)));
            Heading("壁纸缓存");Note(store.CleanCache(initial,o,false));
            Row(Btn("清理闲置图片",()=>{if(MessageBox.Show(this,"清理未使用的壁纸缓存？","龙娘外观",MessageBoxButton.YesNo)==MessageBoxResult.Yes){store.CleanCache(initial,o,true);Build(6);}}));
            Heading("Codex Dragon  2.0");Note("仅在本机应用主题。退出工具或选择原生外观可停止美化。");
        }
    }
    void Picture(Pic pic){
        Heading("图片与构图");
        Row(Btn("选择图片",()=>{
            var dlg=new OpenFileDialog{Filter="图片|*.png;*.jpg;*.jpeg"};
            if(dlg.ShowDialog(this)==true){ThemeFile.Validate(dlg.FileName);pic.Image=dlg.FileName;Build(page);}
        }),Btn("紫瞳",()=>{pic.Image=null;Build(page);}),Btn("原画",()=>{pic.Image=DragonContext.PortraitPath;Build(page);}));
        Note(Path.GetFileName(pic.Image??DragonContext.StillPath));
        Range("可见度",pic.Strength,0,100,v=>pic.Strength=v);
        Range("模糊",pic.Blur,0,16,v=>pic.Blur=v," px");
        Range("缩放",pic.Zoom,100,250,v=>pic.Zoom=v);
        Range("横向位置",pic.CropX,0,100,v=>pic.CropX=v);
        Range("纵向位置",pic.CropY,0,100,v=>pic.CropY=v);
        if(o.SidebarMode!="shared")Flag("完整显示图片",pic.Contain,v=>pic.Contain=v);
        Pick("边缘颜色","跟随客户端|自动取色|自定义","native|auto|custom",pic.FadeMode,v=>pic.FadeMode=v);
        if(pic.FadeMode=="custom")Row(Btn(pic.FadeColor,()=>{using(var picker=new System.Windows.Forms.ColorDialog()){
            if(picker.ShowDialog()==System.Windows.Forms.DialogResult.OK){pic.FadeColor=String.Format("#{0:X2}{1:X2}{2:X2}",picker.Color.R,picker.Color.G,picker.Color.B);Build(page);}
        }}));
        Row(Btn("构图复位",()=>{pic.CropX=pic.CropY=50;pic.Zoom=100;Build(page);}));
    }
    void Export(){var d=new SaveFileDialog{FileName="龙娘主题",Filter="龙娘主题|*.dragon"};if(d.ShowDialog(this)==true)ThemeFile.Write(d.FileName,Copy(o));}
    void Import(){var d=new OpenFileDialog{Filter="龙娘主题|*.dragon"};if(d.ShowDialog(this)==true){var next=ThemeFile.Read(d.FileName,store);o=next;Build(0);}}
}
