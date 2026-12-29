using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Blocker.UI.Controls;

namespace Blocker.UI.Views;

/// <summary>
/// The glass bezel of the session clock: sixty fine ticks and, while a session runs, an ink arc in the bezel that covers the share of the
/// session that is left, with a bead at its end. <see cref="Pose"/> says how far a <see cref="SessionCeremony"/> has come.
/// </summary>
internal sealed class GlassDial : Control
{
    public static readonly StyledProperty<double> FractionProperty = AvaloniaProperty.Register<GlassDial, double>(nameof(Fraction));

    public static readonly StyledProperty<bool> IsRunningProperty = AvaloniaProperty.Register<GlassDial, bool>(nameof(IsRunning));

    public static readonly StyledProperty<double> LevelProperty = AvaloniaProperty.Register<GlassDial, double>(nameof(Level));

    public static readonly StyledProperty<SessionPose> PoseProperty = AvaloniaProperty.Register<GlassDial, SessionPose>(nameof(Pose), SessionPose.Idle);

    private const double Bezel = 18;
    private const double ArcWidth = 8;
    private const double Bead = 9;
    private const double TickGap = 12;
    private const int Ticks = 60;
    private const int Shades = 100;
    private static readonly MotionSpring Glide = new(0.55, 1);
    private static readonly Color Ink = Color.Parse("#10181C");
    private static readonly IBrush BezelBrush = Diagonal("#B3FFFFFF", "#33FFFFFF", "#80FFFFFF");
    private static readonly IBrush RimBrush = Diagonal("#FFFFFFFF", "#59FFFFFF", "#CCFFFFFF");
    private static readonly IBrush LipBrush = Diagonal("#3310181C", "#0D10181C", "#99FFFFFF");
    private static readonly IBrush ArcBrush = Diagonal("#4A616B", "#22313A", "#10181C");
    private static readonly IBrush CometBrush = new ConicGradientBrush
    {
        GradientStops =
        {
            new GradientStop(Color.Parse("#00FFFFFF"), 0),
            new GradientStop(Color.Parse("#00FFFFFF"), 0.72),
            new GradientStop(Color.Parse("#66FFFFFF"), 0.9),
            new GradientStop(Color.Parse("#F2FFFFFF"), 0.975),
            new GradientStop(Color.Parse("#00FFFFFF"), 1),
        },
    }.ToImmutable();
    private static readonly IBrush SpotBrush = new RadialGradientBrush
    {
        GradientStops = { new GradientStop(Color.Parse("#E6FFFFFF"), 0), new GradientStop(Color.Parse("#59FFFFFF"), 0.45), new GradientStop(Color.Parse("#00FFFFFF"), 1) },
    }.ToImmutable();
    private static readonly IBrush ShadowBrush = new SolidColorBrush(Ink, 0.07).ToImmutable();
    private static readonly IPen BezelPen = new Pen(BezelBrush, Bezel).ToImmutable();
    private static readonly IPen LipPen = new Pen(LipBrush, 1.5).ToImmutable();
    private static readonly IPen RimPen = new Pen(RimBrush, 1.5).ToImmutable();
    private static readonly IPen CometPen = new Pen(CometBrush, Bezel).ToImmutable();
    private static readonly IPen RippleLight = new Pen(new SolidColorBrush(Colors.White, 0.7), 5).ToImmutable();
    private static readonly IPen RippleInk = new Pen(new SolidColorBrush(Ink, 0.16), 3.5).ToImmutable();
    private static readonly IPen[,] TickPens = new IPen[2, Shades + 1];
    private static readonly IBrush SheenBrush = new LinearGradientBrush
    {
        StartPoint = new RelativePoint(0.2, 0, RelativeUnit.Relative),
        EndPoint = new RelativePoint(0.6, 1, RelativeUnit.Relative),
        GradientStops = { new GradientStop(Color.Parse("#99FFFFFF"), 0), new GradientStop(Color.Parse("#00FFFFFF"), 0.55) },
    }.ToImmutable();

    private Geometry? _sheen;
    private Size _sheenSize;

