using Blocker.UI.Views;

namespace Blocker.UI.Tests;

public sealed class GlassDialTests
{
    [Theory]
    [InlineData(0, -90)]
    [InlineData(0.25, 0)]
    [InlineData(0.5, 90)]
    [InlineData(1, 270)]
    [InlineData(1.4, 270)]
    [InlineData(-1, -90)]
    public Task The_arc_starts_at_twelve_and_runs_clockwise(double share, double degrees) =>
        HeadlessUi.RunAsync(() => Assert.Equal(degrees, GlassDial.AngleOf(share) * 180 / Math.PI, 6));
}
