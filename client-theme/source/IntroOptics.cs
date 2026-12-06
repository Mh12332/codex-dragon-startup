using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

sealed class IntroOptics : FrameworkElement
{
    static readonly Brush Linen = BrushFrom(255, 229, 225, 234);
    static readonly Brush Shadow = BrushFrom(145, 14, 19, 44);
    static readonly Brush Pearl = BrushFrom(255, 249, 235, 225);
    static readonly Brush Lavender = BrushFrom(205, 187, 176, 255);
    static readonly Pen[] Refractions = {
        Line(66, 214, 194, 252, 1.15), Line(72, 251, 233, 225, .7), Line(54, 158, 175, 251, .85)
    };
    static readonly Pen Ray = Line(155, 255, 239, 231, 1.1);
    static readonly Pen LightCore = Line(64, 255, 240, 225, 1.2);
    static readonly Pen LightBloom = Line(24, 226, 206, 255, 6.5);
    static readonly Pen WordGlint = Line(125, 255, 246, 232, 1.15);
    static readonly Pen CrystalRim = Line(203, 236, 221, 255, 1.55);
    static readonly Pen CrystalBloom = Line(62, 190, 174, 255, 5.5);
    static readonly RadialGradientBrush Halo = MakeHalo();
    readonly LinearGradientBrush lettering = new LinearGradientBrush(new GradientStopCollection {
        new GradientStop(Color.FromRgb(224, 224, 238), 0),
        new GradientStop(Color.FromRgb(236, 231, 240), .38),
        new GradientStop(Color.FromRgb(255, 245, 226), .53),
        new GradientStop(Color.FromRgb(216, 212, 237), .68),
        new GradientStop(Color.FromRgb(224, 224, 238), 1),
    }, new Point(0, 1), new Point(1, 0));
    readonly TranslateTransform letteringShift = new TranslateTransform();
    readonly DrawingVisual layers = new DrawingVisual();
    static readonly double[,] FacetEdges = {
        { 0, .26, .44, .73, 1 }, { 0, .18, .56, .67, 1 }, { 0, .39, .62, .86, 1 }
    };
    readonly StreamGeometry[] facets = new StreamGeometry[4];
    Rect facetBounds = Rect.Empty;
    readonly Geometry lead;
    readonly Geometry accent;
    readonly Rect accentBounds;
    readonly Geometry reply;
    readonly DustPoint[] dust = new DustPoint[12];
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

