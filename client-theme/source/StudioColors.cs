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
    void BuildColors()
    {
        if(colors.Error!=null)
        {
            Heading("无法读取客户端配色");Note(colors.Error);
            Row(Btn("重新读取",()=>{ResetClientColors(true);Build(7);}));return;
        }
        Pick("Codex 外观",String.Join("|",clientModeLabels),String.Join("|",clientModes),colors.Mode,ChooseMode,"外观模式");
        Note(showcase?"体验模式不会写入客户端设置。":
            "与左下角的选择同步。保存后更改 Codex 桌面端的外观，不改变 Windows 设置。");
        if(o.Enabled&&!o.NativeLaunch)settings.Children.Add(ThemeColorButton());
        Heading(darkPreview?"深色方案":"浅色方案");
        Note("点击色块或输入色值。选定强调色后将自动切为自选。");
        ColorLine("强调色","accent");
        ColorLine("背景色","surface");
        ColorLine("前景色","ink");
        bool follow=colors.Get(darkPreview,"accentSource")=="chatgpt";
        followAccent=Flag("强调色跟随 ChatGPT",follow,v=>colors.Set(darkPreview,"accentSource",v?"chatgpt":"custom"));
        followAccent.ToolTip="跟随时保留本地色值供预览，实际强调色由 ChatGPT 决定。";
        Range("对比度",Int32.Parse(colors.Get(darkPreview,"contrast")),0,100,v=>colors.Set(darkPreview,"contrast",v.ToString()),"");
        Heading("代码与技能");
        ColorLine("新增代码","diffAdded");
        ColorLine("删除代码","diffRemoved");
        ColorLine("技能","skill");
        Row(Btn("重新读取",()=>{
            if(!colors.Dirty || MessageBox.Show(this,"放弃未保存的模式和配色，重新读取 Codex 当前设置？",Title,
                MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes){
                ResetClientColors(true);Build(7);
            }
        }),Btn("撤销配色",()=>{ResetClientColors(false);Build(7);}));
        if(!showcase && colors.UndoToken!=null){
            Heading("上次保存的配色");
            var restore=Btn("恢复上次配色",()=>{
                colors.StagePaletteUndo();
                initial.DarkStudio=ClientAppearance.IsDark(colors.OriginalCopy().Mode,initial.DarkStudio);
                SyncMode();Build(7);
                LibraryStatus("已载入上次保存前的配色，可对照查看。保存后生效。");
            });
            restore.ToolTip="只恢复上一次写入的配色和深浅设置。若这些项目已在别处更改，将保留当前设置。";
            Row(restore);
            Note("仅载入上次修改的项目，保存后生效。撤销配色可放弃当前草稿。");
        }
        Note("若保存后当前窗口未刷新，重新打开 Codex 即可。");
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
            comparing=false;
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
