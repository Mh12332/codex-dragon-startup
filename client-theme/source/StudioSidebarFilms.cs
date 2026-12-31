using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Opt=ChatWallpaper.Options;
using Pic=ChatWallpaper.PictureOptions;

sealed partial class DragonStudio
{
    // The instrument is drawn by the client, not a file. Its UI id must also
    // be distinct from "orbit", the still artwork 寂静引力.
    const string LiveDial="orrery-live";
    static readonly string[] sideKeys={"jelly","mist","halo","tide","swallow","equinox","paper","tracery"};
    static readonly string[] sideNames={"水母浮游","青山流雾","极光星环","金线潮汐","墨燕穿云","日月交辉","云笺书塔","琉璃花影"};
    static readonly int[] sideFocus={73,20,76,20,18,75,76,17};
    static readonly IList<string> filmKeys=Array.AsReadOnly(sideKeys);
    internal static IList<string> SidebarFilmKeys {get{return filmKeys;}}
    readonly BitmapSource[] sidePosters=new BitmapSource[sideKeys.Length+1];
    Opt previousSideOwner;
    Pic previousSide;

    internal static string SidebarFilmPath(string key){
        if(Array.IndexOf(sideKeys,key)<0)throw new ArgumentException("未知的侧栏壁纸。","key");
        return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"assets","side-"+key+".mp4");
    }
    // A saved or imported theme usually points to a content-addressed copy.
    internal static int SidebarFilmIndex(string path){
        if(!ThemeFile.IsMovie(path))return -1;
        for(int i=0;i<sideKeys.Length;i++)
            if(ThemeFile.SameAsset(path,SidebarFilmPath(sideKeys[i])))return i;
        return -1;
    }
    static string RailName(string key){
        if(key==LiveDial)return "星轨观测仪";
        int n=Array.IndexOf(sideKeys,key);
        return n>=0?sideNames[n]:null;
    }
    static string SidebarLabel(Opt look){
        switch(look.SidebarMode){
            case "off":return "原生";
            case "shared":return look.Enabled&&ThemeFile.IsMovie(look.Image)?"全景共享 · 随聊天壁纸":"全景共享";
            case "orbit":return RailName(LiveDial);
            case "art":return "紫瞳插画";
            default:
                if(!look.Sidebar.Enabled)return "独立壁纸已关闭";
                int i=SidebarFilmIndex(look.Sidebar.Image);
                return i>=0?sideNames[i]:ThemeFile.IsMovie(look.Sidebar.Image)?"自选视频":"自选图片";
        }
    }
    static string MatchSidebar(string key){
        switch(key){
            case "astra":case "eye":case "portrait":case "desk":case "orrery":case "office":
                return LiveDial;
            case "sumi":case "seal":case "press":case "kite":case "manga":
                return "swallow";
            case "lunasol":case "pair":case "eclipse":case "invitation":case "enter":case "quest":
                return "equinox";
            case "folio":case "white":case "relay":case "friday":case "roof":case "arcade":
                return "paper";
            case "rosette":case "bell":case "pop":case "bloom":case "radio":case "loom":
                return "tracery";
            case "orbit":case "shuttle":case "codex":case "pixel":case "bug":case "volt":case "prism":
                return "halo";
            case "echo":case "whale":case "coast":case "mint":case "soda":
                return "jelly";
            case "karst":case "rain":case "snow":case "soft":case "pencil":
                return "mist";
            case "tide":case "pudding":case "wick":case "cat":case "maple":
                return "tide";
            default:return null;
        }
    }
    internal static string SuggestedSidebar(Opt value){
        int i=CoverIndexFor(value);
        return i<0?null:MatchSidebar(galleryKeys[i]);
    }
    static void SetFilm(Opt value,string key,string path){
        if(!ThemeFile.SameAsset(value.Sidebar.Image,path))
            value.Sidebar=new Pic{Image=path,Strength=48,Blur=0,CropY=sideFocus[Array.IndexOf(sideKeys,key)]};
        value.SidebarMode="independent";
        value.Sidebar.Enabled=true;
        if(value.Sidebar.Strength==0)value.Sidebar.Strength=48;
    }
    internal static void ApplySidebarFilm(Opt value,string key){
        string path=SidebarFilmPath(key);
        ThemeFile.Validate(path);
        SetFilm(value,key,path);
    }
    // Called only for an explicit built-in preset, never for a saved mix or
    // an imported .dragon. Avoid opening or decoding movies during matching.
    static void FollowPresetSidebar(Opt value,string preset){
        if(!value.FollowSidebar||value.NativeLaunch)return;
        string key=MatchSidebar(preset);
        if(key==null)return;
        if(key==LiveDial){value.SidebarMode="orbit";return;}
        string path=SidebarFilmPath(key);
        if(File.Exists(path))SetFilm(value,key,path);
    }
    void ChooseRail(string key,bool follow){
        var before=o.Sidebar;
        if(key==LiveDial)o.SidebarMode="orbit";
        else if(key!=null)ApplySidebarFilm(o,key);
        if(before!=o.Sidebar&&!String.IsNullOrEmpty(before.Image)&&SidebarFilmIndex(before.Image)<0){
            previousSide=before.CopyPicture();
            previousSideOwner=o;
        }
        o.FollowSidebar=follow;
        comparing=false;
        Build(2);
    }
    BitmapSource SidePoster(int i){
        int slot=i+1;
        if(i>=0&&!File.Exists(SidebarFilmPath(sideKeys[i])))return null;
        if(sidePosters[slot]!=null)return sidePosters[slot];
        try{
            using(var stream=i<0?typeof(StudioPreview).Assembly.GetManifestResourceStream("dragon.orbit.png"):
                    ThemeFile.PreviewStream(SidebarFilmPath(sideKeys[i])))
                return stream==null?null:sidePosters[slot]=DecodeThumb(stream,224);
        }catch(Exception ex){
            if(!(ex is IOException||ex is UnauthorizedAccessException||ex is InvalidDataException||ex is FormatException||
                ex is NotSupportedException||ex is ArgumentException||ex is System.Runtime.InteropServices.COMException))throw;
            return null;
        }
    }
    Button RailCard(string key,bool chosen,bool recommended){
        int i=Array.IndexOf(sideKeys,key);
        var poster=SidePoster(i);
        string label=RailName(key);
        var button=Btn("",()=>ChooseRail(key,false));
        button.IsEnabled=poster!=null;
        button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        button.VerticalContentAlignment=VerticalAlignment.Stretch;
        button.Margin=new Thickness(2);button.Padding=new Thickness(chosen?1:2);
        button.Background=chosen?(Contrast?accent:tint):soft;
        button.BorderBrush=chosen?link:edge;
        button.BorderThickness=new Thickness(chosen?2:1);
        var card=new DockPanel();
        var name=Text(label,12);
        name.TextWrapping=TextWrapping.NoWrap;name.TextTrimming=TextTrimming.CharacterEllipsis;
        name.Margin=new Thickness(0,3,0,2);name.HorizontalAlignment=HorizontalAlignment.Center;
        if(chosen){name.Foreground=Contrast?SystemColors.HighlightTextBrush:link;name.FontWeight=FontWeights.SemiBold;}
        Add(card,name,Dock.Bottom);
        var image=new Border{CornerRadius=new CornerRadius(5),Height=59,Background=surface};
        if(poster!=null&&!Contrast){
            double focus=i<0?.185:sideFocus[i]*.01;
            image.Background=new ImageBrush(poster){Stretch=Stretch.UniformToFill,
                Viewbox=new Rect(0,Math.Max(0,focus-.16),1,.32)};
        }
        if(chosen||poster==null||recommended||Contrast){
            var mark=Symbol(poster==null?"\uE7BA":chosen?"\uE73E":recommended?"\uE735":"\uE768",11);
            mark.HorizontalAlignment=HorizontalAlignment.Center;mark.VerticalAlignment=VerticalAlignment.Center;
            mark.Foreground=Contrast?ink:recommended&&!chosen?B("#FFF1A6"):Brushes.White;
            image.Child=new Border{Child=mark,Background=Contrast?surface:B("#E21B2039"),CornerRadius=new CornerRadius(10),
                HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,
                Width=18,Height=18,Margin=new Thickness(2)};
        }
        card.Children.Add(image);button.Content=card;
        button.ToolTip=poster==null?"侧栏素材缺失或无法读取":label+
            (i<0?" · 16 秒实时绘制":" · 12 秒静音循环")+(recommended?" · 推荐搭配":"")+
            (chosen?" · 当前侧栏":"")+(o.FollowSidebar?"\n手选后停止跟随主题。":"\n仅更换侧栏，保留聊天壁纸。");
        ToolTipService.SetShowOnDisabled(button,true);
        AutomationProperties.SetName(button,label);
        AutomationProperties.SetHelpText(button,(string)button.ToolTip);
        return button;
    }
    void SidebarFilmShelf(){
        if(previousSideOwner!=o){previousSide=null;previousSideOwner=null;}
        string suggested=SuggestedSidebar(o);
        bool independent=o.SidebarMode=="independent";
        int index=independent&&o.Sidebar.Enabled?SidebarFilmIndex(o.Sidebar.Image):-1;
        string active=o.SidebarMode=="orbit"?LiveDial:index>=0?sideKeys[index]:null;
        var line=new DockPanel{Margin=new Thickness(0,1,3,3)};
        var follow=new CheckBox{Content="跟随主题",IsChecked=o.FollowSidebar,Foreground=ink,
            VerticalContentAlignment=VerticalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,
            ToolTip="开启后按当前壁纸搭配，切换内置主题和自动轮换时同步切换。\n手选可停止跟随。个人主题和导入包沿用保存的搭配。"};
        follow.Click+=delegate{
            try{ChooseRail(follow.IsChecked==true?suggested:null,follow.IsChecked==true);}
            catch(Exception ex){follow.IsChecked=o.FollowSidebar;LibraryStatus(ex.Message,true);}
        };
        Add(line,follow,Dock.Right);
        var title=Text("动态侧栏",15);
        title.FontWeight=FontWeights.SemiBold;title.Margin=new Thickness();
        line.Children.Add(title);settings.Children.Add(line);
        var detail=Text(suggested==null?"自由搭配  ·  选一张试用":(active==suggested?"当前搭配  ·  ":"推荐  ·  ")+RailName(suggested),12,true);
        detail.Margin=new Thickness(0,1,0,4);detail.Foreground=link;
        settings.Children.Add(detail);
        var row=new UniformGrid{Columns=3,Margin=new Thickness(-2,0,1,0)};
        // Fixed placement keeps targets stable while switching themes.
        foreach(string key in new[]{LiveDial,"swallow","equinox","paper","tracery","jelly","mist","halo","tide"})
            row.Children.Add(RailCard(key,active==key,suggested==key));
        settings.Children.Add(row);
        bool still=o.Policy=="still"||DragonFinish.Economy(o)||!PreviewMotionWatch.Allowed;
        string hint=SidebarLabel(o);
        if(active==LiveDial)hint+=" · "+(still?"静帧":"16 秒实时绘制，应用后可见");
        else if(independent&&o.Sidebar.Enabled&&ThemeFile.IsMovie(o.Sidebar.Image))
            hint+=" · "+(still||o.Sidebar.Strength==0?"静帧":index<0?"可单独试播":"12 秒 · 静音循环");
        var current=Text(hint,12,true);
        current.Margin=new Thickness(0,4,1,7);settings.Children.Add(current);
        if((active!=null||independent)&&previousSide!=null&&previousSideOwner==o){
            Row(Btn("恢复自选壁纸",()=>{
                ThemeFile.Validate(previousSide.Image);
                o.Sidebar=previousSide.CopyPicture();previousSide=null;previousSideOwner=null;
                o.SidebarMode="independent";o.FollowSidebar=false;
                comparing=false;Build(2);
            }));
        }
        Pick("显示方式","原生|全景共享|独立壁纸|紫瞳插画","off|shared|independent|art",o.SidebarMode,
            v=>{o.FollowSidebar=false;o.SidebarMode=v;});
    }
}
