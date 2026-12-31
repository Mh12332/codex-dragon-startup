using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

// Only synthetic files next to this test binary. Never discover a live profile.
static class ClientModeTests
{
    static int count;
    static void Check(bool ok,string name)
    {
        if(!ok)throw new Exception(name);
        ++count;
    }

    static void Write(string path,string value,bool bom=false)
    {
        File.WriteAllText(path,value,new UTF8Encoding(bom,true));
    }

    static string Read(string path)
    {
        // File.ReadAllText strips a UTF-8 signature. Check the bytes as well.
        return new UTF8Encoding(false,true).GetString(File.ReadAllBytes(path));
    }

    static void Lifecycle(string path)
    {
        var p=new ClientColors(path);
        Check(p.Error==null && p.Mode=="system" && !p.Dirty && !p.ModeDirty,"absent preference");
        p.SetMode("dark");
        var copy=p.OriginalCopy();
        Check(p.Mode=="dark" && p.ModeDirty && p.Dirty && copy.Mode=="system" && !copy.Dirty,"isolated comparison");
        copy.SetMode("light");
        Check(p.Mode=="dark" && copy.Mode=="light","comparison does not edit the draft");
        p.SetMode("system");
        p.Save();
        Check(!p.ModeDirty && !p.Dirty && !File.Exists(path),"undo to missing preference");
        p.SetMode("light");
        p.Reset();
        Check(!p.ModeDirty && !p.Dirty && p.Mode=="system","reset");
        p.SetMode("dark");
        p.Save();
        Check(Read(path)=="[desktop]\nappearanceTheme = \"dark\"\n","first save creates only appearance mode");
        Check(!p.ModeDirty && !p.Dirty && p.Mode=="dark" && p.OriginalCopy().Mode=="dark","saved baseline");
        p.SetMode("system");
        p.Save();
        Check(new ClientColors(path).Mode=="system" && Read(path).Contains("\"system\""),"explicit system");
        p.SetMode("dark");
        Write(path,"[desktop]\nappearanceTheme = 'light'\n");
        p.Reload();
        Check(p.Error==null && p.Mode=="light" && !p.ModeDirty && !p.Dirty,"reload discards draft");
        foreach(string bad in new string[]{null,"","Dark","auto","1","dark ","dark\n","dark\" # foreign"}){
            bool refused=false;
            try{p.SetMode(bad);}catch(ArgumentException){refused=true;}
            Check(refused && !p.Dirty && p.Mode=="light","invalid mode input");
        }
    }

    static void Preserve(string path)
    {
        foreach(string quote in new[]{"\"","'"})foreach(bool bom in new[]{true,false})
        foreach(string nl in new[]{"\r\n","\n"})foreach(string end in new[]{"",nl}){
            string original=String.Join(nl,new[]{
                "# 主题名 « moon »  \"\"\"  '''", "label = \"[desktop] # don't edit\"",
                "[desktop] # keep", "  appearanceTheme\t =  "+quote+"light"+quote+"   # current",
                "appearanceThemePreview = \"dark\"", "more = [{ label = ' ] ' }]", "",
                "[desktop.appearanceDarkChromeTheme]", "ink = \"#123456\" # keep",
                "[projects.'D:\\source']", "appearanceTheme = \"other\""
            })+end;
            Write(path,original,bom);
            var p=new ClientColors(path);
            Check(p.Error==null && p.Mode=="light","read comments, array and unrelated project");
            p.SetMode("dark");
            p.Save();
            string edited=original.Replace(quote+"light"+quote,quote+"dark"+quote);
            Check(Read(path)==(bom?"\uFEFF":"")+edited,"preserve BOM, quotes, whitespace, newline and comments");
            p.SetMode("light");
            p.Save();
            Check(Read(path)==(bom?"\uFEFF":"")+original,"reverse toggle byte-for-byte");
        }
        foreach(string raw in new[]{"[desktop]","[desktop] # at end","a=2\r\n[desktop]","a=2\n[desktop]\n",
                                   "[desktop]\n[other]\nvalue=1","[desktop.appearanceDarkChromeTheme]\nink = '#112233'",
                                   "[other]\r\nnote='unchanged'","[desktop]\nentries = [\n  [1,2],\n  [3]\n]\n"}){
            Write(path,raw,true);
            var p=new ClientColors(path);
            Check(p.Error==null && p.Mode=="system","implicit system");
            p.SetMode("light");p.SetMode("system");p.Save();
            Check(Read(path)=="\uFEFF"+raw,"do not append system preference");
            p.SetMode("light");p.Save();
            string result=Read(path);
            var reloaded=new ClientColors(path);
            Check(reloaded.Mode=="light" && reloaded.Error==null,"mode table placement");
            Check(result.StartsWith("\uFEFF",StringComparison.Ordinal) && result.EndsWith("\n")==raw.EndsWith("\n") &&
                !result.EndsWith("\r",StringComparison.Ordinal),"preserve terminal line ending");
            if(raw.Contains("\r\n"))Check(!result.Replace("\r\n","").Contains("\n"),"no bare LF");
            else Check(!result.Contains("\r"),"no added CR");
        }
    }

