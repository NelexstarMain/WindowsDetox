using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using Blocker.UI.Sdk;

namespace Blocker.UI.Views;

/// <summary>
/// A navigation icon drawn from plugin-supplied SVG path data, filled with the inherited foreground so item states apply. Smaller and
/// slightly translucent so a filled plugin shape does not outweigh the thin built-in line icons beside it.
/// </summary>
internal sealed class PluginPathIcon : Control
{
    private const double IconSize = 16;
    private const double IconOpacity = 0.85;
    private readonly Geometry _geometry;

    static PluginPathIcon() => AffectsRender<PluginPathIcon>(TextElement.ForegroundProperty);

    private PluginPathIcon(Geometry geometry)
    {
        _geometry = geometry;
        Opacity = IconOpacity;
    }

    /// <summary>Creates the icon, or <see langword="null"/> when <paramref name="pathData"/> is missing or not a valid path.</summary>
    /// <param name="pathData">SVG path data.</param>
    /// <returns>The icon element, or <see langword="null"/>.</returns>
    public static PluginPathIcon? TryCreate(string? pathData)
    {
        if (pathData is null || !UiTreeValidator.IsValidPathData(pathData))
        {
            return null;
        }

        try
        {
            return new PluginPathIcon(Geometry.Parse(pathData));
        }
        catch (Exception ex) when (ex is FormatException or InvalidOperationException or ArgumentException)
        {
            return null;
        }
    }

    /// <inheritdoc />
    public override void Render(DrawingContext context)
    {
        Rect bounds = _geometry.Bounds;
        if (bounds.Width <= 0 || bounds.Height <= 0)
        {
            return;
        }

        double scale = Math.Min(IconSize / bounds.Width, IconSize / bounds.Height);
        Matrix fit = Matrix.CreateTranslation(-bounds.X, -bounds.Y)
            * Matrix.CreateScale(scale, scale)
            * Matrix.CreateTranslation((IconSize - (bounds.Width * scale)) / 2, (IconSize - (bounds.Height * scale)) / 2);
        using (context.PushTransform(fit))
        {
            context.DrawGeometry(TextElement.GetForeground(this), null, _geometry);
        }
    }

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize) => new(IconSize, IconSize);
}
