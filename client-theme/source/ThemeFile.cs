using System;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using System.Windows.Media.Imaging;
using Opt=ChatWallpaper.Options;

static class ThemeFile
{
    const int Max=12*1024*1024;
    static JavaScriptSerializer Json(){return new JavaScriptSerializer{MaxJsonLength=36*1024*1024,RecursionLimit=12};}
    public static void Validate(string file){
        if(new FileInfo(file).Length>Max)throw new InvalidDataException("图片须小于 12 MB");
        using(var f=File.OpenRead(file)){
            var decoder=BitmapDecoder.Create(f,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None);
            var frame=decoder.Frames[0];
            if(!(decoder is PngBitmapDecoder || decoder is JpegBitmapDecoder)||frame.PixelWidth*(long)frame.PixelHeight>50000000)throw new InvalidDataException("请使用不超过 5000 万像素的 PNG 或 JPEG。");
        }
    }
    static string Pack(string path){
        if(string.IsNullOrEmpty(path))return null;
        Validate(path);return Convert.ToBase64String(File.ReadAllBytes(path));
    }
    static string Unpack(string value,ChatWallpaper store){
        if(String.IsNullOrEmpty(value))return null;
        var data=Convert.FromBase64String(value);
        if(data.Length<8||data.Length>Max)throw new InvalidDataException();
        string tmp=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")+(data[0]==137?".png":".jpg"));
        try {File.WriteAllBytes(tmp,data);Validate(tmp);return store.CacheImage(tmp);}
        finally{File.Delete(tmp);}
    }
    public static void Write(string file,Opt o){
        o.AppearanceVersion=2;
        o.Image=Pack(o.Image);o.Sidebar.Image=Pack(o.Sidebar.Image);
        File.WriteAllText(file,Json().Serialize(o));
    }
    static int Clamp(int n,int min,int max){return Math.Min(max,Math.Max(min,n));}
    static void Normalize(ChatWallpaper.PictureOptions p){
        p.Strength=Clamp(p.Strength,0,100);p.Blur=Clamp(p.Blur,0,16);p.Zoom=Clamp(p.Zoom,100,250);
        p.CropX=Clamp(p.CropX,0,100);p.CropY=Clamp(p.CropY,0,100);
        if(!System.Text.RegularExpressions.Regex.IsMatch(p.FadeColor??"","^#[0-9a-fA-F]{6}$"))p.FadeColor="#EFE7FF";
        if(p.FadeMode!="custom"&&p.FadeMode!="auto")p.FadeMode="native";
    }
    public static Opt Read(string file,ChatWallpaper store){
        if(new FileInfo(file).Length>36*1024*1024)throw new InvalidDataException();
        var o=Json().Deserialize<Opt>(File.ReadAllText(file));
        if(o==null||o.AppearanceVersion!=2||o.Sidebar==null||
           !new[]{"full","short","still","off"}.Contains(o.IntroMode)||
           !new[]{"all","music","mute"}.Contains(o.AudioMode)||
           !new[]{"off","art","shared","independent"}.Contains(o.SidebarMode))throw new InvalidDataException("无法读取该主题。");
        Normalize(o);Normalize(o.Sidebar);
        o.ArtOpacity=Clamp(o.ArtOpacity,10,85);o.ArtScale=Clamp(o.ArtScale,120,250);
        o.Reading=Clamp(o.Reading,0,100);o.ReadWidth=Clamp(o.ReadWidth,30,90);o.Edge=Clamp(o.Edge,60,200);
        o.Light=Clamp(o.Light,0,100);o.Frost=Clamp(o.Frost,0,100);o.RepeatMinutes=Clamp(o.RepeatMinutes,0,60);
        o.Music=Clamp(o.Music,0,100);o.Effects=Clamp(o.Effects,0,100);o.Voice=Clamp(o.Voice,0,100);o.HoldMs=Clamp(o.HoldMs,2800,9000);
        o.Image=Unpack(o.Image,store);o.Sidebar.Image=Unpack(o.Sidebar.Image,store);
        return o;
    }
}

static class Launcher {
    public static void Create(){
        var desktop=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        var exe=System.Windows.Forms.Application.ExecutablePath;
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        foreach(var name in new[]{"Codex · 龙娘版","龙娘外观中心"}){
            var path=Path.Combine(desktop,name+".lnk");
            dynamic shortcut=shell.CreateShortcut(path);
            if(File.Exists(path)&&!String.Equals(shortcut.TargetPath,exe,StringComparison.OrdinalIgnoreCase))
                throw new IOException("桌面已有同名快捷方式，已保留。");
            shortcut.TargetPath=exe;shortcut.WorkingDirectory=Path.GetDirectoryName(exe);
            shortcut.Arguments=name.StartsWith("Codex")?"--launch":"--settings";
            shortcut.IconLocation=exe+",0";shortcut.Description=name;shortcut.Save();
        }
    }
}
