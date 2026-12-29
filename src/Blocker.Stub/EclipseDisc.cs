using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Rendering;
using Blocker.UI.Controls;

namespace Blocker.Stub;

/// <summary>
/// The round glass of the block notice: the icon of the blocked app is the sun and an ink moon eclipses it. The moon travels from the
/// lower left to the upper right, the way the crescent of the app mark opens, covers the icon for an instant while a corona and one
/// glint flare up, and rests so that a crescent of the icon stays visible. Without an icon the lit crescent itself is the app mark.
/// </summary>
internal sealed class EclipseDisc : Control, ICustomHitTest
{
    /// <summary>Identifies the <see cref="Icon"/> property.</summary>
    public static readonly StyledProperty<IImage?> IconProperty = AvaloniaProperty.Register<EclipseDisc, IImage?>(nameof(Icon));

    /// <summary>Identifies the <see cref="Moon"/> property.</summary>
    public static readonly StyledProperty<double> MoonProperty = AvaloniaProperty.Register<EclipseDisc, double>(nameof(Moon), Rising);

    /// <summary>Identifies the <see cref="Flare"/> property.</summary>
    public static readonly StyledProperty<double> FlareProperty = AvaloniaProperty.Register<EclipseDisc, double>(nameof(Flare));

    /// <summary>Identifies the <see cref="Glass"/> property.</summary>
    public static readonly StyledProperty<IBrush?> GlassProperty = AvaloniaProperty.Register<EclipseDisc, IBrush?>(nameof(Glass));

    /// <summary>Identifies the <see cref="Rim"/> property.</summary>
    public static readonly StyledProperty<IBrush?> RimProperty = AvaloniaProperty.Register<EclipseDisc, IBrush?>(nameof(Rim));

    /// <summary>Identifies the <see cref="Ink"/> property.</summary>
    public static readonly StyledProperty<IBrush?> InkProperty = AvaloniaProperty.Register<EclipseDisc, IBrush?>(nameof(Ink));

    /// <summary>Identifies the <see cref="BoxShadow"/> property.</summary>
    public static readonly StyledProperty<BoxShadows> BoxShadowProperty = Border.BoxShadowProperty.AddOwner<EclipseDisc>();

    /// <summary>Diameter of the disc.</summary>
    public const double Diameter = 64;

    /// <summary>Position of the moon just outside the lower left edge.</summary>
    public const double Rising = -64;

    /// <summary>How long the whole eclipse takes, from the first contact until the moon rests.</summary>
    public static readonly TimeSpan Duration = TimeSpan.FromMilliseconds(700);

    /// <summary>Wait before the first contact, while the disc surfaces.</summary>
    public static readonly TimeSpan FirstContact = TimeSpan.FromMilliseconds(140);

    private const double Radius = Diameter / 2;
    private const double MoonRadius = 28.5;
    private const double IconSize = 34;
    private const double CoronaRadius = Radius + 20;
    private const double Totality = 0.5;
    private const double Emergence = 0.62;
    private const double Creep = 0.7;
    private const double FlareStart = 0.4;

    private static readonly Vector Path = new(0.836, -0.549);
    private static readonly IBrush Dusk = Ring(Color.FromArgb(0x47, 0x10, 0x18, 0x1C), 1);
    private static readonly IBrush Corona = Ring(Colors.White, 0.8);
    private static readonly IBrush Spark = Glow();
    private static readonly StreamGeometry Star = CreateStar();

    static EclipseDisc() => AffectsRender<EclipseDisc>(IconProperty, MoonProperty, FlareProperty, GlassProperty, RimProperty, InkProperty, BoxShadowProperty);

    /// <summary>Gets or sets the icon of the blocked app; the app mark takes its place when there is none.</summary>
    public IImage? Icon
    {
        get => GetValue(IconProperty);
        set => SetValue(IconProperty, value);
    }

