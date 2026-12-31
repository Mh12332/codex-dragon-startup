using System;
using System.IO;
using System.Collections.Generic;
using System.Text;
using System.Web.Script.Serialization;
using Opt=ChatWallpaper.Options;

// Generate inputs directly from the shipping catalogue and renderer bridge.
// An offline browser fixture supplies the actual assets separately.
static class AppearanceCatalogTests
{
    static double Y(string color){
        double y=.05;
        var weights=new[]{.2126,.7152,.0722};
        for(int i=0;i<3;i++){
            double c=Convert.ToInt32(color.Substring(1+2*i,2),16)/255.0;
            y+=weights[i]*(c<=.04045?c/12.92:Math.Pow((c+.055)/1.055,2.4));
        }
        return y;
    }
    static double minText=100,minOther=100;
    static void CheckTone(string key,ThemeTones.Scheme scheme,bool dark){
        double bg=Y(scheme.surface);
        if((bg<.3)!=dark)throw new Exception("Inverted "+key);
        foreach(string color in scheme.Values()){
            if(color==scheme.surface)continue;
            double ratio=Y(color)/bg;
            ratio=Math.Max(ratio,1/ratio);
            bool text=color==scheme.ink;
            if(ratio<(text?10:4.5))throw new Exception(key+" "+color+" contrast "+ratio);
            if(text)minText=Math.Min(minText,ratio);
            else minOther=Math.Min(minOther,ratio);
        }
    }
    [STAThread] static void Main(){
        string path=Directory.CreateDirectory(Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"..","appearances44"))).FullName;
        var json=new JavaScriptSerializer();
        var catalog=new List<object>();
        using(var session=new WallpaperSession(DragonContext.StillPath,path)){
            foreach(string key in DragonStudio.GalleryKeys){
                var value=new Opt{AppearanceVersion=2,Energy="quality",IntroMode="short",AudioMode="mute"};
                DragonStudio.ApplyPreset(value,key,"short");
                string asset=Path.GetFileName(value.Image??DragonContext.StillPath);
                var plan=session.Prepare(value,catalog.Count+1);
                if(plan.Error!=null)throw new Exception(key+" "+plan.Error);
                var payload=json.DeserializeObject(plan.Payload);
                var pair=ThemeTones.Resolve(value);
                if(pair.Key!=key||!plan.Payload.Contains(json.Serialize(pair)))throw new Exception(key+" palette missing");
                if(plan.Payload.Contains("assets")||plan.Payload.Contains("config.toml"))throw new Exception("path leaked");
                CheckTone(key,pair.light,false);CheckTone(key,pair.dark,true);
                catalog.Add(new{key,name=DragonStudio.BuiltInName(key),asset,payload,pair.light,pair.dark,
                    group=DragonStudio.ExportGroup(key),groupIndex=DragonStudio.ExportGroupIndex(key),
                    hint=DragonStudio.ExportHint(key),style=DragonStudio.ExportStyle(key)});
            }
        }
        if(catalog.Count!=51)throw new Exception("unexpected number of themes");
        File.WriteAllText(Path.Combine(path,"catalog.json"),json.Serialize(catalog),new UTF8Encoding(false));
        Console.WriteLine("PASS {0} paired themes, {1} schemes, text minimum {2:F2}, other colors minimum {3:F2}",catalog.Count,catalog.Count*2,minText,minOther);
    }
}

sealed partial class DragonStudio
{
    internal static int ExportGroupIndex(string key){
        return Array.IndexOf(seriesStarts,CollectionFor(Array.IndexOf(galleryKeys,key)));
    }
    internal static string ExportGroup(string key){return seriesNames[ExportGroupIndex(key)];}
    internal static string ExportHint(string key){return galleryHints[Array.IndexOf(galleryKeys,key)];}
    internal static string ExportStyle(string key){
        int i=Array.IndexOf(galleryKeys,key);
        if(i>=StoriesStart)return StoryStyles[i-StoriesStart];
        if(i>=JourneyStart)return JourneyLabel(i-JourneyStart);
        if(i>=SeasonsStart)return SeasonLabel(i-SeasonsStart);
        if(i>=SpecialStart)return artStyles[i-SpecialStart];
        if(key=="lunasol")return "日月版画";
        if(key=="astra")return "星轨长夜";
        return GalleryRole(i);
    }
}
