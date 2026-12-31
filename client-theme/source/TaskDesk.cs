using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Entry=TaskActivity.Entry;
using View=WallpaperSession.TaskView;

// The tray owns one file reader regardless of how many windows or themes are
// open. Stopping drops the reference immediately; no reads on the UI thread.
internal sealed class TaskReader : IDisposable
{
    readonly CancellationTokenSource cancel=new CancellationTokenSource();
    readonly object gate=new object();
    volatile Entry[] latest;
    bool stopped;
    internal Entry[] Latest {get{return latest;}}
    internal TaskReader(string testRoot=null)
    {
        var thread=new Thread(()=>Run(testRoot)){Name="Dragon local tasks",IsBackground=true};
        thread.Start();
    }
    void Run(string root)
    {
        try{
            using(var reader=new TaskActivity(root,useProfile:root==null)){
                var token=cancel.Token;
                while(!token.IsCancellationRequested){
                    reader.Configure(true);
                    reader.Poll(token);
                    lock(gate)if(!stopped)latest=reader.Entries;
                    if(token.WaitHandle.WaitOne(1250))break;
                }
            }
        }catch(OperationCanceledException){}
        catch(Exception){latest=null;}
        finally{lock(gate){stopped=true;cancel.Dispose();}}
    }
    public void Dispose(){
        lock(gate){
            latest=null;
            if(stopped)return;
            stopped=true;
            cancel.Cancel();
        }
    }
}

// UI-thread reducer. Never infer failure from inactivity or a vanished file.
internal sealed class TaskDesk
{
    readonly Dictionary<string,Entry> previous=new Dictionary<string,Entry>();
    readonly Dictionary<string,Entry> pending=new Dictionary<string,Entry>();
    readonly Dictionary<string,long> finished=new Dictionary<string,long>();
    long enabledAt,due;
    internal Entry[] Items {get;private set;}
    internal int Waiting {get;private set;}
    internal int Running {get;private set;}
    internal string Summary {
        get {
            if(Items==null)return "正在查找本机任务";
            if(Running+Waiting>0)return "运行 "+Running+"  ·  待确认 "+Waiting;
            return Items.Length>0?"最近结束 "+Items.Length+" 项":"暂无运行任务";
        }
    }
    internal static string Link(string id){
        Guid value;
        return id!=null && id.Length==36 && Guid.TryParseExact(id,"D",out value) && value!=Guid.Empty
            ?"codex://threads/"+value.ToString("D"):null;
    }
    internal void Reset(long now){
        enabledAt=now;Items=null;Running=Waiting=0;due=0;
        previous.Clear();pending.Clear();finished.Clear();
    }
    static bool Visible(Entry task,View[] views,long now){
        return task.SessionId!=null&&views.Any(v=>v.Id==task.SessionId&&v.Focused&&now-v.SeenAt<=4000&&v.SeenAt>=task.StartedAt);
    }
    static bool Same(Entry a,Entry b){
        return a!=null&&a.Key==b.Key&&a.State==b.State&&a.UpdatedAt==b.UpdatedAt&&a.SessionId==b.SessionId&&a.Project==b.Project;
    }
    internal void DismissAlerts(){pending.Clear();}
    internal Entry[] Update(Entry[] source,View[] views,long now,bool allow,bool codexForeground,bool toastBusy=false)
    {
        // An incomplete poll is not a cancellation. Retain the coalesced batch
        // briefly and confirm its state on the next complete observation.
        if(!allow || now-due>15000)pending.Clear();
        if(source==null){
            if(codexForeground)
                foreach(var item in pending.Values.Where(t=>Visible(t,views,now)).ToArray())pending.Remove(item.Key);
            Items=null;Running=Waiting=0;return null;
        }
        var rows=new List<Entry>();
        var seen=new HashSet<string>();
        foreach(var item in source){
            if(!seen.Add(item.Key))continue;
            Entry last;previous.TryGetValue(item.Key,out last);
            var row=item;
            if(item.State=="running"&&item.SessionId!=null){
                var page=views.FirstOrDefault(v=>v.Id==item.SessionId&&v.Waiting&&v.SeenAt>=item.UpdatedAt&&now-v.SeenAt<=7500);
                if(page!=null){
                    long when=last!=null&&last.State=="waiting"?last.UpdatedAt:page.SeenAt;
                    row=new Entry(item.Key,item.SessionId,"waiting",item.StartedAt,when,0,item.Project);
                }
            }
            bool ended=row.State=="completed"||row.State=="failed"||row.State=="aborted";
            bool notify=false;
            if(ended){
                notify=!finished.ContainsKey(row.Key)&&row.FinishedAt>=enabledAt&&row.FinishedAt>=now-30000;
                finished[row.Key]=now;
            }else if(row.State=="waiting"){
                notify=(last==null||last.State!="waiting")&&row.UpdatedAt>=enabledAt;
            }else pending.Remove(row.Key);
            if(Same(last,row))row=last;
            previous[row.Key]=row;
            rows.Add(row);
            if(!allow || (ended&&row.FinishedAt<now-30000) || (codexForeground&&Visible(row,views,now)))pending.Remove(row.Key);
            else if(notify){
                if(pending.Count==0)due=now+1100;
                pending[row.Key]=row;
            }
        }
        foreach(var key in previous.Keys.Where(k=>!seen.Contains(k)).ToArray()){
            previous.Remove(key);pending.Remove(key);
        }
        foreach(var key in finished.Where(p=>now-p.Value>360000).Select(p=>p.Key).ToArray())finished.Remove(key);
        var list=rows.OrderBy(e=>e.State=="waiting"?0:e.State=="running"?1:2).ThenByDescending(e=>e.UpdatedAt).ToArray();
        if(Items==null||!Items.SequenceEqual(list))Items=list;
        Waiting=list.Count(e=>e.State=="waiting");Running=list.Count(e=>e.State=="running");
        // Keep a single queue while an earlier toast is on screen. Every poll
        // can still retire a resolved, seen or expired request before delivery.
        if(pending.Count==0||now<due||toastBusy)return null;
        var batch=list.Where(e=>pending.ContainsKey(e.Key)).ToArray();
        pending.Clear();
        return batch.Length==0?null:batch;
    }
    internal bool IsCurrent(Entry row){
        Entry current;
        return Items!=null&&previous.TryGetValue(row.Key,out current)&&current.State==row.State;
    }
}