    static void Merge(string path)
    {
        const string initial="[desktop]\nappearanceTheme = 'light' # theme\n[desktop.appearanceDarkChromeTheme]\nink = '#010203'\n";
        Write(path,initial);
        var a=new ClientColors(path);
        var b=new ClientColors(path);
        a.SetMode("dark");
        b.Set(true,"ink","#ABCDEF");b.Save();
        a.Save();
        Check(a.Mode=="dark" && a.Get(true,"ink")=="#ABCDEF" && !a.Dirty,"merge another palette");
        Check(Read(path).Contains("appearanceTheme = 'dark' # theme") && Read(path).Contains("#abcdef"),"retain comment");
        b.Set(false,"surface","#112233");b.Save();
        Check(b.Mode=="dark" && b.Get(false,"surface")=="#112233","color-only save retains external mode");
        a.SetMode("light");a.Set(true,"surface","#223344");
        b.SetMode("system");b.Save();
        string before=Read(path);
        bool conflict=false;
        try{a.Save();}catch(IOException){conflict=true;}
        Check(conflict && a.ModeDirty && Read(path)==before,"no partial color write on conflicting mode");
        a.Reload();
        a.SetMode("light");a.Set(true,"ink","#554433");
        b.Set(true,"ink","#404040");b.Save();
        before=Read(path);conflict=false;
        try{a.Save();}catch(IOException){conflict=true;}
        Check(conflict && Read(path)==before,"no partial mode write on conflicting color");
        a.Reload();a.SetMode("light");a.Set(false,"skill","#101020");
        File.AppendAllText(path,"\n[other]\nversion=7\n");
        a.Save();
        var current=new ClientColors(path);
        Check(current.Mode=="light" && current.Get(false,"skill")=="#101020" &&
            Read(path).Contains("version=7") && !current.Dirty,"atomic save of both changes");
        current.SetMode("dark");a.SetMode("dark");a.Save();
        var stamp=new DateTime(2023,6,7,8,9,10,DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(path,stamp);
        current.Save();
        Check(!current.Dirty && File.GetLastWriteTimeUtc(path)==stamp,"already applied externally");
        current.SetMode("light");current.SetMode("dark");
        current.Set(false,"accent","#abc123");
        Check(current.Dirty && !current.ModeDirty,"palette and mode have independent dirty state");
        current.Save();
        Check(new ClientColors(path).Get(false,"accentSource")=="custom","accent source preserved");
    }

    static void Reject(string path)
    {
        foreach(string text in new[]{
            "desktop = { appearanceTheme = 'dark' }","desktop.settings = 1","'desktop' . 'appearanceTheme' = 'dark'",
            "\"desktop\".\"appearanceTheme\" = 'dark'","\"d\\u0065sktop\".appearanceTheme = 'dark'",
            "['desktop']\nappearanceTheme='dark'","[[desktop]]\nappearanceTheme='light'",
            "[ \"desktop\" ]\nappearanceTheme='dark'","[\"d\\u0065sktop\"]\nappearanceTheme='dark'",
            "[desktop.appearanceTheme]\nname=1","[desktop . appearanceTheme]","[desktop.appearanceTheme.a]",
            "[desktop]\n[desktop]","[desktop]\nappearanceTheme='system'\nappearanceTheme='light'",
            "[desktop]\n'appearanceTheme'='dark'", "[desktop]\n\"appearanceTheme\" = \"system\"",
            "[desktop]\n\"appearance\\u0054heme\"='dark'", "[desktop]\nappearanceTheme.mode='dark'",
            "[desktop]\nappearanceTheme = { mode='dark' }", "[desktop]\nappearanceTheme = true",
            "[desktop]\nappearanceTheme = [ 'dark' ]", "[desktop]\nappearanceTheme = 'auto'",
            "[desktop]\nappearanceTheme = \"'dark'\"", "[desktop]\nappearanceTheme = '\"system\"'",
            "[desktop]\nappearanceTheme = 'Light'", "[desktop]\nappearanceTheme = 'dark' extra",
            "[desktop]\nappearanceTheme = 1","[desktop]\nappearanceTheme = \"\"",
            "[desktop]\nappearanceTheme = \"\"\"dark\"\"\"", "note='''\n[desktop]\n'''",
            "[desktop]\nother={\nappearanceTheme='dark'\n}","[desktop]\nother=[",
            "other=0\r[desktop]\rappearanceTheme='light'","[desktop]\r\nappearanceTheme='light'\r",
            "[desktop.appearanceLightChromeTheme]\n\"\\u0061ccent\" = '#102030'",
            "[desktop.appearanceLightChromeTheme]\n\"semantic\\u0043olors\" = {skill='#112233'}",
            "[desktop.appearanceDarkChromeTheme.semanticColors]\n\"\\u0073kill\" = '#102030'",
            "[desktop.appearanceLightChromeTheme.ink]\nfield = 3",
            "[desktop.appearanceDarkChromeTheme.semanticColors.diffRemoved.palette]\nfield = 3",
            "[desktop.appearanceLightChromeTheme]\nink.local = 3",
            "[desktop]\n\"appearance\\u004CightChromeTheme\" = {ink='#112233'}",
            "\uFEFF[desktop]\nappearanceTheme='light'"
        }){
            Write(path,text,true);
            var p=new ClientColors(path);
            Check(p.Error!=null,"unrecognized unsafe structure: "+text);
            p.SetMode("dark");
            bool refused=false;
            try{p.Save();}catch(InvalidDataException){refused=true;}
            Check(refused && Read(path)=="\uFEFF"+text,"unsafe write");
        }
        Write(path,"[desktop]\nappearanceTheme='light'");
        var late=new ClientColors(path);
        late.SetMode("dark");
        Write(path,"[desktop]\n'appearanceTheme' = 'system'");
        bool guarded=false;
        try{late.Save();}catch(InvalidDataException){guarded=true;}
        Check(guarded && Read(path)=="[desktop]\n'appearanceTheme' = 'system'","revalidate just before save");
        File.WriteAllBytes(path,new byte[]{0xC0,0x80});
        late.Reload();
        Check(late.Error!=null,"malformed UTF-8");
        Write(path,"[desktop]\nappearanceTheme='light'");
        late.Reload();
        Check(late.Error==null && !late.Dirty && late.Mode=="light","reload after repair");
    }

    static void ParallelEditors(string path)
    {
        const string raw="[desktop]\nappearanceTheme='light'\n[desktop.appearanceDarkChromeTheme]\nink='#010203'\n";
        for(int i=0;i<8;i++){
            Write(path,raw);
            var a=new ClientColors(path);
            var b=new ClientColors(Path.Combine(Path.GetDirectoryName(path),".",Path.GetFileName(path)));
            a.SetMode("dark");b.Set(true,"ink","#ABCDEF");
            using(var barrier=new Barrier(2)){
                var x=Task.Run(()=>{barrier.SignalAndWait();a.Save();});
                var y=Task.Run(()=>{barrier.SignalAndWait();b.Save();});
                Task.WaitAll(x,y);
            }
            var disk=new ClientColors(path);
            Check(!a.Dirty&&!b.Dirty && disk.Mode=="dark"&&disk.Get(true,"ink")=="#ABCDEF",
                  "synchronized concurrent edits both persist");
        }
    }
    static void UndoAndFollow(string path)
    {
        string folder=Path.Combine(Path.GetDirectoryName(path),"colors-"+Guid.NewGuid().ToString("N").Substring(0,8));
        Directory.CreateDirectory(folder);
        try {
            const string raw="# private comment\r\n[desktop]\r\nappearanceTheme = 'light' # mode\r\n"+
                "[desktop.appearanceLightChromeTheme]\r\nink = '#112233'\r\n[other]\r\nprivateKey='not for history'\r\n";
            Write(path,raw,true);
            var a=new ClientColors(path,folder);
            Check(a.Changes().Length==0 && !a.CanUndoPalette && a.UndoToken==null,"new profile");
            var b=new ClientColors(path);
            b.Set(false,"ink","#008080");b.Save();
            Check(a.Follow(b)&&a.Get(false,"ink")=="#008080" && !a.Dirty && !a.Follow(b),"same mode external palette");
            Check(a.OriginalCopy().Get(false,"ink")=="#008080","comparison updated");
            a.SetMode("dark");
            b.Set(true,"skill","#556677");b.Save();
            Check(!a.Follow(b)&&a.Mode=="dark"&&a.HasExternalEdits(b),"external draft protection");
            a.Set(false,"accent","#446688");a.Set(false,"ink","#336699");
            var preview=a.Changes();
            Check(preview.Length==4 && preview[0].Contains("浅色") && preview[0].Contains("深色") &&
                preview.Any(x=>x.Contains("#446688")) && !preview.Any(x=>x.Contains("private")),"changed fields and nothing else");
            a.Save();
            string token=a.UndoToken;
            Check(a.CanUndoPalette&&token!=null&&a.CommittedUndoToken==token,"committed identity");
            var undoFile=Directory.GetFiles(folder).Single();
            string history=Read(undoFile);
            Check(!history.Contains("private")&&!history.Contains("not for history")&&!history.Contains("skill")&&
                !history.Contains(path),"only touched appearance keys persisted");
            var reopening=new ClientColors(path,folder);
            string unmodified=Read(path);
            Check(reopening.CanUndoPalette&&reopening.UndoToken==token,"undo after reopening");
            reopening.Set(true,"contrast","82");
            bool conflict=false;
            try {reopening.StagePaletteUndo();}catch(IOException){conflict=true;}
            Check(conflict&&reopening.Get(true,"contrast")=="82" && Read(path)==unmodified,"undo does not erase drafts");
            reopening.Reset();
            var another=new ClientColors(path);
            another.Set(true,"skill","#444455");another.Save();
            File.AppendAllText(path,"# external later\r\n");
            unmodified=Read(path);
            reopening.StagePaletteUndo(token);
            Check(reopening.Dirty && reopening.Mode=="light" && reopening.Get(false,"ink")=="#008080" &&
                reopening.Get(false,"accentSource")=="chatgpt" && reopening.Get(true,"skill")=="#444455" &&
                Read(path)==unmodified,"undo stages changed fields only");
            reopening.Save();
            string restored=Read(path);
            Check(!restored.Contains("accent") && restored.Contains("#444455") && restored.Contains("privateKey") &&
                restored.Contains("# external later")&&restored.StartsWith("\uFEFF",StringComparison.Ordinal) &&
                !restored.Replace("\r\n","").Contains("\n"),"remove newly added keys and preserve unrelated edits");
            Check(reopening.CanUndoPalette&&reopening.UndoToken!=token,"independent undo identity");
            conflict=false;
            try{reopening.StagePaletteUndo(token);}catch(IOException){conflict=true;}
            Check(conflict&&!reopening.Dirty&&Read(path)==restored,"older combined revision cannot use a new undo record");
            var external=new ClientColors(path);
            external.Set(false,"ink","#FEDCBA");external.Save();
            conflict=false;
            try{reopening.StagePaletteUndo();}catch(IOException){conflict=true;}
            Check(conflict&&!reopening.Dirty&&new ClientColors(path).Get(false,"ink")=="#FEDCBA","undo detects external overlap");
            external.Set(false,"ink","#008080");external.Save();
            reopening.StagePaletteUndo();
            external.Set(false,"ink","#123456");external.Save();
            unmodified=Read(path);conflict=false;
            try{reopening.Save();}catch(IOException){conflict=true;}
            Check(conflict&&reopening.Dirty&&Read(path)==unmodified,"undo rechecks just before commit");
            Write(undoFile,"{broken");
            reopening.Reload();
            Check(!reopening.CanUndoPalette&&reopening.Error==null,"bad undo point cannot disable valid palette");
            Write(path,"");a=new ClientColors(path,folder);
            a.SetMode("dark");a.Set(true,"surface","#001122");a.Save();
            a.StagePaletteUndo();a.Save();
            var empty=new ClientColors(path);
            Check(empty.Mode=="system" && !Read(path).Contains("appearanceTheme") && !Read(path).Contains("surface") &&
                empty.Error==null,"restore implicit system and absent palette");
            const string finalHeader="[other]\r\nprivate='untouched'\r\n[desktop]";
            Write(path,finalHeader,true);
            a.Reload();a.SetMode("dark");a.Save();a.StagePaletteUndo();a.Save();
            Check(Read(path)=="\uFEFF"+finalHeader, "undo inserted key after final CRLF header without terminal newline");
            bool invalid=false;
            try{a.Set(false,"contrast","007");}catch(ArgumentException){invalid=true;}
            Check(invalid&&!a.Dirty,"invalid TOML integer rejected");
        } finally {
            foreach(var file in Directory.EnumerateFiles(folder))File.Delete(file);
            Directory.Delete(folder);
        }
    }

    static void Editor(string root)
    {
        string folder=Path.Combine(root,"palette-"+Guid.NewGuid().ToString("N").Substring(0,8));
        Directory.CreateDirectory(folder);
        try {
            string file=Path.Combine(folder,"test.toml");
            Write(file,"[desktop]\nappearanceTheme='light'\n[desktop.appearanceLightChromeTheme]\nink='#123456'\n");
            var store=new ChatWallpaper(folder,DragonContext.StillPath);
            var initial=store.Read(new DragonContext.Preferences());
            initial.Enabled=false;initial.IntroMode="off";
            store.Save(initial);
            var colors=new ClientColors(file,folder);
            var editor=new DragonStudio(store,initial,()=>"离屏测试",(h,o)=>{},colors);
            editor.CheckPaletteCommit(file,folder,Check);
            Check(editor.ColorsSaved && editor.Result!=null && editor.Result.Enabled && editor.Result.DarkStudio,"retry complete");
            string token;var prior=store.PreviousRevision(out token);
            Check(prior!=null && !prior.Enabled && token==colors.CommittedUndoToken && token!=null,"retry pairs wallpaper and first color save");
            var other=new ClientColors(file);
            other.Set(true,"skill","#ADA3BC");other.Save();
            var reopen=new DragonStudio(store,editor.Result,()=>"离屏测试",(h,o)=>{},new ClientColors(file,folder));
            reopen.CheckPaletteRestore(file,Check);
            var disk=new ClientColors(file);
            Check(disk.Mode=="light" && disk.Get(true,"skill")=="#ADA3BC" &&
                !store.Read(new DragonContext.Preferences()).Enabled,"combined undo preserves unrelated later edits");
        } finally {
            foreach(var file in Directory.EnumerateFiles(folder))File.Delete(file);
            Directory.Delete(folder);
        }
    }
    static void RecoveryEdges(string path)
    {
        var folder=Path.Combine(Path.GetDirectoryName(path),"journal-"+Guid.NewGuid().ToString("N").Substring(0,8));
        Directory.CreateDirectory(folder);
        try {
            const string sample="# Keep this\r\n[desktop]\r\nappearanceTheme='light'\r\n[other]\r\nvalue=5\r\n";
            Write(path,sample);
            var palette=new ClientColors(path,folder);
            palette.SetMode("dark");palette.Save();
            string token=palette.CommittedUndoToken;
            string journal=Directory.EnumerateFiles(folder).Single();
            string valid=Read(journal);
            string corrupt=valid.Replace("\"light\"","{\"invalid\":1}");
            Write(journal,corrupt);
            var fresh=new ClientColors(path,folder);
            Check(valid!=corrupt && fresh.Error==null && !fresh.CanUndoPalette && fresh.Mode=="dark",
                "bad nested undo object cannot break opening a valid profile");
            Write(journal,valid);
            fresh.Reload();
            Check(fresh.CanUndoPalette && fresh.UndoToken==token,"journal repair recognized");
            palette.Set(false,"ink","#112233");
            bool failed=false;
            using(new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)){
                try{palette.Save();}catch(IOException){failed=true;}
            }
            Check(failed && palette.Dirty && token==palette.CommittedUndoToken && Read(journal)==valid,
                "unsuccessful retry keeps the previous receipt and journal");
            palette.Reset();
            palette.SetMode("light");
            var external=new ClientColors(path);
            external.SetMode("system");external.Save();
            failed=false;
            try{palette.Save();}catch(IOException){failed=true;}
            Check(failed&&palette.CommittedUndoToken==token&&Read(journal)==valid,
                "concurrent mode conflict cannot erase the previous commit identity");
            Write(path,sample);
            palette.Reload();
            string away=Path.Combine(folder,"moved.toml");
            File.Move(path,away);
            var absent=palette.ReadLatest();
            Check(palette.Missing(absent)&&!palette.Follow(absent)&&palette.Mode=="light",
                "lost file does not clear a clean editor's baseline");
            palette.Set(true,"skill","#ABCDEF");failed=false;
            try{palette.Save();}catch(IOException){failed=true;}
            Check(failed&&palette.Dirty&&!File.Exists(path)&&Read(away)==sample&&Read(journal)==valid,
                "do not recreate a moved profile with a fragment of the original");
            File.Move(away,path);
            palette.Save();
            Check(new ClientColors(path).Get(true,"skill")=="#ABCDEF"&&Read(path).Contains("value=5"),
                "retry merges into restored profile");

            foreach(string nl in new[]{"\r\n","\n"})foreach(string tail in new[]{"",nl,nl+nl}){
                string original="[desktop.appearanceLightChromeTheme]"+nl+"ink = '#aAbBcC' # original"+tail;
                Write(path,original,true);
                palette.Reload();
                palette.SetMode("dark");palette.Set(false,"ink","#DDCCBB");
                palette.Set(true,"skill","#123456");palette.Set(true,"surface","#151627");palette.Save();
                var undo=new ClientColors(path,folder);
                undo.StagePaletteUndo();undo.Save();
                Check(Read(path)=="\uFEFF"+original,"undo preserves quote style, hex spelling, newlines and removes generated tables");
            }
            Write(path,"[desktop]\nappearanceTheme='light'\n");
            palette.Reload();palette.Set(true,"ink","#665544");palette.Save();
            File.AppendAllText(path,"surface = '#202020' # later edit\n");
            palette.StagePaletteUndo();palette.Save();
            Check(Read(path).Contains("[desktop.appearanceDarkChromeTheme]") &&
                Read(path).Contains("surface = '#202020' # later edit") && !Read(path).Contains("ink ="),
                "never strip a generated section containing later user edits");
        }finally{
            foreach(var file in Directory.EnumerateFiles(folder))File.Delete(file);
            Directory.Delete(folder);
        }
    }
    [STAThread] static void Main()
    {
        string directory=AppDomain.CurrentDomain.BaseDirectory;
        string path=Path.Combine(directory,"client-mode-"+Guid.NewGuid().ToString("N")+".toml");
        try{
            Lifecycle(path);
            Preserve(path);
            Merge(path);
            Reject(path);
            ParallelEditors(path);
            UndoAndFollow(path);
            RecoveryEdges(path);
            Editor(directory);
            Check(!Directory.EnumerateFiles(directory,Path.GetFileName(path)+".*.tmp").Any(),"no temporary files");
            Console.WriteLine("PASS "+count+" desktop appearance mode, palette, conflict and TOML preservation checks");
        }finally{if(File.Exists(path))File.Delete(path);}
    }
}

