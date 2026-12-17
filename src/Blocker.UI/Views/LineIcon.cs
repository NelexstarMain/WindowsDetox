using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using Blocker.UI.Controls.Rendering;
using Blocker.UI.Sdk;

namespace Blocker.UI.Views;

/// <summary>A rounded navigation icon drawn on a 24×24 grid and filled with the inherited foreground, so item states apply.</summary>
internal sealed class LineIcon : Control
{
    private const double Grid = 24;

    /// <summary>Identifies the <see cref="Art"/> property.</summary>
    public static readonly StyledProperty<IconArt?> ArtProperty = AvaloniaProperty.Register<LineIcon, IconArt?>(nameof(Art));

    /// <summary>Identifies the <see cref="Filled"/> property.</summary>
    public static readonly StyledProperty<bool> FilledProperty = AvaloniaProperty.Register<LineIcon, bool>(nameof(Filled));

    /// <summary>Identifies the <see cref="Size"/> property.</summary>
    public static readonly StyledProperty<double> SizeProperty = AvaloniaProperty.Register<LineIcon, double>(nameof(Size), Grid * 0.78);

    static LineIcon()
    {
        AffectsRender<LineIcon>(ArtProperty, FilledProperty, SizeProperty, TextElement.ForegroundProperty);
        AffectsMeasure<LineIcon>(SizeProperty);
    }

    /// <summary>Gets or sets the icon art, in 24×24 grid coordinates.</summary>
    public IconArt? Art
    {
        get => GetValue(ArtProperty);
        set => SetValue(ArtProperty, value);
    }

    /// <summary>Gets or sets a value indicating whether the filled variant is drawn, for the selected or active state.</summary>
    public bool Filled
    {
        get => GetValue(FilledProperty);
        set => SetValue(FilledProperty, value);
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
        if (Art is not { } art)
        {
            return;
        }

        double scale = Size / Grid;
        using (context.PushTransform(Matrix.CreateScale(scale, scale)))
        {
            context.DrawGeometry(TextElement.GetForeground(this), null, Filled ? art.Filled : art.Outline);
        }
    }

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize) => new(Size, Size);
}

/// <summary>The navigation icons of the main window.</summary>
internal static class AppIconArt
{
    public static readonly IconArt Session = new(
        "M3 12 A9 9 0 1 0 21 12 A9 9 0 1 0 3 12 Z",
        "",
        "",
        "M11.69 9.2 A1.4 1.4 0 0 0 9.6 10.41 L9.6 13.59 A1.4 1.4 0 0 0 11.69 14.8 L14.47 13.22 A1.4 1.4 0 0 0 14.47 10.78 Z");

    public static readonly IconArt Setup = new(
        "M12 3.2 L18.8 5.7 Q20 6.1 20 7.3 V11.5 C20 15.8 16.7 19 12.6 20.7 Q12 20.95 11.4 20.7 C7.3 19 4 15.8 4 11.5 V7.3 Q4 6.1 5.2 5.7 Z",
        "",
        "M8.6 11.9 L9.9 13.2 A1.5 1.5 0 0 0 12.06 13.17 L15.4 9.6",
        "");

    public static readonly IconArt Limits = new(
        "M9 4 H15 C16.1 4 17 4.9 17 6 V6.8 C17 9 15.5 10.5 13.8 12 C15.5 13.5 17 15 17 17.2 V18 C17 19.1 16.1 20 15 20 H9 C7.9 20 7 19.1 7 18 V17.2 C7 15 8.5 13.5 10.2 12 C8.5 10.5 7 9 7 6.8 V6 C7 4.9 7.9 4 9 4 Z",
        "",
        "",
        "M10.8 16.6 A1.2 1.2 0 1 0 13.2 16.6 A1.2 1.2 0 1 0 10.8 16.6 Z");

    public static readonly IconArt Plugins = new(
        "M6 7.5 H8.25 A2.5 2.5 0 1 1 12.25 7.5 H14.5 A2.5 2.5 0 0 1 17 10 V12 A2.5 2.5 0 1 1 17 16 V17.5 A2.5 2.5 0 0 1 14.5 20 H6 A2.5 2.5 0 0 1 3.5 17.5 V10 A2.5 2.5 0 0 1 6 7.5 Z",
        "",
        "",
        "");

    public static readonly IconArt Settings = UiIconMap.ToArt(UiIcon.Settings);
    public static readonly IconArt Notice = UiIconMap.ToArt(UiIcon.Warning);
    public static readonly IconArt UpdateCycle = UiIconMap.ToArt(UiIcon.Clock);
    public static readonly IconArt UpdateStatus = UiIconMap.ToArt(UiIcon.Checkmark);
    public static readonly IconArt About = UiIconMap.ToArt(UiIcon.Info);
    public static readonly IconArt ReportProblem = UiIconMap.ToArt(UiIcon.Code);
    public static readonly IconArt PluginFallback = UiIconMap.ToArt(UiIcon.Plug);
}
