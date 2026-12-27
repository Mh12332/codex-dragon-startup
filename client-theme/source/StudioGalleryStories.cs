using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

sealed partial class DragonStudio
{
    // One shared source for the presets, card seals, full-size captions and search.
    static readonly string[] StoryStyles={"雨夜动画","幻想动画","日常赛璐璐","Q 版漫画","清透水彩",
        "治愈日常","群像动画","平面插画","像素艺术","青春动画"};
    static readonly string[] StoryMotifs={"ripple","voyage","kite","radio","soda","leaf","classic","paper","luna","paper"};
    static readonly string[] StoryHues={"dawn","glacier","ember","violet","lagoon","ember","frost","rose","violet","petal"};
    static readonly string[] StoryCrowns={"lunar","aurora","line","line","aurora","line","lunar","line","lunar","aurora"};
    static readonly int[] StoryStrength={70,74,72,68,74,69,68,70,76,74};
    static readonly int[] StoryReading={77,72,71,77,72,74,79,76,74,72};
    static readonly int[] StoryLight={62,66,62,58,63,58,58,63,68,65};
    static readonly int[] StoryScales={75,89,84,80,90,81,75,83,86,81};
    // A single face can use a tight crop, but the cat, the studio group and
    // the running figures need the vertical distance between two subjects.
    static readonly double[] StoryTops={.035,.055,0,.015,.018,.09,0,0,.10,0};
    static readonly double[] StoryHeights={.79,.65,.71,.84,.70,.91,.83,.85,.76,.63};
    static void StoryFrame(ImageBrush brush,Border plate,int index,double available,bool tile){
        if(available<=0)return;
        double height=Math.Min(1,Math.Max(available,StoryHeights[index]));
        double top=Math.Min(1-height,StoryTops[index]);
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
    }
}
