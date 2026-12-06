using System.Windows;
using Blocker.UI.Views;

namespace Blocker.UI.Tests;

public sealed class PageTransitionMathTests
{
    [Theory]
    [InlineData(800, 600, 1.0, 1.0, 800, 600)]
    [InlineData(800.2, 600.5, 1.5, 1.5, 1201, 901)]
    [InlineData(0, 0, 2.0, 2.0, 1, 1)]
    public void The_snapshot_covers_every_pixel_of_the_page(double width, double height, double scaleX, double scaleY, int pixelWidth, int pixelHeight)
    {
        Assert.Equal((pixelWidth, pixelHeight), PageGhost.PixelSize(width, height, scaleX, scaleY));
    }

    [Fact]
    public void The_indicator_ignores_layout_rounding()
    {
        Assert.False(NavigationIndicator.NeedsMove(new Point(6, 100), new Point(6.3, 100.4)));
    }

    [Fact]
    public void The_indicator_travels_to_another_item()
    {
        Assert.True(NavigationIndicator.NeedsMove(new Point(6, 100), new Point(6, 144)));
    }
}
