using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Item=ThemeHealth.Item;

sealed partial class DragonStudio
{
    void LocateFinding(Item item){
        expanded=false;
        switch(item.Target){
            case "project":case "stars":case "recent":case "schedule": ShowPlan(item.Target);return;
            case "chat":Build(1);break;
            case "sidebar":Build(2);break;
            case "gallery":
                showLibrary=false;
                int i=Array.IndexOf(galleryKeys,item.Key);
                if(i>=0){collection=CollectionFor(i);seriesPage=(i-collection)/PerPage;}
                Build(0);break;
            case "shelf":
                ReadLibrary();showLibrary=true;
                libraryPage=item.Copy==null?0:Math.Max(0,Array.FindIndex(entries,e=>e.Id==item.Copy.Id))/PerPage;
                Build(0);break;
            default:Build(6);break;
        }
        if(inspector!=null)inspector.ScrollToTop();
        LibraryStatus("体检定位  ·  "+item.Title);
    }
    void RepairFinding(string key){
        var next=o.LocalProfiles;
        if(DayNight.Has(next,key))next=DayNight.Write(next,key,null,null);
        Plan.Retire(key);
        selectiveRepair=true;
        o.LocalProfiles=next;
        visits.Remove(key);
        if(projectSelection==key)projectSelection=null;
        PlanChanged();
    }
    internal sealed partial class HealthPanel
    {
        static readonly string[] filters={"全部","问题","重复","隔离","缓存"};
        static readonly string[] labels={"已检查主题","需关注","重复副本","隔离区","可回收"};
        static readonly string[] icons={"\uE9D9","\uE7BA","\uE8C8","\uE8B7","\uEDA2"};
        readonly Button[] tiles=new Button[5];
        readonly TextBlock[] counts=new TextBlock[5];
        readonly StackPanel rows=new StackPanel();
        readonly ScrollViewer scroll=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        readonly ProgressBar bar=new ProgressBar{Height=4,Minimum=0,Maximum=100,Margin=new Thickness(0,6,0,12)};
        Button scanButton;
        TextBlock status,notice;
        CancellationTokenSource cancel;
        ThemeHealth scan;
        internal ThemeHealth.Report Results {get;private set;}
        internal bool Running {get;private set;}
        bool closed,committing;
        int filter,page;
        Item opened;
        const int PageSize=8;

