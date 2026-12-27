using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using Entry=TaskActivity.Entry;

internal sealed class TaskPanel : Window
{
    readonly Action<Entry> jump;
    readonly Action settings;
    readonly Brush paper,ink,muted,link,tint,line,soft,waiting,done,error;
    readonly StackPanel list=new StackPanel();
    readonly ScrollViewer scroll=new ScrollViewer();
    readonly List<Item> rows=new List<Item>();
    readonly TextBlock summary,notice;
    readonly Grid body=new Grid();
    readonly ControlTemplate template;
    FrameworkElement placeholder;
    int previous=-1;
    bool closing;
    const string Recent="最近 5 分钟";
    sealed class Item {
        internal Entry Data;
        internal TextBlock Meta;
    }

    static Brush Paint(bool dark,string night,string day,Brush accessible){
        if(SystemParameters.HighContrast)return accessible;
        var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(dark?night:day));
        b.Freeze();return b;
    }
    static TextBlock Label(string text,Brush color,double size=13,bool bold=false){
        return new TextBlock{Text=text,Foreground=color,FontSize=size,
            FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,VerticalAlignment=VerticalAlignment.Center,
            TextTrimming=TextTrimming.CharacterEllipsis};
    }
    static void Docked(DockPanel parent,UIElement node,Dock dock){
        DockPanel.SetDock(node,dock);parent.Children.Add(node);
    }
    static TextBlock Glyph(string symbol,Brush color,double size=15){
        var t=Label(symbol,color,size);t.FontFamily=new FontFamily("Segoe MDL2 Assets");return t;
    }
    Button ActionButton(FrameworkElement child,string text,Action run){
        var b=new Button{Template=template,Content=child,Background=Brushes.Transparent,
            Cursor=Cursors.Hand,ToolTip=text,Padding=new Thickness(9),HorizontalContentAlignment=HorizontalAlignment.Stretch};
        AutomationProperties.SetName(b,text);
        b.Click+=delegate{Dismiss();if(run!=null)run();};
        return b;
    }
    void Dismiss(){
        if(closing)return;
        closing=true;Close();
    }
    internal TaskPanel(bool dark,Action<Entry> jump,Action settings){
        this.jump=jump;this.settings=settings;
        Title="龙娘 · 任务中心";ShowInTaskbar=false;WindowStyle=WindowStyle.None;
        AllowsTransparency=true;ResizeMode=ResizeMode.NoResize;Background=Brushes.Transparent;
        Width=Math.Min(408,Math.Max(260,SystemParameters.WorkArea.Width-20));
        Height=Math.Min(462,Math.Max(180,SystemParameters.WorkArea.Height-20));
        WindowStartupLocation=WindowStartupLocation.Manual;Topmost=true;UseLayoutRounding=true;
        FontFamily=new FontFamily("Segoe UI, Microsoft YaHei UI");
        var fg=SystemColors.WindowTextBrush;
        paper=Paint(dark,"#1C2130","#FFFFFF",SystemColors.WindowBrush);
        ink=Paint(dark,"#F3F5FA","#1B2236",fg);
        muted=Paint(dark,"#B6BDCF","#5F6780",fg);
        link=Paint(dark,"#C0CBFF","#4656AC",fg);
        waiting=Paint(dark,"#FFC584","#95540C",fg);
        done=Paint(dark,"#83E0C5","#127054",fg);
        error=Paint(dark,"#FFA7B0","#B3324C",fg);
        tint=Paint(dark,"#333954","#E7EBFF",SystemColors.WindowBrush);
        line=Paint(dark,"#3F485F","#D3DAE9",fg);
        soft=Paint(dark,"#292E40","#EFF2FA",SystemColors.WindowBrush);
        Resources["TaskHover"]=soft;Resources["TaskFocus"]=link;Resources["TaskLine"]=line;
        Resources["TaskThumb"]=muted;
        if(!SystemParameters.HighContrast)
            Resources.Add(typeof(System.Windows.Controls.Primitives.ScrollBar),XamlReader.Parse(@"<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='ScrollBar'>
            <Setter Property='Width' Value='12'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ScrollBar'>
            <Track Name='PART_Track' Orientation='Vertical' IsDirectionReversed='True' Margin='2,6,0,6'>
            <Track.DecreaseRepeatButton><RepeatButton Command='ScrollBar.PageUpCommand' Opacity='0'/></Track.DecreaseRepeatButton>
            <Track.Thumb><Thumb MinHeight='20' Cursor='Hand'><Thumb.Template><ControlTemplate TargetType='Thumb'>
            <Border Name='thumb' Background='{DynamicResource TaskThumb}' CornerRadius='3' Opacity='0.5' Margin='3,0,2,0'/>
            <ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='thumb' Property='Opacity' Value='1'/></Trigger></ControlTemplate.Triggers>
            </ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
            <Track.IncreaseRepeatButton><RepeatButton Command='ScrollBar.PageDownCommand' Opacity='0'/></Track.IncreaseRepeatButton>
            </Track></ControlTemplate></Setter.Value></Setter></Style>"));
        template=(ControlTemplate)XamlReader.Parse(@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'>
        <Border Name='cell' Background='{TemplateBinding Background}' Padding='{TemplateBinding Padding}' CornerRadius='8' BorderThickness='1' BorderBrush='Transparent'>
            <ContentPresenter VerticalAlignment='Center' HorizontalAlignment='Stretch'/>
        </Border>
        <ControlTemplate.Triggers>
            <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='cell' Property='Background' Value='{DynamicResource TaskHover}'/><Setter TargetName='cell' Property='BorderBrush' Value='{DynamicResource TaskLine}'/></Trigger>
            <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='cell' Property='BorderBrush' Value='{DynamicResource TaskFocus}'/></Trigger>
            <Trigger Property='IsPressed' Value='True'><Setter TargetName='cell' Property='Opacity' Value='0.76'/></Trigger>
        </ControlTemplate.Triggers></ControlTemplate>");
        var shell=new DockPanel();
        Content=new Border{CornerRadius=new CornerRadius(16),BorderThickness=new Thickness(1),BorderBrush=line,
            Background=paper,Child=shell,Padding=new Thickness(12,14,12,9)};
        var head=new DockPanel{Margin=new Thickness(6,2,2,13)};
        Docked(head,ActionButton(Glyph("\uE711",muted,14),"关闭任务中心",null),Dock.Right);
        Docked(head,ActionButton(Glyph("\uE713",ink,16),"任务中心设置",settings),Dock.Right);
        var title=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        title.Children.Add(Label("任务中心",ink,19,true));
        summary=Label("",muted,12);summary.Margin=new Thickness(0,3,0,0);title.Children.Add(summary);
        var mark=new Grid{Width=42,Height=42,Margin=new Thickness(0,0,12,0)};
        mark.Children.Add(new Border{CornerRadius=new CornerRadius(13),Background=tint});
        mark.Children.Add(new System.Windows.Shapes.Path{Stroke=link,StrokeThickness=1.45,Fill=Brushes.Transparent,
            Data=Geometry.Parse("M21 11 A10 10 0 1 0 21 31 A10 10 0 1 0 21 11 M12 20 C-2 38 37 23 34 14 Q33 12 30 13 M21 15 V21 L25 23")});
        mark.Children.Add(new System.Windows.Shapes.Ellipse{Width=5,Height=5,Margin=new Thickness(23,-15,0,0),Fill=link});
        Docked(head,mark,Dock.Left);
        head.Children.Add(title);Docked(shell,head,Dock.Top);
        var foot=new DockPanel();
        notice=Label("",muted,12);Docked(foot,notice,Dock.Right);
        foot.Children.Add(Label("仅本机",muted,12));
        Docked(shell,new Border{BorderBrush=line,BorderThickness=new Thickness(0,1,0,0),
            Padding=new Thickness(5,9,5,2),Margin=new Thickness(5,6,5,0),Child=foot},Dock.Bottom);
        scroll.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
        scroll.HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled;
        scroll.Content=list;scroll.Focusable=false;
        body.Children.Add(scroll);shell.Children.Add(body);
        KeyboardNavigation.SetTabNavigation(shell,KeyboardNavigationMode.Cycle);
        PreviewKeyDown+=delegate(object sender,KeyEventArgs e){
            if(e.Key==Key.Escape){e.Handled=true;Dismiss();}
        };
        Deactivated+=delegate{if(IsVisible)Dismiss();};
        Closing+=delegate{closing=true;};
        Refresh(false,false,null,0);
    }
    static bool Active(Entry e){return e.State=="running"||e.State=="waiting";}
    static bool Same(Entry a,Entry b){
        return a.Key==b.Key && a.SessionId==b.SessionId && a.State==b.State && a.Project==b.Project &&
            a.StartedAt==b.StartedAt && a.FinishedAt==b.FinishedAt;
    }
    static void Set(TextBlock target,string value){if(target.Text!=value)target.Text=value;}
    void Section(string title,int count){
        var group=new DockPanel{Margin=new Thickness(8,8,8,5)};
        var label=Label(title+"   "+count,muted,12,true);label.Margin=new Thickness(0,0,11,0);
        Docked(group,label,Dock.Left);
        group.Children.Add(new Border{Background=line,Height=1});list.Children.Add(group);
    }
    void AddEntry(Entry entry){
        var state=entry.State;
        var color=state=="waiting"?waiting:state=="completed"?done:state=="failed"?error:state=="running"?link:muted;
        string text=state=="waiting"?"待确认":state=="running"?"运行中":state=="completed"?"已完成":state=="failed"?"失败":"已中止";
        string icon=state=="waiting"?"\uE7BA":state=="running"?"\uE768":state=="completed"?"\uE73E":state=="failed"?"\uEA39":"\uE71A";
        string name=String.IsNullOrWhiteSpace(entry.Project)?entry.Title:entry.Project;
        bool canJump=entry.SessionId!=null&&jump!=null;
        var row=new DockPanel();
        var arrow=Glyph(canJump?"\uE76C":"",muted,11);arrow.Width=12;arrow.Margin=new Thickness(10,0,0,0);
        Docked(row,arrow,Dock.Right);
        var status=Label(text,color,12,true);
        status.Margin=new Thickness(6,0,0,0);Docked(row,status,Dock.Right);
        var symbol=Glyph(icon,color);symbol.Width=20;symbol.Margin=new Thickness(2,0,7,0);
        Docked(row,symbol,Dock.Left);
        var words=new StackPanel();
        words.Children.Add(Label(name,ink,14,true));
        var started=new DateTime(621355968000000000L+entry.StartedAt*TimeSpan.TicksPerMillisecond,DateTimeKind.Utc)
            .ToLocalTime().ToString("HH:mm",CultureInfo.InvariantCulture);
        var prefix=entry.SessionId!=null&&name!=entry.Title?entry.SessionId.Substring(28).ToUpperInvariant()+"  ·  ":"";
        var details=new DockPanel{Margin=new Thickness(0,3,0,0),HorizontalAlignment=HorizontalAlignment.Left};
        var meta=Label("",muted,12);
        var left=Label(prefix+started+" 开始",muted,12);
        words.SizeChanged+=delegate(object sender,SizeChangedEventArgs e){
            Set(left,prefix+started+(e.NewSize.Width<198?"":" 开始"));
        };
        Docked(details,meta,Dock.Right);
        details.Children.Add(left);words.Children.Add(details);row.Children.Add(words);
        var item=new Item{Data=entry,Meta=meta};
        rows.Add(item);
        var label=name+"  ·  "+prefix+started+" 开始  ·  "+text+"  ·  "+(canJump?"打开会话":"缺少会话标识");
        if(canJump){
            var b=ActionButton(row,label,()=>jump(item.Data));
            b.Padding=new Thickness(8,8,8,9);
            if(state=="waiting")b.Background=soft;
            list.Children.Add(b);
        }else{
            var b=new Border{Child=row,ToolTip=label,Padding=new Thickness(9,9,9,10)};
            AutomationProperties.SetName(b,label);list.Children.Add(b);
        }
    }
    void Empty(int mode){
        var panel=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(14,4,14,6)};
        string title=mode==0?"开启托盘任务中心":mode==1?"正在连接本机任务":"暂无进行中的任务";
        string text=mode==0?"在设置中开启本机统计，集中查看并行任务。":
            mode==1?"暂时无法获取状态，稍后会自动重试。":"新任务会显示在这里，结束后保留 5 分钟。";
        var icon=Glyph(mode==0?"\uE72E":mode==1?"\uE895":"\uE73E",mode==2?done:link,19);
        icon.HorizontalAlignment=HorizontalAlignment.Center;
        panel.Children.Add(new Border{Background=soft,Width=44,Height=44,CornerRadius=new CornerRadius(22),Child=icon});
        var caption=Label(title,ink,16,true);caption.HorizontalAlignment=HorizontalAlignment.Center;
        caption.Margin=new Thickness(0,13,0,0);panel.Children.Add(caption);
        var hint=Label(text,muted,13);hint.TextWrapping=TextWrapping.Wrap;hint.TextAlignment=TextAlignment.Center;
        hint.Margin=new Thickness(0,6,0,10);panel.Children.Add(hint);
        if(mode==0){
            var b=ActionButton(Label("前往设置",link,13,true),"前往设置",settings);
            b.Background=tint;b.HorizontalAlignment=HorizontalAlignment.Center;b.Padding=new Thickness(18,8,18,8);
            panel.Children.Add(b);
        }
        placeholder=new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalContentAlignment=VerticalAlignment.Center};
        body.Children.Add(placeholder);
    }
    internal void Refresh(bool enabled,bool alerts,Entry[] entries,long now){
        if(closing)return;
        int mode=!enabled?0:entries==null?1:entries.Length==0?2:3;
        int active=0,pending=0;
        bool rebuild=mode!=previous;
        if(mode==3){
            rebuild|=entries.Length!=rows.Count;
            for(int i=0;i<entries.Length;i++){
                var current=entries[i];
                if(Active(current))active++;
                if(current.State=="waiting")pending++;
                if(!rebuild){
                    if(!Same(current,rows[i].Data))rebuild=true;
                    else rows[i].Data=current;
                }
            }
        }
        Set(summary,mode==0?"本机统计已关闭":mode==1?"等待任务状态":(active-pending)+" 项运行中   ·   "+pending+" 项待确认");
        Set(notice,!enabled?"通知已暂停":alerts?"桌面通知已开启":"桌面通知已关闭");
        if(rebuild){
            if(placeholder!=null){body.Children.Remove(placeholder);placeholder=null;}
            rows.Clear();list.Children.Clear();
            scroll.Visibility=mode==3?Visibility.Visible:Visibility.Collapsed;
            if(mode!=3)Empty(mode);
            else{
                if(active>0)Section("当前任务",active);
                for(int i=0;i<entries.Length;i++){
                    if(i==active)Section(Recent,entries.Length-active);
                    AddEntry(entries[i]);
                }
            }
            previous=mode;
        }
        foreach(var item in rows){
            if(!Active(item.Data)&&item.Meta.Text.Length>0)continue;
            long seconds=Math.Max(0,(Active(item.Data)?now:item.Data.FinishedAt)-item.Data.StartedAt)/1000;
            Set(item.Meta,"  ·  "+(seconds>=3600?(seconds/3600)+":":"")+
                (seconds/60%60).ToString("00")+":"+(seconds%60).ToString("00"));
        }
    }
}
