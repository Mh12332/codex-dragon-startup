using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Opt = ChatWallpaper.Options;

sealed partial class DragonStudio
{
    Button findTheme;
    DockPanel searchArea;
    TextBox searchBox;
    TextBlock matchesLabel;
    string[] searchIndex;
    double searchOffset;
    bool Searching { get { return searchArea!=null && searchArea.Visibility==Visibility.Visible; } }

    void AddSearch(DockPanel body){
        findTheme=ShelfAction("\uE721","搜索主题",OpenSearch,true);
        findTheme.ToolTip="搜索和筛选主题，空格组合多个关键词    Ctrl+F";
        AutomationProperties.SetAcceleratorKey(findTheme,"Ctrl+F");
        Add(shelfBar,findTheme,Dock.Left);

        searchArea=new DockPanel{Height=47,Visibility=Visibility.Collapsed};
        var close=ShelfAction("\uE72B","退出搜索",()=>CloseSearch(-1));
        close.ToolTip="退出搜索    Esc";
        Add(searchArea,close,Dock.Right);
        matchesLabel=Text("",13,true);
        matchesLabel.Margin=new Thickness(10,0,4,0);
        matchesLabel.VerticalAlignment=VerticalAlignment.Center;
        Add(searchArea,matchesLabel,Dock.Right);
        AddSearchFilter();
        searchArea.SizeChanged+=delegate(object sender,SizeChangedEventArgs e){
            if(sender!=searchArea)return;
            CompactButton(close,e.NewSize.Width<570);
        };

        var field=new Grid{Height=35,VerticalAlignment=VerticalAlignment.Center};
        searchBox=new TextBox{MaxLength=72,Background=soft,Foreground=ink,BorderBrush=edge,
            Padding=new Thickness(11,0,34,0),VerticalContentAlignment=VerticalAlignment.Center,CaretBrush=ink};
        searchBox.IsKeyboardFocusedChanged+=delegate(object sender,DependencyPropertyChangedEventArgs e){
            ((TextBox)sender).BorderBrush=(bool)e.NewValue?link:edge;
        };
        AutomationProperties.SetName(searchBox,"查找主题");
        searchBox.ToolTip="按名称、角色、画风或配色查找，多个关键词用空格分隔";
        var hint=Text("搜索主题、画风或配色，空格组合关键词",13,true);
        hint.Margin=new Thickness(12,0,12,0);
        hint.VerticalAlignment=VerticalAlignment.Center;
        hint.TextWrapping=TextWrapping.NoWrap;hint.TextTrimming=TextTrimming.CharacterEllipsis;
        hint.IsHitTestVisible=false;
        var clear=ShelfAction("\uE894","清空关键词",()=>{searchBox.Clear();searchBox.Focus();},true);
        clear.HorizontalAlignment=HorizontalAlignment.Right;
        clear.Background=Brushes.Transparent;clear.Visibility=Visibility.Collapsed;
        clear.Margin=new Thickness(1);clear.Padding=new Thickness(7);
        field.Children.Add(searchBox);field.Children.Add(hint);field.Children.Add(clear);
        searchArea.Children.Add(field);
        Add(body,searchArea,Dock.Top);

        searchBox.TextChanged+=delegate(object sender,TextChangedEventArgs e){
            if(sender!=searchBox||!Searching)return;
            hint.Visibility=searchBox.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
            clear.Visibility=searchBox.Text.Length==0?Visibility.Collapsed:Visibility.Visible;
            ShowMatches(0);
        };
        searchBox.PreviewKeyDown+=delegate(object sender,KeyEventArgs e){
            if(e.Key!=Key.Down&&e.Key!=Key.Enter||Keyboard.Modifiers!=ModifierKeys.None)return;
            // Selecting a typing suggestion must never apply a theme.
            e.Handled=true;
            foreach(Grid row in galleryGrid.Children){
                var tile=(Button)row.Children[0];
                if(tile.IsEnabled){tile.Focus();tile.BringIntoView();break;}
            }
        };
        PreviewKeyDown-=SearchShortcut;
        PreviewKeyDown+=SearchShortcut;
    }

    void SearchShortcut(object sender,KeyEventArgs e){
        if(page!=0||expanded||galleryHero==null||libraryBusy||e.Handled)return;
        // The open list owns Escape and page navigation, just like the series picker.
        if(Searching&&searchFilter.IsDropDownOpen){
            if(e.Key==Key.F8||(e.Key==Key.F&&Keyboard.Modifiers==ModifierKeys.Control))searchFilter.IsDropDownOpen=false;
            else return;
        }
        if(e.Key==Key.F8&&Keyboard.Modifiers==ModifierKeys.None){
            e.Handled=true;seriesPicker.IsDropDownOpen=false;if(!e.IsRepeat)OpenGallery();
        }else if(e.Key==Key.F&&Keyboard.Modifiers==ModifierKeys.Control){
            e.Handled=true;seriesPicker.IsDropDownOpen=false;OpenSearch();
        }else if((e.Key==Key.PageUp||e.Key==Key.PageDown)&&Keyboard.Modifiers==ModifierKeys.None
            &&!seriesPicker.IsDropDownOpen&&pageBar.Visibility==Visibility.Visible){
            e.Handled=true;TurnPage(e.Key==Key.PageUp?-1:1);
        }else if(e.Key==Key.Escape&&Searching){
            e.Handled=true;CloseSearch(-1);
        }
    }

