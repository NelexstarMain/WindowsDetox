using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Blocker.UI.Controls;

namespace Blocker.UI.Views;

/// <summary>
/// The glass bezel of the session clock: sixty fine ticks and, while a session runs, an ink arc in the bezel that covers the share of the
/// session that is left, with a bead at its end.
/// </summary>
internal sealed class GlassDial : Control
{
    public static readonly StyledProperty<double> FractionProperty = AvaloniaProperty.Register<GlassDial, double>(nameof(Fraction));

    public static readonly StyledProperty<bool> IsRunningProperty = AvaloniaProperty.Register<GlassDial, bool>(nameof(IsRunning));

    public static readonly StyledProperty<double> RevealProperty = AvaloniaProperty.Register<GlassDial, double>(nameof(Reveal), 1);

    private const double Bezel = 18;
    private const double ArcWidth = 8;
    private const double Bead = 9;
    private const double TickGap = 12;
    private const int Ticks = 60;
    private static readonly TimeSpan RevealTime = TimeSpan.FromMilliseconds(900);
    private static readonly Color Ink = Color.Parse("#10181C");
    private static readonly IBrush BezelBrush = Diagonal("#B3FFFFFF", "#33FFFFFF", "#80FFFFFF");
    private static readonly IBrush RimBrush = Diagonal("#FFFFFFFF", "#59FFFFFF", "#CCFFFFFF");
    private static readonly IBrush LipBrush = Diagonal("#3310181C", "#0D10181C", "#99FFFFFF");
    private static readonly IBrush ArcBrush = Diagonal("#4A616B", "#22313A", "#10181C");
    private static readonly IBrush SheenBrush = new LinearGradientBrush
    {
        StartPoint = new RelativePoint(0.2, 0, RelativeUnit.Relative),
        EndPoint = new RelativePoint(0.6, 1, RelativeUnit.Relative),
        GradientStops = { new GradientStop(Color.Parse("#99FFFFFF"), 0), new GradientStop(Color.Parse("#00FFFFFF"), 0.55) },
    }.ToImmutable();

    static GlassDial()
    {
        AffectsRender<GlassDial>(FractionProperty, IsRunningProperty, RevealProperty);
        IsRunningProperty.Changed.AddClassHandler<GlassDial>((dial, _) => dial.PlayReveal());
    }

    public GlassDial() => IsHitTestVisible = false;

    /// <summary>Gets or sets the share of the session that is left, 0 to 1.</summary>
    public double Fraction
    {
        get => GetValue(FractionProperty);
        set => SetValue(FractionProperty, value);
    }

    /// <summary>Gets or sets a value indicating whether a session runs.</summary>
    public bool IsRunning
    {
        get => GetValue(IsRunningProperty);
        set => SetValue(IsRunningProperty, value);
    }

    /// <summary>Gets or sets how much of the arc is drawn, 0 to 1; animated when a session appears.</summary>
    public double Reveal
    {
        get => GetValue(RevealProperty);
        set => SetValue(RevealProperty, value);
    }

    /// <summary>Gets the angle of a share of the dial, in radians clockwise from three o'clock; the dial starts at twelve.</summary>
    /// <param name="share">Share of a full turn.</param>
    /// <returns>The angle.</returns>
    public static double AngleOf(double share) => (Math.Clamp(share, 0, 1) * Math.Tau) - (Math.PI / 2);

    public override void Render(DrawingContext context)
    {
        double radius = Math.Min(Bounds.Width, Bounds.Height) / 2;
        if (radius <= Bezel * 2)
        {
            return;
        }

        var centre = new Point(Bounds.Width / 2, Bounds.Height / 2);
        double track = radius - (Bezel / 2);
        double inner = radius - Bezel;
        double left = IsRunning ? Math.Clamp(Fraction, 0, 1) * Reveal : 0;

        context.DrawGeometry(SheenBrush, null, Sheen(centre, inner));
        context.DrawEllipse(null, new Pen(BezelBrush, Bezel), centre, track, track);
        context.DrawEllipse(null, new Pen(LipBrush, 1.5), centre, inner, inner);
        context.DrawEllipse(null, new Pen(RimBrush, 1.5), centre, radius - 0.75, radius - 0.75);
        DrawTicks(context, centre, inner - TickGap, left);
        if (IsRunning)
        {
            DrawArc(context, centre, track, left);
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        PlayReveal();
    }

    private void DrawTicks(DrawingContext context, Point centre, double outer, double left)
    {
        for (int i = 0; i < Ticks; i++)
        {
            bool strong = i % 5 == 0;
            double share = i / (double)Ticks;
            double opacity = !IsRunning ? 0.4 : share <= left ? 0.7 : 0.22;
            var pen = new Pen(new SolidColorBrush(Ink, strong ? Math.Min(1, opacity + 0.15) : opacity), strong ? 1.75 : 1, lineCap: PenLineCap.Round);
            context.DrawLine(pen, At(centre, outer, AngleOf(share)), At(centre, outer - (strong ? 9 : 5), AngleOf(share)));
        }
    }

    private static void DrawArc(DrawingContext context, Point centre, double radius, double left)
    {
        var pen = new Pen(ArcBrush, ArcWidth, lineCap: PenLineCap.Round);
        if (left >= 0.9999)
        {
            context.DrawEllipse(null, pen, centre, radius, radius);
        }
        else if (left > 0)
        {
            var arc = new StreamGeometry();
            using (StreamGeometryContext path = arc.Open())
            {
                path.BeginFigure(At(centre, radius, AngleOf(0)), isFilled: false);
                path.ArcTo(At(centre, radius, AngleOf(left)), new Size(radius, radius), 0, left > 0.5, SweepDirection.Clockwise);
                path.EndFigure(isClosed: false);
            }

            context.DrawGeometry(null, pen, arc);
        }

        Point head = At(centre, radius, AngleOf(left));
        for (int i = 1; i <= 5; i++)
        {
            context.DrawEllipse(new SolidColorBrush(Ink, 0.07), null, head + new Point(0, 2), Bead + i, Bead + i);
        }

        context.DrawEllipse(Brushes.White, null, head, Bead, Bead);
        context.DrawEllipse(ArcBrush, null, head, 3, 3);
    }

    // The light that falls on the upper left of the glass: a disc with a larger disc cut out of its lower right.
    private static CombinedGeometry Sheen(Point centre, double radius)
    {
        var disc = new EllipseGeometry { Center = centre, RadiusX = radius, RadiusY = radius };
        var shade = new EllipseGeometry { Center = centre + new Point(radius * 0.42, radius * 0.62), RadiusX = radius * 1.28, RadiusY = radius * 1.28 };
        return new CombinedGeometry(GeometryCombineMode.Exclude, disc, shade);
    }

    private void PlayReveal()
    {
        if (IsRunning && Motion.Enabled && TopLevel.GetTopLevel(this) is not null)
        {
            _ = Motion.Animate(this, RevealProperty, 0, 1, RevealTime);
        }
    }

    private static Point At(Point centre, double radius, double angle) => centre + new Point(radius * Math.Cos(angle), radius * Math.Sin(angle));

    private static IImmutableBrush Diagonal(string from, string middle, string to) => new LinearGradientBrush
    {
        StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
        EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
        GradientStops = { new GradientStop(Color.Parse(from), 0), new GradientStop(Color.Parse(middle), 0.5), new GradientStop(Color.Parse(to), 1) },
    }.ToImmutable();
}
