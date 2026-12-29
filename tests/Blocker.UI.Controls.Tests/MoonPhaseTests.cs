using Avalonia;
using Avalonia.Media;
using Blocker.UI.Controls.Notices;

namespace Blocker.UI.Controls.Tests;

public sealed class MoonPhaseTests
{
    private const double Radius = 14;

    [Theory]
    [InlineData(0)]
    [InlineData(0.1)]
    [InlineData(0.25)]
    [InlineData(0.5)]
    [InlineData(0.8)]
    [InlineData(0.99)]
    [InlineData(1)]
    public async Task The_lit_part_covers_exactly_its_share_of_the_disc(double share)
    {
        double lit = await HeadlessUi.RunAsync(() =>
        {
            Geometry shape = MoonPhase.LitPart(share, Radius);
            Point[] disc = [.. Samples().Where(point => ((Vector)point).Length < Radius)];
            return disc.Count(shape.FillContains) / (double)disc.Length;
        });

        Assert.InRange(lit, share - 0.015, share + 0.015);
    }

    [Theory]
    [InlineData(0.2, false)]
    [InlineData(0.8, true)]
    public async Task It_wanes_towards_its_left_limb(double share, bool centerLit)
    {
        (bool left, bool center, bool right) = await HeadlessUi.RunAsync(() =>
        {
            Geometry shape = MoonPhase.LitPart(share, Radius);
            return (shape.FillContains(new Point(-13, 0)), shape.FillContains(default), shape.FillContains(new Point(13, 0)));
        });

        Assert.Equal((true, centerLit, false), (left, center, right));
    }

    private static IEnumerable<Point> Samples()
    {
        for (double x = 0.1 - Radius; x <= Radius; x += 0.35)
        {
            for (double y = 0.1 - Radius; y <= Radius; y += 0.35)
            {
                yield return new Point(x, y);
            }
        }
    }
}
