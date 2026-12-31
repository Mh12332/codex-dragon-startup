using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Opt = ChatWallpaper.Options;

// The filename carries the stable ID and display name. A library item is
// exactly one self-contained .dragon, independent of the source and cache.
sealed partial class ThemeLibrary
{
    internal sealed class Entry
    {
        internal readonly string Id, Name;
        internal readonly DateTime SavedUtc;
        internal readonly long Length;
        internal readonly string Folder;

        internal Entry(FileInfo info, string id, string name)
        {
            Folder = info.DirectoryName;
            Id = id;
            Name = name;
            SavedUtc = info.LastWriteTimeUtc;
            Length = info.Length;
        }
    }

    const string Extension = ".dragon";
    const int MaxCover = 128 * 1024;
    readonly ChatWallpaper store;
    readonly string root, folder, eye;
    internal ThemeLibrary(ChatWallpaper store, string root, string eye)
    {
        this.store = store;
        this.root = Path.GetFullPath(root);
        this.eye = eye;
        folder = Path.Combine(this.root, "themes");
    }

    static string CleanName(string value)
    {
        string name = (value ?? "").Trim().Normalize();
        if (name.Length == 0 || name.Length > 40)
            throw new ArgumentException("主题名称需为 1 至 40 个字符。");
        if (name.EndsWith(".", StringComparison.Ordinal) || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
            name.Any(c => Char.IsControl(c) || (c >= '\u202A' && c <= '\u202E') || (c >= '\u2066' && c <= '\u2069')))
            throw new ArgumentException("名称不能含路径、特殊符号或结尾的句点。");
        return name;
    }

    bool Available(bool create = false)
    {
        foreach (string path in new[] {root, folder})
        {
            // Directory.Exists silently returns false for access errors too.
            // Only a confirmed absence should be reported as an empty shelf.
            FileAttributes attributes;
            try { attributes = File.GetAttributes(path); }
            catch (Exception ex)
            {
                if (!(ex is FileNotFoundException || ex is DirectoryNotFoundException)) throw;
                if (!create) return false;
                Directory.CreateDirectory(path);
                attributes = File.GetAttributes(path);
            }
            if ((attributes & FileAttributes.ReparsePoint) != 0)
                throw new IOException("主题库目录是链接，已停止操作。");
            if ((attributes & FileAttributes.Directory) == 0)
                throw new IOException("主题库目录暂不可用，原有计划会保留。");
        }
        return true;
    }

    static Entry Inspect(FileInfo file)
    {
        if (!file.Exists || (file.Attributes & FileAttributes.ReparsePoint) != 0) return null;
        string key = file.Name;
        if (key.Length <= 33 + Extension.Length || key[32] != '.' || !key.EndsWith(Extension, StringComparison.Ordinal)) return null;
        Guid id;
        if (!Guid.TryParseExact(key.Substring(0,32),"N",out id)) return null;
        string name = key.Substring(33,key.Length - 33 - Extension.Length);
        try { if (CleanName(name) != name) return null; }
        catch (ArgumentException) { return null; }
        return new Entry(file,key.Substring(0,32),name);
    }

