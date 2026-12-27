using System;
using System.IO;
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
    ChatWallpaper.Options previewDraft;
    string previewName;
    enum ThemePrompt { Import, Save, Rename, Delete }
    Action<Window, Window> showThemeDialog = (owner, prompt) => { prompt.Owner = owner; prompt.ShowDialog(); };
    bool MatchesSavedTheme { get { return selectedSnapshot!=null && selectedSnapshot.SameAs(o,false); } }
    string CurrentLibraryId { get { return MatchesSavedTheme ? activeLibraryId : null; } }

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
        ThemeDialog(ThemePrompt.Delete, item.Name, n => { store.Library.Delete(item); return item; },
            (saved, title) => RefreshShelf("已从我的主题中删除副本。"));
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

    void ThemeDialog(ThemePrompt kind, string name, Func<string, Entry> commit, Action<Entry, string> done)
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
        dialog.SourceInitialized += delegate {
            if (Contrast) return;
            int night = o.DarkStudio ? 1 : 0;
            var handle = new WindowInteropHelper(dialog).Handle;
            if (DwmSetWindowAttribute(handle, 20, ref night, 4) != 0)
                DwmSetWindowAttribute(handle, 19, ref night, 4);
        };

        var body = new StackPanel { Margin = new Thickness(24, 19, 24, 17) };
        dialog.Content = body;
        var heading = new DockPanel();
        var icon = Symbol(deleting ? "\uE74D" : renaming ? "\uE8AC" : importing ? "\uE8E5" : "\uE74E", 19);
        icon.Foreground = deleting ? NoticeBrush : link;
        icon.Margin = new Thickness(0, 0, 10, 2);
        Add(heading, icon, Dock.Left);
        heading.Children.Add(Text(deleting ? "删除「" + name + "」？" : renaming ? "重命名主题" :
            importing ? "导入主题" : "保存当前主题", 19));
        body.Children.Add(heading);
        body.Children.Add(Text(deleting ? "将永久删除「我的主题」中的副本。\n原始文件、当前预览和已应用的设置都会保留。" :
            renaming ? "只更改主题库中的名称，原始文件名保持不变。" :
            importing ? "存入后可随时切换。选择「仅预览」时，主题只会载入当前草稿。" :
            "在本机保存龙娘设置和当前可见的壁纸。客户端配色单独管理。", 13, true));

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
            string chosen = previewOnly ? null : input.Text;
            pending = true;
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
        if (accepted) done(result, input.Text.Trim());
    }
}
