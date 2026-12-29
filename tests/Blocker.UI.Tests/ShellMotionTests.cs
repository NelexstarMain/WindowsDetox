using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Blocker.UI.Behaviors;
using Blocker.UI.Controls;
using Blocker.UI.Views;

namespace Blocker.UI.Tests;

public sealed class ShellMotionTests
{
    [Fact]
    public Task The_ink_stretches_on_the_way_and_gathers_itself_at_the_goal() => Filmed(() =>
    {
        InkStretch ink = new(() => { });
        ink.Snap(0, 40);

        ink.Glide(300, 340);
        Pass(100);

        Assert.True(ink.End - ink.Start > 60, $"stretched only to {ink.End - ink.Start}");
        Pass(3000);
        Assert.Equal((300d, 340d), (ink.Start, ink.End));
        Assert.False(ink.IsMoving);
    });

    [Theory]
    [InlineData(0, 400)]
    [InlineData(400, 0)]
    public Task The_ink_never_stretches_beyond_its_longest(int from, int to) => Filmed(() =>
    {
        InkStretch ink = new(() => { }) { Longest = 104 };
        ink.Snap(from, from + 40);

        ink.Glide(to, to + 40);
        for (int i = 0; i < 40; i++)
        {
            Pass(16);
            Assert.InRange(ink.End - ink.Start, 0, 104.001);
        }
    });

    [Fact]
    public Task A_second_goal_halfway_bends_the_ink_instead_of_jumping() => Filmed(() =>
    {
        InkStretch ink = new(() => { }) { Longest = 104 };
        ink.Snap(0, 40);
        ink.Glide(300, 340);
        Pass(100);
        (double start, double end) = (ink.Start, ink.End);

        ink.Glide(0, 40);

        Assert.Equal(start, ink.Start, 1.0);
        Assert.Equal(end, ink.End, 1.0);
        Pass(3000);
        Assert.Equal((0d, 40d), (ink.Start, ink.End));
    });

    [Fact]
    public Task Without_animations_the_ink_lands_at_once() => Filmed(
        () =>
        {
            InkStretch ink = new(() => { });
            ink.Snap(0, 40);

            ink.Glide(300, 340);

            Assert.Equal((300d, 340d), (ink.Start, ink.End));
        },
        motion: false);

    [Fact]
    public Task Wheel_notches_accumulate_into_one_glide_that_stops_at_the_end() => Filmed(() =>
    {
        ScrollViewer viewer = Scroller(out _);
        double end = viewer.ScrollBarMaximum.Y;
        bool ended = false;
        ScrollGlide glide = new(viewer, 0, y => viewer.Offset = new Vector(0, y), () => ended = true);

        glide.Push(48);
        Pass(60);
        double early = viewer.Offset.Y;
        glide.Push(48);
        Pass(1000);

        Assert.InRange(early, 1, 47);
        Assert.Equal(96, viewer.Offset.Y, 0.01);
        Assert.True(ended);

        ScrollGlide far = new(viewer, 96, y => viewer.Offset = new Vector(0, y), () => { });
        far.Push(end * 3);
        for (int i = 0; i < 40; i++)
        {
            Pass(16);
            Assert.InRange(viewer.Offset.Y, 0, end);
        }

        Assert.Equal(end, viewer.Offset.Y, 0.01);

        bool done = false;
        new ScrollGlide(viewer, end, y => viewer.Offset = new Vector(0, y), () => done = true).Push(48);
        Assert.True(done);
    });

    [Fact]
    public Task A_glide_gives_way_when_something_else_scrolls() => Filmed(() =>
    {
        ScrollViewer viewer = Scroller(out _);
        bool ended = false;
        ScrollGlide glide = new(viewer, 0, y => viewer.Offset = new Vector(0, y), () => ended = true);
        glide.Push(96);
        Pass(40);

        viewer.Offset = new Vector(0, 500);
        Pass(1000);

        Assert.Equal(500, viewer.Offset.Y);
        Assert.True(ended);
    });

