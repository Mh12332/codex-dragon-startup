using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Entry=ThemeLibrary.Entry;
using Panel=DragonStudio.HealthPanel;
using Opt=ChatWallpaper.Options;

sealed partial class DragonStudio {
    internal sealed partial class HealthPanel {
        internal bool HealthTestApplying {get{return committing;}}
    }
    internal ThemeAutomation HealthTestPlan {get{return Plan;}}
    internal string HealthTestProfiles {get{return o.LocalProfiles;}}
    internal void DiscardHealthTest(){o=initial.Copy();ResetAutomation();Close();}
    internal void SaveHealthTest(){SaveAutomation();}
}

static class ThemeHealthTests
{
    static int checks;
    static readonly string output=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"ThemeHealth");
    static void Check(bool ok,string label){
        if(!ok)throw new Exception("ThemeHealth: "+label);
        checks++;
    }
    static void Reject(Action test,string label){
        try{test();}catch(IOException){Check(true,label);return;}catch(InvalidOperationException){Check(true,label);return;}
        Check(false,label);
    }
    static string Filename(Entry e){return Path.Combine(e.Folder,e.Id+"."+e.Name+".dragon");}
    static string Hash(string p){using(var sha=SHA256.Create())using(var input=File.OpenRead(p))return Convert.ToBase64String(sha.ComputeHash(input));}
    static string Inventory(string p){
        return String.Join("|",Directory.GetFileSystemEntries(p,"*",SearchOption.AllDirectories).OrderBy(f=>f)
            .Select(f=>f+(File.Exists(f)?" "+Hash(f):"")));
    }
    static void Wait(Func<bool> check){
        var frame=new DispatcherFrame();
        var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(12)};
        var clock=Stopwatch.StartNew();
        timer.Tick+=delegate{if(check()||clock.ElapsedMilliseconds>20000)frame.Continue=false;};
        timer.Start();try{Dispatcher.PushFrame(frame);}finally{timer.Stop();}
        Check(check(),"dispatcher completion");
    }
    static void Render(Window win,string name,int width,int height){
        var content=(FrameworkElement)win.Content;
        var size=new Size(width,height);
        content.Measure(size);content.Arrange(new Rect(size));content.UpdateLayout();
        Check(content.ActualWidth<=width && content.ActualHeight<=height,"fits viewport");
        var image=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
        var bg=new DrawingVisual();
        using(var dc=bg.RenderOpen())dc.DrawRectangle(win.Background,null,new Rect(size));
        image.Render(bg);image.Render(content);
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(image));
        using(var f=File.Create(Path.Combine(output,name+".png")))png.Save(f);
    }
    static void Ui(ChatWallpaper store,Opt o,string root,string missing,bool dark){
        string config=Path.Combine(root,"colors.toml");
        File.WriteAllText(config,"[desktop]\nappearanceTheme = '"+(dark?"dark":"light")+"'\n");
        var studio=new DragonStudio(store,o,()=>"测试",(h,value)=>{},new ClientColors(config));
        var panel=new Panel(studio);
        string before=Inventory(root);
        panel.Start();Check(panel.Running,"background scan");
        Wait(()=>!panel.Running);
        Check(panel.Results!=null,"success");
        var results=panel.Results;
        string prefix=dark?"dark-":"light-";
        Render(panel.Win,prefix+"report",920,702);
        Render(panel.Win,prefix+"compact",524,515);
        var missingItem=results.Items.Single(x=>x.Key==missing);
        panel.Preview(missingItem);Render(panel.Win,prefix+"repair",612,620);
        var dup=results.Items.Single(x=>x.Group=="重复");
        panel.Preview(dup);Render(panel.Win,prefix+"isolate",800,643);
        Check(before==Inventory(root)&&!panel.Changed,"read-only previews");
        panel.Confirm(missingItem);Check(!panel.Changed,"cannot confirm a different row");
        panel.Preview(missingItem);
        panel.Confirm(missingItem);
        // Change a rule before the dispatcher receives the worker result.
        studio.HealthTestPlan.OnlyFavorites=!studio.HealthTestPlan.OnlyFavorites;
        Wait(()=>!panel.HealthTestApplying&&!panel.Running);
        Check(!panel.Changed&&studio.HealthTestPlan.References(missing)&&DayNight.Has(studio.HealthTestProfiles,missing),
            "queued repair cannot overwrite a changed draft");
        studio.HealthTestPlan.OnlyFavorites=!studio.HealthTestPlan.OnlyFavorites;
        panel.Confirm(missingItem);
        Wait(()=>panel.Changed&&!panel.Running);
        Check(!studio.HealthTestPlan.References(missing)&&!DayNight.Has(studio.HealthTestProfiles,missing),"clear chosen links");
        Check(studio.HealthTestPlan.DayKey=="coast"&&studio.HealthTestPlan.Pinned==null&&
            studio.HealthTestPlan.History.Count==1&&DayNight.Has(studio.HealthTestProfiles,"radio"),"other settings and history survive");
        Check(before==Inventory(root),"no settings written by repair");
        Check(panel.Results.Items.All(x=>x.Key!=missing),"staged fix no longer shown");
        panel.Win.Close();
        var leaving=new Panel(studio);leaving.Start();leaving.Win.Close();
        studio.DiscardHealthTest();
        var demo=new DragonStudio(store,o,()=>"测试",(h,value)=>{},new ClientColors(config),true);
        var demoPanel=new Panel(demo);
        demoPanel.Start();
        Check(!demoPanel.Running&&demoPanel.Results==null&&Inventory(root)==before,"demo cannot read shelf");
        demoPanel.Win.Close();demo.Close();
    }
    static bool HasCover(DependencyObject parent){
        var image=parent as Image;
        if(image!=null&&image.Source!=null)return true;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(parent);++i)
            if(HasCover(VisualTreeHelper.GetChild(parent,i)))return true;
        return false;
    }
    static void Guide(string root){
        Directory.CreateDirectory(root);
        var store=new ChatWallpaper(root,DragonContext.StillPath);
        var o=store.Read(new DragonContext.Preferences());
        var paper=o.Copy();DragonStudio.ApplyPreset(paper,"radio","full");
        var keeper=store.Library.Save("深夜电台",paper);
        var spare=store.Library.Save("深夜电台 · 备份",paper);
        DragonStudio.ApplyPreset(paper,"soft","full");
        store.Library.Save("午后静读",paper);
        var plan=new ThemeAutomation();
        plan.Stars.Add("#"+keeper.Id);
        o.LocalPlan=plan.Pack();store.Save(o);
        store.CacheImage(DragonContext.PortraitPath);store.CacheImage(DragonContext.StillPath);
        string config=Path.Combine(root,"sample.toml");
        foreach(string mode in new[]{"light","dark"}){
            File.WriteAllText(config,"[desktop]\nappearanceTheme = '"+mode+"'\n");
            var studio=new DragonStudio(store,o,()=>"测试",(h,value)=>{},new ClientColors(config));
            var panel=new Panel(studio);panel.Start();Wait(()=>!panel.Running);
            Check(panel.Results.Items.Count==2&&!panel.Results.Items.Any(x=>x.Group=="问题"),"healthy results");
            Render(panel.Win,"guide-"+mode,826,454);
            var match=panel.Results.Items.Single(x=>x.Group=="重复");
            Check(match.Copy.Id==spare.Id&&match.Operation=="isolate"&&!match.Detail.Contains(root)&&!match.Detail.Contains(spare.Id),
                "documentation example is anonymous");
            if(mode=="dark"){
                panel.Preview(match);
                Render(panel.Win,"guide-preview",826,618);
                Wait(()=>HasCover((FrameworkElement)panel.Win.Content));
                Render(panel.Win,"guide-preview",826,618);
                panel.Confirm(match);
                Wait(()=>panel.Changed&&!panel.Running);
                var restore=panel.Results.Items.Single(x=>x.Operation=="restore");
                panel.Preview(restore);panel.Confirm(restore);
                Wait(()=>!panel.Running&&panel.Results!=null&&panel.Results.Items.Any(x=>x.Group=="重复"));
                Check(store.Library.List().Length==3&&store.Library.Isolated().Length==0,"panel isolation roundtrip");
            }
            panel.Win.Close();studio.DiscardHealthTest();
        }
        string first="#"+Guid.NewGuid().ToString("N"),second="#"+Guid.NewGuid().ToString("N");
        plan.DayKey=first;plan.NightKey=second;plan.Stars.Add(second);o.LocalPlan=plan.Pack();store.Save(o);
        var staged=new DragonStudio(store,o,()=>"测试",(h,value)=>{},new ClientColors(config));
        var health=new Panel(staged);health.Start();Wait(()=>!health.Running);
        var issue=health.Results.Items.Single(x=>x.Key==first);
        health.Preview(issue);health.Confirm(issue);Wait(()=>health.Changed&&!health.Running);
        staged.SaveHealthTest();
        var saved=ThemeAutomation.Unpack(store.Read(new DragonContext.Preferences()).LocalPlan);
        Check(!saved.References(first)&&saved.NightKey==second&&saved.Stars.Contains(second),"single repair survives save");
        health.Win.Close();staged.DiscardHealthTest();
    }
    static void Safety(string root){
        Directory.CreateDirectory(root);
        var store=new ChatWallpaper(root,DragonContext.StillPath);
        var o=store.Read(new DragonContext.Preferences());
        var look=o.Copy();DragonStudio.ApplyPreset(look,"soft","full");
        look.Image=null;
        var a=store.Library.Save("甲",look);
        store.Library.Save("乙",look);
        var scan=new ThemeHealth(store,o,o);
        var dup=scan.Scan(CancellationToken.None).Items.Single(x=>x.Group=="重复");
        var conflict=Path.Combine(a.Folder,dup.Twin.Id.ToUpperInvariant()+".另一份.dragon");
        File.Copy(Filename(dup.Twin),conflict);
        var report=new ThemeHealth(store,o,o).Scan(CancellationToken.None);
        Check(report.Items.Count(i=>i.Title.StartsWith("标识重复"))==2,"mixed-case ID collision");
        Reject(()=>scan.Confirm(dup),"new duplicate keeper ID after preview");
        File.Delete(conflict);
        string gate=Path.Combine(root,"chat-wallpaper.json.lock");
        using(var owned=new FileStream(gate,FileMode.CreateNew,FileAccess.Write,FileShare.None,1,FileOptions.DeleteOnClose))
            Reject(()=>scan.Confirm(dup),"settings commit in progress");
        string key="#"+dup.Copy.Id;
        var plan=new ThemeAutomation{DayKey=key};
        var draft=o.Copy();draft.LocalPlan=plan.Pack();
        string hidden=Path.Combine(a.Folder,dup.Copy.Id+".副本.DRAGON");
        File.Move(Filename(dup.Copy),hidden);
        report=new ThemeHealth(store,o,draft).Scan(CancellationToken.None);
        Check(report.Items.Any(i=>i.Group=="问题")&&!report.Items.Any(i=>i.Operation=="repair"),"unrecognized intact file mistaken for absence");
        File.Move(hidden,Filename(dup.Copy));
        string missing="#"+Guid.NewGuid().ToString("N");
        draft.LocalPlan=null;
        draft.LocalProfiles=DayNight.Write(null,missing,look,null).TrimEnd('}')+",\""+key+"+\":[0]}";
        report=new ThemeHealth(store,o,draft).Scan(CancellationToken.None);
        Check(!report.Items.Any(i=>i.Operation=="repair"||i.Operation=="isolate"),"repair lost malformed foreign profile");
        var visit=new ThemeHealth(store,o,o,null,new[]{missing});
        report=visit.Scan(CancellationToken.None);
        var absent=report.Items.Single(i=>i.Key==missing);
        Check(absent.Operation=="repair","missing session visit");
        var appeared=Path.Combine(a.Folder,missing.Substring(1)+".副本.DRAGON");
        File.Copy(Filename(a),appeared);
        Reject(()=>visit.Confirm(absent),"hidden file appeared after scan");
        File.Delete(appeared);
        string shelfLock=Path.Combine(a.Folder,".library.lock");
        bool guarded=false;
        visit.Confirm(absent,()=>guarded=File.Exists(gate)&&File.Exists(shelfLock));
        Check(guarded&&!File.Exists(gate)&&!File.Exists(shelfLock),"both gates held until draft updated and then released");
        var fresh=o.Copy();fresh.LocalPlan=plan.Pack();
        store.Save(fresh);
        report=new ThemeHealth(store,o,o).Scan(CancellationToken.None);
        Check(!report.Items.Any(i=>i.Copy!=null&&i.Copy.Id==dup.Copy.Id&&i.Operation=="isolate"),"shared store advanced ahead of editor");
    }
    static void Run(string root){
        Safety(Path.Combine(root,"safety"));
        var store=new ChatWallpaper(root,DragonContext.StillPath);
        var o=store.Read(new DragonContext.Preferences());
        var shelf=store.Library;
        var empty=new ThemeHealth(store,o,o).Scan(CancellationToken.None);
        Check(empty.Items.Count==0&&!Directory.Exists(Path.Combine(root,"themes")),"empty shelf unchanged "+
            String.Join(", ",empty.Items.Select(x=>x.Title)));
        var old=o.Copy();DragonStudio.ApplyPreset(old,"radio","full");store.Save(old);
        var retained=old.Image;
        var theme=o.Copy();DragonStudio.ApplyPreset(theme,"soft","full");
        var primary=shelf.Save("月光信笺",theme);
        var copy=shelf.Save("月光信笺 · 副本",theme);
        theme.Light=theme.Light==80?50:80;
        shelf.Save("月光信笺 · 阅读版",theme);
        var broken=shelf.Save("导入不完整的主题",theme);
        File.WriteAllText(Filename(broken),"{\"AppearanceVersion\":2,\"Image\":\"invalid\"}");
        string missing="#"+Guid.NewGuid().ToString("N");
        var plan=new ThemeAutomation{DayKey=missing,NightKey="#"+primary.Id};
        plan.Stars.Add(missing);plan.Recent.Add(missing);
        plan.Bind(root,missing);plan.Pinned=root;
        var history=theme.Copy();history.Image=Path.Combine(root,"已移走的插画.png");history.LibraryId=primary.Id;
        plan.Push(history,"晨间速写",DateTime.Now);
        o.LocalPlan=plan.Pack();
        o.LocalProfiles=DayNight.Write(DayNight.Write(null,missing,theme,null),"radio",theme,null);
        store.Save(o);
        var idle=store.CacheImage(DragonContext.PortraitPath);
        string before=Inventory(root);
        var scan=new ThemeHealth(store,o,o);
        var report=scan.Scan(CancellationToken.None);
        Check(Inventory(root)==before,"inventory unchanged by scan");
        Check(report.Builtins==DragonStudio.AutomaticKeys.Count&&report.Saved==4,"counts");
        Check(report.IdleCount==1&&report.IdleBytes==new FileInfo(idle).Length&&File.Exists(retained),"backup protected");
        Check(report.Items.Any(x=>x.Title.Contains("缺少素材")&&x.Detail.Contains("晨间速写")),"history missing media");
        Check(report.Items.Single(x=>x.Key==missing).Detail.Contains(root),"concrete workspace");
        var bad=report.Items.Single(x=>x.Copy!=null&&x.Copy.Id==broken.Id);
        Check(bad.Operation=="isolate","broken package detected");
        var dup=report.Items.Single(x=>x.Group=="重复");
        Check(dup.Copy.Id==copy.Id&&dup.Twin.Id==primary.Id&&dup.Operation=="isolate","only exact unbound duplicate");
        using(var cancel=new CancellationTokenSource()){
            bool stopped=false;
            try{new ThemeHealth(store,o,o).Scan(cancel.Token,(p,n)=>{if(p>=10)cancel.Cancel();});}
            catch(OperationCanceledException){stopped=true;}
            Check(stopped&&Inventory(root)==before,"cancellation");
        }
        using(var locked=new FileStream(Filename(copy),FileMode.Open,FileAccess.ReadWrite,FileShare.None)){
            var r=new ThemeHealth(store,o,o).Scan(CancellationToken.None);
            Check(r.Items.Single(x=>x.Copy!=null&&x.Copy.Id==copy.Id).Operation==null,"locked file cannot move");
        }
        Ui(store,o,root,missing,false);Ui(store,o,root,missing,true);
        var content=Hash(Filename(copy));
        string settings=Path.Combine(root,"chat-wallpaper.json");
        var config=File.ReadAllText(settings);
        File.WriteAllText(settings,config+" ");
        Reject(()=>scan.Confirm(dup),"changed settings block move");
        File.WriteAllText(settings,config);
        var backup=File.ReadAllText(settings+".bak");
        File.WriteAllText(settings+".bak",backup+" ");
        Reject(()=>scan.Confirm(dup),"changed backup blocks move");
        File.WriteAllText(settings+".bak",backup);
        var kept=File.ReadAllBytes(Filename(primary));
        var changed=kept.ToArray();changed[3]^=1;
        File.WriteAllBytes(Filename(primary),changed);File.SetLastWriteTimeUtc(Filename(primary),primary.SavedUtc);
        Reject(()=>scan.Confirm(dup),"same-length modified twin");
        File.WriteAllBytes(Filename(primary),kept);File.SetLastWriteTimeUtc(Filename(primary),primary.SavedUtc);
        scan.Confirm(dup);
        Check(!File.Exists(Filename(copy))&&shelf.Isolated().Single().Id==copy.Id&&shelf.List().Length==3,"only intended copy moved");
        var undo=new ThemeHealth(store,o,o);
        var restore=undo.Scan(CancellationToken.None).Items.Single(x=>x.Operation=="restore");
        var collision=shelf.Save(copy.Name,theme);
        Reject(()=>undo.Confirm(restore),"restore never overwrites");
        shelf.Rename(collision,"新建主题");
        undo.Confirm(restore);
        Check(Hash(Filename(copy))==content&&shelf.Isolated().Length==0,"restored original bytes and ID");
        scan.Confirm(bad);
        Check(shelf.Isolated().Single().Id==broken.Id&&File.Exists(idle),"broken file retained");
        Check(File.ReadAllText(settings)==config,"settings unaffected");
        Guide(Path.Combine(root,"guide"));
    }
    [STAThread]
    static int Main(){
        Directory.CreateDirectory(output);
        string root=Directory.CreateDirectory(Path.Combine(output,Guid.NewGuid().ToString("N").Substring(0,12))).FullName;
        try{Run(root);Console.WriteLine("ThemeHealthTests: "+checks+" checks passed.");return 0;}
        catch(Exception e){Console.Error.WriteLine(e);return 1;}
        finally{if(Path.GetDirectoryName(root)==output && Directory.Exists(root))Directory.Delete(root,true);}
    }
}
