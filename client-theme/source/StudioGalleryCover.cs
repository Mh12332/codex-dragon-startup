using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

sealed partial class DragonStudio
{
    Grid neutralCover;
    Border coverShade, motif;
    Button heroZoom;
    StackPanel heroActions;
    TextBlock eyebrow;
    bool WelcomeCover { get { return !o.Enabled && !o.NativeLaunch && !o.AppearanceVersion.HasValue && CurrentLibraryId==null && !ThemeChanged; } }

    void GalleryColumns(){
        galleryGrid.Columns=galleryGrid.Children.Count==1?1:2;
        galleryGrid.Rows=galleryGrid.Children.Count<=2?1:2;
        galleryGrid.Height=Math.Max(galleryGrid.Rows*76,Math.Min(inspector.ActualHeight-1,galleryGrid.Rows*heroWidth*.34));
    }
    static Color WithOpacity(Color c,byte alpha){c.A=alpha;return c;}
    static Color GalleryBlend(Color a,Color b,double amount){
        return Color.FromRgb((byte)(a.R+(b.R-a.R)*amount),(byte)(a.G+(b.G-a.G)*amount),(byte)(a.B+(b.B-a.B)*amount));
    }
    // A neutral brand illustration keeps native mode and unavailable
    // custom files distinct from an actual character wallpaper.
    Grid NeutralCover(){
        var cover=new Grid{Visibility=Visibility.Collapsed};
        var haze=new RadialGradientBrush(ColorOf("#98525194"),ColorOf("#00525194")){
            Center=new Point(.75,.46),GradientOrigin=new Point(.75,.46),RadiusX=.43,RadiusY=.84
        };
        cover.Background=haze;
        cover.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        cover.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        var mark=Compass();mark.Margin=new Thickness();
        var badge=new Viewbox{Child=mark,Margin=new Thickness(20,24,20,36),Opacity=.86};
        Grid.SetColumn(badge,1);cover.Children.Add(badge);
        return cover;
    }
    static LinearGradientBrush ArtworkShade(CrownArt.Pigment pigment,bool card){
        Color deep=GalleryBlend(ColorOf("#101124"),pigment.Ink,.42);
        var shade=new LinearGradientBrush{StartPoint=new Point(),EndPoint=new Point(1,0)};
        shade.GradientStops.Add(new GradientStop(deep,0));
        shade.GradientStops.Add(new GradientStop(WithOpacity(deep,card?(byte)214:(byte)239),card?.43:.20));
        shade.GradientStops.Add(new GradientStop(WithOpacity(deep,card?(byte)133:(byte)186),card?.56:.34));
        shade.GradientStops.Add(new GradientStop(WithOpacity(deep,0),card?.66:.60));
        return shade;
    }
    void FitCoverShade(double width){
        if(Contrast || coverShade==null || width<=0)return;
        var shade=coverShade.Background as LinearGradientBrush;
        if(shade==null)return;
        // The last words of a long caption can land on sky or white hair.
        // Keep the tint under the measured text, leaving short covers alone.
        double right=heroType.Margin.Left+Math.Max(heroTitle.ActualWidth,heroSelection.ActualWidth+1);
        double hold=Math.Max(.34,Math.Min(.56,right/width-.01));
        shade.GradientStops[2].Offset=hold;
        shade.GradientStops[3].Offset=.60+(hold-.34)*.5;
    }
    void SetCoverStyle(string title){
        var hue=WelcomeCover?"duet":o.NativeLaunch?"dawn":o.CrownHue;
        var pigment=CrownArt.Palette(hue);
        var highlight=GalleryBlend(pigment.Gold,pigment.Light,.30);
        eyebrow.Foreground=Contrast?ink:new SolidColorBrush(highlight);
        if(!Contrast){
            coverShade.Background=ArtworkShade(pigment,false);
            FitCoverShade(heroWidth);
            bool illuminated=WelcomeCover || (o.TopLight==true&&o.Light>0);
            motif.Background=illuminated?
                CrownArt.Layer(WelcomeCover?"syzygy":o.Crown,hue,motif.Width,22):
                new LinearGradientBrush(WithOpacity(highlight,186),WithOpacity(highlight,0),0);
            motif.Height=illuminated?22:1;
            heroZoom.Background=new LinearGradientBrush(pigment.Pearl,highlight,90);
            heroZoom.BorderBrush=new SolidColorBrush(pigment.Pearl);
        }
        string status=showcase?"体验模式":ThemeChanged||ChangedReference?"待应用":"当前外观";
        int index=WelcomeCover?welcomeIndex:selectedArt;
        string role=GalleryRole(index);
        if(role=="Duo")role="Astra  ×  Codex";
        if(role=="Studio")role="Dragon Studio";
        eyebrow.Text=role.ToUpperInvariant()+(index>=0?"    /    "+seriesNames[Array.IndexOf(seriesStarts,CollectionFor(index))]:"");
        heroTitle.Text=WelcomeCover?galleryNames[index]:title;
        heroTitle.ToolTip=heroTitle.Text;
        if(WelcomeCover){status="推荐主题";title="选择卡片试用，保存后应用。";}
        else if(index>=0&&CurrentLibraryId==null){
            title=galleryHints[index];
            if(MotionSeconds(galleryKeys[index])>0&&o.StillWallpaper)title="静读 · 使用视频封面";
        }
        // The first offscreen WPF layout can defer synchronizing Text from
        // InlineCollection. Expose the full caption to automation immediately.
        const string divider="  /  ";
        heroSelection.Text=status+divider+title;
        heroSelection.Inlines.Clear();
        heroSelection.Inlines.Add(new Run(status){Foreground=eyebrow.Foreground,FontSize=13});
        heroSelection.Inlines.Add(new Run(divider){Foreground=Contrast?ink:B("#A4DBE0FC"),FontSize=13});
        heroSelection.Inlines.Add(new Run(title){FontWeight=FontWeights.Normal,FontSize=14,Foreground=Contrast?ink:Brushes.White});
        heroSelection.ToolTip=title;
    }
    CrownArt.Pigment TilePalette(string key,bool selected){
        if(key=="saved")return CrownArt.Palette(selected?o.CrownHue:"dawn");
        var sample=new ChatWallpaper.Options();
        ApplyPreset(sample,key,initial.IntroMode);
        return CrownArt.Palette(sample.CrownHue);
    }
}
