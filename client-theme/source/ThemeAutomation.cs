using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using Opt = ChatWallpaper.Options;

// This small, local document travels with chat-wallpaper.json through the
// existing lock, backup, compare and atomic replace. It is never a .dragon
// member carrying data. A history item never contains a second plan.
internal sealed class ThemeAutomation
{
    public sealed class Snapshot
    {
        public string When { get; set; }
        public string Name { get; set; }
        public Opt Look { get; set; }
    }

    public sealed class Binding
    {
        public string Root { get; set; }
        public string Key { get; set; }
    }

    public int Version { get; set; }
    public string Mode { get; set; }
    public int DayAt { get; set; }
    public int NightAt { get; set; }
    public string DayKey { get; set; }
    public string NightKey { get; set; }
    public bool OnlyFavorites { get; set; }
    public List<string> Stars { get; set; }
    public List<string> Recent { get; set; }
    public List<Snapshot> History { get; set; }
    public List<Binding> Projects { get; set; }
    public string Pinned { get; set; }
    internal const int MaxHistory=12, MaxStars=100, MaxProjects=48, MaxRecent=16;
    internal bool Broken;
    // A .dragon may be loaded on the tray worker while the editor is open.
    // Hold only its two filenames, never the decoded bytes or complete draft.
    // Cache maintenance takes this same gate with TryEnter on the UI thread.
    internal static readonly object MediaGate=new object();
    internal static volatile string[] ActiveMedia, PendingMedia;
    internal static string[] Media(Opt look){
        return look==null?null:new[]{look.Image,look.Sidebar.Image};
    }

    public ThemeAutomation()
    {
        Version=1;
        Mode="off";
        DayAt=7;
        NightAt=19;
        DayKey="coast";
        NightKey="radio";
        Stars=new List<string>();
        Recent=new List<string>();
        Projects=new List<Binding>();
        History=new List<Snapshot>();
    }

