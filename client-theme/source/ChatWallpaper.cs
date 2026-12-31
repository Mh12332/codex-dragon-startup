using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Web.Script.Serialization;
using System.Windows.Forms;

sealed partial class ChatWallpaper
{
    readonly string settings;
    readonly string defaultImage;
    readonly Lazy<ThemeLibrary> library;
    internal ThemeLibrary Library { get { return library.Value; } }
    readonly JavaScriptSerializer json = new JavaScriptSerializer();
    string BackupFile { get { return settings + ".bak"; } }
    string original;
    bool loaded, damaged, readFailed;
    internal bool RecoveryPending { get { return damaged && loaded; } }
    DragonContext.Preferences previous = new DragonContext.Preferences();
    internal bool HasBackup { get { return File.Exists(BackupFile); } }
    internal string BackupStatus { get; private set; }

    public ChatWallpaper(string folder, string defaultImage)
    {
        settings = Path.Combine(folder, "chat-wallpaper.json");
        this.defaultImage = defaultImage;
        library = new Lazy<ThemeLibrary>(() => new ThemeLibrary(this, folder, defaultImage));
        BackupStatus = "保存修改时会自动备份上一份外观设置。";
    }

    static void RejectLink(string path)
    {
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            throw new IOException("外观设置或缓存使用了链接，已停止操作。");
    }

    static string Snapshot(string path)
    {
        if (!File.Exists(path)) return null;
        RejectLink(path);
        if (new FileInfo(path).Length > 2 * 1024 * 1024) throw new IOException("外观设置文件过大，已保留原文件。");
        return File.ReadAllText(path);
    }

    Options Parse(string text, DragonContext.Preferences legacy)
    {
        var value = text == null ? new Options { Enabled = false } : json.Deserialize<Options>(text);
        if (value == null) throw new InvalidDataException("外观设置为空。");
        if (value.AppearanceVersion > 2) throw new NotSupportedException("此设置由更高版本创建，请升级后再修改。");
        if (value.Sidebar == null) value.Sidebar = new PictureOptions { Strength = 18 };
        if (value.IntroMode == null) value.IntroMode = legacy.Animate ? "full" : "off";
        if (value.AudioMode == null) value.AudioMode = legacy.SoundEnabled ? "all" : "mute";
        if (!value.TopLight.HasValue) value.TopLight = legacy.DecorateChrome;
        if (!value.AppearanceVersion.HasValue && legacy.DecorateChrome && value.SidebarMode == "off")
            value.SidebarMode = "art";
        ThemeFile.Normalize(value);
        // Only settings contain local paths. A portable theme still has encoded
        // media at normalization time. Recover before the preview opens a path.
        foreach (string image in new[] { value.Image, value.Sidebar.Image })
            if (!String.IsNullOrEmpty(image) && image.IndexOfAny(Path.GetInvalidPathChars()) >= 0)
                throw new InvalidDataException("壁纸路径含有无效字符。");
        return value;
    }

    internal Options ReadBackup()
    {
        var text = Snapshot(BackupFile);
        if (text == null) throw new IOException("没有找到上一次的外观设置。");
        return Parse(text, previous);
    }

    public Options Read(DragonContext.Preferences legacy)
    {
        loaded = false;
        readFailed = true;
        BackupStatus = "未能读取外观设置，已保留原文件。请检查访问权限和版本。";
        previous = legacy;
        original = Snapshot(settings);
        Options result;
        try
        {
            result = Parse(original, legacy);
            damaged = false;
            BackupStatus = HasBackup ? "已保留上次保存前的外观设置，客户端配色不在备份中。" :
                "保存修改时会自动备份上一份外观设置。";
        }
        catch (NotSupportedException) { throw; }
        catch (Exception)
        {
            damaged = true;
            try
            {
                result = ReadBackup();
                BackupStatus = "外观设置损坏，已载入上次备份。下次保存会另存损坏的原文件。";
            }
            catch (Exception)
            {
                result = Parse(null, legacy);
                BackupStatus = "外观设置损坏，暂用默认设置。下次保存会另存损坏的原文件。";
            }
        }
        loaded = true;
        readFailed = false;
        return result;
    }

    internal void EnsureCurrent()
    {
        if (readFailed) throw new IOException(BackupStatus);
        if (!loaded) Read(previous);
        if (Snapshot(settings) != original)
            throw new IOException("外观设置已被其他程序更改，已保留磁盘上的版本。请重启龙娘工具后再修改。");
    }

