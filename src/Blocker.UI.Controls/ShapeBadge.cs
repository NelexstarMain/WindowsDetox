using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;

namespace Blocker.UI.Controls;

/// <summary>An <see cref="ExpressiveShape"/> filled with a tone container and carrying centred content (an icon or a short value).</summary>
public class ShapeBadge : ContentControl
{
    /// <summary>Identifies the <see cref="Shape"/> styled property.</summary>
    public static readonly StyledProperty<ExpressiveShape> ShapeProperty =
        AvaloniaProperty.Register<ShapeBadge, ExpressiveShape>(nameof(Shape), ExpressiveShape.Circle);

    /// <summary>Identifies the <see cref="Fill"/> styled property.</summary>
    public static readonly StyledProperty<IBrush?> FillProperty =
        AvaloniaProperty.Register<ShapeBadge, IBrush?>(nameof(Fill));

    /// <summary>Identifies the <see cref="Stroke"/> styled property.</summary>
    public static readonly StyledProperty<IBrush?> StrokeProperty =
        AvaloniaProperty.Register<ShapeBadge, IBrush?>(nameof(Stroke));

    /// <summary>Identifies the <see cref="StrokeThickness"/> styled property.</summary>
    public static readonly StyledProperty<double> StrokeThicknessProperty =
        AvaloniaProperty.Register<ShapeBadge, double>(nameof(StrokeThickness));

    /// <summary>Identifies the <see cref="MorphOnHover"/> styled property.</summary>
    public static readonly StyledProperty<bool> MorphOnHoverProperty =
        AvaloniaProperty.Register<ShapeBadge, bool>(nameof(MorphOnHover), true);

    /// <summary>Identifies the <see cref="HoverTurn"/> styled property.</summary>
    public static readonly StyledProperty<double> HoverTurnProperty =
        AvaloniaProperty.Register<ShapeBadge, double>(nameof(HoverTurn));

    /// <summary>Identifies the <see cref="IsSpinning"/> styled property.</summary>
    public static readonly StyledProperty<bool> IsSpinningProperty =
        AvaloniaProperty.Register<ShapeBadge, bool>(nameof(IsSpinning));

    /// <summary>Identifies the <see cref="IsHovered"/> styled property.</summary>
    public static readonly StyledProperty<bool> IsHoveredProperty =
        AvaloniaProperty.Register<ShapeBadge, bool>(nameof(IsHovered));

    /// <summary>How long a spinning shape takes for one full turn.</summary>
    public static readonly TimeSpan SpinPeriod = TimeSpan.FromSeconds(60);

    private static readonly StyledProperty<double> MorphProperty =
        AvaloniaProperty.Register<ShapeBadge, double>("Morph");

    private static readonly StyledProperty<double> TurnProperty =
        AvaloniaProperty.Register<ShapeBadge, double>("Turn");

    private static readonly FuncControlTemplate<ShapeBadge> CentredContent = new((_, _) => new ContentPresenter
    {
        Name = "PART_ContentPresenter",
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center,
        [!ContentPresenter.ContentProperty] = new TemplateBinding(ContentProperty),
        [!ContentPresenter.ContentTemplateProperty] = new TemplateBinding(ContentTemplateProperty),
    });

    private const double SwellScale = 0.06;

    private readonly ContinuousMotionGate _gate;

    private (ExpressiveShape Shape, Size Size, Geometry Geometry)? _cached;
    private long _spinStarted;
    private double _spin;
    private bool _spinning;
    private bool _frameRequested;

    /// <summary>Initializes a new instance of the <see cref="ShapeBadge"/> class.</summary>
    public ShapeBadge()
    {
        Template = CentredContent;
        Focusable = false;
        IsTabStop = false;
        HorizontalContentAlignment = HorizontalAlignment.Center;
        VerticalContentAlignment = VerticalAlignment.Center;
        _gate = new ContinuousMotionGate(this, UpdateSpin);
    }

    static ShapeBadge()
    {
        AffectsRender<ShapeBadge>(ShapeProperty, FillProperty, StrokeProperty, StrokeThicknessProperty, MorphProperty, TurnProperty);
        MorphOnHoverProperty.Changed.AddClassHandler<ShapeBadge>((badge, _) => badge.FollowHover());
        HoverTurnProperty.Changed.AddClassHandler<ShapeBadge>((badge, _) => badge.FollowHover());
        IsHoveredProperty.Changed.AddClassHandler<ShapeBadge>((badge, _) => badge.FollowHover());
        IsPointerOverProperty.Changed.AddClassHandler<ShapeBadge>((badge, _) => badge.FollowHover());
        IsSpinningProperty.Changed.AddClassHandler<ShapeBadge>((badge, _) => badge._gate.Update());
    }

    /// <summary>Gets or sets the angle in degrees the shape turns to while hovered; zero keeps it still.</summary>
    public double HoverTurn
    {
        get => GetValue(HoverTurnProperty);
        set => SetValue(HoverTurnProperty, value);
    }

    /// <summary>Gets or sets whether the shape (not its content) rotates slowly, one turn per <see cref="SpinPeriod"/>; it stops while the window is hidden or minimised.</summary>
    public bool IsSpinning
    {
        get => GetValue(IsSpinningProperty);
        set => SetValue(IsSpinningProperty, value);
    }

