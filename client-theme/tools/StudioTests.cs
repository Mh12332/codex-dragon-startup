using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

class StudioTests {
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
        value.SidebarMode="art";value.Strength=63;value.Edge=95;value.Reading=49;value.ReadWidth=57;
        value.Enabled=false;if(!value.NeedsSession)throw new Exception("art without chat");
        value.Enabled=true;
        File.WriteAllText(Path.Combine(folder,"chat-wallpaper-layout.json"),"{\"SharedWidth\":1302,\"SharedHeight\":793,\"SideWidth\":297}");
        foreach(bool dark in new[]{false,true}){
            value.DarkStudio=dark;
            var dialog=new DragonStudio(store,value,()=>"聊天壁纸已连接  ·  窗口已关联官方应用",(h,o)=>{});
            for(int i=0;i<7;i++){
                dialog.Build(i);
                var el=(FrameworkElement)dialog.Content;
                var size=new Size(1100,675);
                el.Measure(size);el.Arrange(new Rect(size));el.UpdateLayout();
                var bmp=new RenderTargetBitmap(1100,675,96,96,PixelFormats.Pbgra32);
                bmp.Render(el);
                var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));
                using(var f=File.Create(Path.Combine(folder,(dark?"dark":"light")+i+".png")))enc.Save(f);
            }
            dialog.Close();
        }
        Console.WriteLine("14 studio views OK");
    }
}
