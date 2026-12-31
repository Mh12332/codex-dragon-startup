using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using Opt=ChatWallpaper.Options;

// Neither scanning nor previewing calls Install, Save, Lock or CleanCache.
// Only the second, explicit confirmation is allowed to move a library file.
sealed partial class ThemeLibrary
{
    string Vault {get{return Path.Combine(folder,"isolated");}}
    bool HasVault(bool create){
        if(!Available())return false;
        FileAttributes a;
        try {a=File.GetAttributes(Vault);}
        catch(Exception ex){
            if(!(ex is FileNotFoundException || ex is DirectoryNotFoundException))throw;
            if(!create)return false;
            Directory.CreateDirectory(Vault);
            a=File.GetAttributes(Vault);
        }
        if((a&(FileAttributes.Directory|FileAttributes.ReparsePoint))!=FileAttributes.Directory)
            throw new IOException("隔离区不可用或使用了链接，已停止操作。");
        return true;
    }
    internal Entry[] Isolated(){
        if(!HasVault(false))return new Entry[0];
        return new DirectoryInfo(Vault).EnumerateFiles("*"+Extension).Select(Inspect)
            .Where(e=>e!=null).OrderByDescending(e=>e.SavedUtc).ToArray();
    }
    // List() deliberately hides malformed names and links. Their GUID still
    // matters here: an unlisted file is not proof that an ID has disappeared.
    internal HashSet<string> HealthConflicts(){
        var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var conflicts=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if(!Available())return conflicts;
        foreach(string path in HasVault(false)?new[]{folder,Vault}:new[]{folder}){
            foreach(var file in new DirectoryInfo(path).EnumerateFiles()){
                string name=file.Name;
                if(name.Length<33||name[32]!='.'||!name.EndsWith(Extension,StringComparison.OrdinalIgnoreCase))continue;
                string id=name.Substring(0,32);
                if(!ThemeAutomation.UserKey("#"+id))continue;
                if(!seen.Add(id)||Inspect(file)==null)conflicts.Add(id);
            }
        }
        return conflicts;
    }
    internal void RepairMissing(string key,string revision,Action repair){
        using(store.HealthLock())
        using(Available()?Lock():null){
            string id=key.Substring(1);
            if(List().Concat(Isolated()).Any(e=>String.Equals(e.Id,id,StringComparison.OrdinalIgnoreCase))||
                HealthConflicts().Contains(id))
                throw new IOException("副本已重新出现或标识不明确，未改动关联。请重新体检。");
            store.CheckHealthRevision(revision);
            if(repair!=null)repair();
        }
    }
    string HealthPath(Entry e,bool isolated){
        if(!isolated)return Resolve(e);
        if(e==null || e.Folder!=Vault || !HasVault(false) || !ThemeAutomation.UserKey("#"+e.Id)
            || CleanName(e.Name)!=e.Name)throw new IOException("隔离记录已变化，请重新体检。");
        var file=new FileInfo(Path.Combine(Vault,e.Id+"."+e.Name+Extension));
        var current=Inspect(file);
        if(current==null||current.SavedUtc!=e.SavedUtc||current.Length!=e.Length)
            throw new IOException("隔离文件已变化，请重新体检。");
        return file.FullName;
    }

