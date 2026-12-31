using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using System.Windows.Markup;
using Opt=ChatWallpaper.Options;
using Pic=ChatWallpaper.PictureOptions;
using Microsoft.Win32;

sealed partial class DragonStudio:Window
{
    readonly ChatWallpaper store;
    Opt initial;
    internal Action<Opt> ApplySaved;
    bool saving, retryApply;
    string pendingPaletteToken;
    readonly bool showcase,offline;
    Opt o;
    public Opt Result {get;private set;}
    readonly Func<string> status;
    readonly Action<IntPtr,Opt> play;
    internal Func<IntPtr,bool> SkipIntro;
    internal Func<bool,string> TrayCheck;
    bool skipKeyHeld;
    readonly string[] titles={"主题总览","聊天壁纸","侧边栏","顶栏设计","片头与声音","启动设置","诊断与维护","客户端配色","聊天设计","主题管家","自由搭配","优化中心"};
    readonly string[] icons={"\uE8A9","\uEB9F","\uE700","\uE706","\uE768","\uE7E8","\uE9D9","\uE790","\uE8BD","\uE823","\uE771","\uE9D2"};
    readonly ClientColors colors;
    bool darkPreview;
    TextBlock state;
    Button save, undo;
    public bool ColorsSaved { get; private set; }
    Brush ink,soft,surface,muted,accent;
    StackPanel settings;
    StudioPreview preview;
    Viewbox stage;
    int page;
    ScrollViewer inspector;
    static Brush B(string hex){return (Brush)new BrushConverter().ConvertFromString(hex);}
    public DragonStudio(ChatWallpaper store,Opt value,Func<string> status,Action<IntPtr,Opt> play,ClientColors palette=null,bool showcase=false,bool offline=false)
    {
        this.showcase=showcase;this.offline=offline;sampleSize=showcase?1:0;
        this.store=store;this.status=status;this.play=play;initial=Copy(value);o=Copy(value);
        colors=palette??ClientColors.ForDesktop();
        if(showcase&&colors.Mode=="system")darkPreview=o.DarkStudio;
        else SyncMode();
        initial.DarkStudio=o.DarkStudio;
        RememberSelection(value);
        collection=InitialCollection();
        Title=showcase?"Codex Dragon  ·  体验模式":"Codex Dragon  ·  外观中心"; FontFamily=new FontFamily("Microsoft YaHei UI");FontSize=13;
        Width=Math.Min(1190,SystemParameters.WorkArea.Width);Height=Math.Min(762,SystemParameters.WorkArea.Height);
        MinWidth=Math.Min(875,Width);MinHeight=Math.Min(550,Height);
        WindowStartupLocation=WindowStartupLocation.CenterScreen;UseLayoutRounding=true;
        using(var icon=System.Drawing.Icon.ExtractAssociatedIcon(System.Windows.Forms.Application.ExecutablePath)) Icon=Imaging.CreateBitmapSourceFromHIcon(icon.Handle,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
        Resources.Add(typeof(Button),XamlReader.Parse(@"<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'>
        <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'>
        <Grid><Border Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='8' Padding='{TemplateBinding Padding}'><ContentPresenter VerticalAlignment='{TemplateBinding VerticalContentAlignment}' HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}'/></Border>
        <Border Name='Ring' IsHitTestVisible='False' CornerRadius='8' BorderBrush='Transparent' BorderThickness='1'>
        <Border Name='Inset' CornerRadius='6' BorderThickness='1'/></Border></Grid>
        <ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Ring' Property='Background' Value='#135F56BD'/><Setter TargetName='Ring' Property='BorderBrush' Value='#507970DE'/></Trigger>
        <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='Ring' Property='BorderBrush' Value='{DynamicResource FocusRing}'/><Setter TargetName='Ring' Property='BorderThickness' Value='2'/>
        <Setter TargetName='Inset' Property='BorderBrush' Value='{DynamicResource FocusInset}'/></Trigger>
        <Trigger Property='IsPressed' Value='True'><Setter Property='Opacity' Value='0.58'/></Trigger>
        <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.62'/></Trigger></ControlTemplate.Triggers>
        </ControlTemplate></Setter.Value></Setter></Style>"));
        Resources.Add(typeof(CheckBox),XamlReader.Parse(@"<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='CheckBox'>
        <Setter Property='Cursor' Value='Hand'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='CheckBox'>
        <DockPanel Background='Transparent'><Border Name='Rail' Background='{DynamicResource TrackOff}' Width='36' Height='21' CornerRadius='11' Margin='0,0,9,0'>
        <Grid><Ellipse Name='Thumb' Fill='White' Width='15' Height='15' Margin='3' HorizontalAlignment='Left'/>
        <Border Name='Focus' IsHitTestVisible='False' Margin='-3' BorderThickness='2' CornerRadius='14'/></Grid></Border>
        <ContentPresenter VerticalAlignment='Center'/></DockPanel>
        <ControlTemplate.Triggers><Trigger Property='IsChecked' Value='True'><Setter TargetName='Thumb' Property='HorizontalAlignment' Value='Right'/>
        <Setter TargetName='Rail' Property='Background' Value='{DynamicResource TrackOn}'/></Trigger>
        <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='Focus' Property='BorderBrush' Value='{DynamicResource FocusRing}'/></Trigger>
        </ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>"));
        Resources.Add(typeof(Slider),XamlReader.Parse(@"<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Slider'>
        <Setter Property='Height' Value='20'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Slider'>
        <Grid><Border Height='5' CornerRadius='3' Background='{DynamicResource TrackWell}'/>
        <Track Name='PART_Track'>
        <Track.DecreaseRepeatButton><RepeatButton Command='Slider.DecreaseLarge'><RepeatButton.Template><ControlTemplate><Border Height='5' Background='{DynamicResource TrackOn}' CornerRadius='3'/></ControlTemplate></RepeatButton.Template></RepeatButton></Track.DecreaseRepeatButton>
        <Track.Thumb><Thumb Width='16' Height='16' Cursor='Hand'><Thumb.Template><ControlTemplate><Ellipse Stroke='{DynamicResource TrackOn}' StrokeThickness='3' Fill='White'/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
        <Track.IncreaseRepeatButton><RepeatButton Command='Slider.IncreaseLarge' Opacity='0'/></Track.IncreaseRepeatButton>
        </Track><Border Name='Focus' IsHitTestVisible='False' Margin='-3,-2' BorderThickness='2' CornerRadius='8'/></Grid>
        <ControlTemplate.Triggers><Trigger Property='IsKeyboardFocusWithin' Value='True'><Setter TargetName='Focus' Property='BorderBrush' Value='{DynamicResource FocusRing}'/></Trigger></ControlTemplate.Triggers>
        </ControlTemplate></Setter.Value></Setter></Style>"));
        Resources.Add(typeof(System.Windows.Controls.Primitives.ScrollBar),XamlReader.Parse(@"<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='ScrollBar'>
        <Setter Property='Width' Value='11'/><Setter Property='Background' Value='Transparent'/>
        <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ScrollBar'>
        <Grid Background='Transparent' Margin='0,10,0,10'><Track Name='PART_Track' Orientation='Vertical' IsDirectionReversed='True'>
        <Track.DecreaseRepeatButton><RepeatButton Command='ScrollBar.PageUpCommand' Opacity='0'/></Track.DecreaseRepeatButton>
        <Track.Thumb><Thumb MinHeight='18' Cursor='Hand'><Thumb.Template><ControlTemplate TargetType='Thumb'>
        <Border Name='ScrollThumb' Background='#647B7899' CornerRadius='3' Margin='2,0,4,0'/>
        <ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='ScrollThumb' Property='Background' Value='#A38BD8'/></Trigger></ControlTemplate.Triggers>
        </ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
        <Track.IncreaseRepeatButton><RepeatButton Command='ScrollBar.PageDownCommand' Opacity='0'/></Track.IncreaseRepeatButton>
        </Track></Grid></ControlTemplate></Setter.Value></Setter></Style>"));
        if(!Contrast)Resources.Add(typeof(TextBox),XamlReader.Parse(@"<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='TextBox'>
        <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='TextBox'>
        <Grid><Border CornerRadius='7' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1' Background='{TemplateBinding Background}'>
        <ScrollViewer Name='PART_ContentHost' VerticalAlignment='Center'/></Border>
        <Border Name='Focus' CornerRadius='7' BorderThickness='1' IsHitTestVisible='False'/></Grid>
        <ControlTemplate.Triggers><MultiTrigger><MultiTrigger.Conditions>
        <Condition Property='IsKeyboardFocused' Value='True'/><Condition Property='BorderBrush' Value='Transparent'/>
        </MultiTrigger.Conditions><Setter TargetName='Focus' Property='BorderBrush' Value='{DynamicResource FocusRing}'/></MultiTrigger></ControlTemplate.Triggers>
        </ControlTemplate></Setter.Value></Setter></Style>"));
        if(Contrast){
            Resources.Remove(typeof(Slider));Resources.Remove(typeof(CheckBox));
            Resources.Remove(typeof(System.Windows.Controls.Primitives.ScrollBar));
        }
        SourceInitialized+=delegate{FrameTheme();};
        Activated+=delegate{preview.SetPreviewFocus(true);};
        Deactivated+=delegate{preview.SetPreviewFocus(false);};
        Closed+=delegate{preview.StopMovie();preview.StopFlash();};
        StateChanged+=delegate{if(WindowState==WindowState.Minimized){preview.StopMovie();UpdateMovieButton();}};
        PreviewKeyUp+=delegate(object sender,KeyEventArgs e){if(e.Key==Key.Escape)skipKeyHeld=false;};
        PreviewKeyDown+=delegate(object s,KeyEventArgs e){
            if(libraryBusy){e.Handled=true;return;}
            if(Keyboard.Modifiers==ModifierKeys.Control&&e.Key==Key.J){
                e.Handled=true;if(!e.IsRepeat&&!comparing)OpenPair();return;
            }
            if(browseCrown && (e.Key==Key.Escape||e.Key==Key.F11)){
                e.Handled=true;if(!e.IsRepeat)ToggleCrownBoard();return;
            }
            if(e.Key==Key.Escape){
                if(!e.IsRepeat)skipKeyHeld=false;
                if(skipKeyHeld||(SkipIntro!=null&&SkipIntro(new WindowInteropHelper(this).Handle))){
                    e.Handled=skipKeyHeld=true;return;
                }
            }
            if(Keyboard.Modifiers==ModifierKeys.Control && e.Key==Key.D0){e.Handled=true;Build(9);return;}
            if(Keyboard.Modifiers==ModifierKeys.Control && e.Key==Key.K){
                e.Handled=true;if(!e.IsRepeat)Build(OptimizePage);return;
            }
            if(Keyboard.Modifiers==ModifierKeys.Control && e.Key>=Key.D1 && e.Key<=Key.D9){
                int i=e.Key-Key.D1;
                e.Handled=true;Build(shortcuts[i]);return;
            }
            if(e.Key==Key.F11 || expanded && e.Key==Key.Escape){
                e.Handled=true;TogglePreview();return;
            }
            if(e.Key==Key.S && Keyboard.Modifiers==ModifierKeys.Control && save.IsEnabled){
                e.Handled=true;save.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }
        };
        Closing+=delegate(object sender,System.ComponentModel.CancelEventArgs args) {
            if(libraryBusy||saving){args.Cancel=true;return;}
            if(!showcase && Dirty && !ConfirmStudio("放弃本次修改？","未保存的外观、配色、托盘设置和轮换计划将丢失。已存入「我的主题」的副本会保留。","放弃修改","继续编辑"))
                args.Cancel=true;
        };
        if(!showcase)InstallDrop();
        Build(0);
    }
    void RememberSelection(Opt current){
        activeLibraryId=current.LibraryId;
        selectedSnapshot=activeLibraryId!=null?Copy(current):null;
    }
    bool ChangedReference{
        get{
            string selected=CurrentLibraryId;
            if(selected==initial.LibraryId)return false;
            // Returning to an identical preset explicitly removes the saved
            // name. A deleted library entry alone is not an appearance edit.
            return selected!=null||Array.Exists(entries,item=>item.Id==initial.LibraryId);
        }
    }
    bool ThemeChanged {get{return !o.SameAs(initial,false);}}
    bool TaskSettingsChanged {get{return o.TaskOverview!=initial.TaskOverview || o.TaskAlerts!=initial.TaskAlerts;}}
    bool LookSettingsChanged {get{return !o.SameLocalLook(initial);}}
    bool VisualChanges {get{return colors.Dirty || ThemeChanged || LookSettingsChanged;}}
    bool Dirty {get{return VisualChanges || TaskSettingsChanged || ChangedReference || AutomationDirty;}}
    void Commit(){
        if(showcase||libraryBusy||comparing||saving)return;
        saving=true;
        try{SaveAndContinue();}
        finally{saving=false;}
    }
    void SaveAndContinue(){
        bool appearance=ThemeChanged||ChangedReference||store.RecoveryPending||AutomationDirty;
        o.LibraryId=CurrentLibraryId;
        bool writing=appearance||TaskSettingsChanged||LookSettingsChanged;
        if(writing)store.EnsureCurrent();
        string before=store.RecoveryPending?null:store.RevisionStamp;
        // A successful palette write can precede a locked wallpaper file.
        // Carry its undo token only through that retry, never to a new edit.
        ColorsSaved=pendingPaletteToken!=null;
        if(colors.Dirty){
            string prior=colors.CommittedUndoToken;
            CommitClientColors();
            if(prior!=colors.CommittedUndoToken)pendingPaletteToken=colors.CommittedUndoToken;
        }
        try {
            if(appearance)SaveAutomation();
            else {
                // Tray preferences must not rewrite theme visits or history.
                o.LocalPlan=initial.LocalPlan;
                if(writing)store.Save(o);
            }
        }
        catch(Exception e) {
            if(ColorsSaved){
                if(pendingPaletteToken!=null)store.RecordRevision(null,pendingPaletteToken);
                throw new IOException("Codex 外观已保存，龙娘设置未保存。可在客户端配色中恢复上次配色。"+e.Message,e);
            }
            throw;
        }
        if(writing||pendingPaletteToken!=null)store.RecordRevision(writing?before:null,pendingPaletteToken);
        pendingPaletteToken=null;
        // Save normalizes paths and writes the packed history. Rebind to that
        // exact baseline, keeping the live tray independent of the next draft.
        Result=Copy(o);
        initial=Copy(o);
        RememberSelection(o);
        string project=projectSelection;
        ResetAutomation();
        projectSelection=project;
        retryApply=false;
        try{
            if(ApplySaved!=null)ApplySaved(Copy(o));
            LibraryRulesRemoved=false;
        }
        catch(Exception e){
            retryApply=true;
            throw new IOException("设置已保存，托盘应用失败。请再次点击保存重试。"+e.Message,e);
        }
        finally{
            // Keep the active result page, search selection and scroll position
            // intact. Other pages can have controls bound to the previous plan.
            if(page==0&&!expanded&&Searching){UpdateSelection();Refresh();}
            else Build(page);
        }
        LibraryStatus(offline?"已保存 · 退出旧托盘后从新版启动生效":
            ColorsSaved?"已保存并同步配色 · 可继续调整":"已保存并应用 · 可继续调整");
    }
    Opt Copy(Opt v){return v.Copy();}
    // Loading an appearance cannot opt this computer into session monitoring
    // or revoke a local choice the user just made in this draft.
    Opt WithLocalTaskOptions(Opt value){
        value.TaskOverview=o.TaskOverview;
        value.TaskAlerts=o.TaskAlerts;
        value.LocalFrom(o);
        value.DarkStudio=o.DarkStudio;
        return value;
    }
    TextBlock Text(string s,double size=13,bool quiet=false){
        return new TextBlock{Text=s,Foreground=quiet?muted:ink,FontSize=size,TextWrapping=TextWrapping.Wrap,
            Margin=new Thickness(0,4,0,6),FontWeight=size>=16?FontWeights.SemiBold:FontWeights.Normal};
    }
    Button Btn(string label,Action action,bool primary=false){
        var b=new Button{Content=label,BorderThickness=new Thickness(0),Cursor=Cursors.Hand,Margin=new Thickness(0,4,6,4),Padding=new Thickness(13,9,13,9),
            Background=primary?accent:soft,Foreground=primary?(SystemParameters.HighContrast?SystemColors.HighlightTextBrush:Brushes.White):ink,VerticalContentAlignment=VerticalAlignment.Center,HorizontalContentAlignment=HorizontalAlignment.Center};
        b.Click+=delegate{try{action();}catch(Exception e){LibraryStatus(e.Message,true);}};
        return b;
    }
    static void Add(DockPanel parent,UIElement el,Dock dock){DockPanel.SetDock(el,dock);parent.Children.Add(el);}
    void Row(params UIElement[] elements){var row=new WrapPanel();foreach(var el in elements)row.Children.Add(el);settings.Children.Add(row);}
    void Note(string label){settings.Children.Add(Text(label,12,true));}
    void Heading(string label){
        var row=new DockPanel{Margin=new Thickness(0,settings.Children.Count==0?3:17,5,7)};
        var h=Text(label,15);h.FontWeight=FontWeights.SemiBold;h.Margin=new Thickness(0,0,13,0);
        Add(row,h,Dock.Left);
        row.Children.Add(new Border{Height=1,Background=edge});
        settings.Children.Add(row);
    }
    CheckBox Flag(string name,bool value,Action<bool> set,bool rebuild=false){
        var b=new CheckBox{Content=name,IsChecked=value,Foreground=ink,Margin=new Thickness(0,9,0,8),VerticalContentAlignment=VerticalAlignment.Center};
        b.Click+=delegate{comparing=false;set(b.IsChecked==true);if(rebuild)Build(page);else Refresh();};settings.Children.Add(b);
        return b;
    }
    Slider Range(string label,int val,int min,int max,Action<int> set,string unit="%",int step=1){
        var r=new DockPanel{Margin=new Thickness(0,5,0,0)};
        var n=Text(val+unit,13,true);n.Foreground=link;n.FontWeight=FontWeights.SemiBold;
        n.FontFamily=new FontFamily("Segoe UI, Microsoft YaHei UI");n.Margin=new Thickness(8,3,8,3);
        var number=new Border{Child=n,CornerRadius=new CornerRadius(6),Background=tint,Margin=new Thickness(0,0,2,2)};
        Add(r,number,Dock.Right);r.Children.Add(Text(label));settings.Children.Add(r);
        var bar=new Slider{Margin=new Thickness(0,0,1,3),Minimum=min,Maximum=max,Value=val,TickFrequency=step,SmallChange=step,LargeChange=step*5,IsSnapToTickEnabled=true,IsMoveToPointEnabled=true};
        System.Windows.Automation.AutomationProperties.SetName(bar,label);
        if(label=="缩放"||label=="横向位置"||label=="纵向位置")cropControls[label]=bar;
        bar.ValueChanged+=delegate{n.Text=(int)bar.Value+unit;if(syncingCrop)return;set((int)bar.Value);comparing=false;Refresh();};settings.Children.Add(bar);
        return bar;
    }
    void Pick(string label,string labels,string values,string value,Action<string> set,string scope=null){
        var names=labels.Split('|');var ids=values.Split('|');
        if(label!="")Heading(label);
        var choices=new System.Windows.Controls.Primitives.UniformGrid{Columns=names.Length==5?3:names.Length>=4?2:names.Length,Margin=new Thickness(0,0,0,7)};
        for(int i=0;i<names.Length;i++){
            int k=i;
            var option=Btn(names[k],()=>{set(ids[k]);Build(page);},ids[i]==value);
            if(scope!=null)System.Windows.Automation.AutomationProperties.SetName(option,scope+" · "+names[k]);
            option.Padding=new Thickness(3,8,3,8);
            option.Margin=new Thickness(0,2,4,2);
            if(ids[i]==value){option.FontWeight=FontWeights.SemiBold;option.Foreground=Contrast?SystemColors.HighlightTextBrush:link;option.Background=Contrast?accent:tint;option.BorderBrush=link;option.BorderThickness=new Thickness(1);System.Windows.Automation.AutomationProperties.SetHelpText(option,"已选择");}
            choices.Children.Add(option);
        }
        settings.Children.Add(choices);
    }
    Panel stats;
    readonly System.Collections.Generic.Dictionary<string,Slider> cropControls=new System.Collections.Generic.Dictionary<string,Slider>();
    bool syncingCrop, allowDrag;
    void SyncPicture(){
        var p=preview.Side?o.Sidebar:o;
        syncingCrop=true;
        try{
            foreach(var kv in cropControls)
                kv.Value.Value=kv.Key=="缩放"?p.Zoom:kv.Key=="横向位置"?p.CropX:p.CropY;
        } finally {syncingCrop=false;}
        Refresh();
    }
    void Refresh(){
        SyncRail();
        bool changed=VisualChanges;
        if(!changed)comparing=false;
        preview.Value=DisplayedLook();preview.Palette=comparing?baseline:colors;
        preview.Dark=PreviewDark;
        preview.IsHitTestVisible=allowDrag&&!comparing;
        UpdateSceneCaption();
        preview.InvalidateVisual();
        if(compareButton!=null){
            compareButton.Visibility=changed?Visibility.Visible:Visibility.Collapsed;
            compareButton.Content=comparing?"返回修改":"查看原样";
            compareButton.Background=comparing?tint:soft;compareButton.Foreground=comparing?link:ink;
        }
        if(collectButton!=null)collectButton.IsEnabled=!comparing;
        if(nightToggle!=null)nightToggle.IsEnabled=!comparing;
        if(inspector!=null)inspector.IsEnabled=!comparing;
        undo.IsEnabled=changed||TaskSettingsChanged||ChangedReference||AutomationDirty;save.IsEnabled=!comparing&&!showcase&&(undo.IsEnabled||store.RecoveryPending||retryApply);
        UpdateMovieButton();
        UpdateContrast();
        SyncCrown();
        state.Text=showcase?status():store.RecoveryPending?"配置曾损坏，保存将保留损坏原件":colors.Dirty?PendingAppearance:(changed||AutomationDirty)?"有未保存的修改":status().Split('\n')[0];
        if(!changed&&ChangedReference&&!store.RecoveryPending)state.Text=CurrentLibraryId==null?
            "外观相同，保存后将取消与主题副本的关联。":"外观相同，保存后将记住所选主题名称。";
        if(!changed&&TaskSettingsChanged&&!store.RecoveryPending&&!showcase)state.Text=AutomationDirty||ChangedReference?
            "有未保存的修改":"托盘设置已修改，保存后生效。";
        if(offline&&(changed||TaskSettingsChanged)&&!colors.Dirty)state.Text="保存后完全退出旧托盘和 Codex，再从新版启动。";
        if(comparing)state.Text="正在查看原样，返回修改后可继续编辑。";
        RefreshLive();
        state.ToolTip=state.Text;
        state.Foreground=changed||TaskSettingsChanged?link:muted;
        if(stats==null)return;
        var v=preview.Value;
        ((TextBlock)stats.Children[0]).Text="壁纸   "+(v.Enabled && !v.NativeLaunch?v.Strength+"%":"关");
        ((TextBlock)stats.Children[1]).Text="保护   "+(v.Enabled && !v.NativeLaunch?v.Reading+"%":"关");
        ((TextBlock)stats.Children[2]).Text="顶栏   "+(v.TopLight==true?v.Light+"%":"关");
    }
    static readonly int[] JourneyStrength={74,78,73,77,68,73}, JourneyReading={71,70,74,68,74,71},
        JourneyLight={62,64,59,67,60,64}, JourneyCropY={40,38,42,40,38,39};
    static bool IsNativePreset(Opt value){
        return value.NativeLaunch&&!value.Enabled&&value.TopLight==false&&value.SidebarMode=="off"&&value.IntroMode=="off";
    }
    static void LeaveNative(Opt value,string originalIntro){
        if(value.NativeLaunch&&value.IntroMode=="off"){
            if(value.IntroBeforeNative!=null)value.IntroMode=value.IntroBeforeNative;
            else if(IsNativePreset(value)){
                // 4.0.0 stored only "off" after restoring the native preset.
                // Its local appearance history can still recover the user's choice.
                var previous=ThemeAutomation.Unpack(value.LocalPlan).History.Find(h=>!h.Look.NativeLaunch);
                value.IntroMode=previous!=null?previous.Look.IntroMode:
                    String.IsNullOrEmpty(originalIntro)||originalIntro=="off"?"full":originalIntro;
            }
        }
        value.IntroBeforeNative=null;
        value.NativeLaunch=false;
    }
    internal static void ApplyPreset(Opt o,string preset,string originalIntro){
        int art=Array.IndexOf(galleryKeys,preset);
        o.StillWallpaper=false;
        o.DuoFrame=preset=="lunasol";
        o.PortraitFrame=art>=CharacterStart;
        o.Motif="classic";o.PortraitScale=100;
        o.HeaderMotif=o.NavigationMotif=o.ComposerMotif=o.MessageMotif=null;
        o.PixelTrim=preset=="pixel" || preset=="quest" || preset=="bug" || preset=="enter";
        if(preset=="native"){
            if(!IsNativePreset(o))o.IntroBeforeNative=o.IntroMode??originalIntro;
            o.Enabled=false;o.TopLight=false;o.SidebarMode="off";o.IntroMode="off";o.NativeLaunch=true;
        }
        else {
            LeaveNative(o,originalIntro);
            o.Enabled=true;o.TopLight=true;o.Image=preset=="portrait"?DragonContext.PortraitPath:null;
            o.Strength=preset=="portrait"?44:preset=="soft"?24:40;
            o.Crown=preset=="invitation"||preset=="eclipse"?"lunar":preset=="soft"||preset=="eye"?"line":"aurora";
            o.CrownHue=preset=="eclipse"?"glacier":preset=="invitation"?"rose":preset=="eye"||preset=="portrait"?"violet":"dawn";
            o.Reading=preset=="soft"?81:68;o.ReadWidth=58;o.Edge=115;o.Light=preset=="soft"?35:62;
            o.SidebarMode=preset=="soft"?"off":"shared";o.Blur=preset=="portrait"?1:3;
            o.Zoom=100;o.CropX=50;o.CropY=50;o.Contain=false;o.FadeMode="native";
            if(o.SidebarMode=="shared"&&preset!="astra")o.Frost=86;
            if(preset=="eclipse"||preset=="invitation"){
                o.Image=ArtPath(preset);o.SidebarMode="shared";o.Frost=91;
                o.Reading=preset=="eclipse"?60:74;
                o.Strength=preset=="eclipse"?54:45;
                o.Blur=0;o.CropY=preset=="eclipse"?38:16;
                o.Light=preset=="eclipse"?36:54;
            }
            if(o.PortraitFrame){
                o.Image=ArtPath(preset);o.Blur=0;o.CropX=82;o.CropY=36;
                o.SidebarMode="shared";o.Frost=90;
                o.Strength=preset=="desk"?64:preset=="manga"?60:preset=="pair"||preset=="tide"?68:72;
                o.Reading=70;o.ReadWidth=48;
                o.Crown=preset=="codex"||preset=="tide"?"lunar":
                    preset=="white"||preset=="manga"||preset=="pixel"?"line":"aurora";
                o.CrownHue=preset=="desk"||preset=="pixel"?"violet":
                    preset=="pair"||preset=="manga"?"rose":preset=="pencil"?"dawn":"glacier";
                o.WorkspaceStyle="full";o.StyleMessages=o.StyleComposer=o.StyleNavigation=true;
                if(art>=StoriesStart){
                    ApplyStory(o,art-StoriesStart);
                }else if(art>=JourneyStart){
                    int journey=art-JourneyStart;
                    o.Motif=StudioMotifs.JourneyMotifs[journey];
                    o.CrownHue=StudioMotifs.JourneyHues[journey];
                    o.Crown=StudioMotifs.JourneyCrowns[journey];
                    o.Strength=JourneyStrength[journey];o.Reading=JourneyReading[journey];
                    o.Light=JourneyLight[journey];o.CropY=JourneyCropY[journey];
                    o.PortraitScale=preset=="coast"?80:preset=="shuttle"?83:100;
                    o.Frost=94;
                }else if(art>=SeasonsStart){
                    var season=art-SeasonsStart;
                    o.Motif=StudioMotifs.Keys[season+1];
                    o.CrownHue=StudioMotifs.SeasonHues[season];
                    o.Crown=StudioMotifs.SeasonCrowns[season];
                    o.Strength=new[]{70,76,71,74}[season];
                    o.Reading=new[]{72,67,73,70}[season];
                    o.Light=new[]{68,72,62,66}[season];
                    o.CropY=new[]{34,40,36,38}[season];
                    o.Frost=94;
                }
            }
            if(preset=="astra"){
                o.Image=DragonContext.AstraPath;o.Blur=0;o.CropY=0;o.SidebarMode="orbit";o.OrbitOpacity=62;
                o.Strength=48;o.Reading=55;o.ReadWidth=52;
            }else if(preset=="lunasol"){
                o.Image=DragonContext.LunaSolPath;
                o.Strength=68;o.Reading=79;o.ReadWidth=48;o.Frost=94;
                o.Blur=0;o.CropY=32;o.FadeMode="auto";o.FadeColor="#FFAB20";
                o.Crown="syzygy";o.CrownHue="duet";o.Motif="duet";o.Light=58;
                o.WorkspaceStyle="full";o.StyleMessages=o.StyleComposer=o.StyleNavigation=true;
                o.FocusFade=true;o.DecorIntensity=86;
            }
            FollowPresetSidebar(o,preset);
        }
    }
    void ResetVisual(string preset){
        if(preset==selectedTheme && activeLibraryId==null)return;
        int previous=Array.IndexOf(galleryKeys,selectedTheme);
        var next=Copy(o);
        ApplyPreset(next,preset,initial.IntroMode);
        if(next.Enabled && next.Image!=null)ThemeFile.Validate(next.Image);
        string old=o.Image;
        activeLibraryId=null;selectedSnapshot=null;
        o=next;
        o.LibraryId=null;
        if(ThemeFile.SameAsset(old??DragonContext.StillPath,o.Image??DragonContext.StillPath))o.Image=old;
        else if(ThemeFile.SameAsset(initial.Image??DragonContext.StillPath,o.Image??DragonContext.StillPath))o.Image=initial.Image;
        comparing=false;
        UpdateSelection();
        int current=Array.IndexOf(galleryKeys,selectedTheme);
        if(previous>=0 && galleryChecks[previous]!=null)galleryChecks[previous](false);
        if(current>=0 && galleryChecks[current]!=null)galleryChecks[current](true);
        if(showLibrary)RefreshGallery();
        Refresh();
    }
    string SelectedTheme(){
        if(IsNativePreset(o))return "native";
        if(!o.Enabled||o.NativeLaunch)return "";
        int known=o.FollowSidebar?CoverIndexFor(o):-1;
        foreach(string name in galleryKeys){
            if(known>=0&&galleryKeys[known]!=name)continue;
            var expected=Copy(o);
            ApplyPreset(expected,name,initial.IntroMode);
            if(name=="astra"&&o.Strength==40&&o.Reading==68&&o.ReadWidth==58){
                expected.Strength=40;expected.Reading=68;expected.ReadWidth=58;
            }
            if(expected.SidebarMode!=o.SidebarMode||expected.Strength!=o.Strength||expected.Motif!=o.Motif||expected.CrownHue!=o.CrownHue)continue;
            if(!ThemeFile.SameAsset(o.Image??DragonContext.StillPath,expected.Image??DragonContext.StillPath))continue;
            expected.Image=o.Image;
            if(expected.SidebarMode!="shared")expected.Frost=o.Frost;
            if(expected.SameAs(o))return name;
        }
        return "";
    }
    string selectedTheme;
    internal void Build(int index){
        if(libraryBusy)return;
        if(index!=3)browseCrown=false;
        var oldFocus=Keyboard.FocusedElement as Control;
        string focusName=FocusName(oldFocus);
        if(index!=page)expanded=false;
        if(preview!=null){preview.StopMovie();preview.StopFlash();}
        contrastReadout=null;movieButton=null;
        comparing=retainComparison;cropControls.Clear();
        double offset=index==page && inspector!=null ? inspector.VerticalOffset:0;
        page=index;
        FrameLayout(index,offset);
        allowDrag=preview.IsHitTestVisible;
        if(expanded||browseCrown||page==OptimizePage){
            // The inspector is hidden while comparing the full workspace.
        } else if(page==0){
            RefreshGallery();
        } else if(page==7){
            BuildColors();
        } else if(page==10){
            MixingSettings();
        } else if(page==9){
            AutomationSettings();
        } else if(page==8){
            WorkspaceSettings();
        } else if(page==1){
            Flag("聊天壁纸",o.Enabled,v=>o.Enabled=v,true);
            if(o.Enabled){
            AddPairButton();
            if(o.NativeLaunch)Note("已强制使用原生入口。请在「启动设置」中关闭该选项以使用壁纸。");
            Range("正文阅读保护",o.Reading,0,100,v=>o.Reading=v);
            Range("保护区域宽度",o.ReadWidth,30,90,v=>o.ReadWidth=v);
            Picture(o);
            }else Note("打开后可选择壁纸、调整构图和阅读保护。");
        } else if(page==2){
            if(o.NativeLaunch)Note("当前使用官方入口。请先在启动设置关闭此选项，再从龙娘版重新启动客户端。");
            SidebarFilmShelf();
            if(o.SidebarMode=="shared"||o.SidebarMode=="independent")Range("侧栏柔化",o.Frost,0,100,v=>o.Frost=v);
            if(o.SidebarMode=="orbit"){
                Range("星轨可见度",o.OrbitOpacity,10,100,v=>o.OrbitOpacity=v);
                Note("随侧栏宽度自动构图。搭配《Astra · 星轨》时同步变换光环，也可单独播放。此处显示静态预览。");
            }
            if(o.SidebarMode=="art"){
                Note("插画固定在项目列表下方，滚动时保持原位。");
                Range("插画可见度",o.ArtOpacity,10,85,v=>o.ArtOpacity=v);
                Range("紫瞳特写",o.ArtScale,120,250,v=>o.ArtScale=v);
            }
            if(o.SidebarMode=="independent"){Flag("显示独立壁纸",o.Sidebar.Enabled,v=>{o.FollowSidebar=false;o.Sidebar.Enabled=v;},true);if(o.Sidebar.Enabled)Picture(o.Sidebar);}
            if(o.SidebarMode=="shared"&&!o.Enabled)Note("启用聊天壁纸后才能使用全景共享。");
            Note("悬浮侧栏保留纯净磨砂效果。");
        } else if(page==3){
            CrownSettings();
        } else if(page==4){
            Pick("启动片头",String.Join("|",IntroFilms.Labels),String.Join("|",IntroFilms.Keys),
                IntroFilms.Choice(o),v=>IntroFilms.Choose(o,v));
            if(o.IntroMode=="full"){
                Note((o.FirstLight?"First Light":"Genesis III")+"  ·  11.5 秒  ·  英文配音。按 Esc 跳过。");
                if(!IntroFilms.Available(o.FirstLight))Note("影片或分轨缺失，请完整解压运行包。");
                else if(!SystemParameters.ClientAreaAnimation)Note("系统已关闭动画，当前使用静帧并静音。");
                else Note("每次播放完整片头，离开工作区后 12 秒内可续播。");
                Pick("音轨","全部|音乐与音效|静音","all|music|mute",o.AudioMode,v=>o.AudioMode=v);
                if(o.AudioMode!="mute"){
                    Range("背景音乐",o.Music,0,100,v=>o.Music=v);
                    if(o.AudioMode=="all")Range("角色声音",o.Voice,0,100,v=>o.Voice=v);
                    Range("电影音效",o.Effects,0,100,v=>o.Effects=v);
                }
            }else {
                if(o.RemovedIntroMode)Note("旧版短片与静态选项已移除，启动片头已关闭。可重新选择一部影片。");
                Note("启动时不播放。「预览」仅播放一次《"+IntroFilms.Title(o.FirstLight)+"》。");
                Row(Btn("恢复电影片头",()=>{IntroFilms.Choose(o,o.FirstLight?"firstlight":"full");Build(4);}));
            }
        } else if(page==5){
            Heading("启动偏好");
            Flag("始终使用官方入口",o.NativeLaunch,v=>{
                if(!v)LeaveNative(o,initial.IntroMode);
                else {o.NativeLaunch=true;o.IntroBeforeNative=o.IntroMode=="off"?"off":null;}
            },true);
            Note(o.NativeLaunch?"已暂停页面壁纸，保留已保存的构图与配色。":o.NeedsSession?"启用壁纸时通过 Windows 应用执行别名启动。若身份校验失败，将改用官方入口。":"当前未使用页面壁纸，将从官方入口启动。");
            Flag("自动修复任务栏图标",o.RepairIcon,v=>o.RepairIcon=v);
            Note("仅在客户端窗口缺少图标关联时修复。");
            Heading("桌面与托盘");
            if(!showcase)Row(Btn("创建桌面启动入口",()=>{Launcher.Create();LibraryStatus("已创建「Codex · 龙娘版」和「龙娘外观中心」。");}));
            if(TrayCheck!=null){
                var hint=Text(TrayCheck(false),12,true);settings.Children.Add(hint);
                Row(Btn("刷新龙娘托盘图标",()=>hint.Text=TrayCheck(true)),
                    Btn("任务栏设置",()=>System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ms-settings:taskbar"){UseShellExecute=true})));
            }
            Note("双击龙娘图标启动或唤回客户端。右键可设置登录后驻留。");
            Note(o.IntroMode=="off"?"启动片头已关闭。":"从龙娘入口启动或唤回时播放片头。");
            Row(Btn("片头与声音",()=>Build(4)));
            Heading("连接状态");
            Note(status().Split('\n')[0]);
            Row(Btn("查看诊断",()=>Build(6)));
        } else {
            var info=status().Split('\n');
            Heading("最近一次片头");
            Note(o.IntroMode=="off"?"启动片头已关闭。可在「片头与声音」重新开启。":info.Length>1?info[1]:"等待下次启动 Codex");
            if(TrayCheck!=null){
                var hint=Text(TrayCheck(false),12,true);settings.Children.Add(hint);
                Row(Btn("刷新龙娘托盘图标",()=>hint.Text=TrayCheck(true)),Btn("片头与声音",()=>Build(4)));
            }
            Note(VideoIntro.LastStats);
            Heading("运行状态");
            Row(CommandButton("\uE9D2","优化中心",()=>Build(OptimizePage)),CommandButton("\uE73E","主题体检",OpenThemeHealth));
            using(var process=System.Diagnostics.Process.GetCurrentProcess())Note("工作集 "+(process.WorkingSet64/1048576)+" MB   ·   WPF 渲染等级 "+(RenderCapability.Tier>>16)+" / 2");
            Note(IntroFilms.Available(false)&&IntroFilms.Available(true)&&File.Exists(DragonContext.PortraitPath)&&File.Exists(DragonContext.StillPath)?"两部片头与分轨齐全":"片头素材缺失");
            var live=store.ReadMetrics();
            if(!showcase&&live.PaintCount>0)Note("最近页面布局 "+live.ChatWidth+" × "+live.ChatHeight+"   ·   "+live.RenderMs+" ms   ·   已同步 "+live.PaintCount+" 次");
            Note(DragonFinish.Economy(o)?"节能中，保留静态插画。":"精细模式，窗口隐藏时暂停动效。");
            Heading("外观备份");Note(store.BackupStatus);
            if(store.HasBackup)Row(Btn("载入上次设置",()=>{o=WithLocalTaskOptions(store.ReadBackup());RememberSelection(o);Build(0);}));
            Heading("壁纸缓存");Note(store.CleanCache(initial,o,false));
            if(!showcase)Row(Btn("清理闲置图片",()=>{if(ConfirmStudio("清理闲置图片？","仅清理未使用的本地壁纸缓存。收藏、保存历史与导入原件将保留。","清理缓存","取消")){var report=store.CleanCache(initial,o,true);Build(6);LibraryStatus(report);}}));
            Heading("Codex Dragon  "+typeof(DragonStudio).Assembly.GetName().Version.ToString(3));Note("退出工具可停止窗口装饰。保存到 Codex 的颜色会保留。");
        }
        Refresh();
        if(!String.IsNullOrEmpty(focusName) && IsLoaded){
            var root=Content;int generation=layoutVersion;
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded,new Action(()=>{
                if(generation!=layoutVersion||Content!=root||!IsActive)return;
                RestoreFocus((DependencyObject)root,focusName);
            }));
        }
    }
    static string FocusName(Control item){
        if(item==null)return null;
        var name=System.Windows.Automation.AutomationProperties.GetName(item);
        if(!String.IsNullOrEmpty(name))return name;
        var content=item as ContentControl;
        return content==null?null:content.Content as string;
    }
    static bool RestoreFocus(DependencyObject item,string name){
        var c=item as Control;
        if(c!=null && c.IsVisible && c.IsEnabled && c.Focusable && FocusName(c)==name && c.Focus())return true;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(item);i++)
            if(RestoreFocus(VisualTreeHelper.GetChild(item,i),name))return true;
        return false;
    }
    void SetArtwork(Pic pic,string file,bool duo=false){
        if(file!=null)ThemeFile.Validate(file);
        pic.Image=file;
        if(pic==o){
            o.PortraitFrame=false;o.DuoFrame=duo;o.StillWallpaper=false;
            if(o.FollowSidebar)FollowPresetSidebar(o,ThemeTones.Identify(file));
        }else o.FollowSidebar=false;
        if(ThemeFile.IsMovie(file)){
            pic.Blur=0;pic.Zoom=100;pic.CropX=50;pic.CropY=duo?32:0;pic.Contain=false;
        }
        Build(page);
    }
    void Picture(Pic pic){
        Heading("壁纸与构图");
        Row(Btn("选择壁纸",()=>{
            var dlg=new OpenFileDialog{Filter="壁纸|*.png;*.jpg;*.jpeg;*.mp4|动态壁纸（带 JPEG 封面的 H.264）|*.mp4|图片|*.png;*.jpg;*.jpeg"};
            if(dlg.ShowDialog(this)==true)SetArtwork(pic,dlg.FileName);
        }),Btn("紫瞳",()=>SetArtwork(pic,null)),Btn("原画",()=>SetArtwork(pic,DragonContext.PortraitPath)));
        if(pic==o){
            var astra=Btn("星轨 · 动态壁纸",()=>SetArtwork(pic,DragonContext.AstraPath));
            var duo=Btn("日月背靠背",()=>SetArtwork(pic,DragonContext.LunaSolPath,true));
            astra.IsEnabled=File.Exists(DragonContext.AstraPath);
            duo.IsEnabled=File.Exists(DragonContext.LunaSolPath);
            astra.ToolTip="只换壁纸 · Astra · 16 秒";
            duo.ToolTip="只换壁纸 · Luna 与 Sol · 8 秒。整套搭配见主题总览。";
            Row(duo,astra);
        }
        string originalName=Path.GetFileName(pic.Image??DragonContext.StillPath);
        int film=pic==o?-1:SidebarFilmIndex(pic.Image);
        var filename=Text(film>=0?sideNames[film]+"  ·  12 秒":originalName,12,true);
        filename.TextWrapping=TextWrapping.NoWrap;filename.TextTrimming=TextTrimming.CharacterEllipsis;
        filename.ToolTip=originalName;settings.Children.Add(filename);
        Range("可见度",pic.Strength,0,100,v=>pic.Strength=v);
        Range("模糊",pic.Blur,0,16,v=>pic.Blur=v," px");
        if(pic==o)PortraitChoices();
        if(pic!=o||!framedPreview){
            if(pic==o&&o.PortraitFrame&&!ThemeFile.IsMovie(pic.Image))Note("当前尺寸或图片比例适合全景，以下调整只影响全景。");
            Range("缩放",pic.Zoom,100,250,v=>pic.Zoom=v);
            Range("横向位置",pic.CropX,0,100,v=>pic.CropX=v);
            Range("纵向位置",pic.CropY,0,100,v=>pic.CropY=v);
            if(o.SidebarMode!="shared"&&(pic!=o||!o.DuoFrame))Flag("完整显示图片",pic.Contain,v=>pic.Contain=v);
        }
        Pick("边缘颜色","跟随客户端|自动取色|自定义","native|auto|custom",pic.FadeMode,v=>pic.FadeMode=v);
        if(pic.FadeMode=="custom")Row(Btn(pic.FadeColor,()=>{using(var picker=new System.Windows.Forms.ColorDialog()){
            picker.Color=System.Drawing.ColorTranslator.FromHtml(pic.FadeColor);
            if(picker.ShowDialog()==System.Windows.Forms.DialogResult.OK){pic.FadeColor=String.Format("#{0:X2}{1:X2}{2:X2}",picker.Color.R,picker.Color.G,picker.Color.B);Build(page);}
        }}));
        Row(Btn("构图复位",()=>{if(pic==o){o.PortraitFrame=false;o.DuoFrame=false;}pic.CropX=pic.CropY=50;pic.Zoom=100;Build(page);}));
    }
}
