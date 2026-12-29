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
}