    public void Save(Options value)
    {
        EnsureCurrent();
        var next = json.Deserialize<Options>(json.Serialize(value));
        next.AppearanceVersion = 2;
        next.Image = CacheImage(next.Image);
        next.Sidebar.Image = CacheImage(next.Sidebar.Image);
        Directory.CreateDirectory(Path.GetDirectoryName(settings));
        var text = json.Serialize(next);
        var token = Guid.NewGuid().ToString("N");
        var temporary = settings + "." + token + ".tmp";
        try
        {
            File.WriteAllText(temporary, text);
            var backup = damaged ? settings + "." + token + ".damaged" : BackupFile;
            if (File.Exists(backup)) RejectLink(backup);
            // Different installations can share the same per-user settings.
            // Serialize only the final read/replace, not media validation.
            using (new FileStream(settings+".lock",FileMode.CreateNew,FileAccess.Write,FileShare.None,1,FileOptions.DeleteOnClose))
            {
                EnsureCurrent();
                if (original != null) File.Replace(temporary, settings, backup);
                else File.Move(temporary, settings);
            }
            original = text;
            if (damaged) BackupStatus = "已保存新设置，损坏的原文件已另存为 .damaged。";
            else if (HasBackup) BackupStatus = "已保留上次保存前的外观设置，客户端配色不在备份中。";
            damaged = false;
            value.AppearanceVersion = next.AppearanceVersion;
            value.Image = next.Image;
            value.Sidebar.Image = next.Sidebar.Image;
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }

    public Options Configure(Options current, Func<string> status, Action<IntPtr,Options> previewIntro)
    {
        var draft = json.Deserialize<Options>(json.Serialize(current));
        using (var dialog = new SettingsDialog(draft, defaultImage, ReadMetrics, status, previewIntro, remove => CleanCache(current, draft, remove)))
        {
            if (dialog.ShowDialog() != DialogResult.OK) return null;
            Save(draft);
            return draft;
        }
    }

    internal string CleanCache(Options current, Options draft, bool remove)
    {
        if(!System.Threading.Monitor.TryEnter(ThemeAutomation.MediaGate))return "主题正在切换，请稍后再清理。";
        try { return InspectCache(current, draft, remove); }
        catch (IOException) { return "壁纸缓存暂时无法访问，请稍后重试。"; }
        catch (UnauthorizedAccessException) { return "没有访问壁纸缓存的权限。"; }
        finally { System.Threading.Monitor.Exit(ThemeAutomation.MediaGate); }
    }

    string InspectCache(Options current, Options draft, bool remove)
    {
        var folder = Path.Combine(Path.GetDirectoryName(settings), "wallpapers");
        if (!Directory.Exists(folder)) return "缓存为空";
        if ((File.GetAttributes(folder) & FileAttributes.ReparsePoint) != 0) return "缓存目录是链接，已跳过";
        if (!loaded || Snapshot(settings) != original) return "请重新读取设置后再清理壁纸缓存。";
        if (damaged) return "请先保存恢复后的设置，再清理壁纸缓存。";
        var keep = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { current.Image, current.Sidebar.Image, draft.Image, draft.Sidebar.Image };
        ThemeAutomation.Keep(keep,current.LocalPlan);
        if(draft.LocalPlan!=current.LocalPlan)ThemeAutomation.Keep(keep,draft.LocalPlan);
        if (HasBackup)
        {
            try
            {
                var backup = ReadBackup();
                ThemeAutomation.Keep(keep,backup.LocalPlan);
                keep.Add(backup.Image);
                keep.Add(backup.Sidebar.Image);
            }
            catch (Exception) { return "无法确认备份中使用的壁纸，已跳过清理。"; }
        }
        long bytes = 0;
        foreach (var dir in new DirectoryInfo(folder).GetDirectories())
        {
            if ((dir.Attributes & FileAttributes.ReparsePoint) != 0 ||
                !System.Text.RegularExpressions.Regex.IsMatch(dir.Name, "^[a-f0-9]{64}$")) continue;
            foreach (var file in dir.GetFiles())
            {
                if ((file.Attributes & FileAttributes.ReparsePoint) != 0 ||
                    keep.Contains(file.FullName) || !new[]{".png",".jpg",".jpeg",".mp4"}.Contains(file.Extension,StringComparer.OrdinalIgnoreCase)) continue;
                long size = file.Length;
                if (remove) file.Delete();
                bytes += size;
            }
            if (remove && !dir.EnumerateFileSystemInfos().Any()) dir.Delete();
        }
        if (!remove) return string.Format("可清理 {0:N1} MB", bytes / 1048576.0);
        return string.Format("已释放 {0:N1} MB，当前选用的图片已保留", bytes / 1048576.0);
    }

    internal CropMetrics ReadMetrics()
    {
        try
        {
            var path = Path.Combine(Path.GetDirectoryName(settings), "chat-wallpaper-layout.json");
            if (File.Exists(path) && new FileInfo(path).Length < 65536)
            {
                RejectLink(path);
                var metrics = json.Deserialize<CropMetrics>(File.ReadAllText(path));
                if (metrics != null && metrics.SharedWidth > 0 && metrics.SharedHeight > 0)
                    return metrics;
            }
        }
        // JavaScriptSerializer can throw plain Exception for numeric fields.
        // The disposable layout cache must not prevent opening the editor.
        catch (Exception) { }
        return new CropMetrics();
    }

    public sealed class CropMetrics
    {
        public int RenderMs { get; set; }
        public int PaintCount { get; set; }
        public bool Economy { get; set; }
        public int ChatWidth { get; set; }
        public int ChatHeight { get; set; }
        public int SideWidth { get; set; }
        public int SideHeight { get; set; }
        public int SharedWidth { get; set; }
        public int SharedHeight { get; set; }
        public int FadeTop { get; set; }
        public int ChatTop { get; set; }
        public int SideTop { get; set; }

        public CropMetrics()
        {
            ChatWidth = 1140;
            ChatHeight = 820;
            SideWidth = 285;
            SideHeight = 820;
            SharedWidth = 1425;
            SharedHeight = 820;
            FadeTop = 0;
        }
    }

    static string MediaExtension(string path)
    {
        var extension = Path.GetExtension(path).ToLowerInvariant();
        return extension == ".jpeg" ? ".jpg" : extension;
    }

    internal string CacheImage(string path, bool imported = false)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return path;
        using (var input = File.OpenRead(path))
        using (var sha = SHA256.Create())
        {
            var hash = BitConverter.ToString(sha.ComputeHash(input)).Replace("-", "").ToLowerInvariant();
            var root = Path.Combine(Path.GetDirectoryName(settings), "wallpapers");
            Directory.CreateDirectory(root);
            RejectLink(root);
            var folder = Path.Combine(root, hash);
            Directory.CreateDirectory(folder);
            RejectLink(folder);
            // The hash already identifies the file. Keep a useful short name
            // when possible, but never append a suffix to a user's long name.
            var extension = MediaExtension(path);
            var name = Path.GetFileName(path);
            if (imported || name.Length > 64 || folder.Length + name.Length > 246)
                name = "theme" + extension;
            var cached = Path.Combine(folder, name);
            // Reuse verified copies, including older caches with the original filename.
            foreach (var file in Directory.EnumerateFiles(folder))
            {
                if (MediaExtension(file) != extension) continue;
                if ((File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0) continue;
                if (String.Equals(path, file, StringComparison.OrdinalIgnoreCase)) return file;
                if (new FileInfo(file).Length != input.Length) continue;
                using (var candidate = File.OpenRead(file))
                    if (BitConverter.ToString(sha.ComputeHash(candidate)).Replace("-", "").ToLowerInvariant() == hash)
                        return file;
            }
            if (File.Exists(cached) || Directory.Exists(cached))
                cached = Path.Combine(folder, Path.ChangeExtension(Path.GetRandomFileName(), extension));
            var temporary = Path.Combine(root, Path.ChangeExtension(Path.GetRandomFileName(), ".tmp"));
            bool created = false;
            try
            {
                input.Position = 0;
                using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    created = true;
                    input.CopyTo(output);
                }
                File.Move(temporary, cached);
                created = false;
            }
            finally { if (created && File.Exists(temporary)) File.Delete(temporary); }
            return cached;
        }
    }