        partial void Compose(){
            var root=new DockPanel{Margin=new Thickness(22,16,22,14)};
            var head=new DockPanel();
            scanButton=host.Btn("开始体检",Toggle,true);
            scanButton.VerticalAlignment=VerticalAlignment.Center;
            scanButton.Margin=new Thickness(8,2,0,2);
            Add(head,scanButton,Dock.Right);
            var mark=Symbol("\uE9D9",23);mark.Foreground=host.link;mark.HorizontalAlignment=HorizontalAlignment.Center;
            Add(head,new Border{Child=mark,Background=host.tint,Width=46,Height=46,CornerRadius=new CornerRadius(14),
                VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,14,0)},Dock.Left);
            var titles=new StackPanel();
            titles.Children.Add(host.Text("主题体检",21));
            status=host.Text("只在本机检查，不会自动修改任何文件。",12,true);
            status.Margin=new Thickness(0,0,0,4);
            status.TextWrapping=TextWrapping.NoWrap;status.TextTrimming=TextTrimming.CharacterEllipsis;
            titles.Children.Add(status);head.Children.Add(titles);
            Add(root,head,Dock.Top);
            bar.Foreground=host.link;bar.Background=host.tint;bar.BorderThickness=new Thickness(0);
            AutomationProperties.SetName(bar,"主题体检进度");Add(root,bar,Dock.Top);
            var strip=new UniformGrid{Rows=1,Columns=5,Margin=new Thickness(-3,0,-3,12)};
            for(int i=0;i<tiles.Length;i++){
                int n=i;
                var b=host.Btn("",()=>Filter(n));tiles[i]=b;
                b.Margin=new Thickness(3,0,3,0);b.Padding=new Thickness(3,9,3,9);
                b.BorderThickness=new Thickness(1);
                var box=new StackPanel();
                var cap=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center};
                var glyph=Symbol(icons[i],13);glyph.Margin=new Thickness(0,0,4,0);
                cap.Children.Add(glyph);cap.Children.Add(new TextBlock{Text=labels[i],FontSize=12});
                box.Children.Add(cap);
                counts[i]=new TextBlock{Text="—",FontSize=19,FontWeight=FontWeights.SemiBold,HorizontalAlignment=HorizontalAlignment.Center,
                    Margin=new Thickness(0,3,0,0)};
                box.Children.Add(new Viewbox{StretchDirection=StretchDirection.DownOnly,Height=30,Child=counts[i]});
                b.Content=box;
                b.ToolTip=i==0?"查看全部结果，含内置和我的主题":i==4?"仅含闲置缓存，隔离不会释放磁盘空间":"只看"+labels[i];
                strip.Children.Add(b);
            }
            Add(root,strip,Dock.Top);
            var bottom=new DockPanel{Margin=new Thickness(0,9,0,0)};
            var done=host.Btn("关闭",()=>Win.Close());
            done.Margin=new Thickness(12,0,0,0);
            Add(bottom,done,Dock.Right);
            notice=host.Text("仅检查本地文件和视频封面。隔离保留原文件，不释放磁盘空间。",12,true);
            notice.VerticalAlignment=VerticalAlignment.Center;bottom.Children.Add(notice);
            Add(root,bottom,Dock.Bottom);
            scroll.Content=rows;root.Children.Add(scroll);Win.Content=root;
            Win.Loaded+=delegate{if(!Running && Results==null)Start();};
            Win.Closing+=(s,e)=>{if(committing)e.Cancel=true;};
            Win.Closed+=delegate{closed=true;if(cancel!=null){cancel.Cancel();cancel.Dispose();cancel=null;}};
            Win.PreviewKeyDown+=(s,e)=>{
                if(e.Key!=Key.Escape||committing)return;
                e.Handled=true;
                if(Running)Toggle();else if(opened!=null)ShowRows();else Win.Close();
            };
            RefreshTiles();
            if(host.showcase){
                scanButton.IsEnabled=false;
                status.Text="体验模式  ·  已暂停本机访问";
                Empty("\uE72E","本机主题已受保护","请从正式版外观中心打开体检。体验模式不会读取主题库、个人壁纸和历史记录。");
            }
        }
        void RefreshTiles(){
            for(int i=0;i<tiles.Length;i++){
                var b=tiles[i];
                b.IsEnabled=Results!=null&&!committing;
                bool selected=filter==i&&b.IsEnabled;
                b.Background=selected?(Contrast?host.accent:host.tint):host.soft;
                b.Foreground=selected?(Contrast?SystemColors.HighlightTextBrush:host.link):host.ink;
                b.BorderBrush=selected?host.link:host.edge;
                counts[i].Text=Results==null?"—":(i==0?(Results.Builtins+Results.Saved).ToString():
                    i==4?ThemeHealth.Size(Results.IdleBytes):Results.Items.Count(x=>x.Group==filters[i]).ToString());
                AutomationProperties.SetName(b,labels[i]+" "+counts[i].Text+(selected?" 已选中":""));
            }
        }
        void Empty(string icon,string title,string explanation){
            rows.Children.Clear();
            var line=new StackPanel{Margin=new Thickness(18,30,18,24)};
            var glyph=Symbol(icon,31);glyph.HorizontalAlignment=HorizontalAlignment.Center;glyph.Foreground=host.link;
            line.Children.Add(glyph);
            var heading=host.Text(title,18);heading.TextAlignment=TextAlignment.Center;heading.Margin=new Thickness(0,13,0,3);
            line.Children.Add(heading);
            var sub=host.Text(explanation,13,true);sub.TextAlignment=TextAlignment.Center;line.Children.Add(sub);
            rows.Children.Add(host.Card(line,new Thickness(12)));
        }
        void Tell(string message,bool error=false){
            notice.Text=message;notice.Foreground=error?host.NoticeBrush:host.muted;
        }
        void Toggle(){
            if(!Running){Start();return;}
            if(cancel==null||cancel.IsCancellationRequested)return;
            cancel.Cancel();scanButton.IsEnabled=false;status.Text="正在安全停止检查…";
        }
        // Tray launches do not always provide a SynchronizationContext.
        void Dispatch(Action action){
            if(!Win.Dispatcher.HasShutdownStarted)Win.Dispatcher.BeginInvoke(new Action(()=>{if(!closed)action();}));
        }
        internal void Start(){
            if(Running||committing||closed||host.showcase)return;
            var draft=host.o.Copy();
            if(!host.Plan.Broken)draft.LocalPlan=host.Plan.Pack();
            else draft.LocalPlan=host.initial.LocalPlan;
            scan=new ThemeHealth(host.store,host.initial,draft,host.activeLibraryId,host.visits);
            opened=null;Results=null;Running=true;page=0;bar.Value=0;
            scanButton.Content="停止检查";scanButton.IsEnabled=true;
            status.Text="正在准备只读检查";
            RefreshTiles();Empty("\uE721","正在检查主题和素材","可随时停止或关闭窗口。已保存的设置不会改变。");
            var source=cancel=new CancellationTokenSource();
            var token=source.Token;
            int last=-1;
            Task.Run(()=>scan.Scan(token,(p,label)=>{
                if(p==last)return;last=p;
                Dispatch(()=>{if(cancel==source&&!token.IsCancellationRequested){bar.Value=p;status.Text=label;}});
            }),token).ContinueWith(t=>{
                var error=t.Exception;
                Dispatch(()=>{
                    bool stopped=t.IsCanceled||source.IsCancellationRequested;
                    source.Dispose();cancel=null;Running=false;
                    scanButton.Content="重新体检";scanButton.IsEnabled=true;
                    if(stopped||error!=null){
                        status.Text=stopped?"检查已停止":"本次检查未完成";bar.Value=0;
                        Empty("\uE946",status.Text,stopped?"未采用不完整的结果，随时可以重新体检。":"请核对文件访问权限和配置后重新体检。");
                        return;
                    }
                    Results=t.Result;
                    bar.Value=100;
                    status.Text="已完成   ·   内置 "+Results.Builtins+" 套   /   我的主题 "+Results.Saved+" 套   ·   本机只读检查";
                    ShowRows();
                });
            },TaskScheduler.Default);
        }
        internal void Filter(int n){if(Results==null||committing)return;filter=n;page=0;ShowRows();}
        void ShowRows(){
            opened=null;rows.Children.Clear();scroll.ScrollToTop();RefreshTiles();
            var items=Results.Items.Where(x=>filter==0||x.Group==filters[filter])
                .OrderBy(x=>Array.IndexOf(filters,x.Group)).ToArray();
            if(items.Length==0){
                Empty("\uE73E",filter==0?"未发现异常":"此分类暂无项目",
                    filter==0?"主题包、本机素材和关联均已检查。":"选中「已检查主题」可以返回全部结果。");
                return;
            }
            int total=(items.Length+PageSize-1)/PageSize;
            page=Math.Max(0,Math.Min(page,total-1));
            foreach(var item in items.Skip(page*PageSize).Take(PageSize)){
                var line=new DockPanel();
                string action=item.Operation=="repair"?"预览修复":item.Operation=="isolate"?"预览隔离":item.Operation=="restore"?"预览恢复":"查看详情";
                var more=host.CommandButton("\uE76C",action,()=>Preview(item));
                more.VerticalAlignment=VerticalAlignment.Center;
                more.Margin=new Thickness(12,0,0,0);more.Padding=new Thickness(10,8,10,8);
                AutomationProperties.SetName(more,action+"  "+item.Title);
                Add(line,more,Dock.Right);
                var glyph=Symbol(icons[Array.IndexOf(filters,item.Group)],18);
                glyph.HorizontalAlignment=HorizontalAlignment.Center;glyph.Foreground=item.Group=="问题"?host.NoticeBrush:host.link;
                Add(line,new Border{Background=host.soft,CornerRadius=new CornerRadius(11),Width=38,Height=38,Child=glyph,
                    VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,12,0)},Dock.Left);
                var blurb=new StackPanel();
                var heading=host.Text(item.Title,14);heading.FontWeight=FontWeights.SemiBold;
                heading.Margin=new Thickness(0,2,0,0);
                blurb.Children.Add(heading);blurb.Children.Add(host.Text(item.Note,12,true));line.Children.Add(blurb);
                var card=host.Card(line,new Thickness(15,10,14,9));card.Margin=new Thickness(0,0,4,8);rows.Children.Add(card);
            }
            if(total<=1)return;
            var nav=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center};
            var back=host.Btn("上一页",()=>{page--;ShowRows();});back.IsEnabled=page>0;nav.Children.Add(back);
            var number=host.Text((page+1)+" / "+total);number.Margin=new Thickness(12,0,18,0);number.VerticalAlignment=VerticalAlignment.Center;
            nav.Children.Add(number);
            var next=host.Btn("下一页",()=>{page++;ShowRows();});next.IsEnabled=page+1<total;nav.Children.Add(next);
            rows.Children.Add(nav);
        }

        void Cover(DockPanel parent,Item item){
            if(item.Copy==null||item.Group=="隔离")return;
            var image=new Image{Width=130,MaxHeight=77,Stretch=Stretch.Uniform,
                Margin=new Thickness(12,0,0,0),Visibility=Visibility.Collapsed};
            Add(parent,image,Dock.Right);
            Task.Run(()=>{
                try{
                    using(var stream=host.store.Library.OpenCover(item.Copy))
                        if(stream!=null)return DecodeThumb(stream,0);
                }catch(Exception){}
                return null;
            }).ContinueWith(t=>{
                if(t.Result!=null)Dispatch(()=>{
                    if(opened!=item)return;
                    image.Source=t.Result;image.Visibility=Visibility.Visible;
                });
            },TaskScheduler.Default);
        }
        internal void Preview(Item item){
            if(committing||Running||Results==null||!Results.Items.Contains(item))return;
            opened=item;rows.Children.Clear();scroll.ScrollToTop();
            var pane=new StackPanel();
            var back=host.CommandButton("\uE72B","返回结果",ShowRows);
            back.HorizontalAlignment=HorizontalAlignment.Left;pane.Children.Add(back);
            var head=new DockPanel();
            Cover(head,item);
            var intro=new StackPanel();
            intro.Children.Add(host.Text(item.Title,18));intro.Children.Add(host.Text(item.Note,13,true));
            head.Children.Add(intro);pane.Children.Add(head);
            var content=new StackPanel();
            content.Children.Add(host.Text(item.Detail));
            if(item.Operation=="isolate"){
                var hint=host.Text("仅移动这一份库内副本。可在「隔离区」恢复，原素材不会改变。",13);hint.Foreground=host.link;
                content.Children.Add(hint);
            }
            pane.Children.Add(new Border{Child=content,Background=host.soft,CornerRadius=new CornerRadius(10),Padding=new Thickness(13,8,13,8),
                Margin=new Thickness(0,9,0,8)});
            var controls=new WrapPanel();
            if(item.Operation!=null){
                string apply=item.Operation=="repair"?"修复到草稿":item.Operation=="isolate"?"确认隔离":"确认恢复";
                controls.Children.Add(host.Btn(apply,()=>Confirm(item),true));
            }
            if(item.Target!=null){
                string label=item.Target=="maintenance"?"定位到诊断与维护":item.Target=="shelf"?"定位到我的主题":
                    item.Target=="gallery"?"定位到内置主题":item.Target=="chat"?"定位到聊天壁纸":
                    item.Target=="sidebar"?"定位到侧栏":"定位到主题管家";
                controls.Children.Add(host.CommandButton("\uE8A7",label,()=>{Jump=()=>host.LocateFinding(item);Win.Close();}));
            }
            pane.Children.Add(controls);
            rows.Children.Add(host.Card(pane,new Thickness(18,10,18,13)));
            if(Win.IsVisible)back.Focus();
        }
        internal void Confirm(Item item){
            if(opened!=item||committing||Running||closed||host.showcase||item.Operation==null)return;
            try{scan.CheckDraft(host.o,host.Plan.Pack(),host.activeLibraryId,host.visits);}
            catch(Exception ex){Tell(ex.Message,true);return;}
            committing=true;rows.IsEnabled=false;scanButton.IsEnabled=false;RefreshTiles();
            Tell("正在重新核对关联与文件状态…");
            // Apply the one reviewed change before the worker releases the
            // shelf and settings gates. Never post a stale repair for later.
            Task.Run(()=>scan.Confirm(item,()=>Win.Dispatcher.Invoke(new Action(()=>{
                if(closed||opened!=item)throw new InvalidOperationException("体检窗口已变化，请重试。");
                scan.CheckDraft(host.o,host.Plan.Pack(),host.activeLibraryId,host.visits);
                host.RepairFinding(item.Key);
            })))).ContinueWith(t=>{
                var error=t.Exception;
                Dispatch(()=>{
                    committing=false;rows.IsEnabled=true;scanButton.IsEnabled=true;RefreshTiles();
                    if(error!=null){Tell(error.GetBaseException().Message,true);return;}
                    try{
                        if(item.Operation=="repair"){
                            Tell("已暂存关联修复，在主窗口保存后生效。");
                        }else Tell(item.Operation=="restore"?"已将副本恢复至我的主题。":"已移至隔离区，可随时恢复。");
                        Changed=true;filter=item.Operation=="isolate"?3:0;
                        Start();
                    }catch(Exception e){Tell(e.Message,true);}
                });
            },TaskScheduler.Default);
        }
    }
}
