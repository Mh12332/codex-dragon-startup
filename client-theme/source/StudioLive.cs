using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Media;
using System.Windows.Threading;
using Opt=ChatWallpaper.Options;

sealed partial class DragonStudio
{
    internal sealed class LiveLook{
        internal string Source,Key,Library,Mode,PageMode,Reason,Connected;
        internal bool Dark,Native;
        internal long StartupMs=-1;
        internal DragonPerformance Performance;
        internal string ModeName{get{return PageMode=="light"?"浅色":PageMode=="dark"||Dark?"深色":"浅色";}}
    }
    internal Func<LiveLook> Live;
    static readonly string AppVersion=typeof(DragonStudio).Assembly.GetName().Version.ToString(3);
    Action<LiveLook> updateDetails;
    TextBlock liveCaption;
    Button liveButton,pairButton,reviewButton;
    string trayVersion;
    string LocalKey(Opt source){
        if(source==o){
            var copy=source.Copy();copy.LibraryId=CurrentLibraryId;
            return DayNight.Key(copy);
        }
        return DayNight.Key(source);
    }
    Opt DisplayedLook(){
        var source=comparing?initial:o;
        // Base wallpaper dragging and the base style controls edit the actual
        // draft. The other pages preview the local per-scheme overrides.
        var target=source;
        if((comparing||(page!=1&&page!=8&&page!=2))&&!String.IsNullOrEmpty(source.LocalProfiles))
            target=DayNight.Resolve(source,PreviewDark,LocalKey(source));
        return allowDrag&&!comparing?target:ReadingPreview(target);
    }
    static Opt ReadingPreview(Opt target){
        if(!target.LongRead)return target;
        var next=target.Copy();next.Reading=Math.Max(90,next.Reading);next.ReadWidth=Math.Max(72,next.ReadWidth);
        next.DecorIntensity=(int)Math.Round(next.DecorIntensity*.65);
        return next;
    }
    static string Reason(string key){
        switch(key){
            case "playing":return "动态播放中";
            case "buffering":return "壁纸正在缓冲";
            case "unavailable":return "播放失败，已显示封面";
            case "adaptive":return "页面繁忙，暂缓动效";
            case "quiet":return "临时关闭装饰";
            case "off":return "壁纸已关闭";
            case "still":return "静读封面";
            case "economy":return "节能暂停";
            case "reduced":return "系统减少动态";
            case "background":return "后台暂停";
            case "hidden":return "窗口不可见";
            case "static":return "静态画面";
            default:return "等待页面反馈";
        }
    }
    void FooterTools(DockPanel bar){
        pairButton=CommandButton("\uE708","昼夜对照",OpenPair);
        pairButton.ToolTip="同屏比较这套主题的两种外观，独立调整构图和阅读参数  (Ctrl+J)";
        pairButton.Padding=new Thickness(10,9,10,9);
        pairButton.Background=tint;pairButton.Foreground=link;
        Add(bar,pairButton,Dock.Right);
        reviewButton=Btn("保存预览",ReviewChanges);reviewButton.Background=Brushes.Transparent;
        reviewButton.ToolTip="检查更改或载入上次修改前的设置";
        reviewButton.Padding=new Thickness(8,9,8,9);
        if(!showcase)Add(bar,reviewButton,Dock.Right);
        var left=new DockPanel{LastChildFill=true};
        var bulb=new Border{Width=7,Height=7,CornerRadius=new CornerRadius(4),
            Background=offline?NoticeBrush:link,Margin=new Thickness(2,0,8,0)};
        Add(left,bulb,Dock.Left);
        liveCaption=Text("",12);liveCaption.Margin=new Thickness(0);
        liveCaption.TextWrapping=TextWrapping.NoWrap;liveCaption.TextTrimming=TextTrimming.CharacterEllipsis;
        liveCaption.Foreground=offline?NoticeBrush:link;left.Children.Add(liveCaption);
        var box=new StackPanel();
        liveButton=Btn("",ShowLive);
        liveButton.Content=left;liveButton.Padding=new Thickness(2,2,5,2);liveButton.Margin=new Thickness();
        liveButton.Background=Brushes.Transparent;liveButton.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        AutomationProperties.SetName(liveButton,"当前运行状态");
        liveButton.ToolTip="查看正在生效的主题、版本和动态状态";
        box.Children.Add(liveButton);
        state.FontSize=12;state.Margin=new Thickness(3,1,0,0);
        box.Children.Add(state);box.VerticalAlignment=VerticalAlignment.Center;
        bar.Children.Add(box);
    }
    internal void RefreshLive(){
        if(liveCaption==null)return;
        if(pairButton!=null)pairButton.IsEnabled=!comparing&&!libraryBusy;
        if(reviewButton!=null)reviewButton.IsEnabled=!comparing&&!libraryBusy;
        if(offline)trayVersion=DragonTray.ListeningVersion();
        var info=Live==null?null:Live();
        if(offline)liveCaption.Text="编辑器 "+AppVersion+"  ·  托盘 "+trayVersion+"  ·  重启后生效";
        else if(showcase)liveCaption.Text="体验模式  ·  "+AppVersion;
        else if(info==null)liveCaption.Text="外观中心 "+AppVersion+"  ·  运行状态";
        else liveCaption.Text=info.Source+"  ·  "+info.ModeName+"  ·  "+Reason(info.Reason);
        if(updateDetails!=null&&info!=null)updateDetails(info);
        if(refreshOptimization!=null)refreshOptimization(info);
    }
    void ShowLive(){
        var window=Sheet("当前运行状态",548,482);
        var body=new DockPanel{Margin=new Thickness(24,19,24,18)};
        var top=new StackPanel();
        top.Children.Add(Text("当前运行状态",21));
        top.Children.Add(Text("显示托盘和页面反馈，未保存的预览不影响这里。",13,true));
        Add(body,top,Dock.Top);
        var close=Btn("知道了",()=>window.Close(),true);close.IsCancel=true;
        close.HorizontalAlignment=HorizontalAlignment.Right;close.Margin=new Thickness(0,14,0,0);
        Add(body,close,Dock.Bottom);
        var content=new StackPanel{Margin=new Thickness(0,12,0,0)};
        Func<string,string,TextBlock> field=(title,value)=>{
            var row=new DockPanel{Margin=new Thickness(0,4,0,4)};
            var key=Text(title,13,true);key.Width=100;Add(row,key,Dock.Left);
            var block=Text(value??"未知",13);
            row.Children.Add(block);content.Children.Add(row);return block;
        };
        var info=Live==null?null:Live();
        field("外观中心",AppVersion);
        field("托盘进程",showcase?"未连接 · 体验模式":offline?DragonTray.ListeningVersion():info==null?"未知":AppVersion);
        if(offline){
            var note=Text("旧托盘仍在工作。请在任务完成后保存工作，从 Codex 的托盘退出客户端，再右键龙娘托盘选择「退出龙娘工具」。最后从桌面打开「Codex · 龙娘版」。",14);
            note.LineHeight=25;content.Children.Add(Card(note,new Thickness(16,12,16,12)));
        }else if(info!=null){
            var theme=field("主题来源",null);
            var mode=field("深浅模式",null);
            var pageMode=field("聊天页面",null);
            var motion=field("动态状态",null);
            var connection=field("聊天连接",null);
            string lastKey=null, name=null;
            updateDetails=current=>{
                string key=current.Key??(current.Library==null?DayNight.Key(initial):"#"+current.Library);
                if(key!=lastKey){
                    name=ThemeLabel(key);lastKey=key;
                    // Looking up a name must never change the open editor selection.
                    if(name==null&&ThemeAutomation.UserKey(key)){
                        try{
                            var saved=Array.Find(store.Library.List(),e=>"#"+e.Id==key);
                            if(saved!=null)name=saved.Name;
                        }catch(Exception){name=null;}
                    }
                }
                string label=current.Native?"原生外观":key==null?"自定义或未启用":name??"自定义外观";
                theme.Text=current.Source+"  ·  "+label;
                mode.Text=(current.Mode=="system"?"跟随系统":current.Mode=="light"||current.Mode=="dark"?"客户端指定":"本机回退")+"  ·  "+(current.Dark?"深色":"浅色");
                pageMode.Text=current.PageMode==null?"暂无页面反馈":current.ModeName+"  ·  按页面底色显示";
                motion.Text=Reason(current.Reason)+"  ·  "+PolicyName(initial.Policy);
                connection.Text=current.Connected??"未知";
            };
            updateDetails(info);
            content.Children.Add(Text("多窗口时显示用于工作区预览的页面。播放状态以最后一次页面回报为准。",12,true));
        }else content.Children.Add(Text("当前未连接托盘，未读取聊天页面。",13,true));
        body.Children.Add(new ScrollViewer{Content=content,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        window.Content=body;
        try{window.ShowDialog();}finally{updateDetails=null;}
    }
    void ReadingTools(){
        Heading("阅读与动态");
        Flag("增强弱文字",o.BoostMuted,v=>o.BoostMuted=v).ToolTip="提高侧栏小字、辅助信息与提示文字的对比度";
        Flag("代码阅读保护",o.CodeGuard,v=>o.CodeGuard=v).ToolTip="加强代码区底色，保留原生语法着色";
        Flag("长时间阅读",o.LongRead,v=>o.LongRead=v).ToolTip="正文保护至少 90%，保护宽度至少 72%，淡化装饰。关闭即恢复";
        Pick("全局动态","按主题|仅前台播放|始终静读","theme|foreground|still",o.Policy,v=>o.MotionPolicy=v);
        Note("跨主题和工作区生效。始终静读保留原片并暂停星轨，节能和系统减少动态仍然优先。");
        Row(CommandButton("\uE8A1","阅读建议",OpenReadability),CommandButton("\uE9D2","优化中心",()=>Build(OptimizePage)));
        AddPairButton();
    }
    void AddPairButton(){
        var key=LocalKey(o);
        bool active=key!=null&&DayNight.Resolve(o,PreviewDark,key)!=o;
        var pair=CommandButton("\uE708",active?"编辑昼夜方案":"昼夜对照",OpenPair);
        pair.Background=tint;pair.Foreground=link;Row(pair);
        if(active)Note("当前模式已有独立参数。本页编辑通用底稿，生效值请在昼夜对照中调整。");
    }
}
