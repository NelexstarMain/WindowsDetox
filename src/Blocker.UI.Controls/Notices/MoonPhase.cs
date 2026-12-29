using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Blocker.UI.Controls.Rendering;
using Blocker.UI.Controls.Services;

namespace Blocker.UI.Controls.Notices;

/// <summary>
/// A small moon that wanes with the time left: full at one, new at zero. It leans like the crescent of the app mark and is lit in ink. What
/// happened is told by its shape: a plain moon informs, a tick confirms, a storm ring with an exclamation mark warns, a cross on a moon
/// eclipsed in a red corona reports a failure.
/// </summary>
public sealed class MoonPhase : Control
{
    /// <summary>Identifies <see cref="Phase"/>.</summary>
    public static readonly StyledProperty<double> PhaseProperty = AvaloniaProperty.Register<MoonPhase, double>(nameof(Phase), 1);

    /// <summary>Identifies <see cref="Light"/>.</summary>
    public static readonly StyledProperty<double> LightProperty = AvaloniaProperty.Register<MoonPhase, double>(nameof(Light), 1);

    /// <summary>Identifies <see cref="Severity"/>.</summary>
    public static readonly StyledProperty<NotificationSeverity> SeverityProperty =
        AvaloniaProperty.Register<MoonPhase, NotificationSeverity>(nameof(Severity));

    /// <summary>Width and height it asks for: the disc and the ring or corona around it.</summary>
    internal const double Extent = 40;

    private const double Radius = 14;
    private const double Lean = -33 * Math.PI / 180;

    private static readonly StyledProperty<IBrush?> InkProperty = AvaloniaProperty.Register<MoonPhase, IBrush?>("Ink");
    private static readonly StyledProperty<IBrush?> CoronaProperty = AvaloniaProperty.Register<MoonPhase, IBrush?>("Corona");
    private static readonly StyledProperty<IBrush?> MarkProperty = AvaloniaProperty.Register<MoonPhase, IBrush?>("Mark");
    private static readonly Point[] Tick = [new(-5.4, 0.4), new(-1.6, 4.2), new(5.6, -4)];
    private static readonly Geometry Seas = Union((-5, -5.5, 4.2), (-8, -0.5, 3), (0.5, -7.5, 2.6), (3, 4.5, 3.4), (-1.5, 6.5, 2.4), (7.5, -1.5, 1.6));

    private RadialGradientBrush? _glow;
    private Geometry? _lit;
    private double _litShare = double.NaN;

    static MoonPhase()
    {
        AffectsRender<MoonPhase>(PhaseProperty, LightProperty, InkProperty, CoronaProperty, MarkProperty, SeverityProperty);
        CoronaProperty.Changed.AddClassHandler<MoonPhase>((moon, e) => moon._glow = e.NewValue is ISolidColorBrush red ? Glow(red.Color) : null);
        SeverityProperty.Changed.AddClassHandler<MoonPhase>((moon, _) => moon.BindInk());
    }

    /// <summary>Initializes a new instance of the <see cref="MoonPhase"/> class.</summary>
    public MoonPhase()
    {
        IsHitTestVisible = false;
        BindInk();
        UiVisuals.BindResource(this, MarkProperty, "Blocker.Text.OnAccent");
        UiVisuals.BindResource(this, CoronaProperty, "Blocker.Danger");
    }

    /// <summary>Gets or sets the lit share, 1 (full) to 0 (new).</summary>
    public double Phase
    {
        get => GetValue(PhaseProperty);
        set => SetValue(PhaseProperty, value);
    }

    /// <summary>Gets or sets how far it has lit up on arrival, 0 (dark) to 1; it scales <see cref="Phase"/>.</summary>
    public double Light
    {
        get => GetValue(LightProperty);
        set => SetValue(LightProperty, value);
    }

    /// <summary>Gets or sets what its shape and colour tell.</summary>
    public NotificationSeverity Severity
    {
        get => GetValue(SeverityProperty);
        set => SetValue(SeverityProperty, value);
    }

    /// <inheritdoc />
    public override void Render(DrawingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        double light = Math.Clamp(Light, 0, 1);
        double share = Math.Clamp(Phase, 0, 1) * light;
        if (GetValue(InkProperty) is not { } ink || GetValue(MarkProperty) is not { } mark)
        {
            return;
        }

        if (_lit is null || Math.Abs(share - _litShare) > 0.0001)
        {
            (_lit, _litShare) = (LitPart(share, Radius), share);
        }

        double scale = Math.Min(Bounds.Width, Bounds.Height) / Extent;
        using (context.PushTransform(Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(Bounds.Width / 2, Bounds.Height / 2)))
        {
            using (context.PushOpacity(0.12))
            {
                context.DrawEllipse(ink, null, default, Radius, Radius);
            }

            using (context.PushOpacity(0.5))
            {
                context.DrawEllipse(null, new Pen(ink), default, Radius - 0.5, Radius - 0.5);
            }

            DrawSurroundings(context, ink, light);
            DrawMark(context, ink, light);
            using (context.PushTransform(Matrix.CreateRotation(Lean)))
            {
                context.DrawGeometry(ink, null, _lit);
            }

            using (context.PushTransform(Matrix.CreateRotation(Lean)))
            using (context.PushGeometryClip(_lit))
            using (context.PushTransform(Matrix.CreateRotation(-Lean)))
            {
                DrawSeas(context, mark);
                DrawMark(context, mark, light);
            }
        }
    }

