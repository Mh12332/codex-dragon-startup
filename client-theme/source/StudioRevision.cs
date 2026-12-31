using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Interop;
using Opt=ChatWallpaper.Options;

sealed partial class ChatWallpaper
{
    // Link the previous wallpaper file to precisely this save. Never combine
    // an older colour undo with a newer, unrelated wallpaper transaction.
    static string Stamp(string text){
        if(text==null)return "empty";
        using(var sha=SHA256.Create())return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(text)));
    }
    internal string RevisionStamp{get{return Stamp(original);}}
    string Receipt{get{return settings+".last";}}
    internal void RecordRevision(string before,string palette){
        string temp=Receipt+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            Directory.CreateDirectory(Path.GetDirectoryName(settings));
            using(new FileStream(Receipt+".lock",FileMode.CreateNew,FileAccess.Write,FileShare.None,1,FileOptions.DeleteOnClose)){
                EnsureCurrent();
                File.WriteAllText(temp,String.Join("\n",new[]{RevisionStamp,before??"",palette??""}));
                if(File.Exists(Receipt)){RejectLink(Receipt);File.Replace(temp,Receipt,null);}
                else File.Move(temp,Receipt);
            }
        }catch(IOException){BackupStatus="设置已保存，无法建立联合撤销记录。";}
        catch(UnauthorizedAccessException){BackupStatus="设置已保存，无法建立联合撤销记录。";}
        finally{try{if(File.Exists(temp))File.Delete(temp);}catch(IOException){}catch(UnauthorizedAccessException){}}
    }
    internal Opt PreviousRevision(out string palette){
        EnsureCurrent();
        var parts=(Snapshot(Receipt)??"").Split('\n');
        if(parts.Length!=3||parts[0]!=RevisionStamp||parts[1]+parts[2]=="")
            throw new IOException("没有与当前设置匹配的撤销记录。可在诊断与维护中检查备份。");
        palette=parts[2];
        if(parts[1]=="")return null;
        string backup=parts[1]=="empty"?null:Snapshot(BackupFile);
        if(Stamp(backup)!=parts[1])throw new IOException("上一次外观备份已变化，无法安全撤销。");
        return Parse(backup,previous);
    }
}

