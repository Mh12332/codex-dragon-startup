using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Entry=TaskActivity.Entry;
using View=WallpaperSession.TaskView;

// No profile access, shell activation, tray registration or visible windows.
internal static class TaskDeskTests
{
    const long T=1798370000000;
    const string A="01985d8d-5168-71aa-ad40-e3e6c70d109b";
    const string B="01985d8d-5168-71aa-ad40-e3e6c70d109d";
    static int checks;
    static void Check(bool value,string label){if(!value)throw new Exception(label);checks++;}
    static Entry E(string state,long offset,string id=A){
        return new Entry("k"+id,id,state,T-30000,T+offset,
            state=="waiting"||state=="running"?0:T+offset,"PRIVATE");
    }
    static void Signals(){
        var d=new TaskDesk();d.Reset(T);
        var none=new View[0];
        var running=new[]{E("running",-30000)};
        var waiting=new[]{E("waiting",500)};
        foreach(var reason in new[]{"deliver","seen","quiet","dismiss","expired","resolved"}){
            d.Reset(T);
            var both=new[]{E("completed",100,B),waiting[0]};
            d.Update(both.Take(1).ToArray(),none,T+150,true,false);
            Check(d.Update(both.Take(1).ToArray(),none,T+1400,true,false).Single().SessionId==B,"first toast");
            d.Update(both,none,T+1800,true,false,true);
            Check(d.Update(both,none,T+3100,true,false,true)==null,"busy queues second toast");
            d.Update(null,new[]{new View(A,false,T+3200,true)},T+3300,reason!="quiet",reason=="seen",true);
            if(reason=="dismiss")d.DismissAlerts();
            var deferred=d.Update(reason=="resolved"?running:both,none,T+(reason=="expired"?22000:4200),true,false);
            Check(reason=="deliver"?deferred!=null&&deferred.Single().SessionId==A:deferred==null,"deferred toast "+reason);
            Check(d.Update(both,none,T+23500,true,false)==null,"no immediate replay");
        }
        d.Reset(T);
        Check(d.Update(null,none,T,true,false)==null&&d.Items==null,"not loaded");
        Check(d.Update(running,none,T,true,false)==null&&d.Running==1,"no start popup");
        Check(d.Update(waiting,none,T+600,true,false)==null&&d.Waiting==1,"queue");
        var one=d.Update(waiting,none,T+1800,true,false);
        Check(one.Length==1&&one[0].SessionId==A,"approval routing");
        Check(d.Update(waiting,none,T+4000,true,false)==null,"waiting once");
        Check(d.Update(running,none,T+4500,true,false)==null&&!d.IsCurrent(one[0]),"response cancels stale popup");
        var later=new[]{E("waiting",5200)};
        d.Update(later,none,T+5300,true,false);
        Check(d.Update(later,none,T+6600,true,false).Length==1,"second request");
        var batch=new[]{E("failed",6800),E("completed",7000,B)};
        d.Update(batch,none,T+7350,true,false);
        Check(d.Update(batch,none,T+8700,true,false).Length==2,"batch");
        Check(d.Update(batch,none,T+10200,true,false)==null,"dedupe batch");
        d.Update(new Entry[0],none,T+10800,true,false);
        Check(d.Update(batch,none,T+10900,true,false)==null&&d.Update(batch,none,T+12200,true,false)==null,"reappearing terminal records");
        foreach(var state in new[]{"failed","completed","aborted","waiting"}){
            d.Reset(T);var row=new[]{E(state,100)};
            d.Update(row,none,T+200,true,false);
            var note=d.Update(row,none,T+1450,true,false);
            Check(note!=null&&note.Single().State==state,"notify "+state);
            Check(d.Update(row,none,T+3000,true,false)==null,"once "+state);
            d.Reset(T);d.Update(row,none,T+200,true,false);
            Check(d.Update(null,none,T+1450,true,false)==null&&d.Items==null,"partial poll "+state);
            Check(d.Update(row,none,T+2700,true,false).Single().State==state&&
                d.Update(row,none,T+4100,true,false)==null,"recover without duplicate "+state);
            foreach(string reason in new[]{"expired","quiet","seen","removed","resolved"}){
                d.Reset(T);d.Update(row,none,T+200,true,false);
                d.Update(null,new[]{new View(A,false,T+1250,true)},T+1450,reason!="quiet",reason=="seen");
                Check(d.Update(reason=="removed"?new Entry[0]:reason=="resolved"?running:row,none,
                    reason=="expired"?T+20000:T+2800,true,false)==null,reason+" during gap "+state);
            }
            d.Reset(T);
            d.Update(row,none,T+200,false,false);
            Check(d.Update(row,none,T+3100,true,false)==null,"no replay after focus "+state);
            d.Reset(T);var view=new[]{new View(A,false,T+10,true)};
            d.Update(row,view,T+300,true,true);
            Check(d.Update(row,view,T+1500,true,false)==null,"active session "+state);
            d.Reset(T);
            var old=new[]{E(state,-500)};
            d.Update(old,none,T+300,true,false);
            Check(d.Update(old,none,T+2000,true,false)==null,"no startup flood "+state);
        }
        d.Reset(T);
        d.Update(waiting,none,T+550,true,false);
        Check(d.Update(running,none,T+2300,true,false)==null,"short lived confirmation");
        var pages=new[]{new View(A,true,T+2500),new View(B,false,T+2500,true)};
        d.Update(running,pages,T+2600,true,true);
        Check(d.Waiting==1&&d.Update(running,pages,T+3800,true,true).Single().SessionId==A,"other window needs attention");
        d.Update(running,pages,T+11000,true,true);
        Check(d.Waiting==0,"stale DOM hint");
        d.Reset(T);d.Update(waiting,none,T+1000,true,false);
        Check(d.Update(waiting,none,T+2200,false,false)==null,"disabling cancels pending");
        Check(d.Update(new Entry[0],none,T+3500,true,false)==null,"vanished is not failed");
        Check(TaskDesk.Link(A.ToUpperInvariant())=="codex://threads/"+A,"normalized");
        foreach(var bad in new[]{null,"",Guid.Empty.ToString(),A+"?x",A+"/a","codex://threads/"+A,"../"," "+A,"{"+A+"}"})
            Check(TaskDesk.Link(bad)==null,"reject unsafe destination");
        var settings=new ChatWallpaper.Options();
        Check(!settings.TaskOverview&&settings.TaskAlerts,"fresh installs wait for consent");
        var changed=settings.Copy();changed.TaskOverview=true;changed.TaskAlerts=false;
        Check(!changed.SameAs(settings)&&changed.SameAs(settings,false),"preferences independent of appearance");
        foreach(var dp in new[]{1.0,1.25,1.5,2.0}){
            var area=new System.Drawing.Rectangle(-1440,-50,1440,805);
            foreach(var p in new[]{new System.Drawing.Point(-1430,-40),new System.Drawing.Point(-20,760)})
                foreach(bool panel in new[]{true,false}){
                    var rect=DragonContext.PopupBounds(area,p,dp,408,462,panel);
                    Check(area.Contains(rect),"popup stays on screen");
                }
        }
    }
    static void Cards(){
        var path=Path.GetFullPath("client-theme/bin/TaskDeskTests");
        Directory.CreateDirectory(path);
        foreach(bool dark in new[]{true,false})foreach(var state in new[]{"waiting","completed","aborted","failed","batch","missing"}){
            int lists=0,opens=0;
            var rows=state=="batch"?new[]{E("completed",0),E("waiting",0,B)}:
                state=="missing"?new[]{E("failed",0,null)}:new[]{E(state,0)};
            var card=new TaskToast(dark,rows,e=>{Check(e.SessionId==A,"correct session");opens++;},()=>lists++);
            Check(!card.ShowActivated&&!card.ShowInTaskbar&&card.Topmost,"non-activating window");
            Check(!card.Detail.Contains("PRIVATE")&&!card.Detail.Contains(A),"no project or session key in notification");
            var root=(FrameworkElement)card.Content;
            var size=new Size(card.Width,card.Height);
            root.Measure(size);root.Arrange(new Rect(size));root.UpdateLayout();
            var image=new RenderTargetBitmap((int)size.Width,(int)size.Height,96,96,PixelFormats.Pbgra32);
            image.Render(root);
            var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(image));
            using(var file=File.Create(Path.Combine(path,(dark?"dark-":"light-")+state+".png")))encoder.Save(file);
            var handle=new WindowInteropHelper(card).EnsureHandle();
            Check(handle!=IntPtr.Zero&&!card.IsVisible,"hidden handle");
            root.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice,0,MouseButton.Left){RoutedEvent=UIElement.MouseLeftButtonUpEvent});
            Check(state=="batch"||state=="missing"?opens==0&&lists==1:opens==1&&lists==0,"safe click "+state);
        }
    }
    [STAThread] public static int Main(){
        try{Signals();Cards();Console.WriteLine("PASS "+checks+" tray notification, event routing, privacy and DPI checks");return 0;}
        catch(Exception error){Console.Error.WriteLine(error.Message);Console.Error.WriteLine(error.StackTrace);return 1;}
    }
}
