using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;
using Entry = ThemeLibrary.Entry;

sealed partial class DragonStudio
{
    bool libraryBusy;
    internal bool LibraryRulesRemoved { get; private set; }
    ChatWallpaper.Options previewDraft;
    string previewName;
    enum ThemePrompt { Import, Save, Rename, Delete }
    Action<Window, Window> showThemeDialog = (owner, prompt) => { prompt.Owner = owner; prompt.ShowDialog(); };
    // Startup, power and sound edits are saved, but leave the wallpaper identity
    // (and therefore the user's independent light/dark pair) intact.
    bool MatchesSavedTheme { get { return selectedSnapshot!=null && selectedSnapshot.SameAs(o,false,includeRuntime:false); } }
    string CurrentLibraryId { get { return MatchesSavedTheme ? activeLibraryId : null; } }

    void ValidateRestoredLook(ChatWallpaper.Options restored){
        foreach(var file in new[]{restored.Image,restored.Sidebar.Image})
            if(!String.IsNullOrEmpty(file))ThemeFile.Validate(file);
        // A stale or temporarily unreadable shelf cannot establish deletion.
        // Check before changing the editor draft or the client's palette.
        if(restored.LibraryId!=null&&!Array.Exists(store.Library.StableList(),e=>e.Id==restored.LibraryId))
            restored.LibraryId=null;
    }

    void LibraryStatus(string text, bool error = false)
    {
        state.Text = text;
        state.ToolTip = text;
        state.Foreground = error ? NoticeBrush : link;
        if(expanded && footerTip!=null) {
            footerTip.Text=text+"   ·   Esc 返回编辑";
            footerTip.ToolTip=text;
            footerTip.Foreground=state.Foreground;
        }
    }

    Brush NoticeBrush { get { return Contrast ? ink : B(o.DarkStudio ? "#FFACAE" : "#B32535"); } }

    // Always return to this window's dispatcher, even when called directly
    // from a WinForms tray handler without a WPF synchronization context.
    void RunLibrary<T>(string statusText, Func<T> work, Action<T> done)
    {
        if (libraryBusy) return;
        var root = (UIElement)Content;
        libraryBusy = true;
        root.IsEnabled = false;
        LibraryStatus(statusText);
        Dispatcher.BeginInvoke(new Action(async delegate {
            try
            {
                T result;
                try { result = await Task.Run(work); }
                finally { libraryBusy = false; root.IsEnabled = true; }
                done(result);
            }
            catch (Exception ex)
            {
                LibraryStatus(ex is IOException || ex is UnauthorizedAccessException ?
                    ex.Message : "无法读取该主题，请检查文件是否完整或版本是否兼容。", true);
            }
        }));
    }

    void Import()
    {
        if (showcase || libraryBusy) return;
        var picker = new OpenFileDialog { Title = "导入主题", Filter = "龙娘主题 (*.dragon)|*.dragon" };
        if (picker.ShowDialog(this) == true) ImportTheme(picker.FileName);
    }

    internal void ImportTheme(string path)
    {
        if (showcase || libraryBusy) return;
        if (!String.Equals(Path.GetExtension(path), ".dragon", StringComparison.OrdinalIgnoreCase))
        {
            LibraryStatus("请选择 .dragon 主题文件。", true);
            return;
        }
        string name = Path.GetFileNameWithoutExtension(path).Trim();
        if (name.Length > 40) name = name.Substring(0, Char.IsHighSurrogate(name[39]) ? 39 : 40);
        RunLibrary("正在读取主题…", () => ThemeFile.Prepare(path), prepared => {
            Refresh();
            ChatWallpaper.Options draft = null;
            // A null name requests a preview. A rejected library name must not
            // leave a permanent wallpaper copy if the user cancels the retry.
            ThemeDialog(ThemePrompt.Import, name, n => {
                Entry stored = null;
                try
                {
                    draft = prepared.Install(store, media => {
                        if (n != null) stored = store.Library.Save(n, media);
                    });
                }
                catch { if (stored == null) throw; }
                return stored;
            }, (saved, title) => {
                if (draft == null)
                {
                    RefreshShelf("已存入我的主题。暂时无法写入壁纸缓存，请稍后重新载入。");
                    return;
                }
                o = WithLocalTaskOptions(draft);
                if (saved != null) LibraryUpdated(saved.Id, "已存入我的主题。选择「保存并应用」即可启用。");
                else
                {
                    previewDraft = draft;
                    previewName = title;
                    const string message = "已载入预览，尚未存入我的主题。";
                    LibraryUpdated(null, message);
                    if (!expanded) TogglePreview();
                    LibraryStatus(message);
                }
            });
        });
    }

