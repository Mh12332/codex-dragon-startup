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

sealed partial class DragonStudio:Window
{
    readonly ChatWallpaper store;
    readonly Opt initial;
    Opt o;
    public Opt Result {get;private set;}
    readonly Func<string> status;
    readonly Action<IntPtr,Opt> play;
    readonly JavaScriptSerializer json=new JavaScriptSerializer();
    readonly string[] titles={"主题总览","聊天壁纸","侧边栏","顶栏光效","片头与声音","启动设置","诊断与维护","客户端配色"};
    readonly string[] icons={"\uE8A9","\uEB9F","\uE700","\uE706","\uE768","\uE7E8","\uE9D9","\uE790"};
    readonly ClientColors colors;
    bool darkPreview;
    TextBlock state;
    Button save, undo;
    public bool ColorsSaved { get; private set; }
    Brush ink,soft,surface,muted,accent;
    StackPanel settings;
    StudioPreview preview;
    Viewbox stage;
    int page;
    ScrollViewer inspector;
    static Brush B(string hex){return (Brush)new BrushConverter().ConvertFromString(hex);}
    public DragonStudio(ChatWallpaper store,Opt value,Func<string> status,Action<IntPtr,Opt> play,ClientColors palette=null)
    {
        this.store=store;this.status=status;this.play=play;initial=value;o=Copy(value);
        colors=palette??new ClientColors(ClientColors.ConfigFile());
        darkPreview=colors.Mode=="dark" || (colors.Mode=="system" && o.DarkStudio);
        Title="Codex Dragon  ·  外观中心"; FontFamily=new FontFamily("Microsoft YaHei UI");FontSize=13;
        Width=Math.Min(1190,SystemParameters.WorkArea.Width);Height=Math.Min(762,SystemParameters.WorkArea.Height);
        MinWidth=Math.Min(875,Width);MinHeight=Math.Min(550,Height);
        WindowStartupLocation=WindowStartupLocation.CenterScreen;UseLayoutRounding=true;
        using(var icon=System.Drawing.Icon.ExtractAssociatedIcon(System.Windows.Forms.Application.ExecutablePath)) Icon=Imaging.CreateBitmapSourceFromHIcon(icon.Handle,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
        Resources.Add(typeof(Button),XamlReader.Parse(@"<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'>
        <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'>
        <Grid><Border Background='{TemplateBinding Background}' CornerRadius='8' Padding='{TemplateBinding Padding}'><ContentPresenter VerticalAlignment='Center' HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}'/></Border>
        <Border Name='Ring' IsHitTestVisible='False' CornerRadius='8' BorderBrush='Transparent' BorderThickness='1'/></Grid>
        <ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Ring' Property='Background' Value='#135F56BD'/><Setter TargetName='Ring' Property='BorderBrush' Value='#507970DE'/></Trigger>
        <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='Ring' Property='BorderBrush' Value='#8F80EA'/><Setter TargetName='Ring' Property='BorderThickness' Value='2'/></Trigger>
        <Trigger Property='IsPressed' Value='True'><Setter Property='Opacity' Value='0.58'/></Trigger>
        <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.48'/></Trigger></ControlTemplate.Triggers>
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
        Resources.Add(typeof(System.Windows.Controls.Primitives.ScrollBar),XamlReader.Parse(@"<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='ScrollBar'>
        <Setter Property='Width' Value='11'/><Setter Property='Background' Value='Transparent'/>
        <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ScrollBar'>
        <Grid Background='Transparent' Margin='0,10,0,10'><Track Name='PART_Track' Orientation='Vertical' IsDirectionReversed='True'>
        <Track.DecreaseRepeatButton><RepeatButton Command='ScrollBar.PageUpCommand' Opacity='0'/></Track.DecreaseRepeatButton>
        <Track.Thumb><Thumb MinHeight='18' Cursor='Hand'><Thumb.Template><ControlTemplate TargetType='Thumb'>
        <Border Name='ScrollThumb' Background='#647B7899' CornerRadius='3' Margin='2,0,4,0'/>
        <ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='ScrollThumb' Property='Background' Value='#A38BD8'/></Trigger></ControlTemplate.Triggers>
        </ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
        <Track.IncreaseRepeatButton><RepeatButton Command='ScrollBar.PageDownCommand' Opacity='0'/></Track.IncreaseRepeatButton>
        </Track></Grid></ControlTemplate></Setter.Value></Setter></Style>"));
        SourceInitialized+=delegate{FrameTheme();};
        PreviewKeyDown+=delegate(object s,KeyEventArgs e){
            if(e.Key==Key.S && Keyboard.Modifiers==ModifierKeys.Control && save.IsEnabled){
                e.Handled=true;save.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }
        };
        Closing+=delegate(object sender,System.ComponentModel.CancelEventArgs args) {
            if(Result==null && Dirty && MessageBox.Show(this,"放弃本次未保存的修改？",Title,MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)
                args.Cancel=true;
        };
        Build(0);
    }
    bool ThemeChanged {get{return json.Serialize(o)!=json.Serialize(initial);}}
    bool Dirty {get{return colors.Dirty || ThemeChanged;}}
    void Commit(){
        bool local=ThemeChanged;
        if(colors.Dirty){colors.Save();ColorsSaved=true;}
        try { if(local)store.Save(o); }
        catch(Exception e) {
            if(ColorsSaved)throw new IOException("Codex 配色已保存，龙娘设置未保存。"+e.Message,e);
            throw;
        }
        Result=o;Close();
    }
    Opt Copy(Opt v){return json.Deserialize<Opt>(json.Serialize(v));}
    TextBlock Text(string s,double size=13,bool quiet=false){
        return new TextBlock{Text=s,Foreground=quiet?muted:ink,FontSize=size,TextWrapping=TextWrapping.Wrap,
            Margin=new Thickness(0,4,0,6),FontWeight=size>=16?FontWeights.SemiBold:FontWeights.Normal};
    }
    Button Btn(string label,Action action,bool primary=false){
        var b=new Button{Content=label,Cursor=Cursors.Hand,Margin=new Thickness(0,4,6,4),Padding=new Thickness(13,9,13,9),
            Background=primary?accent:soft,Foreground=primary?(SystemParameters.HighContrast?SystemColors.HighlightTextBrush:Brushes.White):ink,HorizontalContentAlignment=HorizontalAlignment.Center};
        b.Click+=delegate{try{action();}catch(Exception e){MessageBox.Show(this,e.Message,Title);}};
        return b;
    }
    static void Add(DockPanel parent,UIElement el,Dock dock){DockPanel.SetDock(el,dock);parent.Children.Add(el);}
    void Row(params UIElement[] elements){var row=new WrapPanel();foreach(var el in elements)row.Children.Add(el);settings.Children.Add(row);}
    void Note(string label){settings.Children.Add(Text(label,12,true));}
    void Heading(string label){var h=Text(label,15);h.FontWeight=FontWeights.SemiBold;h.Margin=new Thickness(0,settings.Children.Count==0?3:17,0,7);settings.Children.Add(h);}
    CheckBox Flag(string name,bool value,Action<bool> set,bool rebuild=false){
        var b=new CheckBox{Content=name,IsChecked=value,Foreground=ink,Margin=new Thickness(0,9,0,8),VerticalContentAlignment=VerticalAlignment.Center};
        b.Click+=delegate{set(b.IsChecked==true);if(rebuild)Build(page);else Refresh();};settings.Children.Add(b);
        return b;
    }
    void Range(string label,int val,int min,int max,Action<int> set,string unit="%",int step=1){
        var r=new DockPanel{Margin=new Thickness(0,5,0,0)};
        var n=Text(val+unit,12,true);Add(r,n,Dock.Right);r.Children.Add(Text(label));settings.Children.Add(r);
        var bar=new Slider{Minimum=min,Maximum=max,Value=val,TickFrequency=step,SmallChange=step,LargeChange=step*5,IsSnapToTickEnabled=true,IsMoveToPointEnabled=true};
        System.Windows.Automation.AutomationProperties.SetName(bar,label);
        bar.ValueChanged+=delegate{set((int)bar.Value);n.Text=(int)bar.Value+unit;Refresh();};settings.Children.Add(bar);
    }
    void Pick(string label,string labels,string values,string value,Action<string> set){
        var names=labels.Split('|');var ids=values.Split('|');
        if(label!="")settings.Children.Add(Text(label,12,true));
        var choices=new System.Windows.Controls.Primitives.UniformGrid{Columns=names.Length==5?3:names.Length>=4?2:names.Length,Margin=new Thickness(0,0,0,7)};
        for(int i=0;i<names.Length;i++){
            int k=i;
            var option=Btn(names[k],()=>{set(ids[k]);Build(page);},ids[i]==value);
            option.Padding=new Thickness(3,8,3,8);
            option.Margin=new Thickness(0,2,4,2);
            if(ids[i]==value){option.FontWeight=FontWeights.SemiBold;option.Foreground=link;option.Background=tint;System.Windows.Automation.AutomationProperties.SetHelpText(option,"已选择");}
            choices.Children.Add(option);
        }
        settings.Children.Add(choices);
    }
    Panel stats;
    void Refresh(){preview.Value=o;preview.InvalidateVisual();
        bool changed=Dirty;
        save.IsEnabled=undo.IsEnabled=changed;
        state.Text=colors.Dirty?"待保存 · 将同步修改 Codex 的个性化配色":changed?"有未保存的修改":status().Split('\n')[0];
        state.ToolTip=state.Text;
        state.Foreground=changed?link:muted;
        if(stats==null)return;
        ((TextBlock)stats.Children[0]).Text="壁纸   "+(o.Enabled && !o.NativeLaunch?o.Strength+"%":"关");
        ((TextBlock)stats.Children[1]).Text="保护   "+(o.Enabled && !o.NativeLaunch?o.Reading+"%":"关");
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
            if(preset=="astra"){ThemeFile.Validate(DragonContext.AstraPath);o.Image=DragonContext.AstraPath;o.Blur=0;o.CropY=0;o.SidebarMode="orbit";o.OrbitOpacity=62;}
        }
        Build(0);
    }
    internal void Build(int index){
        double offset=index==page && inspector!=null ? inspector.VerticalOffset:0;
        page=index;
        FrameLayout(index,offset);
        if(page==0){
            Heading("内置主题");
            if(File.Exists(DragonContext.AstraPath))Preset("Astra · 星轨","动态壁纸与侧栏星盘同步","astra");
            Preset("紫瞳余像","紫瞳特写，侧栏与正文共用壁纸","eye");
            Preset("轻雾阅读","降低壁纸亮度，突出正文","soft");
            Preset("龙娘原画","保留原画构图和轻微柔化","portrait");
            Heading("我的主题");Note("导出的主题包含所选壁纸和龙娘设置。");
            Row(Btn("导出主题",Export),Btn("导入主题",Import));
            Heading("个性化");Row(Btn("客户端配色",()=>Build(7)),Btn("恢复原生外观",()=>ResetVisual("native")));
        } else if(page==7){
            BuildColors();
        } else if(page==1){
            Flag("聊天壁纸",o.Enabled,v=>o.Enabled=v,true);
            if(o.Enabled){
            if(o.NativeLaunch)Note("已强制使用原生入口。请在「启动设置」中关闭该选项以使用壁纸。");
            Range("正文阅读保护",o.Reading,0,100,v=>o.Reading=v);
            Range("保护区域宽度",o.ReadWidth,30,90,v=>o.ReadWidth=v);
            Picture(o);
            }else Note("打开后可选择壁纸、调整构图和阅读保护。");
        } else if(page==2){
            Pick("固定侧栏","原生|全景共享|独立壁纸|紫瞳插画|星轨观测仪","off|shared|independent|art|orbit",o.SidebarMode,v=>o.SidebarMode=v);
            if(o.SidebarMode=="shared"||o.SidebarMode=="independent")Range("侧栏柔化",o.Frost,0,100,v=>o.Frost=v);
            if(o.SidebarMode=="orbit"){
                Range("星轨可见度",o.OrbitOpacity,10,100,v=>o.OrbitOpacity=v);
                Note("随侧栏宽度自动构图。搭配《Astra · 星轨》时同步变换光环，也可单独播放。此处显示静态预览。");
            }
            if(o.SidebarMode=="art"){
                if(o.NativeLaunch)Note("请在「启动设置」中关闭「始终使用官方入口」，并通过龙娘版重新启动客户端。");
                else Note("插画固定在项目列表下方，滚动时保持原位。");
                Range("插画可见度",o.ArtOpacity,10,85,v=>o.ArtOpacity=v);
                Range("紫瞳特写",o.ArtScale,120,250,v=>o.ArtScale=v);
            }
            if(o.SidebarMode=="independent"){Flag("显示独立壁纸",o.Sidebar.Enabled,v=>o.Sidebar.Enabled=v,true);if(o.Sidebar.Enabled)Picture(o.Sidebar);}
            if(o.SidebarMode=="shared"&&!o.Enabled)Note("启用聊天壁纸后才能使用全景共享。");
            Note("悬浮侧栏保留纯净磨砂效果。");
        } else if(page==3){
            Flag("顶部晶体淡光",o.TopLight==true,v=>o.TopLight=v,true);
            if(o.TopLight==true){
            Flag("淡光出现时掠过一次",o.Glint,v=>o.Glint=v);
            Range("晶体亮度",o.Light,0,100,v=>o.Light=v);
            }
            Range("壁纸顶部过渡长度",o.Edge,60,200,v=>o.Edge=v);
            Note("晶体随片头退场显现。系统关闭动画时自动停用掠光。");
        } else if(page==4){
            Pick("启动片头","Astra 6.3 · 电影版|日常短片头|静态淡出|关闭","full|short|still|off",o.IntroMode,v=>o.IntroMode=v);
            if(o.IntroMode=="full"){
                Note("First Light  ·  11.5 秒  ·  英文配音。按 Esc 跳过。");
                Flag("短时间内再启动时缩短片头",o.ShortenRepeats,v=>{
                    o.ShortenRepeats=v;
                    if(v && o.RepeatMinutes<1)o.RepeatMinutes=10;
                },true);
                if(o.ShortenRepeats)Range("距上次完整播放",o.RepeatMinutes,1,60,v=>o.RepeatMinutes=v," 分钟");
                else Note("完整播放，离开工作区后 12 秒内可续播。");
                Pick("音轨","全部|音乐与音效|静音","all|music|mute",o.AudioMode,v=>o.AudioMode=v);
                if(o.AudioMode!="mute"){
                    Range("背景音乐",o.Music,0,100,v=>o.Music=v);
                    if(o.AudioMode=="all")Range("角色声音",o.Voice,0,100,v=>o.Voice=v);
                    Range("电影音效",o.Effects,0,100,v=>o.Effects=v);
                }
            }else Note("日常和静态片头保持安静。关闭时可预览完整片头。");
        } else if(page==5){
            Heading("启动偏好");
            Flag("始终使用官方入口",o.NativeLaunch,v=>o.NativeLaunch=v,true);
            Note(o.NativeLaunch?"已暂停页面壁纸，保留已保存的构图与配色。":o.NeedsSession?"启用壁纸时通过 Windows 应用执行别名启动。若身份校验失败，将改用官方入口。":"当前未使用页面壁纸，将从官方入口启动。");
            Flag("自动修复任务栏图标",o.RepairIcon,v=>o.RepairIcon=v);
            Note("仅在客户端窗口缺少图标关联时修复。");
            Heading("桌面与托盘");
            Row(Btn("创建桌面启动入口",()=>{Launcher.Create();MessageBox.Show(this,"已创建「Codex · 龙娘版」和「龙娘外观中心」。",Title);}));
            Note("双击龙娘托盘图标可唤回客户端。右键菜单可以开启登录后在后台驻留。");
            Heading("连接状态");
            Note(status().Split('\n')[0]);
            Row(Btn("查看诊断",()=>Build(6)));
        } else {
            var info=status().Split('\n');
            Heading("最近一次片头");
            Note(info.Length>1?info[1]:"等待下次启动 Codex");
            Note(VideoIntro.LastStats);
            Heading("运行状态");
            using(var process=System.Diagnostics.Process.GetCurrentProcess())Note("工作集 "+(process.WorkingSet64/1048576)+" MB   ·   WPF 渲染等级 "+(RenderCapability.Tier>>16)+" / 2");
            Note(File.Exists(DragonContext.IntroPath)&&File.Exists(DragonContext.PortraitPath)&&File.Exists(DragonContext.StillPath)?"片头画面文件齐全":"片头素材缺失");
            Heading("壁纸缓存");Note(store.CleanCache(initial,o,false));
            Row(Btn("清理闲置图片",()=>{if(MessageBox.Show(this,"清理未使用的壁纸缓存？","龙娘外观",MessageBoxButton.YesNo)==MessageBoxResult.Yes){store.CleanCache(initial,o,true);Build(6);}}));
            Heading("Codex Dragon  "+typeof(DragonStudio).Assembly.GetName().Version.ToString(3));Note("退出工具可停止窗口装饰。保存到 Codex 的颜色会保留。");
        }
        Refresh();
    }
    void Picture(Pic pic){
        Heading("壁纸与构图");
        Row(Btn(pic==o?"选择壁纸":"选择图片",()=>{
            var dlg=new OpenFileDialog{Filter=pic==o?"壁纸|*.png;*.jpg;*.jpeg;*.mp4|动态壁纸（带 JPEG 封面的 H.264）|*.mp4":"图片|*.png;*.jpg;*.jpeg"};
            if(dlg.ShowDialog(this)==true){ThemeFile.Validate(dlg.FileName);pic.Image=dlg.FileName;if(ThemeFile.IsMovie(pic.Image))pic.Blur=0;Build(page);}
        }),Btn("紫瞳",()=>{pic.Image=null;Build(page);}),Btn("原画",()=>{pic.Image=DragonContext.PortraitPath;Build(page);}));
        var astra=DragonContext.AstraPath;
        if(pic==o && File.Exists(astra))Row(Btn("星轨 · 动态壁纸",()=>{
            ThemeFile.Validate(astra);
            pic.Image=astra;pic.Blur=0;pic.Zoom=100;pic.CropX=50;pic.CropY=0;pic.Contain=false;
            Build(page);
        }));
        if(pic==o && ThemeFile.IsMovie(pic.Image))Note("聊天区静音循环，外观预览显示封面。");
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
