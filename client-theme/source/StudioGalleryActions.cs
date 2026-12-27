using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;

sealed partial class DragonStudio
{
    static void FadeArtwork(IAnimatable target,DependencyProperty property,double from){
        if(!SystemParameters.ClientAreaAnimation||Contrast)return;
        target.BeginAnimation(property,new DoubleAnimation{
            From=from,Duration=TimeSpan.FromMilliseconds(160),FillBehavior=FillBehavior.Stop,
            EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut}
        });
    }
    void UpdateFavorite(){
        if(favoriteTheme==null)return;
        bool enabled=CanFavorite, active=enabled&&IsFavorite;
        favoriteTheme.IsEnabled=enabled;
        string label=active?"取消收藏":"收藏主题";
        AutomationProperties.SetName(favoriteTheme,label);
        var glyph=(TextBlock)((StackPanel)favoriteTheme.Content).Children[0];
        glyph.Text=active?"\uE735":"\uE734";
        glyph.Foreground=Contrast?ink:active?eyebrow.Foreground:Brushes.White;
        favoriteTheme.ToolTip=enabled?label+"    右键查看收藏":showcase?"选择一套内置主题后即可收藏":"请先选择一套主题，或将自定义外观存入「我的主题」";
    }
    static ControlTemplate galleryMenuTemplate,galleryMenuEntry;
    void ShowGalleryMenu(){
        CreateGalleryMenu().IsOpen=true;
    }
    internal ContextMenu CreateGalleryMenu(){
        // Retain native menu focus, dismissal and keyboard behaviour.
        if(galleryMenuTemplate==null){
            galleryMenuTemplate=(ControlTemplate)XamlReader.Parse(@"
<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='ContextMenu'>
  <Border Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1' CornerRadius='12' Padding='6'>
    <StackPanel IsItemsHost='True' KeyboardNavigation.DirectionalNavigation='Cycle'/>
  </Border>
</ControlTemplate>");
            galleryMenuEntry=(ControlTemplate)XamlReader.Parse(@"
<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='MenuItem'>
  <Border Name='Panel' Background='Transparent' MinWidth='172' Padding='12,10' CornerRadius='7'>
    <DockPanel><ContentPresenter DockPanel.Dock='Left' ContentSource='Icon' Margin='0,0,12,0'/>
      <ContentPresenter ContentSource='Header' VerticalAlignment='Center'/>
    </DockPanel>
  </Border>
  <ControlTemplate.Triggers>
    <Trigger Property='IsHighlighted' Value='True'>
      <Setter TargetName='Panel' Property='Background' Value='{DynamicResource GalleryTint}'/>
      <Setter Property='Foreground' Value='{DynamicResource GalleryLink}'/>
    </Trigger>
  </ControlTemplate.Triggers>
</ControlTemplate>");
        }
        var menu=new ContextMenu{Template=galleryMenuTemplate,PlacementTarget=moreTheme,
            Placement=PlacementMode.Bottom,VerticalOffset=5,HorizontalOffset=moreTheme.ActualWidth-186,
            Background=surface,Foreground=ink,BorderBrush=edge,FontFamily=FontFamily,FontSize=13};
        menu.Resources["GalleryTint"]=tint;menu.Resources["GalleryLink"]=link;
        Action<string,string,string,Action> command=(icon,name,tip,run)=>{
            var item=new MenuItem{Header=name,Icon=Symbol(icon),ToolTip=tip,Template=galleryMenuEntry};
            AutomationProperties.SetName(item,name);
            item.Click+=delegate{
                try{run();}catch(Exception error){LibraryStatus(error.Message,true);}
            };
            menu.Items.Add(item);
        };
        if(!showcase)command("\uE8E5","导入主题","选择 .dragon 文件，也可以拖到首页。",Import);
        command("\uE792","导出主题","导出当前外观，客户端配色单独保存。",Export);
        command("\uE777","恢复原生外观","关闭片头、壁纸与顶栏装饰，保留配色。",()=>ResetVisual("native"));
        return menu;
    }
}
