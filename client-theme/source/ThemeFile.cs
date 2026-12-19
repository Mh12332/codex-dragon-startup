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
    internal static bool IsMovie(string file){
        return String.Equals(Path.GetExtension(file),".mp4",StringComparison.OrdinalIgnoreCase);
    }
    internal static bool IsMp4(byte[] data){
        return data.Length>=16 && data[4]=='f' && data[5]=='t' && data[6]=='y' && data[7]=='p';
    }
    // The MP4 cover is also the still used by the sidebar, motion reduction and WPF.
    // Read metadata only, never open a second media player for previews.
    internal static byte[] MovieCover(byte[] data){
        if(!IsMp4(data)||data.Length>Max)throw new InvalidDataException("请选择 12 MiB 以内的 MP4。");
        for(int i=0;i+8<=data.Length;){
            uint size=BoxSize(data,i);
            if(size<8||size>data.Length-i)break;
            if(System.Text.Encoding.ASCII.GetString(data,i+4,4)=="moov"){
                int end=i+(int)size;
                for(int p=i+8;p+26<=end;p++){
                    if(data[p+4]!='c'||data[p+5]!='o'||data[p+6]!='v'||data[p+7]!='r'||
                       data[p+12]!='d'||data[p+13]!='a'||data[p+14]!='t'||data[p+15]!='a')continue;
                    uint outer=BoxSize(data,p),inner=BoxSize(data,p+8);
                    if(outer<26||outer>end-p||inner<18||inner>outer-8||inner>2*1024*1024||
                       data[p+24]!=255||data[p+25]!=216)continue;
                    var cover=new byte[inner-16];
                    Buffer.BlockCopy(data,p+24,cover,0,cover.Length);
                    return cover;
                }
            }
            i+=(int)size;
        }
        throw new InvalidDataException("动态壁纸需要内嵌 JPEG 封面的 H.264 MP4。");
    }
    static uint BoxSize(byte[] data,int offset){
        return (uint)(data[offset]<<24|data[offset+1]<<16|data[offset+2]<<8|data[offset+3]);
    }
    internal static Stream PreviewStream(string path){
        if(!IsMovie(path))return File.OpenRead(path);
        if(new FileInfo(path).Length>Max)throw new InvalidDataException("壁纸须小于 12 MiB");
        return new MemoryStream(MovieCover(File.ReadAllBytes(path)),false);
    }
    public static void Validate(string file){
        if(new FileInfo(file).Length>Max)throw new InvalidDataException("壁纸须小于 12 MiB");
        using(var f=PreviewStream(file)){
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
        string tmp=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")+(IsMp4(data)?".mp4":data[0]==137?".png":".jpg"));
        try {File.WriteAllBytes(tmp,data);Validate(tmp);return store.CacheImage(tmp);}
        finally{File.Delete(tmp);}
    }
    public static void Write(string file,Opt o){
        o.AppearanceVersion=2;
        o.Image=Pack(o.Image);o.Sidebar.Image=Pack(o.Sidebar.Image);
        File.WriteAllText(file,Json().Serialize(o));
    }
    static int Clamp(int n,int min,int max){return Math.Min(max,Math.Max(min,n));}
    static void NormalizePicture(ChatWallpaper.PictureOptions p){
        p.Strength=Clamp(p.Strength,0,100);p.Blur=Clamp(p.Blur,0,16);p.Zoom=Clamp(p.Zoom,100,250);
        p.CropX=Clamp(p.CropX,0,100);p.CropY=Clamp(p.CropY,0,100);
        if(!System.Text.RegularExpressions.Regex.IsMatch(p.FadeColor??"","^#[0-9a-fA-F]{6}$"))p.FadeColor="#EFE7FF";
        if(p.FadeMode!="custom"&&p.FadeMode!="auto")p.FadeMode="native";
    }
    internal static void Normalize(Opt o){
        if(o.Sidebar==null||
           !new[]{"full","short","still","off"}.Contains(o.IntroMode)||
           !new[]{"all","music","mute"}.Contains(o.AudioMode)||
           !new[]{"off","art","shared","independent","orbit"}.Contains(o.SidebarMode))throw new InvalidDataException("无法读取该主题。");
        NormalizePicture(o);NormalizePicture(o.Sidebar);
        o.OrbitOpacity=Clamp(o.OrbitOpacity,10,100);
        o.ArtOpacity=Clamp(o.ArtOpacity,10,85);o.ArtScale=Clamp(o.ArtScale,120,250);
        o.Reading=Clamp(o.Reading,0,100);o.ReadWidth=Clamp(o.ReadWidth,30,90);o.Edge=Clamp(o.Edge,60,200);
        o.Light=Clamp(o.Light,0,100);o.Frost=Clamp(o.Frost,0,100);o.RepeatMinutes=Clamp(o.RepeatMinutes,0,60);
        o.Music=Clamp(o.Music,0,100);o.Effects=Clamp(o.Effects,0,100);o.Voice=Clamp(o.Voice,0,100);o.HoldMs=Clamp(o.HoldMs,2800,9000);
    }
    public static Opt Read(string file,ChatWallpaper store){
        if(new FileInfo(file).Length>36*1024*1024)throw new InvalidDataException();
        var o=Json().Deserialize<Opt>(File.ReadAllText(file));
        if(o==null||o.AppearanceVersion!=2)throw new InvalidDataException("无法读取该主题。");
        Normalize(o);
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
