// Inspect the unpacked local build, not a new compilation of the UI.
// Compile into bin with the same WPF references as build.ps1. Run with
// the extracted release directory and bin/chat-wallpaper.js as arguments.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

public sealed class ReleaseProbe : MarshalByRefObject
{
    [STAThread] public static void Main(string[] args)
    {
        if (args.Length != 2) throw new ArgumentException("release-directory bundled-js");
        var host = Assembly.GetExecutingAssembly();
        var domain = AppDomain.CreateDomain("OfflineShowcase", null,
            new AppDomainSetup { ApplicationBase = Path.GetFullPath(args[0]) });
        try {
            var probe = (ReleaseProbe)domain.CreateInstanceFromAndUnwrap(
                host.Location, typeof(ReleaseProbe).FullName);
            probe.Verify(Path.GetFullPath(args[1]));
        } finally { AppDomain.Unload(domain); }
    }

    public void Verify(string bundle)
    {
        var root = AppDomain.CurrentDomain.BaseDirectory;
        var app = Assembly.LoadFrom(Path.Combine(root, "CodexDragon.exe"));
        var script = app.GetManifestResourceNames().Single(n => n.EndsWith(".js"));
        using (var input = app.GetManifestResourceStream(script))
        using (var bytes = new MemoryStream()) {
            input.CopyTo(bytes);
            if (!bytes.ToArray().SequenceEqual(File.ReadAllBytes(bundle)))
                throw new InvalidDataException("Mismatched renderer");
        }
        var create = app.GetType("StudioShowcase", true).GetMethod("Create",
            BindingFlags.Static | BindingFlags.NonPublic);
        var window = (Window)create.Invoke(null, new object[] { null });
        try {
            var build = window.GetType().GetMethod("Build", BindingFlags.Instance | BindingFlags.NonPublic);
            var size = new Size(1165, 712);
            var pixels = new int[1165 * 712];
            var hashes = new System.Collections.Generic.HashSet<int>();
            for (int i = 0; i < 11; i++) {
                build.Invoke(window, new object[] { i });
                var rootElement = (FrameworkElement)window.Content;
                rootElement.Measure(size);
                rootElement.Arrange(new Rect(size));
                rootElement.UpdateLayout();
                var frame = new RenderTargetBitmap(1165, 712, 96, 96, PixelFormats.Pbgra32);
                frame.Render(rootElement);
                frame.CopyPixels(pixels, 1165 * 4, 0);
                int hash = 1;
                foreach (int p in pixels) hash = unchecked(31 * hash + p);
                if (pixels.Distinct().Take(128).Count() < 128 || !hashes.Add(hash))
                    throw new InvalidDataException("Blank or duplicate page " + i);
            }
            Console.WriteLine("PASS executable {0}, identical bundled JS, {1} distinct offline WPF pages",
                app.GetName().Version, hashes.Count);
        } finally { window.Close(); }
    }
}
