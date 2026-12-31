using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

sealed partial class DragonStudio
{
    // One shared source for the presets, card seals, full-size captions and search.
    static readonly string[] StoryStyles={"雨夜动画","幻想动画","日常赛璐璐","Q 版漫画","清透水彩",
        "治愈日常","群像动画","平面插画","像素艺术","青春动画",
        "昭和时装","飞白水墨","撞色拼贴","铅笔童话","复古动画","双色版画","清透水彩","硬边漫画",
        "玻璃折光","云海幻想","精密机械","彩绘玻璃","建筑光影","纸雕山水","抽象织物","极简太空"};
    static readonly string[] StoryMotifs={"ripple","voyage","kite","radio","soda","leaf","classic","paper","luna","paper",
        "sakura","ripple","radio","leaf","paper","koi","ripple","radio",
        "crystal","paper","classic","sakura","voyage","leaf","kite","luna"};
    static readonly string[] StoryHues={"dawn","glacier","ember","violet","lagoon","ember","frost","rose","violet","petal",
        "lagoon","glacier","petal","ember","glacier","ember","lagoon","frost",
        "frost","glacier","dawn","violet","ember","lagoon","rose","dawn"};
    static readonly string[] StoryCrowns={"lunar","aurora","line","line","aurora","line","lunar","line","lunar","aurora",
        "aurora","line","line","lunar","aurora","line","lunar","line",
        "line","aurora","lunar","aurora","line","aurora","aurora","lunar"};
    static readonly int[] StoryStrength={70,74,72,68,74,69,68,70,76,74,
        74,68,71,78,75,74,82,76,58,63,66,62,58,67,61,70};
    static readonly int[] StoryReading={77,72,71,77,72,74,79,76,74,72,
        76,78,82,75,75,78,75,80,74,76,79,81,72,74,78,79};
    static readonly int[] StoryLight={62,66,62,58,63,58,58,63,68,65,
        61,48,64,57,64,53,61,67,48,53,57,55,44,48,51,59};
    static readonly int[] StoryScales={75,89,84,80,90,81,75,83,86,81,
        85,81,83,87,86,79,91,75,100,100,100,100,100,100,100,100};
    // A single face can use a tight crop, but the cat, the studio group and
    // the running figures need the vertical distance between two subjects.
    static readonly double[] StoryTops={.035,.055,0,.015,.018,.09,0,0,.10,0,
        0,0,0,0,0,0,.01,.03,.05,.02,.05,.05,.12,.025,.05,.02};
    static readonly double[] StoryHeights={.79,.65,.71,.84,.70,.91,.83,.85,.76,.63,
        .77,.79,.77,.82,.74,.78,.75,.81,.90,.92,.90,.90,.88,.88,.91,.85};
    static readonly int[] EditionFocalX={80,64,75,71,74,69,77,62,73,82,75,77,81,73,74,83};
    static void StoryFrame(ImageBrush brush,Border plate,int index,double available,bool tile){
        FrameCover(brush,plate,available,tile,StoryTops[index],StoryHeights[index]);
    }
    // The two faces sit at different heights. Keep the upper two thirds of
    // the frame even on a wide search result, leaving room for the hero title.
    static void DuoCover(ImageBrush brush,Border plate,double available,bool tile){
        FrameCover(brush,plate,available,tile,0,tile?.69:Math.Max(.74,available*1.55));
    }
    // The first shelf mixes close-ups with full scenes. A fixed top crop
    // loses the eyes on short cards, while a vertical shade obscures Sol.
    static void FeaturedCover(ImageBrush brush,Border plate,string key,double available){
        if(key=="lunasol"){
            DuoCover(brush,plate,available,true);
            return;
        }
        double aim=key=="astra"?.32:key=="eclipse"?.42:.41;
        double minimum=key=="eclipse"?.82:key=="invitation"?.59:.51;
        double inset=Math.Max(0,aim-.48*Math.Max(available,minimum));
        FrameCover(brush,plate,available,true,inset,minimum);
    }
    static void FrameCover(ImageBrush brush,Border plate,double available,bool tile,double inset,double minimum){
        if(available<=0)return;
        double height=Math.Min(1,Math.Max(available,minimum));
        double top=Math.Min(1-height,inset);
        double width=Math.Max(1,height/available);
        double start=1-1/width;
        brush.Viewbox=new Rect(1-width,top,width,height);
        plate.OpacityMask=null;
        if(start<=.01)return;
        var mask=new LinearGradientBrush(Colors.Transparent,Colors.White,0){
            StartPoint=new Point(start,0),EndPoint=new Point(start+Math.Min((1-start)*.30,tile?.14:.21),0)
        };
        mask.Freeze();plate.OpacityMask=mask;
    }
    static void ApplyStory(ChatWallpaper.Options value,int index){
        value.Motif=StoryMotifs[index];
        value.CrownHue=StoryHues[index];
        value.Crown=StoryCrowns[index];
        value.Strength=StoryStrength[index];value.Reading=StoryReading[index];
        value.Light=StoryLight[index];value.Frost=94;
        value.CropY=(int)Math.Round(100*focalY[StoriesStart-CharacterStart+index]);
        value.PortraitScale=StoryScales[index];
        int art=StoriesStart+index;
        if(art<DispatchStart)return;
        value.CropX=EditionFocalX[art-DispatchStart];
        if(art>=LandscapeStart){
            // Preserve both edges of the panorama. The centre already has
            // negative space and needs no second illustration in the margin.
            value.PortraitFrame=false;
            value.ReadWidth=56;
            value.Frost=89;
        }
        switch(galleryKeys[art]){
            case "bell":value.HeaderMotif="radio";value.ComposerMotif="radio";break;
            case "sumi":value.NavigationMotif="kite";value.ComposerMotif="paper";break;
            case "pop":value.MessageMotif="soda";value.ComposerMotif="classic";break;
            case "wick":value.HeaderMotif="classic";value.MessageMotif="classic";break;
            case "relay":value.NavigationMotif="kite";break;
            case "seal":value.ComposerMotif="paper";value.MessageMotif="paper";break;
            case "echo":value.MessageMotif="soda";break;
            case "volt":value.HeaderMotif="crystal";value.ComposerMotif="classic";break;
            case "prism":value.NavigationMotif="paper";value.MessageMotif="classic";break;
            case "folio":value.HeaderMotif="kite";value.NavigationMotif="classic";break;
            case "orrery":value.NavigationMotif="luna";value.ComposerMotif="luna";break;
            case "rosette":value.HeaderMotif="crystal";value.ComposerMotif="crystal";break;
            case "arcade":value.ComposerMotif="ripple";value.HeaderMotif="classic";break;
            case "karst":value.ComposerMotif="ripple";break;
            case "loom":value.HeaderMotif="classic";value.MessageMotif="classic";break;
            case "orbit":value.NavigationMotif="classic";break;
        }
    }
}
