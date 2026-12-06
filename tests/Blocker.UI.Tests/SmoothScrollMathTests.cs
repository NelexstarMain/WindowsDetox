using Blocker.UI.Behaviors;

namespace Blocker.UI.Tests;

public sealed class SmoothScrollMathTests
{
    private static readonly TimeSpan Duration = TimeSpan.FromMilliseconds(180);

    [Fact]
    public void A_notch_down_moves_the_offset_down_by_the_system_line_count()
    {
        Assert.Equal(48, SmoothScrollMath.Distance(-120, 3));
    }

    [Fact]
    public void A_notch_up_moves_the_offset_up()
    {
        Assert.Equal(-48, SmoothScrollMath.Distance(120, 3));
    }

    [Fact]
    public void Quick_notches_accumulate_into_one_target()
    {
        double target = SmoothScrollMath.Retarget(0, 48, 500);
        target = SmoothScrollMath.Retarget(target, 48, 500);

        Assert.Equal(96, target);
    }

    [Theory]
    [InlineData(480, 48, 500, 500)]
    [InlineData(10, -48, 500, 0)]
    [InlineData(0, 48, 0, 0)]
    public void The_target_stays_inside_the_scrollable_range(double target, double distance, double extent, double expected)
    {
        Assert.Equal(expected, SmoothScrollMath.Retarget(target, distance, extent));
    }

    [Fact]
    public void A_glide_starts_at_its_origin_and_lands_on_its_target()
    {
        Assert.Equal(100, SmoothScrollMath.Offset(100, 148, TimeSpan.Zero, Duration));
        Assert.Equal(148, SmoothScrollMath.Offset(100, 148, Duration, Duration));
        Assert.Equal(148, SmoothScrollMath.Offset(100, 148, Duration * 2, Duration));
    }

    [Fact]
    public void A_glide_covers_more_than_half_the_way_by_half_the_time()
    {
        double halfway = SmoothScrollMath.Offset(0, 100, Duration / 2, Duration);

        Assert.InRange(halfway, 50.1, 99.9);
    }

    [Fact]
    public void A_glide_without_duration_lands_at_once()
    {
        Assert.Equal(148, SmoothScrollMath.Offset(100, 148, TimeSpan.Zero, TimeSpan.Zero));
    }

    [Fact]
    public void A_glide_is_finished_once_its_duration_has_passed()
    {
        Assert.False(SmoothScrollMath.IsFinished(Duration - TimeSpan.FromMilliseconds(1), Duration));
        Assert.True(SmoothScrollMath.IsFinished(Duration, Duration));
    }
}