    public class PictureOptions
    {
        public bool Enabled { get; set; }
        public string Image { get; set; }
        public int Strength { get; set; }
        public int Blur { get; set; }
        public bool Contain { get; set; }
        public int CropX { get; set; }
        public int CropY { get; set; }
        public int Zoom { get; set; }
        public string FadeMode { get; set; }
        public string FadeColor { get; set; }

        internal PictureOptions CopyPicture() { return (PictureOptions)MemberwiseClone(); }
        internal bool SamePicture(PictureOptions next)
        {
            return next != null && next.Image == Image && next.Enabled == Enabled &&
                next.Strength == Strength && next.Blur == Blur && next.Contain == Contain &&
                next.CropX == CropX && next.CropY == CropY && next.Zoom == Zoom &&
                next.FadeMode == FadeMode && next.FadeColor == FadeColor;
        }

        public PictureOptions()
        {
            Enabled = true; Strength = 28; Blur = 2;
            CropX = CropY = 50; Zoom = 100;
            FadeMode = "native"; FadeColor = "#EFE7FF";
        }
    }

    public sealed partial class Options : PictureOptions
    {
        public int Reading { get; set; }
        public int ReadWidth { get; set; }
        public int Edge { get; set; }
        public int OrbitOpacity { get; set; }
        public int ArtOpacity { get; set; }
        public int ArtScale { get; set; }
        public int Frost { get; set; }
        public int Light { get; set; }
        public int Music { get; set; }
        public int Voice { get; set; }
        public int Effects { get; set; }
        public int RepeatMinutes { get; set; }
        // Keep old repeat settings for round trips. They no longer shorten a film.
        bool? shortenRepeats;
        public bool ShortenRepeats
        {
            get { return shortenRepeats ?? (RepeatMinutes > 0 && RepeatMinutes != 10); }
            set { shortenRepeats = value; }
        }
        public int HoldMs { get; set; }
        public bool NativeLaunch { get; set; }
        public bool RepairIcon { get; set; }
        public bool DarkStudio { get; set; }
        public bool Glint { get; set; }
        public string Crown { get; set; }
        public string CrownHue { get; set; }
        public string WorkspaceStyle { get; set; }
        public bool PortraitFrame { get; set; }
        public bool DuoFrame { get; set; }
        public bool StillWallpaper { get; set; }
        public int PortraitScale { get; set; }
        public string Motif { get; set; }
        public string HeaderMotif { get; set; }
        public string NavigationMotif { get; set; }
        public string ComposerMotif { get; set; }
        public string MessageMotif { get; set; }
        public string Companion { get; set; }
        public string ActivityPosition { get; set; }
        // Local consent. A portable look must never opt a user into a
        // separate session or a summary of other workspaces.
        public bool TaskOverview { get; set; }
        public bool TaskAlerts { get; set; }
        // Read legacy options without enabling any new page attachment.
        public bool TaskToolOnly { get; set; }
        public string Energy { get; set; }
        public bool ThemeIntro { get; set; }
        public bool PixelTrim { get; set; }
        public bool FocusFade { get; set; }
        public int DecorIntensity { get; set; }
        public bool StyleMessages { get; set; }
        public bool StyleComposer { get; set; }
        public bool StyleNavigation { get; set; }
        public int? AppearanceVersion { get; set; }
        // Local provenance only. Theme files never carry another library's ID.
        public string LocalPlan { get; set; }
        public string LibraryId { get; set; }
        // A native preset suspends the intro. An explicit "off" is a
        // preference too. Null denotes a pre-fix preset or no suspension.
        string introBeforeNative, introMode;
        internal bool RemovedIntroMode { get; private set; }
        public bool FirstLight { get; set; }
        public string IntroBeforeNative {
            get {return introBeforeNative;}
            set {introBeforeNative=value=="short"||value=="still"?"off":value;}
        }
        public string IntroMode {
            get {return introMode;}
            set {
                // Never replace an old silent effect with an unsolicited film.
                RemovedIntroMode=value=="short"||value=="still";
                introMode=RemovedIntroMode?"off":value;
            }
        }
        public string AudioMode { get; set; }
        public bool? TopLight { get; set; }
        public bool NeedsSession { get { return !NativeLaunch && (SidebarMode=="orbit" || SidebarMode=="art" || (Enabled && Strength>0) || (SidebarMode == "independent" && Sidebar.Enabled && Sidebar.Strength>0)); } }
        public string SidebarMode { get; set; }
        public PictureOptions Sidebar { get; set; }

