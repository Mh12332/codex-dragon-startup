using System;
using System.Windows;
using System.Windows.Controls;

sealed partial class DragonStudio
{
    void OpenThemeHealth(){
        if(libraryBusy||comparing)return;
        preview.StopMovie();UpdateMovieButton();
        var sheet=new HealthPanel(this);
        libraryBusy=true;
        try { sheet.Win.ShowDialog(); }
        finally {libraryBusy=false;}
        if(sheet.Jump!=null)sheet.Jump();
        else if(sheet.Changed)Build(page);
    }

    internal sealed partial class HealthPanel
    {
        readonly DragonStudio host;
        internal readonly Window Win;
        internal Action Jump {get;private set;}
        internal bool Changed {get;private set;}
        internal HealthPanel(DragonStudio studio){
            host=studio;
            Win=host.Sheet("主题体检",930,720);
            Compose();
        }
        partial void Compose();
    }
}
