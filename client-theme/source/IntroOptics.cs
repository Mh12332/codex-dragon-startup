using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

sealed class IntroOptics : FrameworkElement
{
    static readonly Brush Linen = BrushFrom(255, 229, 225, 234);
    static readonly Brush Shadow = BrushFrom(145, 14, 19, 44);
    static readonly Brush Pearl = BrushFrom(255, 249, 235, 225);
    static readonly Pen LightCore = Line(64, 255, 240, 225, 1.2);
    static readonly Pen LightBloom = Line(24, 226, 206, 255, 6.5);
    static readonly Pen WordGlint = Line(125, 255, 246, 232, 1.15);
    static readonly RadialGradientBrush Halo = MakeHalo();
    readonly LinearGradientBrush lettering = new LinearGradientBrush(new GradientStopCollection {
        new GradientStop(Color.FromRgb(224, 224, 238), 0),
        new GradientStop(Color.FromRgb(236, 231, 240), .38),
        new GradientStop(Color.FromRgb(255, 245, 226), .53),
        new GradientStop(Color.FromRgb(216, 212, 237), .68),
        new GradientStop(Color.FromRgb(224, 224, 238), 1),
    }, new Point(0, 1), new Point(1, 0));
    readonly TranslateTransform letteringShift = new TranslateTransform();
    protected override void OnRenderSizeChanged(SizeChangedInfo change)
    {
        base.OnRenderSizeChanged(change);
        // Bound the shader surface to the viewport even at the end of the push.
        layers.Clip = new RectangleGeometry(new Rect(change.NewSize));
    }
    readonly DrawingVisual layers = new DrawingVisual();
    readonly Geometry lead;
    readonly Geometry accent;
    readonly Rect accentBounds;
    readonly Geometry reply;
    double elapsed, leaving;
    Point iris;
    Rect artworkBounds;
    Matrix camera;

    public ImageSource RefractionImage { private get; set; }

