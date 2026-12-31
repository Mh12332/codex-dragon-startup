using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Automation;
using Pic=ChatWallpaper.PictureOptions;

sealed partial class DragonStudio
{
    int sampleSize;
    bool welcomeSample,typingSample;
    bool framedPreview;
    bool SamplePicker { get { return page>=8 || (page==0 && expanded); } }

    // These controls only change the mock workspace, never the theme file.
    void SizeSample(ChatWallpaper.CropMetrics metrics) {
        bool wide=SamplePicker&&sampleSize==1, narrow=SamplePicker&&sampleSize==2;
        double width=wide?1800:narrow?740:Math.Max(1,metrics.SharedWidth);
        double height=wide?960:narrow?880:Math.Max(1,metrics.SharedHeight);
        double side=wide?280:narrow?0:Math.Max(0,metrics.SideWidth);
        preview.SideFraction=side<1?0:Math.Max(.08,Math.Min(.49,side/width));
        preview.Width=Math.Max(760,Math.Min(920,width*.54));
        preview.LayoutScale=preview.Width/width;
        preview.Height=Math.Max(355,Math.Min(1260,height*preview.LayoutScale+36));
        preview.Conversation=SamplePicker&&!welcomeSample;
        preview.Typing=SamplePicker&&typingSample;
        if(page==1||page==2){
            framedPreview=!preview.Side&&preview.FramedSample();
            if(framedPreview)preview.IsHitTestVisible=false;
        }
    }

    void UpdateSceneCaption(){
        if(!SamplePicker||previewCaption==null||preview==null)return;
        var v=preview.Value;
        string caption="工作区预览";
        if(v.DuoFrame&&v.Enabled&&!v.NativeLaunch&&v.Strength>0)
            caption="预览 · 双人同框";
        if(v.StillWallpaper&&ThemeFile.IsMovie(v.Image)&&v.Enabled&&!v.NativeLaunch&&v.Strength>0)
            caption="预览 · 静读封面";
        if(v.PortraitFrame&&v.Enabled&&!v.NativeLaunch&&v.Strength>0&&!ThemeFile.IsMovie(v.Image))
            caption=preview.FramedSample()?"预览 · 人物靠右":"预览 · 自动全景";
        previewCaption.Tag=caption;
        previewCaption.Text=previewCaption.ActualWidth>0&&previewCaption.ActualWidth<112?"预览":caption;
        previewCaption.ToolTip=caption+"   "+(int)Math.Round(preview.Width/preview.LayoutScale)+" × "+
            (int)Math.Round((preview.Height-36)/preview.LayoutScale);
    }

    FrameworkElement SceneBar(ChatWallpaper.CropMetrics metrics){
        previewCaption.SizeChanged+=delegate(object sender,SizeChangedEventArgs e){
            var label=sender as TextBlock;
            if(label==null||label.Tag==null||!ReferenceEquals(label,previewCaption))return;
            string caption=(string)label.Tag;
            if(label.Text==caption||label.Text=="预览")
                label.Text=e.NewSize.Width<112?"预览":caption;
        };
        var bar=new Grid { Margin=new Thickness(0,11,0,0) };
        bar.ColumnDefinitions.Add(new ColumnDefinition{ Width=new GridLength(3,GridUnitType.Star) });
        bar.ColumnDefinitions.Add(new ColumnDefinition{ Width=new GridLength(3,GridUnitType.Star) });
        var choices=new Button[6];
        Action sync=()=>{
            SizeSample(metrics);
            preview.InvalidateVisual();
            UpdateSceneCaption();
            for(int i=0;i<choices.Length;i++){
                var b=choices[i];
                bool active=i<3?(i==2?typingSample:!typingSample&&((i==1)==welcomeSample)):sampleSize==i-3;
                b.Background=active?(Contrast?accent:surface):Brushes.Transparent;
                b.Foreground=active?(Contrast?SystemColors.HighlightTextBrush:link):muted;
                b.FontWeight=active?FontWeights.SemiBold:FontWeights.Normal;
                AutomationProperties.SetHelpText(b,active?"当前预览":"仅切换预览");
            }
        };
        string[] names={"对话","新对话","输入中","当前","宽屏","窄窗"};
        string[] tips={"预览编程对话","预览新对话","模拟输入框获得焦点","使用最近的工作区尺寸","1800 × 960，显示侧栏","740 × 880，收起侧栏"};
        for(int group=0;group<2;group++){
            var row=new UniformGrid{Rows=1,Columns=3};
            for(int i=group*3;i<(group+1)*3;i++){
                int k=i;
                var b=choices[i]=Btn(names[i],()=>{
                    if(k<3){welcomeSample=k==1;typingSample=k==2;}else sampleSize=k-3;
                    sync();
                });
                b.FontSize=12;b.Margin=new Thickness();b.Padding=new Thickness(1,5,1,5);b.ToolTip=tips[i];
                AutomationProperties.SetName(b,"预览"+names[i]);row.Children.Add(b);
            }
            var rim=new Border{Child=row,Padding=new Thickness(3),Background=Contrast?soft:B(o.DarkStudio?"#BC15172C":"#C5F2F1FB"),
                CornerRadius=new CornerRadius(10),Margin=new Thickness(group==1?7:0,0,0,0)};
            Grid.SetColumn(rim,group);bar.Children.Add(rim);
        }
        sync();return bar;
    }
}