        for (int i = 0; i < dust.Length; i++)
            dust[i] = new DustPoint {
                Along = i / (double)dust.Length, Side = ((i * 7) % 11 - 5) / 5.0,
                Delay = (i % 4) * .07, Size = .45 + (i % 5) * .23
            };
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
            if (leaving > 0 && RefractionImage != null) DrawCrystalReveal(drawing);
            if (leaving > .65 && RefractionImage != null) DrawRefraction(drawing, w, h);
            DrawOptics(drawing, w, h);
            DrawLettering(drawing, w, h);
        }
    }

    void DrawCrystalReveal(DrawingContext drawing)
    {
        const double first = .018, stagger = .095, span = .342;
        drawing.PushTransform(new MatrixTransform(camera));
        if (leaving >= first + 3 * stagger + span)
        {
            drawing.DrawImage(RefractionImage, artworkBounds);
        }
        else
        {
            if (facetBounds != artworkBounds) BuildFacets();
            for (int i = 0; i < facets.Length; i++)
            {
                double phase = (leaving - first - i * stagger) / span;
                if (phase <= 0) continue;
                drawing.PushClip(facets[i]);
                drawing.PushOpacity(Ease(phase));
                drawing.DrawImage(RefractionImage, artworkBounds);
                drawing.Pop();
                drawing.Pop();
                if (phase >= 1) continue;
                drawing.PushOpacity(Math.Pow(Math.Sin(Math.PI * phase), 2));
                drawing.DrawGeometry(null, CrystalBloom, facets[i]);
                drawing.DrawGeometry(null, CrystalRim, facets[i]);
                drawing.Pop();
            }
        }
        drawing.Pop();
    }

    void BuildFacets()
    {
        facetBounds = artworkBounds;
        for (int i = 0; i < facets.Length; i++)
        {
            var facet = new StreamGeometry();
            using (var path = facet.Open())
            {
                path.BeginFigure(FacetPoint(0, i), true, true);
                for (int row = 0; row < 3; row++) path.LineTo(FacetPoint(row, i + 1), true, false);
                path.LineTo(FacetPoint(2, i), true, false);
                path.LineTo(FacetPoint(1, i), true, false);
            }
            facet.Freeze();
            facets[i] = facet;
        }
    }

    Point FacetPoint(int row, int edge)
    {
        double y = row == 0 ? 0 : row == 1 ? .44 : 1;
        return new Point(facetBounds.X + facetBounds.Width * FacetEdges[row, edge],
            facetBounds.Y + facetBounds.Height * y);
    }

    protected override int VisualChildrenCount { get { return 1; } }
    protected override Visual GetVisualChild(int index)
    {
        if (index != 0) throw new ArgumentOutOfRangeException("index");
        return layers;
    }

    void DrawRefraction(DrawingContext drawing, double w, double h)
    {
        double glint = Math.Pow(Math.Sin(Math.PI * (leaving - .65) / .35), 2) * .45;
        if (glint < .002) return;
        double center = iris.Y + h * (.34 - .67 * leaving);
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
        offsetCamera.Translate(w * .011 * glint, -h * .009 * glint);
        drawing.PushClip(strip);
        drawing.PushOpacityMask(feather);
        drawing.PushOpacity(glint * .48);
        drawing.PushTransform(new MatrixTransform(offsetCamera));
        drawing.DrawImage(RefractionImage, artworkBounds);
        drawing.Pop();
        drawing.Pop();
        drawing.Pop();
        drawing.Pop();
    }

    void DrawLettering(DrawingContext drawing, double w, double h)
    {
        double scale = Math.Min(w / 1280, h / 620);
        double drift = Math.Sin(elapsed * 3.5) * .42;
        double phase = (elapsed / 2.05) % 1;
        letteringShift.X = phase * 1.25 - .625;
        double opacity = 1 - Ease((leaving - .05) / .45);
        if (opacity <= 0) return;
        double takeoff = Ease(leaving / .58);
        double leadIn = Ease((elapsed - .18) / .64);
        double replyIn = Ease((elapsed - .97) / .45);

        drawing.PushTransform(new TranslateTransform(w * (.09 + .043 * takeoff), h * .397 + drift - 12 * takeoff));
        drawing.PushTransform(new ScaleTransform(scale, scale));
        drawing.PushOpacity(opacity * leadIn);
        drawing.PushTransform(new TranslateTransform(0, 6 * (1 - leadIn)));
        drawing.PushTransform(new TranslateTransform(1, 3));
        drawing.DrawGeometry(Shadow, null, lead);
        drawing.Pop();
        drawing.DrawGeometry(lettering, null, lead);
        // A restrained traveling highlight keeps the word alive while the
        // workspace is loading; at launch it hands its light into the shared path.
        double shimmer = (phase + .06) % 1;
        double shimmerX = accentBounds.Left + accentBounds.Width * shimmer;
        drawing.PushClip(accent);
        drawing.DrawLine(WordGlint, new Point(shimmerX, accentBounds.Top - 3),
            new Point(shimmerX - 8, accentBounds.Bottom + 2));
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

    void DrawOptics(DrawingContext drawing, double w, double h)
    {
        double t = leaving;
        double spread = Ease(t);
        double radius = Math.Min(w, h);
        double waitingLight = Ease((elapsed - .95) / .8) * (1 - Ease(t / .55));
        if (waitingLight > .001)
        {
            double drift = Math.Sin((elapsed - .95) * 1.17);
            drawing.PushOpacity(waitingLight * .18);
            drawing.DrawEllipse(Halo, null, new Point(iris.X - w * (.19 + .10 * drift), iris.Y + h * (.22 + .038 * drift)),
                w * .16, h * .043);
            drawing.Pop();
        }
        if (t > 0)
        {
            // The near light passes faster than the iris, then defocuses at the edge.
            double fringe = Math.Pow(Math.Sin(Math.PI * t), 2);
            drawing.PushOpacity(fringe * .32);
            drawing.DrawEllipse(Halo, null, new Point(w * (.73 - .58 * t), h * (.13 + .59 * t)),
                w * (.16 + .07 * t), h * .085);
            drawing.Pop();

            double pearl = Ease((t - .54) / .17) * (1 - Ease((t - .71) / .27));
            if (pearl > .001)
            {
                drawing.PushOpacity(pearl * .67);
                drawing.DrawEllipse(Halo, null, new Point(iris.X - w * .008, iris.Y - h * .006),
                    w * .017, h * .012);
                drawing.Pop();
            }
        }

        const double focus = .85 / VideoIntro.ExitDuration;
        double tailFade = Ease((t - .58) / (focus - .58));
        double light = (.10 + .40 * Ease(t / .30)) * (1 - .92 * tailFade);

        double textScale = Math.Min(w / 1280, h / 620);
        double takeoff = Ease(t / .58);
        double launchPhase = ((elapsed - t * VideoIntro.ExitDuration) / 2.05) % 1;
        if (launchPhase < 0) launchPhase += 1;
        // The launch point matches the moving highlight on “impossible.”
        var source = new Point(w * (.09 + .043 * takeoff) +
            textScale * (accentBounds.Left + accentBounds.Width * ((launchPhase + .06) % 1)),
            h * .397 - 12 * takeoff + textScale * accentBounds.Top + Math.Sin(elapsed * 3.5) * .42);
        var delta = iris - source;
        var direction = delta.Length > 0 ? delta / delta.Length : new Vector(1, 0);
        var normal = new Vector(-direction.Y, direction.X);
        var control = source + delta * .53 + normal * (Math.Min(w, h) * (.07 + .015 * Math.Sin(elapsed * .7)));
        var path = new StreamGeometry();
        using (var geometry = path.Open())
        {
            geometry.BeginFigure(source, false, false);
            geometry.QuadraticBezierTo(control, iris, true, false);
        }
        path.Freeze();
        // Keep the complete route barely visible, then send one brighter segment
        // down it. The segment leaves only a soft bead at the iris before focus.
        drawing.PushOpacity(.12);
        drawing.DrawGeometry(null, LightBloom, path);
        drawing.DrawGeometry(null, LightCore, path);
        drawing.Pop();

        if (t > 0)
        {
            double travel = Ease(t / focus);
            double segmentStart = Math.Max(0, travel - .16);
            double segmentOpacity = Ease(t / .045) * (1 - .96 * tailFade);
            var startPoint = PointOnBezier(source, control, iris, segmentStart);
            var endPoint = PointOnBezier(source, control, iris, travel);
            var tangent = ((control - source) * (1 - segmentStart) + (iris - control) * segmentStart) * 2;
            var segmentControl = startPoint + tangent * ((travel - segmentStart) * .5);
            var segment = new StreamGeometry();
            using (var geometry = segment.Open())
            {
                geometry.BeginFigure(startPoint, false, false);
                geometry.QuadraticBezierTo(segmentControl, endPoint, true, false);
            }
            segment.Freeze();
            drawing.PushOpacity(segmentOpacity);
            drawing.DrawGeometry(null, LightBloom, segment);
            drawing.DrawGeometry(null, LightCore, segment);
            drawing.DrawEllipse(Halo, null, endPoint, radius * .014, radius * .014);
            drawing.Pop();
        }

        // Twelve short flecks ride the same curved path instead of radiating
        // randomly from the iris. They fade as the eye resolves into focus.
        if (t > 0)
        {
            for (int i = 0; i < dust.Length; i++)
            {
                var fleck = dust[i];
                double age = (t - fleck.Delay) / (1 - fleck.Delay);
                if (age <= 0 || age >= 1) continue;
                double along = Math.Max(0, Math.Min(1, fleck.Along * .72 + age * .28));
                double inverse = 1 - along;
                var center = new Point(inverse * inverse * source.X + 2 * inverse * along * control.X + along * along * iris.X,
                    inverse * inverse * source.Y + 2 * inverse * along * control.Y + along * along * iris.Y);
                center += normal * (fleck.Side * radius * .008 * (1 - age));
                var tangent = direction;
                double size = fleck.Size * Math.Max(.62, radius / 770) * (1 - .45 * age);
                drawing.PushOpacity(Math.Sin(Math.PI * age) * .62 * (1 - .7 * Ease((t - .72) / .28)));
                drawing.DrawLine(Ray, center - tangent * size * 3.2, center + tangent * size * .5);
                drawing.Pop();
            }
        }

        drawing.PushOpacity(light * .30);
        drawing.DrawEllipse(Halo, null, iris, radius * (.12 + .46 * spread), radius * (.08 + .26 * spread));
        drawing.Pop();

        // Narrow, controlled refraction bands follow the shared source-to-eye flow.
        drawing.PushOpacity(light * .34);
        for (int i = 0; i < Refractions.Length; i++)
        {
            double offset = (i - 1) * h * (.008 + .024 * spread);
            var start = source + delta * .58 + normal * offset;
            var end = source + delta * .92 + normal * offset;
            drawing.DrawLine(Refractions[i], start, end);
        }
        drawing.Pop();
    }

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

    struct DustPoint { public double Along, Side, Delay, Size; }
}
