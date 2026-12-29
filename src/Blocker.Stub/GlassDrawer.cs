using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Rendering;
using Avalonia.VisualTree;

namespace Blocker.Stub;

/// <summary>
/// A drawer of smoked glass that slides out to the left from behind something standing at its right end. The glass is drawn only as far
/// as it is out; its left end is round and carries a crescent of light. The content lies in it and travels a few pixels behind the edge,
/// and each part shows only while it has room beside whatever covers the right end, so nothing is ever cut. The whole state follows
/// <see cref="Open"/>, so the drawer can turn round at any moment.
/// </summary>
internal sealed class GlassDrawer : Decorator, ICustomHitTest
{
    /// <summary>Identifies the <see cref="Open"/> property.</summary>
    public static readonly StyledProperty<double> OpenProperty = AvaloniaProperty.Register<GlassDrawer, double>(nameof(Open));

    /// <summary>Identifies the <see cref="Background"/> property.</summary>
    public static readonly StyledProperty<IBrush?> BackgroundProperty = Border.BackgroundProperty.AddOwner<GlassDrawer>();

    /// <summary>Identifies the <see cref="Rim"/> property.</summary>
    public static readonly StyledProperty<IBrush?> RimProperty = AvaloniaProperty.Register<GlassDrawer, IBrush?>(nameof(Rim));

    /// <summary>Identifies the <see cref="BoxShadow"/> property.</summary>
    public static readonly StyledProperty<BoxShadows> BoxShadowProperty = Border.BoxShadowProperty.AddOwner<GlassDrawer>();

    private const double Lag = 8;
    private const double LagShare = 0.25;
    private const double LongestFade = 60;
    private const double LimbWidth = 0.22;
    private const double LimbLight = 0.55;

    private readonly TranslateTransform _shift = new();
    private StreamGeometry? _limb;

    static GlassDrawer() => AffectsRender<GlassDrawer>(OpenProperty, BackgroundProperty, RimProperty, BoxShadowProperty);

    /// <summary>Gets or sets how far the drawer is out: 0 is hidden, 1 is fully out; a spring may pass 1 for a moment.</summary>
    public double Open
    {
        get => GetValue(OpenProperty);
        set => SetValue(OpenProperty, value);
    }

    /// <summary>Gets or sets the glass.</summary>
    public IBrush? Background
    {
        get => GetValue(BackgroundProperty);
        set => SetValue(BackgroundProperty, value);
    }

    /// <summary>Gets or sets the light along the edge.</summary>
    public IBrush? Rim
    {
        get => GetValue(RimProperty);
        set => SetValue(RimProperty, value);
    }

    /// <summary>Gets or sets the shadow.</summary>
    public BoxShadows BoxShadow
    {
        get => GetValue(BoxShadowProperty);
        set => SetValue(BoxShadowProperty, value);
    }

    /// <summary>Gets or sets the width at the right end that something else covers.</summary>
    public double Covered { get; set; }

    /// <summary>Gets or sets the parts of the content that show one by one.</summary>
    public IReadOnlyList<Control> Parts { get; set; } = [];

    /// <summary>Gets the glass that shows at this moment, in the coordinates of the drawer.</summary>
    public Rect Shown => Out(Bounds.Size);

    /// <summary>Gets how visible a part of the content is.</summary>
    /// <param name="room">Free space between the part and the covered end while the drawer is fully out.</param>
    /// <param name="hidden">How much of the drawer is still hidden.</param>
    /// <returns>The opacity: 0 until the part fits beside the covered end, 1 when the drawer is out.</returns>
    public static double Visibility(double room, double hidden)
    {
        double start = Math.Max(Math.Max(room - Lag, Math.Min(room, Lag / LagShare) / (1 + LagShare)), 1);
        double shown = Math.Clamp((start - hidden) / Math.Min(start, LongestFade), 0, 1);
        return shown * shown * (3 - (2 * shown));
    }

    /// <inheritdoc />
    public override void Render(DrawingContext context)
    {
        if (Open <= 0)
        {
            return;
        }

        Rect glass = Shown;
        double radius = glass.Height / 2;
        CornerRadius round = new(radius, 0, 0, radius);
        context.DrawRectangle(Background, null, new RoundedRect(glass, round), BoxShadow);
        if (glass.Width > radius)
        {
            using DrawingContext.PushedState light = context.PushOpacity(LimbLight);
            using DrawingContext.PushedState place = context.PushTransform(Matrix.CreateTranslation(glass.X, 0));
            context.DrawGeometry(Rim, null, _limb ??= CreateLimb(radius));
        }

        context.DrawRectangle(null, new Pen(Rim), new RoundedRect(glass.Deflate(0.5), round));
    }

    /// <inheritdoc />
    public bool HitTest(Point point) => Shown.Contains(point);

    /// <inheritdoc />
    protected override Size ArrangeOverride(Size finalSize)
    {
        Size arranged = base.ArrangeOverride(finalSize);
        MoveContent(arranged);
        return arranged;
    }

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == OpenProperty || change.Property == ChildProperty)
        {
            MoveContent(Bounds.Size);
        }
    }

    private Rect Out(Size size)
    {
        double width = size.Width * Math.Max(Open, 0);
        return new Rect(size.Width - width, 0, width, size.Height);
    }

    private void MoveContent(Size size)
    {
        if (Child is not { } child)
        {
            return;
        }

        double hidden = Out(size).X;
        _shift.X = hidden + Math.Clamp(hidden * LagShare, 0, Lag);
        child.RenderTransform = _shift;
        foreach (Control part in Parts)
        {
            part.Opacity = Visibility(size.Width - Covered - RightEdge(part), hidden);
        }
    }

    private double RightEdge(Control part)
    {
        double right = part.Bounds.Width;
        for (Visual? current = part; current is not null && current != this; current = current.GetVisualParent())
        {
            right += current.Bounds.X;
        }

        return right;
    }

    private static StreamGeometry CreateLimb(double radius)
    {
        StreamGeometry limb = new();
        using StreamGeometryContext draw = limb.Open();
        draw.BeginFigure(new Point(radius, 0), isFilled: true);
        draw.ArcTo(new Point(radius, radius * 2), new Size(radius, radius), 0, isLargeArc: false, SweepDirection.CounterClockwise);
        draw.ArcTo(new Point(radius, 0), new Size(radius * (1 - LimbWidth), radius), 0, isLargeArc: false, SweepDirection.Clockwise);
        draw.EndFigure(isClosed: true);
        return limb;
    }
}
