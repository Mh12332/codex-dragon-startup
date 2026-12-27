using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Windows.Interop;
using Entry=TaskActivity.Entry;

sealed partial class DragonContext
{
    readonly TaskDesk taskDesk=new TaskDesk();
    readonly Timer taskClick=new Timer{Interval=Math.Max(150,SystemInformation.DoubleClickTime)};
    readonly Dictionary<string,Entry> queuedTasks=new Dictionary<string,Entry>();
    TaskReader taskReader;
    TaskPanel taskPanel;
    TaskToast taskToast;
    long refreshAt;
    void BindTasks(){
        taskClick.Tick+=delegate{
            taskClick.Stop();if(!exiting)RunEntry(OpenTasks);
        };
        tray.MouseClick+=delegate(object sender,MouseEventArgs e){
            taskClick.Stop();
            if(!exiting&&e.Button==MouseButtons.Left)taskClick.Start();
        };
        tray.MouseDoubleClick+=delegate(object sender,MouseEventArgs e){
            taskClick.Stop();
            if(!exiting&&e.Button==MouseButtons.Left)OpenCodex();
        };
    }
    [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(Point point,uint flags);
    [DllImport("shcore.dll")]static extern int GetDpiForMonitor(IntPtr monitor,int type,out uint x,out uint y);
    [DllImport("user32.dll")]static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int width,int height,uint flags);
    internal static Rectangle PopupBounds(Rectangle area,Point at,double scale,double width,double height,bool panel){
        var pad=Math.Min(14,Math.Min(area.Width,area.Height)/10);
        var w=Math.Max(1,Math.Min(area.Width-2*pad,(int)Math.Round(scale*width)));
        var h=Math.Max(1,Math.Min(area.Height-2*pad,(int)Math.Round(scale*height)));
        int right=area.Right-w-pad,bottom=area.Bottom-h-pad;
        int x=panel?Math.Max(area.Left+pad,Math.Min(right,at.X-w/2)):right;
        int y=panel?Math.Max(area.Top+pad,Math.Min(bottom,at.Y>=area.Top+area.Height/2?at.Y-h-pad:at.Y+pad)):bottom;
        return new Rectangle(x,y,w,h);
    }
    static void ShowPopup(System.Windows.Window form,bool panel)
    {
        var at=Cursor.Position;
        var area=Screen.FromPoint(at).WorkingArea;
        double scale=1;
        try{
            uint x,y;
            if(GetDpiForMonitor(MonitorFromPoint(at,2),0,out x,out y)==0&&x>0)scale=x/96.0;
        }catch(EntryPointNotFoundException){}catch(DllNotFoundException){}
        var rect=PopupBounds(area,at,scale,form.Width,form.Height,panel);
        form.Width=rect.Width/scale;form.Height=rect.Height/scale;
        var hwnd=new WindowInteropHelper(form).EnsureHandle();
        SetWindowPos(hwnd,new IntPtr(-1),rect.X,rect.Y,rect.Width,rect.Height,0x10);
        form.Show();
        if(form.IsVisible){
            SetWindowPos(hwnd,new IntPtr(-1),rect.X,rect.Y,rect.Width,rect.Height,0x10);
            if(panel)form.Activate();
        }
    }
    void OpenTasks()
    {
        taskClick.Stop();
        if(exiting)return;
        if(taskPanel!=null){taskPanel.Activate();return;}
        if(taskToast!=null)taskToast.Close();
        queuedTasks.Clear();
        var pane=new TaskPanel(appearance.DarkStudio,VisitTask,()=>Post(()=>Configure(10)));
        pane.Closed+=delegate{if(taskPanel==pane)taskPanel=null;};
        pane.Refresh(appearance.TaskOverview,appearance.TaskAlerts,taskDesk.Items,TaskActivity.Now);
        taskPanel=pane;
        try{ShowPopup(pane,true);}
        catch{taskPanel=null;pane.Close();throw;}
    }
    void VisitTask(Entry row)
    {
        if(exiting||!appearance.TaskOverview)return;
        string uri=TaskDesk.Link(row.SessionId);
        if(uri==null){OpenTasks();return;}
        try{
            // Only registered Codex thread links with an exact GUID can be
            // constructed. No prompt, command, local path or arbitrary URI.
            using(Process.Start(new ProcessStartInfo(uri){UseShellExecute=true})){}
        }catch(Exception){
            OpenCodex();
            tray.ShowBalloonTip(3800,"任务中心","无法跳转到指定会话，已尝试唤回 Codex。",ToolTipIcon.Info);
        }
    }
    void StopTaskAlerts(){
        queuedTasks.Clear();
        if(taskToast!=null)taskToast.Close();
    }
    void RefreshTasks(IntPtr host)
    {
        var now=TaskActivity.Now;
        bool on=appearance.TaskOverview;
        if(on!=(taskReader!=null)){
            if(taskReader!=null){taskReader.Dispose();taskReader=null;}
            taskDesk.Reset(now);
            if(on)taskReader=new TaskReader();
            refreshAt=0;
        }
        bool allow=on&&appearance.TaskAlerts&&!focusQuiet&&!Playing&&settingsWindow==null&&taskPanel==null;
        if(!allow)StopTaskAlerts();
        if(clock.ElapsedMilliseconds<refreshAt||(!on&&taskPanel==null))return;
        refreshAt=clock.ElapsedMilliseconds+740;
        var batch=on?taskDesk.Update(taskReader.Latest,session.TaskViews,now,allow,
            host!=IntPtr.Zero&&host==NativeWindowApi.GetForegroundWindow()):null;
        if(taskPanel!=null)taskPanel.Refresh(on,appearance.TaskAlerts,taskDesk.Items,now);
        if(!allow)return;
        if(taskToast!=null&&!taskToast.Batch.Any(taskDesk.IsCurrent))taskToast.Close();
        if(batch!=null)foreach(var row in batch)queuedTasks[row.Key]=row;
        if(taskToast!=null||queuedTasks.Count==0)return;
        var fresh=queuedTasks.Values.Where(e=>taskDesk.IsCurrent(e)&&
            (e.State=="waiting"||now-e.FinishedAt<30000)).ToArray();
        queuedTasks.Clear();
        if(fresh.Length==0||!TaskToast.Allowed())return;
        try{
            var toast=new TaskToast(appearance.DarkStudio,fresh,VisitTask,()=>RunEntry(OpenTasks));
            toast.Closed+=delegate{if(taskToast==toast)taskToast=null;};
            taskToast=toast;
            ShowPopup(toast,false);
        }catch(Exception){
            // Broken shell/monitor state must not affect the resident tray.
            var failed=taskToast;taskToast=null;
            if(failed!=null)try{failed.Close();}catch(InvalidOperationException){}
        }
    }
    void DisposeTasks()
    {
        taskClick.Stop();taskClick.Dispose();
        if(taskReader!=null){taskReader.Dispose();taskReader=null;}
        if(taskPanel!=null)taskPanel.Close();
        StopTaskAlerts();
    }
}
