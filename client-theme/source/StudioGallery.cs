using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Animation;
using Opt = ChatWallpaper.Options;
using Entry = ThemeLibrary.Entry;

sealed partial class DragonStudio
{
    const int CharacterStart=7, SpecialStart=11, SeasonsStart=15, JourneyStart=19, StoriesStart=25, MomentsStart=30;
    const int DispatchStart=35, LandscapeStart=43;
    static readonly string[] characterNames={"Astra","ChatGPT","Codex","Duo","Astra","Codex","Astra","ChatGPT","Astra","Codex","ChatGPT","Astra",
        "Astra","Codex","ChatGPT","Codex","GPT Image 2","Astra",
        "Duo","Codex","Astra","Codex","ChatGPT","Astra","Studio","Astra","Codex","Astra",
        "绫 Aya","砚 Yan","霓 Nia","皮普 Pip","Iris","墨绛","澪","Volt",
        "玻璃折光","云上藏书","机械星图","彩色花窗","建筑光影","纸雕山水","抽象织物","极简太空"};
    static readonly double[] focalY={.39,.34,.53,.47,.44,.45,.43,.36,.40,.48,.36,.31,.43,.45,.41,.50,.43,.36,
        .43,.39,.36,.48,.32,.49,.39,.28,.40,.30,
        .36,.39,.32,.415,.35,.42,.34,.46,
        .47,.43,.43,.445,.67,.39,.55,.43};
    static readonly string[] artStyles={"朱红漫画","彩铅水彩","复古像素","蓝白版画"};
    static readonly string[] galleryKeys={"astra","lunasol","invitation","eclipse","portrait","eye","soft","desk","white","codex","pair","manga","pencil","pixel","tide",
        "bloom","rain","maple","snow","coast","radio","mint","shuttle","press","kite",
        "pudding","whale","friday","bug","soda","cat","office","enter","quest","roof",
        "bell","sumi","pop","wick","relay","seal","echo","volt",
        "prism","folio","orrery","rosette","arcade","karst","loom","orbit"};
    static readonly string[] galleryNames={"Astra · 星轨","日月背靠背","月下邀约","静夜观星","龙娘原画","紫瞳余像","轻雾阅读","晨间调试","纸飞机回信","午夜编译","构建成功","朱红回车","小鸭调试","像素终端","蓝海龙吟",
        "樱下提交","听雨终端","枫色来信","初雪联调","海风编译","深夜电台","薄荷缓存","月面漫游","油墨工坊","风筝信号",
        "深夜便利店","云端列车","星期五下班","BUG 捕获计划","夏日弹珠汽水","猫与键盘","龙娘事务所","无限回车","像素冒险家","黄昏天台",
        "铃响一刻","风过砚池","拆开彩蛋","借一盏灯","破晓速递","朱印校样","潮声译馆","光栅突围",
        "棱镜午后","云端书库","黄铜星历","夜开花窗","正午回廊","千层青岚","经纬回声","寂静引力"};
    static readonly string[] galleryHints={"动态壁纸与侧栏星盘同步","Luna 与 Sol，月白与朱红交映","新月下的近景人像","低照度天文台全景","柔焦人像","紫瞳全景","柔化背景，关闭侧栏装饰",
        "Astra 在晨光中调试，清透雾紫","ChatGPT 白龙娘捎来的薄荷色回信","Codex 小白龙守着深蓝终端","Astra 和 Codex 庆祝编译完成，暮色蔷薇",
        "Astra 按下回车，朱红与黑白网点","Codex 和她的调试小鸭，柔和彩铅","Astra 的复古终端，午夜像素画","ChatGPT 与白龙，蓝白木版画",
        "春 · Astra，樱花与轻柔粉霞","夏 · Codex 小白龙，雨滴与青色涟漪","秋 · ChatGPT 大白龙，枫叶与暖琥珀","冬 · Astra，初雪与冰晶",
        "Astra 与叼着车票的海鸥，海边电车","Codex 戴上耳机，守候深夜的电台","ChatGPT 白龙娘在咖啡馆喝薄荷苏打",
        "Codex 小白龙与倒挂的失重小鸭，月球探险","GPT Image 2 黑龙娘的金鱼版画工坊","Astra 放飞燕子风筝，晴空下的纸鸢",
        "最后一份布丁，被 Codex 抢先拿走了。","Codex 隔着车窗，遇见云海中的鲸鱼。","Astra 合上电脑，周末从这一刻开始。",
        "Codex 追着一只逃出屏幕的像素虫。","ChatGPT 刚打开瓶盖，夏天就冒了出来。","Astra 的键盘成了猫咪的午睡垫。",
        "龙娘们各忙各的，午后的事务所热闹起来。","越过巨大的键帽，在城市上空按下回车。","Codex 提灯探索代码地下城。","天台的晚风为 Astra 捎来一架纸飞机。",
        "绫接起老电话，听筒里传来明天的铃声。","砚刚落笔，墨燕就乘风飞出了纸面。",
        "霓戴上耳机，藏在尾奏里的彩蛋响了。","皮普借来一盏灯，飞蛾却停在了她的鼻尖。",
        "飞行信使 Iris 在云上追到了第一封回信。","墨绛推了推眼镜，错字竟化作一尾小龙。",
        "澪贴近海螺，听见了水母的问候。","调试员 Volt 发现了逃跑的蓝色甲虫。",
        "午后的光穿过玻璃，折成一叠冰蓝和浅紫。","积云翻过书脊，藏书塔又高了一层。",
        "黄铜齿轮转过一格，星图上的夜空向西移去。","暮色落下，窗上的花才一瓣瓣亮起来。",
        "穿过陶土色的拱门，台阶尽头是海。","松枝探出纸峰，铜色的太阳浮上云海。",
        "珊瑚红与莓紫的丝线在暗处交织。","探测器越过行星背面，遇见一线琥珀色的光。"};
    // Preserve release order for rotation and keep the latest set independent
    // of card positions and the number of cards that fit on a page.
    static readonly string[] newArtworkKeys={"bell","sumi","pop","wick","prism","folio","orrery","rosette"};
    static readonly string[] editionKeys=new[]{"relay","seal","echo","volt","arcade","karst","loom","orbit"}
        .Concat(newArtworkKeys).ToArray();
    static readonly string[] assetKeys=new[]{"eye","portrait","astra","eclipse","invitation","desk","white","codex","pair","manga","pencil","pixel","tide",
        "bloom","rain","maple","snow","coast","radio","mint","shuttle","press","kite",
        "pudding","whale","friday","bug","soda","cat","office","enter","quest","roof","lunasol"}
        .Concat(editionKeys).ToArray();
    static readonly int[] thumbnailIndex=Array.ConvertAll(galleryKeys,key=>Array.IndexOf(assetKeys,key=="soft"?"eye":key));
    static readonly int welcomeIndex=Array.IndexOf(galleryKeys,"lunasol");
    static int MotionSeconds(string key){return key=="lunasol"?8:key=="astra"?16:0;}
    static string GalleryRole(int index){
        if(index<0)return "Codex Dragon";
        if(galleryKeys[index]=="lunasol")return "Luna × Sol";
        return index<CharacterStart?"Astra":characterNames[index-CharacterStart];
    }
    readonly BitmapSource[] thumbnails=new BitmapSource[assetKeys.Length];
    internal static string ArtPath(string key){
        return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"assets","astra-"+key+".png");
    }
    static BitmapSource DecodeThumb(Stream stream,int width){
        var source=new BitmapImage();
        source.BeginInit();source.CacheOption=BitmapCacheOption.OnLoad;
        source.StreamSource=stream;source.DecodePixelWidth=width;source.EndInit();
        source.Freeze();return source;
    }
    readonly BitmapSource[] featureArt=new BitmapSource[assetKeys.Length];
    // Keep large cover images bounded while browsing all collections.
    readonly System.Collections.Generic.List<int> recentCovers=new System.Collections.Generic.List<int>(4);
    readonly System.Collections.Generic.List<int> recentTiles=new System.Collections.Generic.List<int>(9);
    void RememberCover(int index,bool full){
        var recent=full?recentCovers:recentTiles;
        int capacity=full?3:2*PerPage;
        if(recent.Count>0&&recent[0]==index)return;
        recent.Remove(index);recent.Insert(0,index);
        if(recent.Count>capacity){
            (full?featureArt:thumbnails)[recent[capacity]]=null;
            recent.RemoveAt(capacity);
        }
    }
    static string GalleryAsset(int i){
        switch(assetKeys[i]){
            case "astra":return DragonContext.AstraPath;
            case "lunasol":return DragonContext.LunaSolPath;
            case "eye":return DragonContext.StillPath;
            case "portrait":return DragonContext.PortraitPath;
            default:return ArtPath(assetKeys[i]);
        }
    }
    int CoverIndex(int selected){
        return selected>=0 ? selected : CoverIndexFor(o);
    }
    static int CollectionFor(int index){
        if(index>=LandscapeStart)return LandscapeStart;
        if(index>=DispatchStart)return DispatchStart;
        if(index>=MomentsStart)return MomentsStart;
        if(index<0||index>=StoriesStart)return StoriesStart;
        if(index>=JourneyStart)return JourneyStart;
        if(index>=SeasonsStart)return SeasonsStart;
        return index>=SpecialStart?SpecialStart:index>=CharacterStart?CharacterStart:0;
    }
    int InitialCollection(){
        int index=WelcomeCover?welcomeIndex:Array.IndexOf(galleryKeys,SelectedTheme());
        if(index<0)index=CoverIndex(index);
        int start=CollectionFor(index);
        seriesPage=Math.Max(0,index-start)/PerPage;
        return start;
    }
    BitmapSource Thumbnail(int i,bool full=false){
        var cache=full?featureArt:thumbnails;
        if(cache[i]!=null){
            RememberCover(i,full);
            return cache[i];
        }
        var path=GalleryAsset(i);
        if(!File.Exists(path))return null;
        try{
            var info=new FileInfo(path);
            var key="dragon."+info.Name+"."+info.Length+".jpg";
            using(var stream=typeof(DragonStudio).Assembly.GetManifestResourceStream(key)??ThemeFile.PreviewStream(path))
                cache[i]=DecodeThumb(stream,full?1280:(assetKeys[i]=="eclipse"||i>=thumbnailIndex[CharacterStart]?640:400));
        }catch(Exception error){
            if(!(error is IOException || error is InvalidDataException || error is FormatException ||
               error is NotSupportedException || error is UnauthorizedAccessException || error is ArgumentException ||
               error is System.Runtime.InteropServices.COMException))throw;
        }
        if(cache[i]!=null)RememberCover(i,full);
        return cache[i];
    }
    static Color ColorOf(string hex){return (Color)ColorConverter.ConvertFromString(hex);}
    static LinearGradientBrush Wash(string a,string b,bool vertical){
        return new LinearGradientBrush(ColorOf(a),ColorOf(b),vertical?90:0);
    }
    static UIElement Spark(double size,Brush brush){
        return new System.Windows.Shapes.Path{Width=size,Height=size,Stretch=Stretch.Fill,Fill=brush,
            Data=Geometry.Parse("M10,0 C11.2,8 12.5,8.9 20,10 C12.5,11.1 11.2,12 10,20 C8.8,12 7.5,11.1 0,10 C7.5,8.9 8.8,8 10,0Z")};
    }
    readonly Action<bool>[] galleryChecks=new Action<bool>[galleryKeys.Length];
    Grid galleryHero;
    StackPanel heroType;
    TextBlock heroTitle,heroSelection;
    ImageBrush heroArt;
    Border heroPlate;
    double heroRatio,heroWidth;
    BitmapSource localArt;
    string localArtKey;
    static BitmapSource ReadLocalArt(string path){
        try{
            ThemeFile.Validate(path);
            using(var stream=ThemeFile.PreviewStream(path)){
                var frame=BitmapDecoder.Create(stream,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None).Frames[0];
                int w=frame.PixelWidth,h=frame.PixelHeight;
                if(w<1 || h<1 || w*(long)h>50000000)return null;
                stream.Position=0;
                var small=new BitmapImage();
                small.BeginInit();small.CacheOption=BitmapCacheOption.OnLoad;
                if(w>=h)small.DecodePixelWidth=Math.Min(w,1280);
                else small.DecodePixelHeight=Math.Min(h,1280);
                small.StreamSource=stream;small.EndInit();small.Freeze();
                return small;
            }
        }catch(Exception){return null;}
    }
    void PrepareLocalArt(){
        // Imported art can be large. Decode one bounded image away from the
        // dispatcher and never let a late completion overwrite a later choice.
        var path=selectedArt<0 && selectedTheme=="" && !o.NativeLaunch && o.Enabled && o.Strength>0?
            (o.Image??DragonContext.StillPath):null;
        if(path==localArtKey)return;
        localArtKey=path;localArt=null;
        if(path==null || Contrast)return;
        var dispatcher=Dispatcher;
        System.Threading.Tasks.Task.Run(()=>ReadLocalArt(path)).ContinueWith(result=>{
            if(!result.IsFaulted && result.Result!=null)dispatcher.BeginInvoke(new Action(()=>{
                if(path!=localArtKey)return;
                localArt=result.Result;
                if(galleryHero!=null)ReframeArtwork();
            }));
        });
    }
    void ReframeArtwork(){
        int index=WelcomeCover?welcomeIndex:selectedArt;
        if(Contrast)return;
        heroPlate.OpacityMask=null;
        if(neutralCover!=null)neutralCover.Visibility=Visibility.Collapsed;
        if(localArt!=null && localArtKey!=null && heroRatio>0){
            double crop=heroRatio*localArt.PixelWidth/localArt.PixelHeight;
            double w=Math.Min(1,1/crop),h=Math.Min(1,crop);
            heroArt.Viewbox=new Rect((1-w)*o.CropX/100,(1-h)*o.CropY/100,w,h);
            heroArt.ImageSource=localArt;heroArt.Opacity=1;
            return;
        }
        int i=index<0?-1:thumbnailIndex[index];
        var source=i<0?null:Thumbnail(i,true);
        if(source==null){
            heroArt.ImageSource=null;
            neutralCover.Visibility=Visibility.Visible;
            return;
        }
        // Aim each crop at the subject, retaining the typography's dark margin.
        string asset=assetKeys[i];
        double width=asset=="portrait"?.975:1;
        double center=index>=CharacterStart?focalY[index-CharacterStart]:asset=="eye"?.44:asset=="invitation"?.38:asset=="portrait"?.36:asset=="eclipse"?.396:.27;
        double part=Math.Min(1,width*heroRatio*source.PixelWidth/source.PixelHeight);
        heroArt.Viewbox=new Rect(0,Math.Max(0,Math.Min(1-part,center-part*.43)),width,part);
        if(asset=="lunasol")DuoCover(heroArt,heroPlate,part,false);
        else if(index>=StoriesStart)StoryFrame(heroArt,heroPlate,index-StoriesStart,part,false);
        if(heroArt.ImageSource!=source){
            bool animate=heroArt.ImageSource!=null&&galleryHero.IsVisible&&SystemParameters.ClientAreaAnimation;
            heroArt.ImageSource=source;
            if(animate)FadeArtwork(heroArt,ImageBrush.OpacityProperty,.52);
        }
        heroArt.Opacity=selectedTheme=="soft"?.58:1;
    }
    UniformGrid galleryGrid;
    DockPanel shelfBar;
    Button savedTab,saveTheme,moreTheme,recentTheme,shuffleTheme,favoriteTheme,showStars;
    int collection=StoriesStart,selectedArt=-1;
    StackPanel pageBar;
    Entry[] entries=new Entry[0];
    string libraryError,activeLibraryId;
    Opt selectedSnapshot;
    bool showLibrary;
    int libraryPage;
    const int PerPage=4;

    Button FilmAction(string icon,string name,Action action,bool light){
        var button=CommandButton(icon,name,action,light);
        button.Margin=new Thickness(0,0,10,0);button.Padding=new Thickness(15,9,15,9);
        if(!Contrast){
            button.Background=light?Wash("#FFF2D2","#F5D69F",true):B("#BF191932");
            button.Foreground=light?B("#261D30"):Brushes.White;
            button.BorderBrush=light?B("#FFF1D7"):B("#67DDD7FF");
            button.BorderThickness=new Thickness(1);
        }
        button.FontWeight=FontWeights.SemiBold;
        return button;
    }
    Grid Hero(){
        var hero=new Grid{ClipToBounds=true,Background=Contrast?Background:B("#14152C")};
        heroArt=new ImageBrush(){Stretch=Stretch.UniformToFill,AlignmentY=AlignmentY.Top};
        if(!Contrast){
            neutralCover=NeutralCover();
            hero.Children.Add(neutralCover);
            hero.Children.Add(heroPlate=new Border{Background=heroArt});
            hero.Children.Add(coverShade=new Border());
            Color baseColor=Background is SolidColorBrush?((SolidColorBrush)Background).Color:ColorOf(o.DarkStudio?"#101121":"#F3F2FA");
            var bottom=new LinearGradientBrush(WithOpacity(baseColor,0),baseColor,90);
            bottom.GradientStops.Add(new GradientStop(WithOpacity(baseColor,0),.82));
            bottom.GradientStops.Add(new GradientStop(WithOpacity(baseColor,o.DarkStudio?(byte)120:(byte)61),.93));
            hero.Children.Add(new Border{Background=bottom});
        }
        var label=new StackPanel{Orientation=Orientation.Horizontal,Height=22};
        eyebrow=Text("",12);eyebrow.FontFamily=new FontFamily("Segoe UI Semibold, Microsoft YaHei UI");
        eyebrow.Margin=new Thickness(1,0,10,0);eyebrow.VerticalAlignment=VerticalAlignment.Center;label.Children.Add(eyebrow);
        label.Children.Add(motif=new Border{Width=103,Height=22});
        heroType=new StackPanel{HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Center};
        heroType.Children.Add(label);
        heroTitle=Text("",54);
        heroTitle.FontWeight=FontWeights.SemiBold;heroTitle.FontFamily=new FontFamily("Georgia, Noto Serif SC, STSong, SimSun");
        heroTitle.Foreground=Contrast?ink:Brushes.White;
        heroTitle.TextWrapping=TextWrapping.NoWrap;heroTitle.TextTrimming=TextTrimming.CharacterEllipsis;
        heroTitle.Margin=new Thickness(-2,3,0,5);
        heroType.Children.Add(heroTitle);
        heroSelection=Text("",14);heroSelection.HorizontalAlignment=HorizontalAlignment.Left;
        heroSelection.TextWrapping=TextWrapping.NoWrap;heroSelection.TextTrimming=TextTrimming.CharacterEllipsis;
        heroSelection.Foreground=Contrast?ink:B("#EBE6FF");
        heroType.Children.Add(heroSelection);
        heroTitle.SizeChanged+=delegate{FitCoverShade(heroWidth);};
        heroSelection.SizeChanged+=delegate{FitCoverShade(heroWidth);};
        var actions=heroActions=new StackPanel{Orientation=Orientation.Horizontal};
        var zoom=heroZoom=FilmAction("\uE740","工作区预览",TogglePreview,true);
        zoom.ToolTip="放大预览  (F11)";AutomationProperties.SetName(zoom,"放大预览");actions.Children.Add(zoom);
        var album=FilmAction("\uEB9F","沉浸画册",OpenGallery,false);
        album.ToolTip="按 F8 欣赏原画。遇到动态壁纸，按空格播放或返回封面。";
        AutomationProperties.SetAcceleratorKey(album,"F8");actions.Children.Add(album);
        favoriteTheme=FilmAction("\uE734","收藏主题",ToggleFavorite,false);
        favoriteTheme.MouseRightButtonUp+=delegate(object sender,MouseButtonEventArgs e){e.Handled=true;OpenFavorites();};
        ToolTipService.SetShowOnDisabled(favoriteTheme,true);actions.Children.Add(favoriteTheme);
        var play=FilmAction("\uE8B2","片头",PlayPreview,false);
        AutomationProperties.SetName(play,"预览片头");
        play.ToolTip="预览启动片头，沿用当前声音设置。单击或按 Esc 跳过。";
        AutomationProperties.SetHelpText(play,"要看动态壁纸，请在沉浸画册中按空格。");
        actions.Children.Add(play);
        if(!showcase){
            var open=FilmAction("\uE7F4",offline?"打开 Codex":"启动客户端",OpenWorkspace,false);
            open.ToolTip=offline?"旧版托盘仍在运行。通过官方入口打开或唤回 Codex。":"使用已保存的设置启动或唤回 Codex";
            actions.Children.Add(open);
        }
        heroType.Children.Add(actions);hero.Children.Add(heroType);
        return hero;
    }
    // Arrow keys move focus without replacing a draft. Enter and Space are
    // left to the button so keyboard and mouse activate exactly the same path.
    void MoveTile(object sender,KeyEventArgs e){
        if(Keyboard.Modifiers!=ModifierKeys.None)return;
        int count=galleryGrid.Children.Count, columns=galleryGrid.Columns;
        int current=galleryGrid.Children.IndexOf(((Button)sender).Parent as Grid);
        if(current<0)return;
        int step=e.Key==Key.Up?-columns:e.Key==Key.Down?columns:
            e.Key==Key.Right||e.Key==Key.Home?1:e.Key==Key.Left||e.Key==Key.End?-1:0;
        if(step==0)return;
        e.Handled=true;
        int next=e.Key==Key.Home?0:e.Key==Key.End?count-1:current+step;
        for(;next>=0&&next<count;next+=step){
            var tile=(Button)((Grid)galleryGrid.Children[next]).Children[0];
            if(!tile.IsEnabled)continue;
            tile.Focus();tile.BringIntoView();return;
        }
    }
    Button ShelfAction(string icon,string name,Action run,bool symbolOnly=false){
        var b=CommandButton(icon,name,run);
        if(symbolOnly)b.Content=Symbol(icon,15);
        b.ToolTip=name;b.Margin=new Thickness(6,0,0,0);b.Padding=new Thickness(10,8,10,8);
        b.VerticalAlignment=VerticalAlignment.Center;return b;
    }
    FrameworkElement Home(double offset){
        ReadLibrary();
        var body=new DockPanel();
        galleryHero=Hero();Add(body,galleryHero,Dock.Top);
        shelfBar=new DockPanel{LastChildFill=false,Margin=new Thickness(26,0,24,10),Height=47};
        AddSeries();
        AddSearch(body);
        showStars=ShelfAction("\uE735","收藏",OpenFavorites);showStars.ToolTip="查看我的收藏";
        Add(shelfBar,showStars,Dock.Left);
        recentTheme=ShelfAction("\uE823","最近",OpenRecents);recentTheme.ToolTip="最近使用的主题";
        Add(shelfBar,recentTheme,Dock.Left);
        moreTheme=ShelfAction("\uE712","更多",ShowGalleryMenu);
        moreTheme.ToolTip=showcase?"导出主题、恢复原生外观":"导入、导出主题或恢复原生外观";
        Add(shelfBar,moreTheme,Dock.Right);
        if(!showcase){
            var saveAs=saveTheme=ShelfAction("\uE74E","保存为主题",SaveAsTheme);
            saveAs.ToolTip="将当前外观存入「我的主题」，不改变已应用的外观";
            saveAs.Background=tint;saveAs.Foreground=link;Add(shelfBar,saveAs,Dock.Right);
        }
        shuffleTheme=ShelfAction("\uE8B1","随机预览",RandomTheme);shuffleTheme.ToolTip="随机试用另一套主题";
        Add(shelfBar,shuffleTheme,Dock.Right);
        Add(body,shelfBar,Dock.Top);
        AddPager(body);
        inspector=new ScrollViewer{Margin=new Thickness(17,0,17,0),VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        if(offset>0){var sc=inspector;sc.Loaded+=delegate{sc.ScrollToVerticalOffset(offset);};}
        galleryGrid=new UniformGrid{Columns=2,Rows=2};
        inspector.Content=galleryGrid;body.Children.Add(inspector);
        inspector.SizeChanged+=delegate(object sender,SizeChangedEventArgs e){
            if(ReferenceEquals(inspector,sender))GalleryColumns();
        };
        return body;
    }
    void AdaptHome(double width,double height){
        double h=Math.Max(170,Math.Min(height-307,Math.Min(height*(width<555?.39:.447),width*.436)));
        galleryHero.Height=h;heroWidth=width;
        heroRatio=h/Math.Max(1,width);ReframeArtwork();
        heroType.Margin=new Thickness(width<808?24:40,0,0,h<238?11:22);
        heroTitle.FontSize=Math.Max(26,Math.Min(64,Math.Min(h*.194,width*.061)));
        heroTitle.MaxWidth=Math.Max(184,width*.43);
        heroTitle.HorizontalAlignment=HorizontalAlignment.Left;
        heroSelection.Margin=new Thickness(1,0,0,h<210?9:h<239?14:22);heroSelection.MaxWidth=Math.Max(196,width*.51);
        FitCoverShade(width);
        foreach(Button b in heroActions.Children){
            int order=heroActions.Children.IndexOf(b);
            bool icon=(order>=2&&(order!=3||width<635))||order==1&&width<655||width<452;
            CompactButton(b,icon);
            b.Padding=icon?new Thickness(width<545?7:10,0,width<545?7:10,0):
                width<808?new Thickness(9,0,9,0):new Thickness(14,0,14,0);
            b.Height=width<808?34:38;
            b.Margin=new Thickness(0,0,width<808?6:9,0);
        }
        bool slim=width<624;
        GalleryColumns();
        FitShelf(width);
        searchArea.Margin=shelfBar.Margin=new Thickness(slim?12:width<808?17:25,0,slim?12:width<808?16:23,height<580?3:8);
        inspector.Margin=new Thickness(width<808?10:17,0,width<808?10:17,0);
    }
    static void CompactButton(Button b,bool compact){
        var line=(StackPanel)b.Content;
        line.Children[1].Visibility=compact?Visibility.Collapsed:Visibility.Visible;
        ((TextBlock)line.Children[0]).Margin=new Thickness(0,0,compact?0:7,0);
    }

    void InstallDrop(){
        AllowDrop=true;
        Func<IDataObject,string> themeFile=data=>{
            if(libraryBusy || page!=0 || expanded || data==null || !data.GetDataPresent(DataFormats.FileDrop))return null;
            var paths=data.GetData(DataFormats.FileDrop) as string[];
            if(paths==null || paths.Length!=1 || string.IsNullOrEmpty(paths[0]) || !paths[0].EndsWith(".dragon",StringComparison.OrdinalIgnoreCase))return null;
            return paths[0];
        };
        PreviewDragOver+=delegate(object sender,DragEventArgs e){
            if(page!=0)return;
            e.Handled=true;e.Effects=DragDropEffects.None;
            try{if(themeFile(e.Data)!=null)e.Effects=e.AllowedEffects&DragDropEffects.Copy;}
            catch(System.Runtime.InteropServices.COMException){}
            catch(InvalidOperationException){}
        };
        PreviewDrop+=delegate(object sender,DragEventArgs e){
            if(page!=0)return;
            e.Handled=true;e.Effects=DragDropEffects.None;
            try{
                string path=themeFile(e.Data);
                if(path==null || (e.AllowedEffects&DragDropEffects.Copy)==0)return;
                e.Effects=DragDropEffects.Copy;ImportTheme(path);
            }catch(Exception error){LibraryStatus(error.Message,true);}
        };
    }
    void ReadLibrary(){
        if(showcase)return;
        libraryError=null;
        try{
            entries=store.Library.List();
            if(activeLibraryId!=null && !Array.Exists(entries,e=>e.Id==activeLibraryId)){
                activeLibraryId=null;selectedSnapshot=null;
            }
        }
        catch(Exception e){entries=new Entry[0];libraryError=e.Message;}
    }
    void LibraryUpdated(string selectedId,string message){
        expanded=false;
        if(selectedId!=activeLibraryId||!MatchesSavedTheme){
            selectedSnapshot=selectedId==null?null:Copy(o);
            activeLibraryId=selectedId;
        }
        showLibrary=true;
        ReadLibrary();
        int selected=Array.FindIndex(entries,item=>item.Id==selectedId);
        if(selected>=0)libraryPage=selected/PerPage;
        Build(0);
        state.Text=message;state.ToolTip=message;state.Foreground=link;
    }
    void UpdateSelection(){
        selectedTheme=SelectedTheme();
        int selected=Array.IndexOf(galleryKeys,selectedTheme);
        // A user can edit a preset or delete its saved copy and keep the same
        // picture. Its identity controls only the cover, never the selection.
        selectedArt=CoverIndex(selected);
        PrepareLocalArt();
        var saved=Array.Find(entries,t=>t.Id==activeLibraryId);
        bool fromLibrary=saved!=null && MatchesSavedTheme;
        string title=fromLibrary?saved.Name:selected>=0?galleryNames[selected]:selectedTheme=="native"?"原生外观":"自定义外观";
        SetCoverStyle(title);
        ReframeArtwork();
        RememberVisit();
        UpdateFavorite();
    }
    void RefreshGallery(){
        UpdateSelection();
        if(Searching){ShowMatches(visiblePage);return;}
        bool fromLibrary=MatchesSavedTheme;
        int selected=Array.IndexOf(galleryKeys,selectedTheme);
        SyncSeries();
        Array.Clear(galleryChecks,0,galleryChecks.Length);
        galleryGrid.Children.Clear();inspector.Content=galleryGrid;
        if(!showLibrary){
            int size=SeriesLength(collection);
            int total=(size+PerPage-1)/PerPage;
            seriesPage=Math.Max(0,Math.Min(seriesPage,total-1));
            Pager(seriesPage,total,n=>{seriesPage=n;RefreshGallery();inspector.ScrollToTop();});
            int start=collection+seriesPage*PerPage;
            for(int i=start;i<Math.Min(collection+size,start+PerPage);i++){
                string key=galleryKeys[i];
                var source=Thumbnail(thumbnailIndex[i]);
                var tile=ArtTile(galleryNames[i],galleryHints[i],key,source,selected==i,()=>ResetVisual(key),null);
                galleryGrid.Children.Add(tile);
            }
            GalleryColumns();
            return;
        }
        if(entries.Length==0){
            Pager(0,0,null);
            var hint=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
            var mark=Symbol("\uE8F1",27);mark.Foreground=link;mark.HorizontalAlignment=HorizontalAlignment.Center;
            hint.Children.Add(mark);
            var label=Text(libraryError==null?"在这里收藏喜欢的外观":"暂时无法读取主题库",17);
            label.Margin=new Thickness(0,10,0,6);label.HorizontalAlignment=HorizontalAlignment.Center;
            hint.Children.Add(label);
            var note=Text(libraryError??"导入 .dragon 文件，或把调好的外观保存为主题。",13,true);
            note.HorizontalAlignment=HorizontalAlignment.Center;hint.Children.Add(note);
            if(libraryError!=null){
                var retry=Btn("重新读取",()=>{ReadLibrary();RefreshGallery();});
                retry.HorizontalAlignment=HorizontalAlignment.Center;hint.Children.Add(retry);
            }
            var empty=Card(hint,new Thickness(12));empty.Margin=new Thickness(6);
            inspector.Content=empty;return;
        }
        int pages=(entries.Length+PerPage-1)/PerPage;
        libraryPage=Math.Max(0,Math.Min(libraryPage,pages-1));
        Pager(libraryPage,pages,n=>{libraryPage=n;RefreshGallery();inspector.ScrollToTop();});
        for(int i=libraryPage*PerPage;i<Math.Min(entries.Length,(libraryPage+1)*PerPage);i++)
            AddSavedTile(entries[i],fromLibrary);
        GalleryColumns();
    }
    void AddSavedTile(Entry item,bool fromLibrary){
        BitmapSource image=null;
        try{using(var stream=store.Library.OpenCover(item))if(stream!=null)image=DecodeThumb(stream,0);}
        catch(Exception){/* A damaged cover must not prevent removal of the item. */}
        string hint=item.Name+"\n"+item.SavedUtc.ToLocalTime().ToString("yyyy-MM-dd  HH:mm")+" 保存，点击载入";
        galleryGrid.Children.Add(ArtTile(item.Name,hint,"saved",image,fromLibrary&&item.Id==activeLibraryId,()=>LoadTheme(item),item));
    }
    Button ItemAction(string icon,string name,Entry item,Action action){
        var b=ShelfAction(icon,name+"「"+item.Name+"」",action,true);
        b.ToolTip=name;b.Margin=new Thickness(3,0,0,0);
        if(!Contrast){b.Background=B("#D719192E");b.Foreground=Brushes.White;}
        b.Padding=new Thickness(7);return b;
    }
    FrameworkElement ArtTile(string name,string caption,string key,BitmapSource art,bool selected,Action pick,Entry item){
        int role=Array.IndexOf(galleryKeys,key)-CharacterStart;
        bool featured=role<0&&item==null;
        var outer=new Grid{Margin=new Thickness(6)};
        var button=Btn("",pick);
        button.PreviewKeyDown+=MoveTile;
        button.HorizontalContentAlignment=HorizontalAlignment.Stretch;button.VerticalContentAlignment=VerticalAlignment.Stretch;
        button.Margin=new Thickness();button.Padding=new Thickness();button.Background=Brushes.Transparent;
        AutomationProperties.SetName(button,name);
        AutomationProperties.SetHelpText(button,selected?"当前主题":caption);
        button.ToolTip=caption;
        var layer=new Grid();
        var pigment=TilePalette(key,selected);
        var highlight=GalleryBlend(pigment.Gold,pigment.Light,.30);
        var radius=new CornerRadius(11);
        if(!Contrast){
            var backdrop=featured?new LinearGradientBrush(GalleryBlend(ColorOf("#11142C"),pigment.Ink,.56),
                GalleryBlend(ColorOf("#17182E"),pigment.Body,.24),0):Wash("#534877","#263451",false);
            layer.Children.Add(new Border{Background=backdrop,CornerRadius=radius});
            if(art!=null){
                var brush=new ImageBrush(art){Stretch=Stretch.UniformToFill,AlignmentY=AlignmentY.Top};
                if(role>=0){
                    // Keep faces on the right, including short and ultrawide cards.
                    brush.AlignmentX=AlignmentX.Right;brush.AlignmentY=AlignmentY.Center;
                    double half=Math.Min(.37,focalY[role]);
                    brush.Viewbox=new Rect(0,focalY[role]-half,1,2*half);
                }
                if(key=="soft")brush.Viewbox=new Rect(.06,.2,.73,.75);
                var imageLayer=new Border{Background=brush,CornerRadius=radius};
                int story=role+CharacterStart-StoriesStart;
                if(story>=0 || (featured&&key!="soft"))imageLayer.SizeChanged+=delegate(object sender,SizeChangedEventArgs e){
                    if(e.NewSize.Width<=0||e.NewSize.Height<=0)return;
                    double part=e.NewSize.Height/e.NewSize.Width*art.PixelWidth/art.PixelHeight;
                    if(featured)FeaturedCover(brush,imageLayer,key,part);
                    else StoryFrame(brush,imageLayer,story,part,true);
                };
                layer.Children.Add(imageLayer);
                if(key=="soft")layer.Children.Add(new Border{Background=Wash("#B5C8BEE5","#B17884B4",false),CornerRadius=radius});
            }else{
                var glint=Spark(19,B("#EACF97"));layer.Children.Add(new Border{Child=glint,Margin=new Thickness(0,0,0,12)});
            }
            var dim=Wash("#00080B1F","#F6090C21",true);
            dim.GradientStops.Add(new GradientStop(ColorOf("#00080B1F"),.40));
            dim.GradientStops.Add(new GradientStop(ColorOf("#8F090C21"),.75));
            if(role>=0)dim=ArtworkShade(pigment,true);
            else if(featured){
                dim=Wash("#D30B0C21","#000B0C21",false);
                dim.GradientStops.Add(new GradientStop(ColorOf("#A80B0C21"),.24));
                dim.GradientStops.Add(new GradientStop(ColorOf("#000B0C21"),.54));
            }
            layer.Children.Add(new Border{Background=dim,CornerRadius=radius});
        }
        var label=Text(name,featured?17:14);label.FontWeight=FontWeights.SemiBold;
        label.TextWrapping=TextWrapping.NoWrap;label.TextTrimming=TextTrimming.CharacterEllipsis;
        label.Margin=new Thickness(13,0,12,10);label.VerticalAlignment=VerticalAlignment.Bottom;
        label.Foreground=Contrast?ink:Brushes.White;
        int seconds=MotionSeconds(key);
        var symbol=Symbol("\uE73E",12);
        symbol.HorizontalAlignment=HorizontalAlignment.Center;
        var badge=new Border{Child=symbol,Margin=new Thickness(10),Width=23,Height=23,CornerRadius=new CornerRadius(12),
            HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top};
        TextBlock duration=null;
        if(seconds>0){
            var line=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
            badge.Child=null;
            badge.Width=Double.NaN;
            badge.Padding=new Thickness(9,0,10,0);
            duration=Text("动态  "+seconds+" 秒",11);
            duration.Margin=new Thickness(5,0,0,0);
            duration.FontWeight=FontWeights.SemiBold;
            line.Children.Add(symbol);line.Children.Add(duration);badge.Child=line;
            button.ToolTip=caption+"  ·  "+seconds+" 秒循环";
        }
        if(role>=0){
            var group=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(23,0,0,0)};
            int season=role+CharacterStart-SeasonsStart;
            int trip=role+CharacterStart-JourneyStart;
            var top=trip>=0?JourneyLabel(trip):season>=0?SeasonLabel(season):role>=4?artStyles[role-4]:role==3?"ASTRA  +  CODEX":characterNames[role].ToUpperInvariant();
            var who=Text(top,season>=0?11:role>=4?12:11);
            who.FontFamily=new FontFamily("Segoe UI Semibold");who.Foreground=Contrast?ink:new SolidColorBrush(highlight);
            var overline=new StackPanel{Orientation=Orientation.Horizontal};
            if(season>=0&&!Contrast)overline.Children.Add(ThemeMark(season,highlight));
            overline.Children.Add(who);
            if(!Contrast&&season<0){
                var swatch=new LinearGradientBrush(pigment.Body,highlight,0);
                swatch.GradientStops.Add(new GradientStop(pigment.Light,.56));
                overline.Children.Add(new Border{Width=32,Height=3,CornerRadius=new CornerRadius(2),
                    Background=swatch,Margin=new Thickness(9,1,0,0)});
            }
            if(!Contrast&&season>=0)AddInkSamples(overline,pigment);
            var row=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,4,0,0)};
            label.Margin=new Thickness();label.FontSize=19;
            badge.Margin=new Thickness(10,1,0,0);badge.Width=badge.Height=18;
            symbol.FontSize=10;badge.VerticalAlignment=VerticalAlignment.Center;
            row.Children.Add(label);row.Children.Add(badge);
            group.Children.Add(overline);group.Children.Add(row);layer.Children.Add(group);
            var description=Text(caption,14);
            description.Foreground=Contrast?ink:B("#E4FFFFFF");
            description.TextWrapping=TextWrapping.NoWrap;
            description.TextTrimming=TextTrimming.CharacterEllipsis;
            description.Margin=new Thickness(0,9,0,0);
            description.Visibility=Visibility.Collapsed;
            description.HorizontalAlignment=HorizontalAlignment.Left;
            group.Children.Add(description);
            int textEnd=overline.Children.IndexOf(who)+1;
            layer.SizeChanged+=delegate(object sender,SizeChangedEventArgs e){
                bool compact=e.NewSize.Width<286;
                bool wide=e.NewSize.Width>=618&&e.NewSize.Height>128;
                group.Margin=new Thickness(compact?13:wide?34:23,0,0,0);
                label.FontSize=compact?16:wide?24:19;
                description.MaxWidth=e.NewSize.Width*.42;
                description.Visibility=wide?Visibility.Visible:Visibility.Collapsed;
                badge.Margin=new Thickness(compact?6:10,1,0,0);
                for(int k=textEnd;k<overline.Children.Count;k++)
                    overline.Children[k].Visibility=compact?Visibility.Collapsed:Visibility.Visible;
            };
        }else{
            layer.Children.Add(label);layer.Children.Add(badge);
        }
        var outline=new Border{CornerRadius=radius};
        layer.Children.Add(outline);
        Action<bool> mark=isSelected=>{
            symbol.Text=isSelected?"\uE73E":"\uE768";
            symbol.Foreground=Contrast?(isSelected?SystemColors.HighlightTextBrush:ink):isSelected?B("#272038"):Brushes.White;
            if(duration!=null)duration.Foreground=symbol.Foreground;
            badge.Background=Contrast?(isSelected?accent:surface):isSelected?new SolidColorBrush(highlight):B("#DE15172C");
            badge.Visibility=isSelected||seconds>0?Visibility.Visible:Visibility.Collapsed;
            outline.BorderThickness=new Thickness(isSelected?2:1);
            outline.BorderBrush=Contrast?(isSelected?accent:ink):isSelected?
                new LinearGradientBrush(highlight,pigment.Body,27):B(o.DarkStudio?"#33D7DAFF":"#40273458");
            AutomationProperties.SetHelpText(button,isSelected?"当前主题":(string)button.ToolTip);
        };
        mark(selected);
        if(item==null)galleryChecks[Array.IndexOf(galleryKeys,key)]=mark;
        if(!Contrast){
            var glow=new Border{Background=Wash("#30FAF1FF","#00FAF1FF",true),CornerRadius=radius,
                BorderBrush=B("#ADD9CAFF"),BorderThickness=new Thickness(1),Opacity=0};
            layer.Children.Add(glow);
            Action<double> fade=alpha=>{
                if(SystemParameters.ClientAreaAnimation)
                    glow.BeginAnimation(OpacityProperty,new DoubleAnimation(alpha,TimeSpan.FromMilliseconds(145)));
                else glow.Opacity=alpha;
            };
            button.MouseEnter+=delegate{fade(1);};button.MouseLeave+=delegate{fade(0);};
        }
        if(item==null&&art==null){
            button.IsEnabled=false;button.ToolTip="素材不可用，请检查运行包";
            ToolTipService.SetShowOnDisabled(button,true);
        }
        button.Content=layer;
        outer.Children.Add(button);
        if(item!=null){
            var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,
                VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(0,8,8,0)};
            actions.Children.Add(ItemAction("\uE70F","重命名",item,()=>RenameTheme(item)));
            actions.Children.Add(ItemAction("\uE74D","删除",item,()=>DeleteTheme(item)));
            outer.Children.Add(actions);
        }
        return outer;
    }
}
