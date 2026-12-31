using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// All artwork stays local. Select the nearest tested accent palette by a
// saturation-weighted histogram, so a white margin never dominates a picture.
static class DragonFinish
{
    internal static bool Economy(ChatWallpaper.Options value)
    {
        if(value.Energy=="save")return true;
        if(value.Energy=="quality")return false;
        try {
            var p=System.Windows.Forms.SystemInformation.PowerStatus;
            return p.PowerLineStatus==System.Windows.Forms.PowerLineStatus.Offline ||
                System.Windows.Forms.SystemInformation.TerminalServerSession ||
                Environment.ProcessorCount<=2;
        } catch(InvalidOperationException){return false;}
    }
    internal static string Extract(string file){
        ThemeFile.Validate(file);
        var small=new BitmapImage();
        using(var f=ThemeFile.PreviewStream(file)){
            small.BeginInit();
            small.CacheOption=BitmapCacheOption.OnLoad;
            small.StreamSource=f;small.DecodePixelWidth=80;small.DecodePixelHeight=48;
            small.EndInit();small.Freeze();
        }
        var image=new FormatConvertedBitmap(small,PixelFormats.Bgra32,null,0);
        var bytes=new byte[image.PixelWidth*image.PixelHeight*4];
        image.CopyPixels(bytes,image.PixelWidth*4,0);
        var scores=new double[24];
        int purple=0,vermilion=0,sun=0;
        for(int i=0;i<bytes.Length;i+=4){
            double r=bytes[i+2],g=bytes[i+1],b=bytes[i];
            double hi=Math.Max(r,Math.Max(g,b)),lo=Math.Min(r,Math.Min(g,b)),delta=hi-lo;
            if(bytes[i+3]>=180){
                if(b>=r+14&&r>=g+4&&b>50&&g<85)purple++;
                if(r>155&&r>2.3*g&&r>2.3*b)vermilion++;
                if(r>177&&g>135&&b<86&&r>=g)sun++;
            }
            if(bytes[i+3]<100||delta<15||hi<40)continue;
            double h=hi==r?(g-b)/delta:hi==g?2+(b-r)/delta:4+(r-g)/delta;
            int n=(int)Math.Round((h+6)*4)%24;
            double w=Math.Sqrt(delta)*(1-Math.Abs(hi+lo-255)/512);
            scores[n]+=w;scores[(n+1)%24]+=w*.6;scores[(n+23)%24]+=w*.6;
        }
        // A warm subject against a separate indigo ground wants two accents.
        double total=image.PixelWidth*image.PixelHeight;
        if(purple>.07*total&&vermilion>.055*total&&sun>.014*total)return "duet";
        int best=0;for(int i=1;i<24;i++)if(scores[i]>scores[best])best=i;
        if(scores[best]==0)return "dawn";
        if(best<=2)return "ember";
        if(best<=4)return "dawn";
        if(best<=12)return "lagoon";
        if(best<=14)return "glacier";
        if(best<=16)return "frost";
        if(best<=19)return "violet";
        return best<=21?"rose":"petal";
    }
}

