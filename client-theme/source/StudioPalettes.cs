using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Automation;

sealed partial class DragonStudio
{
    TextBlock contrastReadout;
    // A paired application is deliberately one-shot. It must not persist
    // across edits, change the client's mode, or replace either contrast.
    static readonly string[] toneNames={"星云","月桂","暖砂","日月"};
    static readonly string[] toneKeys={"surface","accent","ink","skill","diffAdded","diffRemoved"};
    static readonly string[][] tones={
        new[]{"#F1ECFF","#6044C1","#253659","#7841AF","#126638","#AC3041"},
        new[]{"#15172A","#B8A5FF","#E9E9FF","#D5AAF9","#70DBA8","#FF9DAB"},
        new[]{"#EAF5F4","#006962","#153B42","#365CA9","#146237","#AD3542"},
        new[]{"#0D2027","#79DED0","#DBF4EF","#9CBFFE","#86DBA1","#FF9A88"},
        new[]{"#FCF2E6","#98492E","#482F30","#805094","#1D6A47","#A22F39"},
        new[]{"#241C20","#FFBF82","#F8EAE1","#DFB4F0","#93E0AD","#FF9692"}
    };
    static double LinearChannel(byte component){
        double c=component/255.0;
        return c<=.04045?c/12.92:Math.Pow((c+.055)/1.055,2.4);
    }
    static double Luminance(string hex){
        var c=(Color)ColorConverter.ConvertFromString(hex);
        return .2126*LinearChannel(c.R)+.7152*LinearChannel(c.G)+.0722*LinearChannel(c.B);
    }
    static string[] QuickTone(int index,bool night){
        return index==3?ThemeTones.ByKey("lunasol").Pick(night).Values():tones[index*2+(night?1:0)];
    }
    void ApplyTone(int scheme,bool both,ThemeTones.Pair theme=null){
        if(comparing)return;
        foreach(bool dark in new[]{false,true}){
            if(!both && dark!=darkPreview)continue;
            var palette=theme==null?QuickTone(scheme,dark):theme.Pick(dark).Values();
            for(int k=0;k<toneKeys.Length;k++)colors.Set(dark,toneKeys[k],palette[k]);
        }
        Build(7);
    }
    FrameworkElement ThemeColorButton(){
        var match=ThemeTones.Resolve(o);
        string name=BuiltInName(match.Key);
        var button=Btn("",()=>ApplyTone(0,true,match));
        button.Padding=new Thickness(7,8,7,8);button.Margin=new Thickness(0,3,4,0);
        button.Background=tint;
        var row=new StackPanel{Orientation=Orientation.Horizontal};
        foreach(var side in new[]{match.light,match.dark}){
            row.Children.Add(new Border{Width=25,Height=22,Background=B(side.surface),
                BorderBrush=B("#60838CA2"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(6),
                Margin=new Thickness(0,0,3,0),Child=new Ellipse{Fill=B(side.accent),Height=11,Width=11}});
        }
        var label=Text("套用主题深浅配色",13);
        label.Margin=new Thickness(7,0,0,0);label.Foreground=link;label.FontWeight=FontWeights.SemiBold;
        label.VerticalAlignment=VerticalAlignment.Center;row.Children.Add(label);
        button.Content=row;
        button.ToolTip=name+" · 同时配好浅色和深色的背景、文字、强调色、技能及代码增删色。\n保留外观模式和对比度，保存后同步。";
        AutomationProperties.SetName(button,"套用主题深浅配色");
        return button;
    }
    void UpdateContrast(){
        if(contrastReadout==null)return;
        var palette=preview.Palette;
        double fore=Luminance(palette.Get(preview.Dark,"ink")),back=Luminance(palette.Get(preview.Dark,"surface"));
        double ratio=(Math.Max(fore,back)+.05)/(Math.Min(fore,back)+.05);
        contrastReadout.Text="文字对比度  "+ratio.ToString("0.0")+" ∶ 1"+(ratio<4.5?"   ·   偏低":"");
        contrastReadout.Foreground=ratio<4.5&&!Contrast?B(o.DarkStudio?"#FFBA97":"#A4421E"):muted;
        contrastReadout.ToolTip="前景与纯色背景的亮度比，未计入壁纸和界面透明度。";
    }
    FrameworkElement ToneSelector(){
        var group=new StackPanel{Margin=new Thickness(0,10,0,0),IsEnabled=!comparing};
        var header=new DockPanel();
        contrastReadout=Text("",12,true);Add(header,contrastReadout,Dock.Right);
        var actions=new WrapPanel();
        var heading=Text("快速配色",13);heading.FontWeight=FontWeights.SemiBold;
        var pair=new CheckBox{Content="深浅成套",Foreground=ink,FontSize=12,VerticalAlignment=VerticalAlignment.Center,
            Margin=new Thickness(15,0,14,2),ToolTip="下次选择配色时同时配置深色和浅色。保留外观模式及各自的对比度。"};
        actions.Children.Add(heading);actions.Children.Add(pair);
        header.Children.Add(actions);group.Children.Add(header);
        var choices=new UniformGrid{Columns=2};
        choices.SizeChanged+=delegate{
            int columns=choices.ActualWidth>=434?4:2;
            if(choices.Columns!=columns)choices.Columns=columns;
        };
        for(int i=0;i<toneNames.Length;i++){
            string name=toneNames[i];string[] sample=QuickTone(i,PreviewDark);
            int scheme=i;
            var button=Btn("",()=>ApplyTone(scheme,pair.IsChecked==true));
            button.Padding=new Thickness(3,7,3,7);button.Margin=new Thickness(2,2,2,2);
            var line=new StackPanel{Orientation=Orientation.Horizontal};
            for(int j=0;j<3;j++)line.Children.Add(new Ellipse{Width=16,Height=16,Margin=new Thickness(j==0?0:-4,0,0,0),Fill=B(sample[j]),Stroke=surface,StrokeThickness=1});
            var label=Text(name,12);label.Margin=new Thickness(6,0,0,0);label.VerticalAlignment=VerticalAlignment.Center;line.Children.Add(label);
            button.Content=line;
            Action updateTip=()=>button.ToolTip=(name=="日月"?"Luna 与 Sol · 深紫与金黄 / 月白与朱红\n":"")+
                (pair.IsChecked==true?"同时搭配深浅两套方案，保留外观模式。":"替换当前"+(darkPreview?"深色":"浅色")+"方案的 6 项配色，保存后生效。");
            pair.Checked+=delegate{updateTip();};pair.Unchecked+=delegate{updateTip();};updateTip();
            AutomationProperties.SetName(button,"应用配色"+name);
            choices.Children.Add(button);
        }
        group.Children.Add(choices);return group;
    }
}