    /// <summary>Gets or sets whether the shape counts as hovered although the pointer is over a parent, for badges that cannot be hit themselves.</summary>
    public bool IsHovered
    {
        get => GetValue(IsHoveredProperty);
        set => SetValue(IsHoveredProperty, value);
    }

    /// <summary>Gets or sets the shape that is drawn.</summary>
    public ExpressiveShape Shape
    {
        get => GetValue(ShapeProperty);
        set => SetValue(ShapeProperty, value);
    }

    /// <summary>Gets or sets the brush that fills the shape.</summary>
    public IBrush? Fill
    {
        get => GetValue(FillProperty);
        set => SetValue(FillProperty, value);
    }

    /// <summary>Gets or sets the brush of the outline.</summary>
    public IBrush? Stroke
    {
        get => GetValue(StrokeProperty);
        set => SetValue(StrokeProperty, value);
    }

    /// <summary>Gets or sets the thickness of the outline; the outline is drawn inside the box.</summary>
    public double StrokeThickness
    {
        get => GetValue(StrokeThicknessProperty);
        set => SetValue(StrokeThicknessProperty, value);
    }

    /// <summary>Gets or sets whether the shape morphs to its partner shape while the pointer is over it, and swells slightly for arch and blob.</summary>
    public bool MorphOnHover
    {
        get => GetValue(MorphOnHoverProperty);
        set => SetValue(MorphOnHoverProperty, value);
    }

    /// <inheritdoc />
    public override void Render(DrawingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        double inset = Stroke is null ? 0 : Math.Max(StrokeThickness, 0) / 2;
        Size box = new(Math.Max(Bounds.Width - (2 * inset), 0), Math.Max(Bounds.Height - (2 * inset), 0));
        if (box.Width == 0 || box.Height == 0)
        {
            return;
        }

        double morph = GetValue(MorphProperty);
        ExpressiveShape? partner = MorphOnHover && morph != 0 ? ShapeMath.Partner(Shape) : null;
        Geometry geometry = partner is { } target ? ShapeGeometry.CreateMorph(Shape, target, morph, box) : GeometryFor(box);
        Pen? pen = Stroke is null || StrokeThickness <= 0 ? null : new Pen(Stroke, StrokeThickness, lineJoin: PenLineJoin.Round);
        double angle = GetValue(TurnProperty) + _spin;
        Point centre = new(box.Width / 2, box.Height / 2);
        Matrix placement = Matrix.CreateTranslation(inset, inset);
        if (angle != 0)
        {
            placement = Matrix.CreateTranslation(-centre.X, -centre.Y) * Matrix.CreateRotation(angle * Math.PI / 180) * Matrix.CreateTranslation(centre.X, centre.Y) * placement;
        }

        if (MorphOnHover && morph != 0 && ShapeMath.Swells(Shape))
        {
            double swell = 1 + (SwellScale * morph);
            placement = Matrix.CreateTranslation(-centre.X, -centre.Y) * Matrix.CreateScale(swell, swell) * Matrix.CreateTranslation(centre.X, centre.Y) * placement;
        }

        using (context.PushTransform(placement))
        {
            context.DrawGeometry(Fill, pen, geometry);
        }
    }

    private void FollowHover()
    {
        bool hovered = (IsPointerOver || IsHovered) && Motion.Enabled;
        double morph = MorphOnHover && hovered && (ShapeMath.Partner(Shape) is not null || ShapeMath.Swells(Shape)) ? 1 : 0;
        Follow(MorphProperty, morph);
        Follow(TurnProperty, hovered ? HoverTurn : 0);
    }

    private void Follow(StyledProperty<double> property, double target)
    {
        double current = GetValue(property);
        if (current != target)
        {
            _ = Motion.Sprung(this, property, current, target, Motion.Entrance, hold: true);
        }
    }

    private void UpdateSpin()
    {
        bool wanted = IsSpinning && _gate.CanRun;
        if (wanted == _spinning)
        {
            return;
        }

        _spinning = wanted;
        if (!wanted)
        {
            _spin = 0;
            InvalidateVisual();
            return;
        }

        _spinStarted = TimeProvider.System.GetTimestamp();
        RequestFrame();
    }

    private void RequestFrame()
    {
        if (_frameRequested || TopLevel.GetTopLevel(this) is not { } top)
        {
            return;
        }

        _frameRequested = true;
        top.RequestAnimationFrame(OnFrame);
    }

    private void OnFrame(TimeSpan timestamp)
    {
        _frameRequested = false;
        if (!_spinning)
        {
            return;
        }

        TimeSpan elapsed = TimeProvider.System.GetElapsedTime(_spinStarted);
        _spin = 360 * (elapsed.TotalMilliseconds % SpinPeriod.TotalMilliseconds / SpinPeriod.TotalMilliseconds);
        if (_gate.CanRun)
        {
            InvalidateVisual();
        }

        RequestFrame();
    }

    private Geometry GeometryFor(Size box)
    {
        if (_cached is { } cached && cached.Shape == Shape && cached.Size == box)
        {
            return cached.Geometry;
        }

        Geometry geometry = ShapeGeometry.Create(Shape, box);
        _cached = (Shape, box, geometry);
        return geometry;
    }
}