    static JavaScriptSerializer Serializer()
    {
        return new JavaScriptSerializer { MaxJsonLength=300000, RecursionLimit=14 };
    }
    internal string Pack()
    {
        if(Broken)throw new IOException("主题管家设置暂不可用，请先在主题管家重置。");
        return Serializer().Serialize(this);
    }
    internal static bool UserKey(string key)
    {
        Guid id;
        return key!=null && key.Length==33 && key[0]=='#' && Guid.TryParseExact(key.Substring(1),"N",out id);
    }
    internal static bool Valid(string key)
    {
        return UserKey(key) || DragonStudio.BuiltIn(key);
    }
    internal static string ProjectPath(string path)
    {
        // Local desktop roots only. Do not access the network, resolve links or
        // use a substring match against an unrelated project or window title.
        if(String.IsNullOrWhiteSpace(path)||path.Length>1024)return null;
        path=path.Trim().Replace('/','\\');
        if(path.StartsWith(@"\\?\",StringComparison.Ordinal))path=path.Substring(4);
        if(path.Length<3 || !((path[0]>='a' && path[0]<='z') || (path[0]>='A' && path[0]<='Z')) ||
            path[1]!=':' || path[2]!='\\' || path.IndexOf(':',2)>=0 || path.IndexOfAny(new[]{'*','?'})>=0)return null;
        try{
            string clean=Path.GetFullPath(path);
            return clean.Length>3 ? clean.TrimEnd('\\') : clean;
        }catch(Exception){return null;}
    }
    internal static bool SameRoot(string a,string b)
    {
        return !String.IsNullOrEmpty(a) && String.Equals(a,b,StringComparison.OrdinalIgnoreCase);
    }
    // The isolated workspace world exposes no privileged client APIs. Inspect
    // explicitly marked shell paths only, never titles, messages, prompts or
    // the contents of a conversation. This probe is off until a rule exists.
    internal const string ProjectProbe=@"(()=>{
        if(document.hidden)return false;
        const side=document.querySelector('.app-shell-left-panel');
        const focused=side?.querySelector('[aria-current=page],[aria-current=true],[data-selected=true]');
        const nodes=[
            document.querySelector('[data-app-shell-active-page]'),
            document.querySelector('[data-app-shell-workspace]'),
            document.querySelector('[data-app-shell-main-surface=default]'),
            document.querySelector('[data-app-shell-header] [data-workspace-picker]'),
            focused?.closest('[data-project-path],[data-project-root],[data-workspace-path],[data-workspace-root],[data-cwd]')
        ];
        for(const n of nodes)if(n)for(const key of ['projectPath','projectRoot','workspacePath','workspaceRoot','cwd']){
            const p=n.dataset[key];
            if(p&&p.length<=1024&&/^(?:[a-z]:[\\/]|\\\\\?\\[a-z]:\\)/i.test(p))return p;
        }
        return null;
    })()";
    internal string Match(string path)
    {
        string root=ProjectPath(path);
        var rule=Projects.Find(b=>SameRoot(b.Root,root));
        return rule==null?null:rule.Key;
    }
    internal static ThemeAutomation Unpack(string json)
    {
        if(String.IsNullOrEmpty(json))return new ThemeAutomation();
        try{
            var p=Serializer().Deserialize<ThemeAutomation>(json);
            if(p==null || p.Version!=1 || p.Stars==null || p.Recent==null || p.History==null || p.Projects==null)
                throw new InvalidDataException();
            if(p.DayAt<0||p.DayAt>23||p.NightAt<0||p.NightAt>23||p.DayAt==p.NightAt){p.DayAt=7;p.NightAt=19;}
            if(p.Mode!="daily" && p.Mode!="launch" && p.Mode!="clock")p.Mode="off";
            if(!Valid(p.DayKey))p.DayKey="coast";
            if(!Valid(p.NightKey))p.NightKey="radio";
            p.Stars=p.Stars.Where(Valid).Distinct().Take(MaxStars).ToList();
            p.Recent=p.Recent.Where(Valid).Distinct().Take(MaxRecent).ToList();
            var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            p.Projects=p.Projects.Where(b=>b!=null && Valid(b.Key) && (b.Root=ProjectPath(b.Root))!=null &&
                seen.Add(b.Root)).Take(MaxProjects).ToList();
            p.Pinned=ProjectPath(p.Pinned);
            if(!p.Projects.Any(b=>SameRoot(b.Root,p.Pinned)))p.Pinned=null;
            p.History=p.History.Where(h=>h!=null&&h.Look!=null&&h.Look.LocalPlan==null&&h.Look.Sidebar!=null &&
                h.When!=null && h.When.Length<=32 && h.Name!=null && h.Name.Length<=64).Take(MaxHistory).ToList();
            foreach(var h in p.History)ThemeFile.Normalize(h.Look);
            return p;
        }catch(Exception){return new ThemeAutomation { Broken=true };}
    }
    internal static void Keep(ISet<string> keep,string json)
    {
        var active=ActiveMedia;
        var pending=PendingMedia;
        if(active!=null)keep.UnionWith(active);
        if(pending!=null)keep.UnionWith(pending);
        if(String.IsNullOrEmpty(json))return;
        var p=Unpack(json);
        if(p.Broken)throw new IOException("无法确认主题管家的历史记录，暂不清理缓存。");
        foreach(var h in p.History){keep.Add(h.Look.Image);keep.Add(h.Look.Sidebar.Image);}
    }
    internal static void Visit(List<string> recent,string key)
    {
        if(!Valid(key))return;
        recent.Remove(key);recent.Insert(0,key);
        if(recent.Count>MaxRecent)recent.RemoveAt(MaxRecent);
    }
    internal void Push(Opt previous,string name,DateTime when)
    {
        var snapshot=previous.Copy();
        snapshot.LocalPlan=null;snapshot.LocalProfiles=null;
        snapshot.DisableAdaptiveMotion=false;snapshot.FollowSidebar=false;
        if(History.Count!=0 && snapshot.SameAs(History[0].Look) && snapshot.LibraryId==History[0].Look.LibraryId)return;
        History.Insert(0,new Snapshot{Look=snapshot,Name=name,When=when.ToString("yyyy-MM-dd HH:mm",System.Globalization.CultureInfo.InvariantCulture)});
        if(History.Count>MaxHistory)History.RemoveAt(MaxHistory);
    }
    // Never delete a snapshot or rewrite a manual appearance when its source
    // leaves the shelf. Only the schedule and the lists of live IDs change.
    internal bool References(string key,bool includeRecent=true)
    {
        return !Broken && UserKey(key) && (Stars.Contains(key)||(includeRecent&&Recent.Contains(key))||
            DayKey==key||NightKey==key||Projects.Any(p=>p.Key==key));
    }
    internal bool Retire(string key,string replacement=null)
    {
        if(!References(key))return false;
        if(replacement!=null && (!Valid(replacement)||replacement==key))
            throw new IOException("请另选一套可用的主题。");
        if(DayKey==key)DayKey=replacement??"coast";
        if(NightKey==key)NightKey=replacement??"radio";
        int index=Stars.IndexOf(key);
        if(index>=0){
            Stars.RemoveAt(index);
            if(replacement!=null&&!Stars.Contains(replacement))Stars.Insert(index,replacement);
        }
        Recent.Remove(key);
        if(replacement==null){
            Projects.RemoveAll(p=>p.Key==key);
            if(Pinned!=null&&!Projects.Any(p=>SameRoot(p.Root,Pinned)))Pinned=null;
        }else foreach(var project in Projects)if(project.Key==key)project.Key=replacement;
        return true;
    }
    internal string[] Missing(ThemeLibrary.Entry[] available,bool includeRecent=true)
    {
        if(Broken||available==null)return new string[0];
        var live=new HashSet<string>(available.Select(item=>"#"+item.Id));
        return Projects.Select(p=>p.Key).Concat(new[]{DayKey,NightKey}).Concat(Stars).Concat(includeRecent?Recent:Enumerable.Empty<string>())
            .Where(k=>UserKey(k)&&!live.Contains(k)).Distinct().ToArray();
    }
    internal int RepairMissing(ThemeLibrary.Entry[] available)
    {
        var missing=Missing(available);
        foreach(var key in missing)Retire(key);
        return missing.Length;
    }
    // Session rules are an in-memory copy. Skip deleted projects without
    // touching the saved plan or suppressing retries for inaccessible files.
    internal void CheckProjects(ThemeLibrary library)
    {
        if(Projects.Any(p=>UserKey(p.Key))){
            try {
                if(Missing(library.List(),false).Length!=0)RepairMissing(library.StableList());
            }
            catch(IOException){}
            catch(UnauthorizedAccessException){}
        }
    }
    internal sealed class RemovedTheme : IOException
    {
        internal readonly ThemeLibrary.Entry[] Available;
        internal RemovedTheme(ThemeLibrary.Entry[] available):base("对应主题已从主题库移除。"){Available=available;}
    }
    internal void Bind(string root,string key)
    {
        string path=ProjectPath(root);
        if(path==null||!Valid(key))throw new IOException("请选择本机项目文件夹和有效主题。");
        Binding b=Projects.Find(x=>SameRoot(x.Root,path));
        if(b!=null)b.Key=key;
        else{
            if(Projects.Count>=MaxProjects)throw new IOException("已绑定 48 个项目，请先移除一个。");
            Projects.Add(new Binding{Root=path,Key=key});
        }
    }
    internal bool InDay(int hour)
    {
        return DayAt<NightAt ? hour>=DayAt && hour<NightAt : hour>=DayAt || hour<NightAt;
    }
    internal string Resolve(DateTime now,int launch,string active)
    {
        if(Projects.Count!=0){
            var rule=Projects.Find(b=>SameRoot(b.Root,Pinned??active));
            if(rule!=null)return rule.Key;
        }
        if(Mode=="clock")return InDay(now.Hour)?DayKey:NightKey;
        if(Mode!="daily" && Mode!="launch")return null;
        IList<string> pool=OnlyFavorites ? (IList<string>)Stars : DragonStudio.AutomaticKeys;
        if(pool.Count==0)return null;
        int index=Mode=="daily" ? (int)(now.Date.Ticks/TimeSpan.TicksPerDay) : launch & Int32.MaxValue;
        return pool[index%pool.Count];
    }