// Build the real editor offscreen. Never call Show, open a live profile,
// signal the native tray or route a click through a modal confirmation.
sealed partial class DragonStudio
{
    internal void CheckPaletteCommit(string file,string folder,Action<bool,string> check)
    {
        Build(7);
        var before=File.ReadAllText(file);
        Action<int> press=i=>clientModeButtons[i].RaiseEvent(
            new System.Windows.RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
        check(!colors.ModeDirty && clientModeState.Text=="当前浅色" && !save.IsEnabled,"rail starts on saved mode");
        press(0);
        check(colors.Mode=="system" && colors.ModeDirty && clientModeState.Text=="待保存" && save.IsEnabled &&
            File.ReadAllText(file)==before,"system choice stays a draft even when matching current tone");
        ToggleCompare();
        press(2);
        check(!nightToggle.IsEnabled && !clientModeButtons[2].IsEnabled && colors.Mode=="system" &&
            !save.IsEnabled && clientModeState.Text=="原样","comparison cannot stage a different rail mode");
        ToggleCompare();
        compactRail=true;
        Adapt(875,550);
        check(System.Windows.Controls.Grid.GetRow(clientModeButtons[2])==2,"compact rail still exposes all modes");
        press(1);
        check(!colors.Dirty && !o.DarkStudio && !save.IsEnabled && File.ReadAllText(file)==before,
            "return to saved light with no write");
        compactRail=false;
        Adapt(875,550);
        var poll=new ClientAppearance.Follow(file);
        check(!poll.Read(true),"initial mode read");
        File.Move(file,file+".moved");
        try{
            FollowClient("system",true,new ClientColors(file));
            check(state.Text.Contains("暂不可用") && colors.Mode=="light" && !o.DarkStudio,"transient profile loss preserves editor");
        }finally{File.Move(file+".moved",file);}
        FollowClient("light",false,new ClientColors(file));
        check(!state.Text.Contains("暂不可用") && !colors.Dirty,"transient profile alert clears after recovery");
        var other=new ClientColors(file);
        other.Set(false,"ink","#565656");other.Save();
        File.SetLastWriteTimeUtc(file,new DateTime(2024,5,6,7,8,9,DateTimeKind.Utc));
        bool dark=poll.Read(true);
        FollowClient(poll.Mode,dark,poll.Current);
        check(colors.Get(false,"ink")=="#565656" && !colors.Dirty && !save.IsEnabled,"editor follows same-mode color changes");
        press(2);
        check(colors.Mode=="dark" && o.DarkStudio && new ClientColors(file).Mode=="light","dark button stages only");
        o.Enabled=true;o.Strength=54;Build(7);
        ToggleCompare();
        check(!preview.Dark && preview.Palette.Get(false,"ink")=="#565656","comparison uses updated original colors");
        ToggleCompare();
        string held=Path.Combine(folder,"chat-wallpaper.json.lock");
        bool partial=false;
        using(new FileStream(held,FileMode.CreateNew,FileAccess.Write,FileShare.None,1,FileOptions.DeleteOnClose)){
            try{Commit();}catch(IOException ex){partial=ex.Message.Contains("Codex 外观已保存");}
        }
        check(partial && ColorsSaved && initial.DarkStudio && o.DarkStudio && !colors.Dirty && Dirty && clientModeState.Text=="当前深色" &&
            new ClientColors(file).Mode=="dark","partial commit advances saved mode only");
        ToggleCompare();
        check(preview.Dark&&preview.Palette.Mode=="dark" && !preview.Value.Enabled,"saved dark baseline and unsaved wallpaper");
        ToggleCompare();
        ResetClientColors(false);
        check(initial.DarkStudio && o.DarkStudio,"color reset after partial commit preserves dark baseline");
        Commit();
    }
    internal void CheckPaletteRestore(string file,Action<bool,string> check)
    {
        StagePrevious();
        check(colors.Mode=="light" && colors.Dirty && !o.Enabled && !o.DarkStudio &&
            new ClientColors(file).Mode=="dark","combined restore remains a draft");
        Commit();
    }
}
