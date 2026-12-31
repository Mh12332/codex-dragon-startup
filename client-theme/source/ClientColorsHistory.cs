using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

// Undo is a local, profile-specific inverse patch. Never put the user's
// config, comments, project paths or credentials in a saved colour record.
sealed partial class ClientColors
{
    sealed class PaletteEdit
    {
        public string Token {get;set;}
        public Dictionary<string,string> Before {get;set;}
        public Dictionary<string,string> After {get;set;}
        // Only generated table names and separator count. No TOML text.
        public string Added {get;set;}
        public int Leading {get;set;}
    }
    readonly string historyPath;
    PaletteEdit previous,staged;
    internal string UndoToken {get{return previous==null?null:previous.Token;}}
    internal string CommittedUndoToken {get;private set;}
    internal bool CanUndoPalette {
        get {return previous!=null && Error==null && !Dirty && previous.After.All(x=>original[x.Key]==x.Value);}
    }
    internal static ClientColors ForDesktop()
    {
        return new ClientColors(ConfigFile(),Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"CodexDragonBackdrop"));
    }
    internal ClientColors(string file,string undoFolder):this(file)
    {
        historyPath=Path.Combine(undoFolder,"palette-"+ProfileId().Substring(0,24)+".json");
        previous=ReadUndo();
    }

    static string Display(string key,string value)
    {
        if(key==ModeName)return value=="dark"?"深色":value=="light"?"浅色":"跟随系统";
        if(value==null)return "默认";
        if(key=="accentSource")return value=="chatgpt"?"跟随 ChatGPT":"自选";
        return value;
    }
    internal string[] Changes()
    {
        var changes=new List<string>();
        if(ModeDirty)changes.Add("Codex 外观  "+Display(ModeName,original[ModeId])+" → "+Display(ModeName,draft[ModeId]));
        string[] titles={"强调色","背景色","前景色","新增代码","删除代码","技能","对比度","强调色来源"};
        foreach(bool dark in new[]{false,true})for(int n=0;n<Keys.Length;n++){
            string key=Keys[n],id=Id(dark,key);
            if(original[id]==draft[id])continue;
            changes.Add((dark?"深色 · ":"浅色 · ")+titles[n]+"  "+Display(key,original[id])+" → "+Display(key,draft[id]));
        }
        return changes.ToArray();
    }
    static JavaScriptSerializer EditJson(){return new JavaScriptSerializer{MaxJsonLength=16384,RecursionLimit=6};}
    static void CheckHistoryFile(string file)
    {
        if((File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0)
            throw new IOException("配色历史目录或文件使用了链接，未写入。");
    }
    static Dictionary<string,string> Fields(object raw)
    {
        var map=raw as Dictionary<string,object>;
        if(map==null || map.Any(k=>k.Value!=null && !(k.Value is string)))return null;
        return map.ToDictionary(k=>k.Key,k=>(string)k.Value);
    }
    PaletteEdit ReadUndo()
    {
        if(historyPath==null || !File.Exists(historyPath))return null;
        try {
            CheckHistoryFile(Path.GetDirectoryName(historyPath));
            CheckHistoryFile(historyPath);
            if(new FileInfo(historyPath).Length>16384)return null;
            // The journal may be malformed. Refuse nested object values before
            // any reflection-based conversion to strings can run or throw.
            var map=EditJson().DeserializeObject(File.ReadAllText(historyPath,Utf8)) as Dictionary<string,object>;
            object tokenValue,before,after,headers,leading;
            if(map==null || !map.TryGetValue("Token",out tokenValue) ||
                !map.TryGetValue("Before",out before) || !map.TryGetValue("After",out after))return null;
            var edit=new PaletteEdit{Token=tokenValue as string,Before=Fields(before),After=Fields(after)};
            if(map.TryGetValue("Added",out headers))edit.Added=headers as string;
            if(map.TryGetValue("Leading",out leading)&&leading is int)edit.Leading=(int)leading;
            Guid token;
            if(!Guid.TryParseExact(edit.Token,"N",out token) ||
                edit.Before==null || edit.After==null || edit.Before.Count==0 ||
                edit.Before.Count!=edit.After.Count)return null;
            foreach(var field in edit.Before){
                string key,newValue;
                if(!keys.TryGetValue(field.Key,out key) || !edit.After.TryGetValue(field.Key,out newValue) ||
                    String.Equals(field.Value,newValue,StringComparison.OrdinalIgnoreCase) ||
                    (field.Value!=null&&!Valid(key,field.Value)) ||
                    (newValue!=null&&!Valid(key,newValue)))return null;
            }
            return edit;
        } catch(IOException){} catch(UnauthorizedAccessException){}
        catch(ArgumentException){} catch(InvalidOperationException){} catch(FormatException){} catch(OverflowException){}
        return null;
    }
    // Validate the whole patch before staging any field. Save() checks once
    // more, so an external edit made after the preview is protected too.
    internal void StagePaletteUndo(string expectedToken=null)
    {
        if(Dirty)throw new IOException("请先保存或撤销当前配色草稿。");
        PaletteEdit edit=ReadUndo();
        if(edit==null || edit.Token!=(expectedToken??UndoToken))
            throw new IOException("上次配色记录已变化或不可用，请重新读取。");
        var latest=Parse(Read(),null);
        if(edit.After.Any(x=>latest[x.Key]!=x.Value))
            throw new IOException("Codex 已改动上次保存的配色，已保留当前设置。请重新读取。");
        original=latest;
        previous=edit;
        Error=null;
        Reset();
        staged=edit;
        foreach(var field in edit.Before)
            draft[field.Key]=field.Value!=null && field.Value.StartsWith("#")?field.Value.ToUpperInvariant():field.Value;
    }
    static PaletteEdit UndoPatch(Dictionary<string,string> before,Dictionary<string,string> prior,
        Dictionary<string,string> after,IEnumerable<string> added,int leading)
    {
        var edits=after.Keys.Where(k=>before[k]!=after[k]).ToArray();
        return new PaletteEdit{Token=Guid.NewGuid().ToString("N"),Added=String.Join("\n",added),Leading=leading,
            Before=edits.ToDictionary(k=>k,k=>prior[k]),After=edits.ToDictionary(k=>k,k=>after[k])};
    }
    // Trim only the exact trailing block of tables created in the last save.
    // Retain all headers when the user has added a comment, key or new table.
    void RemoveAddedTables(List<string> lines,Layout layout)
    {
        if(String.IsNullOrEmpty(staged.Added)||staged.Leading<0||staged.Leading>2)return;
        string[] headers=staged.Added.Split('\n');
        int start;
        if(headers.Length>5 || !layout.Headers.TryGetValue(headers[0],out start))return;
        int i=start;
        foreach(string header in headers){
            if(i!=start){
                if(i>=lines.Count || (lines[i]!="" && lines[i]!="\r"))return;
                ++i;
            }
            if(i>=lines.Count || lines[i]==null || lines[i].TrimEnd('\r')!="["+header+"]")return;
            ++i;
            int first=i;
            while(i<lines.Count && lines[i]==null){
                int row;
                if(!staged.Before.Any(k=>k.Value==null && k.Key.Substring(0,k.Key.LastIndexOf('.'))==header &&
                    layout.Rows.TryGetValue(k.Key,out row)&&row==i))return;
                ++i;
            }
            if(first==i)return;
        }
        if(i<lines.Count && (i!=lines.Count-1 || lines[i]!=""))return;
        if(staged.Leading==2){
            if(start<2 || (lines[start-1]!="" && lines[start-1]!="\r"))return;
            --start;
        }
        lines.RemoveRange(start,lines.Count-start);
        if(staged.Leading==0 && start>0)lines.Add("");
    }

    // Write only the fields this save actually changes. If replacing the
    // configuration fails, restore the previous undo point under the mutex.
    void WithUndo(PaletteEdit record,Action write)
    {
        if(historyPath==null){write();return;}
        var folder=Path.GetDirectoryName(historyPath);
        Directory.CreateDirectory(folder);
        CheckHistoryFile(folder);
        bool exists=File.Exists(historyPath);
        if(exists)CheckHistoryFile(historyPath);
        string tmp=Path.Combine(folder,record.Token+".tmp"),backup=tmp+".old";
        try {
            File.WriteAllText(tmp,EditJson().Serialize(record),Utf8);
            if(exists)File.Replace(tmp,historyPath,backup);
            else File.Move(tmp,historyPath);
            try{write();}
            catch {
                if(exists)File.Replace(backup,historyPath,null);
                else File.Delete(historyPath);
                throw;
            }
            previous=record;
            CommittedUndoToken=record.Token;
            if(exists)File.Delete(backup);
        }
        finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
}