    static GlassDial()
    {
        AffectsRender<GlassDial>(LevelProperty, PoseProperty);
        FractionProperty.Changed.AddClassHandler<GlassDial>((dial, _) => dial.FollowFraction());
        IsRunningProperty.Changed.AddClassHandler<GlassDial>((dial, _) => dial.FollowFraction());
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

    /// <summary>Gets or sets the share the dial shows: it glides after <see cref="Fraction"/> and stays where it was when the session ends.</summary>
    public double Level
    {
        get => GetValue(LevelProperty);
        set => SetValue(LevelProperty, value);
    }

    /// <summary>Gets or sets what the dial looks like while the session starts, pauses or ends.</summary>
    public SessionPose Pose
    {
        get => GetValue(PoseProperty);
        set => SetValue(PoseProperty, value);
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

        SessionPose pose = Pose;
        var centre = new Point(Bounds.Width / 2, Bounds.Height / 2);
        double track = radius - (Bezel / 2);
        double inner = radius - Bezel;
        double left = Math.Clamp(Level * pose.Sweep, 0, 1);

        if (_sheen is null || _sheenSize != Bounds.Size)
        {
            (_sheen, _sheenSize) = (Sheen(centre, inner), Bounds.Size);
        }

        context.DrawGeometry(SheenBrush, null, _sheen);
        if (pose.Glow > 0)
        {
            DrawSpot(context, centre, inner, pose);
        }

        context.DrawEllipse(null, BezelPen, centre, track, track);
        context.DrawEllipse(null, LipPen, centre, inner, inner);
        context.DrawEllipse(null, RimPen, centre, radius - 0.75, radius - 0.75);
        DrawTicks(context, centre, inner - TickGap, pose);
        DrawArc(context, centre, track, left, pose);
    }

    private static void DrawSpot(DrawingContext context, Point centre, double inner, in SessionPose pose)
    {
        using (context.PushGeometryClip(new EllipseGeometry { Center = centre, RadiusX = inner, RadiusY = inner }))
        using (context.PushOpacity(pose.Glow))
        {
            context.DrawEllipse(SpotBrush, null, At(centre, inner - TickGap, AngleOf(pose.Wave)), inner * 0.62, inner * 0.62);
        }
    }

    private void DrawTicks(DrawingContext context, Point centre, double outer, in SessionPose pose)
    {
        for (int i = 0; i < Ticks; i++)
        {
            bool strong = i % 5 == 0;
            double share = i / (double)Ticks;
            double running = double.Lerp(0.22, 0.7, Math.Clamp(((Level - share) * Ticks * 2) + 1, 0, 1));
            double behind = pose.Wave - share;
            double flash = pose.Glow * (behind < 0 ? SessionPose.Smooth(-0.025, 0, behind) : SessionPose.Smooth(0.2, 0, behind));
            double opacity = double.Lerp(0.4, running, pose.Lit * SessionPose.Smooth(-0.02, 0.03, behind));
            opacity = double.Lerp(strong ? opacity + 0.15 : opacity, 1, flash);
            double angle = AngleOf(share);
            context.DrawLine(TickPen(strong, opacity), At(centre, outer + (3 * flash), angle), At(centre, outer - (strong ? 9 : 5) - (3 * flash), angle));
        }
    }

    private static IPen TickPen(bool strong, double opacity)
    {
        int shade = (int)Math.Round(Math.Clamp(opacity, 0, 1) * Shades);
        return TickPens[strong ? 1 : 0, shade] ??= new Pen(new SolidColorBrush(Ink, shade / (double)Shades), strong ? 1.75 : 1, lineCap: PenLineCap.Round).ToImmutable();
    }

    private static void DrawArc(DrawingContext context, Point centre, double radius, double left, in SessionPose pose)
    {
        var pen = new Pen(ArcBrush, ArcWidth + ((pose.Swell > 0 ? 5 : 3) * pose.Swell), lineCap: PenLineCap.Round);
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

        if (pose.Glow > 0)
        {
            using (context.PushTransform(Matrix.CreateTranslation(-centre.X, -centre.Y) * Matrix.CreateRotation(Math.Tau * pose.Wave) * Matrix.CreateTranslation(centre.X, centre.Y)))
            using (context.PushOpacity(pose.Glow))
            {
                context.DrawEllipse(null, CometPen, centre, radius, radius);
            }
        }

        Point head = At(centre, radius, AngleOf(left));
        if (pose.Ripple is > 0 and < 1)
        {
            double reach = Bead + (30 * pose.Ripple);
            using (context.PushOpacity((1 - pose.Ripple) * (1 - pose.Ripple)))
            {
                context.DrawEllipse(null, RippleLight, head, reach + 2.5, reach + 2.5);
                context.DrawEllipse(null, RippleInk, head, reach, reach);
            }
        }

        if (pose.Bead <= 0)
        {
            return;
        }

        for (int i = 1; i <= 5; i++)
        {
            context.DrawEllipse(ShadowBrush, null, head + new Point(0, 2 * pose.Bead), (Bead + i) * pose.Bead, (Bead + i) * pose.Bead);
        }

        context.DrawEllipse(Brushes.White, null, head, Bead * pose.Bead, Bead * pose.Bead);
        context.DrawEllipse(ArcBrush, null, head, 3 * pose.Bead, 3 * pose.Bead);
    }

    // The light that falls on the upper left of the glass: a disc with a larger disc cut out of its lower right.
    private static CombinedGeometry Sheen(Point centre, double radius)
    {
        var disc = new EllipseGeometry { Center = centre, RadiusX = radius, RadiusY = radius };
        var shade = new EllipseGeometry { Center = centre + new Point(radius * 0.42, radius * 0.62), RadiusX = radius * 1.28, RadiusY = radius * 1.28 };
        return new CombinedGeometry(GeometryCombineMode.Exclude, disc, shade);
    }

    private void FollowFraction()
    {
        if (!IsRunning)
        {
            return;
        }

        if (Pose.Sweep < 0.01 || TopLevel.GetTopLevel(this) is null)
        {
            Motion.Stop(this, LevelProperty);
            Level = Fraction;
        }
        else
        {
            _ = Motion.Follow(this, LevelProperty, Fraction, Glide);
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
