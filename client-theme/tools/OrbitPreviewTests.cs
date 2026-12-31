using System;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Media;
using Opt=ChatWallpaper.Options;

// The chat deliberately contains a movie. A static or procedural sidebar
// must never start it. No window is shown and no media file is played.
sealed partial class StudioPreview
{
    internal void CheckOrbitRouting(Action<bool,string> check){
        var v=Value;
        bool allowed=PreviewMotionWatch.Allowed;
        SidebarEditor=true;
        foreach(string mode in new[]{"off","art","independent","orbit"}){
            v.SidebarMode=mode;
            Side=mode=="independent";
            v.Sidebar.Image=DragonContext.PortraitPath;
            check(!MovieAvailable&&MovieLayer==null,"no chat fallback on "+mode);
            StartMovie(null);
            check(!PlayingMovie&&!MovieReady&&playingFile==null&&opening==null,"no decoder on "+mode);
        }
        var initial=v.Copy();
        check(OrbitPreviewTarget&&!SidebarMovie,"instrument routes separately");
        check(Orbit(false).IsFrozen&&Orbit(true).IsFrozen&&Orbit(false)!=Orbit(true),"static dark/light dial");
        v.SidebarMode="independent";Side=true;
        v.Sidebar.Image=DragonContext.LunaSolPath;
        v.Sidebar.Enabled=false;
        check(!MovieAvailable&&MovieLayer==v.Sidebar,"disabled film");
        v.Sidebar.Enabled=true;v.StillWallpaper=true;
        check(MovieAvailable==allowed&&SidebarMovie,"independent film ignores chat poster");
        Side=false;
        v.SidebarMode="shared";
        check(!MovieAvailable&&MovieLayer==v,"shared poster");
        v.StillWallpaper=false;
        check(MovieAvailable==allowed,"shared panorama");
        v.Energy="save";
        check(!MovieAvailable,"power saver");
        v.Energy="quality";v.NativeLaunch=true;
        check(!MovieAvailable,"native mode");
        v.NativeLaunch=false;v.MotionPolicy="still";
        check(!MovieAvailable,"global still");
        v.MotionPolicy="theme";
        SideFraction=0;
        check(!MovieAvailable,"hidden rail");
        SideFraction=.20;
        MotionChanged(false);
        check(!MovieAvailable,"reduced motion");
        MotionChanged(true);
        check(!PlayingMovie&&MovieAvailable==allowed,"no autoplay on motion restore");
        // Simulate an opening shared player superseded by a dial selection.
        // A late callback must not revive it, even with the same chat file.
        var stale=player=new MediaPlayer();
        playingFile=v.Image;
        v.SidebarMode="orbit";
        v.Sidebar.Image=initial.Sidebar.Image;
        CheckPlayer();
        MovieOpened(stale,EventArgs.Empty);
        check(!PlayingMovie&&!MovieReady&&playingFile==null&&!MovieAvailable,"stale player released");
        SidebarEditor=false;
        check(MovieLayer==v&&MovieAvailable==allowed,"chat player restored on navigation");
        check(v.SameAs(initial),"preview never mutates appearance");
    }
}

sealed partial class DragonStudio
{
    internal void CheckCollapsedOrbit(Action<bool,string> check){
        Build(2);
        for(int i=0;i<2;i++){
            check(preview.SidebarEditor&&preview.OrbitPreviewTarget&&preview.SideFraction>0,"visible sample");
            check(!preview.IsHitTestVisible&&!preview.MovieAvailable&&movieButton.Visibility==Visibility.Collapsed,
                "static instrument, no chat playback or drag");
            TogglePreview();
        }
        Build(1);
        check(!preview.SidebarEditor&&preview.SideFraction==0,"sample width stays local to sidebar editor");
        if(PreviewMotionWatch.Allowed)
            check(movieButton.Visibility==Visibility.Visible&&AutomationProperties.GetName(movieButton)=="播放壁纸",
                "chat controls restored");
    }
}

static class OrbitPreviewTests
{
    [STAThread] static int Main(){
        var value=new Opt{Energy="quality",Image=DragonContext.AstraPath,SidebarMode="orbit",AppearanceVersion=2};
        var view=new StudioPreview{Value=value};
        var root=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"DragonDial-"+Guid.NewGuid().ToString("N")));
        try{
            int count=0;
            Action<bool,string> check=(ok,label)=>{if(!ok)throw new Exception(label);count++;};
            view.CheckOrbitRouting(check);
            var store=new ChatWallpaper(root.FullName,DragonContext.StillPath);
            File.WriteAllText(Path.Combine(root.FullName,"chat-wallpaper-layout.json"),"{\"SideWidth\":0}");
            var editor=new DragonStudio(store,value,()=>"测试",(h,o)=>{},new ClientColors(Path.Combine(root.FullName,"sample.toml")),true);
            try{editor.CheckCollapsedOrbit(check);}finally{editor.Close();}
            Console.WriteLine("PASS "+count+" sidebar preview, orbit, motion policy and collapsed layout checks");
            return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
        finally{view.StopMovie();root.Delete(true);}
    }
}
