using System;
using System.IO;
using Opt=ChatWallpaper.Options;

// Film identity is separate from the persisted full/off switch. This keeps
// old readers compatible and remembers the selection while playback is off.
internal static class IntroFilms
{
    internal static readonly string[] Keys={"full","firstlight","off"};
    internal static readonly string[] Labels={"超新星","First Light","关闭"};
    internal static string Title(bool firstLight){return firstLight?Labels[1]:Labels[0];}
    internal static string Cover(bool firstLight){return firstLight?"dragon.firstlight.jpg":"dragon.astra.jpg";}
    internal static string Choice(Opt value){
        return value.IntroMode=="off"?"off":value.FirstLight?"firstlight":"full";
    }
    internal static void Choose(Opt value,string key){
        if(key=="firstlight")value.FirstLight=true;
        else if(key=="full")value.FirstLight=false;
        else if(key!="off")throw new ArgumentException("未知的片头。","key");
        value.IntroMode=key=="off"?"off":"full";
        value.IntroBeforeNative=value.NativeLaunch&&key=="off"?"off":null;
    }
    internal static string Source(bool firstLight){
        return firstLight?Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"assets","FirstLight","intro-plate.mp4")
                         :DragonContext.IntroPath;
    }
    internal static bool Available(bool firstLight){
        var source=Source(firstLight);
        if(!File.Exists(source))return false;
        var folder=Path.GetDirectoryName(source);
        foreach(string name in IntroAudio.Files)
            if(!File.Exists(Path.Combine(folder,name)))return false;
        return true;
    }
    internal static string PlaybackMode(bool animate){return animate?"full":"still";}
    internal static VideoIntro Create(IntPtr owner,Opt value,bool preview,Action<string> status){
        // Explicit preview is allowed even when automatic playback is disabled.
        return new VideoIntro(Source(value.FirstLight),DragonContext.PortraitPath,DragonContext.StillPath,
            owner,PlaybackMode(System.Windows.SystemParameters.ClientAreaAnimation),value.AudioMode,preview,status,value);
    }
}