        internal Options Copy()
        {
            var copy = (Options)MemberwiseClone();
            copy.ShortenRepeats = ShortenRepeats;
            copy.Sidebar = Sidebar.CopyPicture();
            return copy;
        }
        // Slider and drag handlers should never serialize the settings on each tick.
        internal bool SameAs(Options other)
        {
            return SameAs(other,true);
        }
        internal bool SameAs(Options other,bool includeLocalSettings,bool includeRuntime=true)
        {
            return SamePicture(other) && Sidebar.SamePicture(other.Sidebar) &&
                Reading == other.Reading && ReadWidth == other.ReadWidth && Edge == other.Edge &&
                OrbitOpacity == other.OrbitOpacity && ArtOpacity == other.ArtOpacity && ArtScale == other.ArtScale &&
                Frost == other.Frost && Light == other.Light &&
                NativeLaunch == other.NativeLaunch && RepairIcon == other.RepairIcon &&
                Glint == other.Glint && AppearanceVersion == other.AppearanceVersion &&
                HeaderMotif == other.HeaderMotif && NavigationMotif == other.NavigationMotif &&
                ComposerMotif == other.ComposerMotif && MessageMotif == other.MessageMotif &&
                (!includeLocalSettings || (SameLocalLook(other) && DarkStudio == other.DarkStudio && TaskOverview == other.TaskOverview && TaskAlerts == other.TaskAlerts &&
                    Companion == other.Companion && ActivityPosition == other.ActivityPosition && TaskToolOnly == other.TaskToolOnly)) &&
                PixelTrim == other.PixelTrim &&
                Crown == other.Crown && CrownHue == other.CrownHue &&
                DuoFrame == other.DuoFrame && StillWallpaper == other.StillWallpaper &&
                PortraitScale == other.PortraitScale && Motif == other.Motif && FocusFade == other.FocusFade && DecorIntensity == other.DecorIntensity &&
                PortraitFrame == other.PortraitFrame && WorkspaceStyle == other.WorkspaceStyle && StyleMessages == other.StyleMessages &&
                StyleComposer == other.StyleComposer && StyleNavigation == other.StyleNavigation &&
                (!includeRuntime || (Energy == other.Energy && IntroBeforeNative == other.IntroBeforeNative && IntroMode == other.IntroMode &&
                    FirstLight == other.FirstLight && AudioMode == other.AudioMode && ThemeIntro == other.ThemeIntro && HoldMs == other.HoldMs &&
                    RepeatMinutes == other.RepeatMinutes && ShortenRepeats == other.ShortenRepeats &&
                    Music == other.Music && Voice == other.Voice && Effects == other.Effects)) &&
                TopLight == other.TopLight &&
                SidebarMode == other.SidebarMode;
        }

        public Options()
        {
            MotionPolicy="theme";
            OrbitOpacity=62; ArtOpacity=52; ArtScale=200;
            Reading=68; ReadWidth=58; Edge=115; Light=62; Frost=86;
            Music=34; Voice=100; Effects=31; RepeatMinutes=10; HoldMs=3000;
            RepairIcon=true; Glint=true; Crown="aurora"; CrownHue="dawn";
            Companion="off";Energy="auto";ActivityPosition="auto";TaskAlerts=true;
            Motif="classic";PortraitScale=100;DecorIntensity=100;
            WorkspaceStyle="full";StyleMessages=StyleComposer=StyleNavigation=true;
            SidebarMode = "off";
            Sidebar = new PictureOptions { Strength = 18 };
        }
    }

    sealed class SettingsDialog : Form
    {
        public SettingsDialog(Options value, string defaultImage, Func<CropMetrics> metrics, Func<string> status, Action<IntPtr,Options> previewIntro, Func<bool,string> cleanCache)
        {
            if (value.Sidebar == null) value.Sidebar = new PictureOptions { Strength = 18 };
            Text = "龙娘外观设置";
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            Font = new Font("Microsoft YaHei UI", 9f);
            BackColor = Color.FromArgb(248, 247, 252);
            ForeColor = Color.FromArgb(42, 39, 62);
            ClientSize = new Size(740, 491);
            MinimumSize = new Size(560, 440);
            AutoScaleMode = AutoScaleMode.Font;
            FormBorderStyle = FormBorderStyle.Sizable;
            StartPosition = FormStartPosition.CenterScreen;
            MaximizeBox = MinimizeBox = false;

            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1, Padding = new Padding(12) };
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Controls.Add(layout);
            var mode = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 175 };
            mode.Items.AddRange(new object[] { "原生侧栏", "同图铺满侧栏", "侧栏单独设置", "紫瞳插画", "星轨观测仪" });
            mode.SelectedIndex = value.SidebarMode == "shared" ? 1 : value.SidebarMode == "independent" ? 2 : value.SidebarMode == "art" ? 3 : value.SidebarMode == "orbit" ? 4 : 0;
            var banner = new Panel { Height = 90, Dock = DockStyle.Top, Margin = new Padding(0,0,0,10), BackColor = Color.FromArgb(44,39,71) };
            var bannerTitle = new Label { Text = "龙娘外观", AutoSize = true, BackColor = Color.Transparent, ForeColor = Color.White, Font = new Font(Font.FontFamily, 19, FontStyle.Bold), Location = new Point(20,24) };
            banner.Controls.Add(bannerTitle);
            if (File.Exists(defaultImage))
            {
                Bitmap strip;
                using (var art = Image.FromFile(defaultImage))
                {
                    strip = new Bitmap(980,120);
                    using (var g = Graphics.FromImage(strip))
                    {
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        int height = Math.Min(art.Height,(int)(art.Width * .16));
                        g.DrawImage(art,new Rectangle(0,0,980,120),new Rectangle(0,(int)(art.Height*.399-height*.5),art.Width,height),GraphicsUnit.Pixel);
                        using (var shade = new LinearGradientBrush(new Rectangle(0,0,980,120),Color.FromArgb(248,43,37,65),Color.FromArgb(28,43,37,65),0f))
                            g.FillRectangle(shade,0,0,980,120);
                    }
                }
                banner.BackgroundImage = strip;
                banner.BackgroundImageLayout = ImageLayout.Stretch;
                banner.Disposed += delegate { strip.Dispose(); };
            }
            layout.Controls.Add(banner);