    internal Entry[] List()
    {
        if (!Available()) return new Entry[0];
        return new DirectoryInfo(folder).EnumerateFiles("*"+Extension)
            .Select(Inspect).Where(e => e != null).OrderByDescending(e => e.SavedUtc)
            .ThenBy(e => e.Name, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    // Before retiring IDs take a fresh inventory while writers are excluded.
    // An unavailable shelf is an error, not permission to clear the plan.
    internal Entry[] StableList()
    {
        if (!Available()) return new Entry[0];
        using (Lock()) return List();
    }

    // Never accept a path from the UI. Re-check the listing before opening or
    // mutating an item so a stale window cannot delete a changed snapshot.
    string Resolve(Entry item)
    {
        var changed = new IOException("主题已被移动或修改，请刷新主题库后重试。");
        Guid id;
        if (item == null || !String.Equals(item.Folder,folder,StringComparison.OrdinalIgnoreCase) ||
            !Guid.TryParseExact(item.Id,"N",out id) || CleanName(item.Name) != item.Name || !Available())
            throw changed;
        var file = new FileInfo(Path.Combine(folder,item.Id+"."+item.Name+Extension));
        var current = Inspect(file);
        if (current == null || current.SavedUtc != item.SavedUtc || current.Length != item.Length) throw changed;
        return file.FullName;
    }

    // Hold the lock only for the final name check and filesystem change.
    // Decoding, encoding and serializing large wallpapers stay outside it.
    FileStream Lock()
    {
        if (!Available()) throw new IOException("未找到主题库，请刷新后重试。");
        string path = Path.Combine(folder,".library.lock");
        for (int attempt=0; ; attempt++)
        {
            try { return new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None,1,FileOptions.DeleteOnClose); }
            catch (IOException ex)
            {
                if (attempt >= 20) throw new IOException("暂时无法写入主题库，请稍后重试。",ex);
                Thread.Sleep(10);
            }
        }
    }

    void CheckUnique(string name, Entry except = null)
    {
        if (List().Any(e => (except == null || e.Id != except.Id || e.Name != except.Name) &&
            String.Equals(name,e.Name,StringComparison.OrdinalIgnoreCase)))
            throw new IOException("已有同名主题，请换一个名称。");
    }

    internal Entry Save(string name, Opt draft)
    {
        name = CleanName(name);
        CheckUnique(name);
        var json = new JavaScriptSerializer();
        var copy = json.Deserialize<Opt>(json.Serialize(draft));
        if (copy == null) throw new InvalidDataException("主题内容为空。");
        ThemeFile.Normalize(copy);
        Available(true);
        string id = Guid.NewGuid().ToString("N");
        string pending = Path.Combine(folder,id+".pending");
        string target = Path.Combine(folder,id+"."+name+Extension);
        try
        {
            ThemeFile.Write(pending,copy,MakeCover(copy));
            using (Lock())
            {
                CheckUnique(name);
                File.Move(pending,target);
                return new Entry(new FileInfo(target),id,name);
            }
        }
        finally { if (File.Exists(pending)) File.Delete(pending); }
    }

    internal Entry Rename(Entry item,string name)
    {
        name = CleanName(name);
        using (Lock())
        {
            string old = Resolve(item);
            if (item.Name == name) return item;
            CheckUnique(name,item);
            string target = Path.Combine(folder,item.Id+"."+name+Extension);
            File.Move(old,target);
            return new Entry(new FileInfo(target),item.Id,name);
        }
    }

    internal void Delete(Entry item, Entry replacement = null)
    {
        using (Lock())
        {
            if (replacement != null)
            {
                if (item == null || replacement.Id == item.Id) throw new IOException("请另选一套主题。");
                Resolve(replacement);
            }
            File.Delete(Resolve(item));
        }
    }

    internal Opt Load(Entry item)
    {
        string path = Resolve(item);
        try { return ThemeFile.Read(path,store); }
        catch (UnauthorizedAccessException) { throw new IOException("没有读取主题或写入壁纸缓存的权限。"); }
        catch (IOException) { throw; }
        catch (Exception ex) { throw new InvalidDataException("主题损坏或格式不兼容，请重新导入。",ex); }
    }

    byte[] MakeCover(Opt settings)
    {
        if (settings.NativeLaunch) return null;
        ChatWallpaper.PictureOptions picture = settings;
        if (!picture.Enabled || picture.Strength == 0)
        {
            if (settings.SidebarMode != "independent" || !settings.Sidebar.Enabled || settings.Sidebar.Strength == 0) return null;
            picture = settings.Sidebar;
        }
        string source = String.IsNullOrEmpty(picture.Image) ? eye : picture.Image;
        try
        {
            using (var input = ThemeFile.PreviewStream(source))
            {
                var frame = BitmapDecoder.Create(input,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None).Frames[0];
                int width = frame.PixelWidth, height = frame.PixelHeight;
                if ((long)width * height > 50000000) return null;
                input.Position = 0;
                var small = new BitmapImage();
                small.BeginInit();
                small.CacheOption = BitmapCacheOption.OnLoad;
                if (width >= height) small.DecodePixelWidth = Math.Min(width,420);
                else small.DecodePixelHeight = Math.Min(height,420);
                small.StreamSource = input;
                small.EndInit();
                var jpeg = new JpegBitmapEncoder { QualityLevel=82 };
                jpeg.Frames.Add(BitmapFrame.Create(new FormatConvertedBitmap(small,PixelFormats.Bgr24,null,0)));
                using (var output = new MemoryStream())
                {
                    jpeg.Save(output);
                    return output.Length <= MaxCover ? output.ToArray() : null;
                }
            }
        }
        catch (Exception) { return null; } // The snapshot itself is validated during export.
    }

    // Read only the optional first field. No image cache or settings changes
    // are needed to populate the gallery, even for a 12 MiB video.
    internal Stream OpenCover(Entry item)
    {
        try
        {
            using (var input = new StreamReader(Resolve(item),Encoding.ASCII,false))
            {
                foreach (char c in ThemeFile.CoverPrefix) if (input.Read() != c) return null;
                var text = new StringBuilder();
                char[] buffer = new char[4096];
                int count;
                while (text.Length <= (MaxCover+2)/3*4 && (count=input.Read(buffer,0,buffer.Length)) != 0)
                {
                    int end = Array.IndexOf(buffer,'"',0,count);
                    text.Append(buffer,0,end < 0 ? count : end);
                    if (end < 0) continue;
                    var data = Convert.FromBase64String(text.ToString());
                    if (data.Length > MaxCover) return null;
                    using (var check = new MemoryStream(data,false))
                    {
                        var jpeg = new JpegBitmapDecoder(check,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None);
                        if (jpeg.Frames[0].PixelWidth > 420 || jpeg.Frames[0].PixelHeight > 420) return null;
                    }
                    return new MemoryStream(data,false);
                }
            }
        }
        catch (Exception) { } // A missing or damaged thumbnail uses the gallery placeholder.
        return null;
    }
}
