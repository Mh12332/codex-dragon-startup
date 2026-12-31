using System;
using Bounds = System.Drawing.Rectangle;

// Pure geometry tests. No workspace attachment or UI Automation calls.
static class TitleBoundsTests
{
    static int checks;
    static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception(name);
        checks++;
    }

    static int Px(double dip, uint dpi) { return (int)Math.Round(dip * dpi / 96); }

    static void Main()
    {
        var frame = new Bounds(0, 0, 2560, 1368);
        var menu = new Bounds(153, 8, 335, 38);
        var caption = new Bounds(2355, 0, 206, 54);
        var none = new Bounds[0];
        bool blocked;
        var clear = ChromeDecoration.TitleGap(frame, menu, caption, none, 144, out blocked);
        Check(!blocked && clear == new Bounds(512, 2, 1819, 50), "150% full workspace");
        // A scrolled card can have a desktop-space rectangle extending above
        // its own viewport. Counting it as a title action leaves only 801 px.
        var strip=Bounds.FromLTRB(menu.Right,caption.Top,caption.Left,caption.Bottom);
        var hiddenCard=new Bounds(515,9,991,120);
        var chatViewport=new Bounds(475,54,2085,1314);
        var stale=ChromeDecoration.TitleGap(frame,menu,caption,new[]{hiddenCard},144,out blocked);
        Check(blocked && stale==new Bounds(1530,2,801,50),"reproduce 2560 px title pinned to right");
        var clipped=ChromeDecoration.TitleClip(hiddenCard,chatViewport,strip);
        Check(ChromeDecoration.TitleGap(frame,menu,caption,new[]{clipped},144,out blocked)==clear &&
            !blocked,"clipped chat cannot split primary title");
        var realButton=new Bounds(1940,6,160,42);
        Check(ChromeDecoration.TitleClip(realButton,frame,strip)==realButton,"protect native controls");
        var small=new Bounds(610,190,1180,800);
        var smallLight=ChromeDecoration.FitTitle(clear,frame,144,small,144,false);
        Check(ChromeDecoration.FitTitle(smallLight,small,144,frame,144,false)==clear,"restore to maximized at 150%");
        var others = new[] { menu, new Bounds(9, 6, 42, 42), new Bounds(484, 54, 2058, 69),
            new Bounds(496, 67, 1131, 43), new Bounds(2355, 0, 68, 54) };
        Check(ChromeDecoration.TitleGap(frame, menu, caption, others, 144, out blocked) == clear &&
            !blocked, "second row and native buttons excluded");
        Check(ChromeDecoration.TitleGap(frame, menu, Bounds.Empty, none, 144, out blocked).IsEmpty, "no caption");
        Check(ChromeDecoration.TitleGap(frame, Bounds.Empty, caption, none, 144, out blocked).IsEmpty, "no menu");
        Check(ChromeDecoration.TitleGap(frame, menu, caption, none, 0, out blocked).IsEmpty, "missing dpi");
        Check(ChromeDecoration.TitleGap(frame, menu, new Bounds(2300, 56, 260, 54), none, 144,
            out blocked).IsEmpty, "caption not in top row");
        Check(ChromeDecoration.TitleGap(frame, new Bounds(0, 66, 600, 45), caption, none, 144,
            out blocked).IsEmpty, "unrelated menu");
        var extras = new[] { new Bounds(1950, 0, 280, 54), new Bounds(580, 10, 130, 20),
            new Bounds(550, 2, 80, 36), new Bounds(1950, 0, 70, 48) };
        var gap = ChromeDecoration.TitleGap(frame, menu, caption, extras, 144, out blocked);
        Check(blocked && gap == new Bounds(734, 2, 1192, 50), "largest gap between overlapping actions");
        Check(ChromeDecoration.FitTitle(gap, frame, 144, new Bounds(-2000, -430, 2560, 1368), 144, true)
            == new Bounds(-1266, -428, 1192, 50), "negative monitor origin");
        Check(ChromeDecoration.FitTitle(gap, frame, 144, frame, 120, true).IsEmpty, "unknown moving button");
        Check(ChromeDecoration.FitTitle(gap, frame, 144, new Bounds(0, 0, 1200, 850), 144, true).IsEmpty,
            "unknown reflow");
        Check(ChromeDecoration.TitleGap(frame, menu, caption, new[] { clear }, 144, out blocked).IsEmpty &&
            blocked, "fully occupied title");
        Check(ChromeDecoration.FitTitle(clear, frame, 144, new Bounds(0, 0, 929, 600), 144, false).IsEmpty,
            "below minimum width");
        Check(ChromeDecoration.FitTitle(clear, frame, 144, new Bounds(0, 0, 930, 600), 144, false).Width == 189,
            "126 DIP available");
        Check(ChromeDecoration.FitTitle(clear, frame, 144, frame, 0, false).IsEmpty, "invalid new dpi");
        foreach (uint dpi in new uint[] { 96, 120, 144, 168, 192, 240, 288, 384 })
        {
            var restored = new Bounds(-1720, -210, Px(1280, dpi), Px(760, dpi));
            var row = new Bounds(restored.X + Px(75, dpi), restored.Y + Px(6, dpi), Px(250, dpi), Px(25, dpi));
            var buttons = new Bounds(restored.Right - Px(138, dpi), restored.Y, Px(138, dpi), Px(36, dpi));
            var region = ChromeDecoration.TitleGap(restored, row, buttons, none, dpi, out blocked);
            Check(region.Left == row.Right + Px(16, dpi) && region.Right == buttons.Left - Px(16, dpi) &&
                region.Top > buttons.Top && region.Bottom < buttons.Bottom, "safe area at " + dpi);
            var outer = Bounds.Inflate(restored, Px(8, dpi), Px(8, dpi));
            Check(ChromeDecoration.FitTitle(region, outer, dpi, outer, dpi, false) == region, "DWM frame at " + dpi);
            foreach (uint target in new uint[] { 96, 144, 192, 288 })
            {
                var moved = new Bounds(20, 40, Px(900, target), Px(640, target));
                var fit = ChromeDecoration.FitTitle(region, outer, dpi, moved, target, false);
                Check(!fit.IsEmpty && moved.Contains(fit) &&
                    Math.Abs(fit.X - moved.Left - Px(349, target)) <= 4 &&
                    Math.Abs(moved.Right - fit.Right - Px(162, target)) <= 4,
                    "scale on move from " + dpi + " to " + target);
            }
        }
        Console.WriteLine("PASS {0} title bar geometry checks", checks);
    }
}