    void SaveAsTheme()
    {
        if (showcase || libraryBusy) return;
        var draft = Copy(o);
        string name = ReferenceEquals(o, previewDraft) && !String.IsNullOrWhiteSpace(previewName) ? previewName : "自定义主题";
        ThemeDialog(ThemePrompt.Save, name, n => store.Library.Save(n, draft), (saved, title) => {
            previewDraft = null;
            LibraryUpdated(saved.Id, "已存入我的主题，当前设置未更改。");
        });
    }

    // Metadata operations don't replace the draft. Keep its original
    // selection so returning a slider to its old value restores the name.
    // Home rereads the shelf and detaches a deleted selection.
    void RefreshShelf(string message)
    {
        expanded = false;
        showLibrary = true;
        Build(0);
        LibraryStatus(message);
    }

    void RenameTheme(Entry item)
    {
        ThemeDialog(ThemePrompt.Rename, item.Name, n => store.Library.Rename(item, n),
            (saved, title) => RefreshShelf("主题已重命名。"));
    }

    void DeleteTheme(Entry item)
    {
        string key="#"+item.Id;
        bool hasProfile=DayNight.Has(o.LocalProfiles,key);
        // Prepare before deletion, assign only after confirmed shelf success.
        // A cancelled or rejected operation leaves all local profiles intact.
        string remaining=hasProfile?DayNight.Write(o.LocalProfiles,key,null,null):null;
        var targets=entries;
        ThemeDialog(ThemePrompt.Delete, item.Name, replacement => {
            Entry target=null;
            if(ThemeAutomation.UserKey(replacement)){
                target=Array.Find(targets,e=>"#"+e.Id==replacement);
                if(target==null)throw new IOException("替换主题暂不可用，请重新选择。");
                var draft=store.Library.Load(target);
                if(draft.NativeLaunch||!draft.NeedsSession)throw new IOException("请选择可用于自动切换的聊天主题。");
            }
            store.Library.Delete(item,target);
            return item;
        },(saved,replacement)=>{
            bool changed=Plan.References(key,hasProfile);
            // A recents-only link is hidden by the shelf filter and dropped
            // on the next normal save. It must not turn deletion into an edit.
            if(changed){Plan.Retire(key,replacement);PlanChanged();}
            if(hasProfile)o.LocalProfiles=remaining;
            visits.Remove(key);
            if(projectSelection==key)projectSelection=replacement;
            if(ThemeAutomation.Unpack(initial.LocalPlan).References(key,false))LibraryRulesRemoved=true;
            string message=replacement!=null?"已删除副本，已换绑到「"+ThemeLabel(replacement)+"」。":
                changed?"已删除副本并清理关联。":"已从我的主题中删除副本。";
            if(hasProfile)message+="保存后移除此副本的昼夜方案。";
            else if(changed&&AutomationDirty)message+="保存后计划生效。";
            RefreshShelf(message);
        },key,hasProfile);
    }

    void LoadTheme(Entry item)
    {
        if (showcase || libraryBusy) return;
        RunLibrary("正在载入主题…", () => store.Library.Load(item), draft => {
            o = WithLocalTaskOptions(draft);
            LibraryUpdated(item.Id, "已载入预览。选择「保存并应用」即可启用。");
        });
    }

    void Export()
    {
        if (libraryBusy) return;
        var picker = new SaveFileDialog { Title = "导出主题", FileName = "龙娘主题",
            DefaultExt = ".dragon", Filter = "龙娘主题 (*.dragon)|*.dragon" };
        if (picker.ShowDialog(this) != true) return;
        var draft = Copy(o);
        string path = picker.FileName;
        RunLibrary("正在导出主题…", () => { ThemeFile.Write(path, draft); return true; },
            ok => LibraryStatus("主题已导出。"));
    }

