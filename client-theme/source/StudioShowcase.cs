using System;
using System.IO;
using System.Windows;
using Opt=ChatWallpaper.Options;

// Runs before the single-instance gate. Never opens the real store, tray,
// gateway or client. Only the user's explicit theme export can write a file.
static class StudioShowcase
{
    internal static DragonStudio Create(Action<IntPtr,Opt> play){
        string root=Path.Combine(Path.GetTempPath(),"DragonShowcase-"+Guid.NewGuid().ToString("N"));
        var store=new ChatWallpaper(root,DragonContext.StillPath);
        var colors=new ClientColors(Path.Combine(root,"sample.toml"));
        var theme=new Opt{DarkStudio=true,IntroMode="full",AudioMode="all",AppearanceVersion=2};
        DragonStudio.ApplyPreset(theme,"pudding","full");
        return new DragonStudio(store,theme,()=>"体验模式 · 退出后不保留修改",play,colors,true);
    }

    internal static int Run(int page=0){
        VideoIntro intro=null;
        try{
            NativeWindowApi.SetProcessDpiAwarenessContext(new IntPtr(-4));
            System.Windows.Forms.Application.EnableVisualStyles();
            System.Windows.Forms.Application.SetCompatibleTextRenderingDefault(false);
            var window=Create((handle,draft)=>{
                if(intro!=null&&!intro.IsClosed)intro.Close();
                string mode=draft.IntroMode=="off"?"full":draft.IntroMode;
                if(!SystemParameters.ClientAreaAnimation)mode="still";
                intro=new VideoIntro(DragonContext.IntroPath,DragonContext.PortraitPath,DragonContext.StillPath,
                    handle,mode,draft.AudioMode,true,s=>{},draft);
                intro.Open();
            });
            window.SkipIntro=h=>intro!=null&&intro.SkipPreview(h);
            if(page>0)window.Build(page);
            window.ShowDialog();
            return 0;
        }catch(Exception e){
            System.Windows.MessageBox.Show(e.Message,"Codex Dragon");
            return 1;
        }finally{
            if(intro!=null&&!intro.IsClosed)intro.Close();
        }
    }
}
