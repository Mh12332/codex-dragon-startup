using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using Opt = ChatWallpaper.Options;

sealed partial class ChatWallpaper
{
    public sealed partial class Options
    {
        // Per-machine preferences. The string is an immutable snapshot for fast
        // editor copies. Never include it in portable archives or history rows.
        public string LocalProfiles { get; set; }
        public string MotionPolicy { get; set; }
        public bool BoostMuted { get; set; }
        public bool CodeGuard { get; set; }
        public bool LongRead { get; set; }
        // Existing themes keep their energy setting. Automatic mode may shed
        // motion under measured load unless this machine has opted out.
        public bool DisableAdaptiveMotion { get; set; }
        // A local preference, never enabled by an imported .dragon file.
        public bool FollowSidebar { get; set; }
        internal bool AllowAdaptive { get { return !DisableAdaptiveMotion&&Energy!="quality"&&Energy!="save"&&Policy!="still"; } }
        internal string OverlayKey;
        internal string Policy { get { return MotionPolicy=="still"||MotionPolicy=="foreground"?MotionPolicy:"theme"; } }
        internal void LocalFrom(Opt original){
            MotionPolicy=original.Policy; BoostMuted=original.BoostMuted; CodeGuard=original.CodeGuard;
            LongRead=original.LongRead;LocalProfiles=original.LocalProfiles;DisableAdaptiveMotion=original.DisableAdaptiveMotion;
            FollowSidebar=original.FollowSidebar;
        }
        internal bool SameLocalLook(Opt other){
            return LocalProfiles==other.LocalProfiles && MotionPolicy==other.MotionPolicy &&
                BoostMuted==other.BoostMuted && CodeGuard==other.CodeGuard && LongRead==other.LongRead &&
                DisableAdaptiveMotion==other.DisableAdaptiveMotion && FollowSidebar==other.FollowSidebar;
        }
    }
}