            var tabs = new TabControl { Dock = DockStyle.Fill };
            var chat = new PictureControls(value, defaultImage, true, metrics);
            var side = new PictureControls(value.Sidebar, defaultImage, false, metrics);
            var general = new TabPage("片头与窗口");
            var choices = new FlowLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(16), FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, BackColor = Color.White };
            general.Controls.Add(choices);
            var intro = Choice(IntroFilms.Labels, Array.IndexOf(IntroFilms.Keys,IntroFilms.Choice(value)));
            var audio = Choice(new[] { "音乐、音效与旁白", "仅音乐与音效", "静音" },
                Array.IndexOf(new[] { "all", "music", "mute" }, value.AudioMode));
            var light = new CheckBox { Text = "标题栏显示晶体淡光", AutoSize = true, Checked = value.TopLight == true };
            audio.Enabled = value.IntroMode!="off";
            intro.SelectedIndexChanged += delegate {
                IntroFilms.Choose(value,IntroFilms.Keys[intro.SelectedIndex]);
                audio.Enabled=value.IntroMode!="off";
            };
            var play = new Button { Text = "预览一次", AutoSize = true };
            play.Click += delegate {
                var demo=value.Copy();
                demo.AudioMode=new[] { "all", "music", "mute" }[audio.SelectedIndex];
                previewIntro(Handle,demo);
            };
            choices.Controls.Add(Row(LabelFor("启动片头"), intro, play));
            choices.Controls.Add(Row(LabelFor("片头声音"), audio));
            choices.Controls.Add(Row(LabelFor("侧栏外观"), mode));
            choices.Controls.Add(Row(light));
            var cache = new Button { Text = "清理闲置壁纸缓存", AutoSize = true };
            var cacheStatus = new Label { AutoSize = true, Margin = new Padding(8,7,3,0) };
            try { cacheStatus.Text = cleanCache(false); } catch (IOException) { cacheStatus.Text = "暂时无法读取缓存"; }
            cache.Click += delegate { try { cacheStatus.Text = cleanCache(true); } catch (Exception ex) { cacheStatus.Text = ex.Message; } };
            choices.Controls.Add(Row(cache, cacheStatus));
            tabs.TabPages.Add(general);
            var chatTab = new TabPage("聊天壁纸");
            var sideTab = new TabPage("侧栏");
            chatTab.Controls.Add(chat);
            sideTab.Controls.Add(side);
            Disposed += delegate { if (!sideTab.IsDisposed) sideTab.Dispose(); };
            tabs.TabPages.Add(chatTab);
            if (mode.SelectedIndex == 2) tabs.TabPages.Add(sideTab);
            chat.UseSharedCrop(mode.SelectedIndex == 1);
            mode.SelectedIndexChanged += delegate {
                chat.UseSharedCrop(mode.SelectedIndex == 1);
                if (mode.SelectedIndex == 2)
                {
                    if (!tabs.TabPages.Contains(sideTab)) tabs.TabPages.Add(sideTab);
                }
                else tabs.TabPages.Remove(sideTab);
            };
            layout.Controls.Add(tabs);
            tabs.SelectedIndexChanged += delegate {
                if (WindowState == FormWindowState.Normal)
                {
                    int target = tabs.SelectedTab == general ? 491 : 725;
                    var area = Screen.FromControl(this).WorkingArea;
                    Height = Math.Min(area.Height, target + Height - ClientSize.Height);
                    if (Bottom > area.Bottom) Top = Math.Max(area.Top, area.Bottom - Height);
                }
            };

            var save = new Button { Text = "保存", AutoSize = true, Padding = new Padding(8,1,8,1) };
            var cancel = new Button { Text = "取消", AutoSize = true, DialogResult = DialogResult.Cancel };
            save.BackColor = Color.FromArgb(76, 59, 109);
            save.ForeColor = Color.White;
            save.FlatStyle = FlatStyle.Flat;
            save.Text = "保存外观";
            var footer = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
            footer.Controls.Add(save);
            footer.Controls.Add(cancel);
            var message = new Label { Text = status(), AutoSize = true, MaximumSize = new Size(320, 0), Margin = new Padding(6, 8, 14, 0) };
            footer.Controls.Add(message);
            var feedback = new Timer { Interval = 1300 };
            feedback.Tick += delegate { message.Text = status(); };
            feedback.Start();
            Disposed += delegate { feedback.Dispose(); };
            layout.Controls.Add(footer);
            AcceptButton = save;
            CancelButton = cancel;
            save.Click += delegate {
                chat.Save();
                side.Save();
                value.AudioMode = new[] { "all", "music", "mute" }[audio.SelectedIndex];
                value.TopLight = light.Checked;
                value.SidebarMode = mode.SelectedIndex == 1 ? "shared" : mode.SelectedIndex == 2 ? "independent" : mode.SelectedIndex == 3 ? "art" : mode.SelectedIndex == 4 ? "orbit" : "off";
                DialogResult = DialogResult.OK;
            };
        }
    }

    static ComboBox Choice(string[] labels, int selected)
    {
        var box = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 190 };
        box.Items.AddRange(labels);
        box.SelectedIndex = Math.Max(0, selected);
        return box;
    }

    sealed class PictureControls : FlowLayoutPanel
    {
        readonly PictureOptions value;
        readonly CheckBox enabled = new CheckBox { AutoSize = true };
        readonly TextBox file = new TextBox { ReadOnly = true, Width = 237 };
        readonly ComboBox fit = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 125 };
        readonly NumericUpDown strength = new NumericUpDown { Minimum = 0, Maximum = 100, Width = 65 };
        readonly NumericUpDown blur = new NumericUpDown { Minimum = 0, Maximum = 16, Width = 65 };
        readonly NumericUpDown zoom = new NumericUpDown { Minimum = 100, Maximum = 250, Width = 65, Increment = 5 };
        readonly ComboBox aspect = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 120 };
        readonly ComboBox fade = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 125 };
        readonly Button fadePicker = new Button { AutoSize = true };
        readonly CropPreview preview;
        Color fadeColor;
        string image;

        public PictureControls(PictureOptions value, string defaultImage, bool chat, Func<CropMetrics> metrics)
        {
            this.value = value;
            Dock = DockStyle.Fill;
            Padding = new Padding(12);
            BackColor = Color.White;
            AutoScroll = true;
            FlowDirection = FlowDirection.TopDown;
            WrapContents = false;

            enabled.Text = chat ? "显示聊天背景" : "显示侧栏背景";
            enabled.Checked = value.Enabled;
            Controls.Add(enabled);
            image = value.Image;
            file.Text = Path.GetFileName(image ?? defaultImage);
            var choose = new Button { Text = "选择图片…", AutoSize = true };
            var reset = new Button { Text = "用片头图", AutoSize = true };
            Controls.Add(Row(file, choose, reset));
            choose.Click += delegate {
                using (var picker = new OpenFileDialog { Filter = "图片|*.png;*.jpg;*.jpeg", CheckFileExists = true })
                {
                    if (picker.ShowDialog(FindForm()) != DialogResult.OK) return;
                    if (!ValidImage(picker.FileName))
                    {
                        MessageBox.Show(FindForm(), "请选择不超过 12 MB、边长不超过 4096 像素的 PNG 或 JPEG。", "选择图片");
                        return;
                    }
                    image = picker.FileName;
                    file.Text = Path.GetFileName(image);
                    preview.LoadPicture(image);
                }
            };
            reset.Click += delegate {
                image = null;
                file.Text = Path.GetFileName(defaultImage);
                preview.LoadPicture(defaultImage);
                preview.ResetAnchor();
                zoom.Value = 100;
            };
            fit.Items.AddRange(new object[] { "裁切铺满", "完整显示" });
            fit.SelectedIndex = value.Contain ? 1 : 0;
            strength.Value = Math.Max(0, Math.Min(100, value.Strength));
            blur.Value = Math.Max(0, Math.Min(16, value.Blur));
            zoom.Value = Math.Max(100, Math.Min(250, value.Zoom));
            Controls.Add(Row(LabelFor("壁纸可见度 (%)"), strength));
            var advanced = new CheckBox { Text = "高级构图与渐变", AutoSize = true };
            Controls.Add(advanced);
            var details = new FlowLayoutPanel { AutoSize = true, Visible = false, FlowDirection = FlowDirection.TopDown, WrapContents = false };
            Controls.Add(details);
            advanced.CheckedChanged += delegate { details.Visible = advanced.Checked; };
            details.Controls.Add(Row(LabelFor("铺放方式"), fit, LabelFor("模糊 (px)"), blur));
            details.Controls.Add(Row(LabelFor("构图缩放 (%)"), zoom, LabelFor("预览比例"), aspect));
            aspect.Items.AddRange(chat
                ? new object[] { "当前窗口", "窄窗口 4:3", "宽窗口 16:9", "超宽 21:9" }
                : new object[] { "当前侧栏", "窄侧栏 1:5", "常规侧栏 1:3", "宽侧栏 1:2" });
            aspect.SelectedIndex = 0;
            fade.Items.AddRange(new object[] { "跟随原生底色", "自动取色", "自定义颜色" });
            fade.SelectedIndex = value.FadeMode == "auto" ? 1 : value.FadeMode == "custom" ? 2 : 0;
            fadeColor = ParseColor(value.FadeColor);
            details.Controls.Add(Row(LabelFor("渐变颜色"), fade, fadePicker));
            var center = new Button { Text = "居中", AutoSize = true };
            var dark = new CheckBox { Text = "深色预览", AutoSize = true };
            Controls.Add(Row(new Label {
                Text = "拖动预览中的图片调整构图，也可以滚轮缩放。", AutoSize = true, TextAlign = ContentAlignment.MiddleLeft,
                Margin = new Padding(3, 7, 8, 0)
            }, center, dark));
            preview = new CropPreview(metrics, chat) { Size = new Size(629, 300) };
            preview.AnchorX = Math.Max(0, Math.Min(100, value.CropX));
            preview.AnchorY = Math.Max(0, Math.Min(100, value.CropY));
            preview.LoadPicture(image ?? defaultImage);
            Controls.Add(preview);
            Resize += delegate { preview.Width = Math.Max(240, ClientSize.Width - Padding.Horizontal - SystemInformation.VerticalScrollBarWidth - 12); };
            dark.CheckedChanged += delegate { preview.Dark = dark.Checked; preview.Invalidate(); };
            center.Click += delegate { preview.ResetAnchor(); };
            fadePicker.Click += delegate {
                using (var chooser = new ColorDialog { Color = fadeColor, FullOpen = true })
                {
                    if (chooser.ShowDialog(FindForm()) != DialogResult.OK) return;
                    fadeColor = chooser.Color;
                    RefreshPreview();
                }
            };
            preview.MouseWheel += delegate(object sender, MouseEventArgs e) {
                zoom.Value = Math.Max(zoom.Minimum, Math.Min(zoom.Maximum, zoom.Value + (e.Delta > 0 ? 5 : -5)));
            };
            fit.SelectedIndexChanged += delegate { RefreshPreview(); };
            enabled.CheckedChanged += delegate { RefreshPreview(); };
            strength.ValueChanged += delegate { RefreshPreview(); };
            zoom.ValueChanged += delegate { RefreshPreview(); };
            blur.ValueChanged += delegate { RefreshPreview(); };
            aspect.SelectedIndexChanged += delegate { RefreshPreview(); };
            fade.SelectedIndexChanged += delegate { RefreshPreview(); };
            RefreshPreview();
        }

        public void UseSharedCrop(bool shared)
        {
            fit.Enabled = !shared;
            preview.Shared = shared;
            RefreshPreview();
        }

        void RefreshPreview()
        {
            preview.Contain = fit.SelectedIndex == 1;
            preview.Intensity = enabled.Checked ? (int)strength.Value : 0;
            preview.Zoom = (int)zoom.Value;
            preview.Blur = (int)blur.Value;
            preview.AspectPreset = aspect.SelectedIndex;
            preview.FadeMode = fade.SelectedIndex;
            preview.FadeColor = fadeColor;
            fadePicker.Enabled = fade.SelectedIndex == 2;
            fadePicker.Text = "选择 " + HexColor(fadeColor);
            preview.Invalidate();
        }

        public void Save()
        {
            value.Enabled = enabled.Checked;
            value.Image = image;
            value.Contain = fit.SelectedIndex == 1;
            value.Strength = (int)strength.Value;
            value.Blur = (int)blur.Value;
            value.CropX = (int)Math.Round(preview.AnchorX);
            value.CropY = (int)Math.Round(preview.AnchorY);
            value.Zoom = (int)zoom.Value;
            value.FadeMode = fade.SelectedIndex == 1 ? "auto" : fade.SelectedIndex == 2 ? "custom" : "native";
            value.FadeColor = HexColor(fadeColor);
        }

        static Color ParseColor(string value)
        {
            if (!string.IsNullOrEmpty(value) && value.Length == 7 && value[0] == '#')
            {
                int rgb;
                if (int.TryParse(value.Substring(1), System.Globalization.NumberStyles.HexNumber,
                    System.Globalization.CultureInfo.InvariantCulture, out rgb))
                    return Color.FromArgb(255, (rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255);
            }
            return Color.FromArgb(239, 231, 255);
        }

        static string HexColor(Color color)
        {
            return string.Format("#{0:X2}{1:X2}{2:X2}", color.R, color.G, color.B);
        }

        static bool ValidImage(string path)
        {
            try
            {
                if (new FileInfo(path).Length > 12 * 1024 * 1024) return false;
                using (var picture = System.Drawing.Image.FromFile(path))
                    return picture.Width <= 4096 && picture.Height <= 4096 &&
                        (picture.RawFormat.Equals(System.Drawing.Imaging.ImageFormat.Png) ||
                         picture.RawFormat.Equals(System.Drawing.Imaging.ImageFormat.Jpeg));
            }
            catch (ArgumentException) { return false; }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }
    }

    sealed class CropPreview : Control
    {
        readonly Func<CropMetrics> metrics;
        readonly bool chat;
        readonly Timer refresh = new Timer { Interval = 750 };
        Bitmap picture;
        Point pointer;
        RectangleF view, drawn;
        public bool Shared, Contain, Dark;
        public int AspectPreset, Zoom = 100, Intensity = 28;
        int blur;
        Bitmap softened;
        public int Blur
        {
            set
            {
                if (blur == value) return;
                blur = value;
                UpdateSoftened();
            }
        }
        void UpdateSoftened()
        {
            if (softened != null) { softened.Dispose(); softened = null; }
            if (picture == null || blur == 0) return;
            // Sample at the preview scale; the live wallpaper uses a CSS blur in device pixels.
            int step = Math.Max(2,blur * 2);
            softened = new Bitmap(Math.Max(1,picture.Width / step),Math.Max(1,picture.Height / step));
            using (var g = Graphics.FromImage(softened))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(picture,new Rectangle(0,0,softened.Width,softened.Height));
            }
        }
        public int FadeMode;
        public Color FadeColor;
        public float AnchorX = 50, AnchorY = 50;

        public CropPreview(Func<CropMetrics> metrics, bool chat)
        {
            this.metrics = metrics;
            this.chat = chat;
            DoubleBuffered = true;
            SetStyle(ControlStyles.Selectable | ControlStyles.ResizeRedraw, true);
            refresh.Tick += delegate { if (Visible && AspectPreset == 0) Invalidate(); };
            refresh.Start();
            Cursor = Cursors.SizeAll;
        }

        public void LoadPicture(string path)
        {
            if (picture != null) picture.Dispose();
            picture = null;
            try
            {
                using (var original = System.Drawing.Image.FromFile(path))
                {
                    var scale = Math.Min(1.0, 1500.0 / Math.Max(original.Width, original.Height));
                    picture = new Bitmap(original, new Size(Math.Max(1, (int)Math.Round(original.Width * scale)),
                        Math.Max(1, (int)Math.Round(original.Height * scale))));
                }
            }
            catch (ArgumentException) { }
            catch (IOException) { }
            UpdateSoftened();
            Invalidate();
        }

        public void ResetAnchor()
        {
            AnchorX = AnchorY = 50;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var m = metrics();
            var width = Math.Max(1, Shared ? m.SharedWidth : chat ? m.ChatWidth : m.SideWidth);
            var height = Math.Max(1, Shared ? m.SharedHeight : chat ? m.ChatHeight : m.SideHeight);
            if (!chat && width < 30) { width = 285; height = 820; }
            if (AspectPreset != 0)
            {
                float factor = chat
                    ? (AspectPreset == 1 ? 4f / 3 : AspectPreset == 2 ? 16f / 9 : 21f / 9)
                    : (AspectPreset == 1 ? 1f / 5 : AspectPreset == 2 ? 1f / 3 : 1f / 2);
                width = Math.Max(1, (int)(height * factor));
            }
            float scale = Math.Min((ClientSize.Width - 12f) / width, (ClientSize.Height - 12f) / height);
            if (scale <= 0) return;
            float w = width * scale, h = height * scale;
            view = new RectangleF((ClientSize.Width - w) / 2, (ClientSize.Height - h) / 2, w, h);
            var g = e.Graphics;
            g.Clear(SystemColors.Control);
            var native = Dark ? Color.FromArgb(38,34,50) : Color.FromArgb(239, 231, 255);
            using (var surface = new SolidBrush(native))
                g.FillRectangle(surface, view);
            var state = g.Save();
            g.SetClip(view);
            if (picture != null)
            {
                float fit = Contain && !Shared
                    ? Math.Min(w / picture.Width, h / picture.Height)
                    : Math.Max(w / picture.Width, h / picture.Height);
                float zoomed = fit * Zoom / 100;
                float imageWidth = picture.Width * zoomed, imageHeight = picture.Height * zoomed;
                drawn = new RectangleF(view.X + Position(w, imageWidth, AnchorX),
                    view.Y + Position(h, imageHeight, AnchorY), imageWidth, imageHeight);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                using (var opacity = new ImageAttributes())
                {
                    opacity.SetColorMatrix(new ColorMatrix { Matrix33 = Intensity / 100f });
                    var sample = softened ?? picture;
                    g.DrawImage(sample, Rectangle.Round(drawn), 0, 0, sample.Width, sample.Height,
                        GraphicsUnit.Pixel, opacity);
                }
            }
            if (picture != null)
            {
                float topDepth = Math.Min(152, Math.Max(70, height * .12f)) * scale;
                float bottomDepth = Math.Min(184, Math.Max(96, height * .165f)) * scale;
                float topStart = view.Top + (m.FadeTop - (Shared ? 0 : chat ? m.ChatTop : m.SideTop)) * scale;
                var tint = FadeMode == 2 ? FadeColor : FadeMode == 1
                    ? SampleFadeColor(native, topStart + topDepth * .45f)
                    : native;
                var chrome = Dark ? Color.FromArgb(31,29,40) : Color.FromArgb(242, 237, 245);
                var topColor = Mix(native, tint, .26);
                var bridge = Mix(chrome, topColor, .37);
                var bottomColor = Mix(native, SampleFadeColor(native, view.Bottom - bottomDepth * .38f), Intensity / 100.0);
                if (topStart > view.Top)
                {
                    using (var topFill = new SolidBrush(chrome))
                        g.FillRectangle(topFill, view.X, view.Top, w, topStart - view.Top);
                }
                PaintFade(g, new RectangleF(view.X, topStart, w, Math.Max(1, topDepth)),
                    new[] { chrome, Color.FromArgb(222, bridge), Color.FromArgb(117, topColor),
                        Color.FromArgb(23, topColor), Color.FromArgb(0, topColor) },
                    new[] { 0f, .22f, .48f, .75f, 1f });
                PaintFade(g, new RectangleF(view.X, view.Bottom - bottomDepth, w, Math.Max(1, bottomDepth)), bottomColor,
                    new[] { 0, 51, 153, 209 }, new[] { 0f, .32f, .68f, 1f });
            }
            if (Shared && m.SideWidth > 0)
            {
                var split = view.X + w * Math.Min(.8f, (float)m.SideWidth / Math.Max(1, m.SharedWidth));
                using (var divider = new Pen(Color.FromArgb(110, 64, 57, 92)) { DashStyle = DashStyle.Dash })
                    g.DrawLine(divider, split, view.Top, split, view.Bottom);
            }
            if (chat && w > 180 && h > 95)
            {
                float x = view.X + w * (Shared ? .29f : .12f), y = view.Y + h * .27f;
                using (var ink = new SolidBrush(Dark ? Color.FromArgb(239,234,250) : Color.FromArgb(60, 53, 80)))
                using (var paper = new SolidBrush(Dark ? Color.FromArgb(215,43,39,55) : Color.FromArgb(202, 251, 249, 254)))
                {
                    g.DrawString("今天想做点什么？", Font, ink, x, y);
                    g.FillRectangle(paper, x, y + 24, w * .54f, 25);
                    g.DrawString("print('Hello, Codex')", Font, ink, x + 6, y + 27);
                    g.FillRectangle(paper, x, view.Bottom - 34, w * .58f, 26);
                    g.DrawString("输入消息…", Font, ink, x + 7, view.Bottom - 30);
                }
            }
            g.Restore(state);
            g.DrawRectangle(SystemPens.ControlDark, Rectangle.Round(view));
        }

        static float Position(float span, float image, float anchor)
        {
            return (span - image) * (image > span ? anchor / 100 : .5f);
        }

        static void PaintFade(Graphics graphics, RectangleF area, Color color, int[] opacity, float[] positions)
        {
            PaintFade(graphics, area, Array.ConvertAll(opacity, alpha => Color.FromArgb(alpha, color)), positions);
        }

        static void PaintFade(Graphics graphics, RectangleF area, Color[] colors, float[] positions)
        {
            using (var gradient = new LinearGradientBrush(area, colors[0], colors[colors.Length - 1], LinearGradientMode.Vertical))
            {
                gradient.InterpolationColors = new ColorBlend { Colors = colors, Positions = positions };
                graphics.FillRectangle(gradient, area);
            }
        }

        Color SampleFadeColor(Color native, float y)
        {
            if (y < drawn.Top || y > drawn.Bottom) return native;
            int red = 0, green = 0, blue = 0, weight = 0;
            int row = Math.Max(0, Math.Min(picture.Height - 1, (int)((y - drawn.Top) * picture.Height / drawn.Height)));
            for (int i = 0; i < 24; i++)
            {
                var x = view.Left + view.Width * (i + .5f) / 24;
                int column = Math.Max(0, Math.Min(picture.Width - 1,
                    (int)((x - drawn.Left) * picture.Width / drawn.Width)));
                var color = picture.GetPixel(column, row);
                weight += color.A;
                red += color.R * color.A;
                green += color.G * color.A;
                blue += color.B * color.A;
            }
            if (weight == 0) return native;
            return Color.FromArgb(red / weight, green / weight, blue / weight);
        }

        static Color Mix(Color native, Color sample, double weight)
        {
            return Color.FromArgb(
                (int)Math.Round(native.R + (sample.R - native.R) * weight),
                (int)Math.Round(native.G + (sample.G - native.G) * weight),
                (int)Math.Round(native.B + (sample.B - native.B) * weight));
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left || !view.Contains(e.Location)) return;
            Focus();
            pointer = e.Location;
            Capture = true;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!Capture || picture == null) return;
            if (drawn.Width > view.Width + 1)
                AnchorX = Clamp(AnchorX - (e.X - pointer.X) * 100 / (drawn.Width - view.Width));
            if (drawn.Height > view.Height + 1)
                AnchorY = Clamp(AnchorY - (e.Y - pointer.Y) * 100 / (drawn.Height - view.Height));
            pointer = e.Location;
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Left) Capture = false;
        }

        static float Clamp(float value) { return Math.Max(0, Math.Min(100, value)); }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                refresh.Dispose();
                if (softened != null) softened.Dispose();
                if (picture != null) picture.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    static Label LabelFor(string name)
    {
        return new Label { Text = name, AutoSize = true, MinimumSize = new Size(80,26), TextAlign = ContentAlignment.MiddleLeft };
    }

    static FlowLayoutPanel Row(params Control[] controls)
    {
        var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(3,4,3,6) };
        row.Controls.AddRange(controls);
        return row;
    }
}
