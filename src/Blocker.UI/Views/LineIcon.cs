using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;

namespace Blocker.UI.Views;

/// <summary>A thin minimal one-to-three-stroke navigation icon drawn on a 24×24 grid, stroked with the inherited foreground so item states apply.</summary>
internal sealed class LineIcon : Control
{
    private const double Grid = 24;
    private const double StrokeThickness = 1.75;

    /// <summary>Identifies the <see cref="Data"/> property.</summary>
    public static readonly StyledProperty<Geometry?> DataProperty = AvaloniaProperty.Register<LineIcon, Geometry?>(nameof(Data));

    /// <summary>Identifies the <see cref="Size"/> property.</summary>
    public static readonly StyledProperty<double> SizeProperty = AvaloniaProperty.Register<LineIcon, double>(nameof(Size), Grid * 0.78);

    static LineIcon()
    {
        AffectsRender<LineIcon>(DataProperty, SizeProperty, TextElement.ForegroundProperty);
        AffectsMeasure<LineIcon>(SizeProperty);
    }

    /// <summary>Gets or sets the outline, in 24×24 grid coordinates.</summary>
    public Geometry? Data
    {
        get => GetValue(DataProperty);
        set => SetValue(DataProperty, value);
    }

    /// <summary>Gets or sets the width and height the icon is drawn at.</summary>
    public double Size
    {
        get => GetValue(SizeProperty);
        set => SetValue(SizeProperty, value);
    }

    /// <inheritdoc />
    public override void Render(DrawingContext context)
    {
        if (Data is not { } data)
        {
            return;
        }

        double scale = Size / Grid;
        Pen pen = new(TextElement.GetForeground(this), StrokeThickness, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
        using (context.PushTransform(Matrix.CreateScale(scale, scale)))
        {
            context.DrawGeometry(null, pen, data);
        }
    }

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize) => new(Size, Size);
}