    /// <summary>The lit part of a moon of the given radius around the origin, lit from the left; the terminator is half an ellipse.</summary>
    /// <param name="share">Lit share of the disc's area.</param>
    /// <param name="radius">Radius of the disc.</param>
    /// <returns>The shape.</returns>
    internal static Geometry LitPart(double share, double radius)
    {
        if (share >= 1)
        {
            return new EllipseGeometry(new Rect(-radius, -radius, radius * 2, radius * 2));
        }

        StreamGeometry shape = new();
        using StreamGeometryContext path = shape.Open();
        path.BeginFigure(new Point(0, -radius), true);
        path.ArcTo(new Point(0, radius), new Size(radius, radius), 0, false, SweepDirection.CounterClockwise);
        path.ArcTo(
            new Point(0, -radius),
            new Size(Math.Max(radius * Math.Abs((2 * share) - 1), 0.001), radius),
            0,
            false,
            share > 0.5 ? SweepDirection.CounterClockwise : SweepDirection.Clockwise);
        path.EndFigure(true);
        return shape;
    }

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize) => new(Extent, Extent);

    private void BindInk() => UiVisuals.BindResource(this, InkProperty, Severity switch
    {
        NotificationSeverity.Success => "Blocker.Success",
        NotificationSeverity.Warning => "Blocker.Warning",
        _ => "Blocker.Accent.Bar",
    });

    private static GeometryGroup Union(params (double X, double Y, double Radius)[] discs)
    {
        GeometryGroup group = new() { FillRule = FillRule.NonZero };
        foreach ((double x, double y, double radius) in discs)
        {
            group.Children.Add(new EllipseGeometry(new Rect(x - radius, y - radius, radius * 2, radius * 2)));
        }

        return group;
    }

    private static RadialGradientBrush Glow(Color color) => new()
    {
        RadiusX = RelativeScalar.Parse("50%"),
        RadiusY = RelativeScalar.Parse("50%"),
        GradientStops =
        {
            new GradientStop(new Color(170, color.R, color.G, color.B), Radius / (Extent / 2)),
            new GradientStop(new Color(70, color.R, color.G, color.B), (Radius + 2.5) / (Extent / 2)),
            new GradientStop(new Color(0, color.R, color.G, color.B), 1),
        },
    };

    private void DrawSurroundings(DrawingContext context, IBrush ink, double light)
    {
        if (Severity == NotificationSeverity.Warning)
        {
            using (context.PushOpacity(0.75 * light))
            {
                context.DrawEllipse(null, new Pen(ink, 1.25), default, Radius + 1 + (3 * light), Radius + 1 + (3 * light));
            }
        }
        else if (Severity == NotificationSeverity.Error && GetValue(CoronaProperty) is { } corona)
        {
            using (context.PushOpacity(light))
            {
                context.DrawEllipse(_glow, null, default, Extent / 2, Extent / 2);
                context.DrawEllipse(null, new Pen(corona, 1.75), default, Radius + 0.5, Radius + 0.5);
            }
        }
    }

    private void DrawSeas(DrawingContext context, IBrush mark)
    {
        if (Severity != NotificationSeverity.Info)
        {
            return;
        }

        using (context.PushOpacity(0.11))
        {
            context.DrawGeometry(mark, null, Seas);
        }
    }

    private void DrawMark(DrawingContext context, IBrush brush, double light)
    {
        Pen pen = new(brush, 2.25, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
        if (Severity == NotificationSeverity.Success)
        {
            double drawn = Math.Clamp((light - 0.4) / 0.6, 0, 1) * 3;
            if (drawn > 0)
            {
                context.DrawLine(pen, Tick[0], Tick[0] + ((Tick[1] - Tick[0]) * Math.Min(drawn, 1)));
            }

            if (drawn > 1)
            {
                context.DrawLine(pen, Tick[1], Tick[1] + ((Tick[2] - Tick[1]) * ((drawn - 1) / 2)));
            }
        }
        else if (Severity == NotificationSeverity.Warning)
        {
            using (context.PushOpacity(light))
            {
                context.DrawLine(pen, new Point(0, -6.5), new Point(0, 1.5));
                context.DrawEllipse(brush, null, new Point(0, 6.2), 1.5, 1.5);
            }
        }
        else if (Severity == NotificationSeverity.Error && light > 0.4)
        {
            double arm = 4.4 * (light - 0.4) / 0.6;
            context.DrawLine(pen, new Point(-arm, -arm), new Point(arm, arm));
            context.DrawLine(pen, new Point(arm, -arm), new Point(-arm, arm));
        }
    }
}
