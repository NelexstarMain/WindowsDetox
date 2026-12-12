using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Blocker.UI.Controls;

/// <summary>An <see cref="ExpressiveShape"/> filled with a tone container and carrying centred content (an icon or a short value).</summary>
public class ShapeBadge : ContentControl
{
    /// <summary>Identifies the <see cref="Shape"/> dependency property.</summary>
    public static readonly DependencyProperty ShapeProperty = DependencyProperty.Register(
        nameof(Shape), typeof(ExpressiveShape), typeof(ShapeBadge),
        new FrameworkPropertyMetadata(ExpressiveShape.Circle, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Identifies the <see cref="Fill"/> dependency property.</summary>
    public static readonly DependencyProperty FillProperty = DependencyProperty.Register(
        nameof(Fill), typeof(Brush), typeof(ShapeBadge),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Identifies the <see cref="Stroke"/> dependency property.</summary>
    public static readonly DependencyProperty StrokeProperty = DependencyProperty.Register(
        nameof(Stroke), typeof(Brush), typeof(ShapeBadge),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Identifies the <see cref="StrokeThickness"/> dependency property.</summary>
    public static readonly DependencyProperty StrokeThicknessProperty = DependencyProperty.Register(
        nameof(StrokeThickness), typeof(double), typeof(ShapeBadge),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Identifies the <see cref="MorphOnHover"/> dependency property.</summary>
    public static readonly DependencyProperty MorphOnHoverProperty = DependencyProperty.Register(
        nameof(MorphOnHover), typeof(bool), typeof(ShapeBadge), new PropertyMetadata(true, (d, _) => ((ShapeBadge)d).FollowHover()));

    private static readonly DependencyProperty MorphProperty = DependencyProperty.Register(
        "Morph", typeof(double), typeof(ShapeBadge), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Identifies the <see cref="HoverTurn"/> dependency property.</summary>
    public static readonly DependencyProperty HoverTurnProperty = DependencyProperty.Register(
        nameof(HoverTurn), typeof(double), typeof(ShapeBadge), new PropertyMetadata(0.0, (d, _) => ((ShapeBadge)d).FollowHover()));

    /// <summary>Identifies the <see cref="IsSpinning"/> dependency property.</summary>
    public static readonly DependencyProperty IsSpinningProperty = DependencyProperty.Register(
        nameof(IsSpinning), typeof(bool), typeof(ShapeBadge), new PropertyMetadata(false, (d, _) => ((ShapeBadge)d)._gate.Update()));

    /// <summary>Identifies the <see cref="IsHovered"/> dependency property.</summary>
    public static readonly DependencyProperty IsHoveredProperty = DependencyProperty.Register(
        nameof(IsHovered), typeof(bool), typeof(ShapeBadge), new PropertyMetadata(false, (d, _) => ((ShapeBadge)d).FollowHover()));

    /// <summary>How long a spinning shape takes for one full turn.</summary>
    public static readonly TimeSpan SpinPeriod = TimeSpan.FromSeconds(60);

    private static readonly DependencyProperty TurnProperty = DependencyProperty.Register(
        "Turn", typeof(double), typeof(ShapeBadge), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    private static readonly DependencyProperty SpinProperty = DependencyProperty.Register(
        "Spin", typeof(double), typeof(ShapeBadge), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    private const double SwellScale = 0.06;

    private static readonly ControlTemplate CentredContent = BuildTemplate();

    private readonly ContinuousMotionGate _gate;

    private (ExpressiveShape Shape, Size Size, Geometry Geometry)? _cached;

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

    /// <summary>Gets or sets the angle in degrees the shape turns to while hovered; zero keeps it still.</summary>
    public double HoverTurn
    {
        get => (double)GetValue(HoverTurnProperty);
        set => SetValue(HoverTurnProperty, value);
    }

    /// <summary>Gets or sets whether the shape (not its content) rotates slowly, one turn per <see cref="SpinPeriod"/>; it stops while the window is hidden or minimised.</summary>
    public bool IsSpinning
    {
        get => (bool)GetValue(IsSpinningProperty);
        set => SetValue(IsSpinningProperty, value);
    }

    /// <summary>Gets or sets whether the shape counts as hovered although the pointer is over a parent, for badges that cannot be hit themselves.</summary>
    public bool IsHovered
    {
        get => (bool)GetValue(IsHoveredProperty);
        set => SetValue(IsHoveredProperty, value);
    }

    /// <summary>Gets or sets the shape that is drawn.</summary>
    public ExpressiveShape Shape
    {
        get => (ExpressiveShape)GetValue(ShapeProperty);
        set => SetValue(ShapeProperty, value);
    }

    /// <summary>Gets or sets the brush that fills the shape.</summary>
    public Brush? Fill
    {
        get => (Brush?)GetValue(FillProperty);
        set => SetValue(FillProperty, value);
    }

    /// <summary>Gets or sets the brush of the outline.</summary>
    public Brush? Stroke
    {
        get => (Brush?)GetValue(StrokeProperty);
        set => SetValue(StrokeProperty, value);
    }

    /// <summary>Gets or sets the thickness of the outline; the outline is drawn inside the box.</summary>
    public double StrokeThickness
    {
        get => (double)GetValue(StrokeThicknessProperty);
        set => SetValue(StrokeThicknessProperty, value);
    }

    /// <summary>Gets or sets whether the shape morphs to its partner shape while the pointer is over it, and swells slightly for arch and blob.</summary>
    public bool MorphOnHover
    {
        get => (bool)GetValue(MorphOnHoverProperty);
        set => SetValue(MorphOnHoverProperty, value);
    }

    /// <inheritdoc />
    protected override void OnMouseEnter(System.Windows.Input.MouseEventArgs e)
    {
        base.OnMouseEnter(e);
        FollowHover();
    }

    /// <inheritdoc />
    protected override void OnMouseLeave(System.Windows.Input.MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        FollowHover();
    }

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        double inset = Stroke is null ? 0 : Math.Max(StrokeThickness, 0) / 2;
        Size box = new(Math.Max(ActualWidth - (2 * inset), 0), Math.Max(ActualHeight - (2 * inset), 0));
        if (box.Width == 0 || box.Height == 0)
        {
            return;
        }

        double morph = (double)GetValue(MorphProperty);
        ExpressiveShape? partner = MorphOnHover && morph != 0 ? ShapeMath.Partner(Shape) : null;
        Geometry geometry = partner is { } target ? ShapeGeometry.CreateMorph(Shape, target, morph, box) : GeometryFor(box);
        Pen? pen = Stroke is null || StrokeThickness <= 0 ? null : new Pen(Stroke, StrokeThickness) { LineJoin = PenLineJoin.Round };
        drawingContext.PushTransform(new TranslateTransform(inset, inset));
        double angle = (double)GetValue(TurnProperty) + (double)GetValue(SpinProperty);
        if (angle != 0)
        {
            drawingContext.PushTransform(new RotateTransform(angle, box.Width / 2, box.Height / 2));
        }

        if (MorphOnHover && morph != 0 && ShapeMath.Swells(Shape))
        {
            double swell = 1 + (SwellScale * morph);
            drawingContext.PushTransform(new ScaleTransform(swell, swell, box.Width / 2, box.Height / 2));
            drawingContext.DrawGeometry(Fill, pen, geometry);
            drawingContext.Pop();
        }
        else
        {
            drawingContext.DrawGeometry(Fill, pen, geometry);
        }

        if (angle != 0)
        {
            drawingContext.Pop();
        }

        drawingContext.Pop();
    }

    private void FollowHover()
    {
        bool hovered = (IsMouseOver || IsHovered) && Motion.Enabled;
        double morph = MorphOnHover && hovered && (ShapeMath.Partner(Shape) is not null || ShapeMath.Swells(Shape)) ? 1 : 0;
        Follow(MorphProperty, morph);
        Follow(TurnProperty, hovered ? HoverTurn : 0);
    }

    private void Follow(DependencyProperty property, double target)
    {
        double current = (double)GetValue(property);
        if (current != target)
        {
            BeginAnimation(property, Motion.Sprung(current, target, Motion.Entrance, hold: true));
        }
    }

    private void UpdateSpin()
    {
        if (!IsSpinning || !_gate.CanRun)
        {
            BeginAnimation(SpinProperty, null);
            return;
        }

        BeginAnimation(SpinProperty, new DoubleAnimation(0, 360, SpinPeriod) { RepeatBehavior = RepeatBehavior.Forever });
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

    private static ControlTemplate BuildTemplate()
    {
        FrameworkElementFactory presenter = new(typeof(ContentPresenter));
        presenter.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
        presenter.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        ControlTemplate template = new(typeof(ShapeBadge)) { VisualTree = presenter };
        template.Seal();
        return template;
    }
}