    /// <summary>Gets or sets how far the moon is from covering the disc, along its path; 0 is totality.</summary>
    public double Moon
    {
        get => GetValue(MoonProperty);
        set => SetValue(MoonProperty, value);
    }

    /// <summary>Gets or sets the progress of the flare at totality, dark at 0 and at 1.</summary>
    public double Flare
    {
        get => GetValue(FlareProperty);
        set => SetValue(FlareProperty, value);
    }

    /// <summary>Gets or sets the glass of the disc.</summary>
    public IBrush? Glass
    {
        get => GetValue(GlassProperty);
        set => SetValue(GlassProperty, value);
    }

    /// <summary>Gets or sets the light along the edge.</summary>
    public IBrush? Rim
    {
        get => GetValue(RimProperty);
        set => SetValue(RimProperty, value);
    }

    /// <summary>Gets or sets the moon's ink.</summary>
    public IBrush? Ink
    {
        get => GetValue(InkProperty);
        set => SetValue(InkProperty, value);
    }

    /// <summary>Gets or sets the shadow of the disc.</summary>
    public BoxShadows BoxShadow
    {
        get => GetValue(BoxShadowProperty);
        set => SetValue(BoxShadowProperty, value);
    }

    /// <summary>Gets where the moon rests by itself.</summary>
    public double Settled => Icon is null ? 14 : 29;

    /// <summary>Gets where the moon waits while the user looks at the notice.</summary>
    public double Aside => Icon is null ? 19 : 48;

    /// <summary>Lets the eclipse happen once.</summary>
    /// <returns>A task that completes when the moon rests or was sent elsewhere.</returns>
    public Task EclipseAsync()
    {
        double settled = Settled;
        _ = Motion.Tween(this, FlareProperty, 0, 1, Duration * (1 - FlareStart), static t => t, hold: true, delay: FirstContact + (Duration * FlareStart));
        return Motion.Tween(this, MoonProperty, Rising, settled, Duration, t => (MoonAt(t, settled) - Rising) / (settled - Rising), hold: true, delay: FirstContact);
    }

    /// <summary>Moves the moon out of the way or back.</summary>
    /// <param name="clear">Whether the icon should be clear.</param>
    public void Look(bool clear) => _ = Motion.Follow(this, MoonProperty, clear ? Aside : Settled, MotionSpring.Fluid);

    /// <summary>Covers the disc again while the notice leaves.</summary>
    /// <param name="duration">How long it takes.</param>
    public void Cover(TimeSpan duration) => _ = Motion.Animate(this, MoonProperty, Moon, 0, duration, hold: true);

    /// <summary>Gets the position of the moon during the eclipse: it slows down into totality, creeps through it and glides on to rest.</summary>
    /// <param name="progress">Progress from 0 to 1.</param>
    /// <param name="settled">Where it rests.</param>
    /// <returns>The distance from totality along the path.</returns>
    public static double MoonAt(double progress, double settled)
    {
        if (progress < Totality)
        {
            double rest = 1 - (progress / Totality);
            return -Creep + ((Rising + Creep) * rest * rest);
        }

        return progress < Emergence
            ? -Creep + (2 * Creep * (progress - Totality) / (Emergence - Totality))
            : Creep + ((settled - Creep) * Smooth((progress - Emergence) / (1 - Emergence)));
    }

    /// <inheritdoc />
    public bool HitTest(Point point) => ((Vector)(point - Bounds.WithX(0).WithY(0).Center)).Length <= Radius;

