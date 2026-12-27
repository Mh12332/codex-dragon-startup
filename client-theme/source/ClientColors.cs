using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

// Only the two desktop chrome themes are editable. Never round-trip the rest
// of config.toml through a serializer or include it in .dragon exports.
sealed class ClientColors
{
    internal static readonly string[] Keys = { "accent", "surface", "ink", "diffAdded", "diffRemoved", "skill", "contrast", "accentSource" };
    static readonly string[][] Defaults = {
        new[] {"#A67DF2","#FFFFFF","#242424","#00A240","#BA2623","#924FF7","45","chatgpt"},
        new[] {"#A67DF2","#181818","#ECECEC","#40C977","#FA423E","#AD7BF9","60","chatgpt"}
    };
    static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);
    static readonly Regex Table = new Regex(@"^\s*\[\s*([A-Za-z0-9_.-]+)\s*\]\s*(?:#.*)?$");
    static readonly Regex Assignment = new Regex(@"^(\s*([A-Za-z0-9_]+)\s*=\s*)(""[^""]*""|'[^']*'|[0-9]+)(\s*(?:#.*)?)$");
    readonly string path;
    Dictionary<string,string> original, draft;
    readonly Dictionary<string,string> keys = new Dictionary<string,string>();
    public string Error { get; private set; }
    public string Mode { get; private set; }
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
        path = file;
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
        int n;
        if (key=="contrast") return Int32.TryParse(value,out n) && n>=0 && n<=100;
        if (key=="accentSource") return value=="chatgpt" || value=="custom";
        return Regex.IsMatch(value,@"^#[0-9a-fA-F]{6}$");
    }

    string Read()
    {
        if (!File.Exists(path)) return "";
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            throw new IOException("客户端配置是链接，已停用直接写入。");
        return Utf8.GetString(File.ReadAllBytes(path));
    }

    public void Reload()
    {
        Error = null;
        Mode = "system";
        try { original = Parse(Read(),null); }
        catch (Exception ex) { Error = ex.Message; original = Parse("",null); }
        Reset();
    }

    public void Reset() { draft = new Dictionary<string,string>(original); }
    internal ClientColors OriginalCopy()
    {
        var copy = (ClientColors)MemberwiseClone();
        copy.Reset();
        return copy;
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

    // A nested array item such as [1] is not a new table. Track only the
    // brackets outside single-line TOML strings and comments, never the data.
    static int ArrayDepth(string line,int depth)
    {
        char quote='\0';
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
            if(c=='"' || c=='\'') quote=c;
            else if(c=='[') depth++;
            else if(c==']' && --depth<0) throw Unsupported();
        }
        if(quote!='\0') throw Unsupported();
        return depth;
    }

    Dictionary<string,string> Parse(string raw, Layout layout)
    {
        if (raw.Contains("\"\"\"") || raw.Contains("'''"))
            throw new InvalidDataException("配置含多行字符串，请在 Codex 内调整配色。");
        var values = keys.ToDictionary(p=>p.Key,p=>(string)null);
        string section="";
        int depth=0;
        var lines = raw.TrimStart('\uFEFF').Split('\n');
        for(int i=0;i<lines.Length;i++)
        {
            string line=lines[i].TrimEnd('\r');
            if(depth>0)
            {
                depth=ArrayDepth(line,depth);
                continue;
            }
            if(line.TrimStart().StartsWith("["))
            {
                var header=Table.Match(line);
                section=header.Success ? header.Groups[1].Value : "";
                if(layout!=null && header.Success) {
                    if (section.StartsWith("desktop.appearance") && layout.Headers.ContainsKey(section)) throw Unsupported();
                    layout.Headers[section]=i;
                }
                if(!header.Success && line.Contains("appearance") && line.Contains("ChromeTheme")) throw Unsupported();
                continue;
            }
            if (line.TrimStart().StartsWith("#")) continue;
            if(line.IndexOf('[')>=0 || line.IndexOf(']')>=0) depth=ArrayDepth(line,0);
            // Never append a table to an inline table or a dotted key.
            // TOML allows whitespace around dots and quoted key segments.
            if (section=="" && Regex.IsMatch(line,@"^\s*['""]?desktop['""]?\s*=")) throw Unsupported();
            if ((section=="desktop" || section=="") &&
                Regex.IsMatch(line,@"^\s*(?:['""]?desktop['""]?\s*\.\s*)?['""]?appearance(Light|Dark)ChromeTheme\b"))
                throw Unsupported();
            if (!section.StartsWith("desktop.appearance") && section!="desktop") continue;
            var match = Assignment.Match(line);
            string key = match.Groups[2].Value;
            string id = section+"."+key;
            string v = match.Groups[3].Value.Trim('"','\'');
            if (id=="desktop.appearanceTheme" && layout==null) Mode = v;
            if (!keys.ContainsKey(id))
            {
                if (section.EndsWith("ChromeTheme") && Regex.IsMatch(line,@"^\s*['""]?semanticColors\b")) throw Unsupported();
                if ((section.EndsWith("ChromeTheme") || section.EndsWith(".semanticColors")) &&
                    Regex.IsMatch(line,@"^\s*['""]?(accent|surface|ink|skill|diffAdded|diffRemoved|accentSource|contrast)\b")) throw Unsupported();
                continue;
            }
            if (!Valid(key,v) || values[id]!=null) throw Unsupported();
            values[id]=v.StartsWith("#") ? v.ToUpperInvariant() : v;
            if (layout!=null) layout.Rows[id]=i;
        }
        if(depth!=0) throw Unsupported();
        return values;
    }

    static InvalidDataException Unsupported()
    {
        return new InvalidDataException("当前客户端配色结构无法安全编辑，请在 Codex 内调整。");
    }

    public void Save()
    {
        if (!Dirty) return;
        if (Error!=null) throw new InvalidDataException(Error);
        string raw=Read();
        var layout=new Layout();
        var current=Parse(raw,layout);
        string bom=raw.StartsWith("\uFEFF",StringComparison.Ordinal)?"\uFEFF":"";
        string newline=raw.Contains("\r\n")?"\r\n":"\n";
        var lines=raw.Substring(bom.Length).Split('\n').ToList();
        var additions=new Dictionary<string,List<string>>();
        foreach (var pair in draft)
        {
            string id=pair.Key;
            if (pair.Value==original[id] || pair.Value==current[id]) continue;
            if (current[id]!=original[id]) throw new IOException("客户端也修改了这个颜色。请重新读取配色后再保存。");
            string key=keys[id], section=id.Substring(0,id.LastIndexOf('.'));
            string literal=key=="contrast"?pair.Value:"\""+pair.Value.ToLowerInvariant()+"\"";
            int row;
            if (layout.Rows.TryGetValue(id,out row))
            {
                var match=Assignment.Match(lines[row]);
                lines[row]=match.Groups[1].Value+literal+match.Groups[4].Value;
            }
            else
            {
                if (!additions.ContainsKey(section)) additions[section]=new List<string>();
                additions[section].Add(key+" = "+literal);
            }
        }
        string cr=newline=="\r\n"?"\r":"";
        foreach(var a in additions.Where(k=>layout.Headers.ContainsKey(k.Key)).OrderByDescending(k=>layout.Headers[k.Key]))
        {
            int header=layout.Headers[a.Key];
            if(header==lines.Count-1) lines[header]+=cr;
            lines.InsertRange(header+1,a.Value.Select(x=>x+cr));
        }
        string next=bom+String.Join("\n",lines);
        foreach(var a in additions.Where(k=>!layout.Headers.ContainsKey(k.Key)))
        {
            if(next.Length>bom.Length && !next.EndsWith("\n")) next+=newline;
            next+=newline+"["+a.Key+"]"+newline+String.Join(newline,a.Value)+newline;
        }
        var readback=Parse(next,new Layout());
        if(draft.Any(p=>p.Value!=original[p.Key] && readback[p.Key]!=p.Value)) throw Unsupported();
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            File.WriteAllBytes(tmp,Utf8.GetBytes(next));
            if(Read()!=raw) throw new IOException("客户端配置刚刚更新，请再保存一次。");
            if(File.Exists(path)) File.Replace(tmp,path,null);
            else File.Move(tmp,path);
            original=readback;
            Reset();
        }
        finally { if(File.Exists(tmp)) File.Delete(tmp); }
    }
}
