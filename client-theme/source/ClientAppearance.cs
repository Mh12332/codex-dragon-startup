using System;
using System.IO;
using Microsoft.Win32;

// Codex is the owner of the light/dark choice. The wallpaper, scheduled
// looks and .dragon imports must not carry a second, conflicting preference.
static class ClientAppearance
{
    internal static bool IsDark(string mode,bool fallback){
        if(mode=="dark")return true;
        if(mode=="light")return false;
        if(mode!="system")return fallback;
        try{
            object light=Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                "AppsUseLightTheme",null);
            if(light is int)return (int)light==0;
        }catch(System.Security.SecurityException){}
        catch(UnauthorizedAccessException){}
        catch(IOException){}
        return fallback;
    }

    // Reuse the tray's existing heartbeat. The configuration contents are
    // read on startup or on a file change only, never on every tray tick.
    internal sealed class Follow
    {
        readonly string file;
        DateTime modified,retryAt;
        long length=-1;
        string lastMode;
        internal Follow(string path){file=path;}
        internal string Mode{get{return lastMode;}}
        internal ClientColors Current {get;private set;}
        bool Unavailable(bool fallback){length=-1;lastMode=null;Current=null;return fallback;}
        internal bool Read(bool fallback){
            try{
                var info=new FileInfo(file);
                if(info.Exists && (info.Attributes & FileAttributes.ReparsePoint)!=0)return Unavailable(fallback);
                long size=info.Exists?info.Length:0;
                if(size>4*1024*1024)return Unavailable(fallback);
                var stamp=info.Exists?info.LastWriteTimeUtc:DateTime.MinValue;
                if(stamp!=modified || size!=length || (lastMode==null && DateTime.UtcNow>=retryAt)){
                    Current=new ClientColors(file);
                    modified=stamp;length=size;
                    lastMode=Current.Error==null?Current.Mode:null;
                    if(lastMode==null)retryAt=DateTime.UtcNow.AddMinutes(1);
                }
                return IsDark(lastMode,fallback);
            }catch(IOException){return Unavailable(fallback);}
            catch(UnauthorizedAccessException){return Unavailable(fallback);}
            catch(System.Security.SecurityException){return Unavailable(fallback);}
        }
    }
}

sealed partial class DragonStudio
{
    bool? comparisonMode;
    bool PreviewDark {get{return comparing?(comparisonMode??initial.DarkStudio):darkPreview;}}
    void SyncMode(){
        if(colors.Error==null)o.DarkStudio=ClientAppearance.IsDark(colors.Mode,o.DarkStudio);
        darkPreview=o.DarkStudio;
        comparing=false;
    }
    void ChooseMode(string mode){
        if(colors.Error!=null)throw new IOException("Codex 外观配置暂时无法编辑。请在「客户端配色」中重新读取。");
        colors.SetMode(mode);
        SyncMode();
    }
    void ToggleClientMode(bool dark){
        // Comparing is read-only, including the light/dark switch. Never
        // stage a client preference while inspecting the previous look.
        if(comparing){comparisonMode=dark;RebuildPreview();return;}
        ChooseMode(dark?"dark":"light");
        Build(page);
    }
    void ResetClientColors(bool reload){
        if(reload)colors.Reload();
        else colors.Reset();
        SyncMode();
        if(reload&&colors.Error==null)initial.DarkStudio=o.DarkStudio;
    }
    void CommitClientColors(){
        colors.Save();
        ColorsSaved=true;
        SyncMode();
        SyncClientModeRail();
        // Wallpaper storage is a separate transaction. If that write fails,
        // compare and undo must already use the newly committed Codex mode.
        initial.DarkStudio=o.DarkStudio;
    }
    string followWarning;
    // When another Codex window changes the theme, update only an untouched
    // colour draft. Never rebuild a read-only comparison or an active editor.
    internal void FollowClient(string mode,bool dark,ClientColors current=null){
        if(mode==null || showcase || comparing || libraryBusy || saving ||
            preview==null || preview.PlayingMovie ||
            System.Windows.Input.Keyboard.FocusedElement is System.Windows.Controls.TextBox)return;
        current=current??colors.ReadLatest();
        bool pending=colors.Dirty;
        string issue=colors.Missing(current)?"原来的 Codex 配置暂不可用，已保留当前预览。请确认文件位置。":
            pending && colors.HasExternalEdits(current)?"Codex 配色已更新 · 保留了当前草稿，可在客户端配色页重新读取":null;
        if(issue!=null){
            state.Text=followWarning=issue;
            state.ToolTip=issue;
            return;
        }
        if(followWarning!=null){
            bool visible=state.Text==followWarning;
            followWarning=null;
            if(visible)Refresh();
        }
        if(pending)return;
        if(!colors.Follow(current) && colors.Mode==mode && dark==o.DarkStudio)return;
        if(colors.Error!=null){Build(page);return;}
        SyncMode();
        initial.DarkStudio=o.DarkStudio;
        Build(page);
    }
    string PendingAppearance{
        get{
            if(!colors.ModeDirty)return "待保存 · 将同步修改 Codex 的个性化配色";
            return "待保存 · Codex 将切换到"+(colors.Mode=="system"?"跟随系统":colors.Mode=="dark"?"深色":"浅色");
        }
    }
}
