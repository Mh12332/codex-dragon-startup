using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

sealed partial class DragonStudio
{
    // Keep Saved last. Independent showcase windows do not access the personal shelf.
    enum SearchScope { All, New, Character, Landscape, Motion, Starred, Saved }
    static readonly string[] scopeLabels={"全部主题","本期新作","龙娘人物","无人艺术","动态壁纸","星标收藏","我的主题"};
    ComboBox searchFilter;

    void AddSearchFilter(){
        searchFilter=new ComboBox{Width=130,Height=35,MaxDropDownHeight=290,Margin=new Thickness(0,0,9,0),
            FontSize=14,FontWeight=FontWeights.SemiBold,VerticalAlignment=VerticalAlignment.Center,
            Template=galleryComboTemplate,Background=tint,Foreground=link,BorderBrush=Contrast?ink:Brushes.Transparent,
            Cursor=Cursors.Hand,ToolTip="按类别筛选，保留当前关键词    Alt + ↓"};
        AutomationProperties.SetName(searchFilter,"筛选主题");
        for(int i=0;i<(showcase?(int)SearchScope.Saved:scopeLabels.Length);i++){
            var option=new ComboBoxItem{Content=scopeLabels[i],Template=galleryOptionTemplate,
                FontWeight=FontWeights.Normal,Foreground=ink};
            AutomationProperties.SetName(option,scopeLabels[i]);
            searchFilter.Items.Add(option);
        }
        searchFilter.SelectedIndex=0;
        searchFilter.SelectionChanged+=delegate(object sender,SelectionChangedEventArgs e){
            if(sender==searchFilter&&Searching&&searchFilter.SelectedIndex>=0)ShowMatches(0);
        };
        Add(searchArea,searchFilter,Dock.Left);
    }

    static bool NewArtwork(int i){
        return i>=0&&i<galleryKeys.Length&&Array.IndexOf(newArtworkKeys,galleryKeys[i])>=0;
    }
    static string SearchAliases(int i,string role){
        string words=CollectionFor(i)==LandscapeStart?"无人艺术 无角色 空景":"龙娘 人物";
        if(NewArtwork(i))words+=" 本期新作 新增";
        switch(galleryKeys[i]){
            case "lunasol":return words+" 日月同辉 双人 双龙 露娜 索尔 太阳 月亮 金黄 深紫 网点 复古 丝网印刷";
            case "bell":return words+" GPT 昭和 复古 时装 古董电话 听筒 薄荷绿 绿色 柿红 红色";
            case "sumi":return words+" GPT 飞白 水墨 国画 墨燕 燕子 墨黑 黑色 青蓝 蓝色";
            case "pop":return words+" GPT 撞色 拼贴 耳机 音乐 流行 波普 粉红 粉色 蓝色 黄色";
            case "wick":return words+" GPT 铅笔 彩铅 童话 绘本 灯笼 飞蛾 琥珀 金色 茶棕 棕色";
            case "relay":return words+" GPT Iris 复古动画 飞行 信使 纸飞机 朱红 红色 天青 蓝色";
            case "seal":return words+" GPT 墨绛 双色版画 校对 靛蓝 蓝色 朱砂 红色";
            case "echo":return words+" GPT 澪 清透水彩 海螺 水绿 绿色 丁香 紫色";
            case "volt":return words+" GPT Volt 硬边漫画 编程 调试 炭黑 黑色 青柠 绿色";
            case "prism":return words+" 玻璃 折光 折射 光谱 冰蓝 蓝色 浅紫 紫色";
            case "folio":return words+" 积云 云海 书塔 藏书塔 图书馆 蓝白 蓝色 白色 金色";
            case "orrery":return words+" 精密 机械 齿轮 星图 天文 星盘 孔雀绿 绿色 铜色";
            case "rosette":return words+" 暗底 花窗 彩窗 彩色玻璃 玫瑰窗 蓝紫 蓝色 紫色 绯红 红色";
            case "arcade":return words+" 建筑 光影 陶土 杏粉 粉色";
            case "karst":return words+" 纸雕 山水 松绿 绿色 云白 白色";
            case "loom":return words+" 抽象 织物 莓紫 紫色 珊瑚 红色";
            case "orbit":return words+" 极简 太空 深蓝 蓝色 琥珀 金色";
        }
        switch(role){
            case "Astra":return words+" 阿斯特拉 阿斯拉";
            case "Codex":return words+" 小白龙";
            case "ChatGPT":return words+" GPT 大白龙 白龙娘";
            case "Duo":return words+" 双人 Astra Codex";
            case "Studio":return words+" 群像 阿斯特拉 Astra Codex ChatGPT";
            case "GPT Image 2":return words+" 黑龙娘";
            default:return words;
        }
    }
    static string HueKeywords(string hue){
        switch(hue){
            case "dawn":return "金色";
            case "violet":return "紫色";
            case "glacier":case "frost":return "蓝色";
            case "rose":case "petal":return "粉色";
            case "lagoon":return "青色";
            case "ember":return "橙色";
            case "duet":return "红色 金色 紫色";
            default:return "";
        }
    }

