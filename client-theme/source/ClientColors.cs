using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

// Only the desktop appearance mode and the two chrome palettes are editable.
// Never serialize unrelated settings or include them in .dragon exports.
sealed partial class ClientColors
{
    const string ModeName = "appearanceTheme", ModeId = "desktop." + ModeName;
    internal static readonly string[] Keys = { "accent", "surface", "ink", "diffAdded", "diffRemoved", "skill", "contrast", "accentSource" };
    static readonly string[][] Defaults = {
        new[] {"#A67DF2","#FFFFFF","#242424","#00A240","#BA2623","#924FF7","45","chatgpt"},
        new[] {"#A67DF2","#181818","#ECECEC","#40C977","#FA423E","#AD7BF9","60","chatgpt"}
    };
    static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);
    static readonly Regex Table = new Regex(@"^\s*\[\s*([A-Za-z0-9_-]+(?:\.[A-Za-z0-9_-]+)*)\s*\]\s*(?:#.*)?$");
    static readonly Regex Assignment = new Regex(@"^(\s*([A-Za-z0-9_]+)\s*=\s*)(""[^""]*""|'[^']*'|[0-9]+)(\s*(?:#.*)?)$");
    readonly string path;
    bool wasPresent;
    Dictionary<string,string> original, draft;
    readonly Dictionary<string,string> keys = new Dictionary<string,string>();
    public string Error { get; private set; }
    public string Mode { get { return draft[ModeId] ?? "system"; } }
    public bool ModeDirty { get { return draft[ModeId] != original[ModeId]; } }
    public bool Dirty { get { return draft.Any(p => p.Value != original[p.Key]); } }

    internal static string ConfigFile()
    {
        string home = Environment.GetEnvironmentVariable("CODEX_HOME");
        if (String.IsNullOrEmpty(home) || !Path.IsPathRooted(home))
            home = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".codex");
        return Path.Combine(home, "config.toml");
    }

    public ClientColors(string file)
    {
        path = Path.GetFullPath(file);
        keys[ModeId] = ModeName;
        foreach (bool dark in new[] {false,true})
            foreach (string key in Keys) keys[Id(dark,key)] = key;
        Reload();
    }

    static string Id(bool dark, string key)
    {
        string table = "desktop.appearance" + (dark ? "Dark" : "Light") + "ChromeTheme";
        if (key=="skill" || key=="diffAdded" || key=="diffRemoved") table += ".semanticColors";
        return table + "." + key;
    }

    static bool Valid(string key, string value)
    {
        if (key==ModeName) return value=="system" || value=="light" || value=="dark";
        if (key=="contrast") return value!=null && Regex.IsMatch(value,@"\A(?:0|[1-9][0-9]?|100)\z");
        if (key=="accentSource") return value=="chatgpt" || value=="custom";
        return value!=null && Regex.IsMatch(value,@"\A#[0-9a-fA-F]{6}\z");
    }

    string Read(){
        if(File.Exists(path))return ReadFile(path);
        if(wasPresent)throw new IOException("原来的 Codex 配置文件已移动或暂不可用。请确认路径后重新读取。");
        return "";
    }
    static string ReadFile(string path)
    {
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            throw new IOException("客户端配置是链接，已停用直接写入。");
        if(new FileInfo(path).Length>4*1024*1024)
            throw new IOException("客户端配置超过 4 MiB，请在 Codex 内调整外观。");
        return Utf8.GetString(File.ReadAllBytes(path));
    }

    public void Reload()
    {
        Error = null;
        try {
            wasPresent=File.Exists(path);
            original=Parse(wasPresent?ReadFile(path):"",null);
        }
        catch (Exception ex) { Error = ex.Message; original = Parse("",null); }
        previous=ReadUndo();
        Reset();
    }

    public void Reset() { staged=null;draft = new Dictionary<string,string>(original); }
    public void SetMode(string mode)
    {
        if (!Valid(ModeName,mode)) throw new ArgumentException("请选择浅色、深色或跟随系统。","mode");
        // An absent preference already follows the system. Switching back in
        // a draft must not create an otherwise unnecessary [desktop] table.
        draft[ModeId] = mode=="system" && original[ModeId]==null ? null : mode;
    }
    internal ClientColors OriginalCopy()
    {
        var copy = (ClientColors)MemberwiseClone();
        copy.Reset();
        return copy;
    }

    internal ClientColors ReadLatest(){return new ClientColors(path);}
    internal bool HasExternalEdits(ClientColors current)
    {
        return current!=null && current.Error==null &&
            String.Equals(path,current.path,StringComparison.OrdinalIgnoreCase) &&
            (Error!=null || wasPresent!=current.wasPresent || original.Any(p=>current.original[p.Key]!=p.Value));
    }
    internal bool Missing(ClientColors current){return current!=null && wasPresent && !current.wasPresent;}
    // The tray already parsed the current file. Copy only the editable values
    // and never borrow its mutable draft or replace a palette being edited.
    internal bool Follow(ClientColors current)
    {
        if (Dirty || Missing(current) || !HasExternalEdits(current)) return false;
        wasPresent=current.wasPresent;
        original=new Dictionary<string,string>(current.original);
        Error=null;
        previous=ReadUndo();
        Reset();
        return true;
    }

    public string Get(bool dark, string key)
    {
        string value = draft[Id(dark,key)];
        return value ?? Defaults[dark?1:0][Array.IndexOf(Keys,key)];
    }

    public void Set(bool dark, string key, string value)
    {
        string id = Id(dark,key);
        if (!keys.ContainsKey(id) || !Valid(key,value)) throw new ArgumentException("配色格式无效。");
        if (key=="accent") draft[Id(dark,"accentSource")] = "custom";
        draft[id] = key=="contrast" ? Int32.Parse(value).ToString(System.Globalization.CultureInfo.InvariantCulture) :
            value.StartsWith("#") ? value.ToUpperInvariant() : value;
    }

    sealed class Layout
    {
        public readonly Dictionary<string,int> Rows = new Dictionary<string,int>();
        public readonly Dictionary<string,int> Headers = new Dictionary<string,int>();
    }

    // Match only the first component of a TOML key. Quoted/escaped desktop
    // paths and table arrays cannot safely be patched by the line editor.
    static string FirstKey(string text)
    {
        string key=text.TrimStart();
        if (key.Length==0) return "";
        if (key[0]=='"' || key[0]=='\'')
        {
            int end=key.IndexOf(key[0],1);
            if (end<0 || (key[0]=='"' && key.IndexOf('\\',1,end-1)>=0)) throw Unsupported();
            return key.Substring(1,end-1);
        }
        int n=0;
        while (n<key.Length && (Char.IsLetterOrDigit(key[n]) || key[n]=='_' || key[n]=='-')) n++;
        return key.Substring(0,n);
    }

    // A nested array item such as [1] is not a new table. Track brackets
    // outside strings/comments and reject inline tables spanning lines.
    static int ArrayDepth(string line,int depth)
    {
        char quote='\0';
        int braces=0;
        for(int i=0;i<line.Length;i++)
        {
            char c=line[i];
            if(quote!='\0')
            {
                if(quote=='"' && c=='\\') i++;
                else if(c==quote) quote='\0';
                continue;
            }
            if(c=='#') break;
            if(c=='"' || c=='\''){
                if(i+2<line.Length && line[i+1]==c && line[i+2]==c)
                    throw new InvalidDataException("配置含多行字符串，请在 Codex 内调整外观。");
                quote=c;
            }
            else if(c=='[') depth++;
            else if(c==']' && --depth<0) throw Unsupported();
            else if(c=='{') braces++;
            else if(c=='}' && --braces<0) throw Unsupported();
        }
        if(quote!='\0'||braces!=0) throw Unsupported();
        return depth;
    }

    Dictionary<string,string> Parse(string raw, Layout layout)
    {
        if (layout==null) layout=new Layout();
        var values = keys.ToDictionary(p=>p.Key,p=>(string)null);
        string section="";
        int depth=0;
        if(raw.StartsWith("\uFEFF\uFEFF",StringComparison.Ordinal))throw Unsupported();
        var lines = raw.TrimStart('\uFEFF').Split('\n');
        for(int i=0;i<lines.Length;i++)
        {
            string line=lines[i].TrimEnd('\r');
            if (line.IndexOf('\r')>=0 || lines[i].Length-line.Length>1 ||
                (i==lines.Length-1 && line.Length!=lines[i].Length)) throw Unsupported();
            if(depth>0)
            {
                depth=ArrayDepth(line,depth);
                continue;
            }
            if(line.TrimStart().StartsWith("["))
            {
                var header=Table.Match(line);
                section=header.Success ? header.Groups[1].Value : "";
                if(header.Success) {
                    // A managed scalar cannot also be a TOML table or parent
                    // of another table. Inserting it would invalidate the file.
                    if (section.StartsWith("desktop.",StringComparison.Ordinal) &&
                        keys.Keys.Any(k=>section==k || section.StartsWith(k+".",StringComparison.Ordinal))) throw Unsupported();
                    if ((section=="desktop" || section.StartsWith("desktop.appearance",StringComparison.Ordinal)) &&
                        layout.Headers.ContainsKey(section)) throw Unsupported();
                    layout.Headers[section]=i;
                }
                else if(FirstKey(line.TrimStart().TrimStart('['))=="desktop") throw Unsupported();
                continue;
            }
            if (line.TrimStart().StartsWith("#")) continue;
            depth=ArrayDepth(line,0);
            // Never append a table to an inline table or a dotted key.
            // TOML allows whitespace around dots and quoted key segments.
            if (section=="") {
                if (FirstKey(line)=="desktop") throw Unsupported();
                continue;
            }
            if (!section.StartsWith("desktop.appearance",StringComparison.Ordinal) && section!="desktop") continue;
            string head=FirstKey(line);
            if (section=="desktop" && (head=="appearanceLightChromeTheme" || head=="appearanceDarkChromeTheme"))
                throw Unsupported();
            if ((section=="desktop.appearanceDarkChromeTheme" || section=="desktop.appearanceLightChromeTheme")
                && head=="semanticColors") throw Unsupported();
            var match = Assignment.Match(line);
            string key = match.Groups[2].Value;
            string id = section+"."+key;
            string token=match.Groups[3].Value;
            string v=token.Length>=2 && (token[0]=='"'||token[0]=='\'') ? token.Substring(1,token.Length-2) : token;
            if (!keys.ContainsKey(id))
            {
                // FirstKey strips literal quotes and refuses escapes instead
                // of treating e.g. "\u0061ccent" as an unrelated property.
                if(keys.ContainsKey(section+"."+head)) throw Unsupported();
                continue;
            }
            if (!Valid(key,v) || values[id]!=null) throw Unsupported();
            values[id]=v.StartsWith("#") ? v.ToUpperInvariant() : v;
            layout.Rows[id]=i;
        }
        if(depth!=0) throw Unsupported();
        return values;
    }

    static InvalidDataException Unsupported()
    {
        return new InvalidDataException("当前客户端外观配置无法安全编辑，请在 Codex 内调整。");
    }

    string ProfileId()
    {
        using(var sha=SHA256.Create())
            return BitConverter.ToString(sha.ComputeHash(Utf8.GetBytes(path.ToUpperInvariant()))).Replace("-","");
    }

    public void Save()
    {
        if (!Dirty) return;
        if (Error!=null) throw new InvalidDataException(Error);
        // Serialize the entire read/merge/replace across editors and installs.
        // A crashed writer leaves no stale lock file. Codex itself does not
        // share this mutex, so keep the final content check as well.
        using(var gate=new Mutex(false,@"Local\CodexDragon.Palette."+ProfileId()))
        {
            bool acquired;
            try { acquired=gate.WaitOne(1500); }
            catch(AbandonedMutexException) { acquired=true; }
            if(!acquired)throw new IOException("其他窗口正在保存配色，请稍后再试。");
            try { SaveLocked(); }
            finally { gate.ReleaseMutex(); }
        }
    }

    void SaveLocked()
    {
        string raw=Read();
        bool exists=File.Exists(path);
        var layout=new Layout();
        var current=Parse(raw,layout);
        var prior=new Dictionary<string,string>(current);
        string bom=raw.StartsWith("\uFEFF",StringComparison.Ordinal)?"\uFEFF":"";
        string newline=raw.Contains("\r\n")?"\r\n":"\n";
        var lines=raw.Substring(bom.Length).Split('\n').ToList();
        var additions=new Dictionary<string,List<string>>();
        foreach (var pair in draft)
        {
            string id=pair.Key;
            if (pair.Value==original[id] || pair.Value==current[id]) continue;
            if (current[id]!=original[id]) throw new IOException(id==ModeId ?
                "Codex 也修改了深浅模式。请重新读取后再保存。" : "客户端也修改了这个颜色。请重新读取配色后再保存。");
            string key=keys[id], section=id.Substring(0,id.LastIndexOf('.'));
            int row;
            if(pair.Value==null){
                // Undo of an originally absent preference restores inheritance,
                // not an explicit default. Keep any later comment on this line.
                if(!layout.Rows.TryGetValue(id,out row))throw Unsupported();
                string suffix=Assignment.Match(lines[row]).Groups[4].Value;
                lines[row]=suffix.Contains("#")?suffix:null;
                continue;
            }
            string value=pair.Value.ToLowerInvariant(),spelling;
            if(staged!=null && staged.Before.TryGetValue(id,out spelling) &&
                String.Equals(spelling,value,StringComparison.OrdinalIgnoreCase))value=spelling;
            string literal=key=="contrast"?value:"\""+value+"\"";
            if (layout.Rows.TryGetValue(id,out row))
            {
                var match=Assignment.Match(lines[row]);
                string old=match.Groups[3].Value;
                if(old[0]=='\''||old[0]=='"'){
                    literal=old[0]+value+old[0];
                    prior[id]=old.Substring(1,old.Length-2);
                }
                lines[row]=match.Groups[1].Value+literal+match.Groups[4].Value;
            }
            else
            {
                if (!additions.ContainsKey(section)) additions[section]=new List<string>();
                additions[section].Add(key+" = "+literal);
            }
        }
        string cr=newline=="\r\n"?"\r":"";
        if(staged!=null && additions.Count==0)RemoveAddedTables(lines,layout);
        foreach(var a in additions.Where(k=>layout.Headers.ContainsKey(k.Key)).OrderByDescending(k=>layout.Headers[k.Key]))
        {
            int header=layout.Headers[a.Key];
            bool last=header==lines.Count-1;
            if(last) lines[header]+=cr;
            string ending=lines[header].EndsWith("\r",StringComparison.Ordinal)?"\r":"";
            lines.InsertRange(header+1,a.Value.Select((x,i)=>last&&i==a.Value.Count-1?x:x+ending));
        }
        string next=bom+String.Join("\n",lines.Where(l=>l!=null));
        // Without a terminal newline, removing the last row of a CRLF file
        // leaves the previous row's separator half-attached.
        if(next.EndsWith("\r",StringComparison.Ordinal))next=next.Substring(0,next.Length-1);
        var added=additions.Where(k=>!layout.Headers.ContainsKey(k.Key)).ToArray();
        int leading=0;
        foreach(var a in added)
        {
            if(next.Length>bom.Length){
                if(!next.EndsWith("\n",StringComparison.Ordinal)){next+=newline;if(a.Key==added[0].Key)leading++;}
                if(!next.EndsWith(newline+newline,StringComparison.Ordinal)){next+=newline;if(a.Key==added[0].Key)leading++;}
            }
            next+="["+a.Key+"]"+newline+String.Join(newline,a.Value);
            if(raw.Length==bom.Length || raw.EndsWith("\n",StringComparison.Ordinal)) next+=newline;
        }
        if(next==raw){wasPresent=exists;original=current;previous=ReadUndo();Reset();return;}
        var readback=Parse(next,new Layout());
        if(draft.Any(p=>p.Value!=original[p.Key] && readback[p.Key]!=p.Value)) throw Unsupported();
        if(Utf8.GetByteCount(next)>4*1024*1024)throw Unsupported();
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        string tmp=Path.Combine(Path.GetDirectoryName(path),".dragon-"+Guid.NewGuid().ToString("N")+".tmp");
        try
        {
            File.WriteAllBytes(tmp,Utf8.GetBytes(next));
            var record=UndoPatch(current,prior,readback,added.Select(a=>a.Key),leading);
            WithUndo(record,()=>ReplaceChecked(tmp,raw,next,exists));
            wasPresent=true;
            original=readback;
            Reset();
        }
        finally { if(File.Exists(tmp)) File.Delete(tmp); }
    }

    void ReplaceChecked(string tmp,string raw,string next,bool exists)
    {
        const string changed="客户端配置刚刚更新，请重新读取后再保存。";
        if(File.Exists(path)!=exists || Read()!=raw) throw new IOException(changed);
        if(!exists){File.Move(tmp,path);return;}

        // Another program can atomically rename its file over ours between
        // the last check and Replace. Check what was actually displaced.
        string displaced=tmp+".old";
        File.Replace(tmp,path,displaced);
        if(ReadFile(displaced)==raw){
            File.Delete(displaced);
            if(Read()!=next)throw new IOException(changed);
            return;
        }
        // Restore only while our candidate is still current. If the external
        // writer advanced again, retain its additional revision for recovery.
        if(Read()==next){
            File.Replace(displaced,path,tmp+".race");
            if(ReadFile(tmp+".race")==next){
                File.Delete(tmp+".race");
                throw new IOException(changed);
            }
            displaced=tmp+".race";
        }
        throw new IOException("客户端配置连续更新。已在配置目录保留冲突版本 "+Path.GetFileName(displaced)+"，请核对后重新读取。");
    }
}
