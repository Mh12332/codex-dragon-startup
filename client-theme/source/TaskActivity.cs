using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

// Optional, local-only task feed. Entries stay in the native tray process.
// The legacy Snapshot contains only aggregate counts, times and outcome.
internal sealed class TaskActivity : IDisposable
{
    const int PollMs=1250, StaleMs=3600000, RecentMs=15000, HistoryMs=300000, HeaderBytes=4096;
    const long Epoch=621355968000000000L;
    internal static long Now {get{return (DateTime.UtcNow.Ticks-Epoch)/TimeSpan.TicksPerMillisecond;}}
    readonly string testRoot;
    readonly bool useProfile;
    string root;
    readonly Func<long> now;
    readonly Stopwatch clock=Stopwatch.StartNew();
    readonly Dictionary<string,Cursor> files=new Dictionary<string,Cursor>(StringComparer.OrdinalIgnoreCase);
    readonly HashSet<string> dirty=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    readonly JavaScriptSerializer json=new JavaScriptSerializer();
    FileSystemWatcher watcher;
    bool enabled,overflow;
    long nextPoll,collectAt,started;
    byte[] chunk,header;
    internal string Snapshot {get;private set;}
    internal string TraySummary { get { return Snapshot=="null"?null:traySummary; } }
    string traySummary;

    // Null means unavailable/incomplete, not zero tasks. Each published array
    // is immutable to the scanner and can be handed to the tray's UI thread.
    internal Entry[] Entries {get;private set;}
    internal sealed class Entry
    {
        internal readonly string Key,SessionId,Title,State,Project;
        internal readonly long StartedAt,UpdatedAt,FinishedAt;
        internal Entry(string key,string sessionId,string state,long startedAt,long updatedAt,long finishedAt,string project=null)
        {
            Key=key;SessionId=SessionGuid(sessionId);State=state;
            Project=SafeLabel(project);
            StartedAt=startedAt;UpdatedAt=updatedAt;FinishedAt=finishedAt;
            Title=SessionId==null
                ?"任务 · "+new DateTime(Epoch+startedAt*TimeSpan.TicksPerMillisecond,DateTimeKind.Utc).ToLocalTime().ToString("HH:mm:ss",CultureInfo.InvariantCulture)
                :"会话 · "+SessionId.Substring(28).ToUpperInvariant();
        }
    }
    static string SessionGuid(string value)
    {
        Guid id;
        return value!=null && value.Length==36 && Guid.TryParseExact(value,"D",out id) && id!=Guid.Empty
            ? id.ToString("D") : null;
    }
    static string SafeLabel(string value)
    {
        if(String.IsNullOrWhiteSpace(value) || value.IndexOfAny(Path.GetInvalidFileNameChars())>=0)return null;
        value=value.Trim();
        if(value=="."||value==".."||value.EndsWith(".",StringComparison.Ordinal))return null;
        for(int i=0;i<value.Length;i++){
            var category=CharUnicodeInfo.GetUnicodeCategory(value,i);
            if(category==UnicodeCategory.Control||category==UnicodeCategory.Format||category==UnicodeCategory.Surrogate||
                category==UnicodeCategory.LineSeparator||category==UnicodeCategory.ParagraphSeparator)return null;
            if(Char.IsHighSurrogate(value[i]))i++;
        }
        if(value.Length<=24)return value;
        return value.Substring(0,Char.IsHighSurrogate(value[22])?22:23)+"…";
    }
    // Only a directory leaf is retained for the user-opened task list. Never
    // open the directory, resolve links, or send the label to a notification.
    static string ProjectLeaf(string cwd)
    {
        if(String.IsNullOrEmpty(cwd))return null;
        string path=cwd.Replace('\\','/').TrimEnd('/');
        if(path.StartsWith("//?/",StringComparison.Ordinal))path=path.Substring(4);
        if(path.StartsWith("//",StringComparison.Ordinal))return null;
        if(path.Length>2&&path[1]==':'&&path[2]=='/'&&Char.IsLetter(path[0]))path=path.Substring(2);
        if(!path.StartsWith("/",StringComparison.Ordinal)||path.StartsWith("//",StringComparison.Ordinal))return null;
        int split=path.LastIndexOf('/');
        string parent=path.Substring(0,split);
        if(parent.Equals("/Users",StringComparison.OrdinalIgnoreCase)||parent.Equals("/home",StringComparison.OrdinalIgnoreCase)
            ||parent.Equals("/Documents and Settings",StringComparison.OrdinalIgnoreCase)||path=="/root")return null;
        string name=path.Substring(split+1);
        if(name.Equals(Environment.GetEnvironmentVariable("USERNAME"),StringComparison.OrdinalIgnoreCase))return null;
        foreach(string variable in new[]{"HOME","USERPROFILE"}){
            string home=Environment.GetEnvironmentVariable(variable);
            if(!String.IsNullOrEmpty(home)&&cwd.Replace('\\','/').TrimEnd('/').Equals(home.Replace('\\','/').TrimEnd('/'),StringComparison.OrdinalIgnoreCase))return null;
        }
        return SafeLabel(name);
    }