sealed partial class StudioPreview
{
    static bool Landscape(double aspect){return aspect>=1.28&&aspect<=2.6;}
    internal bool FramedSample(){
        if(!Value.PortraitFrame||!Value.Enabled||Value.NativeLaunch||ThemeFile.IsMovie(Value.Image)||
            Width-Math.Round(Width*SideFraction)<1000*LayoutScale||Height-36<450*LayoutScale)return false;
        var item=ImageFor(Value,0);
        return item!=null&&Landscape(item.Aspect);
    }
    // Match portraitFrame() and portraitAtmosphere() in the wallpaper renderer.
    // Only the artwork changes. Native text and code retain the full reading lane.
    bool DrawPortrait(DrawingContext d,Pic p,SourceImage item,Rect chat,double unit){
        if(!Value.PortraitFrame||p!=Value||ThemeFile.IsMovie(p.Image))return false;
        var image=p.Blur==0?item.Source:item.Soft;
        double aspect=item.Aspect;
        double w=chat.Width/unit,h=chat.Height/unit;
        if(w<1000||h<450||!Landscape(aspect))return false;
        double lane=Math.Max(128,(w-760)*.5);
        double width=Math.Min(Math.Min(h*.99*aspect,w*.91),Math.Max(512,lane*2.58)*Value.PortraitScale*.01);
        double height=width/aspect;
        var target=new Rect(chat.Right-width*unit,chat.Y+(h-height)*unit*.48,width*unit,height*unit);
        double fit=Math.Min(1,Math.Max(0,(w-970)/230));
        double protect=Value.Reading*.01;
        double end=Math.Min(1,Math.Max(.33,1-Math.Min(lane,w*(100-Value.ReadWidth)*.005)/width));
        double clear=Math.Min(1,end+Math.Min(.15,lane*.38/width));
        double mid=(1-protect)*(1-protect*.62);
        double opacity=1-protect*(1-fit*.24)*(1-fit);
        d.PushClip(new RectangleGeometry(chat));
        double strength=p.Strength*.01;
        if(ChatDecorated){
            var center=new Point(chat.X+chat.Width*.99,chat.Y+chat.Height*.47);
            double r=target.Height*.56;
            double chart=Math.Min(370,Math.Min(lane-45,h*.44));
            if(chart>=150){
                double size=chart*unit;
                bool day=.213*surface.Color.R+.715*surface.Color.G+.072*surface.Color.B>140;
                d.PushOpacity(strength*Finish*(day?.55:.63));
                d.DrawRectangle(StudioMotifs.Plate(Value.Motif,Value.CrownHue,day),null,
                    new Rect(chat.X,chat.Y+(chat.Height-size*540/330)*.5,size,size*540/330));
                d.Pop();
            }
            HeaderHaze(d,chat.Right,center.Y,chat.Width*.38,chat.Height*.70,pigments.Tint,.40*strength*Finish);
            HeaderHaze(d,chat.X+chat.Width*.98,chat.Y+chat.Height*.77,chat.Width*.32,chat.Height*.47,pigments.Second,.18*strength*Finish);
            HeaderHaze(d,chat.Left,chat.Y+chat.Height*.12,chat.Width*.23,chat.Height*.63,pigments.Tint,.16*strength*Finish);
            HeaderHaze(d,chat.X+chat.Width*.30,chat.Bottom,chat.Width*.53,chat.Height*.21,pigments.Metal,.09*strength*Finish);
            d.DrawEllipse(null,new Pen(Tint(pigments.Second,.49*strength),.65),center,r,r);
            d.DrawEllipse(null,new Pen(Tint(pigments.Second,.21*strength),.65),center,r*1.033,r*1.033);
        }
        var ink=Colors.Black;
        var horizontal=new LinearGradientBrush(new GradientStopCollection{
            Stop(ink,0,0),Stop(ink,mid,.33),Stop(ink,mid,end),
            Stop(ink,opacity,clear),Stop(ink,opacity,1)
        },new Point(),new Point(1,0));
        var vertical=new LinearGradientBrush(new GradientStopCollection{
            Stop(ink,0,0),Stop(ink,1,.19),Stop(ink,1,.73),Stop(ink,0,1)
        },new Point(),new Point(0,1));
        d.PushOpacity(strength*FocusDepth);d.PushOpacityMask(horizontal);d.PushOpacityMask(vertical);
        d.DrawImage(image,target);
        d.Pop();d.Pop();d.Pop();d.Pop();
        return true;
    }
}
