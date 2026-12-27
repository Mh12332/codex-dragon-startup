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
    // Each scheme edits just the current light or dark draft. Keep the
    // client's independent contrast preference and the other draft intact.
    static readonly string[] toneNames={"星云","月桂","暖砂"};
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
    void UpdateContrast(){
        if(contrastReadout==null)return;
        var palette=preview.Palette;
        double fore=Luminance(palette.Get(darkPreview,"ink")),back=Luminance(palette.Get(darkPreview,"surface"));
        double ratio=(Math.Max(fore,back)+.05)/(Math.Min(fore,back)+.05);
        contrastReadout.Text="文字对比度  "+ratio.ToString("0.0")+" ∶ 1"+(ratio<4.5?"   ·   偏低":"");
        contrastReadout.Foreground=ratio<4.5&&!Contrast?B(o.DarkStudio?"#FFBA97":"#A4421E"):muted;
        contrastReadout.ToolTip="前景与纯色背景的亮度比，未计入壁纸和界面透明度。";
    }
    FrameworkElement ToneSelector(){
        var group=new StackPanel{Margin=new Thickness(0,10,0,0)};
        var header=new DockPanel();
        contrastReadout=Text("",12,true);Add(header,contrastReadout,Dock.Right);
        var heading=Text("快速配色",13);heading.FontWeight=FontWeights.SemiBold;
        header.Children.Add(heading);group.Children.Add(header);
        var choices=new UniformGrid{Columns=toneNames.Length};
        for(int i=0;i<toneNames.Length;i++){
            string name=toneNames[i];string[] sample=tones[i*2+(darkPreview?1:0)];
            var button=Btn("",()=>{
                for(int k=0;k<toneKeys.Length;k++)colors.Set(darkPreview,toneKeys[k],sample[k]);
                Build(7);
            });
            button.Padding=new Thickness(3,8,3,8);button.Margin=new Thickness(i==0?0:3,0,i==2?0:3,0);
            var line=new StackPanel{Orientation=Orientation.Horizontal};
            for(int j=0;j<3;j++)line.Children.Add(new Ellipse{Width=16,Height=16,Margin=new Thickness(j==0?0:-4,0,0,0),Fill=B(sample[j]),Stroke=surface,StrokeThickness=1});
            var label=Text(name,12);label.Margin=new Thickness(6,0,0,0);label.VerticalAlignment=VerticalAlignment.Center;line.Children.Add(label);
            button.Content=line;button.ToolTip="替换当前"+(darkPreview?"深色":"浅色")+"方案的 6 项配色，保存后生效。";
            AutomationProperties.SetName(button,"应用配色"+name);
            choices.Children.Add(button);
        }
        group.Children.Add(choices);return group;
    }
}
