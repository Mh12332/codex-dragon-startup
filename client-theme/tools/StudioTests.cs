using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Collections.Generic;
using System.Linq;

class StudioTests {
    static bool RemovedEntry(string label){
        return !string.IsNullOrEmpty(label) && (label.Contains("Skydive") || label.Contains("客户端更新") ||
            label.Contains("下载与更新") || label.Contains("启动与更新"));
    }
    static IEnumerable<T> Find<T>(DependencyObject el) where T:DependencyObject {
        if(el is T) yield return (T)el;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(el);++i)
            foreach(var child in Find<T>(VisualTreeHelper.GetChild(el,i)))yield return child;
    }
    static void PaletteFlow(DragonStudio dialog,string sample){
        Action measure=()=>{
            var content=(FrameworkElement)dialog.Content;
            var size=new Size(1165,712);
            content.Measure(size);content.Arrange(new Rect(size));content.UpdateLayout();
        };
        Action<string> click=label=>{
            var target=Find<Button>((FrameworkElement)dialog.Content).First(b=>label.Equals(b.Content)||label==AutomationProperties.GetName(b));
            if(!target.IsEnabled)throw new Exception("Disabled button "+label);
            target.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));measure();
        };
        Func<TextBox> field=()=>Find<TextBox>((FrameworkElement)dialog.Content).First(t=>AutomationProperties.GetName(t)=="强调色色值");
        string original=File.ReadAllText(sample);
        measure();
        field().Text="A032CC";
        if(field().Text!="A032CC" || Find<CheckBox>((FrameworkElement)dialog.Content).First().IsChecked==true)
            throw new Exception("Color editor did not switch to custom accent");
        click("撤销配色");
        if(field().Text!="#A67DF2" || File.ReadAllText(sample)!=original)throw new Exception("undo palette");
        click("深色");
        field().Text="#DDBB99";
        click("浅色");
        if(field().Text!="#A67DF2" || File.ReadAllText(sample)!=original)throw new Exception("light/dark isolation");
        click("保存并应用");
        var saved=new ClientColors(sample);
        if(saved.Get(true,"accent")!="#DDBB99"||saved.Get(true,"accentSource")!="custom"||!dialog.ColorsSaved)
            throw new Exception("save palette");
        Console.WriteLine("PASS tray to palette, HEX, undo, light/dark switch and save");
    }
    [STAThread] static void Main(){
        var root=Path.GetFullPath("client-theme");
        var folder=Path.Combine(root,"bin","StudioTests");
        Directory.CreateDirectory(folder);
        string art=Path.Combine(root,"assets/intro-eye.png");
        var store=new ChatWallpaper(folder,art);
        var value=new ChatWallpaper.Options{IntroMode="full",AudioMode="all",TopLight=true,Enabled=true,Strength=50,SidebarMode="independent"};
        value.Sidebar.Image=Path.Combine(root,"assets/intro-portrait.png");
        value.Sidebar.Strength=30;value.Sidebar.Blur=10;value.Sidebar.CropX=79;
        value.Blur=5;value.CropX=0;
        store.Save(value);
        var copy=store.Read(new DragonContext.Preferences());
        var export=Path.Combine(folder,"roundtrip.dragon");
        ThemeFile.Write(export,copy);
        var next=ThemeFile.Read(export,store);
        if(!File.Exists(next.Sidebar.Image)||next.Sidebar.CropX!=79||next.Music!=34||next.Strength!=50)throw new Exception("theme roundtrip");
        Console.WriteLine("theme roundtrip OK");
        var movie=Path.Combine(root,"assets/Astra.mp4");
        if(File.Exists(movie)){
            next.Image=movie;
            ThemeFile.Write(export,next);
            var restored=ThemeFile.Read(export,store);
            if(!ThemeFile.IsMovie(restored.Image)||!File.ReadAllBytes(restored.Image).SequenceEqual(File.ReadAllBytes(movie)))
                throw new Exception("Movie theme roundtrip");
            using(var cover=ThemeFile.PreviewStream(restored.Image))
                if(BitmapFrame.Create(cover).PixelWidth<1)throw new Exception("Movie preview");
            Console.WriteLine("PASS MP4 import/export and embedded cover");
        }
        value.OrbitOpacity=47;
        ThemeFile.Write(export,new ChatWallpaper.Options{IntroMode="full",AudioMode="all",SidebarMode="orbit",OrbitOpacity=47,Enabled=false});
        var orbit=ThemeFile.Read(export,store);
        if(!orbit.NeedsSession||orbit.SidebarMode!="orbit"||orbit.OrbitOpacity!=47)
            throw new Exception("orbit without chat / roundtrip");
        Console.WriteLine("PASS orbit without chat and theme roundtrip");
        value.SidebarMode="art";value.Strength=63;value.Edge=95;value.Reading=49;value.ReadWidth=57;
        value.Enabled=false;if(!value.NeedsSession)throw new Exception("art without chat");
        value.Enabled=true;
        File.WriteAllText(Path.Combine(folder,"chat-wallpaper-layout.json"),"{\"SharedWidth\":1302,\"SharedHeight\":793,\"SideWidth\":297}");
        foreach(bool dark in new[]{false,true}){
            value.SidebarMode=dark?"orbit":"art";
            value.DarkStudio=dark;
            var sample=Path.Combine(folder,"sample.toml");
            File.WriteAllText(sample,"[desktop]\nappearanceTheme = \""+(dark?"dark":"light")+"\"\n[desktop.appearanceLightChromeTheme]\nsurface = \"#ECE2FF\"\nink = \"#334B6F\"\n[desktop.appearanceDarkChromeTheme]\nsurface = \"#100B16\"\nink = \"#DBE7FF\"\n");
            var dialog=new DragonStudio(store,value,()=>"聊天壁纸已连接  ·  窗口已关联官方应用\n龙娘启动 · 完整 · 片头已正常结束",(h,o)=>{},new ClientColors(sample));
            for(int i=0;i<8;i++){
                dialog.Build(i);
                var el=(FrameworkElement)dialog.Content;
                var size=new Size(1165,712);
                el.Measure(size);el.Arrange(new Rect(size));el.UpdateLayout();
                if(Find<TextBlock>(el).Any(t=>RemovedEntry(t.Text)) ||
                   Find<Button>(el).Any(b=>RemovedEntry(AutomationProperties.GetName(b)) || RemovedEntry(b.Content as string)))
                    throw new Exception("Unexpected launcher control on page "+i);
                if(i==0 || i==5){
                    bool launched=false;
                    dialog.LaunchWorkspace=()=>launched=true;
                    Find<Button>(el).Single(b=>new[]{"启动客户端","返回客户端"}.Contains(AutomationProperties.GetName(b)))
                        .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    if(!launched)throw new Exception("Workspace launch on page "+i);
                }
                if(i==1&&File.Exists(movie)){
                    var preset=Find<Button>(el).First(b=>"星轨 · 动态壁纸".Equals(b.Content));
                    preset.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    el=(FrameworkElement)dialog.Content;
                    el.Measure(size);el.Arrange(new Rect(size));el.UpdateLayout();
                    var draft=Find<StudioPreview>(el).First().Value;
                    if(!ThemeFile.IsMovie(draft.Image)||draft.Blur!=0||draft.CropY!=0)throw new Exception("Movie preset");
                }
                var bmp=new RenderTargetBitmap(1165,712,96,96,PixelFormats.Pbgra32);
                bmp.Render(el);
                var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));
                using(var f=File.Create(Path.Combine(folder,(dark?"dark":"light")+i+".png")))enc.Save(f);
                if(i==7 || i==1 || i==0 || i==5 || i==4){
                    size=new Size(858,512);el.Measure(size);el.Arrange(new Rect(size));el.UpdateLayout();
                    bmp=new RenderTargetBitmap(858,512,96,96,PixelFormats.Pbgra32);bmp.Render(el);
                    enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));
                    using(var f=File.Create(Path.Combine(folder,(dark?"dark":"light")+i+"-compact.png")))enc.Save(f);
                }
            }
            int actions=0;
            using(var menu=new DragonMenu(()=>actions|=1,i=>dialog.Build(i),()=>{},()=>{},()=>{})){
                menu.LaunchNative=()=>actions|=2;
                menu.UpdateState(dark,true,"full");
                var items=menu.Items.Cast<System.Windows.Forms.ToolStripItem>();
                if(items.Any(item=>RemovedEntry(item.Text)))throw new Exception("Unexpected tray entry");
                items.Single(item=>item.Text=="启动或唤回客户端").PerformClick();
                items.Single(item=>item.Text=="从官方入口启动").PerformClick();
                if(actions!=3)throw new Exception("tray routing");
                Console.WriteLine("PASS simplified studio and tray, workspace and native callbacks");
                menu.PerformLayout();
                menu.Size=menu.GetPreferredSize(System.Drawing.Size.Empty);
                using(var bmp=new System.Drawing.Bitmap(menu.Width,menu.Height)){
                    menu.DrawToBitmap(bmp,new System.Drawing.Rectangle(0,0,bmp.Width,bmp.Height));
                    bmp.Save(Path.Combine(folder,dark?"dark-menu.png":"light-menu.png"));
                }
                dialog.Build(0);
                menu.Items.Cast<System.Windows.Forms.ToolStripItem>().Single(x=>x.Text=="客户端配色").PerformClick();
                PaletteFlow(dialog,sample);
            }
        }
        Console.WriteLine("16 studio views + 2 menus OK");
    }
}
