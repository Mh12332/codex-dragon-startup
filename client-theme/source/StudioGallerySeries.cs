using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;

sealed partial class DragonStudio
{
    // Catalogue order is independent of menu order and of the current page.
    static readonly int[] seriesStarts={0,DispatchStart,LandscapeStart,StoriesStart,MomentsStart,JourneyStart,SeasonsStart,CharacterStart,SpecialStart};
    static readonly string[] seriesNames={"精选主题","龙语来信","无界艺境","奇遇放映","工作日记","漫游手记","四季来信","角色新作","风格特辑"};
    ComboBox seriesPicker;
    bool syncingSeries;
    int seriesPage;
    Button previousPage,nextPage;
    TextBlock pageNumberLabel;
    Action<int> flipPage;
    int visiblePage;

    static int SeriesLength(int start){
        int end=start;
        while(end<galleryKeys.Length&&CollectionFor(end)==start)end++;
        return end-start;
    }
    void SelectSeries(int index){
        if(index<0||index>=seriesStarts.Length||libraryBusy)return;
        collection=seriesStarts[index];
        showLibrary=false;
        seriesPage=CollectionFor(selectedArt)==collection?Math.Max(0,selectedArt-collection)/PerPage:0;
        RefreshGallery();
        inspector.ScrollToTop();
    }
    internal void SelectCollection(string title){
        int i=Array.IndexOf(seriesNames,title);
        if(i<0)throw new ArgumentException("未知主题系列", "title");
        if(seriesPicker.SelectedIndex==i)SelectSeries(i);
        else seriesPicker.SelectedIndex=i;
    }
    void OpenSaved(){
        // Opening the current shelf again refreshes it without leaving it.
        bool entering=!showLibrary;
        showLibrary=true;
        ReadLibrary();
        if(entering)libraryPage=Math.Max(0,Array.FindIndex(entries,item=>item.Id==CurrentLibraryId))/PerPage;
        RefreshGallery();
        inspector.ScrollToTop();
    }
    void SyncSeries(){
        syncingSeries=true;
        try{
            int index=Array.IndexOf(seriesStarts,collection);
            seriesPicker.SelectedIndex=showLibrary?-1:index;
            seriesPicker.Background=showLibrary?soft:tint;
            seriesPicker.Foreground=showLibrary?ink:link;
            if(!showcase)UpdateSavedTab();
        }finally{syncingSeries=false;}
    }

