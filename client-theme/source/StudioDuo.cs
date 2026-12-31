using System;
using System.Windows;
using System.Windows.Media;
using Pic=ChatWallpaper.PictureOptions;

sealed partial class StudioPreview
{
    // Keep the two subjects inside the conversation, including when an opaque
    // navigation column occupies part of the shared panorama. Coordinates
    // match the layout of the video and its embedded poster in the renderer.
    internal static Rect DuoBounds(Rect area,Rect chat,double aspect,Pic picture){
        if(area.IsEmpty || chat.IsEmpty || aspect<=0 || chat.Width<=0 || area.Height<=0)return area;
        double width=Math.Min(Math.Max(area.Width,area.Height*aspect)*picture.Zoom*.01,
                     Math.Min(1.5*chat.Width,1.32*area.Height*aspect));
        double height=width/aspect;
        double x=area.Left+(area.Width-width)*picture.CropX*.01;
        double y=area.Top+(area.Height-height)*picture.CropY*.01;
        return new Rect(
            Math.Max(chat.Left+.035*chat.Width-.20*width,Math.Min(x,chat.Right-.035*chat.Width-.80*width)),
            Math.Max(area.Top+.08*area.Height-.14*height,Math.Min(y,area.Bottom-.06*area.Height-.70*height)),
            width,height);
    }
    static int FeatherPair(DrawingContext d,Rect area,Rect image){
        int n=0;
        for(int axis=0;axis<2;axis++){
            bool h=axis==0;
            bool near=h?image.Left>area.Left+.5:image.Top>area.Top+.5;
            bool far=h?image.Right<area.Right-.5:image.Bottom<area.Bottom-.5;
            if(!near&&!far)continue;
            double inset=h?.07:.12;
            var mask=new LinearGradientBrush{
                MappingMode=BrushMappingMode.Absolute,StartPoint=image.TopLeft,
                EndPoint=h?image.TopRight:image.BottomLeft};
            if(near)mask.GradientStops.Add(new GradientStop(Colors.Transparent,0));
            mask.GradientStops.Add(new GradientStop(Colors.Black,inset));
            mask.GradientStops.Add(new GradientStop(Colors.Black,1-inset));
            if(far)mask.GradientStops.Add(new GradientStop(Colors.Transparent,1));
            mask.Freeze();
            d.PushOpacityMask(mask);
            n++;
        }
        return n;
    }
}
