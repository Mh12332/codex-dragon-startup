using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// Offscreen preview benchmark. Compile with the same framework, resources and
// optimization level as StudioTests. Run next to an isolated copy of assets/.
// StudioBench.exe         workspace preview, fixed 760 x 456
// StudioBench.exe studio  complete showcase, fixed 1165 x 712
// Each sample includes updating the visuals AND rendering a complete frame.
// "prepare" stops after layout, before the software raster pass. The numbers
// describe CPU-side WPF latencies, not live desktop refresh rates.
static class StudioBench
{
    const int Width=760, Height=456;
    static readonly Size View=new Size(Width,Height);
    static readonly Rect Bounds=new Rect(View);
    static readonly RenderTargetBitmap Frame=new RenderTargetBitmap(Width,Height,96,96,PixelFormats.Pbgra32);
    static readonly string[] Names={"astra","portrait","eye","soft"};
    static readonly ChatWallpaper.Options Sample=new ChatWallpaper.Options{IntroMode="full",AudioMode="mute"};
    static StudioPreview preview;

    static void Render(Stopwatch watch=null,double[] submission=null,int index=0)
    {
        preview.InvalidateVisual();
        preview.Measure(View);preview.Arrange(Bounds);preview.UpdateLayout();
        if(submission!=null)submission[index]=watch.Elapsed.TotalMilliseconds;
        Frame.Clear();
        Frame.Render(preview);
    }

    static void Measure(string label, int count, Action<int> change,FrameworkElement parent=null, RenderTargetBitmap target=null)
    {
        var watch=new Stopwatch();
        var times=new double[count];var submit=new double[count];
        var gc=GC.CollectionCount(0);
        for(int i=0;i<count;i++)
        {
            watch.Restart();
            change(i);
            if(target==null)Render(watch,submit,i);
            else
            {
                var el=(FrameworkElement)((DragonStudio)parent).Content;
                var size=new Size(target.PixelWidth,target.PixelHeight);
                el.Measure(size);el.Arrange(new Rect(size));el.UpdateLayout();
                submit[i]=watch.Elapsed.TotalMilliseconds;
                target.Clear();target.Render(el);
            }
            watch.Stop();
            times[i]=watch.Elapsed.TotalMilliseconds;
        }
        Array.Sort(times);Array.Sort(submit);
        Console.WriteLine("{0,-12} n={1,2} median={2,6:F2}ms p95={3,6:F2}ms mean={4,6:F2}ms Gen0={5} prepare={6:F2}ms",
            label,count,(times[(count-1)/2]+times[count/2])/2,times[(int)Math.Ceiling(count*.95)-1],
            times.Average(),GC.CollectionCount(0)-gc,(submit[(count-1)/2]+submit[count/2])/2);
    }

    static void Set(int i) { DragonStudio.ApplyPreset(Sample,Names[i%4],"full"); }

    static Button FindButton(DependencyObject node,string label)
    {
        var b=node as Button;
        if(b!=null&&(label.Equals(b.Content)||label==AutomationProperties.GetName(b)))return b;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++)
        {
            var child=FindButton(VisualTreeHelper.GetChild(node,i),label);
            if(child!=null)return child;
        }
        return null;
    }

    static void Studio()
    {
        Console.WriteLine("WPF art center 1165x712, dark showcase, tier {0}",RenderCapability.Tier>>16);
        var frame=new RenderTargetBitmap(1165,712,96,96,PixelFormats.Pbgra32);
        var watch=Stopwatch.StartNew();
        var dialog=StudioShowcase.Create((h,o)=>{});
        watch.Stop();
        Console.WriteLine("construct    {0:F2}ms",watch.Elapsed.TotalMilliseconds);
        Measure("first layout",1,i=>{},dialog,frame);
        int[] pages={1,2,3,4,7,8,9,10,0};
        Measure("warm pages",pages.Length,i=>dialog.Build(pages[i]),dialog,frame);
        Measure("pages",pages.Length*4,i=>dialog.Build(pages[i%pages.Length]),dialog,frame);
        dialog.SelectCollection("奇遇放映");
        string[] labels={"云端列车","星期五下班","BUG 捕获计划","深夜便利店"};
        Measure("cards",16,i=>{
            var b=FindButton((DependencyObject)dialog.Content,labels[i%4]);
            if(b==null||!b.IsEnabled)throw new InvalidOperationException(labels[i%4]);
            b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        },dialog,frame);
        dialog.SelectCollection("漫游手记");
        Measure("journey",16,i=>{
            var name=new[]{"深夜电台","薄荷缓存","月面漫游","海风编译"}[i%4];
            var button=FindButton((DependencyObject)dialog.Content,name);
            if(button==null||!button.IsEnabled)throw new InvalidOperationException(name);
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        },dialog,frame);
        Measure("zoom",8,i=>{
            var b=FindButton((DependencyObject)dialog.Content,i%2==0?"放大预览":"还原预览");
            if(b==null||!b.IsEnabled)throw new InvalidOperationException("zoom");
            b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        },dialog,frame);
        dialog.Close();
    }

    [STAThread]
    static void Main(string[] args)
    {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        if(SystemParameters.HighContrast)throw new InvalidOperationException("High contrast disables the preview.");
        foreach(string asset in new[]{DragonContext.AstraPath,DragonContext.PortraitPath,DragonContext.StillPath})
            if(!File.Exists(asset))throw new FileNotFoundException(asset);
        if(args.Contains("studio")){Studio();return;}
        var palette=new ClientColors(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"bench-empty-"+Guid.NewGuid().ToString("N")+".toml"));
        preview=new StudioPreview{Width=Width,Height=Height,Value=Sample,Palette=palette,Dark=true};
        Console.WriteLine("WPF software frame {0}x{1}, dark, tier {2}",Width,Height,RenderCapability.Tier>>16);
        for(int i=0;i<4;i++){Set(i);Render();}
        Measure("preset",32,Set);
        Set(1);Sample.Blur=0;Render();
        Measure("blur",32,i=>Sample.Blur=i<16?i+1:31-i);
        Sample.Blur=4;Sample.Zoom=150;Render();
        Measure("crop",48,i=>{Sample.CropX=i*2;Sample.CropY=100-i*2;});
        Measure("opacity",48,i=>Sample.Strength=i*2+1);
        Measure("mode",32,i=>preview.Dark=i%2==1);
    }
}
