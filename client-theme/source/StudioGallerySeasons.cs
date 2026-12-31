using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

sealed partial class DragonStudio
{
    void UpdateSavedTab(){
        string caption="我的主题"+(entries.Length>0&&heroWidth>=880?"  "+entries.Length:"");
        ((TextBlock)((StackPanel)savedTab.Content).Children[1]).Text=caption;
        savedTab.ToolTip=entries.Length>0?"已保存 "+entries.Length+" 个主题":"收藏、重命名或删除主题";
        savedTab.Background=showLibrary?tint:soft;
        savedTab.Foreground=showLibrary?link:ink;
        savedTab.BorderBrush=showLibrary?link:Contrast?ink:Brushes.Transparent;
        savedTab.BorderThickness=new Thickness(1);
        System.Windows.Automation.AutomationProperties.SetHelpText(savedTab,showLibrary?"当前分类":"查看收藏");
    }
    void FitShelf(double width){
        bool slim=width<695;
        if(!showcase)UpdateSavedTab();
        seriesPicker.Width=width<500?120:slim?132:150;
        seriesPicker.FontSize=width<500?13:14;
        foreach(var b in new[]{savedTab,findTheme,moreTheme,saveTheme,recentTheme,shuffleTheme,showStars}){
            if(b==null)continue;
            bool hideLabel=b==moreTheme&&width<855||b==recentTheme&&width<810||b==showStars&&width<757||
                b==shuffleTheme&&width<706||b==saveTheme&&width<610||b==savedTab&&width<495;
            if(b!=findTheme)CompactButton(b,hideLabel);
            b.Height=35;
            b.Padding=new Thickness(width<495?6:slim?8:10,0,width<495?6:slim?8:10,0);
            b.Margin=new Thickness(width<495?4:slim?6:8,0,0,0);
        }
    }

    static readonly string[] seasonLabels={"春  /  ASTRA","夏  /  CODEX","秋  /  CHATGPT","冬  /  ASTRA"};
    static string SeasonLabel(int index){return seasonLabels[index];}
    static string JourneyLabel(int index){
        string name=characterNames[JourneyStart-CharacterStart+index];
        int n=JourneyStart+index;
        int serial=n-CollectionFor(n)+1;
        return serial.ToString("00")+"  /  "+(name=="GPT Image 2"?"IMAGE 2":name.ToUpperInvariant());
    }
    // Reuse the workspace motifs and the actual palette of each card.
    // Allocate after the partial class has initialized all catalogue arrays.
    static DrawingImage[] seals;
    static FrameworkElement ThemeMark(int index,Color color){
        if(seals==null)seals=new DrawingImage[galleryKeys.Length-SeasonsStart];
        if(seals[index]==null){
            var art=new DrawingGroup();
            int trip=index-seasonLabels.Length;
            int story=index+SeasonsStart-StoriesStart;
            var pigment=CrownArt.Palette(story>=0?StoryHues[story]:trip<0?StudioMotifs.SeasonHues[index]:StudioMotifs.JourneyHues[trip]);
            string drawing=story>=0?StoryMotifs[story]:trip<0?StudioMotifs.Keys[index+1]:StudioMotifs.JourneyMotifs[trip];
            using(var d=art.Open()){
                d.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,24,24));
                StudioMotifs.Mark(d,drawing,new Point(12,12),11,
                    new SolidColorBrush(color),new SolidColorBrush(pigment.Body));
            }
            var image=new DrawingImage(art);image.Freeze();seals[index]=image;
        }
        return new Image{Source=seals[index],Width=17,Height=17,Margin=new Thickness(0,0,6,0)};
    }
    static void AddInkSamples(StackPanel row,CrownArt.Pigment pigment){
        foreach(var color in new[]{pigment.Body,pigment.Light,pigment.Gold})
            row.Children.Add(new Border{Width=6,Height=6,CornerRadius=new CornerRadius(3),
                Background=new SolidColorBrush(color),Margin=new Thickness(color==pigment.Body?10:3,0,0,0)});
    }
}