    // Built-ins use a stable key, saved copies use #id, never their mutable name.
    // Recount every scope against the same keywords without opening saved archives.
    List<int> FilteredThemes(){
        var words=searchBox.Text.Split((char[])null,StringSplitOptions.RemoveEmptyEntries);
        var hits=new List<int>();
        var counts=new int[scopeLabels.Length];
        var scope=(SearchScope)searchFilter.SelectedIndex;
        Action<SearchScope,int> include=(category,index)=>{
            counts[(int)category]++;
            if(scope==category)hits.Add(index);
        };
        Action<int> consider=i=>{
            bool local=i<0;
            string key=local?"#"+entries[~i].Id:galleryKeys[i];
            bool star=Plan.Stars.Contains(key);
            string text=local?entries[~i].Name+" 我的主题 已保存":SearchWords(i);
            if(star)text+=" 星标 收藏";
            foreach(var word in words){
                // "角色新作" remains searchable as a series, but the single
                // keyword "新作" should agree with the current-release filter.
                if(word=="新作"&&!local){if(!NewArtwork(i))return;}
                else if(text.IndexOf(word,StringComparison.OrdinalIgnoreCase)<0)return;
            }
            include(SearchScope.All,i);
            if(star)include(SearchScope.Starred,i);
            if(local){include(SearchScope.Saved,i);return;}
            include(CollectionFor(i)==LandscapeStart?SearchScope.Landscape:SearchScope.Character,i);
            if(NewArtwork(i))include(SearchScope.New,i);
            if(MotionSeconds(key)>0)include(SearchScope.Motion,i);
        };
        // Preserve the user's starting shelf and existing keyboard order.
        Action saved=()=>{if(!showcase)for(int i=0;i<entries.Length;i++)consider(~i);};
        if(showLibrary)saved();
        foreach(int start in seriesStarts)
            for(int i=start;i<galleryKeys.Length&&CollectionFor(i)==start;i++)consider(i);
        if(!showLibrary)saved();
        for(int i=0;i<searchFilter.Items.Count;i++){
            var item=(ComboBoxItem)searchFilter.Items[i];
            string help=counts[i]+" 项";
            item.Tag=help;
            AutomationProperties.SetHelpText(item,help);
        }
        return hits;
    }

    FrameworkElement NoSearchResults(){
        var scope=(SearchScope)searchFilter.SelectedIndex;
        bool empty=String.IsNullOrWhiteSpace(searchBox.Text);
        string message="没有找到匹配的主题，试试其他关键词或类别。";
        if(libraryError!=null&&(scope==SearchScope.Saved||scope==SearchScope.Starred||scope==SearchScope.All))
            message="暂时无法读取「我的主题」，请重新打开搜索。";
        else if(empty&&scope==SearchScope.Starred)message="还没有星标主题。点按封面上的星形按钮即可收藏。";
        else if(empty&&scope==SearchScope.Saved)message="还没有保存的主题。导入主题或保存当前搭配后，就能在这里找到。";
        var content=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        var note=Text(message,14,true);
        note.TextAlignment=TextAlignment.Center;
        content.Children.Add(note);
        var reset=Btn("查看全部主题",()=>{
            if(searchFilter.SelectedIndex!=0)searchFilter.SelectedIndex=0;
            searchBox.Clear();searchBox.Focus();
        });
        reset.HorizontalAlignment=HorizontalAlignment.Center;
        reset.Margin=new Thickness(0,9,0,0);
        content.Children.Add(reset);
        return Card(content,new Thickness(12));
    }
}
