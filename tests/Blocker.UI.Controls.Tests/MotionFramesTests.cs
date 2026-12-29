using Avalonia.Media;

namespace Blocker.UI.Controls.Tests;

public sealed class MotionFramesTests
{
    private static readonly TimeSpan Frame = TimeSpan.FromMilliseconds(10);

    [Fact]
    public Task A_tween_lands_exactly_when_its_duration_has_passed() => Held(() =>
    {
        TranslateTransform shift = new();
        Task done = Motion.Animate(shift, TranslateTransform.XProperty, 0, 100, Motion.Normal, hold: true);

        Advance(170);
        Assert.InRange(shift.X, 90, Math.BitDecrement(100));
        Assert.False(done.IsCompleted);

        Advance(10);
        Assert.Equal(100, shift.X);
        Assert.True(done.IsCompleted);
    });

    [Fact]
    public Task Two_animations_show_the_same_moment_in_every_frame() => Held(() =>
    {
        TranslateTransform first = new();
        TranslateTransform second = new();
        _ = Motion.Animate(first, TranslateTransform.XProperty, 0, 100, Motion.Emphasis, hold: true);
        _ = Motion.Animate(second, TranslateTransform.XProperty, 0, 100, Motion.Emphasis, hold: true);

        for (int i = 0; i < 24; i++)
        {
            MotionFrames.Advance(Frame);
            Assert.Equal(first.X, second.X);
        }
    });

    [Fact]
    public Task A_spring_that_changes_its_goal_keeps_its_speed() => Held(() =>
    {
        TranslateTransform shift = new();
        _ = Motion.Follow(shift, TranslateTransform.XProperty, 100, MotionSpring.Fluid);
        Advance(80);
        double before = shift.X;
        MotionFrames.Advance(Frame);
        double step = shift.X - before;

        _ = Motion.Follow(shift, TranslateTransform.XProperty, -100, MotionSpring.Fluid);
        double turned = shift.X;
        MotionFrames.Advance(TimeSpan.FromMilliseconds(1));

        Assert.InRange((shift.X - turned) * 10, step * 0.6, step * 1.1);
    });

    [Fact]
    public Task A_spring_takes_over_the_speed_of_a_tween() => Held(() =>
    {
        TranslateTransform shift = new();
        _ = Motion.Animate(shift, TranslateTransform.XProperty, 0, 100, Motion.Emphasis, hold: true);
        Advance(50);
        double before = shift.X;

        _ = Motion.Follow(shift, TranslateTransform.XProperty, before, MotionSpring.Water);
        MotionFrames.Advance(Frame);

        Assert.True(shift.X > before);
    });

    [Fact]
    public Task Every_spring_rests_on_its_goal() => Held(() =>
    {
        foreach (MotionSpring spring in new[] { MotionSpring.Snappy, MotionSpring.Fluid, MotionSpring.Water })
        {
            TranslateTransform shift = new();
            Task done = Motion.Follow(shift, TranslateTransform.XProperty, 40, spring);
            Advance(1500);
            Assert.Equal(40, shift.X);
            Assert.True(done.IsCompleted);
        }
    });

    [Fact]
    public Task Without_animations_everything_is_at_its_goal_at_once() => HeadlessUi.RunAsync(() =>
    {
        Motion.Override = false;
        try
        {
            TranslateTransform shift = new();
            Assert.True(Motion.Follow(shift, TranslateTransform.XProperty, 40, MotionSpring.Water).IsCompleted);
            Assert.True(Motion.Animate(shift, TranslateTransform.YProperty, 0, 12, Motion.Normal, hold: true).IsCompleted);
            Assert.Equal((40d, 12d), (shift.X, shift.Y));
        }
        finally
        {
            Motion.Override = null;
        }
    });

    [Fact]
    public Task A_hold_inside_a_hold_leaves_time_with_the_outer_one() => Held(() =>
    {
        TranslateTransform shift = new();
        _ = Motion.Follow(shift, TranslateTransform.XProperty, 40, MotionSpring.Water);
        MotionFrames.Hold().Dispose();
        TimeSpan before = MotionFrames.Now;

        MotionFrames.Advance(Frame);
        Assert.Equal(before + Frame, MotionFrames.Now);
    });

    private static void Advance(int milliseconds)
    {
        for (int passed = 0; passed < milliseconds; passed += 10)
        {
            MotionFrames.Advance(Frame);
        }
    }

    private static Task Held(Action test) => HeadlessUi.RunAsync(() =>
    {
        Motion.Override = true;
        using IDisposable held = MotionFrames.Hold();
        try
        {
            test();
        }
        finally
        {
            Motion.Override = null;
        }
    });
}
