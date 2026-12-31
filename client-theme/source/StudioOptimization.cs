using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;

sealed partial class DragonStudio
{
    internal const int OptimizePage=11;
    Action<LiveLook> refreshOptimization;
    TextBlock LabText(string s,double size,Brush color,bool strong=false){
        var t=Text(s,size);t.Margin=new Thickness();t.Foreground=color;
        t.FontWeight=strong?FontWeights.SemiBold:FontWeights.Normal;
        return t;
    }
    Grid OptimizationCover(){
        bool dark=o.DarkStudio;
        var fg=Contrast?ink:B(dark?"#FCFAFF":"#212A4D");
        var quiet=Contrast?ink:B(dark?"#CBD6FF":"#45557B");
        var gold=Contrast?link:B(dark?"#FFE0A3":"#584799");
        var banner=new Grid{Height=163,ClipToBounds=true};
        if(!Contrast){
            var cover=Thumbnail(Array.IndexOf(assetKeys,dark?"codex":"desk"),true);
            var matte=ColorOf(dark?"#10173D":"#E2EDFF");
            var ground=new Border{Background=new SolidColorBrush(matte),CornerRadius=new CornerRadius(17)};
            banner.Children.Add(ground);
            if(cover!=null){
                var brush=new ImageBrush(cover){Stretch=Stretch.UniformToFill,AlignmentY=AlignmentY.Center};
                var art=new Border{Background=brush,CornerRadius=new CornerRadius(17)};
                art.SizeChanged+=delegate{
                    if(art.ActualWidth<1)return;
                    double part=Math.Min(1,art.ActualHeight/Math.Max(1,art.ActualWidth)*cover.PixelWidth/cover.PixelHeight);
                    double y=Math.Max(0,Math.Min(1-part,(dark?.525:.385)-part*.5));
                    brush.Viewbox=new Rect(0,y,1,part);
                };
                banner.Children.Add(art);
            }
            var veil=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(1,0)};
            veil.GradientStops.Add(new GradientStop(ColorOf(dark?"#1F234C":"#F2F5FF"),0));
            veil.GradientStops.Add(new GradientStop(matte,.34));
            veil.GradientStops.Add(new GradientStop(WithOpacity(matte,0),.68));
            banner.Children.Add(new Border{Background=veil,CornerRadius=new CornerRadius(17)});
            // A tiny etched path continues the navigation's celestial motif.
            var map=new System.Windows.Shapes.Path{Stroke=gold,Opacity=.48,StrokeThickness=.95,
                HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,11,32,11),
                Width=182,MaxHeight=130,Stretch=Stretch.Uniform,IsHitTestVisible=false,
                Data=Geometry.Parse("M 10,96 C 22,135 183,61 173,27 C 165,-5 0,62 10,96 Z M 50,63 A 43,43 0 1 1 136,63 A 43,43 0 1 1 50,63 M 104,40 A 24,24 0 1 0 111,78 A 23,23 0 0 1 104,40 Z M 115,38 L 117,49 127,51 117,53 115,64 113,53 103,51 113,49 Z M 34,89 l 2,5 5,2 -5,2 -2,5 -2,-5 -5,-2 5,-2 Z M 139,25 l 1,-4 4,-1 -4,-1 -1,-4 -1,4 -4,1 4,1 Z")};
            banner.Children.Add(map);
            banner.SizeChanged+=delegate{
                map.Width=banner.ActualWidth<740?112:177;
                map.Visibility=banner.ActualWidth<570?Visibility.Collapsed:Visibility.Visible;
            };
        }
        var copy=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(27,0,0,0),
            HorizontalAlignment=HorizontalAlignment.Left,MaxWidth=288};
        var eyebrow=new StackPanel{Orientation=Orientation.Horizontal};
        var flare=Symbol("\uE735",14);flare.Foreground=gold;flare.Margin=new Thickness(0,0,9,0);
        eyebrow.Children.Add(flare);
        var version=LabText("CODEX DRAGON    /    "+AppVersion,12,gold,true);
        version.FontFamily=new FontFamily("Segoe UI Semibold");eyebrow.Children.Add(version);
        copy.Children.Add(eyebrow);
        var heading=LabText("优化中心",36,fg,true);heading.Margin=new Thickness(0,3,0,7);
        copy.Children.Add(heading);
        var scene=LabText("",13,quiet);scene.TextWrapping=TextWrapping.NoWrap;
        scene.TextTrimming=TextTrimming.CharacterEllipsis;
        var key=LocalKey(o);
        scene.Text="检查对象  ·  "+(ThemeLabel(key)??(o.NativeLaunch?"原生外观":o.Enabled?"自选壁纸":"壁纸已关闭"))+
            "   /   "+(PreviewDark?"深色":"浅色");
        scene.ToolTip=scene.Text;
        copy.Children.Add(scene);
        banner.Children.Add(copy);return banner;
    }
    Button OptimizeAction(bool reading,string title,string detail,Action action){
        var button=Btn("",action);
        button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        button.Padding=new Thickness(17,15,16,15);
        button.Margin=reading?new Thickness(0,0,6,0):new Thickness(6,0,0,0);
        button.Background=surface;button.BorderThickness=new Thickness(1);button.BorderBrush=edge;
        AutomationProperties.SetName(button,title);AutomationProperties.SetHelpText(button,detail);
        var row=new DockPanel();
        var emblem=new Grid{Width=44,Height=44,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,14,0)};
        Brush stamp=Contrast?link:B(reading?(o.DarkStudio?"#C6BEFF":"#5A44A3"):(o.DarkStudio?"#86DECC":"#0D675E"));
        emblem.Children.Add(new Border{Background=Contrast?tint:B(reading?(o.DarkStudio?"#34305C":"#EEE9FF"):
            (o.DarkStudio?"#1B3C43":"#DDF4F1")),CornerRadius=new CornerRadius(13)});
        var icon=new System.Windows.Shapes.Path{Stroke=stamp,StrokeThickness=1.55,Width=25,Height=25,Stretch=Stretch.Uniform,
            StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,
            Data=Geometry.Parse(reading?
                "M 12,6 Q 7,2 1,4 L 1,20 Q 7,18 12,22 Q 17,18 23,20 L 23,4 Q 16,2 12,6 L 12,22 M 4.5,9 L 8.5,10 M 4.5,13 L 8.5,14 M 15,11 L 17,13 20,9":
                "M 2,9 L 2,4 Q 2,2 4,2 L 10,2 13,6 22,6 Q 24,6 24,8 L 24,10 M 2,9 L 11,9 M 2,9 L 2,19 Q 2,21 4,21 L 9,21 M 21,16 A 5,5 0 1 1 11,16 A 5,5 0 1 1 21,16 M 20,20 L 24,24")};
        emblem.Children.Add(icon);Add(row,emblem,Dock.Left);
        var arrow=Symbol("\uE76C",14);arrow.Foreground=muted;arrow.Margin=new Thickness(7,0,0,0);
        Add(row,arrow,Dock.Right);
        var text=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        text.Children.Add(LabText(title,17,ink,true));
        var sub=LabText(detail,12,muted);sub.Margin=new Thickness(0,4,0,0);text.Children.Add(sub);
        row.Children.Add(text);button.Content=row;return button;
    }
    static string DurationLabel(double ms){
        if(Double.IsNaN(ms)||Double.IsInfinity(ms)||ms<0)return "—";
        return ms>=1000?(ms/1000).ToString("0.00")+" s":ms.ToString("0.#")+" ms";
    }
    static string SizeLabel(long bytes){
        if(bytes<0)return "—";
        return (bytes/1048576d).ToString("0.0")+" MB";
    }
    static void ReadMemory(out long working,out long peak){
        working=peak=-1;
        try{using(var process=Process.GetCurrentProcess()){
            working=process.WorkingSet64;peak=process.PeakWorkingSet64;
        }}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
    }
    FrameworkElement PerformanceView(Action syncPower){
        var content=new StackPanel();
        var line=new DockPanel();
        var stateText=LabText("",12,link,true);
        stateText.VerticalAlignment=VerticalAlignment.Center;
        Add(line,stateText,Dock.Right);
        var title=LabText("运行实况",17,ink,true);line.Children.Add(title);content.Children.Add(line);
        var numbers=new UniformGrid{Rows=1,Columns=4,Margin=new Thickness(-14,14,0,14)};
        Func<string,string,TextBlock> metric=(label,help)=>{
            var column=new StackPanel{Margin=new Thickness(14,0,5,0)};
            column.Children.Add(LabText(label,12,muted));
            var value=LabText("—",23,ink,true);value.FontFamily=new FontFamily("Segoe UI Semibold");
            value.Margin=new Thickness(0,2,0,0);column.Children.Add(value);
            var lineBox=new Border{BorderBrush=edge,BorderThickness=new Thickness(numbers.Children.Count==0?0:1,0,0,0),
                ToolTip=help,Child=column};
            numbers.Children.Add(lineBox);AutomationProperties.SetHelpText(value,help);return value;
        };
        bool live=Live!=null&&!offline&&!showcase;
        var memory=metric("龙娘进程内存","当前龙娘进程的工作集，包含本窗口，不统计 Codex 或整机。");
        var startup=metric(live?"托盘就绪":"内存峰值",live?"本次从程序入口到托盘可以接收请求。":"当前外观中心进程的工作集峰值。");
        var mount=metric(live?"初次挂载":"渲染等级",live?"启动会话到首个聊天页面回报挂载成功。":"WPF 图形渲染分级，最高为 2。");
        var recent=metric(live?"最近应用":"逻辑处理器",live?"提交外观到页面首次回报挂载成功，含通信时间。":"系统可用于当前进程的逻辑处理器数量。");
        content.Children.Add(numbers);
        var detail=LabText("",12,muted);
        detail.ToolTip="按已连接的壁纸视频元素计数，后台指未聚焦的页面。布局耗时只衡量预览来源页面最近一次美化脚本同步。";
        content.Children.Add(detail);
        var history=new MemoryTrace{Line=link,Rule=edge,Height=35,IsHitTestVisible=false};
        var band=new DockPanel{Margin=new Thickness(0,13,0,0)};
        var historyInfo=LabText("",12,muted);historyInfo.Margin=new Thickness(0,0,16,0);
        historyInfo.VerticalAlignment=VerticalAlignment.Center;Add(band,historyInfo,Dock.Left);
        band.ToolTip="最近一分钟的龙娘进程工作集。仅在本页可见时采样，离开页面即释放。";
        band.Children.Add(history);content.Children.Add(band);
        content.SizeChanged+=delegate{
            numbers.Columns=content.ActualWidth<515?2:4;
            numbers.Rows=numbers.Columns==2?2:1;
            foreach(Border item in numbers.Children)item.BorderThickness=new Thickness(
                numbers.Children.IndexOf(item)%numbers.Columns==0?0:1,0,0,0);
        };
        long lastSample=-1;
        refreshOptimization=info=>{
            long now=Stopwatch.GetTimestamp();
            if(WindowState!=WindowState.Minimized&&(lastSample<0||now-lastSample>=Stopwatch.Frequency)){
                lastSample=now;
                syncPower();
                long working,peak;ReadMemory(out working,out peak);
                memory.Text=SizeLabel(working);
                if(!live)startup.Text=SizeLabel(peak);
                else memory.ToolTip="本次进程峰值   "+SizeLabel(peak);
                historyInfo.Text=live?"内存趋势   ·   峰值 "+SizeLabel(peak):"进程内存   ·   最近 60 秒";
                if(working>=0)history.Record(now,working);
            }
            if(!live){
                mount.Text=(RenderCapability.Tier>>16)+" / 2";
                recent.Text=Environment.ProcessorCount.ToString();
                stateText.Text=offline?"离线编辑":showcase?"体验模式":"本机快照";
                detail.Text=offline?"当前仅显示编辑器数据。新版托盘连接后可查看启动、应用耗时和视频播放数。":
                    "仅显示本机编辑器数据。连接正式托盘后可查看聊天页面的实况。";
                return;
            }
            var data=info==null?null:info.Performance;
            var sample=data==null?null:data.Sample;
            startup.Text=DurationLabel(info==null?-1:info.StartupMs);
            mount.Text=DurationLabel(data==null?-1:data.FirstMs);recent.Text=DurationLabel(data==null?-1:data.ApplyMs);
            if(sample==null||sample.Expired){
                stateText.Text=info!=null&&(info.Reason=="off"||info.Reason=="quiet")?Reason(info.Reason):"等待页面反馈";
                detail.Text="仅在页面挂载后显示视频数和同步耗时。未记录的数值以横线表示。";
            }else{
                stateText.Text=sample.PausedByLoad>0?sample.PausedByLoad+" 个页面因繁忙暂停":Reason(info.Reason);
                detail.Text="可见页面 "+sample.Visible+" / "+sample.Pages+"    ·    壁纸视频 "+sample.Videos+" 个，播放中 "+sample.Playing+
                    " 个    ·    后台保留 "+sample.BackgroundVideos+" 个，播放中 "+sample.BackgroundPlaying+" 个    ·    最近布局 "+DurationLabel(sample.PaintMs);
            }
        };
        // The resident tray already refreshes Live. Standalone editing needs
        // a local, visibility-bound clock for this process's working set only.
        if(!live){
            var draw=refreshOptimization;
            var timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1.5)};
            timer.Tick+=delegate{
                if(!content.IsVisible||refreshOptimization!=draw){timer.Stop();return;}
                if(WindowState!=WindowState.Minimized)draw(null);
            };
            content.IsVisibleChanged+=delegate{timer.IsEnabled=content.IsVisible&&IsLoaded;};
            content.Loaded+=delegate{timer.IsEnabled=content.IsVisible&&IsLoaded;};
            content.Unloaded+=delegate{timer.Stop();};
        }
        return Card(content,new Thickness(21,15,21,16));
    }
    ScrollViewer OptimizationCenter(double offset){
        var body=new StackPanel{Margin=new Thickness(0,0,5,0)};
        var banner=OptimizationCover();
        body.Children.Add(banner);
        var actions=new UniformGrid{Columns=2,Margin=new Thickness(0,13,0,13)};
        actions.Children.Add(OptimizeAction(true,"阅读建议","对照正文、代码和侧栏小字",OpenReadability));
        actions.Children.Add(OptimizeAction(false,"主题体检","查找损坏、重复与失效关联",OpenThemeHealth));
        body.Children.Add(actions);
        Action syncPower;
        body.Children.Add(MotionControls(out syncPower));
        var stats=PerformanceView(syncPower);stats.Margin=new Thickness(0,13,0,0);body.Children.Add(stats);
        var scroll=new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        scroll.SizeChanged+=delegate{
            double h=scroll.ActualHeight,w=scroll.ActualWidth;
            banner.Height=Math.Max(120,Math.Min(230,Math.Min(h-450,w*.265)));
            actions.Columns=w<590?1:2;
            ((Button)actions.Children[0]).Margin=actions.Columns==1?new Thickness(0,0,0,4):new Thickness(0,0,6,0);
            ((Button)actions.Children[1]).Margin=actions.Columns==1?new Thickness(0,4,0,0):new Thickness(6,0,0,0);
        };
        scroll.Loaded+=delegate{scroll.ScrollToVerticalOffset(offset);};
        return scroll;
    }
    FrameworkElement MotionControls(out Action syncPower){
        var content=new StackPanel();
        var head=new DockPanel();
        var segmented=new UniformGrid{Columns=3,Width=238};
        var choices=new Button[3];
        var ids=new[]{"auto","quality","save"};
        var names=new[]{"自动","精细","节能"};
        var explain=LabText("",12,muted);
        var protect=new CheckBox{Content="页面持续繁忙时暂停动效，流畅后恢复",Foreground=ink,
            Margin=new Thickness(0,10,0,7),VerticalContentAlignment=VerticalAlignment.Center};
        var global=CommandButton("\uE713","全局动态  ·  "+PolicyName(o.Policy),()=>Build(8));
        global.ToolTip="前往聊天设计，调整全局动态策略";
        global.Padding=new Thickness(11,6,11,6);global.Margin=new Thickness(11,0,0,0);
        // Recheck automatic power saving on the existing sampling clock.
        // The machine can switch to battery while the editor is open.
        Action describe=()=>{
            string message=o.Policy=="still"?"已选始终静读。切换全局动态策略后，才会播放壁纸。":
                o.Energy=="save"?"节能模式使用静态封面并暂停星轨。原视频仍保留。":
                o.Energy=="quality"?"精细模式保留动画。系统减少动态和窗口隐藏仍然优先。":
                DragonFinish.Economy(o)?"当前供电或设备条件触发了节能。条件变化后会自动重新判断。":
                o.DisableAdaptiveMotion?"自动模式仍按电源和设备状态节能，关闭繁忙检测。":
                "自动模式兼顾电源与页面负载。只在本机统计耗时，不读取聊天内容。";
            if(explain.Text!=message)explain.Text=message;
        };
        syncPower=describe;
        Action sync=()=>{
            for(int i=0;i<3;i++){
                bool active=o.Energy==ids[i]||i==0&&o.Energy!="quality"&&o.Energy!="save";
                choices[i].Background=active?accent:Brushes.Transparent;
                choices[i].Foreground=active?(Contrast?SystemColors.HighlightTextBrush:Brushes.White):muted;
                choices[i].FontWeight=active?FontWeights.SemiBold:FontWeights.Normal;
                AutomationProperties.SetHelpText(choices[i],active?"当前运行偏好":"选择"+names[i]+"模式");
            }
            protect.IsEnabled=o.Energy!="quality"&&o.Energy!="save"&&o.Policy!="still";
            protect.IsChecked=!o.DisableAdaptiveMotion;
            describe();
        };
        for(int i=0;i<3;i++){
            int index=i;
            var b=choices[i]=Btn(names[i],()=>{o.Energy=ids[index];sync();Refresh();});
            b.Margin=new Thickness();b.Padding=new Thickness(5,6,5,6);
            AutomationProperties.SetName(b,"运行偏好 · "+names[i]);segmented.Children.Add(b);
        }
        protect.Click+=delegate{o.DisableAdaptiveMotion=protect.IsChecked!=true;sync();Refresh();};
        Add(head,new Border{Child=segmented,Padding=new Thickness(3),Background=soft,CornerRadius=new CornerRadius(11)},Dock.Right);
        var title=LabText("动效与性能",17,ink,true);title.VerticalAlignment=VerticalAlignment.Center;head.Children.Add(title);
        content.Children.Add(head);
        var row=new DockPanel{Margin=new Thickness(0,5,0,3)};
        global.VerticalAlignment=VerticalAlignment.Center;
        Add(row,global,Dock.Right);row.Children.Add(protect);
        content.Children.Add(row);content.Children.Add(explain);sync();
        return Card(content,new Thickness(21,14,21,16));
    }
}
