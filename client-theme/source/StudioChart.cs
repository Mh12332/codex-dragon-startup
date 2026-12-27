using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;

// Fixed-size drawing data only. Reuse the same immutable planisphere on the
// rail and in the chat sample, including during live resizing and blur edits.
static class StudioChart
{
    static readonly Brush[] charts=new Brush[CrownArt.Hues.Length*2];
    internal static Brush For(string hue,bool day) {
        int index=Array.IndexOf(CrownArt.Hues,CrownArt.Hue(hue))+(day?CrownArt.Hues.Length:0);
        if(charts[index]!=null)return charts[index];
        var palette=CrownArt.Palette(hue);
        var ink=new SolidColorBrush(day?palette.Shadow:palette.Body);
        var light=new SolidColorBrush(day?palette.Brass:palette.Gold);
        var white=new SolidColorBrush(day?palette.Ink:palette.Pearl);
        var line=new Pen(ink,1);
        var fine=new Pen(light,1);
        var center=new Point(7,269);
        var group=new DrawingGroup();
        using(var d=group.Open()){
            d.PushOpacity(.43);
            d.DrawGeometry(null,line,Geometry.Parse("M-21 16 Q267 55 207 273 T-13 514 M-8 55 Q320 131 176 345 T-18 493"));
            d.DrawEllipse(null,new Pen(ink,1){DashStyle=new DashStyle(new[]{1.0,8},0)},center,183,183);
            d.DrawEllipse(null,line,center,175,175);
            d.DrawEllipse(null,new Pen(ink,1){DashStyle=new DashStyle(new[]{56.0,8,4,9,13,240},0)},center,158,158);
            d.DrawGeometry(null,fine,Geometry.Parse("M2 403 L68 350 93 266 166 237 204 151 258 125 M93 266 L47 228 68 194 42 160"));
            d.PushTransform(new RotateTransform(-29,89,265));d.DrawEllipse(null,line,new Point(89,265),169,23);d.Pop();
            d.DrawEllipse(null,fine,new Point(93,266),24,24);
            d.DrawEllipse(null,fine,new Point(204,151),9,9);
            d.DrawGeometry(null,fine,Geometry.Parse("M93 206V326 M54 266H132 M28 350H63 M68 315V344"));d.Pop();
            d.DrawGeometry(light,null,Geometry.Parse("M181 251A18 18 0 0 0 181 287 14 18 0 0 1 181 251Z"));
            var star=Geometry.Parse("M0 -10 Q1 -1 8 0 Q1 1 0 10 Q-1 1 -8 0 Q-1 -1 0 -10Z");
            foreach(var p in new[]{new Point(93,266),new Point(68,350),new Point(204,151),new Point(152,412)}){
                double size=p.X==93?1.7:p.X==152?.53:1;
                d.PushTransform(new MatrixTransform(size,0,0,size,p.X,p.Y));d.DrawGeometry(light,null,star);d.Pop();
            }
            foreach(var p in new[]{new Point(47,228),new Point(166,237),new Point(258,125),new Point(68,194),
                new Point(42,160),new Point(196,83),new Point(289,210),new Point(35,411),new Point(157,305)})
                d.DrawEllipse(white,null,p,1.9,1.9);
        }
        var brush=new DrawingBrush(group){ViewboxUnits=BrushMappingMode.Absolute,Viewbox=new Rect(0,0,330,540),Stretch=Stretch.Fill};
        brush.Freeze();
        return charts[index]=brush;
    }
}

sealed partial class DragonStudio
{
    string railHue,railMotif;
    void SyncRail(){
        if(railArt==null||Contrast)return;
        var hue=CrownArt.Hue(o.NativeLaunch?"dawn":o.CrownHue);
        string motif=o.NativeLaunch?"classic":o.Motif;
        if(railHue==hue&&railMotif==motif)return;
        railMotif=motif;
        railHue=hue;
        railArt.Background=StudioMotifs.Plate(motif,hue,false);
        foreach(var child in navTabs.Children){
            var tab=child as Button;
            if(tab!=null&&(int)tab.Tag==page)StyleNav(tab);
        }
    }
}
