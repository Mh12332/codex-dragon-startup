using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

// Drive the actual dialog content without opening a desktop window or taking
// focus from the user. These accessors are compiled only into the test runner.
sealed partial class DragonStudio
{
    internal void ObservePrompt(Action<Window> show) { showThemeDialog = (owner, dialog) => show(dialog); }
    internal bool Working { get { return libraryBusy; } }
    internal string Notice { get { return state.Text; } }
    internal bool Unsaved { get { return Dirty; } }
}

static class LibraryFlowTests
{
    static readonly string output = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "LibraryFlow");
    static int checks;
    static string prefix;
    static void Check(bool condition, string label)
    {
        if (!condition) throw new Exception(prefix + label);
        checks++;
    }
    static void Until(Func<bool> ready)
    {
        if (ready()) return;
        var frame = new DispatcherFrame();
        var clock = Stopwatch.StartNew();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(10) };
        timer.Tick += delegate { if (ready() || clock.ElapsedMilliseconds > 15000) frame.Continue = false; };
        timer.Start();
        try { Dispatcher.PushFrame(frame); }
        finally { timer.Stop(); }
        Check(ready(), "dispatcher timeout");
    }
    static IEnumerable<T> All<T>(DependencyObject root) where T : DependencyObject
    {
        if (root is T) yield return (T)root;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            foreach (var child in All<T>(VisualTreeHelper.GetChild(root, i))) yield return child;
    }
    static Button Find(Window window, string label)
    {
        var target = All<Button>((FrameworkElement)window.Content).FirstOrDefault(b =>
            b.Visibility == Visibility.Visible && (label.Equals(b.Content) || label == AutomationProperties.GetName(b)));
        Check(target != null, "missing " + label);
        return target;
    }
    static void Press(Window window, string label)
    {
        var b = Find(window, label);
        Check(b.IsEnabled, "disabled " + label);
        // WinForms tray commands may arrive without a WPF synchronization
        // context. Both success and retry paths must explicitly dispatch.
        var previous = SynchronizationContext.Current;
        try
        {
            SynchronizationContext.SetSynchronizationContext(null);
            b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        finally { SynchronizationContext.SetSynchronizationContext(previous); }
    }
    static void Render(Window window, string name = null)
    {
        var content = (FrameworkElement)window.Content;
        bool home = window is DragonStudio;
        var size = home ? new Size(1165, 712) : new Size(436, double.PositiveInfinity);
        content.Measure(size);
        if (!home) size.Height = Math.Ceiling(content.DesiredSize.Height);
        content.Arrange(new Rect(size));
        content.UpdateLayout();
        if (name == null) return;
        var image = new RenderTargetBitmap((int)size.Width, (int)size.Height, 96, 96, PixelFormats.Pbgra32);
        var bg = new DrawingVisual();
        using (var dc = bg.RenderOpen()) dc.DrawRectangle(window.Background, null, new Rect(size));
        image.Render(bg);
        image.Render(content);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(image));
        using (var file = File.Create(Path.Combine(output, prefix + name + ".png"))) png.Save(file);
    }
    static void Prompt(DragonStudio studio, Action start, string screenshot, string action, string value = null, string retry = null,
        Action afterRejection = null, Action<Window> inspect = null)
    {
        Exception error = null;
        bool visited = false;
        studio.ObservePrompt(dialog => {
            try
            {
                visited = true;
                bool closed = false;
                dialog.Closed += delegate { closed = true; };
                Render(dialog);
                var input = All<TextBox>((FrameworkElement)dialog.Content).SingleOrDefault();
                var cancel = Find(dialog, "取消");
                Check(studio.Working && cancel.IsCancel, "exclusive operation with Escape");
                if (input == null)
                    Check(cancel.IsDefault && !Find(dialog, "删除副本").IsDefault, "delete must require opt-in");
                else
                {
                    Check(input.MaxLength == 40 && !cancel.IsDefault, "name entry");
                    if (value != null) input.Text = value;
                    if (retry != null)
                    {
                        var save = Find(dialog, action);
                        Check(save.IsDefault, "Enter saves the name");
                        Press(dialog, action);
                        Until(() => closed || save.IsEnabled);
                        Check(!closed && input.IsEnabled && All<TextBlock>((FrameworkElement)dialog.Content)
                            .Any(b => b.Text.Contains("同名")), "duplicate name retry");
                        if (afterRejection != null) afterRejection();
                        Render(dialog, "duplicate");
                        input.Text = retry;
                    }
                }
                if(inspect!=null)inspect(dialog);
                Render(dialog, screenshot);
                Press(dialog, action);
                Until(() => closed);
            }
            catch (Exception ex) { error = ex; }
        });
        start();
        Until(() => !studio.Working);
        if (error != null) throw new Exception("Prompt failure: " + action, error);
        Check(visited && ((FrameworkElement)studio.Content).IsEnabled, "prompt finished: " + studio.Notice);
        Render(studio);
    }
    static void Exercise(string root, bool dark)
    {
        prefix = dark ? "dark-" : "light-";
        Directory.CreateDirectory(root);
        var store = new ChatWallpaper(root, DragonContext.StillPath);
        var initial = store.Read(new DragonContext.Preferences());
        initial.DarkStudio = dark;
        store.Save(initial);
        string settings = Path.Combine(root, "chat-wallpaper.json"), previous = File.ReadAllText(settings);
        string config = Path.Combine(root, "sample.toml");
        var studio = new DragonStudio(store, initial, () => "测试", (h, o) => {}, new ClientColors(config));
        Render(studio);
        var draft = initial.Copy();
        DragonStudio.ApplyPreset(draft, "radio", "full");
        string source = Path.Combine(root, "暮色电台.dragon");
        ThemeFile.Write(source, draft);
        var original = File.ReadAllText(source);
        Action import = () => {
            studio.ImportTheme(source);
            Check(studio.Working && !((FrameworkElement)studio.Content).IsEnabled, "background import");
        };
        Prompt(studio, import, null, "取消");
        Check(!Find(studio, "保存并应用").IsEnabled && store.Library.List().Length == 0, "cancel preserves draft");
        var cache = Path.Combine(root, "wallpapers");
        Check(!Directory.Exists(cache), "cancel must not populate the wallpaper cache");
        var json = new System.Web.Script.Serialization.JavaScriptSerializer { MaxJsonLength = 36 * 1024 * 1024 };
        var twoPictures = json.Deserialize<ChatWallpaper.Options>(original);
        twoPictures.SidebarMode = "independent";
        twoPictures.Sidebar.Image = "invalid-media";
        string brokenSide = Path.Combine(root, "broken-side.dragon");
        File.WriteAllText(brokenSide, json.Serialize(twoPictures));
        studio.ImportTheme(brokenSide);
        Until(() => !studio.Working);
        Check(studio.Notice.Contains("无法读取") && !Directory.Exists(cache),
            "bad second picture must not publish first picture");
        Prompt(studio, import, "import", "仅预览", "晚风电台");
        Check(Find(studio, "保存并应用").IsEnabled && store.Library.List().Length == 0, "preview only");
        Check(Directory.EnumerateFiles(cache, "*", SearchOption.AllDirectories).Count() == 1, "preview accepts one picture");
        Render(studio, "preview");
        Prompt(studio, () => Press(studio, "保存为主题"), "save", "存入我的主题");
        var saved = store.Library.List().Single();
        Check(saved.Name == "晚风电台", "save preview with edited name");
        DragonStudio.ApplyPreset(draft, "invitation", "full");
        string second = Path.Combine(root, "月光来信.dragon");
        ThemeFile.Write(second, draft);
        Prompt(studio, () => studio.ImportTheme(second), "retry", "存入我的主题", saved.Name, "月光来信",
            () => Check(Directory.EnumerateFiles(cache, "*", SearchOption.AllDirectories).Count() == 1,
                "rejected name must not populate the cache"));
        Check(store.Library.List().Length == 2, "new copy after duplicate");
        Prompt(studio, () => Press(studio, "重命名「月光来信」"), "rename", "确认重命名", "冬夜来信");
        Check(AutomationProperties.GetHelpText(Find(studio, "冬夜来信")) == "当前主题", "rename preserves selection");
        Press(studio, saved.Name);
        Until(() => !studio.Working);
        Render(studio, "saved");
        Check(AutomationProperties.GetHelpText(Find(studio, saved.Name)) == "当前主题", "load saved draft");
        studio.Build(1);
        Render(studio);
        All<Slider>((FrameworkElement)studio.Content).First().Value = 35;
        studio.Build(0);
        Render(studio);
        Prompt(studio, () => Press(studio, "重命名「冬夜来信」"), null, "确认重命名", "月光来信");
        Check(AutomationProperties.GetHelpText(Find(studio, saved.Name)) != "当前主题", "edited draft must stay unselected");
        Press(studio, saved.Name);
        Until(() => !studio.Working);
        Render(studio);
        Action remove = () => Press(studio, "删除「晚风电台」");
        Prompt(studio, remove, "delete", "取消");
        Check(store.Library.List().Length == 2, "cancel deletion");
        Prompt(studio, remove, null, "删除副本");
        Check(store.Library.List().Single().Name == "月光来信" && Find(studio, "保存并应用").IsEnabled,
            "delete retains draft and other item");
        string damaged = Path.Combine(root, "damaged.dragon");
        File.WriteAllText(damaged, "invalid");
        studio.ImportTheme(damaged);
        Until(() => !studio.Working);
        Check(((FrameworkElement)studio.Content).IsEnabled && studio.Notice.Contains("无法读取"), "damaged import recovery");
        Check(File.ReadAllText(settings) == previous && File.ReadAllText(source) == original && !File.Exists(config),
            "no implicit changes to settings, palette or imported file");
        var chosen = store.Library.List().Single();
        Press(studio, chosen.Name);
        Until(() => !studio.Working);
        Render(studio);
        Press(studio, "保存并应用");
        Check(studio.Result != null && studio.Result.LibraryId == chosen.Id, "selected id applied");
        var reloadedStore = new ChatWallpaper(root, DragonContext.StillPath);
        var current = reloadedStore.Read(new DragonContext.Preferences());
        var reopened = new DragonStudio(reloadedStore, current, () => "测试", (h, o) => {}, new ClientColors(config));
        Render(reopened);
        Press(reopened, "我的主题");
        Render(reopened);
        Check(AutomationProperties.GetHelpText(Find(reopened, chosen.Name)) == "当前主题" &&
            All<TextBlock>((FrameworkElement)reopened.Content).Any(t => t.Text.Contains(chosen.Name) && t.Text.Contains("当前外观")),
            "reopen preserves saved selection and hero title");
        Check(!Find(reopened, "保存并应用").IsEnabled, "reopen must not invent settings changes");
        string exported = Path.Combine(root, "reexport.dragon");
        ThemeFile.Write(exported, current);
        Check(!File.ReadAllText(exported).Contains(chosen.Id) && ThemeFile.Read(exported, reloadedStore).LibraryId == null,
            "export and import never carry library identity");
        reopened.Close();
    }
    static void SelectionFlow(string root)
    {
        prefix = "selection-";
        var store = new ChatWallpaper(root, DragonContext.StillPath);
        var current = store.Read(new DragonContext.Preferences());
        DragonStudio.ApplyPreset(current, "desk", "full");
        var named = store.Library.Save("晨间副本", current);
        store.Library.Save("备用副本", current);
        current.LibraryId = named.Id;
        current.LocalProfiles=DayNight.Write(null,"lunasol",current,null);
        store.Save(current);
        Func<DragonStudio> reopen = () => {
            var fresh = new ChatWallpaper(root, DragonContext.StillPath);
            var window = new DragonStudio(fresh, fresh.Read(new DragonContext.Preferences()),
                () => "测试", (h, o) => {}, new ClientColors(Path.Combine(root, "sample.toml")));
            Render(window);
            return window;
        };
        var studio = reopen();
        // Go straight to the wallpaper pane without first warming the movie
        // thumbnail by browsing the classic gallery.
        Press(studio, "聊天壁纸"); Render(studio);
        Press(studio, "星轨 · 动态壁纸"); Render(studio);
        var movie = All<Button>((FrameworkElement)studio.Content)
            .Single(b => AutomationProperties.GetName(b) == "播放壁纸");
        Check((movie.Visibility == Visibility.Visible) ==
            (SystemParameters.ClientAreaAnimation && !SystemParameters.HighContrast), "cold movie preview button");
        Press(studio, "撤销修改"); Render(studio);
        Press(studio, "主题总览"); Render(studio);
        studio.SelectCollection("角色新作"); Render(studio);
        Press(studio, "晨间调试"); Render(studio);
        Check(studio.Unsaved && Find(studio, "保存并应用").IsEnabled, "detach from identical saved appearance");
        Press(studio, "撤销修改"); Render(studio);
        Check(!studio.Unsaved && !Find(studio, "保存并应用").IsEnabled, "undo selection only");
        Press(studio, "晨间调试"); Render(studio);
        Press(studio, "保存并应用");
        Check(studio.Result.LibraryId == null && current.SameAs(studio.Result), "apply builtin without changing appearance");
        studio = reopen();
        Press(studio, "我的主题"); Render(studio);
        Check(AutomationProperties.GetHelpText(Find(studio, named.Name)) != "当前主题", "builtin survives reopening");
        Press(studio, named.Name); Until(() => !studio.Working); Render(studio);
        Check(studio.Unsaved && Find(studio, "保存并应用").IsEnabled, "select identical named appearance");
        Press(studio, "保存并应用");
        Check(studio.Result.LibraryId == named.Id && current.SameAs(studio.Result), "restore name only");

        studio = reopen();
        Action<int> reading = value => {
            studio.Build(1); Render(studio);
            All<Slider>((FrameworkElement)studio.Content).Single(s =>
                AutomationProperties.GetName(s) == "正文阅读保护").Value = value;
            studio.Build(0); Render(studio);
            Press(studio, "我的主题"); Render(studio);
        };
        reading(current.Reading - 1);
        Prompt(studio, () => Press(studio, "重命名「晨间副本」"), null, "确认重命名", "晨光副本");
        Check(AutomationProperties.GetHelpText(Find(studio, "晨光副本")) != "当前主题", "rename keeps edited draft unselected");
        reading(current.Reading);
        Check(!studio.Unsaved && AutomationProperties.GetHelpText(Find(studio, "晨光副本")) == "当前主题",
            "manual revert restores renamed selection");
        reading(current.Reading + 1);
        Prompt(studio, () => Press(studio, "删除「备用副本」"), null, "删除副本");
        reading(current.Reading);
        Check(!studio.Unsaved && AutomationProperties.GetHelpText(Find(studio, "晨光副本")) == "当前主题",
            "deleting another entry preserves the selection snapshot");
        Prompt(studio, () => Press(studio, "删除「晨光副本」"), null, "删除副本");
        Check(!studio.Unsaved && !Find(studio, "保存并应用").IsEnabled, "deletion alone is not an edit");
        studio.Close();
        studio = reopen();
        Check(!studio.Unsaved && !Find(studio, "保存并应用").IsEnabled, "absent library entry on reopen");
        studio.Close();
    }
    static void DeletionFlow(string root, bool rebind, bool linked=true)
    {
        prefix=!linked?"profile-":rebind?"swap-":"fallback-";
        var store=new ChatWallpaper(root,DragonContext.StillPath);
        var manual=store.Read(new DragonContext.Preferences());
        DragonStudio.ApplyPreset(manual,"soft","off");
        var old=store.Library.Save("测试副本",manual);
        var target=store.Library.Save("可用副本",manual);
        string key="#"+old.Id;
        var plan=new ThemeAutomation{Mode="daily",OnlyFavorites=true};
        if(linked){
            plan.DayKey=key;plan.Pinned=@"D:\测试工作区";
            plan.Bind(plan.Pinned,key);plan.Bind(@"D:\其它工作区",key);plan.Stars.Add(key);
            plan.Recent.Add(key);
        }
        plan.Stars.Add("lunasol");plan.Push(manual,"历史外观",DateTime.Now);
        var first=manual.Copy();first.CropX=9;
        var second=manual.Copy();second.CropX=88;
        var kept=DayNight.Write(DayNight.Write(null,"soft",second,first),"#"+target.Id,first,null);
        manual.LocalProfiles=DayNight.Write(kept,key,first,second);
        manual.LibraryId=old.Id;
        manual.LocalPlan=plan.Pack();store.Save(manual);
        var config=Path.Combine(root,"sample.toml");
        File.WriteAllText(config,"[desktop]\nappearanceTheme='"+(rebind?"dark":"light")+"'\n");
        manual.DarkStudio=rebind;
        var w=new DragonStudio(store,manual,()=>"测试",(h,v)=>{},new ClientColors(config));
        Render(w);Press(w,"我的主题");Render(w);
        Action remove=()=>Press(w,"删除「测试副本」");
        Action<Window> inspect=d=>{
            var content=(FrameworkElement)d.Content;
            var lines=All<TextBlock>(content).Select(t=>t.Text).ToArray();
            Check(lines.Any(s=>s.Contains("独立昼夜方案")&&s.Contains("基础方案")), "warn about removing this copy's profile");
            if(!linked){Check(!All<ComboBox>(content).Any(),"no replacement needed for a standalone profile");return;}
            var choice=All<ComboBox>(content).Single(c=>AutomationProperties.GetName(c)=="删除后的关联处理");
            Check(lines.Any(s=>s.Contains("2 个工作区")&&s.Contains("日间")&&s.Contains("收藏")) &&
                  lines.Any(s=>s.Contains("已固定")&&s.Contains("测试工作区")), "delete shows actual impact");
            Check(choice.SelectedIndex==0 && !choice.Items.Cast<ComboBoxItem>().Any(i=>i.Content.ToString().Contains("测试副本")),
                "safe fallback default, no self-binding");
            if(rebind)choice.SelectedItem=choice.Items.Cast<ComboBoxItem>().Single(i=>i.Content.ToString().Contains("可用副本"));
        };
        Prompt(w,remove,"linked","取消",inspect:inspect);
        Check(!w.Unsaved && !w.LibraryRulesRemoved&&store.Library.List().Length==2,"cancelling does not change the plan or shelf");
        Prompt(w,remove,null,"删除副本",inspect:inspect);
        Check(w.Unsaved&&w.LibraryRulesRemoved==linked&&store.Library.List().Single().Id==target.Id,"only related rules or profile become dirty");
        var pending=store.Read(new DragonContext.Preferences());
        Check(ThemeAutomation.Unpack(pending.LocalPlan).References(key)==linked&&pending.LocalProfiles==manual.LocalProfiles,
            "preserve settings until explicit save");
        if(!rebind){
            // The file has been removed, but the user undoes the draft and
            // closes the editor. A later cleanup must find even a profile
            // with no schedule, favorite, project or history link.
            Press(w,"撤销修改");Render(w);
            Check(!w.Unsaved,"discarding cleanup leaves no pending settings");w.Close();
            w=new DragonStudio(store,pending,()=>"测试",(h,v)=>{},new ClientColors(config));
            w.Build(9);Render(w,"repair");
            if(linked)Check(All<TextBlock>((FrameworkElement)w.Content).Any(b=>b.Text.Contains("固定工作区的主题已移除")),
                "retired pinned project never presented as active");
            var guard=Path.Combine(target.Folder,".library.lock");
            using(var held=new FileStream(guard,FileMode.CreateNew,FileAccess.Write,FileShare.None,1,FileOptions.DeleteOnClose)){
                Press(w,"清理失效关联");
                Check(!w.Unsaved,"concurrent mutation prevents retirement");
            }
            Press(w,"清理失效关联");Render(w);
            Check(w.Unsaved&&store.Read(new DragonContext.Preferences()).LocalProfiles==manual.LocalProfiles,
                "recovered cleanup staged until save");
        }
        Press(w,"保存并应用");
        var reopened=store.Read(new DragonContext.Preferences());
        var after=ThemeAutomation.Unpack(reopened.LocalPlan);
        Check(!after.References(key)&&after.History.Single().Name=="历史外观"&&reopened.SameAs(manual,false),"history and applied look survive");
        Check(!DayNight.Has(reopened.LocalProfiles,key)&&reopened.LocalProfiles==kept &&
            DayNight.Resolve(reopened,false).CropX==88&&DayNight.Resolve(reopened,true).CropX==9&&
            DayNight.Resolve(reopened,false,"#"+target.Id).CropX==9,"only the deleted profile is removed");
        Check(rebind ? after.DayKey=="#"+target.Id && after.Projects.Count==2 && after.Pinned==plan.Pinned &&
            after.Resolve(DateTime.Now,0,null)=="#"+target.Id && after.Stars.Contains("#"+target.Id):
            after.Pinned==null && after.Projects.Count==0 && after.DayKey=="coast" && after.Resolve(DateTime.Now,0,null)=="lunasol",
            "deletion choice reflected in persisted plan");
    }
    [STAThread] static void Main()
    {
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
        Directory.CreateDirectory(output);
        string root = Path.Combine(output, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            SelectionFlow(Path.Combine(root, "selection"));
            DeletionFlow(Path.Combine(root,"swap"),true);
            DeletionFlow(Path.Combine(root,"fallback"),false);
            DeletionFlow(Path.Combine(root,"profile"),false,false);
            Exercise(Path.Combine(root, "light"), false);
            Exercise(Path.Combine(root, "dark"), true);
        }
        catch (Exception failure)
        {
            Console.Error.WriteLine(failure.GetType().Name + " " + failure.Message);
            Console.Error.WriteLine(failure.StackTrace);
            Environment.ExitCode = 1;
            return;
        }
        finally { Directory.Delete(root, true); }
        Console.WriteLine("PASS " + checks + " WPF library checks | " + output);
    }
}