    public IntroOptics()
    {
        IsHitTestVisible = false;
        AddVisualChild(layers);
        lettering.RelativeTransform = letteringShift;
        var name = new FontFamily("Bodoni MT, Baskerville, Georgia");
        var plain = Text("Bring me the ", new Typeface(name, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), 55);
        var accent = Text("impossible.", new Typeface(name, FontStyles.Italic, FontWeights.Normal, FontStretches.Normal), 64);
        var headline = new GeometryGroup();
        headline.Children.Add(plain.BuildGeometry(new Point(0, 9)));
        this.accent = accent.BuildGeometry(new Point(plain.WidthIncludingTrailingWhitespace - 3, 0));
        accentBounds = this.accent.Bounds;
        headline.Children.Add(this.accent);
        headline.Freeze();
        lead = headline;

        var sub = new GeometryGroup();
        sub.Children.Add(new RectangleGeometry(new Rect(1, 10, 33, .8)));
        var narrow = new Typeface(new FontFamily("Agency FB, Bahnschrift, Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
        double x = 49;
        foreach (char c in "We’ll start there.")
        {
            var glyph = Text(c.ToString(), narrow, 23);
            sub.Children.Add(glyph.BuildGeometry(new Point(x, 0)));
            x += glyph.WidthIncludingTrailingWhitespace + 3.8;
        }
        sub.Freeze();
        reply = sub;

    }

    public void DrawFrame(double elapsed, double leaving, Point iris, Rect artworkBounds, Matrix camera)
    {
        this.elapsed = elapsed;
        this.leaving = leaving;
        this.iris = iris;
        this.artworkBounds = artworkBounds;
        this.camera = camera;
        double w = ActualWidth, h = ActualHeight;
        if (w <= 0 || h <= 0) return;
        using (var drawing = layers.RenderOpen())
        {
            double t = leaving * VideoIntro.ExitDuration;
            if (t > .76 && t < 1.80 && (RenderCapability.Tier >= 0x20000 || OfflineProof))
            {
                prism.Position(new Point(iris.X / w, iris.Y / h), .79 - 1.33 * leaving,
                    Math.Pow(Math.Sin(Math.PI * (t - .76) / 1.04), 2));
                if (Effect == null) Effect = prism;
            }
            else if (Effect != null) Effect = null;
            if (elapsed < 1.1)
            {
                drawing.PushOpacity(.88 * (1 - Ease(elapsed / 1.1)));
                drawing.DrawRectangle(Night, null, new Rect(0, 0, w, h));
                drawing.Pop();
            }
            if (t > .76 && RefractionImage != null)
            {
                drawing.PushTransform(new MatrixTransform(camera));
                drawing.PushOpacity(Ease((t - .76) / .83));
                drawing.DrawImage(RefractionImage, artworkBounds);
                drawing.Pop();
                drawing.Pop();
                if (t < 1.8) DrawRefraction(drawing, w, h);
            }
            DrawOptics(drawing, w, h);
            DrawLettering(drawing, w, h);
        }
    }

    internal bool OfflineProof { get; set; }
    readonly Prism prism = new Prism();
    static readonly Brush Night = BrushFrom(255, 14, 22, 51);
    protected override int VisualChildrenCount { get { return 1; } }
    protected override Visual GetVisualChild(int index)
    {
        if (index != 0) throw new ArgumentOutOfRangeException("index");
        return layers;
    }

    void DrawRefraction(DrawingContext drawing, double w, double h)
    {
        double glint = Math.Pow(Math.Sin(Math.PI * (leaving * VideoIntro.ExitDuration - .76) / 1.04), 2) * .91;
        if (glint < .002) return;
        double center = iris.Y + h * (.79 - 1.33 * leaving);
        const double slope = -.47;
        double width = h * .076;
        var normal = new Vector(-slope, 1);
        normal.Normalize();
        var midpoint = new Point(iris.X, center);
        var feather = new LinearGradientBrush(new GradientStopCollection {
            new GradientStop(Colors.Transparent, 0),
            new GradientStop(Color.FromArgb(160, 255, 255, 255), .29),
            new GradientStop(Colors.White, .49),
            new GradientStop(Color.FromArgb(125, 255, 255, 255), .68),
            new GradientStop(Colors.Transparent, 1),
        }, midpoint - normal * width, midpoint + normal * width) {
            MappingMode = BrushMappingMode.Absolute,
            SpreadMethod = GradientSpreadMethod.Pad,
        };
        feather.Freeze();

        var strip = new StreamGeometry();
        using (var geometry = strip.Open())
        {
            double edge = width / normal.Y;
            double left = center - slope * iris.X;
            double right = center + slope * (w - iris.X);
            geometry.BeginFigure(new Point(0, left - edge), true, true);
            geometry.LineTo(new Point(w, right - edge), true, false);
            geometry.LineTo(new Point(w, right + edge), true, false);
            geometry.LineTo(new Point(0, left + edge), true, false);
        }
        var offsetCamera = camera;
        offsetCamera.ScaleAt(1 + .09 * glint, 1 + .09 * glint, iris.X, iris.Y);
        offsetCamera.Translate(w * .014 * glint, -h * .018 * glint);
        drawing.PushClip(strip);
        drawing.PushOpacityMask(feather);
        drawing.PushOpacity(glint * .86);
        drawing.PushTransform(new MatrixTransform(offsetCamera));
        drawing.DrawImage(RefractionImage, artworkBounds);
        drawing.Pop();
        drawing.Pop();
        drawing.Pop();
        drawing.Pop();
    }

    void DrawLettering(DrawingContext drawing, double w, double h)
    {
        double scale = TypeScale(w, h);
        double drift = Math.Sin(elapsed * 1.4) * 1.1;
        double phase = Ease((elapsed - .82) / 1.44);
        letteringShift.X = phase * 1.25 - .625;
        double opacity = 1 - Ease((leaving - .025) / .25);
        if (opacity <= 0) return;
        double takeoff = Ease(leaving / .32);
        double leadIn = Ease((elapsed - .38) / .76);
        double replyIn = Ease((elapsed - 1.53) / .58);

        drawing.PushTransform(new TranslateTransform(w * (.09 + .043 * takeoff), TitleY(w,h) + drift - 12 * takeoff));
        drawing.PushTransform(new ScaleTransform(scale, scale));
        drawing.PushOpacity(opacity * leadIn);
        drawing.PushTransform(new TranslateTransform(0, 6 * (1 - leadIn)));
        drawing.PushTransform(new TranslateTransform(1, 3));
        drawing.DrawGeometry(Shadow, null, lead);
        drawing.Pop();
        drawing.DrawGeometry(lettering, null, lead);
        // A restrained traveling highlight keeps the word alive while the
        // workspace is loading; at launch it hands its light into the shared path.
        double shimmer = phase;
        drawing.PushOpacity(Math.Sin(Math.PI * phase));
        double shimmerX = accentBounds.Left + accentBounds.Width * shimmer;
        drawing.PushClip(accent);
        drawing.DrawLine(WordGlint, new Point(shimmerX, accentBounds.Top - 3),
            new Point(shimmerX - 8, accentBounds.Bottom + 2));
        drawing.Pop();
        drawing.Pop();
        drawing.Pop();

        drawing.Pop();
        drawing.PushOpacity(opacity * replyIn);
        drawing.PushTransform(new TranslateTransform(-6 * (1 - replyIn), 82));
        drawing.DrawGeometry(Linen, null, reply);
        drawing.Pop();
        drawing.Pop();
        drawing.Pop();
        drawing.Pop();
    }

    static double TitleY(double w, double h)
    {
        return h * (.397 - .275 * Ease((1.55 - w/h)/.52));
    }

    double TypeScale(double w, double h)
    {
        double narrow = Ease((1.22 - w/h)/.32);
        return Math.Min(Math.Min(w / (1280 - narrow * 455), h / 620), (.463 + .27*narrow) * w / accentBounds.Right);
    }

    void DrawOptics(DrawingContext d, double w, double h)
    {
        double t = leaving * VideoIntro.ExitDuration;
        double r = Math.Min(w, h);
        double fade = 1 - Ease((t - .86) / .64);
        // Different depths travel at different rates, with no loop boundary.
        for (int i = 0; i < 17; i++)
        {
            double a = i * 2.39996;
            double x = (.49 + .46 * Math.Cos(a) + .021 * Math.Sin(elapsed * .47 + a)) * w;
            double y = (.52 + .44 * Math.Sin(2.7 * a) - .048 * Math.Sin(elapsed * .51 + a)) * h;
            if (y > .33*h && y < .65*h && x < .56*w) continue;
            double size = r * (i % 4 == 0 ? .022 : .0035);
            d.PushOpacity((.21 + .16 * Math.Sin(a + elapsed * 1.26)) * fade * Ease(elapsed / .9));
            d.DrawEllipse(Halo, null, new Point(x,y),size,size);
            d.Pop();
        }
        double pulse = Ease((t - .39) / .27) * (1 - Ease((t - .66) / .48));
        double blink = 1;
        foreach(double at in Blinks) blink *= Ease((Math.Abs(elapsed - at) - .08) / .15);
        d.PushOpacity((.17 + .07 * Math.Cos(elapsed * 2) + pulse * .63) * fade * blink * Ease(elapsed / .88));
        double radius = r * (.045 + pulse * .115);
        d.DrawEllipse(Halo, null, iris, radius, radius * .72);
        d.DrawEllipse(Pearl, null, iris + new Vector(-r * .005, -r * .008), r * .0027, r * .0027);
        d.Pop();
        if (t <= 0 || t >= .94) return;
        double scale = TypeScale(w, h);
        var start = new Point(.09*w + accentBounds.Right*scale, TitleY(w,h) + accentBounds.Bottom*scale);
        var control = new Point(start.X + .09*w, start.Y + .065*h);
        double travel = Ease(t / .65);
        double tail = Ease((t - .17) / .65);
        d.PushOpacity(Ease(t / .11) * (1 - Ease((t - .65) / .29)));
        var trail = new StreamGeometry();
        using (var path = trail.Open())
        {
            path.BeginFigure(PointOnBezier(start, control, iris, tail), false, false);
            for(int i=1; i<=18; i++)
                path.LineTo(PointOnBezier(start, control, iris, tail + (travel-tail)*i/18), true, true);
        }
        d.DrawGeometry(null, LightBloom, trail);
        d.DrawGeometry(null, LightCore, trail);
        Point head = PointOnBezier(start, control, iris, travel);
        d.DrawEllipse(Halo, null, head, r*.029, r*.019);
        d.DrawEllipse(Pearl, null, head, r*.0032, r*.0021);
        d.Pop();
    }
    internal static bool CanFocus(double elapsed)
    {
        foreach (double at in Blinks)
            if (at > elapsed + .27 && at < elapsed + 1.48) return false;
        return true;
    }
    static readonly double[] Blinks = {2.30, 6.92, 10.64};

    static Point PointOnBezier(Point start, Point control, Point end, double t)
    {
        double inverse = 1 - t;
        return new Point(inverse * inverse * start.X + 2 * inverse * t * control.X + t * t * end.X,
            inverse * inverse * start.Y + 2 * inverse * t * control.Y + t * t * end.Y);
    }

    public static double Ease(double value)
    {
        double t = Math.Max(0, Math.Min(1, value));
        return t * t * (3 - 2 * t);
    }

    static FormattedText Text(string text, Typeface face, double size)
    {
        return new FormattedText(text, CultureInfo.GetCultureInfo("en-US"), FlowDirection.LeftToRight, face, size, Linen, 1.0);
    }

    static SolidColorBrush BrushFrom(byte a, byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
        brush.Freeze();
        return brush;
    }

    static Pen Line(byte a, byte r, byte g, byte b, double thickness)
    {
        var pen = new Pen(BrushFrom(a, r, g, b), thickness);
        pen.Freeze();
        return pen;
    }

    static RadialGradientBrush MakeHalo()
    {
        var halo = new RadialGradientBrush(new GradientStopCollection {
            new GradientStop(Color.FromArgb(195, 255, 241, 241), 0),
            new GradientStop(Color.FromArgb(96, 235, 205, 254), .23),
            new GradientStop(Color.FromArgb(40, 152, 163, 249), .62),
            new GradientStop(Color.FromArgb(0, 152, 163, 249), 1)
        });
        halo.Freeze();
        return halo;
    }

}
