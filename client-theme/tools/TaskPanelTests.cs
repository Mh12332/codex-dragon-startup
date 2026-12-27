using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Collections.Generic;
using Entry=TaskActivity.Entry;

// Off-screen only. No real logs, task feed, system notifications or URI opening.
static class TaskPanelTests
{
    static readonly long now=(new DateTime(2026,12,27,19,26,0,DateTimeKind.Local).ToUniversalTime().Ticks-
        621355968000000000L)/TimeSpan.TicksPerMillisecond;
    static readonly string folder=Path.GetFullPath("client-theme/bin/TaskPanelTests");
    static IEnumerable<T> Find<T>(DependencyObject root) where T:DependencyObject {
        if(root is T)yield return (T)root;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)
            foreach(var child in Find<T>(VisualTreeHelper.GetChild(root,i)))yield return child;
    }
    static void Check(bool ok,string label){
        if(!ok)throw new Exception("Task center: "+label);
    }
    static Entry Fake(int n,string project,string state,int age,int ended=0){
        var id="01a2b100-a000-7000-8000-0000"+(0x25C0731U*(uint)(1+n)).ToString("x8",CultureInfo.InvariantCulture);
        return new Entry("task-"+n,id,state,now-age*1000,now-ended*1000,ended==0?0:now-ended*1000,project);
    }
    static void Render(FrameworkElement root,string name=null,int width=408,int height=462){
        var bounds=new Size(width,height);
        root.Measure(bounds);root.Arrange(new Rect(bounds));root.UpdateLayout();
        if(name==null)return;
        var image=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
        image.Render(root);
        var encoder=new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        using(var file=File.Create(Path.Combine(folder,name+".png")))encoder.Save(file);
    }
    static void Click(Button b){b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}
    [STAThread] static void Main(){
        Directory.CreateDirectory(folder);
        var tasks=new[]{Fake(0,"龙娘外观中心","waiting",474),Fake(1,"Astra Studio","running",82),
            Fake(2,"星轨壁纸","completed",652,35),Fake(3,"设备联调","failed",411,160),Fake(4,"打包测试","aborted",575,265)};
        foreach(var dark in new[]{true,false}){
            string name=dark?"dark":"light";
            Entry jumped=null;
            int settings=0;
            var panel=new TaskPanel(dark,e=>jumped=e,()=>settings++);
            var root=(FrameworkElement)panel.Content;
            Func<string,bool> contains=s=>Find<TextBlock>(root).Any(t=>t.Text.Contains(s));
            panel.Refresh(false,true,tasks,now);
            Render(root,name+"-off");
            Check(contains("本机统计已关闭")&&!contains("Astra Studio"),"privacy before consent");
            panel.Refresh(true,true,null,now);
            Render(root,name+"-connecting");
            Check(contains("正在连接")&&!contains("暂无"),"connection state");
            panel.Refresh(true,false,new Entry[0],now);
            Render(root,name+"-empty");
            Check(contains("暂无")&&contains("通知已关闭"),"empty state");
            panel.Refresh(true,true,tasks,now);
            Render(root,name);
            Check(contains("待确认")&&contains("运行中")&&contains("已完成")&&contains("已中止")&&contains("失败"),"states");
            Check(contains("最近 5 分钟")&&contains("01:22")&&contains("07:54")&&contains("10:17"),"clock and history");
            var data=Enumerable.Range(0,26).Select(i=>Fake(i,i==0?
                "视觉工作区 · 这是一个非常长的本地项目名称 Long session workspace 👋":"工作区 "+(i+1),"running",i+80)).ToArray();
            panel.Refresh(true,false,data,now);Render(root,name+"-compact",322,315);
            var scroll=Find<ScrollViewer>(root).Single();
            Check(scroll.ScrollableHeight>400 && scroll.ScrollableWidth==0,"long list scroll");
            scroll.ScrollToVerticalOffset(216);Render(root,null,322,315);
            double offset=scroll.VerticalOffset;
            var before=Find<Button>(root).First(b=>AutomationProperties.GetName(b).Contains("工作区 5 "));
            var clone=data.Select(e=>new Entry(e.Key,e.SessionId,e.State,e.StartedAt,e.UpdatedAt+1000,e.FinishedAt,e.Project)).ToArray();
            panel.Refresh(true,true,clone,now+1000);
            Render(root,null,322,315);
            Check(Find<Button>(root).Contains(before)&&offset>0&&scroll.VerticalOffset==offset,"stable timer update");
            Check(contains("01:21")&&contains("通知已开启"),"timer increment and alert toggle");
            panel.Refresh(true,true,new[]{new Entry("missing",null,"running",now-1000,now,0)},now);
            Render(root);
            Check(!Find<Button>(root).Any(b=>AutomationProperties.GetName(b).Contains("打开会话")),"invalid destination");
            panel.Refresh(true,true,tasks,now);
            Render(root);
            Click(Find<Button>(root).Single(b=>AutomationProperties.GetName(b).Contains("Astra Studio")));
            Check(jumped==tasks[1]&&settings==0,"selected destination");
            var off=new TaskPanel(dark,e=>jumped=null,()=>settings++);
            root=(FrameworkElement)off.Content;
            Render(root);
            Click(Find<Button>(root).Single(b=>AutomationProperties.GetName(b)=="前往设置"));
            Check(jumped==tasks[1]&&settings==1,"settings route");
        }
        Console.WriteLine("PASS tray panel dark/light, privacy, statuses, long list, clock, session routing and settings");
    }
}
