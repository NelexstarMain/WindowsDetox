using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Path = Avalonia.Controls.Shapes.Path;
using Avalonia.Media;

namespace Blocker.UI.Controls.Tests;

public sealed class WidgetIconCentringTests
{
    private const string ForestIcon = "M40.7 23.73 A11 11 0 0 1 59.3 23.73 L75.34 49.13 A11 11 0 0 1 66.04 66 L33.96 66 A11 11 0 0 1 24.66 49.13 Z M50 76 H50 A5 5 0 0 1 55 81 V86 A5 5 0 0 1 50 91 H50 A5 5 0 0 1 45 86 V81 A5 5 0 0 1 50 76 Z";
    private const string GoalsIcon = "M22 16 A4.5 4.5 0 0 1 31 16 V18 H76 Q86 18 81 27 L74 38 L81 49 Q86 58 76 58 H31 V85.5 A4.5 4.5 0 0 1 22 85.5 Z";

    [Theory]
    [InlineData(ForestIcon)]
    [InlineData(GoalsIcon)]
    public async Task Icon_glyph_is_centred_in_its_badge(string iconData)
    {
        var (glyph, badge) = await HeadlessUi.RunAsync(() =>
        {
            var path = new Path { Stretch = Stretch.Uniform, Data = Geometry.Parse(iconData) };
            var badge = new ShapeBadge { Width = 32, Height = 32, Content = new Grid { Width = 18, Height = 18, Children = { path } } };
            HeadlessUi.Layout(badge);
            var rendered = (path.RenderedGeometry ?? throw new InvalidOperationException("Path was not laid out.")).Bounds;
            var origin = path.TranslatePoint(rendered.TopLeft, badge)!.Value;
            return (new Rect(origin, rendered.Size), badge.Bounds);
        });

        Assert.Equal(badge.Width / 2, glyph.Center.X, 0.5);
        Assert.Equal(badge.Height / 2, glyph.Center.Y, 0.5);
    }
}
