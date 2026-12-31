using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Collections.Generic;
using System.Linq;

class StudioTests {
    static bool RemovedEntry(string label){
        return !string.IsNullOrEmpty(label) && (label.Contains("Skydive") || label.Contains("客户端更新") ||
            label.Contains("下载与更新") || label.Contains("启动与更新"));
    }
    static IEnumerable<T> Find<T>(DependencyObject el) where T:DependencyObject {
        if(el is T) yield return (T)el;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(el);++i)
            foreach(var child in Find<T>(VisualTreeHelper.GetChild(el,i)))yield return child;
    }
    static void PaletteFlow(DragonStudio dialog,string sample){
        Action measure=()=>{
            var content=(FrameworkElement)dialog.Content;
            var size=new Size(1165,712);
            content.Measure(size);content.Arrange(new Rect(size));content.UpdateLayout();
        };
        Action<string> click=label=>{
            var target=Find<Button>((FrameworkElement)dialog.Content).First(b=>label.Equals(b.Content)||label==AutomationProperties.GetName(b));
            if(!target.IsEnabled)throw new Exception("Disabled button "+label);
            target.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));measure();
        };
        Func<TextBox> field=()=>Find<TextBox>((FrameworkElement)dialog.Content).First(t=>AutomationProperties.GetName(t)=="强调色色值");
        string original=File.ReadAllText(sample);
        measure();
        field().Text="A032CC";
        if(field().Text!="A032CC" || Find<CheckBox>((FrameworkElement)dialog.Content).First().IsChecked==true)
            throw new Exception("Color editor did not switch to custom accent");
        click("撤销配色");
        if(field().Text!="#A67DF2" || File.ReadAllText(sample)!=original)throw new Exception("undo palette");
        click("深色");
        field().Text="#DDBB99";
        click("浅色");
        if(field().Text!="#A67DF2" || File.ReadAllText(sample)!=original)throw new Exception("light/dark isolation");
        click("保存并应用");
        var saved=new ClientColors(sample);
        if(saved.Get(true,"accent")!="#DDBB99"||saved.Get(true,"accentSource")!="custom"||!dialog.ColorsSaved)
            throw new Exception("save palette");
        Console.WriteLine("PASS tray to palette, HEX, undo, light/dark switch and save");
    }
    static void StudioFlow(DragonStudio window,string folder,bool dark){
        Func<FrameworkElement> root=()=>(FrameworkElement)window.Content;
        string prefix=dark?"dark":"light";
        Action<int,int,string> render=(w,h,name)=>{
            var el=root();var size=new Size(w,h);
            el.Measure(size);el.Arrange(new Rect(size));el.UpdateLayout();
            if(name==null)return;
            var bitmap=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);bitmap.Render(el);
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));
            using(var file=File.Create(Path.Combine(folder,prefix+"-"+name+".png")))png.Save(file);
        };
        Func<string,Button> button=name=>Find<Button>(root()).FirstOrDefault(b=>b.Visibility==Visibility.Visible&&
            (AutomationProperties.GetName(b)==name||name.Equals(b.Content)));
        Action<string> press=name=>{
            var item=button(name);
            if(item==null||!item.IsEnabled)throw new Exception("Missing action "+name);
            item.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));render(1165,712,null);
        };
        Func<StudioPreview> view=()=>Find<StudioPreview>(root()).Single();
        render(1165,712,null);
        if(!"聊天设计    Ctrl+9".Equals(button("聊天设计").ToolTip))
            throw new Exception("Missing workspace shortcut");
        Action<string> choose=title=>{
            window.SelectCollection(title);render(1165,712,null);
            if(Find<Button>(root()).Any(x=>AutomationProperties.GetName(x)==title&&x.Visibility==Visibility.Visible))
                throw new Exception("Series tabs should be collapsed");
        };
        var stories=new[]{"pudding","whale","friday","bug","soda","cat","office","enter","quest","roof"};
        var storyNames=new[]{"深夜便利店","云端列车","星期五下班","BUG 捕获计划","夏日弹珠汽水","猫与键盘","龙娘事务所","无限回车","像素冒险家","黄昏天台"};
        for(int i=0;i<storyNames.Length;i++){
            if(i%5==0)choose(i==0?"奇遇放映":"工作日记");
            if(i%5==4){
                if(button(storyNames[i])!=null)throw new Exception("Unbounded story shelf");
                press("下一页");
            }
            press(storyNames[i]);
            var item=view().Value;
            if(!item.PortraitFrame||Path.GetFileName(item.Image)!="astra-"+stories[i]+".png"||
                !File.Exists(item.Image)||AutomationProperties.GetHelpText(button(storyNames[i]))!="当前主题"||
                !StudioMotifs.Keys.Contains(item.Motif)||!CrownArt.Hues.Contains(item.CrownHue))
                throw new Exception("Story preset "+stories[i]);
            render(1165,712,stories[i]);
            if(i==0){
                render(858,512,"pudding-compact");
                var draft=item.Copy();
                press("收起导航");render(1165,712,"rail");
                if(button("聊天设计").ActualWidth>=70||!view().Value.SameAs(draft))
                    throw new Exception("Compact navigation");
                press("展开导航");
                if(button("聊天设计").ActualWidth<100||!view().Value.SameAs(draft))
                    throw new Exception("Full navigation");
                press("收藏主题");press("取消收藏");
                var menu=window.CreateGalleryMenu();
                menu.ApplyTemplate();
                if(menu.Items.Count!=3)throw new Exception("More actions");
                foreach(MenuItem action in menu.Items){
                    action.ApplyTemplate();action.Measure(new Size(240,80));
                    if(String.IsNullOrEmpty(AutomationProperties.GetName(action))||action.DesiredSize.Height<20)
                        throw new Exception("Inaccessible menu action");
                }
                var gallery=window.CreateGalleryViewer();
                var pane=(FrameworkElement)gallery.Content;
                var viewport=new Size(1200,675);
                pane.Measure(viewport);pane.Arrange(new Rect(viewport));pane.UpdateLayout();
                foreach(string name in new[]{"下一幅","上一幅"}){
                    Find<Button>(pane).Single(b=>AutomationProperties.GetName(b)==name)
                        .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    if(!view().Value.SameAs(draft))throw new Exception("Viewer mutated draft");
                }
                var target=Find<Image>(pane).Single();
                if(target.Source==null||AutomationProperties.GetName(target)!=storyNames[0])throw new Exception("Gallery preview");
                gallery.Close();
            }
        }
        Console.WriteLine("PASS ten stories, compact navigation, favorites, independent gallery");
        foreach(var series in new[]{"龙语来信","无界艺境"}){
            bool portrait=series=="龙语来信";
            var keys=portrait?new[]{"bell","sumi","pop","wick","relay","seal","echo","volt"}:
                new[]{"prism","folio","orrery","rosette","arcade","karst","loom","orbit"};
            var prior=view().Value.Copy();
            choose(series);
            if(!view().Value.SameAs(prior))throw new Exception("Browsing changed draft "+series);
            for(int i=0;i<keys.Length;i++){
                string key=keys[i];
                string title=DragonStudio.BuiltInName(key);
                if(i==4){
                    if(button(title)!=null)throw new Exception("Previous release shown on first page "+series);
                    var selected=view().Value.Copy();
                    press("下一页");
                    if(button(DragonStudio.BuiltInName(keys[0]))!=null||!view().Value.SameAs(selected))
                        throw new Exception("Incorrect second page or changed draft "+series);
                }
                press(title);
                var item=view().Value;
                if(item.PortraitFrame!=portrait||item.DuoFrame||!item.StyleMessages||!item.StyleComposer||!item.StyleNavigation||
                    Path.GetFileName(item.Image)!="astra-"+key+".png"||!File.Exists(item.Image)||
                    AutomationProperties.GetHelpText(button(title))!="当前主题"||
                    !StudioMotifs.Keys.Contains(item.Motif)||!CrownArt.Hues.Contains(item.CrownHue))
                    throw new Exception("New art preset "+key);
                render(1165,712,key);
                if(i%4==0)render(858,512,key+"-compact");
            }
        }
        Console.WriteLine("PASS current and previous portrait and landscape pages");
        choose("漫游手记");
        string[] journeys={"coast","radio","mint","shuttle","press","kite"}, trips={"海风编译","深夜电台","薄荷缓存","月面漫游","油墨工坊","风筝信号"};
        for(int i=0;i<trips.Length;i++){
            if(i==4){
                var prior=view().Value.Copy();
                if(button(trips[i])!=null)throw new Exception("Too many cards on first page");
                press("下一页");
                if(button(trips[0])!=null || !view().Value.SameAs(prior))throw new Exception("Paging changed draft");
                render(1165,712,"journey-next");
                press("上一页");press("下一页");
            }
            press(trips[i]);
            var d=view().Value;
            if(d.Motif!=StudioMotifs.JourneyMotifs[i]||d.CrownHue!=StudioMotifs.JourneyHues[i]||
                !d.PortraitFrame||!File.Exists(d.Image)||AutomationProperties.GetHelpText(button(trips[i]))!="当前主题")
                throw new Exception("Journey preset "+journeys[i]);
            render(1165,712,journeys[i]);
            if(i==0||i==1||i==3){
                press("聊天设计");press("预览宽屏");render(1165,712,journeys[i]+"-settings");
                press("放大预览");render(1400,860,journeys[i]+"-preview");press("还原预览");press("主题总览");
            }
        }
        press("搜索主题");
        var query=Find<TextBox>(root()).Single(t=>AutomationProperties.GetName(t)=="查找主题");
        query.Text="Codex";render(1165,712,"search");
        if(button("云端列车")==null || button("BUG 捕获计划")==null || button("像素终端")!=null)throw new Exception("Search mismatch");
        if(button("下一页")==null)throw new Exception("Search should paginate");
        press("下一页");
        if(button("深夜电台")==null||button("听雨终端")==null)throw new Exception("Search page 2");
        press("上一页");
        press("退出搜索");
        press("聊天设计");
        var dose=Find<Slider>(root()).Single(t=>AutomationProperties.GetName(t)=="装饰浓度");
        dose.Value=35;
        if(view().Value.DecorIntensity!=35)throw new Exception("Decor slider");
        render(1165,712,"intensity");dose.Value=0;
        if(view().Value.DecorIntensity!=0)throw new Exception("Zero decor");
        dose.Value=100;press("主题总览");
        Console.WriteLine("PASS six journey presets, search and decor intensity");
        choose("四季来信");
        string[] ids={"bloom","rain","maple","snow"}, captions={"樱下提交","听雨终端","枫色来信","初雪联调"};
        for(int i=0;i<ids.Length;i++){
            press(captions[i]);
            var draft=view().Value;
            if(draft.CrownHue!=StudioMotifs.SeasonHues[i]||draft.Motif!=StudioMotifs.Keys[i+1]||!draft.PortraitFrame||
                !File.Exists(draft.Image)||draft.PortraitScale!=100||AutomationProperties.GetHelpText(button(captions[i]))!="当前主题")
                throw new Exception("Seasonal theme "+ids[i]);
            render(1165,712,ids[i]);
            press("聊天设计");press("预览宽屏");render(1165,712,ids[i]+"-settings");
            press("放大预览");render(1400,860,ids[i]+"-preview");
            press("还原预览");press("主题总览");
        }
        render(858,512,"seasons-compact");
        press("聊天设计");press("樱花");press("枫糖");press("预览输入中");
        var scale=Find<Slider>(root()).Single(b=>AutomationProperties.GetName(b)=="人物大小");
        scale.Value=84;
        var focus=Find<CheckBox>(root()).Single(b=>"输入时淡化壁纸".Equals(b.Content));
        focus.IsChecked=true;focus.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if(view().Value.PortraitScale!=84 || !view().Typing || !view().Value.FocusFade ||
           view().Value.Motif!="sakura" || view().Value.CrownHue!="ember")throw new Exception("Mixed motif and focus");
        render(1165,712,"mix");press("预览对话");press("预览当前");
        focus.IsChecked=false;focus.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        press("主题总览");choose("角色新作");
        Console.WriteLine("PASS four seasonal presets, hue and motif mixing, focus and portrait size");
        foreach(string theme in new[]{"纸飞机回信","构建成功","午夜编译","晨间调试"}){
            press(theme);
            if(AutomationProperties.GetHelpText(button(theme))!="当前主题" ||
               Find<Button>(root()).Count(b=>AutomationProperties.GetHelpText(b)=="当前主题")!=1 ||
               !File.Exists(view().Value.Image) || !view().Value.PortraitFrame || view().Value.WorkspaceStyle!="full" ||
               view().Value.Blur!=0 || view().Value.SidebarMode!="shared")
                throw new Exception("Character preset "+theme);
            render(1165,712,theme);
        }
        render(858,512,"anime-compact");
        if(dark)press("午夜编译");
        render(1165,712,"anime");
        press("聊天设计");
        var sceneDraft=view().Value.Copy();
        press("预览窄窗");press("预览新对话");
        if(view().SideFraction!=0 || view().FramedSample() || view().Conversation || view().Height<=view().Width)throw new Exception("Narrow welcome preview");
        render(1165,712,"narrow");
        press("预览对话");press("预览宽屏");
        if(view().SideFraction==0 || !view().FramedSample() || !view().Conversation || !view().Value.SameAs(sceneDraft))throw new Exception("Wide threaded preview");
        render(1165,712,"chat");
        press("全景铺开");if(view().Value.PortraitFrame)throw new Exception("Panorama mode");
        press("人物靠右");if(!view().Value.PortraitFrame)throw new Exception("Portrait layout");
        press("放大预览");render(1400,860,"portrait");
        press("预览新对话");render(1400,860,"welcome");press("预览对话");press("还原预览");
        press("预览当前");press("主题总览");choose("风格特辑");
        foreach(string theme in new[]{"朱红回车","小鸭调试","像素终端","蓝海龙吟"}){
            press(theme);
            if(AutomationProperties.GetHelpText(button(theme))!="当前主题"||
                !File.Exists(view().Value.Image) || view().Value.StyleNavigation==false)
                throw new Exception("Illustration preset "+theme);
            render(1165,712,theme);
        }
        render(858,512,"special-compact");
        choose("精选主题");
        foreach(string theme in new[]{"静夜观星","月下邀约","日月背靠背","龙娘原画","轻雾阅读","紫瞳余像","Astra · 星轨"}){
            if(theme=="龙娘原画")press("下一页");
            if(theme=="Astra · 星轨")press("上一页");
            press(theme);
            if(theme=="月下邀约"||theme=="龙娘原画"||theme=="日月背靠背")render(1165,712,theme);
            if(AutomationProperties.GetHelpText(button(theme))!="当前主题" ||
               Find<Button>(root()).Count(b=>AutomationProperties.GetHelpText(b)=="当前主题")!=1)
                throw new Exception("Theme selection "+theme);
        }
        var current=view().Value;
        render(1165,712,"selected");
        render(858,512,"selected-compact");
        if(!Find<Button>(root()).Any(b=>AutomationProperties.GetName(b)=="预览片头"&&b.ActualWidth>1&&b.Visibility==Visibility.Visible))
            throw new Exception("compact preview shortcut");
        press("放大预览");
        if(view().Value!=current)throw new Exception("expand mutated draft");
        press("查看原样");
        if(view().Value==current||view().IsHitTestVisible)throw new Exception("before comparison");
        press(dark?"浅色":"深色");
        if(view().Value==current||button("保存并应用").IsEnabled)throw new Exception("comparison lost or unsafe save");
        press(dark?"深色":"浅色");
        press("返回修改");
        press("还原预览");
        if(view().Value!=current)throw new Exception("compare mutated draft");
        press("放大预览");
        if(view().Value!=current)throw new Exception("expand mutated draft");
        render(1280,780,"expanded");
        press("还原预览");
        press("顶栏设计");
        string motif=view().Value.Crown,tone=view().Value.CrownHue;
        press("对比纹样");
        if(Find<CrownStrip>(root()).Count()!=CrownArt.Styles.Length)throw new Exception("Title rows");
        render(1165,712,"crown");
        press("试色蔷薇");
        press(dark?"预览浅色":"预览深色");
        render(858,512,"crown-compact");
        press("返回编辑");
        if(view().Value.Crown!=motif||view().Value.CrownHue!=tone)throw new Exception("Cancelled swatch edited draft");
        press("对比纹样");
        press("试色冰川");
        press("选择月相");
        if(view().Value.Crown!="lunar"||view().Value.CrownHue!="glacier"||view().Value.TopLight!=true)
            throw new Exception("Apply title selection");
        render(1165,712,"lunar");
        press("切换顶栏放大倍率");
        if(!Find<CrownBand>(root()).Any(b=>b.ActualHeight==32))throw new Exception("1x ornament");
        press("切换顶栏放大倍率");
        render(858,512,"lunar-compact");
        if(!Find<CrownBand>(root()).Any(b=>b.ActualHeight==64))throw new Exception("2x ornament");
        press("查看原样");
        if(button("保存并应用").IsEnabled||button("预览掠光").IsEnabled)throw new Exception("Unsafe ornament comparison");
        press("返回修改");
        press("经典");
        if(view().Value.Crown!="classic"||button("蔷薇")!=null)throw new Exception("Legacy light");
        press("星弦");
        var chooser=button("星弦");press("蔷薇");press("月相");press("星弦");
        if(chooser!=button("星弦"))throw new Exception("Crown swatch rebuilt the viewport");
        if(view().Value.Crown!="line"||view().Value.CrownHue!="rose"||
            !Find<TextBlock>(root()).Any(t=>t.Text=="星弦  ·  蔷薇"))throw new Exception("Ornament hue label");
        var intensity=Find<Slider>(root()).Single(s=>AutomationProperties.GetName(s)=="装饰亮度");
        intensity.Value=0;
        if(button("预览掠光").IsEnabled)throw new Exception("Zero light preview");
        press("对比纹样");press("选择星翼");
        if(view().Value.Light!=70||view().Value.Crown!="aurora")throw new Exception("Invisible design selected");
        Console.WriteLine("PASS title comparison, swatches, magnifier, legacy style, zero brightness and revert");
        press("聊天设计");
        press("轻雾");press("冰川");
        if(view().Value.WorkspaceStyle!="quiet"||view().Value.CrownHue!="glacier"||!view().Conversation)
            throw new Exception("Workspace finish and linked color");
        press("关闭装饰");
        // The three 4.4 reading preferences remain available with decorative
        // chrome off. The four per-zone decoration controls must still lock.
        var controls=Find<CheckBox>(root()).ToList();
        var reading=controls.Where(c=>new[]{"增强弱文字","代码阅读保护","长时间阅读"}.Contains(c.Content as string)).ToList();
        if(view().Value.WorkspaceStyle!="off"||reading.Count!=3||reading.Any(c=>!c.IsEnabled)||
            controls.Except(reading).Count()<4||controls.Except(reading).Any(c=>c.IsEnabled))
            throw new Exception("Disabled workspace");
        press("分区搭配与托盘设置");
        press("预览宽屏");press("预览对话");
        var taskDraft=view().Value.Copy();
        Func<string,CheckBox> toggle=name=>Find<CheckBox>(root()).Single(c=>name.Equals(c.Content));
        Action<string,bool> setFlag=(name,enabled)=>{
            var flag=toggle(name);
            if(!flag.IsEnabled)throw new Exception("Unexpected disabled control "+name);
            flag.IsChecked=enabled;flag.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        };
        const string monitor="统计本机并行任务",alerts="接收桌面通知";
        if(!Find<TextBlock>(root()).Any(t=>t.Text=="托盘任务中心") || button("任务状态 · 详细")!=null ||
           button("任务位置 · 自动")!=null || button("单独启用任务状态条")!=null || button("试览待确认")!=null)
            throw new Exception("Tray task settings or removed companion controls");
        if(taskDraft.TaskOverview || !taskDraft.TaskAlerts || toggle(alerts).IsEnabled || toggle(alerts).IsChecked==true)
            throw new Exception("Task monitoring must require local consent");
        render(1165,712,"task-center-off");
        setFlag(monitor,true);
        if(!view().Value.TaskOverview || !toggle(alerts).IsEnabled || toggle(alerts).IsChecked!=true ||
           !view().Value.SameAs(taskDraft,false) || view().Value.SameAs(taskDraft))
            throw new Exception("Opt-in must not change the appearance");
        render(1165,712,"task-center-on");
        setFlag(alerts,false);
        setFlag(monitor,false);
        setFlag(monitor,true);
        if(view().Value.TaskAlerts || toggle(alerts).IsChecked==true)
            throw new Exception("Re-enabling monitoring discarded muted notifications");
        press("预览窄窗");
        render(858,512,"task-center-narrow");
        if(!view().Value.TaskOverview || view().Value.TaskAlerts || !view().Value.SameAs(taskDraft,false))
            throw new Exception("Narrow preview modified the draft");
        setFlag(alerts,true);setFlag(monitor,false);
        if(!view().Value.SameAs(taskDraft) || toggle(alerts).IsEnabled)
            throw new Exception("Disabling tray monitoring should restore the original preferences");
        Console.WriteLine("PASS tray opt-in, notification preferences, independent preview and narrow layout");
        press("预览当前");press("聊天设计");
        press("星辉");
        foreach(string feature in new[]{"消息、引用与代码块","输入框与聚焦光线","项目列表与选中提示"}){
            var target=Find<CheckBox>(root()).Single(c=>feature.Equals(c.Content));
            target.IsChecked=false;target.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        if(view().Value.StyleComposer||view().Value.StyleNavigation||view().Value.StyleMessages)
            throw new Exception("Workspace toggles");
        press("客户端配色");
        string other=view().Palette.Get(!dark,"surface");
        foreach(string name in new[]{"星云","月桂","暖砂"}){
            press("应用配色"+name);
            if(view().Palette.Get(!dark,"surface")!=other||view().Palette.Get(dark,"accentSource")!="custom")
                throw new Exception("tone isolation");
        }
        press("撤销修改");
        if(button("保存并应用").IsEnabled)throw new Exception("Undo retained changes");
        window.Build(0);
        Console.WriteLine("PASS selected themes, compare, compact intro, enlarged preview, three color schemes and undo");
    }
    static void TaskCenterCommit(string folder,string art){
        var path=Path.Combine(folder,"task-center");
        Directory.CreateDirectory(path);
        var store=new ChatWallpaper(path,art);
        var seed=new ChatWallpaper.Options{IntroMode="full",AudioMode="all"};
        DragonStudio.ApplyPreset(seed,"eye","full");
        var saved=store.Library.List().FirstOrDefault(e=>e.Name=="托盘检查")??store.Library.Save("托盘检查",seed);
        seed.LibraryId=saved.Id;
        seed.LocalPlan=new ThemeAutomation().Pack();
        store.Save(seed);
        var original=store.Read(new DragonContext.Preferences());
        var window=new DragonStudio(store,original,()=>"任务中心测试",(h,o)=>{},new ClientColors(Path.Combine(path,"sample.toml")));
        window.Build(10);
        var root=(FrameworkElement)window.Content;
        var bounds=new Size(1165,712);
        root.Measure(bounds);root.Arrange(new Rect(bounds));root.UpdateLayout();
        var save=Find<Button>(root).Single(b=>"保存并应用".Equals(b.Content));
        if(save.IsEnabled)throw new Exception("Clean task settings unexpectedly dirty");
        foreach(var checkbox in new[]{"统计本机并行任务","接收桌面通知"}){
            var toggle=Find<CheckBox>(root).Single(c=>checkbox.Equals(c.Content));
            toggle.IsChecked=!toggle.IsChecked;
            toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        if(!save.IsEnabled||Find<Button>(root).Any(b=>"查看原样".Equals(b.Content)&&b.Visibility==Visibility.Visible))
            throw new Exception("Task-only changes must save without preview comparison");
        save.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var stored=store.Read(new DragonContext.Preferences());
        if(window.Result==null||!stored.TaskOverview||stored.TaskAlerts||!stored.SameAs(original,false)||
           stored.LibraryId!=saved.Id||stored.LocalPlan!=original.LocalPlan)
            throw new Exception("Tray preferences changed library selection, theme history or appearance");
        Console.WriteLine("PASS task-only save preserves theme association and history");
    }
    static void ShowcaseFlow(){
        foreach(bool rail in new[]{false,true}){
            var preview=StudioShowcase.Create((h,o)=>{},true,rail);
            preview.Build(rail?2:0);
            var host=(FrameworkElement)preview.Content;
            var bounds=new Size(1165,712);
            host.Measure(bounds);host.Arrange(new Rect(bounds));host.UpdateLayout();
            var scene=Find<StudioPreview>(host).FirstOrDefault();
            if(rail && (scene==null || !scene.SidebarMovie || DragonStudio.SidebarFilmIndex(scene.Value.Sidebar.Image)!=DragonStudio.SidebarFilmKeys.IndexOf("tracery")))
                throw new Exception("New films shortcut did not load its sample");
            if(!rail && (!Find<Button>(host).Any(b=>AutomationProperties.GetName(b)=="铃响一刻")||
                scene==null || Path.GetFileName(scene.Value.Image)!="astra-bell.png"))
                throw new Exception("New gallery shortcut did not load the new collection");
            preview.Close();
        }
        var paired=StudioShowcase.Create((h,o)=>{},false,true);
        paired.Build(2);
        var previewScene=Find<StudioPreview>((FrameworkElement)paired.Content).FirstOrDefault();
        if(previewScene==null || !previewScene.SidebarMovie ||
            DragonStudio.SidebarFilmIndex(previewScene.Value.Sidebar.Image)!=DragonStudio.SidebarFilmKeys.IndexOf("equinox"))
            throw new Exception("Luna and Sol showcase did not select the recommended sidebar");
        paired.Close();
        var panel=StudioShowcase.Create((h,o)=>{});
        for(int i=0;i<11;i++){
            panel.Build(i);var el=(FrameworkElement)panel.Content;
            var size=new Size(1000,605);el.Measure(size);el.Arrange(new Rect(size));el.UpdateLayout();
            if(Find<Button>(el).Any(b=>b.Visibility==Visibility.Visible&&b.IsEnabled&&
                new[]{"启动客户端","返回客户端","从官方入口启动","创建桌面启动入口","保存并应用","清理闲置图片","导入主题","修复任务栏图标"}
                .Any(key=>key.Equals(b.Content)||key==AutomationProperties.GetName(b))))throw new Exception("Showcase side effect");
        }
        panel.Close();Console.WriteLine("PASS independent showcase controls");
    }
    [STAThread] static int Main(){
        try { RunChecks();return 0; }
        catch(Exception e){
            // WPF exceptions can themselves fail to format after teardown.
            Console.Error.WriteLine(e.GetType().Name+" in StudioTests: "+e.Message);
            Console.Error.WriteLine(e.StackTrace);
            return 1;
        }
    }
    static void RunChecks(){
        var root=Path.GetFullPath("client-theme");
        var folder=Path.Combine(root,"bin","StudioTests");
        Directory.CreateDirectory(folder);
        string art=Path.Combine(root,"assets/intro-eye.png");
        var store=new ChatWallpaper(folder,art);
        File.WriteAllText(Path.Combine(folder,"chat-wallpaper-layout.json"),"{\"SharedWidth\":\"invalid\"}");
        if(store.ReadMetrics().SharedWidth!=new ChatWallpaper.CropMetrics().SharedWidth)
            throw new Exception("Malformed layout blocked preview");
        var value=new ChatWallpaper.Options{IntroMode="full",AudioMode="all",TopLight=true,Enabled=true,Strength=50,SidebarMode="independent"};
        value.Sidebar.Image=Path.Combine(root,"assets/intro-portrait.png");
        value.Sidebar.Strength=30;value.Sidebar.Blur=10;value.Sidebar.CropX=79;
        value.Blur=5;value.CropX=0;
        store.Save(value);
        var copy=store.Read(new DragonContext.Preferences());
        var export=Path.Combine(folder,"roundtrip.dragon");
        copy.Crown="lunar";copy.CrownHue="glacier";copy.PortraitFrame=true;copy.WorkspaceStyle="quiet";copy.StyleComposer=false;
        copy.DecorIntensity=46;copy.Motif="leaf";copy.PortraitScale=83;copy.FocusFade=true;
        ThemeFile.Write(export,copy);
        var next=ThemeFile.Read(export,store);
        if(next.Crown!="lunar"||next.CrownHue!="glacier")throw new Exception("Lost title style");
        if(!next.PortraitFrame||next.WorkspaceStyle!="quiet"||next.StyleComposer||!next.StyleNavigation||!next.StyleMessages)
            throw new Exception("Lost workspace settings");
        if(next.DecorIntensity!=46||next.Motif!="leaf"||next.PortraitScale!=83||!next.FocusFade)throw new Exception("Lost motif");
        next.DecorIntensity=111;next.Motif="unknown";next.PortraitScale=199;
        next.Crown="bogus";next.CrownHue=null;ThemeFile.Normalize(next);
        if(next.DecorIntensity!=100||next.Motif!="classic"||next.PortraitScale!=125)throw new Exception("Unknown motif");
        if(next.Crown!="aurora"||next.CrownHue!="dawn")throw new Exception("Unknown title style fallback");
        if(!File.Exists(next.Sidebar.Image)||next.Sidebar.CropX!=79||next.Music!=34||next.Strength!=50)throw new Exception("theme roundtrip");
        Console.WriteLine("theme roundtrip OK");
        var movie=Path.Combine(root,"assets/Astra.mp4");
        if(File.Exists(movie)){
            next.Image=movie;
            ThemeFile.Write(export,next);
            var restored=ThemeFile.Read(export,store);
            if(!ThemeFile.IsMovie(restored.Image)||!File.ReadAllBytes(restored.Image).SequenceEqual(File.ReadAllBytes(movie)))
                throw new Exception("Movie theme roundtrip");
            using(var cover=ThemeFile.PreviewStream(restored.Image))
                if(BitmapFrame.Create(cover).PixelWidth<1)throw new Exception("Movie preview");
            Console.WriteLine("PASS MP4 import/export and embedded cover");
            DragonStudio.ApplyPreset(restored,"astra","full");
            restored.Image=store.CacheImage(movie);
            var saved=new DragonStudio(store,restored,()=>"sample",(h,o)=>{},new ClientColors(Path.Combine(folder,"cached.toml")));
            var tree=(FrameworkElement)saved.Content;
            var size=new Size(1165,712);tree.Measure(size);tree.Arrange(new Rect(size));tree.UpdateLayout();
            saved.SelectCollection("精选主题");
            tree.UpdateLayout();
            Find<Button>(tree).First(b=>AutomationProperties.GetName(b)=="Astra · 星轨").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            tree=(FrameworkElement)saved.Content;tree.Measure(size);tree.Arrange(new Rect(size));tree.UpdateLayout();
            if(Find<Button>(tree).First(b=>"保存并应用".Equals(b.Content)).IsEnabled)throw new Exception("Dirty after re-selecting cached preset");
            saved.Close();
        }
        value.OrbitOpacity=47;
        ThemeFile.Write(export,new ChatWallpaper.Options{IntroMode="full",AudioMode="all",SidebarMode="orbit",OrbitOpacity=47,Enabled=false});
        var orbit=ThemeFile.Read(export,store);
        if(!orbit.NeedsSession||orbit.SidebarMode!="orbit"||orbit.OrbitOpacity!=47)
            throw new Exception("orbit without chat / roundtrip");
        Console.WriteLine("PASS orbit without chat and theme roundtrip");
        value.SidebarMode="art";value.Strength=63;value.Edge=95;value.Reading=49;value.ReadWidth=57;
        value.Enabled=false;if(!value.NeedsSession)throw new Exception("art without chat");
        value.Enabled=true;
        File.WriteAllText(Path.Combine(folder,"chat-wallpaper-layout.json"),"{\"SharedWidth\":1302,\"SharedHeight\":793,\"SideWidth\":297}");
        foreach(bool dark in new[]{false,true}){
            value.SidebarMode=dark?"orbit":"art";
            value.DarkStudio=dark;
            var sample=Path.Combine(folder,"sample.toml");
            File.WriteAllText(sample,"[desktop]\nappearanceTheme = \""+(dark?"dark":"light")+"\"\n[desktop.appearanceLightChromeTheme]\nsurface = \"#ECE2FF\"\nink = \"#334B6F\"\n[desktop.appearanceDarkChromeTheme]\nsurface = \"#100B16\"\nink = \"#DBE7FF\"\n");
            var dialog=new DragonStudio(store,value,()=>"聊天壁纸已连接  ·  窗口已关联官方应用\n龙娘启动 · 完整 · 片头已正常结束",(h,o)=>{},new ClientColors(sample));
            var off=value.Copy();off.IntroMode="off";
            var recovery=new DragonStudio(store,off,()=>"测试",(h,o)=>{},new ClientColors(sample),true);
            recovery.Build(4);
            var panel=(FrameworkElement)recovery.Content;var bounds=new Size(858,512);
            panel.Measure(bounds);panel.Arrange(new Rect(bounds));panel.UpdateLayout();
            Find<Button>(panel).Single(b=>"恢复电影片头".Equals(b.Content))
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            panel=(FrameworkElement)recovery.Content;
            panel.Measure(bounds);panel.Arrange(new Rect(bounds));panel.UpdateLayout();
            if(!Find<TextBlock>(panel).Any(t=>t.Text.Contains("Genesis III")&&t.Text.Contains("11.5"))||off.IntroMode!="off")
                throw new Exception("Intro recovery must edit only the draft");
            recovery.Close();
            StudioFlow(dialog,folder,dark);
            int refreshCount=0;
            dialog.TrayCheck=force=>{
                if(force)refreshCount++;
                return force?"托盘已重新注册，可查看折叠区":"托盘已注册，可查看折叠区";
            };
            for(int i=0;i<11;i++){
                dialog.Build(i);
                var el=(FrameworkElement)dialog.Content;
                var size=new Size(1165,712);
                el.Measure(size);el.Arrange(new Rect(size));el.UpdateLayout();
                if(i!=0 && i!=5 && i!=6){
                    var view=Find<StudioPreview>(el).Single();
                    var viewport=view.TransformToAncestor(el).TransformBounds(new Rect(view.RenderSize));
                    if(viewport.Width<285 || viewport.Height<170 || !new Rect(size).Contains(viewport))
                        throw new Exception("Clipped preview on page "+i+" bounds "+viewport);
                }
                if(Find<TextBlock>(el).Any(t=>RemovedEntry(t.Text)) ||
                   Find<Button>(el).Any(b=>RemovedEntry(AutomationProperties.GetName(b)) || RemovedEntry(b.Content as string)))
                    throw new Exception("Unexpected launcher control on page "+i);
                if(i==5 || i==6){
                    var before=refreshCount;
                    Find<Button>(el).Single(b=>"刷新龙娘托盘图标".Equals(b.Content))
                        .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    if(refreshCount!=before+1||!Find<TextBlock>(el).Any(t=>t.Text=="托盘已重新注册，可查看折叠区"))
                        throw new Exception("Tray refresh on page "+i);
                }
                if(i==0 || i==5){
                    bool launched=false;
                    dialog.LaunchWorkspace=()=>launched=true;
                    Find<Button>(el).Single(b=>new[]{"启动客户端","返回客户端"}.Contains(AutomationProperties.GetName(b)))
                        .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    if(!launched)throw new Exception("Workspace launch on page "+i);
                }
                if(i==1&&File.Exists(movie)){
                    var preset=Find<Button>(el).First(b=>"星轨 · 动态壁纸".Equals(b.Content));
                    preset.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    el=(FrameworkElement)dialog.Content;
                    el.Measure(size);el.Arrange(new Rect(size));el.UpdateLayout();
                    var draft=Find<StudioPreview>(el).First().Value;
                    if(!ThemeFile.IsMovie(draft.Image)||draft.Blur!=0||draft.CropY!=0)throw new Exception("Movie preset");
                }
                var bmp=new RenderTargetBitmap(1165,712,96,96,PixelFormats.Pbgra32);
                bmp.Render(el);
                var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));
                using(var f=File.Create(Path.Combine(folder,(dark?"dark":"light")+i+".png")))enc.Save(f);
                if(i==7 || i==1 || i==0 || i==5 || i==4 || i==3 || i>=8){
                    size=new Size(858,512);el.Measure(size);el.Arrange(new Rect(size));el.UpdateLayout();
                    bmp=new RenderTargetBitmap(858,512,96,96,PixelFormats.Pbgra32);bmp.Render(el);
                    enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));
                    using(var f=File.Create(Path.Combine(folder,(dark?"dark":"light")+i+"-compact.png")))enc.Save(f);
                }
            }
            int actions=0;
            using(var menu=new DragonMenu(()=>actions|=1,i=>dialog.Build(i),()=>{},()=>{},()=>{})){
                menu.LaunchNative=()=>actions|=2;
                menu.FocusAction=()=>actions|=4;
                menu.SetLook(value.CrownHue,false);
                menu.UpdateState(dark,true,"full");
                var items=menu.Items.Cast<System.Windows.Forms.ToolStripItem>();
                if(items.Any(item=>RemovedEntry(item.Text)))throw new Exception("Unexpected tray entry");
                items.Single(item=>item.Text=="启动或唤回客户端").PerformClick();
                items.Single(item=>item.Text=="从官方入口启动").PerformClick();
                items.Single(item=>item.Text=="专注阅读").PerformClick();
                if(actions!=7)throw new Exception("tray routing");
                menu.SetLook(value.CrownHue,true);
                if(!items.Any(item=>item.Text=="恢复聊天外观"))throw new Exception("tray focus state");
                menu.SetLook(value.CrownHue,false);
                Console.WriteLine("PASS simplified studio and tray, workspace and native callbacks");
                menu.PerformLayout();
                menu.Size=menu.GetPreferredSize(System.Drawing.Size.Empty);
                using(var bmp=new System.Drawing.Bitmap(menu.Width,menu.Height)){
                    menu.DrawToBitmap(bmp,new System.Drawing.Rectangle(0,0,bmp.Width,bmp.Height));
                    bmp.Save(Path.Combine(folder,dark?"dark-menu.png":"light-menu.png"));
                }
                dialog.Build(0);
                items.Single(x=>x.Text=="优化中心").PerformClick();
                var optimizePanel=(FrameworkElement)dialog.Content;
                optimizePanel.Measure(new Size(1165,712));optimizePanel.Arrange(new Rect(0,0,1165,712));optimizePanel.UpdateLayout();
                if(!Find<TextBlock>(optimizePanel).Any(t=>t.Text=="运行实况"))throw new Exception("optimization center routing");
                items.Single(x=>x.Text=="主题管家").PerformClick();
                var home=(FrameworkElement)dialog.Content;var actualSize=new Size(1165,712);
                home.Measure(actualSize);home.Arrange(new Rect(actualSize));home.UpdateLayout();
                Find<Button>(home).Single(b=>AutomationProperties.GetName(b)=="客户端配色")
                    .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                PaletteFlow(dialog,sample);
            }
        }
        TaskCenterCommit(folder,art);
        ShowcaseFlow();
        Console.WriteLine("22 studio views + 2 menus OK");
    }
}
