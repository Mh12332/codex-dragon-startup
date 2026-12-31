using System;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Automation;
using Shapes=System.Windows.Shapes;

sealed partial class DragonStudio
{
    static readonly string[] motifNames={"星翼","月相","星弦","经典","日月同辉"};
    static readonly string[] toneLabels={"晨金","月紫","冰川","蔷薇","樱粉","雨青","枫糖","雪蓝","日月双色"};
    // Keep the palette and cache indices stable. Both pickers lead with the
    // new paired artwork so it remains visible in a short window.
    static readonly int[] crownOrder=Enumerable.Range(0,CrownArt.Styles.Length)
        .OrderBy(i=>CrownArt.Styles[i]=="syzygy"?0:1).ToArray();
    CrownBand crownSample;
    Border crownDetail;
    TextBlock sampleName;
    Button sampleFlash,detailScale;
    bool doubleSize=true;
    string sampleSurface;
    Action syncChoices;
    static string NameOfCrown(string style){
        return motifNames[Array.IndexOf(CrownArt.Styles,CrownArt.Style(style))];
    }
    void SyncCrown(){
        if(crownSample==null)return;
        var value=preview.Value;
        bool enabled=value.TopLight==true && value.Light>0 && !Contrast;
        bool example=value.TopLight!=true&&!Contrast&&!comparing;
        sampleName.Text=Contrast?"高对比度下暂停装饰":example?"效果示例  ·  已关闭":!enabled?"顶栏未亮起":NameOfCrown(value.Crown)+
            (value.Crown=="classic"?"":"  ·  "+toneLabels[Array.IndexOf(CrownArt.Hues,CrownArt.Hue(value.CrownHue))]);
        crownSample.Set(value.Crown,value.CrownHue,enabled?value.Light*.01:example ? .7 : 0);
        detailScale.Content=doubleSize?"2×":"1×";
        detailScale.ToolTip=doubleSize?"按常用标题栏高度预览":"放大查看细节";
        detailScale.IsEnabled=enabled||example;
        sampleFlash.IsEnabled=enabled&&!comparing&&o.Glint&&SystemParameters.ClientAreaAnimation;
        if(!sampleFlash.IsEnabled){crownSample.StopFlash();preview.StopFlash();}
        string fill=Contrast?"contrast":preview.Palette.Get(preview.Dark,"surface");
        if(sampleSurface==fill)return;
        sampleSurface=fill;
        var paper=Contrast?surface:B(fill);
        crownDetail.Background=paper;
        var c=((SolidColorBrush)paper).Color;
        bool light=CrownArt.OnLight(c);
        crownSample.LightSurface=light;
        sampleName.Foreground=Contrast?ink:CrownArt.LabelInk(c,(SolidColorBrush)B(light?"#372E4C":"#F3EBFF"));
        var buttonFill=Contrast?soft:B(light?"#12524485":"#1CFFFFFF");
        var buttonInk=Contrast?ink:CrownArt.LabelInk(c,(SolidColorBrush)sampleName.Foreground,(SolidColorBrush)buttonFill);
        detailScale.Foreground=sampleFlash.Foreground=buttonInk;
        detailScale.Background=sampleFlash.Background=buttonFill;
    }
    Border Detail(){
        var grid=new DockPanel();
        var header=new DockPanel{Margin=new Thickness(14,10,12,1)};
        sampleFlash=CommandButton("\uE768","预览掠光",()=>{
            if(comparing||!o.Glint||o.TopLight!=true||o.Light<=0)return;
            preview.Flash();crownSample.Flash();
        });
        sampleFlash.FontSize=12;sampleFlash.Padding=new Thickness(9,5,9,5);sampleFlash.Margin=new Thickness();
        sampleFlash.ToolTip="预览打开窗口时的一次掠光";
        ToolTipService.SetShowOnDisabled(sampleFlash,true);
        Add(header,sampleFlash,Dock.Right);
        detailScale=Btn("",()=>{doubleSize=!doubleSize;ScaleDetail();SyncCrown();});
        detailScale.FontSize=13;detailScale.Width=37;detailScale.Padding=new Thickness(0,4,0,4);detailScale.Margin=new Thickness(0,0,6,0);
        AutomationProperties.SetName(detailScale,"切换顶栏放大倍率");
        Add(header,detailScale,Dock.Right);
        sampleName=Text("",14);sampleName.Margin=new Thickness();sampleName.VerticalAlignment=VerticalAlignment.Center;
        sampleName.TextWrapping=TextWrapping.NoWrap;sampleName.TextTrimming=TextTrimming.CharacterEllipsis;
        sampleName.FontWeight=FontWeights.SemiBold;header.Children.Add(sampleName);
        Add(grid,header,Dock.Top);
        crownSample=new CrownBand{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(3,0,3,5)};
        grid.Children.Add(crownSample);
        crownDetail=Card(grid,new Thickness());crownDetail.Margin=new Thickness(0,0,0,12);
        return crownDetail;
    }
    void ScaleDetail(){
        if(crownDetail==null)return;
        crownSample.Height=Math.Min(doubleSize?64:32,Math.Max(20,crownDetail.Height-48));
    }
    void CrownChoice(Button b,bool chosen){
        b.Background=chosen?(Contrast?accent:tint):soft;
        b.Foreground=chosen?(Contrast?SystemColors.HighlightTextBrush:link):ink;
        b.BorderThickness=new Thickness(1);
        b.BorderBrush=chosen?link:Brushes.Transparent;
        b.FontWeight=chosen?FontWeights.SemiBold:FontWeights.Normal;
        AutomationProperties.SetHelpText(b,chosen?"已选择":"");
    }
    // Selecting another hue or motif keeps the viewport, focus and any
    // running wallpaper preview. Only classic has a different inspector.
    void PickCrown(string style,string hue){
        if(!comparing&&o.Crown==style&&o.CrownHue==hue)return;
        bool rebuild=(style=="classic")!=(o.Crown=="classic");
        o.Crown=style;o.CrownHue=hue;
        if(rebuild){Build(3);return;}
        comparing=false;
        crownSample.StopFlash();preview.StopFlash();
        syncChoices();Refresh();
    }
    void CrownSettings(){
        Flag("启用顶栏装饰",o.TopLight==true,v=>o.TopLight=v,true);
        if(o.TopLight==true){
            Heading("纹样");
            foreach(int i in crownOrder){
                string style=CrownArt.Styles[i];
                var b=Btn("",()=>PickCrown(style,o.CrownHue));
                b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                b.Margin=new Thickness(0,0,4,5);b.Padding=new Thickness(11,5,9,5);
                var line=new DockPanel();
                var label=new TextBlock{Text=motifNames[i],Width=66,VerticalAlignment=VerticalAlignment.Center};
                Add(line,label,Dock.Left);
                var check=Symbol("\uE73E",12);check.Width=16;
                Add(line,check,Dock.Right);
                var sample=new CrownBand{Height=26,Margin=new Thickness(0,0,9,0),LightSurface=!o.DarkStudio};
                syncChoices+=delegate{
                    bool chosen=style==o.Crown;
                    check.Visibility=chosen?Visibility.Visible:Visibility.Hidden;
                    sample.Set(style,o.CrownHue,.97);
                    CrownChoice(b,chosen);
                };
                line.Children.Add(sample);
                AutomationProperties.SetName(b,motifNames[i]);
                b.Content=line;settings.Children.Add(b);
            }
            if(o.Crown!="classic"){
                Heading("配色");
                var choices=new UniformGrid{Columns=3,Margin=new Thickness(0,0,0,3)};
                for(int i=0;i<CrownArt.Hues.Length;i++){
                    string hue=CrownArt.Hues[i];
                    var b=Btn("",()=>PickCrown(o.Crown,hue));
                    var pigment=CrownArt.Palette(hue);
                    b.Padding=new Thickness(0,5,0,4);b.Margin=new Thickness(0,0,4,5);
                    var stack=new StackPanel();
                    var dots=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center};
                    foreach(Color color in new[]{pigment.Shadow,pigment.Body,pigment.Gold}){
                        dots.Children.Add(new Shapes.Ellipse{Width=15,Height=15,Stroke=Contrast?ink:
                            !o.DarkStudio&&color==pigment.Gold?new SolidColorBrush(pigment.Foil(true)):surface,Fill=new SolidColorBrush(color),
                            Margin=new Thickness(dots.Children.Count==0?0:-4,0,0,4)});
                    }
                    stack.Children.Add(dots);stack.Children.Add(new TextBlock{Text=toneLabels[i],FontSize=12,HorizontalAlignment=HorizontalAlignment.Center});
                    AutomationProperties.SetName(b,toneLabels[i]);
                    syncChoices+=delegate{CrownChoice(b,hue==o.CrownHue);};
                    b.Content=stack;choices.Children.Add(b);
                }
                settings.Children.Add(choices);
            }
            syncChoices();
            Range("装饰亮度",o.Light,0,100,v=>o.Light=v);
            var glint=Flag("首次出现时掠过一道光",o.Glint,v=>o.Glint=v);
            if(!SystemParameters.ClientAreaAnimation||Contrast){
                glint.IsEnabled=false;Note("系统设置已暂停装饰动画。");
            }
        }
        Range("壁纸顶部过渡长度",o.Edge,60,200,v=>o.Edge=v);
        if(o.TopLight!=true)Note("开启后，在菜单和窗口按钮之间显示纹样。");
        else if(o.Crown=="classic")Note("沿用原版晶体淡光。");
        else if(o.NativeLaunch||!o.Enabled||o.Strength==0)Note("启用聊天壁纸后，会话标题下方也会显示同色光线。");
        else Note("会话标题下的光线与顶栏配色同步。");
    }
}