internal static class DayNight
{
    // Only numerical presentation parameters. No media, paths, project names,
    // client colours or task metadata belong in this map.
    internal static string Key(Opt o){
        if(o.NativeLaunch || !o.Enabled)return null;
        if(o.OverlayKey!=null)return o.OverlayKey;
        if(!String.IsNullOrEmpty(o.LibraryId))return "#"+o.LibraryId;
        var id=ThemeTones.Identify(o.Image);
        if(id=="eye")return ThemeTones.Resolve(o).Key;
        if(id!=null)return id;
        // A custom image has a stable identity after entering the local cache.
        if(!String.IsNullOrEmpty(o.Image)){
            var folder=Path.GetFileName(Path.GetDirectoryName(o.Image));
            if(folder!=null && folder.Length==64 && Array.TrueForAll(folder.ToCharArray(),Uri.IsHexDigit))
                return "@"+folder;
            // Reopening the original instead of its cached copy must show the
            // same saved overrides. New unsaved files still use the base look.
            if(!String.IsNullOrEmpty(o.LocalProfiles)&&o.LocalProfiles.IndexOf('@')>=0){
                var cached=ThemeFile.CacheKeyForSource(o.Image);
                if(cached!=null&&o.LocalProfiles.IndexOf(cached,StringComparison.Ordinal)>=0&&
                    (Profiles(o.LocalProfiles).ContainsKey(cached+"+")||Profiles(o.LocalProfiles).ContainsKey(cached+"-")))return cached;
            }
        }
        return null;
    }
    internal static int[] Values(Opt o){
        return new[]{o.Strength,o.Reading,o.ReadWidth,o.DecorIntensity,o.Zoom,o.CropX,o.CropY,o.PortraitScale,o.Blur};
    }
    static readonly int[] min={1,0,30,0,100,0,0,75,0}, max={100,100,90,100,250,100,100,125,16};
    static bool Valid(int[] v){
        if(v==null||v.Length!=min.Length)return false;
        for(int i=0;i<v.Length;i++)if(v[i]<min[i]||v[i]>max[i])return false;
        return true;
    }
    static bool Set(Opt o,int[] v){
        if(!Valid(v))return false;
        o.Strength=v[0];o.Reading=v[1];o.ReadWidth=v[2];o.DecorIntensity=v[3];
        o.Zoom=v[4];o.CropX=v[5];o.CropY=v[6];o.PortraitScale=v[7];o.Blur=v[8];
        return true;
    }
    // A display map is intentionally lossy. Never write it back as the
    // document: unreadable or newer sibling rows must survive other edits.
    static Dictionary<string,object> Document(string raw,bool editing){
        if(String.IsNullOrEmpty(raw))return new Dictionary<string,object>();
        if(raw.Length<=65536){
            try{
                var data=new JavaScriptSerializer{RecursionLimit=6,MaxJsonLength=65536}.DeserializeObject(raw) as Dictionary<string,object>;
                if(data!=null&&data.Count<=512)return data;
            }catch(ArgumentException){}catch(InvalidOperationException){}catch(FormatException){}catch(OverflowException){}
        }
        if(editing)throw new InvalidOperationException("昼夜方案文件异常。为保留原有设置，请先在诊断与维护中检查备份。");
        return null;
    }
    static int[] ParseRow(object row){
        var v=row as object[];
        if(v==null||v.Length!=min.Length||!v.All(n=>n is int))return null;
        var values=v.Cast<int>().ToArray();
        return Valid(values)?values:null;
    }
    internal static bool Intact(string raw){
        var data=Document(raw,false);
        return data!=null&&data.Values.All(row=>ParseRow(row)!=null);
    }
    static Dictionary<string,int[]> Map(string raw){
        var m=new Dictionary<string,int[]>();
        var data=Document(raw,false);
        if(data!=null)foreach(var entry in data){
            var values=ParseRow(entry.Value);
            if(values!=null)m[entry.Key]=values;
        }
        return m;
    }
    internal static bool Has(string raw,string key){
        if(String.IsNullOrEmpty(raw)||String.IsNullOrEmpty(key))return false;
        var m=Map(raw);return m.ContainsKey(key+"+")||m.ContainsKey(key+"-");
    }
    static IEnumerable<string> LibraryKeys(Dictionary<string,int[]> profiles){
        return profiles.Keys.Where(k=>k.Length==34 && (k[33]=='+'||k[33]=='-'))
            .Select(k=>k.Substring(0,33)).Where(ThemeAutomation.UserKey).Distinct(StringComparer.Ordinal);
    }
    internal static string[] LibraryKeys(string raw){return LibraryKeys(Map(raw)).ToArray();}
    internal static string CleanMissing(string raw,ISet<string> live){
        if(live==null||String.IsNullOrEmpty(raw))return raw;
        var missing=LibraryKeys(Profiles(raw)).Where(k=>!live.Contains(k)).ToArray();
        if(missing.Length==0)return raw;
        var m=Document(raw,true);
        foreach(string key in missing){m.Remove(key+"+");m.Remove(key+"-");}
        return m.Count==0?null:new JavaScriptSerializer{MaxJsonLength=65536}.Serialize(m);
    }
    internal static string Write(string raw,string key,Opt day,Opt night){
        if(String.IsNullOrEmpty(key))throw new InvalidOperationException("请先将自选壁纸存入我的主题，再设置昼夜方案。");
        var m=Document(raw,true);
        if(day==null)m.Remove(key+"+");else m[key+"+"]=Values(day);
        if(night==null)m.Remove(key+"-");else m[key+"-"]=Values(night);
        if(m.Count>512)throw new InvalidOperationException("昼夜方案已满，请先还原不用的主题。");
        return m.Count==0?null:new JavaScriptSerializer{MaxJsonLength=65536}.Serialize(m);
    }
    [ThreadStatic] static string previous;
    [ThreadStatic] static Dictionary<string,int[]> schemes;
    static Dictionary<string,int[]> Profiles(string raw){
        if(previous!=raw||schemes==null){schemes=Map(raw);previous=raw;}
        return schemes;
    }
    internal static Opt Resolve(Opt source,bool dark,string key=null){
        if(String.IsNullOrEmpty(source.LocalProfiles)||source.Strength<=0)return source;
        key=key??Key(source);
        int[] values;
        if(key==null||!Profiles(source.LocalProfiles).TryGetValue(key+(dark?"-":"+"),out values))return source;
        var copy=source.Copy();return Set(copy,values)?copy:source;
    }
}
