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
    static readonly Brush[] Dust = { Pearl, Lavender, BrushFrom(210, 231, 212, 244) };
    static readonly Pen[] Refractions = {
        Line(125, 214, 194, 252, 1.7), Line(180, 251, 233, 225, .85), Line(120, 158, 175, 251, 1.15)
    };
    static readonly Pen Ray = Line(180, 229, 212, 252, 1.0);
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
    readonly Geometry lead;
    readonly Geometry reply;
    readonly DustPoint[] dust = new DustPoint[34];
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
        headline.Children.Add(accent.BuildGeometry(new Point(plain.WidthIncludingTrailingWhitespace - 3, 0)));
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

        var random = new Random(491);
        for (int i = 0; i < dust.Length; i++)
            dust[i] = new DustPoint {
                Angle = random.NextDouble() * 2 * Math.PI, Spread = .22 + .78 * random.NextDouble(),
                Delay = random.NextDouble() * .37, Size = .45 + random.NextDouble() * 1.6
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
            if (leaving > 0 && RefractionImage != null) DrawRefraction(drawing, w, h);
            DrawLettering(drawing, w, h);
            if (leaving > 0) DrawOptics(drawing, w, h);
        }
    }

    protected override int VisualChildrenCount { get { return 1; } }
    protected override Visual GetVisualChild(int index)
    {
        if (index != 0) throw new ArgumentOutOfRangeException("index");
        return layers;
    }

    void DrawRefraction(DrawingContext drawing, double w, double h)
    {
        double glint = Math.Sin(Math.PI * leaving);
        var cut = new StreamGeometry();
        using (var path = cut.Open())
        {
            double left = iris.X - w * .52, right = iris.X + w * .47;
            double bottom = iris.Y + h * (.20 + .10 * leaving);
            double top = iris.Y - h * (.17 + .09 * leaving);
            double width = h * (.018 + .038 * glint);
            path.BeginFigure(new Point(left, bottom), true, true);
            path.LineTo(new Point(right, top), true, false);
            path.LineTo(new Point(right, top + width), true, false);
            path.LineTo(new Point(left, bottom + width), true, false);
        }
        var offsetCamera = camera;
        offsetCamera.Translate(w * (.012 + .015 * leaving), -h * .016 * glint);
        drawing.PushClip(cut);
        drawing.PushOpacity(glint * .53);
        drawing.PushTransform(new MatrixTransform(offsetCamera));
        drawing.DrawImage(RefractionImage, artworkBounds);
        drawing.Pop();
        drawing.Pop();
        drawing.Pop();
    }

    void DrawLettering(DrawingContext drawing, double w, double h)
    {
        double scale = Math.Min(w / 1280, h / 620);
        double drift = Math.Sin(elapsed * 3.5) * 1.16;
        double phase = (elapsed / 2.05) % 1;
        letteringShift.X = phase * 1.8 - .9;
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
        drawing.Pop();
        drawing.Pop();

        drawing.PushOpacity(opacity * replyIn * (.87 + .13 * Math.Pow(Math.Sin(elapsed * 2.5), 2)));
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
        double light = Math.Pow(Math.Sin(Math.PI * t), 1.5);

        drawing.PushOpacity(light * .48);
        drawing.DrawEllipse(Halo, null, iris, radius * (.12 + .56 * spread), radius * (.08 + .32 * spread));
        drawing.Pop();

        // Three angled bands separate slightly as the lens crosses the iris.
        drawing.PushOpacity(light * .58);
        for (int i = 0; i < Refractions.Length; i++)
        {
            double offset = (i - 1) * h * (.015 + .078 * spread);
            var start = new Point(iris.X - w * (.30 + .46 * spread), iris.Y + h * .31 + offset);
            var end = new Point(iris.X + w * (.22 + .25 * spread), iris.Y - h * .27 + offset);
            drawing.DrawLine(Refractions[i], start, end);
        }
        double ellipse = radius * (.06 + .37 * spread);
        drawing.DrawEllipse(null, Refractions[0], iris, ellipse, ellipse * .46);
        drawing.Pop();

        for (int i = 0; i < dust.Length; i++)
        {
            var fleck = dust[i];
            double age = (t - fleck.Delay) / (1 - fleck.Delay);
            if (age <= 0 || age >= 1) continue;
            double arc = fleck.Angle - age * .39;
            double travel = radius * fleck.Spread * (.05 + .74 * age * age);
            double dx = Math.Cos(arc), dy = Math.Sin(arc) * .72;
            var head = new Point(iris.X + dx * travel, iris.Y + dy * travel);
            double size = fleck.Size * (1 + age * 1.1) * Math.Max(.67, radius / 770);
            drawing.PushOpacity(Math.Sin(Math.PI * age) * .79);
            if (i % 4 == 0)
                drawing.DrawLine(Ray, head, new Point(head.X - dx * size * 7, head.Y - dy * size * 7));
            else drawing.DrawEllipse(Dust[i % Dust.Length], null, head, size * 1.4, size * .47);
            drawing.Pop();
        }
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

    struct DustPoint { public double Angle, Spread, Delay, Size; }
}
