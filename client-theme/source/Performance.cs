using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;

// Aggregate the normal wallpaper replies. No separate page probe, message,
// session identifier, project name or permanent performance log is needed.
internal sealed class DragonPageSample
{
    internal int Pages, Videos, Playing, Visible, Focused, PausedByLoad, BackgroundVideos, BackgroundPlaying;
    internal double PaintMs=-1;
    internal long MountedAt=-1;
    internal readonly long Captured=Stopwatch.GetTimestamp();
    internal bool Expired {get{return (Stopwatch.GetTimestamp()-Captured)/Stopwatch.Frequency>=20;}}

    static object Take(IDictionary<string,object> row,string key){
        object result;
        if(!row.TryGetValue(key,out result))return null;
        row.Remove(key);
        return result;
    }
    static double Number(object value){
        if(value is double || value is int || value is long || value is decimal){
            var n=Convert.ToDouble(value);
            if(n>=0&&n<=60000)return n;
        }
        return -1;
    }
    internal void Include(IDictionary<string,object> row,bool mounted,bool selected,long now){
        if(mounted&&MountedAt<0)MountedAt=now;
        // Drop ephemeral counters before serializing the preview geometry.
        double videos=Number(Take(row,"DragonVideos"));
        var playing=Take(row,"DragonPlaying");
        double running=Number(Take(row,"DragonPlayingCount"));
        var visible=Take(row,"DragonVisible");
        var focused=Take(row,"DragonFocused");
        double paint=Number(Take(row,"DragonPaintMs"));
        if(selected)PaintMs=-1;
        if(!mounted||(videos!=0&&videos!=1&&videos!=2)||!(playing is bool)||!(visible is bool)||!(focused is bool))return;
        // Older clients send one playback flag. A dual-video page reports
        // the exact count so one buffering track cannot inflate the total.
        if(videos<2)running=videos==1&&(bool)playing?1:0;
        else if((running!=0&&running!=1&&running!=2)||(running>0)!=(bool)playing)return;
        Pages++;
        Videos+=(int)videos;
        if(!(bool)visible||!(bool)focused)BackgroundVideos+=(int)videos;
        if((bool)visible){
            Visible++;
            if((bool)focused)Focused++;
            Playing+=(int)running;
            if(!(bool)focused)BackgroundPlaying+=(int)running;
        }
        object reason;
        if(row.TryGetValue("MotionReason",out reason)&&"adaptive".Equals(reason))PausedByLoad++;
        if(selected)PaintMs=paint;
    }
}

internal sealed class DragonPerformance
{
    internal readonly long FirstMs, ApplyMs;
    internal readonly DragonPageSample Sample;
    internal DragonPerformance(long first,long apply,DragonPageSample sample){
        FirstMs=first;ApplyMs=apply;Sample=sample;
    }
}

// All updates run under the wallpaper worker's existing gate. The WPF
// dispatcher sees only completed, published snapshots, never partial totals.
internal sealed class DragonPerformanceMeter
{
    long launched=-1,changing=-1,first=-1,applied=-1;
    volatile DragonPerformance last=new DragonPerformance(-1,-1,null);
    internal DragonPerformance Latest {get{return last;}}
    internal static long Now {get{return Stopwatch.GetTimestamp();}}
    static long Ms(long from,long to){
        return Math.Max(0,(long)Math.Round((to-from)*1000.0/Stopwatch.Frequency));
    }
    internal void Begin(long now){
        launched=now;
        changing=first=applied=-1;
        Invalidate();
    }
    internal void Editing(bool active,long now){
        if(!active){launched=changing=-1;}
        else if(first>=0)changing=now;
        else if(launched<0)launched=now;
        Invalidate();
    }
    internal void Invalidate(){last=new DragonPerformance(first,applied,null);}
    internal void Report(DragonPageSample batch){
        if(batch.MountedAt>=0){
            if(launched>=0&&first<0)first=Ms(launched,batch.MountedAt);
            if(changing>=0)applied=Ms(changing,batch.MountedAt);
            launched=changing=-1;
        }
        last=new DragonPerformance(first,applied,batch.Pages==0?null:batch);
    }
}