    // The shelf operation is immediate. Keep schedule edits in the ordinary
    // draft so changing a binding cannot implicitly save an unfinished look.
    Func<string> RemovalOptions(Window dialog,StackPanel body,string key)
    {
        if(Plan.Broken){
            body.Children.Add(Text("暂时无法核对计划。删除只移除副本，计划文件会保留。",12,true));
            return null;
        }
        if(!Plan.References(key))return null;
        var matches=Plan.Projects.Where(p=>p.Key==key)
            .OrderByDescending(p=>ThemeAutomation.SameRoot(p.Root,Plan.Pinned)).ToArray();
        var uses=new System.Collections.Generic.List<string>();
        if(matches.Length>0)uses.Add(matches.Length+" 个工作区");
        if(Plan.DayKey==key)uses.Add("日间");
        if(Plan.NightKey==key)uses.Add("夜间");
        if(Plan.Stars.Contains(key))uses.Add("收藏");
        bool canReplace=uses.Count>0;
        if(Plan.Recent.Contains(key))uses.Add("最近预览");
        var info=new StackPanel();
        var title=Text(String.Join("  ·  ",uses),13);
        title.Foreground=link;title.FontWeight=FontWeights.SemiBold;
        info.Children.Add(title);
        if(matches.Length>0){
            var roots=new StackPanel();
            foreach(var rule in matches){
                bool pinned=ThemeAutomation.SameRoot(rule.Root,Plan.Pinned);
                var path=Text((pinned?"已固定  ·  ":"")+rule.Root,12,!pinned);
                path.ToolTip=rule.Root;path.Margin=new Thickness(0,2,4,3);
                roots.Children.Add(path);
            }
            info.Children.Add(new ScrollViewer{Content=roots,MaxHeight=82,
                VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});
        }
        var card=Card(info,new Thickness(12,6,12,8));card.Background=Contrast?surface:soft;
        card.Margin=new Thickness(0,6,0,7);body.Children.Add(card);
        if(!canReplace){
            body.Children.Add(Text("这条最近预览将不再显示，历史快照保留。",12,true));
            return null;
        }
        var keys=new string[]{null}.Concat(galleryKeys).Concat(entries.Select(e=>"#"+e.Id).Where(k=>k!=key)).ToArray();
        var choices=PlanCombo("删除后的关联处理");
        foreach(string resource in new[]{"GalleryPaper","GalleryEdge","GalleryLink","GalleryTint"})
            dialog.Resources[resource]=Resources[resource];
        choices.Items.Add(PlanItem("解除关联，按原计划回退"));
        foreach(string k in keys.Skip(1))choices.Items.Add(PlanItem((ThemeAutomation.UserKey(k)?"我的 · ":"换绑到 · ")+ThemeLabel(k)));
        choices.SelectedIndex=0;
        var detail=Text("",12,true);
        Action describe=()=>{
            var fallback=new System.Collections.Generic.List<string>();
            if(matches.Length>0)fallback.Add("解除相关工作区绑定");
            if(Plan.DayKey==key)fallback.Add("日间用「海风编译」");
            if(Plan.NightKey==key)fallback.Add("夜间用「深夜电台」");
            if(Plan.Stars.Contains(key))fallback.Add("取消原收藏");
            detail.Text=(choices.SelectedIndex>0?"将关联转给「"+ThemeLabel(keys[choices.SelectedIndex])+"」":
                String.Join("，",fallback))+"。保存后计划生效，历史快照保留。";
        };
        choices.SelectionChanged+=delegate{describe();};describe();
        body.Children.Add(choices);body.Children.Add(detail);
        return ()=>choices.SelectedIndex>0?keys[choices.SelectedIndex]:null;
    }