    internal TaskActivity(string folder,Func<long> utc=null,bool useProfile=false)
    {
        Snapshot="null";now=utc??(()=>Now);
        testRoot=folder;this.useProfile=useProfile;
    }
    // Even environment/volume lookup is deferred until explicit opt-in.
    string ResolveRoot()
    {
        try{
            var folder=testRoot;
            if(useProfile){
                var home=Environment.GetEnvironmentVariable("CODEX_HOME");
                if(String.IsNullOrWhiteSpace(home))home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".codex");
                folder=Path.Combine(home,"sessions");
            }
            if(String.IsNullOrEmpty(folder)||!Path.IsPathRooted(folder)||folder.StartsWith(@"\\",StringComparison.Ordinal))return null;
            var full=Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar);
            // Only a local directory is eligible. Don't query mounted network shares.
            if(new DriveInfo(Path.GetPathRoot(full)).DriveType==DriveType.Fixed)return full;
        }catch(Exception){ }
        return null;
    }

    internal void Configure(bool on)
    {
        if(enabled==on)return;
        if(on && (root=ResolveRoot())==null)return;
        enabled=on;
        if(on){started=now();nextPoll=clock.ElapsedMilliseconds+100;return;}
        StopWatcher();
        root=null;
        files.Clear();
        lock(dirty){dirty.Clear();overflow=false;}
        chunk=header=null;collectAt=0;
        Snapshot="null";Entries=null;traySummary=null;
    }
    public void Dispose(){ Configure(false); }

    // Timer slices are local to the existing wait. The renderer only wakes
    // early when the aggregate changes, never on each new packet or second.
    internal void WaitForChange(AutoResetEvent changed,int delay,CancellationToken token)
    {
        if(!enabled){changed.WaitOne(delay);return;}
        long end=clock.ElapsedMilliseconds+delay;
        while(!token.IsCancellationRequested){
            long t=clock.ElapsedMilliseconds;
            if(t>=nextPoll){
                string before=Snapshot;
                var previous=Entries;
                Poll(token);
                nextPoll=clock.ElapsedMilliseconds+PollMs;
                if(Snapshot!=before||Entries!=previous)return;
            }
            int remaining=(int)(Math.Min(nextPoll,end)-clock.ElapsedMilliseconds);
            if(remaining<=0||changed.WaitOne(remaining))return;
        }
    }

    static bool Safe(DirectoryInfo directory)
    {
        for(var d=directory;d!=null;d=d.Parent)
            if(!d.Exists || (d.Attributes & FileAttributes.ReparsePoint)!=0)return false;
        return true;
    }
    static bool DatePart(string name,int depth){
        return name.Length==(depth==0?4:2) && name.All(c=>c>='0'&&c<='9');
    }
    bool Valid(string file)
    {
        if(!file.StartsWith(root+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))return false;
        string[] parts=file.Substring(root.Length+1).Split(Path.DirectorySeparatorChar);
        if(parts.Length>4)return false;
        for(int i=0;i<parts.Length-1;i++)if(!DatePart(parts[i],i))return false;
        return parts.Last().StartsWith("rollout-",StringComparison.OrdinalIgnoreCase)&&parts.Last().EndsWith(".jsonl",StringComparison.OrdinalIgnoreCase);
    }
    void Queue(object sender,FileSystemEventArgs e)
    {
        lock(dirty){
            if(sender!=watcher)return;
            if(dirty.Count<512)dirty.Add(e.FullPath);else overflow=true;
        }
    }
    void StopWatcher(){
        var old=watcher;watcher=null;
        if(old!=null)old.Dispose();
    }
    void Listen()
    {
        if(watcher!=null)return;
        try{
            watcher=new FileSystemWatcher(root,"rollout-*.jsonl"){
                IncludeSubdirectories=true,NotifyFilter=NotifyFilters.FileName|NotifyFilters.LastWrite|NotifyFilters.Size
            };
            watcher.Changed+=Queue;watcher.Created+=Queue;watcher.Deleted+=Queue;
            watcher.Renamed+=(s,e)=>{Queue(s,e);Queue(s,new FileSystemEventArgs(WatcherChangeTypes.Deleted,root,e.OldName));};
            watcher.Error+=(s,e)=>{lock(dirty){if(s==watcher)overflow=true;}};
            watcher.EnableRaisingEvents=true;
        }catch(Exception){StopWatcher();}
    }
    static void Collect(DirectoryInfo dir,int depth,long threshold,HashSet<string> selected,CancellationToken token)
    {
        foreach(var f in dir.EnumerateFiles("rollout-*.jsonl")){
            token.ThrowIfCancellationRequested();
            if((f.Attributes & FileAttributes.ReparsePoint)==0&&f.LastWriteTimeUtc.Ticks>=threshold)selected.Add(f.FullName);
        }
        if(depth>=3)return;
        foreach(var sub in dir.EnumerateDirectories())
            if(DatePart(sub.Name,depth)&&(sub.Attributes & FileAttributes.ReparsePoint)==0)
                Collect(sub,depth+1,threshold,selected,token);
    }
    internal void Poll(CancellationToken token)
    {
        if(!enabled)return;
        long time=now();
        try{
            var dir=new DirectoryInfo(root);
            if(!Safe(dir)){StopWatcher();files.Clear();Snapshot="null";Entries=null;collectAt=0;return;}
            HashSet<string> selected;
            lock(dirty){
                selected=new HashSet<string>(dirty,StringComparer.OrdinalIgnoreCase);dirty.Clear();
                if(overflow){collectAt=0;overflow=false;}
            }
            if(time>=collectAt){
                Listen();
                Collect(dir,0,Epoch+(time-StaleMs)*TimeSpan.TicksPerMillisecond,selected,token);
                selected.UnionWith(files.Keys);
                collectAt=time+(watcher==null?5000:90000);
            }
            // An open, buffered writer may delay change notifications.
            foreach(var f in files)if(f.Value.Active)selected.Add(f.Key);
            bool partial=false;
            long deadline=clock.ElapsedMilliseconds+100;
            foreach(string path in selected){
                token.ThrowIfCancellationRequested();
                try{
                    // Yield between files so a large backlog cannot starve a
                    // new settings revision or repeatedly remount the page.
                    if(selected.Count>16&&clock.ElapsedMilliseconds>=deadline){
                        lock(dirty)dirty.Add(path);
                        partial=true;
                        continue;
                    }
                    if(!Valid(path))continue;
                    var f=new FileInfo(path);
                    if(!Safe(f.Directory)||!f.Exists||(f.Attributes&FileAttributes.ReparsePoint)!=0 ||
                        (f.LastWriteTimeUtc.Ticks-Epoch)/TimeSpan.TicksPerMillisecond<time-StaleMs){
                        files.Remove(path);continue;
                    }
                    Read(f,time,token);
                }catch(IOException){partial=true;Retry(path);}
                 catch(UnauthorizedAccessException){partial=true;Retry(path);}
            }
            // Do not announce zero or a completion on an incomplete observation.
            if(partial){Entries=null;Snapshot="null";}
            else Snapshot=Aggregate(time);
        }
        catch(OperationCanceledException){throw;}
        catch(Exception){Snapshot="null";Entries=null;collectAt=0;}
        finally{
            if(header!=null)Array.Clear(header,0,header.Length);
            if(chunk!=null)Array.Clear(chunk,0,chunk.Length);
        }
    }
    void Retry(string path){files.Remove(path);lock(dirty)dirty.Add(path);}

    sealed class Cursor
    {
        internal long Length=-1,Offset,Modified,Created,Start,Seen,End,Changed;
        internal string Id,Outcome,Key,SessionId,Project;
        internal bool Child,Boundary,MissingStart;
        internal readonly List<Entry> Recent=new List<Entry>();
        readonly string fileId;
        readonly long enabledAt;
        readonly Dictionary<string,string> pending=new Dictionary<string,string>();
        bool headerSeen;
        Entry current;
        internal Cursor(FileInfo file,long created,long enabledAt)
        {
            Created=created;this.enabledAt=enabledAt;
            string stem=Path.GetFileNameWithoutExtension(file.Name);
            if(stem.Length>=37 && stem[stem.Length-37]=='-')fileId=SessionGuid(stem.Substring(stem.Length-36));
        }
        internal bool Waiting {get{return pending.Count>0;}}
        internal bool Active {get{return !Child&&Start>0&&End==0;}}
        internal Entry Current {
            get{
                if(current==null)current=new Entry(Key,SessionId,Outcome??(Waiting?"waiting":"running"),Start,Changed,End,Project);
                return current;
            }
        }
        void Ask(string reason,string call)
        {
            pending[reason+"|"+call]=reason;
        }
        void Answer(string reason,string call)
        {
            if(pending.Count==0)return;
            if(call!=null){pending.Remove(reason+"|"+call);pending.Remove(reason+"|");return;}
            foreach(var key in pending.Where(p=>p.Value==reason).Select(p=>p.Key).ToArray())pending.Remove(key);
        }
        internal void Record(Metadata m,long time)
        {
            if(m.Kind=="session_meta"){
                Child|=m.Subagent;
                // Only session metadata can supply a deep link. Never promote
                // a tool id, a turn id or a filename on its own to a session.
                if(!headerSeen && Start==0){
                    headerSeen=true;
                    string id=SessionGuid(m.Session);
                    if(fileId==null||id==fileId)SessionId=id;
                    Project=m.Project;
                }
                return;
            }
            if(Child || m.Time<=0 || m.Time>time+5000 || m.Time<Seen)return;
            if(m.Kind=="event_msg" && (m.Event=="task_complete"||m.Event=="task_failed"||m.Event=="turn_aborted")){
                Boundary=true;
                if(Start==0&&m.Time>=enabledAt&&time-m.Time<HistoryMs)MissingStart=true;
            }
            if(m.Kind=="event_msg"&&m.Event=="task_started"){
                if(m.Root!=null && m.Root!=m.Turn)return;
                if(m.Turn!=null && m.Turn==Id)return;
                if(End>=enabledAt&&End>0&&time-End<HistoryMs)Recent.Add(Current);
                Id=m.Turn;Start=Seen=Changed=m.Time;End=0;Outcome=null;current=null;pending.Clear();Boundary=true;
                Key=Id!=null?"turn:"+Id:"local:"+(SessionId??Guid.NewGuid().ToString("N"))+":"+Start;
                return;
            }
            if(!Active || (m.Turn!=null&&Id!=null&&m.Turn!=Id) || (m.Root!=null&&Id!=null&&m.Root!=Id))return;
            Seen=m.Time;
            bool before=Waiting;
            if(m.Kind=="response_item"){
                if(m.Event=="function_call" && (m.Name=="request_user_input"||m.Name=="request_user_input_async"))
                    Ask(m.Name,m.Call);
                // The async tool acknowledges submission immediately, unlike
                // synchronous user input. Its output is not the user's reply.
                if(m.Event=="function_call_output"&&m.Call!=null)pending.Remove("request_user_input|"+m.Call);
                // Desktop can deliver a reply as a user-role item without
                // a user_message event. Don't clear other approval requests.
                if(m.Event=="message"&&m.UserReply){
                    Answer("request_user_input",null);
                    Answer("request_user_input_async",null);
                }
            }else if(m.Kind=="event_msg")switch(m.Event){
                case "task_complete":case "task_failed":case "turn_aborted":
                    End=m.Time;Outcome=m.Event=="task_complete"?"completed":m.Event=="task_failed"?"failed":"aborted";
                    pending.Clear();break;
                case "request_user_input":case "exec_approval_request":case "apply_patch_approval_request":Ask(m.Event,m.Call);break;
                case "user_message":case "request_user_input_response":
                    Answer("request_user_input",m.Call);Answer("request_user_input_async",m.Call);break;
                case "exec_approval_response":case "exec_command_begin": Answer("exec_approval_request",m.Call);break;
                case "apply_patch_approval_response":case "patch_apply_begin":Answer("apply_patch_approval_request",m.Call);break;
            }
            if(Waiting!=before||End>0){Changed=m.Time;current=null;}
        }
    }

    void Read(FileInfo file,long time,CancellationToken token)
    {
        Cursor state;
        long modified=file.LastWriteTimeUtc.Ticks,creation=file.CreationTimeUtc.Ticks,size=file.Length;
        bool fresh=!files.TryGetValue(file.FullName,out state)||creation!=state.Created||size<state.Length||
            (size==state.Length&&modified!=state.Modified);
        if(!fresh&&size==state.Length)return;
        if(fresh)state=new Cursor(file,creation,started);
        if(chunk==null){chunk=new byte[65536];header=new byte[HeaderBytes];}
        using(var stream=new FileStream(file.FullName,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
            // Cap a cold or highly delayed catch-up. Unknown starts stay
            // unknown rather than being inferred from a tool or message.
            const int recent=128*1024;
            if((fresh&&size>recent)||size-state.Offset>16*1024*1024){
                int first=stream.Read(header,0,header.Length);
                var initial=Metadata.Parse(header,first);
                state=new Cursor(file,creation,started);
                if(initial.Kind=="session_meta")state.Record(initial,time);
                if(!state.Child){
                    // Most recently modified files have already finished.
                    // Look for a turn boundary in the tail before reading more.
                    state.Offset=size-recent;
                    ReadLines(stream,state,size,time,true,token);
                    if(!state.Boundary||state.MissingStart){
                        // A short task can finish between scans but have its
                        // start beyond the tail (e.g. a large attachment).
                        state=new Cursor(file,creation,started);
                        if(initial.Kind=="session_meta")state.Record(initial,time);
                        state.Offset=Math.Max(0,size-16*1024*1024);
                        ReadLines(stream,state,size,time,state.Offset>0,token);
                    }
                }
            }
            else if(!state.Child)ReadLines(stream,state,size,time,false,token);
        }
        state.Length=size;state.Modified=modified;
        files[file.FullName]=state;
    }

    void ReadLines(FileStream stream,Cursor state,long size,long time,bool skip,CancellationToken token)
    {
        stream.Position=state.Offset;
        int used=0;
        while(stream.Position<size){
            token.ThrowIfCancellationRequested();
            int count=stream.Read(chunk,0,(int)Math.Min(chunk.Length,size-stream.Position));
            if(count==0)throw new EndOfStreamException();
            for(int offset=0;offset<count;){
                int newline=Array.IndexOf(chunk,(byte)10,offset,count-offset);
                int limit=newline<0?count:newline;
                int copy=Math.Min(HeaderBytes-used,limit-offset);
                Buffer.BlockCopy(chunk,offset,header,used,copy);used+=copy;
                if(newline<0)break;
                if(!skip)state.Record(Metadata.Parse(header,used),time);
                skip=false;used=0;offset=newline+1;
                state.Offset=stream.Position-count+offset;
            }
        }
    }

    string Aggregate(long time)
    {
        // A copied or resumed turn may briefly appear twice. Keep only the
        // latest evidence for its id and prefer a terminal record on a tie.
        var latest=new Dictionary<string,Cursor>(StringComparer.Ordinal);
        var history=new Dictionary<string,Entry>(StringComparer.Ordinal);
        foreach(var c in files.Values){
            if(c.Child||c.Start==0||time-c.Seen>StaleMs)continue;
            c.Recent.RemoveAll(item=>time-item.FinishedAt>=HistoryMs);
            foreach(var item in c.Recent)history[item.Key]=item;
            Cursor prior;
            if(!latest.TryGetValue(c.Key,out prior) || c.End>prior.End ||
                (c.End==prior.End && (c.Seen>prior.Seen||c.Seen==prior.Seen&&c.SessionId!=null&&prior.SessionId==null)))
                latest[c.Key]=c;
        }
        // A completion immediately followed by a new turn must not disappear
        // between polls, nor leave an older copied cursor looking active.
        var turns=latest.Values.Where(c=>!history.ContainsKey(c.Key)).ToList();
        var entries=turns.Where(c=>c.Active || c.End>=started&&c.End>0&&time-c.End<HistoryMs)
            .Select(c=>c.Current).Concat(history.Values)
            .OrderBy(e=>e.State=="waiting"?0:e.State=="running"?1:2)
            .ThenByDescending(e=>e.UpdatedAt).ThenBy(e=>e.Key,StringComparer.Ordinal).ToArray();
        if(Entries==null||!entries.SequenceEqual(Entries))Entries=entries;
        if(turns.Count==0)return "null";
        var tasks=turns.Where(c=>c.Active).ToList();
        var recent=turns.Where(c=>c.End>=started&&c.End>0&&time-c.End<RecentMs).OrderByDescending(c=>c.End).FirstOrDefault();
        int waiting=tasks.Count(c=>c.Waiting);
        traySummary=tasks.Count!=0?"运行 "+(tasks.Count-waiting)+" · 待确认 "+waiting:
            recent==null?null:recent.Outcome=="completed"?"任务已完成":recent.Outcome=="aborted"?"任务已中止":"任务未成功";
        return json.Serialize(new{
            active=tasks.Count,waiting=waiting,
            startedAt=tasks.Count==0?0:tasks.Min(c=>c.Start),
            finishedAt=recent==null?0:recent.End,outcome=recent==null?null:recent.Outcome
        });
    }

    // Walk only the structural keys at the top and in payload. Quoted
    // content, nested messages, command arguments and outputs are skipped,
    // never deserialized. At most 4 KiB of each line is inspected.
    struct Metadata
    {
        internal string Kind,Event,Name,Turn,Root,Session,Call,Project;
        internal long Time;
        internal bool Subagent,UserReply;
        static bool White(byte b){return b==32||b==9||b==13;}
        static string Token(byte[] buf,int start,int end){
            if(end<=start||end-start>96)return null;
            for(int k=start;k<end;k++)if(buf[k]<32||buf[k]>126||buf[k]==92)return null;
            return Encoding.ASCII.GetString(buf,start,end-start);
        }
        internal static Metadata Parse(byte[] buf,int n)
        {
            var m=new Metadata();
            int level=0;bool payload=false,source=false;
            string key=null;
            for(int i=0;i<n;){
                byte b=buf[i++];
                if(White(b)||b==58)continue;
                if(b==123||b==91){
                    level++;
                    if(level==2)payload=key=="payload"&&b==123;
                    if(level==3)source=payload&&key=="source"&&b==123;
                    key=null;continue;
                }
                if(b==125||b==93){
                    if(--level<=0)break;
                    key=null;continue;
                }
                if(b!=34){key=null;continue;}
                int begin=i;
                while(i<n&&buf[i]!=34){if(buf[i]==92)i++;i++;}
                if(i>=n)break;
                int end=i++;while(i<n&&White(buf[i]))i++;
                if(i<n&&buf[i]==58){
                    key=level<=3?Token(buf,begin,end):null;
                    if(source&&level==3&&key=="subagent")m.Subagent=true;
                    continue;
                }
                if(level==1){
                    if(key=="type")m.Kind=Token(buf,begin,end);
                    if(key=="timestamp"){
                        DateTimeOffset dt;
                        if(DateTimeOffset.TryParse(Token(buf,begin,end),CultureInfo.InvariantCulture,
                            DateTimeStyles.AssumeUniversal|DateTimeStyles.AdjustToUniversal,out dt))
                            m.Time=(dt.UtcDateTime.Ticks-Epoch)/TimeSpan.TicksPerMillisecond;
                    }
                }else if(level==2&&payload){
                    if(key=="type")m.Event=Token(buf,begin,end);
                    if(key=="role")m.UserReply=Token(buf,begin,end)=="user";
                    if(key=="id")m.Session=Token(buf,begin,end);
                    if(key=="call_id")m.Call=Token(buf,begin,end);
                    if(key=="cwd"&&m.Kind=="session_meta"){
                        try{
                            // Decode this single JSON string, never a whole
                            // record. A malformed optional label is ignorable.
                            string quoted=new UTF8Encoding(false,true).GetString(buf,begin-1,end-begin+2);
                            m.Project=ProjectLeaf(new JavaScriptSerializer().Deserialize<string>(quoted));
                        }catch(ArgumentException){}catch(InvalidOperationException){}
                    }
                    if(key=="turn_id")m.Turn=Token(buf,begin,end);
                    if(key=="root_turn_id")m.Root=Token(buf,begin,end);
                    if(key=="name")m.Name=Token(buf,begin,end);
                    if(key=="source"&&Token(buf,begin,end)=="subagent")m.Subagent=true;
                }
                key=null;
            }
            return m;
        }
    }
}
