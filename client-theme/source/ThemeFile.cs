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
    // Paths change when wallpaper copies are cached or imported. Avoid
    // decoding or hashing the same MP4 on every preview refresh.
    static readonly System.Collections.Generic.Dictionary<string,string> fingerprints =
        new System.Collections.Generic.Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
    static string Fingerprint(FileInfo file){
        string key=file.FullName+"|"+file.Length+"|"+file.LastWriteTimeUtc.Ticks;
        lock(fingerprints){
            string hash;
            if(fingerprints.TryGetValue(key,out hash))return hash;
            using(var stream=file.OpenRead())
            using(var sha=System.Security.Cryptography.SHA256.Create())
                hash=Convert.ToBase64String(sha.ComputeHash(stream));
            if(fingerprints.Count>=64)fingerprints.Clear();
            fingerprints[key]=hash;
            return hash;
        }
    }
    // Match ChatWallpaper.CacheImage before Save copies a reselected original.
    // Do not create cache files or re-hash media for each slider movement.
    internal static string CacheKeyForSource(string path){
        try{
            var file=new FileInfo(path);
            if(!file.Exists||file.Length<8||file.Length>Max)return null;
            return "@"+BitConverter.ToString(Convert.FromBase64String(Fingerprint(file))).Replace("-","").ToLowerInvariant();
        }catch(IOException){return null;}
        catch(UnauthorizedAccessException){return null;}
        catch(ArgumentException){return null;}
        catch(NotSupportedException){return null;}
        catch(System.Security.SecurityException){return null;}
    }
    internal static bool SameAsset(string a,string b){
        if(String.IsNullOrEmpty(a)||String.IsNullOrEmpty(b))return String.IsNullOrEmpty(a)&&String.IsNullOrEmpty(b);
        if(String.Equals(a,b,StringComparison.OrdinalIgnoreCase))return true;
        try{
            var left=new FileInfo(a);
            var right=new FileInfo(b);
            return left.Exists && right.Exists && left.Length==right.Length && left.Length<=Max &&
                Fingerprint(left)==Fingerprint(right);
        }catch(IOException){return false;}
        catch(UnauthorizedAccessException){return false;}
        catch(ArgumentException){return false;}
        catch(NotSupportedException){return false;}
    }
    internal static bool IsMovie(string file){
        return String.Equals(Path.GetExtension(file),".mp4",StringComparison.OrdinalIgnoreCase);
    }
    internal static bool IsMp4(byte[] data){
        return data.Length>=16 && data[4]=='f' && data[5]=='t' && data[6]=='y' && data[7]=='p';
    }
    // The MP4 cover is also the still used by the sidebar, motion reduction and WPF.
    // Read metadata only, never open a second media player for previews.
    internal static byte[] MovieCover(byte[] data){
        using(var file=new MemoryStream(data,false))return MovieCover(file,data);
    }
    // A poster belongs to moov. Skip the video payload instead of allocating
    // and reading the entire MP4 for each thumbnail, validation and preview.
    static byte[] MovieCover(Stream file,byte[] original=null){
        long length=file.Length;
        if(length<16||length>Max)throw new InvalidDataException("请选择 12 MiB 以内的 MP4。");
        var header=new byte[8];
        int boxes=0;
        while(file.Position+8<=length){
            // For fragmented or malformed files with many tiny boxes avoid
            // a seek per box. This fallback is bounded by the same size cap.
            if(original==null&&++boxes>512){
                var all=new byte[length];
                file.Position=0;ReadFully(file,all);
                return MovieCover(all);
            }
            ReadFully(file,header);
            if(file.Position==8 && !IsBox(header,"ftyp"))throw new InvalidDataException("请选择 12 MiB 以内的 MP4。");
            long size=BoxSize(header,0);
            if(size<8||size-8>length-file.Position)break;
            if(!IsBox(header,"moov")){
                file.Seek(size-8,SeekOrigin.Current);
                continue;
            }
            var data=original??new byte[size-8];
            int start=original==null?0:(int)file.Position,end=start+(int)size-8;
            if(original==null)ReadFully(file,data);
            else file.Position=end;
            for(int p=start;p+26<=end;p++){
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
        throw new InvalidDataException("动态壁纸需要内嵌 JPEG 封面的 H.264 MP4。");
    }
    static bool IsBox(byte[] header,string type){
        return header[4]==type[0]&&header[5]==type[1]&&header[6]==type[2]&&header[7]==type[3];
    }
    static void ReadFully(Stream file,byte[] bytes){
        for(int offset=0;offset<bytes.Length;){
            int n=file.Read(bytes,offset,bytes.Length-offset);
            if(n==0)throw new EndOfStreamException();
            offset+=n;
        }
    }
    static uint BoxSize(byte[] data,int offset){
        return (uint)(data[offset]<<24|data[offset+1]<<16|data[offset+2]<<8|data[offset+3]);
    }
    internal static Stream PreviewStream(string path){
        if(!IsMovie(path))return File.OpenRead(path);
        using(var file=File.OpenRead(path))return new MemoryStream(MovieCover(file),false);
    }
    public static void Validate(string file){
        if(new FileInfo(file).Length>Max)throw new InvalidDataException("壁纸须小于 12 MiB");
        using(var f=PreviewStream(file))ValidatePreview(f);
    }
    static void ValidatePreview(Stream stream){
        var decoder=BitmapDecoder.Create(stream,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None);
        var frame=decoder.Frames[0];
        if(!(decoder is PngBitmapDecoder || decoder is JpegBitmapDecoder)||frame.PixelWidth*(long)frame.PixelHeight>50000000)throw new InvalidDataException("请使用不超过 5000 万像素的 PNG 或 JPEG。");
        // WIC exposes dimensions from the header even when most of the file
        // is missing. Check the actual container end without decoding pixels.
        if(!HasImageEnd(stream,decoder is PngBitmapDecoder))
            throw new InvalidDataException("图片或视频封面不完整，请重新导出主题。");
    }
    static bool HasImageEnd(Stream stream,bool png){
        if(png){
            stream.Position=8;
            var header=new byte[8];
            bool data=false;
            while(stream.Length-stream.Position>=12){
                ReadFully(stream,header);
                long bytes=BoxSize(header,0);
                if(bytes>stream.Length-stream.Position-4)return false;
                if(IsBox(header,"IDAT")&&bytes>0)data=true;
                if(IsBox(header,"IEND"))return data&&bytes==0;
                stream.Position+=bytes+4;
            }
            return false;
        }
        // Skip JPEG header segments first. An EXIF thumbnail may contain its
        // own EOI, and some encoders append padding after the main image.
        stream.Position=2;
        while(stream.Position<stream.Length){
            if(stream.ReadByte()!=255)return false;
            int marker;
            do {marker=stream.ReadByte();}while(marker==255);
            int hi=stream.ReadByte(),lo=stream.ReadByte();
            if(hi<0||lo<0)return false;
            int length=hi*256+lo;
            if(length<2||length-2>stream.Length-stream.Position)return false;
            stream.Position+=length-2;
            if(marker!=218)continue;
            var start=stream.Position;
            if(stream.Length-start<2)return false;
            stream.Position=stream.Length-2;
            if(stream.ReadByte()==255&&stream.ReadByte()==217)return true;
            stream.Position=start;
            var buffer=new byte[8192];
            int read;bool prefix=false;
            while((read=stream.Read(buffer,0,buffer.Length))>0)
                for(int i=0;i<read;i++){
                    if(prefix&&buffer[i]==217)return true;
                    prefix=buffer[i]==255;
                }
            return false;
        }
        return false;
    }
    static string Pack(string path){
        if(string.IsNullOrEmpty(path))return null;
        Validate(path);return Convert.ToBase64String(File.ReadAllBytes(path));
    }
    static byte[] DecodeMedia(string value){
        if(String.IsNullOrEmpty(value))return null;
        var data=Convert.FromBase64String(value);
        if(data.Length<8||data.Length>Max)throw new InvalidDataException();
        using(var stream=new MemoryStream(IsMp4(data)?MovieCover(data):data,false))ValidatePreview(stream);
        return data;
    }
    // Validate both pictures before writing either one. The prompt holds the
    // decoded bytes, never a second copy of the base64 payload or a live file.
    internal sealed class PendingTheme {
        readonly Opt options;
        readonly byte[] chat,side;
        internal PendingTheme(Opt value){
            options=value;
            chat=DecodeMedia(value.Image);value.Image=null;
            side=DecodeMedia(value.Sidebar.Image);value.Sidebar.Image=null;
        }
        // Covers and file names are presentation details. Compare both
        // decoded assets AND every portable setting after normalization.
        internal string ContentKey(){
            using(var sha=System.Security.Cryptography.SHA256.Create()){
                string settings=Convert.ToBase64String(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(Json().Serialize(options))));
                return settings+"|"+(chat==null?"":Convert.ToBase64String(sha.ComputeHash(chat)))
                    +"|"+(side==null?"":Convert.ToBase64String(sha.ComputeHash(side)));
            }
        }
        static string Temporary(byte[] data){
            if(data==null)return null;
            string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")+(IsMp4(data)?".mp4":data[0]==137?".png":".jpg"));
            try {File.WriteAllBytes(path,data);return path;}
            catch {File.Delete(path);throw;}
        }
        internal Opt Install(ChatWallpaper store,Action<Opt> saveBeforeCache=null){
            var draft=options.Copy();
            string main=Temporary(chat);
            try {
                string sidebar=Temporary(side);
                try {
                    draft.Image=main;draft.Sidebar.Image=sidebar;
                    if(saveBeforeCache!=null)saveBeforeCache(draft);
                    draft.Image=store.CacheImage(main,true);
                    draft.Sidebar.Image=store.CacheImage(sidebar,true);
                    return draft;
                } finally {if(sidebar!=null)File.Delete(sidebar);}
            } finally {if(main!=null)File.Delete(main);}
        }
    }
    public static void Write(string file,Opt o){Write(file,o,null);}
    // Library thumbnails occupy the first optional JSON member. Existing .dragon
    // readers ignore unknown members and standard exports omit the thumbnail.
    internal const string CoverPrefix="{\"CoverJpeg\":\"";
    internal static void Write(string file,Opt o,byte[] cover){
        var json=Json();
        var export=json.Deserialize<Opt>(json.Serialize(o));
        export.AppearanceVersion=2;
        export.LibraryId=null;export.LocalPlan=null;export.IntroBeforeNative=null;
        export.LocalFrom(new Opt());
        export.TaskOverview=false;export.TaskToolOnly=false;export.TaskAlerts=true;
        export.DarkStudio=false; // Legacy field, never share the local client mode.
        // A disabled layer can still remember a personal photo. Only export
        // images used by this theme, and never put local paths in a .dragon.
        export.Image=!o.NativeLaunch && o.Enabled && o.Strength>0 ? Pack(o.Image) : null;
        export.Sidebar.Image=!o.NativeLaunch && o.SidebarMode=="independent" && o.Sidebar.Enabled &&
            o.Sidebar.Strength>0 ? Pack(o.Sidebar.Image) : null;
        var data=new System.Text.StringBuilder();
        if(cover!=null)data.Append(CoverPrefix).Append(Convert.ToBase64String(cover)).Append('"');
        int join=data.Length;
        json.Serialize(export,data);
        if(join>0)data[join]=',';
        // A valid destination may already be near the Windows path limit.
        // Reserve a short sibling to keep the final replace on the same volume.
        string temp=Path.Combine(Path.GetDirectoryName(Path.GetFullPath(file)),Path.ChangeExtension(Path.GetRandomFileName(),".tmp"));
        bool created=false;
        try {
            using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                created=true;
                using(var output=new StreamWriter(stream,new System.Text.UTF8Encoding(false)))output.Write(data.ToString());
            }
            if(File.Exists(file))File.Replace(temp,file,null);
            else File.Move(temp,file);
            created=false;
        }finally{if(created&&File.Exists(temp))File.Delete(temp);}
    }
    static int Clamp(int n,int min,int max){return Math.Min(max,Math.Max(min,n));}
    static void NormalizePicture(ChatWallpaper.PictureOptions p){
        p.Strength=Clamp(p.Strength,0,100);p.Blur=Clamp(p.Blur,0,16);p.Zoom=Clamp(p.Zoom,100,250);
        p.CropX=Clamp(p.CropX,0,100);p.CropY=Clamp(p.CropY,0,100);
        if(!System.Text.RegularExpressions.Regex.IsMatch(p.FadeColor??"","^#[0-9a-fA-F]{6}$"))p.FadeColor="#EFE7FF";
        if(p.FadeMode!="custom"&&p.FadeMode!="auto")p.FadeMode="native";
    }
    internal static void Normalize(Opt o){
        o.MotionPolicy=o.Policy;
        if(o.Sidebar==null||
           !new[]{"full","off"}.Contains(o.IntroMode)||
           !new[]{"all","music","mute"}.Contains(o.AudioMode)||
           !new[]{"off","art","shared","independent","orbit"}.Contains(o.SidebarMode))throw new InvalidDataException("无法读取该主题。");
        if(!o.NativeLaunch||o.IntroMode!="off"||
           !new[]{"full","off"}.Contains(o.IntroBeforeNative))o.IntroBeforeNative=null;
        NormalizePicture(o);NormalizePicture(o.Sidebar);
        if(o.DuoFrame)o.PortraitFrame=false;
        o.Crown=CrownArt.Style(o.Crown);
        o.CrownHue=CrownArt.Hue(o.CrownHue);
        o.Motif=StudioMotifs.Valid(o.Motif);
        o.HeaderMotif=StudioMotifs.Override(o.HeaderMotif);
        o.NavigationMotif=StudioMotifs.Override(o.NavigationMotif);
        o.ComposerMotif=StudioMotifs.Override(o.ComposerMotif);
        o.MessageMotif=StudioMotifs.Override(o.MessageMotif);
        if(o.Companion!="animated" && o.Companion!="static")o.Companion="off";
        if(o.ActivityPosition!="left" && o.ActivityPosition!="right")o.ActivityPosition="auto";
        if(o.Energy!="quality" && o.Energy!="save")o.Energy="auto";
        o.DecorIntensity=Clamp(o.DecorIntensity,0,100);
        o.PortraitScale=o.PortraitScale<=0?100:Math.Max(75,Math.Min(125,o.PortraitScale));
        if(o.WorkspaceStyle!="quiet" && o.WorkspaceStyle!="off")o.WorkspaceStyle="full";
        o.OrbitOpacity=Clamp(o.OrbitOpacity,10,100);
        o.ArtOpacity=Clamp(o.ArtOpacity,10,85);o.ArtScale=Clamp(o.ArtScale,120,250);
        o.Reading=Clamp(o.Reading,0,100);o.ReadWidth=Clamp(o.ReadWidth,30,90);o.Edge=Clamp(o.Edge,60,200);
        o.Light=Clamp(o.Light,0,100);o.Frost=Clamp(o.Frost,0,100);o.RepeatMinutes=Clamp(o.RepeatMinutes,0,60);
        o.Music=Clamp(o.Music,0,100);o.Effects=Clamp(o.Effects,0,100);o.Voice=Clamp(o.Voice,0,100);o.HoldMs=Clamp(o.HoldMs,2800,9000);
    }
    internal static PendingTheme Prepare(string file){
        if(new FileInfo(file).Length>36*1024*1024)throw new InvalidDataException();
        var o=Json().Deserialize<Opt>(File.ReadAllText(file));
        if(o==null||o.AppearanceVersion!=2)throw new InvalidDataException("无法读取该主题。");
        o.LibraryId=null;o.LocalPlan=null;o.IntroBeforeNative=null;
        o.LocalFrom(new Opt());
        o.TaskOverview=false;o.TaskToolOnly=false;o.TaskAlerts=true;o.DarkStudio=false;
        Normalize(o);
        return new PendingTheme(o);
    }
    public static Opt Read(string file,ChatWallpaper store){
        return Prepare(file).Install(store);
    }
}