    /// <inheritdoc />
    public override void Render(DrawingContext context)
    {
        Point center = new(Bounds.Width / 2, Bounds.Height / 2);
        double near = 1 - Math.Clamp((Math.Abs(Moon) - 4) / 14, 0, 1);
        double corona = near * Math.Min(Smooth(Flare / 0.25), Smooth((1 - Flare) / 0.7));
        double glint = near * Smooth(1 - (Math.Abs(Flare - 0.45) / 0.3));
        if (corona > 0)
        {
            using DrawingContext.PushedState dusk = context.PushOpacity(corona);
            context.DrawEllipse(Dusk, null, center, CoronaRadius, CoronaRadius);
        }

        Rect disc = new(center.X - Radius, center.Y - Radius, Diameter, Diameter);
        context.DrawRectangle(Glass, null, new RoundedRect(disc, Radius), BoxShadow);
        if (Icon is { } icon)
        {
            context.DrawImage(icon, new Rect(icon.Size), new Rect(center.X - (IconSize / 2), center.Y - (IconSize / 2), IconSize, IconSize));
        }

        using (context.PushClip(new RoundedRect(disc.Deflate(1), Radius - 1)))
        {
            Point moon = center + (Path * Moon);
            using DrawingContext.PushedState smoked = context.PushOpacity(Icon is null ? 1 : 0.94);
            context.DrawEllipse(Ink, new Pen(Rim, 0.75), moon, MoonRadius, MoonRadius);
        }

        context.DrawEllipse(null, new Pen(Rim), center, Radius - 0.5, Radius - 0.5);
        if (corona > 0)
        {
            using DrawingContext.PushedState light = context.PushOpacity(corona);
            context.DrawEllipse(Corona, null, center, CoronaRadius, CoronaRadius);
            context.DrawEllipse(null, new Pen(Brushes.White, 2), center, Radius - 1.5, Radius - 1.5);
        }

        if (glint > 0)
        {
            Point edge = center - (Path * (Radius - 1.5));
            using DrawingContext.PushedState light = context.PushOpacity(Math.Min(glint * 1.5, 1));
            using DrawingContext.PushedState place = context.PushTransform(Matrix.CreateScale(glint, glint) * Matrix.CreateTranslation(edge.X, edge.Y));
            context.DrawEllipse(Spark, null, default, 13, 13);
            context.DrawGeometry(Brushes.White, null, Star);
        }
    }

    private static double Smooth(double t)
    {
        double clamped = Math.Clamp(t, 0, 1);
        return clamped * clamped * (3 - (2 * clamped));
    }

    private static IBrush Ring(Color color, double reach)
    {
        const double Edge = (Radius - 1.5) / CoronaRadius;
        Color none = new(0, color.R, color.G, color.B);
        Color soft = new((byte)(color.A * 0.32), color.R, color.G, color.B);
        Color faint = new((byte)(color.A * 0.08), color.R, color.G, color.B);
        return new RadialGradientBrush
        {
            GradientStops =
            [
                new GradientStop(none, 0),
                new GradientStop(none, Edge - 0.02),
                new GradientStop(color, Edge),
                new GradientStop(soft, Edge + ((1 - Edge) * reach * 0.35)),
                new GradientStop(faint, Edge + ((1 - Edge) * reach * 0.7)),
                new GradientStop(none, Edge + ((1 - Edge) * reach)),
            ],
        }.ToImmutable();
    }

    private static IBrush Glow() => new RadialGradientBrush
    {
        GradientStops =
        [
            new GradientStop(Colors.White, 0),
            new GradientStop(Color.FromArgb(0x99, 0xFF, 0xFF, 0xFF), 0.3),
            new GradientStop(Color.FromArgb(0, 0xFF, 0xFF, 0xFF), 1),
        ],
    }.ToImmutable();

    private static StreamGeometry CreateStar()
    {
        const double Long = 18;
        const double Waist = 1.3;
        StreamGeometry star = new();
        using StreamGeometryContext draw = star.Open();
        for (int i = 0; i < 8; i++)
        {
            double angle = i * Math.PI / 4;
            double reach = i % 2 == 0 ? Long : Waist;
            Point point = new(reach * Math.Cos(angle), reach * Math.Sin(angle));
            if (i == 0)
            {
                draw.BeginFigure(point, isFilled: true);
            }
            else
            {
                draw.LineTo(point);
            }
        }

        draw.EndFigure(isClosed: true);
        return star;
    }
}
