using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using Blocker.UI.Controls.Rendering;
using Blocker.UI.Sdk;

namespace Blocker.UI.Controls;

/// <summary>A rounded icon of the curated set, drawn as a path filled with the inherited foreground so every control state colours it.</summary>
public sealed class GlyphIcon : Control
{
    /// <summary>Identifies the <see cref="Icon"/> styled property.</summary>
    public static readonly StyledProperty<UiIcon> IconProperty =
        AvaloniaProperty.Register<GlyphIcon, UiIcon>(nameof(Icon), UiIcon.Info);

    /// <summary>Identifies the <see cref="IsFilled"/> styled property.</summary>
    public static readonly StyledProperty<bool> IsFilledProperty =
        AvaloniaProperty.Register<GlyphIcon, bool>(nameof(IsFilled));

    /// <summary>Identifies the <see cref="Size"/> styled property.</summary>
    public static readonly StyledProperty<double> SizeProperty =
        AvaloniaProperty.Register<GlyphIcon, double>(nameof(Size), 16.0);

    /// <summary>Identifies the <see cref="Foreground"/> styled property; it is inherited like the foreground of text.</summary>
    public static readonly StyledProperty<IBrush?> ForegroundProperty =
        TextElement.ForegroundProperty.AddOwner<GlyphIcon>();

    private const double Grid = 24;

    static GlyphIcon()
    {
        AffectsRender<GlyphIcon>(IconProperty, IsFilledProperty, ForegroundProperty);
        AffectsMeasure<GlyphIcon>(SizeProperty);
    }

    /// <summary>Gets or sets the icon to draw.</summary>
    public UiIcon Icon
    {
        get => GetValue(IconProperty);
        set => SetValue(IconProperty, value);
    }

    /// <summary>Gets or sets whether the filled variant is drawn, for a selected or active state.</summary>
    public bool IsFilled
    {
        get => GetValue(IsFilledProperty);
        set => SetValue(IsFilledProperty, value);
    }

    /// <summary>Gets or sets the width and height of the icon in DIPs.</summary>
    public double Size
    {
        get => GetValue(SizeProperty);
        set => SetValue(SizeProperty, value);
    }

    /// <summary>Gets or sets the brush the icon is filled with.</summary>
    public IBrush? Foreground
    {
        get => GetValue(ForegroundProperty);
        set => SetValue(ForegroundProperty, value);
    }

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize) => new(Size, Size);

    /// <inheritdoc />
    public override void Render(DrawingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        double scale = Size / Grid;
        using (context.PushTransform(Matrix.CreateScale(scale, scale)))
        {
            context.DrawGeometry(Foreground ?? Brushes.White, null, UiIconMap.ToGeometry(Icon, IsFilled));
        }
    }
}