    // Runtime overlays change only the visible theme. In particular a preset
    // from the local library cannot enable sound, change startup policy or
    // overwrite the user's performance/motion preferences.
    internal static Opt Overlay(Opt manual,string key,ThemeLibrary library)
    {
        if(key==null||manual.NativeLaunch)return manual;
        Opt next;
        if(UserKey(key)){
            string id=key.Substring(1);
            var item=library.List().FirstOrDefault(t=>t.Id==id);
            if(item==null){
                var available=library.StableList();
                item=available.FirstOrDefault(t=>t.Id==id);
                if(item==null)throw new RemovedTheme(available);
            }
            next=library.Load(item);
            if(next.NativeLaunch||!next.NeedsSession)throw new IOException("这套主题没有可自动显示的聊天装饰。");
        }else{
            if(!DragonStudio.BuiltIn(key))throw new IOException("未找到主题。");
            next=manual.Copy();
            DragonStudio.ApplyPreset(next,key,manual.IntroMode);
            if(next.Image!=null&&!File.Exists(next.Image))throw new IOException("当前主题插画缺失。");
        }
        next.IntroMode=manual.IntroMode;next.FirstLight=manual.FirstLight;next.AudioMode=manual.AudioMode;
        next.Music=manual.Music;next.Voice=manual.Voice;next.Effects=manual.Effects;
        next.RepeatMinutes=manual.RepeatMinutes;next.ShortenRepeats=manual.ShortenRepeats;
        next.HoldMs=manual.HoldMs;next.NativeLaunch=manual.NativeLaunch;
        next.RepairIcon=manual.RepairIcon;next.DarkStudio=manual.DarkStudio;
        next.Energy=manual.Energy;next.Companion=manual.Companion;
        next.ActivityPosition=manual.ActivityPosition;
        next.TaskOverview=manual.TaskOverview;next.TaskAlerts=manual.TaskAlerts;next.TaskToolOnly=manual.TaskToolOnly;
        next.ThemeIntro=manual.ThemeIntro;next.Glint=manual.Glint;
        next.LocalPlan=manual.LocalPlan;next.LibraryId=null;
        next.LocalFrom(manual);next.OverlayKey=key;
        return next;
    }
}

sealed partial class DragonStudio
{
    internal static bool BuiltIn(string key){return Array.IndexOf(galleryKeys,key)>=0;}
    // Initialise only after the catalogue in the other partial has been built.
    // Gallery order groups new cards first. Rotation appends each release.
    static class CatalogueOrder
    {
        internal static readonly IList<string> Gallery=Array.AsReadOnly(galleryKeys);
        internal static readonly IList<string> Rotation=galleryKeys.Take(DispatchStart).Concat(editionKeys).ToList().AsReadOnly();
    }
    internal static IList<string> GalleryKeys {get{return CatalogueOrder.Gallery;}}
    internal static IList<string> AutomaticKeys {get{return CatalogueOrder.Rotation;}}
}
