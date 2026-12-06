namespace Blocker.UI.Controls.Tests;

public sealed class MotionTests
{
    [Fact]
    public void Easing_curves_start_at_zero_and_end_at_one()
    {
        Assert.Equal(0, Motion.EaseOut(0));
        Assert.Equal(1, Motion.EaseOut(1));
        Assert.Equal(0, Motion.EaseIn(0));
        Assert.Equal(1, Motion.EaseIn(1));
    }

    [Fact]
    public void Ease_out_leads_and_ease_in_lags()
    {
        Assert.True(Motion.EaseOut(0.5) > 0.5);
        Assert.True(Motion.EaseIn(0.5) < 0.5);
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(2, 1)]
    public void Easing_clamps_progress_so_it_never_overshoots(double t, double expected)
    {
        Assert.Equal(expected, Motion.EaseOut(t));
        Assert.Equal(expected, Motion.EaseIn(t));
    }

    [Fact]
    public void Easing_never_decreases()
    {
        double outPrevious = 0;
        double inPrevious = 0;
        for (double t = 0; t <= 1; t += 0.05)
        {
            Assert.InRange(Motion.EaseOut(t), outPrevious, 1);
            Assert.InRange(Motion.EaseIn(t), inPrevious, 1);
            (outPrevious, inPrevious) = (Motion.EaseOut(t), Motion.EaseIn(t));
        }
    }

    [Fact]
    public void Durations_are_ordered_and_restrained()
    {
        Assert.True(Motion.Fast < Motion.Exit);
        Assert.True(Motion.Exit < Motion.Normal);
        Assert.True(Motion.Normal < Motion.Emphasis);
        Assert.True(Motion.Emphasis <= TimeSpan.FromMilliseconds(250));
        Assert.True(Motion.LiftScale <= 1.03);
        Assert.InRange(Motion.PanelOffset, 16, 24);
        Assert.InRange(Motion.FlyoutOffset, 4, 12);
        Assert.InRange(Motion.ScrimOpacity, 0, 0.5);
    }

    [Fact]
    public void Ease_in_out_is_symmetric_and_stays_within_its_ends()
    {
        Assert.Equal(0, Motion.EaseInOut(0));
        Assert.Equal(1, Motion.EaseInOut(1));
        Assert.Equal(0.5, Motion.EaseInOut(0.5), 9);
        for (double t = 0; t <= 0.5; t += 0.05)
        {
            Assert.Equal(1 - Motion.EaseInOut(1 - t), Motion.EaseInOut(t), 9);
        }
    }

    [Fact]
    public void Press_and_dialog_scales_are_only_a_nudge()
    {
        Assert.InRange(Motion.PressScale, 0.95, 0.99);
        Assert.InRange(Motion.DialogScale, 0.94, 0.99);
        Assert.InRange(Motion.ContentOffset, 8, 16);
        Assert.InRange(Motion.BusyOpacity, 0.3, 0.6);
        Assert.InRange(Motion.Turn, Motion.Emphasis, TimeSpan.FromMilliseconds(400));
    }
}

public sealed class MotionTimingTests
{
    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 28)]
    [InlineData(3, 84)]
    [InlineData(7, 196)]
    [InlineData(8, 196)]
    [InlineData(40, 196)]
    public void Stagger_delay_grows_per_child_and_is_capped(int index, int expectedMilliseconds)
    {
        Assert.Equal(TimeSpan.FromMilliseconds(expectedMilliseconds), Motion.StaggerDelay(index));
    }

    [Fact]
    public void Stagger_never_exceeds_the_cap()
    {
        for (int i = 0; i < 100; i++)
        {
            Assert.True(Motion.StaggerDelay(i) <= Motion.StaggerCap);
        }
    }

    [Theory]
    [InlineData(0, 250)]
    [InlineData(100, 150)]
    [InlineData(250, 0)]
    [InlineData(900, 0)]
    public void Skeleton_stays_until_it_has_been_shown_for_the_minimum_time(int shownMilliseconds, int expectedMilliseconds)
    {
        Assert.Equal(TimeSpan.FromMilliseconds(expectedMilliseconds), Motion.SkeletonHold(TimeSpan.FromMilliseconds(shownMilliseconds)));
    }

    [Fact]
    public void Page_entrance_never_starts_fully_transparent()
    {
        Assert.True(Motion.PageFloor >= 0.3);
    }
}