sealed partial class DragonStudio
{
    static string PolicyName(string s){return s=="still"?"始终静读":s=="foreground"?"仅前台播放":"按主题";}
    static string OnOff(bool enabled){return enabled?"开":"关";}
    string[] DraftLines(){
        var result=new List<string>();
        if(ThemeChanged||ChangedReference){
            string k=LocalKey(o);
            string label=o.NativeLaunch?"原生外观":k==null?null:ThemeLabel(k);
            result.Add("主题    "+(label??"自定义外观")+(o.Enabled?"":" · 已关闭壁纸"));
            if(DayNight.Resolve(o,PreviewDark,k)!=o)result.Add("通用构图和阅读设置会保留，当前模式采用独立昼夜方案。");
            if(initial.Strength!=o.Strength||initial.Reading!=o.Reading||initial.ReadWidth!=o.ReadWidth)
                result.Add("可见度 "+o.Strength+"%    阅读保护 "+o.Reading+"%    宽度 "+o.ReadWidth+"%");
            if(initial.Zoom!=o.Zoom||initial.CropX!=o.CropX||initial.CropY!=o.CropY||initial.PortraitScale!=o.PortraitScale||initial.DuoFrame!=o.DuoFrame||initial.PortraitFrame!=o.PortraitFrame)
                result.Add("构图    "+(o.DuoFrame?"双人同框":o.PortraitFrame?"人物靠右":"全景")+"    缩放 "+o.Zoom+"%    位置 "+o.CropX+" / "+o.CropY);
            if(initial.StillWallpaper!=o.StillWallpaper)result.Add("壁纸播放    "+(o.StillWallpaper?"静读封面":"动态循环"));
            if(initial.SidebarMode!=o.SidebarMode||!initial.Sidebar.SamePicture(o.Sidebar)||initial.Frost!=o.Frost)
                result.Add("侧边栏    "+SidebarLabel(o));
            if(initial.Crown!=o.Crown||initial.CrownHue!=o.CrownHue||initial.Light!=o.Light||initial.TopLight!=o.TopLight)
                result.Add("顶栏    "+(o.TopLight==true?"亮度 "+o.Light+"%":"关闭"));
            if(initial.WorkspaceStyle!=o.WorkspaceStyle||initial.Motif!=o.Motif||initial.DecorIntensity!=o.DecorIntensity||
                initial.ComposerMotif!=o.ComposerMotif||initial.MessageMotif!=o.MessageMotif||initial.HeaderMotif!=o.HeaderMotif||initial.NavigationMotif!=o.NavigationMotif)
                result.Add("聊天装饰    "+(o.WorkspaceStyle=="off"?"关闭":o.WorkspaceStyle=="quiet"?"轻雾":"星辉")+"    浓度 "+o.DecorIntensity+"%");
            if(initial.IntroMode!=o.IntroMode||initial.FirstLight!=o.FirstLight||initial.AudioMode!=o.AudioMode||initial.Voice!=o.Voice||initial.Music!=o.Music||initial.Effects!=o.Effects)
                result.Add("启动    "+(o.IntroMode=="off"?"关闭 · 记住 ":"")+IntroFilms.Title(o.FirstLight)+"    "+
                    (o.AudioMode=="mute"?"静音":o.AudioMode=="music"?"音乐与音效":"全部音轨"));
            if(initial.Blur!=o.Blur||initial.Contain!=o.Contain||initial.FadeMode!=o.FadeMode||initial.FadeColor!=o.FadeColor||initial.Edge!=o.Edge)
                result.Add("画面    模糊 "+o.Blur+" px    边缘柔化 "+o.Edge+"%    "+(o.Contain?"完整显示":"铺满窗口"));
            if(initial.StyleComposer!=o.StyleComposer||initial.StyleMessages!=o.StyleMessages||initial.StyleNavigation!=o.StyleNavigation||initial.FocusFade!=o.FocusFade)
                result.Add("分区    消息 "+OnOff(o.StyleMessages)+"    输入框 "+OnOff(o.StyleComposer)+"    导航 "+OnOff(o.StyleNavigation)+"    输入淡化 "+OnOff(o.FocusFade));
            if(initial.Glint!=o.Glint||initial.PixelTrim!=o.PixelTrim)
                result.Add("细节    顶栏微光 "+OnOff(o.Glint)+"    像素边线 "+OnOff(o.PixelTrim));
            if(initial.Energy!=o.Energy)
                result.Add("性能    "+(o.Energy=="quality"?"画质优先":o.Energy=="auto"?"自动":"节能"));
            if(initial.OrbitOpacity!=o.OrbitOpacity||initial.ArtOpacity!=o.ArtOpacity||initial.ArtScale!=o.ArtScale)
                result.Add("侧栏    星轨 "+o.OrbitOpacity+"%    插画 "+o.ArtOpacity+"%    缩放 "+o.ArtScale+"%");
            if(initial.ThemeIntro!=o.ThemeIntro||initial.RepeatMinutes!=o.RepeatMinutes||initial.ShortenRepeats!=o.ShortenRepeats||initial.HoldMs!=o.HoldMs)
                result.Add("片头    保留旧版偏好，不影响当前影片时长");
            if(initial.RepairIcon!=o.RepairIcon||initial.NativeLaunch!=o.NativeLaunch)
                result.Add("启动入口    "+(o.NativeLaunch?"官方":"龙娘版")+"    图标修复 "+OnOff(o.RepairIcon));
        }
        if(o.Policy!=initial.Policy)result.Add("全局动态    "+PolicyName(initial.Policy)+" → "+PolicyName(o.Policy));
        if(o.LocalProfiles!=initial.LocalProfiles)result.Add("昼夜方案    更新本机的分时构图与阅读参数");
        if(o.FollowSidebar!=initial.FollowSidebar)
            result.Add("侧栏跟随主题    "+OnOff(o.FollowSidebar)+"  ·  仅本机");
        if(o.DisableAdaptiveMotion!=initial.DisableAdaptiveMotion)
            result.Add("自动模式    繁忙时暂停动效 "+OnOff(!o.DisableAdaptiveMotion)+"  ·  仅本机");
        if(o.BoostMuted!=initial.BoostMuted||o.CodeGuard!=initial.CodeGuard||o.LongRead!=initial.LongRead)
            result.Add("阅读    弱文字增强 "+OnOff(o.BoostMuted)+"    代码保护 "+OnOff(o.CodeGuard)+"    长读 "+OnOff(o.LongRead));
        if(TaskSettingsChanged)result.Add("任务中心 "+OnOff(o.TaskOverview)+"    桌面提醒 "+OnOff(o.TaskOverview&&o.TaskAlerts));
        if(AutomationDirty)result.Add("主题管家    更新收藏、历史或轮换计划");
        if(store.RecoveryPending)result.Add("保留损坏的原文件并恢复外观配置");
        if(colors.Dirty)result.AddRange(colors.Changes());
        return result.ToArray();
    }