static class Launcher {
    internal static bool CanUpdate(string path,string exe,string args,string expected,string description,string name){
        if(String.Equals(path,exe,StringComparison.OrdinalIgnoreCase))
            return args==expected || (String.IsNullOrEmpty(args) && expected=="--launch");
        // Only migrate the two links generated by this application.
        return String.Equals(Path.GetFileName(path),"CodexDragon.exe",StringComparison.OrdinalIgnoreCase) &&
            args==expected && description==name;
    }
    public static void Create(){
        var desktop=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        var exe=System.Windows.Forms.Application.ExecutablePath;
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        var names=new[]{"Codex · 龙娘版","龙娘外观中心"};
        var shortcuts=new dynamic[names.Length];
        var arguments=new[]{"--launch","--settings"};
        for(int i=0;i<names.Length;i++){
            var name=names[i];
            var path=Path.Combine(desktop,name+".lnk");
            dynamic shortcut=shortcuts[i]=shell.CreateShortcut(path);
            if(File.Exists(path)&&((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0 ||
                !CanUpdate((string)shortcut.TargetPath,exe,(string)shortcut.Arguments,arguments[i],(string)shortcut.Description,name)))
                throw new IOException("桌面已有其他同名快捷方式「"+name+"」，本次未更改任何入口。");
        }
        for(int i=0;i<names.Length;i++){
            dynamic shortcut=shortcuts[i];
            shortcut.TargetPath=exe;shortcut.WorkingDirectory=Path.GetDirectoryName(exe);
            shortcut.Arguments=arguments[i];
            shortcut.IconLocation=exe+",0";shortcut.Description=names[i];shortcut.Save();
        }
    }
}
