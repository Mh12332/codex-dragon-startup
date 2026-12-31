using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

sealed partial class DragonStudio
{
    // All three controls edit the same Codex preference as the palette page.
    // The sidebar remains attached when two modes resolve to the same colour.
    static readonly string[] clientModes={"system","light","dark"};
    static readonly string[] clientModeLabels={"跟随系统","浅色","深色"};
    static readonly string[] clientModeIcons={"\uE7F4","\uE706","\uE708"};
    static readonly FontFamily clientModeGlyphs=new FontFamily("Segoe MDL2 Assets");
    readonly Button[] clientModeButtons=new Button[3];
    TextBlock clientModeTitle,clientModeState;

    StackPanel ClientModeRail(){
        var panel=new StackPanel();
        AutomationProperties.SetName(panel,"Codex 外观");
        var header=new DockPanel{Margin=new Thickness(1,0,1,6)};
        clientModeTitle=new TextBlock{Text="Codex 外观",Foreground=NavInk,FontSize=12,FontWeight=FontWeights.SemiBold};
        clientModeState=new TextBlock{FontSize=11,VerticalAlignment=VerticalAlignment.Center};
        Add(header,clientModeTitle,Dock.Left);
        header.Children.Add(clientModeState);
        panel.Children.Add(header);
        var grid=new Grid();
        for(int i=0;i<clientModes.Length;i++){
            grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(i==0?1.55:1,GridUnitType.Star)});
            grid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
            string mode=clientModes[i];
            var button=clientModeButtons[i]=Btn("",()=>StageClientMode(mode));
            button.Margin=new Thickness();button.Padding=new Thickness();
            button.Content=new TextBlock{Text=clientModeLabels[i],FontSize=12,TextAlignment=TextAlignment.Center};
            AutomationProperties.SetName(button,i==0?"Codex 跟随系统":clientModeLabels[i]+"界面");
            ToolTipService.SetShowOnDisabled(button,true);
            grid.Children.Add(button);
        }
        panel.Children.Add(new Border{Child=grid,Padding=new Thickness(3),CornerRadius=new CornerRadius(11),
            Background=Contrast?SystemColors.WindowBrush:B("#EE292E47"),
            BorderBrush=Contrast?SystemColors.WindowTextBrush:B("#47576585"),BorderThickness=new Thickness(1)});
        return panel;
    }

    void AdaptClientMode(bool shortWindow){
        nightToggle.Margin=compactRail?new Thickness(10,5,10,10):new Thickness(11,6,11,shortWindow?9:15);
        clientModeTitle.Visibility=compactRail?Visibility.Collapsed:Visibility.Visible;
        clientModeState.TextAlignment=compactRail?TextAlignment.Center:TextAlignment.Right;
        for(int i=0;i<clientModeButtons.Length;i++){
            var button=clientModeButtons[i];
            Grid.SetColumn(button,compactRail?0:i);
            Grid.SetColumnSpan(button,compactRail?3:1);
            Grid.SetRow(button,compactRail?i:0);
            button.Height=shortWindow?26:30;
            var content=(TextBlock)button.Content;
            content.Text=compactRail?clientModeIcons[i]:clientModeLabels[i];
            content.FontSize=compactRail?15:12;
            content.FontFamily=compactRail?clientModeGlyphs:FontFamily;
        }
    }

    void StageClientMode(string mode){
        if(comparing || libraryBusy || colors.Error!=null || colors.Mode==mode)return;
        ChooseMode(mode);
        Build(page);
    }

    void SyncClientModeRail(){
        if(nightToggle==null)return;
        bool failed=colors.Error!=null;
        string active=(comparing?baseline:colors).Mode;
        string status=failed?"读取失败":comparing?"原样":showcase?"仅预览":colors.ModeDirty?"待保存":o.DarkStudio?"当前深色":"当前浅色";
        string help=failed?"无法读取 Codex 设置。请在「客户端配色」重新读取。":
            comparing?"正在查看保存的外观，返回修改后可切换。":
            showcase?"仅切换体验外观，不会写入 Codex。":
            "选择后预览，点击「"+(offline?"保存设置":"保存并应用")+"」后同步到 Codex。不会修改 Windows 设置。";
        clientModeState.Text=status;
        clientModeState.Foreground=Contrast?NavInk:failed||colors.ModeDirty?B("#FFDB9C"):B("#BEC6E6");
        nightToggle.ToolTip=help;
        ToolTipService.SetShowOnDisabled(nightToggle,true);
        for(int i=0;i<clientModeButtons.Length;i++){
            var button=clientModeButtons[i];
            bool selected=!failed && clientModes[i]==active;
            button.IsEnabled=!failed;
            button.Background=!selected?Brushes.Transparent:Contrast?SystemColors.HighlightBrush:B("#DBE1FF");
            button.Foreground=!selected?NavInk:Contrast?SystemColors.HighlightTextBrush:B("#20253D");
            button.FontWeight=selected?FontWeights.SemiBold:FontWeights.Normal;
            button.ToolTip="Codex · "+clientModeLabels[i]+(selected?"（"+status+"）":"")+"\n"+help;
            AutomationProperties.SetItemStatus(button,selected?"已选择 · "+status:"");
            AutomationProperties.SetHelpText(button,help);
        }
    }
}
