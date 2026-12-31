using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

sealed partial class DragonStudio
{
    bool ConfirmStudio(string heading,string message,string accept,string cancel){
        var dialog=new Window{
            Title="Codex Dragon  ·  外观中心",Icon=Icon,ShowInTaskbar=false,
            ResizeMode=ResizeMode.NoResize,WindowStartupLocation=WindowStartupLocation.CenterOwner,
            Width=Math.Min(424,SystemParameters.WorkArea.Width),SizeToContent=SizeToContent.Height,
            Background=surface,Foreground=ink,FontFamily=FontFamily,FontSize=FontSize,
            UseLayoutRounding=true,Owner=this
        };
        dialog.Resources[typeof(Button)]=Resources[typeof(Button)];
        dialog.Resources["FocusRing"]=Resources["FocusRing"];
        dialog.Resources["FocusInset"]=Resources["FocusInset"];
        dialog.SourceInitialized+=delegate{
            if(Contrast)return;
            int night=o.DarkStudio?1:0;
            var handle=new WindowInteropHelper(dialog).Handle;
            if(DwmSetWindowAttribute(handle,20,ref night,4)!=0)DwmSetWindowAttribute(handle,19,ref night,4);
        };
        var body=new StackPanel{Margin=new Thickness(24,19,24,17)};
        var row=new DockPanel();
        var icon=Symbol("\uE7BA",16);icon.Foreground=NoticeBrush;
        Add(row,new Border{Child=icon,Padding=new Thickness(10),Background=soft,CornerRadius=new CornerRadius(12),Margin=new Thickness(0,0,13,0)},Dock.Left);
        row.Children.Add(Text(heading,19));
        body.Children.Add(row);
        var explanation=Text(message,13,true);
        explanation.LineHeight=23;explanation.Margin=new Thickness(0,16,0,18);
        body.Children.Add(explanation);
        var actions=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right};
        var back=Btn(cancel,()=>dialog.DialogResult=false);
        back.IsDefault=true;back.IsCancel=true;
        var next=Btn(accept,()=>dialog.DialogResult=true);
        next.Foreground=NoticeBrush;
        next.BorderBrush=edge;next.BorderThickness=new Thickness(1);
        actions.Children.Add(back);actions.Children.Add(next);
        body.Children.Add(actions);dialog.Content=body;
        dialog.Loaded+=delegate{back.Focus();};
        return dialog.ShowDialog()==true;
    }
}
