using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Entry=ThemeLibrary.Entry;
using Opt=ChatWallpaper.Options;

// Per-run immutable input. Only the worker touches files, never the dispatcher.
// Paths from a theme package stay encoded and are never treated as local paths.
internal sealed class ThemeHealth
{
    internal sealed class Item {
        internal string Group, Title, Note, Detail, Target, Operation, Key, Stamp, TwinStamp;
        internal Entry Copy,Twin;
    }
    internal sealed class Report {
        internal readonly List<Item> Items=new List<Item>();
        internal int Builtins, Saved, IdleCount;
        internal long IdleBytes;
        internal Item Add(string group,string title,string note,string detail,string target=null){
            var item=new Item {Group=group,Title=title,Note=note,Detail=detail,Target=target};
            Items.Add(item);return item;
        }
    }
    internal static string Size(long bytes){
        if(bytes<1024)return bytes+" B";
        if(bytes<1048576)return (bytes/1024.0).ToString("0.#")+" KB";
        if(bytes<1073741824)return (bytes/1048576.0).ToString("0.#")+" MB";
        return (bytes/1073741824.0).ToString("0.##")+" GB";
    }
    readonly ChatWallpaper store;
    readonly Opt saved,draft;
    readonly string currentId;
    readonly string[] visits;
    readonly Dictionary<string,List<string>> owners=new Dictionary<string,List<string>>(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string,List<string>> links=new Dictionary<string,List<string>>();
    readonly Dictionary<string,List<string>> media=new Dictionary<string,List<string>>(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string,string> destinations=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
    readonly Report result=new Report();
    bool confirmed=true;
    string revision;
    internal ThemeHealth(ChatWallpaper store,Opt saved,Opt draft,string current=null,IEnumerable<string> visits=null){
        this.store=store;this.saved=saved.Copy();this.draft=draft.Copy();
        this.currentId=current;this.visits=visits==null?new string[0]:visits.ToArray();
    }

    static void Index(Dictionary<string,List<string>> map,string k,string label){
        List<string> refs;
        if(!map.TryGetValue(k,out refs))refs=map[k]=new List<string>();
        if(!refs.Contains(label))refs.Add(label);
    }
    void Picture(string value,string label,string place){
        if(String.IsNullOrEmpty(value))return;
        Index(media,value,label);
        if(!destinations.ContainsKey(value))destinations[value]=place;
    }
    void Look(Opt o,string label,string page=null){
        Picture(o.Image??(!o.NativeLaunch && o.Enabled?store.HealthDefault:null),label+" · 聊天",page??"chat");
        Picture(o.Sidebar.Image,label+" · 侧栏",page??"sidebar");
    }
    void Track(Opt o,string label,bool editing){
        Look(o,label);
        if(!DayNight.Intact(o.LocalProfiles)){
            confirmed=false;
            result.Add("问题",label+"的昼夜方案不完整","已暂停隔离和关联修复。",
                "存在无法识别的昼夜设置。为保留其他方案，请先检查设置和备份。","maintenance");
        }
        var plan=ThemeAutomation.Unpack(o.LocalPlan);
        if(plan.Broken){
            confirmed=false;
            result.Add("问题",label+"的主题计划无法读取","已暂停隔离和关联修复。","请先核对备份和主题管家中的计划。未改动任何记录。","schedule");
            return;
        }
        Action<string,string> link=(key,name)=>{
            if(!ThemeAutomation.UserKey(key))return;
            Index(owners,key,label+" · "+name);
            if(editing)Index(links,key,name);
        };
        link(plan.DayKey,"日间轮换");
        link(plan.NightKey,"夜间轮换");
        foreach(var p in plan.Projects)link(p.Key,(ThemeAutomation.SameRoot(plan.Pinned,p.Root)?"固定工作区  ":"工作区  ")+p.Root);
        foreach(string key in plan.Stars)link(key,"收藏");
        foreach(string key in plan.Recent)link(key,"最近预览");
        foreach(string key in DayNight.LibraryKeys(o.LocalProfiles))link(key,"独立昼夜方案");
        if(ThemeAutomation.UserKey("#"+o.LibraryId))Index(owners,"#"+o.LibraryId,label+" · 手动外观");
        foreach(var h in plan.History){
            string name="保存历史 · "+h.Name+"  "+h.When;
            Look(h.Look,name,"recent");
            if(ThemeAutomation.UserKey("#"+h.Look.LibraryId))Index(owners,"#"+h.Look.LibraryId,name);
        }
    }
    static string Affected(IEnumerable<string> values){return String.Join("\n",values.Select(s=>"•  "+s));}
    string Associations(Entry e){
        List<string> names;
        return owners.TryGetValue("#"+e.Id,out names)?"关联记录\n"+Affected(names):
            confirmed?"未发现当前外观、轮换、工作区、收藏、历史或备份关联。":"部分设置无法读取，已暂停隔离。";
    }

    // A scan never follows a user wallpaper into a share or through a link.
    static void LocalFile(string path){
        if(path.Length<3||path[1]!=':'||(path[2]!='\\'&&path[2]!='/')||
            path.IndexOf(':',2)>=0||new DriveInfo(path.Substring(0,1)).DriveType!=DriveType.Fixed)
            throw new IOException("不是本地固定磁盘，已跳过。");
        var file=new FileInfo(path);
        var chain=new Stack<string>();
        chain.Push(file.FullName);
        for(var parent=file.Directory;parent!=null;parent=parent.Parent)chain.Push(parent.FullName);
        foreach(var entry in chain)
            if((File.GetAttributes(entry)&(FileAttributes.ReparsePoint|FileAttributes.Offline))!=0)
                throw new IOException("路径离线或使用了链接，已跳过。");
    }
    void CheckAsset(string path){
        string reason=null;
        try {LocalFile(path);ThemeFile.Validate(path);}
        catch(FileNotFoundException){reason="缺少素材";}
        catch(DirectoryNotFoundException){reason="缺少素材";}
        catch(UnauthorizedAccessException){reason="素材无读取权限";}
        catch(IOException){reason="素材暂不可用";}
        catch(Exception){reason="素材格式异常";}
        if(reason!=null){
            var refs=media[path];
            var item=result.Add("问题",reason+"  ·  "+refs[0],"影响 "+refs.Count+" 处，点击查看路径和具体位置。",
                path+"\n\n"+Affected(refs)+"\n\n请核对素材路径、权限或重新选择壁纸。仅检查本地文件，视频检查容器与封面。",destinations[path]);
            if(item.Target=="gallery")item.Key=DragonStudio.AutomaticKeys.FirstOrDefault(k=>DragonStudio.BuiltInAsset(k)==path);
        }
    }
    void Missing(Entry[] entries,Entry[] isolated,ISet<string> conflicts){
        var available=new HashSet<string>(entries.Select(e=>"#"+e.Id),StringComparer.OrdinalIgnoreCase);
        foreach(var pair in links){
            if(available.Contains(pair.Key)||conflicts.Contains(pair.Key.Substring(1)))continue;
            var inside=isolated.FirstOrDefault(e=>String.Equals("#"+e.Id,pair.Key,StringComparison.OrdinalIgnoreCase));
            string suffix=inside==null?pair.Key.Substring(1,8):inside.Name;
            var effects=pair.Value.Select(v=>inside!=null?v:v=="日间轮换"?v+" → "+DragonStudio.BuiltInName("coast"):
                v=="夜间轮换"?v+" → "+DragonStudio.BuiltInName("radio"):v);
            var item=result.Add("问题","失效关联  ·  "+suffix,"涉及 "+pair.Value.Count+" 项"+(inside==null?(confirmed?"，可预览修复。":"，设置未核对，已暂停修复。"):"，可在隔离区恢复副本。"),
                "主题标识  "+pair.Key+"\n\n"+Affected(effects)+"\n\n"+
                (inside==null?"修复会将上方时段回退到默认主题，移除列出的工作区绑定、收藏、最近记录和独立昼夜设置。手动外观、历史和其他主题保持原样。仅改动草稿，可在主窗口放弃。":"在隔离区恢复原副本即可重新连接，原有规则保留。"),
                pair.Value.Any(x=>x.Contains("工作区"))?"project":pair.Value.Contains("收藏")?"stars":"schedule");
            item.Key=pair.Key;
            if(inside==null&&confirmed)item.Operation="repair";
        }
    }
    void InspectShelf(Entry[] shelf,ISet<string> conflicts,CancellationToken token,Action<int,string> progress){
        var seen=new Dictionary<string,Item>();int i=0;
        foreach(var e in shelf.OrderByDescending(v=>owners.ContainsKey("#"+v.Id))){
            token.ThrowIfCancellationRequested();
            progress(10+(int)(70.0*i++/shelf.Length),"正在检查我的主题  ·  "+e.Name);
            bool movable=confirmed&&!owners.ContainsKey("#"+e.Id);
            string stamp=null;
            string detail="我的主题  /  "+e.Name+"    "+Size(e.Length)+"\n\n"+Associations(e);
            if(conflicts.Contains(e.Id)){
                var conflict=result.Add("问题","标识重复  ·  "+e.Name,"多个副本共用一个主题标识，已暂停隔离。",detail,"shelf");
                conflict.Copy=e;
                continue;
            }
            try {
                string key=store.Library.Probe(e,false,token,out stamp);
                Item keeper;
                if(!seen.TryGetValue(key,out keeper)){
                    seen[key]=new Item{Copy=e,Stamp=stamp};continue;
                }
                var item=result.Add("重复",e.Name,"与「"+keeper.Copy.Name+"」的图片、视频和主题设置完全一致。",
                    detail+"\n\n保留副本  ·  "+keeper.Copy.Name+"\n"+Associations(keeper.Copy),"shelf");
                item.Copy=e;item.Stamp=stamp;item.Twin=keeper.Copy;item.TwinStamp=keeper.Stamp;
                if(movable&&!conflicts.Contains(keeper.Copy.Id))item.Operation="isolate";
            }
            catch(OperationCanceledException){throw;}
            catch(Exception error){
                bool corrupt=error is InvalidDataException || error is FormatException || error is InvalidOperationException ||
                    error is ArgumentException || error is FileFormatException || error is NotSupportedException || error is OverflowException;
                var item=result.Add("问题",e.Name,corrupt?"主题包或内嵌素材无法解析。":"文件暂不可读，请检查权限或占用。",
                    detail+"\n\n请先尝试从原始主题重新导入。若有关联记录，将保留库中副本。","shelf");
                item.Copy=e;item.Stamp=stamp;
                if(corrupt&&movable&&stamp!=null)item.Operation="isolate";
            }
        }
    }
    void InspectVault(Entry[] shelf,Entry[] vault,ISet<string> conflicts,CancellationToken token){
        foreach(var e in vault){
            token.ThrowIfCancellationRequested();
            bool collision=conflicts.Contains(e.Id)||shelf.Any(s=>String.Equals(s.Id,e.Id,StringComparison.OrdinalIgnoreCase)||String.Equals(s.Name,e.Name,StringComparison.OrdinalIgnoreCase));
            var item=result.Add("隔离",e.Name,collision?"库中已有同名或同标识副本，请先核对。":"原文件已保留  ·  "+Size(e.Length),
                e.Id+"."+e.Name+".dragon\n\n"+Associations(e)+"\n\n恢复后仍使用原名称和标识，文件内容保持原样。恢复不会修复已损坏的主题。");
            item.Copy=e;
            if(collision){item.Target="shelf";continue;}
            if(!confirmed)continue;
            try {store.Library.Probe(e,true,token,out item.Stamp);item.Operation="restore";}
            catch(OperationCanceledException){throw;}
            catch(Exception){item.Note="隔离文件暂时无法读取，请检查文件权限和大小。";}
        }
    }

    void Idle(Opt[] looks,CancellationToken token){
        if(!confirmed)return;
        long bytes=0;int count=0;
        var examples=new List<string>();
        try{
            foreach(var file in store.IdleMedia(looks,token)){
                if(count++<12)examples.Add(file.Name+"    "+Size(file.Length));
                bytes+=file.Length;
            }
            store.CheckHealthRevision(revision);
            result.IdleBytes=bytes;result.IdleCount=count;
            if(count>0)result.Add("缓存",count+" 个闲置缓存文件","预计可回收 "+Size(bytes)+"  ·  不含隔离文件。",
                Affected(examples)+(count>examples.Count?"\n另有 "+(count-examples.Count)+" 个文件":"")+
                "\n\n已排除当前外观、草稿、备份、历史和切换中使用的壁纸。体检不删除文件，清理前请到诊断与维护再次核对。","maintenance");
        }catch(OperationCanceledException){throw;}
        catch(Exception){result.Add("问题","无法估算缓存","已跳过不可访问的目录。","检查缓存目录和备份权限，未移除任何文件。","maintenance");}
    }
    internal Report Scan(CancellationToken token,Action<int,string> progress=null){
        token.ThrowIfCancellationRequested();
        if(progress==null)progress=delegate{};
        progress(1,"正在核对设置和备份");
        var looks=new List<Opt>{draft,saved};
        Track(draft,"草稿",true);Track(saved,"已保存外观",false);
        if(ThemeAutomation.UserKey("#"+currentId))Index(owners,"#"+currentId,"当前选择");
        foreach(var key in visits)if(ThemeAutomation.UserKey(key)){
            Index(owners,key,"本次预览");Index(links,key,"本次预览");
        }
        try {
            revision=store.CheckHealthRevision();
            // Two editor windows may share one store. Its most recent save
            // can be newer than both this window's initial look and its draft.
            var disk=store.HealthSaved();
            if(disk.LocalPlan!=saved.LocalPlan || disk.LocalProfiles!=saved.LocalProfiles ||
                disk.LibraryId!=saved.LibraryId || disk.Image!=saved.Image || disk.Sidebar.Image!=saved.Sidebar.Image){
                Track(disk,"磁盘外观",false);looks.Add(disk);
            }
            if(store.HasBackup){
                var backup=store.ReadBackup();Track(backup,"上次备份",false);looks.Add(backup);
            }
        }catch(Exception){
            confirmed=false;
            result.Add("问题","设置或备份无法核对","已暂停空间估算、关联修复和文件移动。","请重新载入外观并检查备份。","maintenance");
        }
        foreach(string key in DragonStudio.AutomaticKeys){
            Picture(DragonStudio.BuiltInAsset(key),"内置 · "+DragonStudio.BuiltInName(key),"gallery");
            result.Builtins++;
        }
        token.ThrowIfCancellationRequested();
        Entry[] shelf=null,vault=null;
        HashSet<string> conflicts=null;
        try {
            shelf=store.Library.List();vault=store.Library.Isolated();result.Saved=shelf.Length;
            conflicts=store.Library.HealthConflicts();
        }
        catch(Exception){result.Add("问题","主题库或隔离区暂不可读","文件和关联均保持原状。","请检查主题库目录的读取权限，确认没有链接或占用。","shelf");}
        if(conflicts!=null){
            foreach(var id in conflicts.Where(k=>!shelf.Concat(vault).Any(e=>String.Equals(e.Id,k,StringComparison.OrdinalIgnoreCase))))
                result.Add("问题","主题文件无法识别  ·  "+id.Substring(0,8),"未将该标识视为失效，保留全部关联。",
                    "主题标识  #"+id+"\n\n请检查文件名、扩展名和访问权限。","shelf");
            Missing(shelf,vault,conflicts);
            InspectShelf(shelf,conflicts,token,progress);
            progress(80,"核对隔离区");
            InspectVault(shelf,vault,conflicts,token);
        }
        int i=0;
        foreach(var path in media.Keys){
            token.ThrowIfCancellationRequested();
            progress(81+16*i++/media.Count,"检查素材  ·  "+media[path][0]);
            CheckAsset(path);
        }
        progress(98,"估算闲置缓存");
        Idle(looks.ToArray(),token);
        token.ThrowIfCancellationRequested();
        return result;
    }
    // Validate against the live shelf again after the preview, off the UI thread.
    internal void CheckDraft(Opt current,string plan,string id,IEnumerable<string> previewed){
        if(current.LocalProfiles!=draft.LocalProfiles || plan!=draft.LocalPlan || currentId!=id ||
            current.LibraryId!=draft.LibraryId || !visits.SequenceEqual(previewed))
            throw new InvalidOperationException("草稿关联已变化，请重新体检后再试。");
    }
    internal void Confirm(Item item,Action repair=null){
        if(!confirmed||item==null||item.Operation==null||!result.Items.Contains(item))
            throw new InvalidOperationException("请重新体检后再试。");
        store.CheckHealthRevision(revision);
        if(item.Operation=="repair"){
            if(!links.ContainsKey(item.Key))throw new IOException("关联已变化，请重新体检。");
            store.Library.RepairMissing(item.Key,revision,repair);
        }else {
            if(item.Operation=="isolate"&&owners.ContainsKey("#"+item.Copy.Id))
                throw new InvalidOperationException("副本仍有关联，已停止隔离。");
            store.Library.Transfer(item,revision);
        }
    }
}
