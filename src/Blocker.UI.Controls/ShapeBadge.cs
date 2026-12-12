using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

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

    private static readonly ControlTemplate CentredContent = BuildTemplate();

    private (ExpressiveShape Shape, Size Size, Geometry Geometry)? _cached;

    /// <summary>Initializes a new instance of the <see cref="ShapeBadge"/> class.</summary>
    public ShapeBadge()
    {
        Template = CentredContent;
        Focusable = false;
        IsTabStop = false;
        HorizontalContentAlignment = HorizontalAlignment.Center;
        VerticalContentAlignment = VerticalAlignment.Center;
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

        Geometry geometry = GeometryFor(box);
        Pen? pen = Stroke is null || StrokeThickness <= 0 ? null : new Pen(Stroke, StrokeThickness) { LineJoin = PenLineJoin.Round };
        drawingContext.PushTransform(new TranslateTransform(inset, inset));
        drawingContext.DrawGeometry(Fill, pen, geometry);
        drawingContext.Pop();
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
