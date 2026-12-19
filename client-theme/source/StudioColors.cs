using System;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

sealed partial class DragonStudio
{
    readonly BitmapSource[] thumbnails=new BitmapSource[3];
    void Preset(string title,string caption,string preset)
    {
        var button=Btn("",()=>ResetVisual(preset));
        button.Padding=new Thickness(7);
        button.Margin=new Thickness(0,3,1,3);
        button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        var row=new DockPanel();
        int i=preset=="astra"?2:preset=="portrait"?1:0;
        var path=i==2?DragonContext.AstraPath:i==0?DragonContext.StillPath:DragonContext.PortraitPath;
        if(thumbnails[i]==null && File.Exists(path))
        {
            try {
                var source=new BitmapImage();
                source.BeginInit();source.CacheOption=BitmapCacheOption.OnLoad;
                using(var stream=ThemeFile.PreviewStream(path)){
                    source.StreamSource=stream;source.DecodePixelWidth=360;source.EndInit();
                }
                source.Freeze();thumbnails[i]=source;
            } catch(IOException){} catch(NotSupportedException){}
        }
        var art=new ImageBrush(thumbnails[i]) {Stretch=Stretch.UniformToFill,AlignmentX=AlignmentX.Right};
        if(preset=="eye")art.Viewbox=new Rect(.5,.12,.46,.52);
        Add(row,new Border {Width=76,Height=46,Background=art,CornerRadius=new CornerRadius(5),
            Opacity=preset=="soft"?.45:1,Margin=new Thickness(0,0,12,0)},Dock.Left);
        var labels=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        var name=Text(title,14);name.FontWeight=FontWeights.SemiBold;name.Margin=new Thickness(0,0,0,3);
        var help=Text(caption,11,true);help.Margin=new Thickness();
        labels.Children.Add(name);labels.Children.Add(help);row.Children.Add(labels);
        System.Windows.Automation.AutomationProperties.SetName(button,title);
        button.Content=row;settings.Children.Add(button);
    }

    void BuildColors()
    {
        if(colors.Error!=null)
        {
            Heading("无法读取客户端配色");Note(colors.Error);
            Row(Btn("重新读取",()=>{colors.Reload();Build(7);}));return;
        }
        Heading(darkPreview?"深色方案":"浅色方案");
        Note("点击色块或输入色值。自选强调色将取消跟随。");
        ColorLine("强调色","accent");
        ColorLine("背景色","surface");
        ColorLine("前景色","ink");
        bool follow=colors.Get(darkPreview,"accentSource")=="chatgpt";
        followAccent=Flag("强调色跟随 ChatGPT",follow,v=>colors.Set(darkPreview,"accentSource",v?"chatgpt":"custom"));
        Range("对比度",Int32.Parse(colors.Get(darkPreview,"contrast")),0,100,v=>colors.Set(darkPreview,"contrast",v.ToString()),"");
        Heading("代码与技能");
        ColorLine("新增代码","diffAdded");
        ColorLine("删除代码","diffRemoved");
        ColorLine("技能","skill");
        Row(Btn("重新读取",()=>{
            if(!colors.Dirty || MessageBox.Show(this,"放弃两套未保存的配色，重新读取 Codex 当前设置？",Title,
                MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes){
                colors.Reload();Build(7);
            }
        }),Btn("撤销配色",()=>{colors.Reset();Build(7);}));
        Note("保存后写入 Codex 个性化设置。若当前窗口未刷新，重新打开客户端即可。");
    }

    void ColorLine(string label,string key)
    {
        var row=new DockPanel{Margin=new Thickness(0,3,4,3)};
        bool dark=darkPreview;
        string value=colors.Get(dark,key);
        var input=new TextBox{Text=value,Width=100,FontFamily=new FontFamily("Consolas"),FontSize=14,
            CharacterCasing=CharacterCasing.Upper,VerticalContentAlignment=VerticalAlignment.Center,
            Padding=new Thickness(10,4,5,4),Height=32,Background=soft,Foreground=ink,CaretBrush=ink,
            BorderBrush=Brushes.Transparent,BorderThickness=new Thickness(1)};
        System.Windows.Automation.AutomationProperties.SetName(input,label+"色值");
        Add(row,input,Dock.Right);
        var swatch=Btn("",()=>{
            using(var picker=new System.Windows.Forms.ColorDialog()){
                picker.FullOpen=true;
                picker.Color=System.Drawing.ColorTranslator.FromHtml(colors.Get(dark,key));
                if(picker.ShowDialog()!=System.Windows.Forms.DialogResult.OK)return;
                colors.Set(dark,key,String.Format("#{0:X2}{1:X2}{2:X2}",picker.Color.R,picker.Color.G,picker.Color.B));
                Build(7);
            }
        });
        swatch.Width=48;swatch.Height=30;swatch.Margin=new Thickness(6,1,8,1);swatch.Padding=new Thickness();
        var chip=new Border{Background=B(value),Width=48,Height=30,CornerRadius=new CornerRadius(7),BorderBrush=B("#4083819B"),BorderThickness=new Thickness(1)};
        swatch.Background=Brushes.Transparent;swatch.Content=chip;
        swatch.HorizontalContentAlignment=HorizontalAlignment.Stretch;swatch.ToolTip="选择"+label;
        System.Windows.Automation.AutomationProperties.SetName(swatch,"选择"+label);
        Add(row,swatch,Dock.Right);
        var text=Text(label);text.VerticalAlignment=VerticalAlignment.Center;row.Children.Add(text);
        settings.Children.Add(row);
        bool correcting=false;
        input.TextChanged+=delegate {
            if(correcting)return;
            string hex=input.Text.Trim();
            if(!Regex.IsMatch(hex,@"^#?[0-9A-Fa-f]{6}$"))
            {
                input.BorderBrush=B("#D14354");save.IsEnabled=false;
                state.Text="请输入六位色值，例如 #A67DF2";return;
            }
            if(hex[0]!='#')hex="#"+hex;
            input.BorderBrush=Brushes.Transparent;
            colors.Set(dark,key,hex);
            if(key=="accent" && followAccent!=null)followAccent.IsChecked=false;
            chip.Background=B(hex);
            Refresh();
        };
        input.LostKeyboardFocus+=delegate {
            string valid=colors.Get(dark,key);
            if(input.Text!=valid) { correcting=true;input.Text=valid;correcting=false;input.BorderBrush=Brushes.Transparent;Refresh(); }
        };
        input.KeyDown+=delegate(object sender,KeyEventArgs e) {
            if(e.Key==Key.Enter){ e.Handled=true;input.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next)); }
        };
    }

    CheckBox followAccent;
}