sealed partial class DragonStudio
{
    void MixPart(string name,string selected,Action<string> edit){
        var row=new DockPanel{Margin=new Thickness(0,3,3,4)};
        var caption=Text(name);caption.Width=85;caption.VerticalAlignment=VerticalAlignment.Center;
        Add(row,caption,Dock.Left);
        var box=new ComboBox{MinWidth=115,Height=34,MaxDropDownHeight=290,
            Foreground=ink,Background=soft,BorderBrush=edge,VerticalContentAlignment=VerticalAlignment.Center};
        AutomationProperties.SetName(box,name+"纹样");
        if(galleryComboTemplate!=null&&!Contrast)box.Template=galleryComboTemplate;
        for(int i=-1;i<StudioMotifs.Names.Length;i++){
            string label=i<0?"跟随主题":StudioMotifs.Names[i];
            var option=new ComboBoxItem{Content=label,Foreground=ink,Background=surface,Tag=""};
            if(galleryOptionTemplate!=null&&!Contrast)option.Template=galleryOptionTemplate;
            box.Items.Add(option);
        }
        box.SelectedIndex=Array.IndexOf(StudioMotifs.Keys,selected)+1;
        box.SelectionChanged+=delegate{
            int i=box.SelectedIndex-1;
            if(i < -1||i>=StudioMotifs.Keys.Length)return;
            edit(i<0?null:StudioMotifs.Keys[i]);comparing=false;Refresh();
        };
        row.Children.Add(box);settings.Children.Add(row);
    }
    void TaskCenterSettings(){
        Heading("托盘任务中心");
        var summary=Flag("统计本机并行任务",o.TaskOverview,v=>o.TaskOverview=v);
        var alerts=Flag("接收桌面通知",o.TaskOverview&&o.TaskAlerts,v=>{
            if(o.TaskOverview)o.TaskAlerts=v;
        });
        var detail=Text("",12,true);
        detail.Margin=new Thickness(45,0,3,8);
        settings.Children.Add(detail);
        var privacy=new DockPanel();
        var badge=Symbol("\uE72E",14);
        badge.Foreground=link;badge.VerticalAlignment=VerticalAlignment.Top;
        badge.Margin=new Thickness(0,3,8,0);
        Add(privacy,badge,Dock.Left);
        var local=Text(showcase?"仅供体验，不读取本机任务，也不发送通知。":
            "开启后仅读取本机任务事件。两项设置均独立于主题。",12,true);
        local.Margin=new Thickness(0);
        privacy.Children.Add(local);
        settings.Children.Add(new Border{Background=Contrast?surface:soft,CornerRadius=new CornerRadius(8),
            Margin=new Thickness(0,1,3,0),Padding=new Thickness(10,9,10,9),Child=privacy});
        AutomationProperties.SetHelpText(summary,local.Text);
        Action update=()=>{
            alerts.IsEnabled=o.TaskOverview;
            alerts.IsChecked=o.TaskOverview&&o.TaskAlerts;
            alerts.Foreground=o.TaskOverview?ink:muted;
            alerts.Opacity=o.TaskOverview||Contrast?1:.77;
            detail.Text=o.TaskOverview?"提醒待确认事项及任务结果。":"开启本机统计后可设置通知。";
            alerts.ToolTip=o.TaskOverview?"在任务待确认、完成、失败或中止时提醒。":detail.Text;
            AutomationProperties.SetHelpText(alerts,(string)alerts.ToolTip);
        };
        summary.Click+=delegate{update();};
        update();
    }
    void MixingSettings(){
        TaskCenterSettings();
        Heading("分区纹样");
        MixPart("聊天顶栏",o.HeaderMotif,v=>o.HeaderMotif=v);
        MixPart("侧边导航",o.NavigationMotif,v=>o.NavigationMotif=v);
        MixPart("消息内容",o.MessageMotif,v=>o.MessageMotif=v);
        MixPart("输入框",o.ComposerMotif,v=>o.ComposerMotif=v);
        Flag("像素切角与点阵边线",o.PixelTrim,v=>o.PixelTrim=v);
        Row(Btn("恢复统一纹样",()=>{o.HeaderMotif=o.NavigationMotif=o.MessageMotif=o.ComposerMotif=null;o.PixelTrim=false;Build(page);}),
            Btn("选择壁纸",()=>Build(1)));
        Heading("画面取色");
        var selected=Text("当前点缀色为"+toneLabels[Array.IndexOf(CrownArt.Hues,CrownArt.Hue(o.CrownHue))],12,true);
        Row(Btn("从壁纸提取",()=>{
            o.CrownHue=DragonFinish.Extract(o.Image??DragonContext.StillPath);
            comparing=false;selected.Text="已匹配"+toneLabels[Array.IndexOf(CrownArt.Hues,o.CrownHue)];Refresh();
        },true),Btn("手动选色",()=>Build(8)));
        settings.Children.Add(selected);
        Note("自动匹配最接近的深浅双色板，保留客户端原有文字配色。");
        Pick("运行偏好","自动|精细|节能","auto|quality|save",o.Energy,v=>o.Energy=v);
        Note("自动模式在使用电池、远程桌面或低配设备上暂停连续动效，保留静帧。");
        Row(CommandButton("\uE9D2","优化中心",()=>Build(OptimizePage)));
        if(!showcase)Row(Btn("保存为主题",SaveAsTheme));
    }
}
