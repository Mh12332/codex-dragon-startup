using System;
using System.IO;
using System.Windows;
using Opt=ChatWallpaper.Options;

// Runs before the single-instance gate. Never opens the real store, tray,
// gateway or client. Only the user's explicit theme export can write a file.
static class StudioShowcase
{
    internal static DragonStudio Create(Action<IntPtr,Opt> play,bool newThemes=false,bool sidebar=false){
        string root=Path.Combine(Path.GetTempPath(),"DragonShowcase-"+Guid.NewGuid().ToString("N"));
        var store=new ChatWallpaper(root,DragonContext.StillPath);
        var colors=new ClientColors(Path.Combine(root,"sample.toml"));
        var theme=new Opt{DarkStudio=true,IntroMode="full",AudioMode="all",AppearanceVersion=2};
        string key=newThemes && File.Exists(DragonStudio.ArtPath("bell")) ? "bell" :
            File.Exists(DragonContext.LunaSolPath)?"lunasol":"pudding";
        DragonStudio.ApplyPreset(theme,key,"full");
        if(sidebar){
            string sample=DragonStudio.SuggestedSidebar(theme);
            if(DragonStudio.SidebarFilmKeys.Contains(sample) && File.Exists(DragonStudio.SidebarFilmPath(sample)))
                DragonStudio.ApplySidebarFilm(theme,sample);
        }
        return new DragonStudio(store,theme,()=>"体验模式 · 退出后不保留修改",play,colors,true);
    }

    internal static int Run(int page=0,bool newThemes=false){
        VideoIntro intro=null;
        try{
            NativeWindowApi.SetProcessDpiAwarenessContext(new IntPtr(-4));
            System.Windows.Forms.Application.EnableVisualStyles();
            System.Windows.Forms.Application.SetCompatibleTextRenderingDefault(false);
            var window=Create((handle,draft)=>{
                if(intro!=null&&!intro.IsClosed)intro.Close();
                intro=IntroFilms.Create(handle,draft,true,s=>{});
                intro.Open();
            },newThemes,page==2);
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