    void OpenSearch(){
        if(!Searching){
            searchOffset=inspector.VerticalOffset;
            ReadLibrary();
            searchFilter.SelectedIndex=(int)SearchScope.All;
            searchArea.Visibility=Visibility.Visible;
            shelfBar.Visibility=Visibility.Collapsed;
            if(searchBox.Text.Length==0)ShowMatches(0);
            else searchBox.Clear();
        }
        searchBox.Focus();searchBox.SelectAll();
    }

    void CloseSearch(int picked){
        searchArea.Visibility=Visibility.Collapsed;
        shelfBar.Visibility=Visibility.Visible;
        if(picked>=0){
            collection=CollectionFor(picked);showLibrary=false;
            seriesPage=(picked-collection)/PerPage;
            ResetVisual(galleryKeys[picked]);
        }
        RefreshGallery();
        if(picked<0){
            inspector.ScrollToVerticalOffset(searchOffset);
            findTheme.Focus();return;
        }
        var button=(Button)((Grid)galleryGrid.Children[(picked-collection)%PerPage]).Children[0];
        button.Focus();button.BringIntoView();
    }

    // Only the fixed catalogue is indexed. Saved themes are matched on name
    // without opening any file until a result's cover needs to be displayed.
    string SearchWords(int i){
        if(searchIndex==null)searchIndex=new string[galleryKeys.Length];
        if(searchIndex[i]!=null)return searchIndex[i];
        string role=GalleryRole(i);
        string aliases=SearchAliases(i,role);
        int seconds=MotionSeconds(galleryKeys[i]);
        string media=seconds>0?"动态壁纸 视频 动画壁纸 循环 MP4 motion animated "+seconds+"秒 "+seconds+"s":"静态壁纸 静图 插画 图片 still";
        string set=seriesNames[Array.IndexOf(seriesStarts,CollectionFor(i))];
        if(i>=SpecialStart&&i<SeasonsStart)set+=" "+artStyles[i-SpecialStart];
        if(i>=StoriesStart)set+=" "+StoryStyles[i-StoriesStart];
        var sample=new Opt();
        ApplyPreset(sample,galleryKeys[i],initial.IntroMode);
        int hue=Array.IndexOf(CrownArt.Hues,sample.CrownHue);
        int mark=Array.IndexOf(StudioMotifs.Keys,sample.Motif);
        // "luna" is also an old internal key for the 星航 motif. A search
        // for Luna should find the character, not unrelated spaceship art.
        return searchIndex[i]=String.Join(" ",galleryNames[i],galleryHints[i],galleryKeys[i],role,aliases,set,media,
            hue>=0?toneLabels[hue]:"",HueKeywords(sample.CrownHue),mark>=0?StudioMotifs.Names[mark]:"",sample.CrownHue,sample.Motif=="luna"?"":sample.Motif);
    }

    void ShowMatches(int pageNumber){
        const int pageSize=PerPage;
        var hits=FilteredThemes();
        matchesLabel.Text=hits.Count+" 项";
        matchesLabel.ToolTip=libraryError;
        Array.Clear(galleryChecks,0,galleryChecks.Length);
        galleryGrid.Children.Clear();inspector.Content=galleryGrid;
        if(hits.Count==0){
            Pager(0,0,null);
            inspector.Content=NoSearchResults();
        }else{
            int pages=(hits.Count+pageSize-1)/pageSize;
            pageNumber=Math.Max(0,Math.Min(pageNumber,pages-1));
            Pager(pageNumber,pages,ShowMatches);
            bool fromLibrary=MatchesSavedTheme;
            for(int n=pageNumber*pageSize;n<Math.Min(hits.Count,(pageNumber+1)*pageSize);n++){
                int i=hits[n];
                if(i<0){AddSavedTile(entries[~i],fromLibrary);continue;}
                string key=galleryKeys[i];
                galleryGrid.Children.Add(ArtTile(galleryNames[i],galleryHints[i],key,Thumbnail(thumbnailIndex[i]),
                    !fromLibrary&&selectedTheme==key,()=>CloseSearch(i),null));
            }
        }
        GalleryColumns();
        inspector.ScrollToTop();
    }
}