    void ThemeDialog(ThemePrompt kind, string name, Func<string, Entry> commit, Action<Entry, string> done,
        string removedKey=null, bool hasProfile=false)
    {
        if (showcase || libraryBusy) return;
        bool deleting = kind == ThemePrompt.Delete, importing = kind == ThemePrompt.Import;
        bool renaming = kind == ThemePrompt.Rename;
        var dialog = new Window {
            ShowInTaskbar = false, Icon = Icon, Title = "我的主题  ·  Codex Dragon",
            WindowStartupLocation = WindowStartupLocation.CenterOwner, ResizeMode = ResizeMode.NoResize,
            SizeToContent = SizeToContent.Height, Width = Math.Min(452, SystemParameters.WorkArea.Width),
            Background = surface, Foreground = ink, FontFamily = FontFamily, FontSize = FontSize,
            UseLayoutRounding = true
        };
        dialog.Resources[typeof(Button)] = Resources[typeof(Button)];
        if (!Contrast) dialog.Resources[typeof(TextBox)] = Resources[typeof(TextBox)];
        dialog.Resources["FocusRing"] = Resources["FocusRing"];
        dialog.Resources["FocusInset"] = Resources["FocusInset"];
        dialog.SourceInitialized += delegate {
            if (Contrast) return;
            int night = o.DarkStudio ? 1 : 0;
            var handle = new WindowInteropHelper(dialog).Handle;
            if (DwmSetWindowAttribute(handle, 20, ref night, 4) != 0)
                DwmSetWindowAttribute(handle, 19, ref night, 4);
        };

        var body = new StackPanel { Margin = new Thickness(24, 19, 24, 17) };
        if(deleting){
            dialog.Content=new ScrollViewer{Content=body,MaxHeight=Math.Max(150,SystemParameters.WorkArea.Height-68),
                HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        }else dialog.Content=body;
        var heading = new DockPanel();
        var icon = Symbol(deleting ? "\uE74D" : renaming ? "\uE8AC" : importing ? "\uE8E5" : "\uE74E", 19);
        icon.Foreground = deleting ? NoticeBrush : link;
        icon.Margin = new Thickness(0, 0, 10, 2);
        Add(heading, icon, Dock.Left);
        heading.Children.Add(Text(deleting ? "删除「" + name + "」？" : renaming ? "重命名主题" :
            importing ? "导入主题" : "保存当前主题", 19));
        body.Children.Add(heading);
        body.Children.Add(Text(deleting ? "将永久删除「我的主题」中的副本。\n原始文件、当前通用外观和历史快照都会保留。" :
            renaming ? "只更改主题库中的名称，原始文件名保持不变。" :
            importing ? "存入后可随时切换。选择「仅预览」时，主题只会载入当前草稿。" :
            "在本机保存龙娘设置和当前可见的壁纸。客户端配色单独管理。", 13, true));
        if(deleting&&hasProfile){
            var note=Text("此副本有独立昼夜方案。保存后将移除此方案，回到基础方案。其他主题的昼夜参数不变。",13);
            note.Foreground=link;
            body.Children.Add(note);
        }
        var replacement=deleting?RemovalOptions(dialog,body,removedKey):null;

        var input = new TextBox { Text = name, MaxLength = 40, Background = soft, Foreground = ink,
            CaretBrush = ink, BorderBrush = Brushes.Transparent, Padding = new Thickness(11, 8, 11, 8),
            FontSize = 14, MinHeight = 39, VerticalContentAlignment = VerticalAlignment.Center };
        if (!deleting)
        {
            var label = new DockPanel { Margin = new Thickness(0, 9, 0, 0) };
            var count = Text(input.Text.Length + " / 40", 12, true);
            Add(label, count, Dock.Right);
            label.Children.Add(Text("主题名称"));
            AutomationProperties.SetName(input, "主题名称");
            input.TextChanged += delegate { count.Text = input.Text.Length + " / 40"; };
            body.Children.Add(label);
            body.Children.Add(input);
        }
        var hint = Text("", 12);
        hint.MinHeight = 19;
        body.Children.Add(hint);
        var row = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right };
        body.Children.Add(row);
        bool accepted = false, pending = false;
        string chosenKey=null;
        var cancel = Btn("取消", dialog.Close);
        cancel.IsCancel = true;
        cancel.IsDefault = deleting;
        cancel.MinWidth = 74;
        row.Children.Add(cancel);
        Entry result = null;
        dialog.Closing += (sender, e) => { if (pending) e.Cancel = true; };
        dialog.ContentRendered += delegate {
            if (deleting) cancel.Focus();
            else { input.Focus(); input.SelectAll(); }
        };
        input.TextChanged += delegate { hint.Text = ""; };
        Action<bool> submit = previewOnly => {
            if (pending) return;
            chosenKey=replacement==null?null:replacement();
            string chosen = deleting ? chosenKey : previewOnly ? null : input.Text;
            pending = true;
            if(deleting)body.IsEnabled=false;
            row.IsEnabled = input.IsEnabled = false;
            hint.Foreground = link;
            hint.Text = deleting ? "正在删除…" : previewOnly ? "正在载入…" : "正在保存…";
            // Tray integrations may dispatch a click without a WPF sync
            // context. Always resume on this dialog's own dispatcher.
            var ui = dialog.Dispatcher;
            Task.Run(() => commit(chosen)).ContinueWith(task => {
                ui.BeginInvoke(new Action(() => {
                    pending = false;
                    if (task.IsFaulted || task.IsCanceled)
                    {
                        hint.Foreground = NoticeBrush;
                        hint.Text = task.IsCanceled ? "操作已取消。" : task.Exception.GetBaseException().Message;
                        body.IsEnabled=true;
                        row.IsEnabled = input.IsEnabled = true;
                        if (deleting) cancel.Focus();
                        else { input.Focus(); input.SelectAll(); }
                        return;
                    }
                    result = task.Result;
                    accepted = true;
                    dialog.Close();
                }));
            }, TaskScheduler.Default);
        };
        if (importing) row.Children.Add(Btn("仅预览", () => submit(true)));
        var accept = Btn(deleting ? "删除副本" : renaming ? "确认重命名" : "存入我的主题",
            () => submit(false), true);
        accept.IsDefault = !deleting;
        accept.Margin = new Thickness(0, 4, 0, 4);
        if (deleting && !Contrast) accept.Background = B("#BA3042");
        row.Children.Add(accept);

        libraryBusy = true;
        try { showThemeDialog(this, dialog); }
        finally { libraryBusy = false; }
        if (accepted) done(result, deleting ? chosenKey : input.Text.Trim());
    }
}