    // Keep a read handle open from the digest to the end of validation.
    // A modified or locked file is an inconclusive result, never a candidate.
    static string Digest(Stream file,CancellationToken token){
        var buffer=new byte[65536];
        using(var sha=SHA256.Create()){
            int n;
            while((n=file.Read(buffer,0,buffer.Length))>0){
                token.ThrowIfCancellationRequested();
                sha.TransformBlock(buffer,0,n,buffer,0);
            }
            sha.TransformFinalBlock(buffer,0,0);
            return Convert.ToBase64String(sha.Hash);
        }
    }
    internal string Probe(Entry e,bool isolated,CancellationToken token,out string stamp){
        stamp=null;
        string path=HealthPath(e,isolated);
        using(var stream=File.OpenRead(path)){
            if(stream.Length>36*1024*1024)throw new InvalidDataException("超过主题包大小限制。");
            stamp=Digest(stream,token);
            token.ThrowIfCancellationRequested();
            if(isolated)return null;
            return ThemeFile.Prepare(path).ContentKey();
        }
    }
    void Verify(Entry e,string stamp,bool isolated){
        string path=HealthPath(e,isolated);
        using(var file=File.OpenRead(path)){
            if(stamp==null || file.Length!=e.Length || file.Length>36*1024*1024 ||
                Digest(file,CancellationToken.None)!=stamp)
                throw new IOException("主题内容已变化，请重新体检。");
        }
    }
    internal void Transfer(ThemeHealth.Item item,string revision){
        bool restore=item.Operation=="restore";
        if(!restore && item.Operation!="isolate")throw new InvalidOperationException();
        var e=item.Copy;
        using(store.HealthLock())
        using(Lock()){
            store.CheckHealthRevision(revision);
            Verify(e,item.Stamp,restore);
            string from=HealthPath(e,restore);
            if(!HasVault(!restore))throw new IOException("隔离区已更改，请重新体检。");
            var shelf=List();
            var vault=Isolated();
            var conflicts=HealthConflicts();
            if(conflicts.Contains(e.Id) || (restore?vault:shelf).Count(t=>String.Equals(t.Id,e.Id,StringComparison.OrdinalIgnoreCase))!=1 ||
                (restore?shelf:vault).Any(t=>String.Equals(t.Id,e.Id,StringComparison.OrdinalIgnoreCase)))
                throw new IOException("标识冲突，请核对主题库和隔离区后重试。");
            if(restore)CheckUnique(e.Name);
            else if(item.Twin!=null){
                if(String.Equals(item.Twin.Id,e.Id,StringComparison.OrdinalIgnoreCase)||conflicts.Contains(item.Twin.Id))
                    throw new IOException("未找到标识唯一的保留副本，请重新体检。");
                Verify(item.Twin,item.TwinStamp,false);
            }
            store.CheckHealthRevision(revision);
            File.Move(from,Path.Combine(restore?folder:Vault,Path.GetFileName(from)));
        }
    }
}

sealed partial class ChatWallpaper
{
    // Use exactly the gate Save uses for its final revision check and replace.
    // A competing writer must finish before any association can be retired.
    internal FileStream HealthLock(){
        try{return new FileStream(settings+".lock",FileMode.CreateNew,FileAccess.Write,FileShare.None,1,FileOptions.DeleteOnClose);}
        catch(IOException ex){throw new IOException("外观设置正在保存或暂不可用，请稍后重新体检。",ex);}
    }
    internal Opt HealthSaved(){return Parse(original,previous);}
    internal string CheckHealthRevision(string expected=null){
        if(!loaded||damaged||readFailed||Snapshot(settings)!=original)
            throw new IOException("外观设置未载入、已变化或正在恢复。请重新载入后再管理副本。");
        // An independent backup replacement can add links even if the editor
        // settings still match. Treat access failures as unknown, not absent.
        string previous=null;
        try {
            File.GetAttributes(BackupFile);
            previous=Snapshot(BackupFile);
            if(previous==null)throw new IOException("无法核对备份。");
        }catch(FileNotFoundException){}catch(DirectoryNotFoundException){}
        string stamp=RevisionStamp+"."+Stamp(previous);
        if(expected!=null&&stamp!=expected)throw new IOException("设置或备份已变化，请重新体检。");
        return stamp;
    }
    internal string HealthDefault {get{return defaultImage;}}
    internal IEnumerable<FileInfo> IdleMedia(Opt[] protectedLooks,CancellationToken token){
        var dir=new DirectoryInfo(Path.Combine(Path.GetDirectoryName(settings),"wallpapers"));
        if(!dir.Exists)yield break;
        RejectLink(dir.FullName);
        var keep=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var look in protectedLooks){
            keep.Add(look.Image);keep.Add(look.Sidebar.Image);
            ThemeAutomation.Keep(keep,look.LocalPlan);
        }
        foreach(var d in dir.EnumerateDirectories()){
            token.ThrowIfCancellationRequested();
            if((d.Attributes&FileAttributes.ReparsePoint)!=0 ||
                !System.Text.RegularExpressions.Regex.IsMatch(d.Name,"^[a-f0-9]{64}$"))continue;
            foreach(var file in d.EnumerateFiles()){
                token.ThrowIfCancellationRequested();
                if((file.Attributes&FileAttributes.ReparsePoint)==0 && !keep.Contains(file.FullName) &&
                   new[]{".png",".jpg",".jpeg",".mp4"}.Contains(file.Extension,StringComparer.OrdinalIgnoreCase))
                    yield return file;
            }
        }
    }
}
