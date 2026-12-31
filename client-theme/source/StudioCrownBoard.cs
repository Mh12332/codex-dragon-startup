using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Automation;
using System.Windows.Media;

sealed partial class DragonStudio
{
    bool browseCrown,boardDark;
    string boardHue;
    void ToggleCrownBoard(){
        browseCrown=!browseCrown;
        if(browseCrown){boardHue=o.CrownHue;boardDark=darkPreview;}
        Build(3);
    }
    // Keep the swatch and the preview scheme local. Only picking a row edits the draft.
    FrameworkElement CrownBoard(){
        var sheet=new DockPanel();
        var choices=new DockPanel{Margin=new Thickness(1,1,0,8)};
        var mode=CommandButton(boardDark?"\uE706":"\uE708",boardDark?"预览浅色":"预览深色",()=>{
            boardDark=!boardDark;Build(3);
        });
        mode.Margin=new Thickness(0,0,0,6);
        Add(choices,mode,Dock.Right);
        var tones=new UniformGrid{Columns=3,VerticalAlignment=VerticalAlignment.Top};
        tones.SizeChanged+=delegate{
            tones.Columns=tones.ActualWidth>=CrownArt.Hues.Length*94?CrownArt.Hues.Length:
                tones.ActualWidth>=5*94?5:3;
        };
        for(int i=0;i<CrownArt.Hues.Length;i++){
            var hue=CrownArt.Hues[i];
            var b=Btn("",()=>{boardHue=hue;Build(3);});
            b.Margin=new Thickness(0,0,7,6);b.Padding=new Thickness(1,7,1,7);
            var name=toneLabels[i];
            AutomationProperties.SetName(b,"试色"+name);
            var line=new StackPanel{Orientation=Orientation.Horizontal};
            line.Children.Add(new System.Windows.Shapes.Ellipse{Height=13,Width=13,Margin=new Thickness(0,0,7,0),
                Fill=CrownArt.Swatch(hue,38)});
            line.Children.Add(new TextBlock{Text=name,FontSize=13});
            b.Content=line;CrownChoice(b,boardHue==hue);tones.Children.Add(b);
        }
        choices.Children.Add(tones);Add(sheet,choices,Dock.Top);
        var previewText=Contrast?"系统高对比度已暂停装饰。":
            "示例包含聊天壁纸的标题光线。选择纹样会启用顶栏装饰，保存后生效。";
        var hint=Text(previewText,12,true);hint.Margin=new Thickness(1,6,0,2);
        Add(sheet,hint,Dock.Bottom);
        var rows=new StackPanel();
        var bg=Contrast?SystemColors.WindowBrush:(SolidColorBrush)B(colors.Get(boardDark,"surface"));
        var fg=Contrast?SystemColors.WindowTextBrush:(SolidColorBrush)B(colors.Get(boardDark,"ink"));
        foreach(int i in crownOrder){
            string style=CrownArt.Styles[i];
            string name=motifNames[i];
            var pick=Btn("",()=>{
                o.TopLight=true;o.Crown=style;
                if(style!="classic")o.CrownHue=boardHue;
                if(o.Light<=0)o.Light=70;
                ToggleCrownBoard();
            });
            pick.Margin=new Thickness(0,0,4,i==crownOrder[crownOrder.Length-1]?0:10);pick.Padding=new Thickness(1);
            pick.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            pick.BorderThickness=new Thickness(1);
            bool selected=o.TopLight==true && o.Crown==style && (style=="classic"||o.CrownHue==boardHue);
            pick.Background=bg;pick.BorderBrush=selected?link:edge;
            AutomationProperties.SetName(pick,"选择"+name);
            AutomationProperties.SetHelpText(pick,selected?"已选择":"");
            pick.Content=new CrownStrip(style,boardHue,name,bg,fg,o.Light<=0 ? .7 : o.Light*.01,selected);
            rows.Children.Add(pick);
        }
        sheet.Children.Add(new ScrollViewer{Content=rows,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});
        return sheet;
    }
}

// Actual-size comparison in DIPs. The two rows have separate owners on the
// desktop, so their artwork stays independent of the illustrative labels.
sealed class CrownStrip:FrameworkElement
{
    readonly string style,hue,name;
    readonly SolidColorBrush paper,ink;
    readonly double level;
    readonly bool selected;
    static readonly Typeface glyph=new Typeface("Segoe MDL2 Assets");
    static readonly Typeface normal=new Typeface("Microsoft YaHei UI");
    static readonly Typeface title=new Typeface(new FontFamily("Microsoft YaHei UI"),FontStyles.Normal,FontWeights.SemiBold,FontStretches.Normal);
    internal CrownStrip(string style,string hue,string name,SolidColorBrush paper,SolidColorBrush ink,double level,bool selected){
        this.style=style;this.hue=hue;this.name=name;this.paper=paper;
        this.ink=SystemParameters.HighContrast?ink:CrownArt.LabelInk(paper.Color,ink);
        this.level=level;this.selected=selected;
        Height=96;IsHitTestVisible=false;
    }
    double Label(DrawingContext d,string s,double x,double y,Typeface face,double size){
        var text=new FormattedText(s,System.Globalization.CultureInfo.CurrentUICulture,FlowDirection.LeftToRight,
            face,size,ink,VisualTreeHelper.GetDpi(this).PixelsPerDip);
        d.DrawText(text,new Point(x,y-text.Height*.5));
        return text.Width;
    }
    protected override void OnRender(DrawingContext d){
        double w=ActualWidth;
        if(w<250)return;
        d.PushClip(new RectangleGeometry(new Rect(RenderSize),7,7));
        d.DrawRectangle(paper,null,new Rect(RenderSize));
        bool compact=w<730;
        double left=compact?84:222,right=w-130;
        bool contrast=SystemParameters.HighContrast;
        d.PushOpacity(contrast?1:.78);
        Label(d,compact?"Codex":"文件     编辑     视图     窗口     帮助",15,18,normal,12);
        Label(d,"\uE921",w-102,18,glyph,11);Label(d,"\uE922",w-64,18,glyph,11);Label(d,"\uE8BB",w-26,18,glyph,11);
        d.DrawRectangle(ink,null,new Rect(0,36,w,.14));
        d.Pop();
        bool day=CrownArt.OnLight(paper.Color);
        if(right-left>80)CrownArt.Paint(d,new Rect(left,1.5,right-left,33),style,hue,level,null,day);
        if(style!="classic" && !contrast){
            d.PushTransform(new TranslateTransform(0,36));
            d.PushOpacity(level);
            d.DrawDrawing(StudioPreview.HeaderArt(w,style,hue,day));
            d.Pop();d.Pop();
        }
        double labelWidth=Label(d,name,15,58,title,15);
        if(selected)Label(d,"\uE73E",27+labelWidth,58,glyph,13);
        d.PushOpacity(contrast?1:.74);
        Label(d,"\uE712",w-29,58,glyph,16);
        d.Pop();
        d.Pop();
    }
}
