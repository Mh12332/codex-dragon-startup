using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using Opt = ChatWallpaper.Options;

static class ThemeLibraryTests
{
    static int checks;
    static void Check(bool condition,string label)
    {
        if (!condition) throw new Exception(label);
        ++checks;
    }
    static void Refuse(Action action,string label)
    {
        try { action(); }
        catch (ArgumentException) { ++checks; return; }
        catch (IOException) { ++checks; return; }
        catch (InvalidDataException) { ++checks; return; }
        throw new Exception(label);
    }
    static string Snapshot(string directory,ThemeLibrary.Entry item)
    {
        return Path.Combine(directory,item.Id+"."+item.Name+".dragon");
    }
    static void Cover(ThemeLibrary library,ThemeLibrary.Entry item)
    {
        using (var stream = library.OpenCover(item))
        {
            Check(stream != null,"missing thumbnail");
            var image = BitmapFrame.Create(stream,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
            Check(image.PixelWidth > 0 && image.PixelHeight > 0 && image.PixelWidth <= 420 && image.PixelHeight <= 420,
                "invalid thumbnail dimensions");
        }
    }
    static void Exercise(string root)
    {
        var directory = Path.Combine(root,"themes");
        var eye = Path.Combine(root,"eye.png");
        using (var input = typeof(ThemeLibraryTests).Assembly.GetManifestResourceStream("dragon.orbit.png"))
        using (var output = File.Create(eye)) input.CopyTo(output);
        var store = new ChatWallpaper(root,eye);
        // Keep the source valid while making the former temporary filename
        // exceed MAX_PATH in both the main and sidebar caches.
        string longName=Path.Combine(root,new String('图',Math.Min(119,244-root.Length))+".png");
        File.Copy(eye,longName);
        var longStore=new ChatWallpaper(Path.Combine(root,"long"),eye);
        var custom=longStore.Read(new DragonContext.Preferences());
        custom.Image=longName;custom.Enabled=true;
        custom.Sidebar.Image=longName;custom.SidebarMode="independent";custom.Sidebar.Enabled=true;
        longStore.Save(custom);
        Check(Path.GetFileName(custom.Image).Length<=64 && ThemeFile.SameAsset(longName,custom.Image),"bounded cache path");
        Check(longStore.Read(new DragonContext.Preferences()).Sidebar.Image==custom.Image &&
            longStore.CacheImage(eye,true)==custom.Image && File.Exists(longName),"long name persists, immutable source, one verified cache");
        Check(Directory.GetFiles(Path.Combine(root,"long","wallpapers"),"*.tmp",SearchOption.AllDirectories).Length==0,
            "no pending cache files");
        var library = store.Library;
        Check(library == store.Library && library.List().Length == 0 && !Directory.Exists(directory),
            "empty listing must not write");
        var original = store.Read(new DragonContext.Preferences());
        original.Enabled = true;
        original.Image = eye;
        original.Strength = 43;
        store.Save(original);
        var settings = Path.Combine(root,"chat-wallpaper.json");
        string prior = File.ReadAllText(settings);
        var imported = Path.Combine(root,"external.dragon");
        ThemeFile.Write(imported,original);
        string source = File.ReadAllText(imported);
        var draft = ThemeFile.Read(imported,store);
        string longExport=Path.Combine(root,new string('名',235-root.Length)+".dragon");
        ThemeFile.Write(longExport,original);
        ThemeFile.Write(longExport,original);
        Check(ThemeFile.Read(longExport,store).Strength==43 && !Directory.EnumerateFiles(root,"*.tmp").Any(),
            "near-limit theme path supports new and replacement exports");
        byte[] png=File.ReadAllBytes(eye);
        string damagedArchive=Path.Combine(root,"incomplete.dragon");
        File.WriteAllText(damagedArchive,source.Replace(Convert.ToBase64String(png),Convert.ToBase64String(png,0,png.Length-12)));
        Refuse(()=>ThemeFile.Prepare(damagedArchive),"PNG header and dimensions are insufficient without a complete image");
        Check(library.List().Length==0 && File.ReadAllText(settings)==prior,"truncated image never enters shelf or settings");
        var first = Task.Run(()=>library.Save("  星轨 · Day  ",draft)).Result;
        Check(first.Name=="星轨 · Day" && first.SavedUtc.Kind==DateTimeKind.Utc,"canonical name and date");
        Check(library.List().Single().Id==first.Id,"new entry");
        Cover(library,first);
        string path = Snapshot(directory,first);
        string contents = File.ReadAllText(path);
        Check(!contents.Contains("eye.png") && !contents.Contains("external.dragon"),"excludes source paths");
        Check(!source.Contains("CoverJpeg") && ThemeFile.Read(path,store).Strength==43,"portable and standard export");
        draft.Strength = 91;
        Check(Task.Run(()=>library.Load(first)).Result.Strength==43,"independent immutable snapshot");
        var reopened = new ChatWallpaper(root,eye).Library;
        var copy = reopened.List().Single();
        Check(copy.Id==first.Id && reopened.Load(copy).Strength==43,"durable across sessions");
        Refuse(()=>library.Save("星轨 · DAY",draft),"case insensitive duplicate");
        foreach (var invalid in new[]{"","    ",".",@"..\outside","../outside","a:b","trailing.","\nA\nB","a|b",new string('字',41)})
            Refuse(()=>library.Save(invalid,draft),"invalid name "+invalid);
        Check(library.List().Length==1,"invalid names not persisted");
        var hidden = new Opt{IntroMode="off",AudioMode="mute",Enabled=false,Image=eye,SidebarMode="off"};
        hidden.Sidebar.Image=eye;
        var second=library.Save("隐藏",hidden);
        Check(library.OpenCover(second)==null && library.Load(second).Image==null &&
            library.Load(second).Sidebar.Image==null,"hidden media and cover excluded");
        Check(library.List()[0].SavedUtc>=library.List()[1].SavedUtc,"newest first");
        Refuse(()=>library.Rename(first,"隐藏"),"rename collision");
        var renamed=library.Rename(first,"清晨");
        Check(renamed.Id==first.Id && !File.Exists(path) && File.ReadAllText(Snapshot(directory,renamed))==contents,
            "rename preserves exact bytes and identity");
        Cover(library,renamed);
        Refuse(()=>library.Delete(first),"stale name");
        Check(reopened.OpenCover(first)==null,"stale cover");
        var loaded = library.Load(renamed);
        library.Delete(renamed);
        Check(library.List().Length==1 && !File.Exists(Snapshot(directory,renamed)),"delete single entry");
        Check(File.Exists(loaded.Image) && File.ReadAllText(imported)==source && File.ReadAllText(settings)==prior,
            "original theme, active image and settings survive delete");
        Refuse(()=>library.Load(renamed),"deleted snapshot");
        var fake=Path.Combine(directory,"my-file.dragon");
        File.WriteAllText(fake,source);
        Check(library.List().Length==1,"foreign file excluded");
        string damage=Snapshot(directory,second);
        File.WriteAllText(damage,"{bad");
        Refuse(()=>library.Delete(second),"refuse stale deletion after external change");
        var broken=library.List().Single();
        Refuse(()=>library.Load(broken),"malformed theme");
        Check(library.OpenCover(broken)==null,"damaged cover degrades");
        library.Delete(broken);
        Check(File.Exists(fake) && File.Exists(eye) && library.List().Length==0,"damaged entry removable in isolation");
        var plain = new Opt{IntroMode="full",AudioMode="all",Enabled=true};
        var implicitEye = library.Save("紫瞳",plain);
        Cover(library,implicitEye);
        var sidebar = new Opt{IntroMode="off",AudioMode="mute",Enabled=false,SidebarMode="independent"};
        sidebar.Sidebar.Image=eye;
        var side=library.Save("侧栏",sidebar);
        Cover(library,side);
        Check(File.Exists(library.Load(side).Sidebar.Image),"sidebar image independently restored");
        sidebar.NativeLaunch=true;
        var native=library.Save("原生",sidebar);
        Check(library.OpenCover(native)==null && library.Load(native).Sidebar.Image==null,"native appearance includes no photos");
        var invalidMedia = new Opt{IntroMode="still",AudioMode="mute",Enabled=true,Image=Path.Combine(root,"absent.png")};
        Refuse(()=>library.Save("不存在",invalidMedia),"invalid media");
        Check(library.List().Length==3 && !Directory.EnumerateFiles(directory,"*.pending").Any(),"failed saves are atomic");
        var attempts = Enumerable.Range(0,4).Select(i=>Task.Run(()=>{
            try { new ChatWallpaper(root,eye).Library.Save("并发",hidden);return true; }
            catch(IOException){return false;}
        })).ToArray();
        Task.WaitAll(attempts);
        Check(attempts.Count(t=>t.Result)==1 && library.List().Count(e=>e.Name=="并发")==1,
            "concurrent duplicate protection");
        var other = new ChatWallpaper(Path.Combine(root,"other"),eye).Library;
        other.Save("私有",hidden);
        Refuse(()=>other.Delete(implicitEye),"entries cannot cross storage roots");
        Check(library.Load(implicitEye).Enabled && other.List().Length==1,"both roots preserved");
        var moved=library.Rename(implicitEye,"重命名的替换主题");
        Refuse(()=>library.Delete(side,implicitEye),"refuse stale replacement");
        Check(library.List().Any(x=>x.Id==side.Id),"stale replacement preserves original");
        Refuse(()=>library.Delete(moved,moved),"refuse self-replacement");
        string bad=Path.Combine(root,"unreadable");
        Directory.CreateDirectory(bad);File.WriteAllText(Path.Combine(bad,"themes"),"not a directory");
        Refuse(()=>new ChatWallpaper(bad,eye).Library.List(),"unavailable shelf is not empty");
        string movie=Path.GetFullPath("client-theme/assets/Astra.mp4");
        if (File.Exists(movie))
        {
            byte[] poster=ThemeFile.MovieCover(File.ReadAllBytes(movie));
            string jpeg=Path.Combine(root,"cover.jpg");
            File.WriteAllBytes(jpeg,poster);
            ThemeFile.Validate(jpeg);
            File.WriteAllBytes(jpeg,poster.Take(poster.Length-2).ToArray());
            Refuse(()=>ThemeFile.Validate(jpeg),"truncated JPEG without EOI");
            var film = new Opt{IntroMode="full",AudioMode="all",Enabled=true,Image=movie};
            var motion = Task.Run(()=>library.Save("星轨",film)).Result;
            Cover(library,motion);
            Check(ThemeFile.SameAsset(Task.Run(()=>library.Load(motion)).Result.Image,movie),"video and cover");
        }
    }
    [STAThread] static void Main()
    {
        string root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"library-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try { Exercise(root); }
        finally { Directory.Delete(root,true); }
        Console.WriteLine("PASS "+checks+" local theme library checks");
    }
}
