using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Opt=ChatWallpaper.Options;
using Entry=ThemeLibrary.Entry;

sealed partial class DragonStudio
{
    ThemeAutomation plan;
    string planStart, planView="schedule", projectSelection;
    bool AutomationDirty;
    readonly Random shuffle=new Random();
    readonly List<string> visits=new List<string>();

    ThemeAutomation Plan {
        get {
            if(plan==null){
                plan=ThemeAutomation.Unpack(initial.LocalPlan);
                planStart=plan.Broken?null:plan.Pack();
            }
            return plan;
        }
    }
    void ResetAutomation(){
        visits.Clear();
        plan=null;planStart=null;AutomationDirty=false;projectSelection=null;
    }
    void PlanChanged(){
        comparing=false;
        AutomationDirty=!Plan.Broken && Plan.Pack()!=planStart;
    }
    void SaveAutomation(){
        // The draft can also originate from an import, a history entry or a
        // backup. Always attach the current local plan just before committing.
        if(Plan.Broken){o.LocalPlan=initial.LocalPlan;store.Save(o);return;}
        var next=ThemeAutomation.Unpack(Plan.Pack());
        if(ThemeChanged||ChangedReference){
            string previous=initial.LibraryId!=null?ThemeLabel("#"+initial.LibraryId):null;
            if(previous==null){
                int art=CoverIndexFor(initial);
                previous=initial.NativeLaunch?"原生外观":art>=0?galleryNames[art]:"自定义外观";
            }
            next.Push(initial,previous,DateTime.Now);
        }
        foreach(var key in visits.AsEnumerable().Reverse())ThemeAutomation.Visit(next.Recent,key);
        if(ThemeChanged||ChangedReference)ThemeAutomation.Visit(next.Recent,ChoiceKey());
        if(libraryError==null){
            next.Recent.RemoveAll(k=>ThemeAutomation.UserKey(k)&&SavedItem(k)==null);
            next.Stars.RemoveAll(k=>ThemeAutomation.UserKey(k)&&SavedItem(k)==null);
        }
        o.LocalPlan=next.Pack();
        store.Save(o);
    }
    static int CoverIndexFor(Opt look){
        if(!look.Enabled||look.NativeLaunch||look.Strength<=0)return -1;
        if(look.Image==null)return Array.IndexOf(galleryKeys,"eye");
        for(int i=0;i<galleryKeys.Length;i++)
            if(ThemeFile.SameAsset(look.Image,GalleryAsset(thumbnailIndex[i])))return i;
        return -1;
    }
    string ChoiceKey(){
        if(CurrentLibraryId!=null)return "#"+CurrentLibraryId;
        string key=SelectedTheme();
        return BuiltIn(key)?key:null;
    }
    Entry SavedItem(string key){
        if(!ThemeAutomation.UserKey(key))return null;
        string id=key.Substring(1);
        return Array.Find(entries,e=>e.Id==id);
    }
    string ThemeLabel(string key){
        int i=Array.IndexOf(galleryKeys,key);
        if(i>=0)return galleryNames[i];
        var saved=SavedItem(key);
        return saved==null?null:saved.Name;
    }
    string HomeKey {
        get {
            if(CurrentLibraryId!=null)return "#"+CurrentLibraryId;
            return BuiltIn(selectedTheme)?selectedTheme:null;
        }
    }
    bool CanFavorite {get{return !Plan.Broken && HomeKey!=null;}}
    bool IsFavorite {get{return Plan.Stars.Contains(HomeKey);}}
    void RememberVisit(){ThemeAutomation.Visit(visits,HomeKey);}
    void ChangeStar(string key){
        if(!ThemeAutomation.Valid(key)||Plan.Broken)return;
        if(!Plan.Stars.Remove(key)){
            if(Plan.Stars.Count>=ThemeAutomation.MaxStars)throw new IOException("收藏已满，请先移除一套。");
            Plan.Stars.Insert(0,key);
        }
        PlanChanged();
    }
    void ToggleFavorite(){
        if(!CanFavorite||libraryBusy)return;
        ChangeStar(HomeKey);
        if(page==0&&!expanded)RefreshGallery();
        Refresh();
        LibraryStatus((IsFavorite?"已加入收藏":"已取消收藏")+(showcase?" · 仅本次体验有效":AutomationDirty?" · 保存后记住选择":""));
    }
    void OpenFavorites(){ShowPlan("stars");}
    void OpenRecents(){ShowPlan("recent");}
    void ShowPlan(string section){
        planView=section;expanded=false;comparing=false;
        Build(9);
        if(inspector!=null)inspector.ScrollToTop();
    }
    void RandomTheme(){
        if(libraryBusy)return;
        string current=ChoiceKey();
        var pool=(Plan.OnlyFavorites?Plan.Stars.AsEnumerable():galleryKeys.AsEnumerable())
            .Where(k=>k!=current && ThemeLabel(k)!=null).ToArray();
        if(pool.Length==0){
            LibraryStatus(Plan.OnlyFavorites?"仅从收藏中随机，请再收藏一套主题。":"没有其他可用的主题。");return;
        }
        ShowTheme(pool[shuffle.Next(pool.Length)]);
    }
    // Clock and project auditions leave both the editor's manual preset and
    // the live tray untouched. The ordinary scene and viewport controls still
    // work, so users can check the proposed theme in a narrow window too.
    void Audition(string key){
        if(libraryBusy)return;
        comparing=false;Refresh();
        if(key==null)return;
        var basis=o.Copy();basis.NativeLaunch=false;
        Action<Opt> show=value=>{
            preview.StopMovie();preview.Value=value;preview.InvalidateVisual();
            UpdateSceneCaption();
            if(previewCaption!=null)previewCaption.Text="试览 · "+ThemeLabel(key);
            LibraryStatus("正在试览「"+ThemeLabel(key)+"」，手动外观保持不变。");
        };
        if(ThemeAutomation.UserKey(key)){
            if(!showcase)RunLibrary("正在准备预览…",()=>ThemeAutomation.Overlay(basis,key,store.Library),show);
        }else show(ThemeAutomation.Overlay(basis,key,null));
    }
    void ShowTheme(string key){
        int index=Array.IndexOf(galleryKeys,key);
        if(index<0){
            var saved=SavedItem(key);
            if(saved==null){LibraryStatus("找不到这套主题，请检查我的主题。",true);return;}
            LoadTheme(saved);return;
        }
        var next=o.Copy();
        DragonStudio.ApplyPreset(next,key,initial.IntroMode);
        if(!String.IsNullOrEmpty(next.Image))ThemeFile.Validate(next.Image);
        if(ThemeFile.SameAsset(initial.Image??DragonContext.StillPath,next.Image??DragonContext.StillPath))next.Image=initial.Image;
        next.LibraryId=null;
        o=next;RememberSelection(o);
        showLibrary=false;comparing=false;expanded=false;
        collection=CollectionFor(index);seriesPage=(index-collection)/PerPage;
        Build(0);
    }

