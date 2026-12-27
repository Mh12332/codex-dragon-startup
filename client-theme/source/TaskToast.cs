using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Entry=TaskActivity.Entry;

// A notification is bound to its own immutable batch. Reusing a single
// NotifyIcon balloon callback can route an older click to a newer session.
internal sealed class TaskToast : Window
{
    [DllImport("shell32.dll")]static extern int SHQueryUserNotificationState(out int state);
    [DllImport("user32.dll",EntryPoint="GetWindowLongW")]static extern int GetStyle(IntPtr window,int index);
    [DllImport("user32.dll",EntryPoint="SetWindowLongW")]static extern int SetStyle(IntPtr window,int index,int style);
    internal static bool Allowed(){
        try{
            int mode;
            if(SHQueryUserNotificationState(out mode)!=0 || mode!=5)return false;
            object setting=Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\PushNotifications","ToastEnabled",1);
            return !(setting is int)||(int)setting!=0;
        }catch(Exception){return false;}
    }
    internal readonly Entry[] Batch;
    internal readonly string Heading,Detail,ActionText;
    readonly DispatcherTimer expiry=new DispatcherTimer{Interval=TimeSpan.FromSeconds(9)};
    static Brush Paint(bool dark,string night,string day,Brush contrast){
        if(SystemParameters.HighContrast)return contrast;
        var c=new SolidColorBrush((Color)ColorConverter.ConvertFromString(dark?night:day));c.Freeze();return c;
    }
    static TextBlock Label(string text,Brush ink,double size,bool bold=false){
        return new TextBlock{Text=text,Foreground=ink,FontSize=size,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,
            VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
    }
    internal TaskToast(bool dark,Entry[] batch,Action<Entry> open,Action list)
    {
        Batch=batch;
        var row=batch[0];
        bool group=batch.Length>1,wait=batch.Any(t=>t.State=="waiting"),fail=batch.Any(t=>t.State=="failed");
        bool stop=row.State=="aborted";
        Heading=group?batch.Length+" 项任务有更新":wait?"任务等待确认":fail?"任务执行失败":stop?"任务已中止":"任务已完成";
        var count=batch.Count(t=>t.State=="waiting");
        Detail=group?(count>0?count+" 项待确认":"查看最近的任务结果"):row.Title;
        bool direct=!group&&TaskDesk.Link(row.SessionId)!=null;
        ActionText=direct?"打开会话":"任务中心";
        Title="Codex Dragon · "+Heading;
        ShowActivated=false;ShowInTaskbar=false;Topmost=true;WindowStyle=WindowStyle.None;
        AllowsTransparency=true;ResizeMode=ResizeMode.NoResize;Background=Brushes.Transparent;
        WindowStartupLocation=WindowStartupLocation.Manual;UseLayoutRounding=true;
        Width=362;Height=111;FontFamily=new FontFamily("Segoe UI, Microsoft YaHei UI");
        var ink=Paint(dark,"#F3F5FA","#1B2236",SystemColors.WindowTextBrush);
        var muted=Paint(dark,"#B6BDCF","#5F6780",SystemColors.WindowTextBrush);
        var tint=Paint(dark,"#C0CBFF","#4656AC",SystemColors.WindowTextBrush);
        var accent=wait?Paint(dark,"#FFC584","#95540C",ink):fail?Paint(dark,"#FFA7B0","#B3324C",ink):
            stop||group?tint:Paint(dark,"#83E0C5","#127054",ink);
        var frame=new Border{Background=Paint(dark,"#1C2130","#FFFFFF",SystemColors.WindowBrush),
            BorderThickness=new Thickness(1),BorderBrush=Paint(dark,"#46516A","#CED6E5",ink),CornerRadius=new CornerRadius(16),
            Margin=new Thickness(3),Padding=new Thickness(16,11,12,12)};
        var stack=new DockPanel();
        var header=new DockPanel{Margin=new Thickness(0,0,0,8)};
        var close=new Border{Child=new TextBlock{Text="\uE711",FontFamily=new FontFamily("Segoe MDL2 Assets"),FontSize=11,
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,Foreground=muted},
            Width=24,Height=24,Background=Brushes.Transparent,CornerRadius=new CornerRadius(6),Cursor=Cursors.Hand};
        AutomationProperties.SetName(close,"关闭通知");
        close.MouseEnter+=delegate{close.Background=Paint(dark,"#343D54","#E8ECF8",SystemColors.ControlBrush);};
        close.MouseLeave+=delegate{close.Background=Brushes.Transparent;};
        close.MouseLeftButtonUp+=delegate(object sender,MouseButtonEventArgs args){args.Handled=true;Close();};
        DockPanel.SetDock(close,Dock.Right);header.Children.Add(close);
        header.Children.Add(Label("Codex Dragon    ·    本机任务",muted,12,true));
        DockPanel.SetDock(header,Dock.Top);stack.Children.Add(header);
        var body=new DockPanel();
        var sig=new TextBlock{Text=wait?"\uE7BA":fail?"\uEA39":group?"\uE9D5":stop?"\uE71A":"\uE73E",
            FontFamily=new FontFamily("Segoe MDL2 Assets"),FontSize=17,Foreground=accent,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        var glyph=new Border{Child=sig,Width=40,Height=40,CornerRadius=new CornerRadius(12),Margin=new Thickness(0,0,12,0),
            Background=Paint(dark,"#2B3348","#F1F3FB",SystemColors.WindowBrush)};
        DockPanel.SetDock(glyph,Dock.Left);body.Children.Add(glyph);
        var action=Label(ActionText+"  ↗",tint,12,true);
        action.Margin=new Thickness(6,0,7,0);DockPanel.SetDock(action,Dock.Right);body.Children.Add(action);
        var text=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        text.Children.Add(Label(Heading,ink,15,true));
        var sub=Label(Detail,muted,12);sub.Margin=new Thickness(0,3,0,0);text.Children.Add(sub);
        body.Children.Add(text);stack.Children.Add(body);frame.Child=stack;Content=frame;
        frame.Cursor=Cursors.Hand;
        AutomationProperties.SetName(frame,Heading+"，"+Detail+"，"+ActionText);
        frame.MouseLeftButtonUp+=delegate{Close();if(direct)open(row);else list();};
        SourceInitialized+=delegate{
            var h=new WindowInteropHelper(this).Handle;
            SetStyle(h,-20,GetStyle(h,-20)|0x08000000|0x80);
        };
        expiry.Tick+=delegate{Close();};
        Loaded+=delegate{expiry.Start();};
        MouseEnter+=delegate{expiry.Stop();};
        MouseLeave+=delegate{if(IsVisible)expiry.Start();};
        Closed+=delegate{expiry.Stop();};
    }
}