    void StagePrevious(){
        if(Dirty||comparing||libraryBusy||showcase)throw new IOException("请先保存或撤销当前草稿，再载入上次修改。");
        string token;
        Opt back=store.PreviousRevision(out token);
        if(back!=null)ValidateRestoredLook(back);
        if(!String.IsNullOrEmpty(token)){
            colors.StagePaletteUndo(token);
            initial.DarkStudio=ClientAppearance.IsDark(colors.OriginalCopy().Mode,initial.DarkStudio);
        }
        if(back!=null){
            // Undo must never opt into monitoring without an explicit action.
            if(!initial.TaskOverview)back.TaskOverview=false;
            if(!initial.TaskAlerts)back.TaskAlerts=false;
            back.DarkStudio=initial.DarkStudio;
            ResetAutomation();
            var start=Plan;
            var previousPlan=ThemeAutomation.Unpack(back.LocalPlan);
            if(!previousPlan.Broken){plan=previousPlan;PlanChanged();}
            o=back;RememberSelection(o);
        }
        SyncMode();Build(0);
        LibraryStatus(Dirty?"已载入上次修改前的设置。检查草稿并保存后生效。":"未发现可自动还原的修改。如要重新启用任务监控，请手动打开。");
    }

    Window Sheet(string label,double width,double height){
        var w=new Window{Title="Codex Dragon  ·  "+label,Icon=Icon,ShowInTaskbar=false,
            Width=Math.Min(width,SystemParameters.WorkArea.Width),Height=Math.Min(height,SystemParameters.WorkArea.Height),
            MinWidth=Math.Min(540,SystemParameters.WorkArea.Width),MinHeight=Math.Min(420,SystemParameters.WorkArea.Height),
            WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=surface,Foreground=ink,
            FontFamily=FontFamily,FontSize=FontSize,UseLayoutRounding=true};
        if(IsVisible)w.Owner=this;
        foreach(var k in Resources.Keys)w.Resources[k]=Resources[k];
        w.SourceInitialized+=delegate{
            if(!Contrast){var h=new WindowInteropHelper(w).Handle;int night=o.DarkStudio?1:0;
                if(DwmSetWindowAttribute(h,20,ref night,4)!=0)DwmSetWindowAttribute(h,19,ref night,4);}
        };
        return w;
    }
    void ReviewChanges(){
        if(libraryBusy||comparing)return;
        var window=Sheet("保存与恢复",585,490);
        var root=new DockPanel{Margin=new Thickness(26,20,26,18)};
        var lines=DraftLines();
        if(lines.Length==0&&(Dirty||store.RecoveryPending))lines=new[]{"更新本机外观设置"};
        Add(root,Text(lines.Length==0?"保存与恢复":"本次修改",21),Dock.Top);
        var help=Text(lines.Length==0?"可载入上次保存前的设置。检查后再保存，随时可以取消。":
            "下面是将写入本机的修改。已存入主题库的副本单独保留。",13,true);
        help.Margin=new Thickness(0,3,0,17);Add(root,help,Dock.Top);
        var actions=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,14,0,0)};
        var cancel=Btn("返回编辑",()=>window.DialogResult=false);cancel.IsCancel=true;actions.Children.Add(cancel);
        if(!showcase){
            var accept=Btn(lines.Length==0?"载入上次修改前的设置":offline?"确认保存":"确认并应用",()=>window.DialogResult=true,true);
            actions.Children.Add(accept);
        }
        Add(root,actions,Dock.Bottom);
        var rows=new StackPanel();
        if(lines.Length==0){
            rows.Children.Add(Text("撤销保护",15));
            rows.Children.Add(Text("只载入与当前版本匹配的上一次保存。配色发生冲突或外观备份已变化时会停止。不会恢复已删除的主题文件，也不会自动开启任务监控。",13,true));
            rows.Children.Add(Text(store.BackupStatus,13,true));
        }
        foreach(var line in lines){
            var item=Text(line,13);item.LineHeight=21;
            rows.Children.Add(new Border{BorderBrush=edge,BorderThickness=new Thickness(0,0,0,1),Child=item,Padding=new Thickness(0,5,0,5)});
        }
        root.Children.Add(Card(new ScrollViewer{Content=rows,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},new Thickness(15,10,12,12)));
        window.Content=root;
        if(window.ShowDialog()==true){if(lines.Length==0)StagePrevious();else Commit();}
    }
}