    void AutomationSettings(){
        ReadLibrary();
        if(Plan.Broken){
            Heading("需要修复本地计划");
            Note("主题计划无法读取，当前外观仍可使用。重置后保存，会清空本地计划、收藏和历史。");
            Row(Btn("重置主题管家",()=>{plan=new ThemeAutomation();PlanChanged();Build(9);}));
            return;
        }
        var tabs=new UniformGrid{Columns=4,Margin=new Thickness(0,3,2,4)};
        foreach(string id in new[]{"schedule","project","stars","recent"}){
            string name=id=="schedule"?"轮换":id=="project"?"工作区":id=="stars"?"收藏":"最近";
            var b=Btn(name,()=>ShowPlan(id));
            b.Padding=new Thickness(1,8,1,8);b.Margin=new Thickness(0,0,3,0);
            b.ToolTip=id=="recent"?"最近预览与保存历史":name;
            if(id==planView){
                b.FontWeight=FontWeights.SemiBold;b.Background=Contrast?accent:tint;
                b.Foreground=Contrast?SystemColors.HighlightTextBrush:link;
                b.BorderBrush=b.Foreground;b.BorderThickness=new Thickness(1);
                AutomationProperties.SetHelpText(b,"已选择");
            }
            tabs.Children.Add(b);
        }
        settings.Children.Add(tabs);
        if(libraryError!=null)Note(libraryError);
        if(planView=="stars"||planView=="recent"){PlanShelf();return;}
        if(planView=="project"){PlanProjects();return;}
        if(o.NativeLaunch)Note("使用官方入口时暂停所有计划，切回龙娘启动后恢复。");
        Pick("自动切换","手动|每天一套|每次启动|日夜交替","off|daily|launch|clock",Plan.Mode,v=>{Plan.Mode=v;PlanChanged();});
        if(Plan.Mode=="clock"){
            TimeRibbon();
            TimeBand(true);TimeBand(false);
            var a=Btn("试览日间",()=>Audition(Plan.DayKey));
            var b=Btn("试览夜间",()=>Audition(Plan.NightKey));
            var c=Btn("复原预览",()=>Audition(null));
            foreach(var button in new[]{a,b,c})button.Padding=new Thickness(7,7,7,7);
            Row(a,b,c);
            Note("按本机整点切换，支持跨午夜。主题切换会保留 Codex 的深浅模式。");
        }else{
            string note=Plan.Mode=="launch"?"龙娘托盘启动时选取一套，重新启动客户端时按顺序轮换。唤醒已打开的窗口会保留当前主题。":
                Plan.Mode=="daily"?"每天零点自动轮换。当天再次启动时保留同一套主题。":
                "固定使用手动保存的外观。开启计划后，关闭计划即可回到这套外观。";
            PlanNotice(Plan.Mode=="off"?"\uE73A":"\uE777",Plan.Mode=="off"?"手动常驻":Plan.Mode=="daily"?"每日更新":"启动轮换",note);
        }
        if(Plan.Mode!="clock"){
            Flag("随机与轮换仅从收藏中选择",Plan.OnlyFavorites,v=>{Plan.OnlyFavorites=v;PlanChanged();},true);
            if(Plan.OnlyFavorites&&Plan.Stars.Count==0)Note("还没有收藏。计划会保留手动外观，直到你收藏第一套主题。");
            if(Plan.Mode=="daily"){
                string today=ThemeLabel(Plan.Resolve(DateTime.Now,0,null));
                if(today!=null)Note((Plan.Pinned==null?"今日主题  ·  ":"固定项目  ·  ")+today);
            }
            Row(CommandButton("\uE734","我的收藏  "+Plan.Stars.Count,OpenFavorites),CommandButton("\uE8B1","随机预览",RandomTheme));
        }
        if(Plan.Pinned!=null)Note("已有固定工作区，优先使用它的主题。");
        if(showcase)Note("体验模式仅供预览，不会写入设置或启动定时切换。");
        else Note("保存后由托盘执行。可在「最近」恢复旧外观。");
    }
    void PlanNotice(string icon,string title,string message){
        var content=new StackPanel();
        var line=new DockPanel();
        var symbol=Symbol(icon,16);
        symbol.Foreground=link;symbol.Margin=new Thickness(0,0,8,0);
        Add(line,symbol,Dock.Left);
        var label=Text(title,14);label.FontWeight=FontWeights.SemiBold;label.Foreground=link;
        line.Children.Add(label);content.Children.Add(line);
        content.Children.Add(Text(message,12,true));
        var card=Card(content,new Thickness(12,6,12,5));card.Background=Contrast?surface:soft;
        card.Margin=new Thickness(0,4,4,8);
        settings.Children.Add(card);
    }
    void TimeRibbon(){
        var strip=new UniformGrid{Columns=24,Height=22,Margin=new Thickness(1,6,5,6)};
        int current=DateTime.Now.Hour;
        for(int i=0;i<24;++i){
            bool day=Plan.InDay(i);
            var tile=new Border{
                Background=Contrast?(day?SystemColors.HighlightBrush:SystemColors.ControlDarkBrush):
                    B(day?(o.DarkStudio?"#E8BD8D":"#E9B172"):(o.DarkStudio?"#7569BB":"#7777C5")),
                CornerRadius=new CornerRadius(3),Margin=new Thickness(1,current==i?0:4,1,current==i?0:4),
                ToolTip=i.ToString("00")+":00  ·  "+(day?"日间":"夜间")
            };
            if(current==i){tile.BorderBrush=ink;tile.BorderThickness=new Thickness(1);}
            strip.Children.Add(tile);
        }
        AutomationProperties.SetName(strip,"全天主题时间轴");
        settings.Children.Add(strip);
    }
    void TimeBand(bool day){
        int at=day?Plan.DayAt:Plan.NightAt;
        string slot=day?"日间":"夜间";
        var heading=new DockPanel{Margin=new Thickness(0,5,3,1)};
        var clock=PlanCombo(slot+"开始时间");
        clock.Width=111;
        for(int hour=0;hour<24;hour++){
            var item=PlanItem(hour.ToString("00")+":00");
            item.IsEnabled=hour!=(day?Plan.NightAt:Plan.DayAt);
            clock.Items.Add(item);
        }
        clock.SelectedIndex=at;
        clock.SelectionChanged+=delegate{
            int chosen=clock.SelectedIndex;
            if(chosen<0 || chosen==(day?Plan.NightAt:Plan.DayAt))return;
            if(day)Plan.DayAt=chosen;else Plan.NightAt=chosen;
            PlanChanged();Build(9);
        };
        Add(heading,clock,Dock.Right);
        var glyph=Symbol(day?"\uE706":"\uE708",16);glyph.Foreground=link;glyph.Margin=new Thickness(0,0,8,0);
        Add(heading,glyph,Dock.Left);
        var label=Text(slot+"开始");label.VerticalAlignment=VerticalAlignment.Center;
        heading.Children.Add(label);
        settings.Children.Add(heading);
        PlanChoices(slot+"主题",day?Plan.DayKey:Plan.NightKey,key=>{
            if(day)Plan.DayKey=key;else Plan.NightKey=key;
            PlanChanged();Refresh();
        });
    }
    ComboBox PlanCombo(string caption){
        var box=new ComboBox{Height=35,MaxDropDownHeight=275,MinWidth=90,Foreground=ink,Background=soft,
            BorderBrush=edge,VerticalContentAlignment=VerticalAlignment.Center,ToolTip=caption};
        AutomationProperties.SetName(box,caption);
        if(galleryComboTemplate!=null&&!Contrast)box.Template=galleryComboTemplate;
        Resources["GalleryPaper"]=surface;Resources["GalleryEdge"]=edge;
        Resources["GalleryLink"]=link;Resources["GalleryTint"]=tint;
        return box;
    }
    ComboBoxItem PlanItem(string label){
        var item=new ComboBoxItem{Content=label,Foreground=ink,Background=surface,ToolTip=label,Tag=""};
        if(galleryOptionTemplate!=null&&!Contrast)item.Template=galleryOptionTemplate;
        return item;
    }
    void PlanChoices(string caption,string value,Action<string> set){
        var keys=galleryKeys.Concat(entries.Select(x=>"#"+x.Id)).ToList();
        var choices=PlanCombo(caption);
        choices.Margin=new Thickness(0,4,4,8);
        foreach(var key in keys)choices.Items.Add(PlanItem((ThemeAutomation.UserKey(key)?"我的 · ":"")+ThemeLabel(key)));
        if(!keys.Contains(value)){
            keys.Add(value);
            var missing=PlanItem("已移除，请重新选择");missing.IsEnabled=false;choices.Items.Add(missing);
        }
        choices.SelectedIndex=keys.IndexOf(value);
        choices.SelectionChanged+=delegate{
            int i=choices.SelectedIndex;
            if(i>=0&&i<keys.Count&&ThemeLabel(keys[i])!=null)set(keys[i]);
        };
        settings.Children.Add(choices);
    }
    void PlanProjects(){
        Heading("项目专属主题");
        Note("按完整文件夹路径匹配。识别到项目时，页面会优先使用项目主题，其他窗口保留各自外观。");
        if(o.NativeLaunch||!o.NeedsSession)Note("自动识别需要开启聊天壁纸并从龙娘版启动。");
        if(projectSelection==null||ThemeLabel(projectSelection)==null)projectSelection=ChoiceKey()??"coast";
        PlanChoices("要绑定的主题",projectSelection,key=>projectSelection=key);
        if(!showcase)Row(CommandButton("\uE838","选择项目文件夹",PickProject,true),Btn("试览",()=>Audition(projectSelection)));
        else Note("体验模式不访问真实项目，请在外观中心选择文件夹。");
        Heading("绑定的项目  ·  "+Plan.Projects.Count);
        if(Plan.Projects.Count==0){
            PlanNotice("\uE838","跟随工作区","客户端未提供路径时沿用常规主题。可手动固定一个项目，让所有窗口暂用它的主题。");
            return;
        }
        foreach(var project in Plan.Projects){
            var group=new StackPanel();
            var title=Text(Path.GetFileName(project.Root).Length>0?Path.GetFileName(project.Root):project.Root,14);
            title.FontWeight=FontWeights.SemiBold;title.ToolTip=project.Root;
            group.Children.Add(title);
            var path=Text(project.Root,11,true);path.TextWrapping=TextWrapping.NoWrap;path.TextTrimming=TextTrimming.CharacterEllipsis;
            path.ToolTip=project.Root;group.Children.Add(path);
            string name=ThemeLabel(project.Key);
            var key=Text(name??"原主题已移除，请重新绑定。",13);key.Foreground=link;group.Children.Add(key);
            var actions=new WrapPanel();
            bool pin=ThemeAutomation.SameRoot(Plan.Pinned,project.Root);
            var fixedButton=Btn(pin?"解除固定":"固定",()=>{
                Plan.Pinned=pin?null:project.Root;PlanChanged();Build(9);
            },pin);
            fixedButton.IsEnabled=name!=null||pin;
            fixedButton.ToolTip="固定后所有窗口使用这套主题";
            actions.Children.Add(fixedButton);
            actions.Children.Add(Btn("换绑",()=>{Plan.Bind(project.Root,projectSelection);PlanChanged();Build(9);}));
            actions.Children.Add(Btn("移除",()=>{
                if(pin)Plan.Pinned=null;
                Plan.Projects.Remove(project);PlanChanged();Build(9);
            }));
            foreach(Button b in actions.Children)b.Padding=new Thickness(9,7,9,7);
            group.Children.Add(actions);
            var card=Card(group,new Thickness(11,6,8,5));card.Margin=new Thickness(0,0,4,6);
            if(pin)card.BorderBrush=link;
            settings.Children.Add(card);
        }
        Note("「换绑」使用上方选中的主题。无项目信号时可固定一个项目，所有窗口都会切换，解除后恢复自动识别。");
    }
    void PickProject(){
        if(showcase)return;
        using(var dialog=new System.Windows.Forms.FolderBrowserDialog{Description="选择需要专属主题的本机项目文件夹",ShowNewFolderButton=false}){
            if(dialog.ShowDialog()!=System.Windows.Forms.DialogResult.OK)return;
            Plan.Bind(dialog.SelectedPath,projectSelection);PlanChanged();Build(9);
        }
    }
    void PlanShelf(){
        bool favorite=planView=="stars";
        var keys=favorite?Plan.Stars:visits.Concat(Plan.Recent).Distinct().Where(k=>ThemeLabel(k)!=null).Take(ThemeAutomation.MaxRecent).ToList();
        string current=ChoiceKey();
        Heading((favorite?"我的收藏":"最近预览")+"  ·  "+keys.Count);
        if(favorite){
            var add=CommandButton(Plan.Stars.Contains(current)?"\uE735":"\uE734",Plan.Stars.Contains(current)?"取消当前收藏":"收藏当前主题",()=>{
                ChangeStar(current);Build(9);
            });
            add.IsEnabled=current!=null;
            Row(add,CommandButton("\uE8B1","随机预览",RandomTheme));
            if(current==null)Note("先把自定义外观存入「我的主题」，即可收藏。");
            if(keys.Count==0)Note("点主题首页的星标加入收藏，保存后也可仅轮换这些主题。");
        }else if(keys.Count==0)Note("在首页挑选喜欢的主题，它们会出现在这里。");
        Button jump=null;
        if(!favorite&&keys.Count>4&&Plan.History.Count>0){
            jump=CommandButton("\uE81C","跳到保存历史",()=>{});
            Row(jump);
        }
        var grid=new UniformGrid{Columns=2};
        foreach(string key in keys){
            string title=ThemeLabel(key);
            var area=new Grid{Margin=new Thickness(0,2,5,6)};
            var b=Btn("",()=>ShowTheme(key));
            b.Margin=new Thickness();b.Padding=new Thickness(4);b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            b.IsEnabled=title!=null;
            if(current==key){b.BorderBrush=link;b.BorderThickness=new Thickness(1);b.Background=tint;}
            var layout=new StackPanel();
            BitmapSource coverArt=null;
            try{
                int kind=Array.IndexOf(galleryKeys,key);
                if(kind>=0)coverArt=Thumbnail(thumbnailIndex[kind]);
                else if(title!=null)using(var stream=store.Library.OpenCover(SavedItem(key)))if(stream!=null)coverArt=DecodeThumb(stream,240);
            }catch(Exception){/* Deleted or damaged optional cover. */}
            Brush background=coverArt==null?tint:(Brush)new ImageBrush(coverArt){Stretch=Stretch.UniformToFill,AlignmentX=AlignmentX.Right};
            var tile=new Border{Background=background,Height=56,CornerRadius=new CornerRadius(6)};
            RenderOptions.SetBitmapScalingMode(tile,BitmapScalingMode.HighQuality);
            layout.Children.Add(tile);
            var line=Text(title??"已移除",12);line.Margin=new Thickness(3,5,3,1);
            line.TextTrimming=TextTrimming.CharacterEllipsis;line.TextWrapping=TextWrapping.NoWrap;
            layout.Children.Add(line);b.ToolTip=title;b.Content=layout;
            AutomationProperties.SetName(b,"预览"+title);
            area.Children.Add(b);
            if(favorite){
                var remove=Btn("",()=>{ChangeStar(key);Build(9);});
                remove.Content=Symbol("\uE735",12);remove.ToolTip="移除收藏";
                remove.HorizontalAlignment=HorizontalAlignment.Left;remove.VerticalAlignment=VerticalAlignment.Top;
                remove.Margin=new Thickness(8,8,0,0);remove.Padding=new Thickness(6);
                remove.Foreground=link;remove.Background=surface;
                AutomationProperties.SetName(remove,"移除收藏"+title);
                area.Children.Add(remove);
            }
            grid.Children.Add(area);
        }
        if(keys.Count!=0)settings.Children.Add(grid);
        if(favorite)return;
        Heading("保存历史  ·  "+Plan.History.Count);
        if(jump!=null){
            var heading=(FrameworkElement)settings.Children[settings.Children.Count-1];
            jump.Click+=delegate{inspector.ScrollToVerticalOffset(heading.TranslatePoint(new Point(),settings).Y);};
        }
        Note("保留最近 12 次保存前的外观。载入后仍可撤销，计划和客户端配色单独保留。");
        foreach(var h in Plan.History){
            var line=new DockPanel{Margin=new Thickness(0,2,2,6)};
            var restore=Btn("载入",()=>RestoreSnapshot(h));
            AutomationProperties.SetName(restore,"载入历史 "+h.When+" "+h.Name);
            Add(line,restore,Dock.Right);
            var name=new StackPanel();
            var title=Text(h.Name,13);title.TextWrapping=TextWrapping.NoWrap;title.TextTrimming=TextTrimming.CharacterEllipsis;
            title.ToolTip=h.Name;title.Margin=new Thickness(0,3,0,0);
            name.Children.Add(title);name.Children.Add(Text(h.When,11,true));
            line.Children.Add(name);settings.Children.Add(line);
        }
        if(Plan.History.Count!=0||Plan.Recent.Count!=0)
            Row(Btn("清空最近与历史",()=>{visits.Clear();Plan.Recent.Clear();Plan.History.Clear();PlanChanged();Build(9);}));
    }
    void RestoreSnapshot(ThemeAutomation.Snapshot snapshot){
        var restored=snapshot.Look.Copy();
        foreach(string path in new[]{restored.Image,restored.Sidebar.Image})
            if(!String.IsNullOrEmpty(path))ThemeFile.Validate(path);
        if(restored.LibraryId!=null&&SavedItem("#"+restored.LibraryId)==null)restored.LibraryId=null;
        restored.LocalPlan=initial.LocalPlan;
        o=WithLocalTaskOptions(restored);RememberSelection(o);
        comparing=false;expanded=false;
        collection=InitialCollection();
        showLibrary=CurrentLibraryId!=null;
        Build(0);LibraryStatus("已载入历史外观，保存后应用。");
    }
}
