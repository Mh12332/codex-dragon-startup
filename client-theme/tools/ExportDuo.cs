using System;
using System.IO;
using System.Security.Cryptography;
using Opt=ChatWallpaper.Options;

// Optional local export. Run beside assets/LunaSol.mp4. No user configuration,
// palette, task history or library is opened by this tool.
static class ExportDuo
{
    static string Sha256(string path){
        using(var file=File.OpenRead(path))
        using(var sha=SHA256.Create())
            return BitConverter.ToString(sha.ComputeHash(file)).Replace("-","");
    }

    static void WriteAndCheck(string path,Opt expected,ChatWallpaper store,string hash){
        ThemeFile.Write(path,expected);
        // Read through the actual importer. Both editions must still carry the
        // full movie so the reader can switch back to animation without a file.
        var read=ThemeFile.Read(path,store);
        if(!ThemeFile.IsMovie(read.Image)||Sha256(read.Image)!=hash)
            throw new InvalidDataException("导出的主题没有保留内置日月视频。");
        read.Image=expected.Image;
        if(!read.SameAs(expected)||read.LibraryId!=null||read.LocalPlan!=null||
            !read.DuoFrame||read.PortraitFrame||read.Crown!="syzygy"||
            read.CrownHue!="duet"||read.Motif!="duet"||read.SidebarMode!="shared")
            throw new InvalidDataException("导出主题的搭配回读不一致。");
    }

    static void Export(string folder){
        string animated=Path.Combine(folder,"日月同辉 · 动态循环.dragon");
        string reading=Path.Combine(folder,"日月同辉 · 静读轻雾.dragon");
        foreach(var path in new[]{animated,reading})
            if(File.Exists(path)||Directory.Exists(path))
                throw new IOException("已存在同名项目，请选择其他目录。"+Path.GetFileName(path));

        var live=new Opt{AppearanceVersion=2,IntroMode="short",ThemeIntro=true,AudioMode="mute"};
        DragonStudio.ApplyPreset(live,"lunasol",live.IntroMode);
        if(live.StillWallpaper||live.WorkspaceStyle!="full"||live.Image!=DragonContext.LunaSolPath)
            throw new InvalidDataException("请检查内置日月搭配。");
        ThemeFile.Validate(live.Image);
        string hash=Sha256(live.Image);
        var quiet=live.Copy();
        quiet.StillWallpaper=true;
        quiet.WorkspaceStyle="quiet";
        quiet.Strength=52;quiet.Reading=88;quiet.ReadWidth=62;
        quiet.DecorIntensity=52;quiet.Light=42;

        // ThemeFile.Write normally supports replacing an existing export.
        // Stage privately, then move without overwrite even if a name was
        // claimed between the initial check and publication.
        var stage=Directory.CreateDirectory(Path.Combine(folder,Path.GetRandomFileName()));
        string first=Path.Combine(stage.FullName,"1.dragon"),second=Path.Combine(stage.FullName,"2.dragon");
        try{
            // The importer appends a 64-character media hash and a temporary
            // suffix. Keep this root short for the .NET Framework path limit.
            var cache=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),Path.GetRandomFileName()));
            try{
                var store=new ChatWallpaper(cache.FullName,DragonContext.StillPath);
                WriteAndCheck(first,live,store,hash);
                WriteAndCheck(second,quiet,store,hash);
            }finally{cache.Delete(true);}
            File.Move(first,animated);
            File.Move(second,reading);
        }finally{
            File.Delete(first);File.Delete(second);
            stage.Delete();
        }
        Console.WriteLine(animated);
        Console.WriteLine(reading);
        Console.WriteLine("MP4 SHA-256  "+hash);
    }

    [STAThread]
    static int Main(string[] args){
        if(args.Length!=1||String.IsNullOrWhiteSpace(args[0])||args[0].StartsWith("-")||args[0].StartsWith("/")){
            Console.Error.WriteLine("用法  ExportDuo.exe <目标目录>");
            return 2;
        }
        try{
            Export(Path.GetFullPath(args[0]));
            return 0;
        }catch(Exception e){
            Console.Error.WriteLine("导出失败。"+e.Message);
            return 1;
        }
    }
}
