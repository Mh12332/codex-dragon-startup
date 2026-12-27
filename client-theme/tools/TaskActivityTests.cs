using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using Row=System.Collections.Generic.Dictionary<string,object>;

// Synthetic session directories only. Never connect to a user client, read a
// real profile or pass real task ids/content to a renderer.
static class TaskActivityTests
{
    static int checks;
    static long now=TaskActivity.Now;
    static readonly JavaScriptSerializer json=new JavaScriptSerializer();
    static void Check(bool ok,string label){if(!ok)throw new Exception("Activity: "+label);checks++;}
    static string Event(string name,string turn,long ms=0,string root=null,string kind="event_msg",string tool=null)
    {
        return json.Serialize(new{timestamp=new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc).AddMilliseconds(now+ms).ToString("o",CultureInfo.InvariantCulture),
            type=kind,payload=new{type=name,turn_id=turn,root_turn_id=root,name=tool}})+"\n";
    }
    static void Counts(TaskActivity feed,int count,int waiting,long oldest,string outcome=null){
        feed.Poll(CancellationToken.None);
        Row data=json.Deserialize<Row>(feed.Snapshot);
        Check(data!=null&&data.Count==5&&(int)data["active"]==count&&(int)data["waiting"]==waiting,"counts: "+feed.Snapshot);
        Check(Convert.ToInt64(data["startedAt"])==oldest,"oldest time");
        Check((string)data["outcome"]==outcome&&(outcome==null)==(Convert.ToInt64(data["finishedAt"])==0),"explicit outcome");
        Check(!feed.Snapshot.Contains("not-sent")&&!feed.Snapshot.Contains("rollout"),"aggregate only");
        if(count>0)Check(feed.TraySummary=="运行 "+(count-waiting)+" · 待确认 "+waiting,"correct local tray counts");
    }
    static void Scanner(string root){
        string folder=Path.Combine(root,"2021","01","02");
        string a=Path.Combine(folder,"rollout-not-sent.jsonl"),b=Path.Combine(folder,"rollout-b.jsonl");
        using(var feed=new TaskActivity(root,()=>now)){
            feed.Configure(true);feed.Poll(CancellationToken.None);
            Check(feed.Snapshot=="null","new profile");
            Directory.CreateDirectory(folder);
            File.WriteAllText(a,Event("task_started","not-sent",-3600001)
                +"{\"type\":\"response_item\",\"payload\":{\"type\":\"message\",\"content\":\""+new string('z',12*1024*1024)+"\"}}\n"
                +Event("token_count","not-sent",-1000));
            File.WriteAllText(b,Event("task_started","B",-42000)+Event("exec_approval_request","B",-1100));
            File.WriteAllText(Path.Combine(folder,"rollout-child.jsonl"),Event("task_started","child",-1000,"B"));
            File.WriteAllText(Path.Combine(folder,"rollout-meta.jsonl"),
                "{\"type\":\"session_meta\",\"payload\":{\"source\":{\"subagent\":{\"thread_spawn\":{}}}}}\n"+Event("task_started","subagent"));
            File.WriteAllText(Path.Combine(folder,"rollout-stale.jsonl"),Event("task_started","old",-4200000));
            File.WriteAllText(Path.Combine(folder,"rollout-copy.jsonl"),Event("task_started","B",-42000));
            File.WriteAllText(Path.Combine(folder,"rollout-done.jsonl"),Event("task_started","done",-4000)+Event("task_complete","done",-2500));
            File.WriteAllText(Path.Combine(folder,"rollout-fake.jsonl"),json.Serialize(new{type="response_item",payload=new{type="message",text=Event("task_started","fake")}})+"\n");
            File.WriteAllText(Path.Combine(folder,"other.jsonl"),Event("task_started","unrelated"));
            Counts(feed,2,1,now-3600001);
            File.AppendAllText(b,Event("exec_approval_response","B")+Event("turn_aborted","bad")+Event("task_complete","B").TrimEnd());
            Counts(feed,2,0,now-3600001);
            File.AppendAllText(b,"\n");
            Counts(feed,1,0,now-3600001,"completed");
            now+=16000;
            Counts(feed,1,0,now-3600001-16000);
            File.WriteAllText(a,Event("task_started","new",-1000));
            Counts(feed,1,0,now-1000);
            File.AppendAllText(a,Event("function_call","new",0,null,"response_item","exec_command")
                +Event("custom_tool_call","new",0,null,"response_item","apply_patch")
                +Event("exec_command_end","new"));
            Counts(feed,1,0,now-1000);
            File.AppendAllText(a,Event("function_call","new",0,null,"response_item","request_user_input_async"));
            Counts(feed,1,1,now-1000);
            File.AppendAllText(a,Event("user_message","new"));
            Counts(feed,1,0,now-1000);
            File.AppendAllText(a,Event("task_failed","new"));
            Counts(feed,0,0,0,"failed");
            feed.Configure(false);
            Check(feed.Snapshot=="null"&&feed.TraySummary==null,"reset immediately");
            File.WriteAllText(a,Event("task_started","restored"));
            feed.Poll(CancellationToken.None);
            Check(feed.Snapshot=="null","disabled does not collect");
            now+=10;
            feed.Configure(true);
            Counts(feed,1,0,now-10);
            using(var hold=File.Open(a,FileMode.Open,FileAccess.ReadWrite,FileShare.None)){
                hold.Position=hold.Length;hold.WriteByte(32);hold.Flush();
                feed.Poll(CancellationToken.None);
                Check(feed.Snapshot=="null","busy input is not success or idle");
            }
            Counts(feed,1,0,now-10);
            File.AppendAllText(a,Event("turn_aborted","restored"));
            Counts(feed,0,0,0,"aborted");
            now+=3660000;
            feed.Poll(CancellationToken.None);
            Check(feed.Snapshot=="null","expired observations");
        }
    }
    static string Meta(string id,string cwd=@"C:\private-project\not-sent"){
        return json.Serialize(new{type="session_meta",payload=new{
            id=id,source="desktop",cwd=cwd,title="private-title"
        }})+"\n";
    }
    static string WithCall(string name,string turn,string call,string kind="event_msg",string tool=null)
    {
        return Event(name,turn,0,null,kind,tool).Replace("\"name\":","\"call_id\":\""+call+"\",\"name\":");
    }
    static void TrayFeed(string root)
    {
        now=TaskActivity.Now;
        string dir=Directory.CreateDirectory(Path.Combine(root,"simulation")).FullName;
        const string first="12345678-1234-4678-a000-0000abcdef12",second="ba987654-1234-4678-a000-0000abcdef34";
        string file=Path.Combine(dir,"rollout-2026-01-01T00-00-00-"+first+".jsonl");
        string other=Path.Combine(dir,"rollout-"+second+".jsonl");
        string noise="{\"type\":\"response_item\",\"payload\":{\"type\":\"message\",\"content\":\""+new string('z',160*1024)+"\"}}\n";
        File.WriteAllText(file,Meta(first.ToUpperInvariant())+noise+Event("task_started","A",-5000)+noise);
        File.WriteAllText(other,Meta(second)+Event("task_started","B",-8000)+WithCall("exec_approval_request","B","E"));
        File.WriteAllText(Path.Combine(dir,"rollout-history.jsonl"),Meta(second)+Event("task_started","earlier",-8000)+Event("task_complete","earlier",-4000));
        using(var feed=new TaskActivity(dir,()=>now)){
            Check(feed.Entries==null,"default off");
            feed.Configure(true);
            Counts(feed,2,1,now-8000);
            var list=feed.Entries;
            Check(list.Length==2&&list[0].State=="waiting"&&list[1].State=="running","active and waiting, no old completions");
            Check(list[1].SessionId==first&&list[0].SessionId==second,"session id normalized from metadata and retained after large payload");
            Check(list[1].Title=="会话 · ABCDEF12"&&list[0].Title=="会话 · ABCDEF34","no cwd or session text in title");
            Check(list[1].Project=="not-sent"&&list[0].Project=="not-sent","manual list gets project leaf only");
            Check(list[1].StartedAt==now-5000&&list[0].UpdatedAt==now&&list[1].FinishedAt==0,"accurate times");
            Check(!feed.Snapshot.Contains(first)&&!feed.Snapshot.Contains(second)&&!feed.Snapshot.Contains("private"),"tray details never serialized to renderer");
            now+=150;
            File.AppendAllText(other,WithCall("exec_command_begin","B","unrelated")+Event("token_count","B"));
            Counts(feed,2,1,now-8150);
            Check(list==feed.Entries&&list[0].UpdatedAt==now-150,"unrelated progress cannot clear or repeat the wait");
            File.AppendAllText(other,WithCall("apply_patch_approval_request","B","P")+WithCall("exec_approval_response","B","E"));
            Counts(feed,2,1,now-8150);
            File.AppendAllText(other,WithCall("apply_patch_approval_response","B","P"));
            Counts(feed,2,0,now-8150);
            Check(list[0].State=="waiting"&&feed.Entries[0].Key==list[0].Key&&feed.Entries[0].State=="running","stable key, immutable published item");
            now+=100;
            File.AppendAllText(file,WithCall("function_call","A","one","response_item","request_user_input"));
            Counts(feed,2,1,now-8250);
            File.AppendAllText(file,WithCall("function_call_output","A","one","response_item"));
            Counts(feed,2,0,now-8250);
            File.AppendAllText(file,WithCall("function_call","A","two","response_item","request_user_input_async")
                +WithCall("function_call_output","A","two","response_item")+Event("exec_command_begin","A"));
            Counts(feed,2,1,now-8250);
            File.AppendAllText(file,Event("request_user_input_response","A"));
            Counts(feed,2,0,now-8250);
            string message=Event("message","A",0,null,"response_item");
            string user=message.Replace("\"name\":null","\"role\":\"user\"");
            File.AppendAllText(file,WithCall("function_call","A","three","response_item","request_user_input_async")
                +WithCall("function_call_output","A","three","response_item")+user.Replace("\"user\"","\"developer\""));
            Counts(feed,2,1,now-8250);
            File.AppendAllText(file,user);
            Counts(feed,2,0,now-8250);
            File.AppendAllText(file,WithCall("exec_approval_request","A","cmd")+user);
            Counts(feed,2,1,now-8250);
            File.AppendAllText(file,WithCall("exec_approval_response","A","cmd"));
            Counts(feed,2,0,now-8250);
            now+=500;
            File.AppendAllText(file,Event("task_complete","A")+Event("task_started","A2"));
            File.AppendAllText(other,Event("task_failed","B"));
            feed.Poll(CancellationToken.None);
            Check(feed.Entries.Length==3&&feed.Entries[0].State=="running"&&feed.Entries[0].Key!=list[1].Key,"back-to-back turns");
            Check(feed.Entries.Any(e=>e.Key==list[1].Key&&e.State=="completed"&&e.FinishedAt==now),"previous completion preserved");
            Check(feed.Entries.Any(e=>e.State=="failed"&&e.SessionId==second),"explicit failure");
            File.AppendAllText(file,Event("turn_aborted","A2"));
            feed.Poll(CancellationToken.None);
            Check(feed.Entries.Any(e=>e.State=="aborted"&&e.SessionId==first),"explicit abort");
            now+=300001;
            feed.Poll(CancellationToken.None);
            Check(feed.Entries.Length==0,"bounded recent tray entries");
            feed.Configure(false);
            Check(feed.Entries==null,"disable immediately clears native entries");
        }
    }
    static void LabelsAndTail(string root)
    {
        now=TaskActivity.Now;
        string dir=Directory.CreateDirectory(Path.Combine(root,"labels")).FullName;
        string[] paths={
            @"C:\Users\Someone\编程\龙娘外观中心\",@"D:\", @"C:\Users\Someone",@"/home/other",
            @"\\server\share\secret",@"C:\Top\bad"+'\u202e'+"label", @"D:\Top\..", @"D:\Top\very-long-project-name-0123456789",
            @"\\?\C:\Projects\Archive", @"/home/some/project", @"D:\Top\bad"+'\n'+"label"
        };
        for(int i=0;i<paths.Length;i++){
            string id=Guid.NewGuid().ToString("D");
            File.WriteAllText(Path.Combine(dir,"rollout-"+id+".jsonl"),Meta(id,paths[i])+Event("task_started","label"+i));
        }
        string completed=Path.Combine(dir,"rollout-late.jsonl");
        File.WriteAllText(completed,Meta(Guid.NewGuid().ToString("D"))+Event("task_started","late",-10000)
            +"{\"type\":\"response_item\",\"payload\":{\"type\":\"message\",\"content\":\""+new string('w',160*1024)+"\"}}\n"+Event("task_complete","late"));
        using(var feed=new TaskActivity(dir,()=>now)){
            feed.Configure(true);Counts(feed,paths.Length,0,now,"completed");
            Check(feed.Entries.Count(e=>e.State=="completed"&&e.StartedAt==now-10000)==1,"cold completion beyond first 128 KiB tail");
            var labels=feed.Entries.Where(e=>e.State=="running"&&e.Project!=null).Select(e=>e.Project).ToArray();
            Check(labels.Length==4&&labels.Contains("龙娘外观中心")&&labels.Contains("Archive")&&labels.Contains("project")
                &&labels.Any(s=>s.Length==24&&s.EndsWith("…")),"bound labels and reject private roots/unsafe leaves");
            Check(!feed.TraySummary.Contains("龙娘")&&!feed.Snapshot.Contains("龙娘"),"workspace labels are not shared");
            Check(feed.Entries.All(e=>!e.Title.Contains("龙娘")&&!e.Title.Contains("private")),"label not in title");
        }
    }
    static void UntrustedIds(string root)
    {
        now=TaskActivity.Now;
        string dir=Directory.CreateDirectory(Path.Combine(root,"untrusted")).FullName;
        const string id="f1234567-1111-4ddd-a000-000000000000";
        File.WriteAllText(Path.Combine(dir,"rollout-"+id+".jsonl"),Meta("f1234567-1111-4ddd-a000-000000000001")+Event("task_started","mismatch"));
        File.WriteAllText(Path.Combine(dir,"rollout-empty.jsonl"),Meta(Guid.Empty.ToString())+Event("task_started","zero"));
        File.WriteAllText(Path.Combine(dir,"rollout-attempt.jsonl"),Meta(id+"?unsafe=1")+Event("task_started","unsafe"));
        File.WriteAllText(Path.Combine(dir,"rollout-filename-"+id+".jsonl"),Event("task_started",id));
        File.WriteAllText(Path.Combine(dir,"rollout-spoof.jsonl"),json.Serialize(new{type="session_meta",payload=new{message=new{id=id}}})+"\n"+Event("task_started","spoof")+Meta(id));
        using(var feed=new TaskActivity(dir,()=>now)){
            feed.Configure(true);Counts(feed,5,0,now);
            Check(feed.Entries.All(e=>e.SessionId==null&&e.Title.StartsWith("任务 · ")),"never navigate by unverified session ids");
            Check(feed.Entries.Select(e=>e.Key).Distinct().Count()==5,"parallel tasks keep separate keys");
            using(var token=new CancellationTokenSource()){
                token.Cancel();
                bool cancelled=false;
                try{feed.Poll(token.Token);}catch(OperationCanceledException){cancelled=true;}
                Check(cancelled,"cancellation");
            }
        }
    }
    static void Bridge(string root)
    {
        const string id="12345678-1234-4678-a000-0000abcdef12";
        foreach(bool enabled in new[]{true,false}){
            var layout=new Row{{"ChatWidth",1390},{"TaskSession",id.ToUpperInvariant()},{"TaskWaiting",true},{"TaskFocused",true}};
            var view=WallpaperSession.ExtractTask(layout,enabled);
            Check(layout.Count==1&&layout.ContainsKey("ChatWidth"),"strip all task fields from diagnostics even if disabled");
            Check(enabled ? view!=null&&view.Id==id&&view.Waiting&&view.Focused : view==null,"live GUID match requires opt-in");
        }
        foreach(var value in new[]{id+"/redirect",Guid.Empty.ToString("D"),null}){
            var layout=new Row{{"TaskSession",value},{"TaskWaiting",true},{"TaskFocused",true}};
            Check(WallpaperSession.ExtractTask(layout,true)==null&&layout.Count==0,"reject invalid task link and erase raw data");
        }
        var malformed=new Row{{"TaskSession",id},{"TaskWaiting","true"},{"TaskFocused","true"}};
        Check(WallpaperSession.ExtractTask(malformed,true)==null&&malformed.Count==0,"reject untyped waits");
        var unfocused=new Row{{"TaskSession",id},{"TaskWaiting",false},{"TaskFocused","true"}};
        var cleared=WallpaperSession.ExtractTask(unfocused,true);
        Check(cleared!=null&&!cleared.Waiting&&!cleared.Focused&&unfocused.Count==0,"clear wait, no inferred focus");
        var options=new ChatWallpaper.Options{Enabled=false,SidebarMode="off",TaskOverview=true,TaskToolOnly=true,Companion="animated"};
        using(var session=new WallpaperSession("",root)){
            Check(!options.NeedsSession,"legacy task-only preference never launches a wallpaper connection");
            Check(session.Prepare(options,1).Payload.Contains("\"taskOverview\":false"),"no passive task signal without a wallpaper");
            options.SidebarMode="orbit";
            string config=session.Prepare(options,2).Payload;
            Check(config.Contains("\"taskOverview\":true")&&!config.Contains("\"companion\"")&&!config.Contains("\"taskOnly\""),"read-only hint on existing connection, no chat widget");
            session.TaskViews=new[]{cleared};
            options.TaskOverview=false;session.Update(options);
            Check(session.TaskViews.Length==0&&session.Prepare(options,3).Payload.Contains("\"taskOverview\":false"),"revoking consent clears native view cache");
        }
    }
    static void Main(){
        string root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"activity-"+Guid.NewGuid().ToString("N"));
        try{
            Scanner(root);TrayFeed(root);UntrustedIds(root);LabelsAndTail(root);Bridge(root);
            Console.WriteLine("PASS "+checks+" local tray feed checks, synthetic task states, safe session links, privacy, cancellation");
        }finally{
            if(Directory.Exists(root))Directory.Delete(root,true);
        }
    }
}
