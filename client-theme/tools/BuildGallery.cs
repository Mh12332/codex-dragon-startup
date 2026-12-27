using System;
using System.IO;
using System.Windows.Media.Imaging;

// Build-time display cache only. The wallpaper and theme export always use
// the original PNG. A changed file size falls back to the original at runtime.
static class BuildGallery
{
    [STAThread]
    static void Main(string[] files)
    {
        var output = Directory.CreateDirectory(files[0]);
        for (int index = 1; index < files.Length; index++)
        {
            var file = new FileInfo(files[index]);
            string target = Path.Combine(output.FullName, file.Name + "." + file.Length + ".jpg");
            var source = new BitmapImage();
            source.BeginInit();
            source.CacheOption = BitmapCacheOption.OnLoad;
            source.DecodePixelWidth = 1280;
            using (var input = file.OpenRead())
            {
                source.StreamSource = input;
                source.EndInit();
            }
            var encoder = new JpegBitmapEncoder { QualityLevel = 93 };
            encoder.Frames.Add(BitmapFrame.Create(source));
            using (var stream = File.Create(target)) encoder.Save(stream);
        }
    }
}
