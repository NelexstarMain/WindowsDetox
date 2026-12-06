using System.Windows;
using Blocker.UI.Views;

namespace Blocker.UI.Tests;

public sealed class NavigationIndicatorTests
{
    [Fact]
    public void The_indicator_slides_to_another_item_after_a_navigation()
    {
        Assert.True(NavigationIndicator.Slides(new Point(4, 62), new Point(4, 339), animate: true, itemChanged: true, motionEnabled: true));
    }

    [Fact]
    public void The_indicator_snaps_when_the_rail_is_resized()
    {
        Assert.False(NavigationIndicator.Slides(new Point(4, 62), new Point(4, 70), animate: false, itemChanged: false, motionEnabled: true));
    }

    [Fact]
    public void The_indicator_snaps_when_animations_are_off()
    {
        Assert.False(NavigationIndicator.Slides(new Point(4, 62), new Point(4, 339), animate: true, itemChanged: true, motionEnabled: false));
    }

    [Fact]
    public void The_indicator_ignores_layout_rounding()
    {
        Assert.False(NavigationIndicator.Slides(new Point(4, 62), new Point(4.3, 62.4), animate: true, itemChanged: true, motionEnabled: true));
    }
}