    // Keep native ComboBox keyboard navigation, automation and popup routing.
    // Only the local template is custom; saved names never enter this markup.
    static ControlTemplate galleryComboTemplate,galleryOptionTemplate;
    void AddSeries(){
        if(galleryComboTemplate==null){
            galleryComboTemplate=(ControlTemplate)XamlReader.Parse(@"
<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='ComboBox'>
  <Grid>
    <Border Name='Shell' CornerRadius='8' BorderThickness='1' BorderBrush='{TemplateBinding BorderBrush}' Background='{TemplateBinding Background}'>
      <Grid Margin='11,0'>
        <TextBlock Text='&#xE8A9;' FontFamily='Segoe MDL2 Assets' FontSize='15' VerticalAlignment='Center'/>
        <ContentPresenter Margin='24,0,16,0' VerticalAlignment='Center' Content='{TemplateBinding SelectionBoxItem}'/>
        <TextBlock Name='Empty' Visibility='Collapsed' Margin='24,0,16,0' Text='主题系列' VerticalAlignment='Center'/>
        <TextBlock Name='Arrow' HorizontalAlignment='Right' VerticalAlignment='Center' Text='&#xE70D;' FontFamily='Segoe MDL2 Assets' FontSize='11'/>
      </Grid>
    </Border>
    <ToggleButton Focusable='False' ClickMode='Press'
      IsChecked='{Binding IsDropDownOpen, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}'>
      <ToggleButton.Template><ControlTemplate TargetType='ToggleButton'><Border Background='Transparent'/></ControlTemplate></ToggleButton.Template>
    </ToggleButton>
    <Popup Name='PART_Popup' Placement='Bottom' VerticalOffset='4' AllowsTransparency='True' Focusable='False'
        IsOpen='{TemplateBinding IsDropDownOpen}'>
      <Border Background='{DynamicResource GalleryPaper}' BorderBrush='{DynamicResource GalleryEdge}'
          CornerRadius='10' BorderThickness='1' Padding='5' MinWidth='210' MaxHeight='{TemplateBinding MaxDropDownHeight}'>
        <ScrollViewer CanContentScroll='True' VerticalScrollBarVisibility='Auto' HorizontalScrollBarVisibility='Disabled'>
          <ItemsPresenter KeyboardNavigation.DirectionalNavigation='Contained'/>
        </ScrollViewer>
      </Border>
    </Popup>
  </Grid>
  <ControlTemplate.Triggers>
    <Trigger Property='SelectedIndex' Value='-1'><Setter TargetName='Empty' Property='Visibility' Value='Visible'/></Trigger>
    <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Shell' Property='BorderBrush' Value='{DynamicResource GalleryLink}'/></Trigger>
    <Trigger Property='IsKeyboardFocusWithin' Value='True'><Setter TargetName='Shell' Property='BorderBrush' Value='{DynamicResource FocusRing}'/></Trigger>
    <Trigger Property='IsDropDownOpen' Value='True'><Setter TargetName='Arrow' Property='Text' Value='&#xE70E;'/></Trigger>
  </ControlTemplate.Triggers>
</ControlTemplate>");
            galleryOptionTemplate=(ControlTemplate)XamlReader.Parse(@"
<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='ComboBoxItem'>
  <Border Name='Item' Height='38' CornerRadius='6' Background='Transparent' BorderThickness='1' Padding='10,0'>
    <DockPanel VerticalAlignment='Center'>
      <TextBlock Name='Check' Visibility='Hidden' Width='24' Text='&#xE73E;' FontFamily='Segoe MDL2 Assets' VerticalAlignment='Center'/>
      <ContentPresenter DockPanel.Dock='Right' Content='{TemplateBinding Tag}' VerticalAlignment='Center' TextElement.FontSize='12'/>
      <ContentPresenter VerticalAlignment='Center'/>
    </DockPanel>
  </Border>
  <ControlTemplate.Triggers>
    <Trigger Property='IsSelected' Value='True'>
      <Setter TargetName='Check' Property='Visibility' Value='Visible'/>
      <Setter TargetName='Item' Property='Background' Value='{DynamicResource GalleryTint}'/>
      <Setter Property='Foreground' Value='{DynamicResource GalleryLink}'/>
    </Trigger>
    <Trigger Property='IsHighlighted' Value='True'>
      <Setter TargetName='Item' Property='BorderBrush' Value='{DynamicResource GalleryLink}'/>
    </Trigger>
  </ControlTemplate.Triggers>
</ControlTemplate>");
        }
        Resources["GalleryPaper"]=surface;
        Resources["GalleryEdge"]=edge;
        Resources["GalleryLink"]=link;
        Resources["GalleryTint"]=tint;
        seriesPicker=new ComboBox{Width=150,Height=35,MaxDropDownHeight=286,FontSize=14,FontWeight=FontWeights.SemiBold,
            Cursor=Cursors.Hand,VerticalAlignment=VerticalAlignment.Center,BorderBrush=Contrast?ink:Brushes.Transparent,
            Template=galleryComboTemplate,ToolTip="选择主题系列    Alt + ↓"};
        AutomationProperties.SetName(seriesPicker,"主题系列");
        for(int i=0;i<seriesStarts.Length;i++){
            int start=seriesStarts[i],count=SeriesLength(start),movies=0;
            for(int n=start;n<start+count;n++)if(MotionSeconds(galleryKeys[n])>0)movies++;
            var item=new ComboBoxItem{Content=seriesNames[i],Tag=count+" 套"+(movies>0?" · "+movies+" 款动态":""),Template=galleryOptionTemplate,
                FontWeight=FontWeights.Normal,Foreground=ink};
            AutomationProperties.SetName(item,seriesNames[i]);
            AutomationProperties.SetHelpText(item,(string)item.Tag);
            seriesPicker.Items.Add(item);
        }
        seriesPicker.SelectionChanged+=delegate(object sender,SelectionChangedEventArgs e){
            if(!syncingSeries&&sender==seriesPicker)SelectSeries(seriesPicker.SelectedIndex);
        };
        Add(shelfBar,seriesPicker,Dock.Left);
        if(!showcase){
            savedTab=ShelfAction("\uE8F1","我的主题",OpenSaved);
            Add(shelfBar,savedTab,Dock.Left);
        }
    }

    void AddPager(DockPanel body){
        pageBar=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,
            Margin=new Thickness(0,3,0,1),Visibility=Visibility.Collapsed};
        previousPage=ShelfAction("\uE76B","上一页",()=>TurnPage(-1),true);
        nextPage=ShelfAction("\uE76C","下一页",()=>TurnPage(1),true);
        foreach(var b in new[]{previousPage,nextPage}){
            b.Width=40;b.Height=30;b.Padding=new Thickness();b.Margin=new Thickness();
        }
        previousPage.ToolTip="上一页    Page Up";nextPage.ToolTip="下一页    Page Down";
        AutomationProperties.SetAcceleratorKey(previousPage,"PageUp");AutomationProperties.SetAcceleratorKey(nextPage,"PageDown");
        pageNumberLabel=Text("",13);
        pageNumberLabel.Foreground=muted;
        pageNumberLabel.VerticalAlignment=VerticalAlignment.Center;
        pageNumberLabel.Margin=new Thickness(15,0,15,0);
        pageBar.Children.Add(previousPage);pageBar.Children.Add(pageNumberLabel);pageBar.Children.Add(nextPage);
        Add(body,pageBar,Dock.Bottom);
    }
    void Pager(int current,int pages,Action<int> select){
        visiblePage=current;flipPage=select;
        previousPage.IsEnabled=current>0;
        nextPage.IsEnabled=current<pages-1;
        pageNumberLabel.Text=(current+1)+"  /  "+Math.Max(1,pages);
        pageBar.Visibility=pages>1?Visibility.Visible:Visibility.Collapsed;
    }
    void TurnPage(int step){
        var button=step<0?previousPage:nextPage;
        if(flipPage==null||!button.IsEnabled)return;
        bool inGrid=galleryGrid.IsKeyboardFocusWithin,inBar=pageBar.IsKeyboardFocusWithin;
        flipPage(visiblePage+step);
        if(inGrid&&galleryGrid.Children.Count>0){
            var first=(Button)((Grid)galleryGrid.Children[0]).Children[0];first.Focus();
        }else if(inBar)(button.IsEnabled?button:step<0?nextPage:previousPage).Focus();
    }
}
