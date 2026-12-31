using System;
using System.IO;

// Only a read-only snapshot is shared with the menu. Never reuse an editor's
// palette draft or write a wallpaper, profile, or Windows preference here.
sealed class TrayAppearance
{
    readonly string file;
    ClientColors displayed;
    internal TrayAppearance(string file){this.file=file;}

    internal string Read(){
        var current=new ClientColors(file);
        if(current.Error!=null||displayed!=null&&displayed.Missing(current))return null;
        displayed=current;
        return current.Mode;
    }

    internal bool Save(string mode,bool draftPending){
        if(draftPending)
            throw new InvalidOperationException("外观中心有未保存的 Codex 配色或模式，请先保存或撤销草稿。");
        // The file can change while the submenu is open. Accept unrelated
        // changes but don't silently replace a new choice made in Codex.
        var current=new ClientColors(file);
        if(current.Error!=null)throw new InvalidDataException(current.Error);
        if(displayed!=null&&displayed.Missing(current))
            throw new IOException("原来的 Codex 配置暂不可用，请确认文件位置。");
        if(displayed!=null&&displayed.Mode!=current.Mode&&current.Mode!=mode)
            throw new IOException("Codex 刚刚更改了外观模式，请重新打开托盘菜单后选择。");
        current.SetMode(mode);
        bool changed=current.ModeDirty;
        current.Save();
        displayed=current;
        if(Read()!=mode)throw new IOException("未能确认 Codex 外观设置，请重新打开托盘菜单查看。");
        return changed;
    }
}

sealed partial class DragonStudio
{
    internal bool ClientAppearanceDraft { get { return colors.Dirty; } }
}
