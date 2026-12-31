using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;

// A short, in-memory series for the visible performance page. Render only
// observed samples. No fabricated lead-in, extrapolation or animated clock.
sealed class MemoryTrace : FrameworkElement
{
    internal Brush Line,Rule;
    const int Seconds=60;
    struct PointSample {internal long Tick,Bytes;}
    readonly List<PointSample> history=new List<PointSample>(Seconds+1);
    internal int Count {get{return history.Count;}}
    internal void Record(long stamp,long working){
        if(working<0)return;
        if(history.Count>0&&stamp<=history[history.Count-1].Tick)return;
        long earliest=stamp-Stopwatch.Frequency*Seconds;
        int count=0;
        while(count<history.Count&&history[count].Tick<earliest)count++;
        if(count!=0)history.RemoveRange(0,count);
        if(history.Count>=Seconds+1)history.RemoveAt(0);
        history.Add(new PointSample{Tick=stamp,Bytes=working});
        InvalidateVisual();
    }
    protected override void OnRender(DrawingContext d){
        double w=ActualWidth,h=ActualHeight;
        if(history.Count==0||w<16||h<14)return;
        var grid=new Pen(Rule,1);
        d.DrawLine(grid,new Point(0,h-3),new Point(w,h-3));
        for(int i=0;i<6;i++)d.DrawLine(grid,new Point(w*i/6,h-6),new Point(w*i/6,h));
        long lo=history[0].Bytes,hi=lo;
        foreach(var s in history){lo=Math.Min(lo,s.Bytes);hi=Math.Max(hi,s.Bytes);}
        // Avoid turning allocator noise into an apparent large excursion.
        double range=Math.Max(16d*1048576,(hi-lo)*1.2);
        double start=Math.Max(0,(lo+(double)hi-range)/2);
        long last=history[history.Count-1].Tick;
        Point? prior=null;
        var pen=new Pen(Line,1.65){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
        foreach(var s in history){
            double x=w-5-(w-10)*(last-s.Tick)/(Stopwatch.Frequency*(double)Seconds);
            double y=h-6-(h-11)*(s.Bytes-start)/range;
            var pos=new Point(x,y);
            if(prior.HasValue)d.DrawLine(pen,prior.Value,pos);
            prior=pos;
        }
        d.DrawEllipse(Line,null,prior.Value,3,3);
    }
}