    [Theory]
    [InlineData(false, 1, 2)]
    [InlineData(true, 2, 1)]
    public void The_title_leads_the_wave_and_the_panes_follow_in_the_direction_of_travel(bool fromAbove, int upper, int lower)
    {
        Rect[] parts = [new(0, 100, 400, 200), new(0, 320, 400, 200), new(0, 0, 200, 40)];

        int[] wave = PageTransition.Wave(parts, [false, false, true], fromAbove);

        Assert.Equal([upper, lower, 0], wave);
    }

    [Fact]
    public void Parts_that_lie_on_a_pane_move_with_it()
    {
        Rect[] parts = [new(0, 0, 300, 600), new(12, 12, 200, 40), new(12, 60, 276, 500), new(316, 0, 300, 600)];

        int[] wave = PageTransition.Wave(parts, [false, false, false, false], fromAbove: false);

        Assert.Equal([0, 0, 0, 1], wave);
    }

    [Fact]
    public void The_whole_arrival_is_short() =>
        Assert.InRange((PageTransition.Step * 7) + PageTransition.Duration, TimeSpan.Zero, TimeSpan.FromMilliseconds(420));

    [Fact]
    public Task An_element_surfaces_and_sinks_before_it_is_gone() => Filmed(() =>
    {
        Border element = Shown();

        Surfacing.SetIsShown(element, false);
        Pass(60);
        Assert.True(element.IsVisible);
        Assert.InRange(element.Opacity, 0.01, 0.99);
        Assert.False(element.IsHitTestVisible);

        Pass(400);
        Assert.False(element.IsVisible);

        Surfacing.SetIsShown(element, true);
        Assert.True(element.IsVisible);
        Assert.Equal(0, element.Opacity);
        Pass(1500);
        Assert.Equal(1, element.Opacity);
        Assert.True(element.IsHitTestVisible);
    });

    [Fact]
    public Task A_change_of_mind_while_sinking_keeps_the_element() => Filmed(() =>
    {
        Border element = Shown();
        Surfacing.SetIsShown(element, false);
        Pass(60);

        Surfacing.SetIsShown(element, true);
        Pass(1500);

        Assert.True(element.IsVisible);
        Assert.Equal(1, element.Opacity);
    });

    [Fact]
    public Task Without_animations_an_element_comes_and_goes_at_once() => Filmed(
        () =>
        {
            Border element = Shown();

            Surfacing.SetIsShown(element, false);
            Assert.False(element.IsVisible);

            Surfacing.SetIsShown(element, true);
            Assert.True(element.IsVisible);
            Assert.Equal(1, element.Opacity);
        },
        motion: false);

    [Fact]
    public Task The_page_under_a_new_banner_glides_down_instead_of_jumping() => Filmed(() =>
    {
        Border banner = new() { Height = 40, IsVisible = false };
        NavigationRail rail = new() { Banner = banner };
        HeadlessUi.Layout(rail);
        ScrollViewer page = rail.GetVisualDescendants().OfType<ScrollViewer>().First(v => v.RenderTransform is TranslateTransform);

        banner.IsVisible = true;
        rail.UpdateLayout();

        TranslateTransform shift = (TranslateTransform)page.RenderTransform!;
        Assert.Equal(-40, shift.Y, 0.5);
        Pass(1500);
        Assert.Equal(0, shift.Y);
    });

    private static Border Shown()
    {
        Border element = new() { Width = 100, Height = 40 };
        HeadlessUi.Layout(new Panel { Children = { element } });
        return element;
    }

    private static ScrollViewer Scroller(out Border content)
    {
        content = new Border { Height = 3000 };
        ScrollViewer viewer = new() { Content = content };
        HeadlessUi.Layout(viewer, 400, 400);
        return viewer;
    }

    private static void Pass(int milliseconds)
    {
        for (int passed = 0; passed < milliseconds; passed += 10)
        {
            MotionFrames.Advance(TimeSpan.FromMilliseconds(Math.Min(10, milliseconds - passed)));
            Dispatcher.UIThread.RunJobs();
        }
    }

    private static Task Filmed(Action test, bool motion = true) => HeadlessUi.RunAsync(() =>
    {
        Motion.Override = motion;
        try
        {
            using IDisposable held = MotionFrames.Hold();
            test();

            // The frame clock is shared by all tests: nothing may still be moving when this window goes away.
            Pass(5000);
        }
        finally
        {
            Motion.Override = null;
        }
    });
}
