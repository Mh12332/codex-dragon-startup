using System;
using System.IO;
using System.Threading.Tasks;
using Opt = ChatWallpaper.Options;

// Active is what was actually displayed, not what the schedule requested.
// A temporarily unreadable theme falls back to the manual look (null).
// Keep the retry deadline separate so returning to a different theme is immediate.
internal sealed class ThemeActivation
{
    internal const int RetryMs=30000;
    string failedKey;
    long retryAt;
    internal string Active {get;private set;}
    internal string Candidate(string key,long now){
        return key==failedKey&&now<retryAt?null:key;
    }
    internal void Record(string key,bool succeeded,long now){
        Active=succeeded?key:null;
        if(!succeeded){failedKey=key;retryAt=now+RetryMs;}
        else if(key==failedKey)failedKey=null;
    }
    internal void Reset(){Active=failedKey=null;retryAt=0;}
}

// Runs on the existing tray heartbeat. A scheduled appearance is a transient
// layer; it never replaces the editor's draft or rewrites the user's defaults.
sealed partial class DragonContext
{
    Opt manualLook;
    ThemeAutomation timetable;
    readonly ThemeActivation scheduledLook=new ThemeActivation();
    string loadingKey;
    Task<Opt> loadingLook;
    volatile int loadTicket;
    long checkDue;
    int launchNumber=Guid.NewGuid().GetHashCode() & Int32.MaxValue;
    DateTime lastClient;
    internal Opt ManualAppearance {get{return manualLook??appearance;}}
    // A confirmed deletion persists even when unrelated changes in the
    // editor are discarded. Re-evaluate the original plan without saving it.
    void RefreshAfterDeletion()
    {
        var baseline=ManualAppearance;
        ResetAutomationClock();
        Apply(baseline);
    }
    bool AutomationNeedsSession {
        get {
            return loadingLook!=null && !ManualAppearance.NativeLaunch &&
                timetable!=null && timetable.Resolve(DateTime.Now,launchNumber,null)==loadingKey;
        }
    }

    void ResetAutomationClock()
    {
        ++loadTicket;
        ThemeAutomation.ActiveMedia=null;
        ThemeAutomation.PendingMedia=null;
        scheduledLook.Reset();
        manualLook=null;timetable=null;loadingKey=null;loadingLook=null;checkDue=0;
    }
    void ObserveAutomationClient(DateTime started)
    {
        if(started<=lastClient)return;
        if(lastClient!=DateTime.MinValue){
            launchNumber=launchNumber==Int32.MaxValue?0:launchNumber+1;
            checkDue=0;
        }
        lastClient=started;
    }
    bool AutomationTick()
    {
        if(Playing||settingsWindow!=null||clock.ElapsedMilliseconds<checkDue)return false;
        if(timetable==null){
            manualLook=appearance;
            timetable=ThemeAutomation.Unpack(manualLook.LocalPlan);
        }
        if(timetable.Broken||manualLook.NativeLaunch||
            (timetable.Mode=="off"&&timetable.Pinned==null))return false;
        checkDue=clock.ElapsedMilliseconds+2500;
        string key=scheduledLook.Candidate(timetable.Resolve(DateTime.Now,launchNumber,null),clock.ElapsedMilliseconds);
        if(key==scheduledLook.Active){
            if(loadingLook!=null){
                ++loadTicket;loadingLook=null;loadingKey=null;ThemeAutomation.PendingMedia=null;
            }
            return false;
        }
        Opt next;
        bool loadedOk=true;
        try{
            if(ThemeAutomation.UserKey(key)){
                // A saved .dragon can contain two high-resolution images.
                // Never decode it on the notification-area UI thread.
                if(loadingLook==null || loadingKey!=key){
                    var source=manualLook;
                    loadingKey=key;
                    int ticket=++loadTicket;
                    loadingLook=Task.Run(()=>{
                        lock(ThemeAutomation.MediaGate){
                            if(ticket!=loadTicket)return source;
                            var loaded=ThemeAutomation.Overlay(source,key,wallpaper.Library);
                            if(ticket==loadTicket)ThemeAutomation.PendingMedia=ThemeAutomation.Media(loaded);
                            return loaded;
                        }
                    });
                    loadingLook.ContinueWith(t=>{var ignored=t.Exception;},TaskContinuationOptions.OnlyOnFaulted);
                }
                if(!loadingLook.IsCompleted){checkDue=clock.ElapsedMilliseconds+150;return false;}
                next=loadingLook.GetAwaiter().GetResult();
            }else next=ThemeAutomation.Overlay(manualLook,key,null);
        }catch(ThemeAutomation.RemovedTheme missing){
            // A single inventory also handles a whole collection removed
            // between launches. Don't retry every vanished item in turn.
            timetable.RepairMissing(missing.Available);
            ++loadTicket;loadingLook=null;loadingKey=null;ThemeAutomation.PendingMedia=null;
            checkDue=0;
            return false;
        }catch(Exception){
            loadedOk=false;
            next=manualLook;
            lastIntro="计划中的主题已移除或暂不可用，已恢复手动外观。";
        }
        ++loadTicket;
        ThemeAutomation.ActiveMedia=ThemeAutomation.Media(next);
        ThemeAutomation.PendingMedia=null;
        loadingLook=null;loadingKey=null;
        scheduledLook.Record(key,loadedOk,clock.ElapsedMilliseconds);
        if(next.OverlayKey==appearance.OverlayKey&&next.SameAs(appearance))return false;
        Apply(next); // re-enters Tick once; checkDue prevents another evaluation
        return true;
    }
}
