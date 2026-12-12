namespace Blocker.UI.Controls.Tests;

public sealed class ExpressiveMotionTests
{
    [Fact]
    public void Spring_starts_at_zero_and_settles_at_one()
    {
        Assert.Equal(0, Motion.Spring(0), 12);
        Assert.Equal(1, Motion.Spring(1), 12);
    }

    [Fact]
    public void Spring_overshoots_once_by_at_most_four_percent()
    {
        double peak = 0;
        int direction = 1;
        int reversals = 0;
        double previous = 0;
        for (int step = 1; step <= 1000; step++)
        {
            double value = Motion.Spring(step / 1000.0);
            peak = Math.Max(peak, value);
            int now = Math.Sign(value - previous);
            if (now != 0 && now != direction)
            {
                reversals++;
                direction = now;
            }

            previous = value;
        }

        Assert.InRange(peak, 1.0001, 1.04);
        Assert.Equal(1, reversals);
    }

    [Fact]
    public void Spring_peak_constant_matches_the_curve()
    {
        double peak = Enumerable.Range(0, 1001).Max(step => Motion.Spring(step / 1000.0));

        Assert.Equal(Motion.SpringPeak, peak, 3);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 30)]
    [InlineData(7, 210)]
    [InlineData(8, 210)]
    [InlineData(50, 210)]
    public void Entrance_delay_steps_by_thirty_milliseconds_and_stops_after_eight_children(int index, int expectedMilliseconds)
    {
        Assert.Equal(TimeSpan.FromMilliseconds(expectedMilliseconds), Motion.EntranceDelay(index));
    }

    [Fact]
    public void Entrance_lasts_280_milliseconds()
    {
        Assert.Equal(TimeSpan.FromMilliseconds(280), Motion.Entrance);
    }

    [Theory]
    [InlineData(ExpressiveShape.Cookie9, ExpressiveShape.Flower)]
    [InlineData(ExpressiveShape.Pill, ExpressiveShape.Squircle)]
    [InlineData(ExpressiveShape.SoftBurst, ExpressiveShape.Cookie12)]
    [InlineData(ExpressiveShape.Cookie4, ExpressiveShape.Cookie6)]
    public void Shapes_morph_to_their_partner_and_back(ExpressiveShape shape, ExpressiveShape partner)
    {
        Assert.Equal(partner, ShapeMath.Partner(shape));
        Assert.Equal(shape, ShapeMath.Partner(partner));
    }

    [Theory]
    [InlineData(ExpressiveShape.Cookie9, ExpressiveShape.Flower, 40, 40)]
    [InlineData(ExpressiveShape.SoftBurst, ExpressiveShape.Cookie12, 48, 48)]
    public void Morph_starts_at_the_resting_shape_and_ends_at_its_partner(ExpressiveShape from, ExpressiveShape to, double width, double height)
    {
        AssertSame(Rest(from, width, height), ShapeMath.Morph(from, to, 0, width, height));
        AssertSame(Rest(to, width, height), ShapeMath.Morph(from, to, 1, width, height));
    }

    [Fact]
    public void Morph_stays_inside_the_box_halfway()
    {
        foreach (System.Windows.Point point in ShapeMath.Morph(ExpressiveShape.Pill, ExpressiveShape.Squircle, 0.5, 80, 32))
        {
            Assert.InRange(point.X, -0.001, 80.001);
            Assert.InRange(point.Y, -0.001, 32.001);
        }
    }

    [Theory]
    [InlineData("00:04:59", "00:04:58", new[] { 7 })]
    [InlineData("00:04:09", "00:04:08", new[] { 7 })]
    [InlineData("01:00:00", "00:59:59", new[] { 1, 3, 4, 6, 7 })]
    [InlineData("12m", "13m", new[] { 1 })]
    [InlineData("9", "10", new int[0])]
    [InlineData("same", "same", new int[0])]
    [InlineData("abc", "abd", new int[0])]
    public void Only_changed_digits_roll(string previous, string current, int[] expected)
    {
        Assert.Equal(expected, RollingText.ChangedDigits(previous, current));
    }

    [Theory]
    [InlineData(80, 32)]
    [InlineData(32, 80)]
    public void Pill_morph_starts_on_the_capsule_and_ends_on_the_squircle(double width, double height)
    {
        IReadOnlyList<System.Windows.Point> start = ShapeMath.Morph(ExpressiveShape.Pill, ExpressiveShape.Squircle, 0, width, height);
        IReadOnlyList<System.Windows.Point> end = ShapeMath.Morph(ExpressiveShape.Pill, ExpressiveShape.Squircle, 1, width, height);

        Assert.Equal(width, start[0].X, 6);
        Assert.Equal(height / 2, start[0].Y, 6);
        Assert.Equal(height, start[ShapeMath.Samples / 4].Y, 6);
        AssertSame(ShapeMath.Outline(ExpressiveShape.Squircle, width, height), end);
    }

    private static IReadOnlyList<System.Windows.Point> Rest(ExpressiveShape shape, double width, double height) =>
        ShapeMath.Outline(shape, width, height);

    private static void AssertSame(IReadOnlyList<System.Windows.Point> expected, IReadOnlyList<System.Windows.Point> actual)
    {
        Assert.Equal(expected.Count, actual.Count);
        for (int i = 0; i < expected.Count; i++)
        {
            Assert.Equal(expected[i].X, actual[i].X, 6);
            Assert.Equal(expected[i].Y, actual[i].Y, 6);
        }
    }
}
