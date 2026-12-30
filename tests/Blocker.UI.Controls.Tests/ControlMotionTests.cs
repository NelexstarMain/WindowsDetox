using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Blocker.UI.Controls.Services;

namespace Blocker.UI.Controls.Tests;

public sealed class ControlMotionTests
{
    [Fact]
    public Task A_switch_knob_stretches_on_its_way_and_lands_round() => Held(() =>
    {
        SwitchKnob knob = Shown(new SwitchKnob());

        knob.IsOn = true;
        Advance(80);
        Assert.True(knob.End - knob.Start > 19);
        Assert.InRange(knob.Start, 3.6, 20.4);

        Advance(1500);
        Assert.Equal(SwitchKnob.Resting(on: true, pressed: false), (knob.Start, knob.End));
    });

    [Fact]
    public Task A_switch_knob_turned_back_halfway_bends_without_a_jump() => Held(() =>
    {
        SwitchKnob knob = Shown(new SwitchKnob());
        knob.IsOn = true;
        Advance(80);
        (double start, double end) = (knob.Start, knob.End);

        knob.IsOn = false;
        Assert.Equal((start, end), (knob.Start, knob.End));

        Advance(1500);
        Assert.Equal(SwitchKnob.Resting(on: false, pressed: false), (knob.Start, knob.End));
    });

    [Fact]
    public Task A_switch_knob_lands_at_once_without_animations() => Held(() =>
    {
        Motion.Override = false;
        SwitchKnob knob = Shown(new SwitchKnob());

        knob.IsOn = true;

        Assert.Equal(SwitchKnob.Resting(on: true, pressed: false), (knob.Start, knob.End));
    });

    [Fact]
    public Task A_glint_crosses_a_pane_once_and_goes_dark() => Held(() =>
    {
        Glint glint = Shown(new Glint { Width = 120, Height = 40, Surface = Brushes.Black });

        glint.IsActive = true;
        Advance(200);
        Assert.InRange(glint.Sweep, 0.05, 0.95);

        Advance(400);
        Assert.Equal(0, glint.Sweep);
    });

    [Fact]
    public Task A_wide_pane_without_a_surface_does_not_glint() => Held(() =>
    {
        Glint glint = Shown(new Glint { Width = 120, Height = 40, Surface = Brushes.Transparent });

        glint.IsActive = true;
        Advance(100);

        Assert.Equal(0, glint.Sweep);
    });

    [Fact]
    public Task A_ticked_box_swells_and_returns() => Held(() =>
    {
        Border box = Shown(new Border { Width = 20, Height = 20 });

        CheckPop.SetIsChecked(box, true);
        Advance(180);
        ScaleTransform scale = Assert.IsType<ScaleTransform>(box.RenderTransform);
        Assert.True(scale.ScaleX > 1.05);

        Advance(400);
        Assert.Equal((1d, 1d), (scale.ScaleX, scale.ScaleY));
    });

    [Fact]
    public Task The_light_on_a_skeleton_moves_only_while_it_shows() => Held(() =>
    {
        SkeletonPlaceholder skeleton = Shown(new SkeletonPlaceholder { Width = 300, Height = 200 });
        Advance(500);
        Assert.InRange(skeleton.Elapsed, 0.45, 0.55);

        ((Window)TopLevel.GetTopLevel(skeleton)!).Content = null;
        double stopped = skeleton.Elapsed;
        Advance(500);

        Assert.Equal(stopped, skeleton.Elapsed);
    });

    [Fact]
    public void The_light_on_a_skeleton_leaves_every_row_while_it_rests()
    {
        Avalonia.Size size = new(300, 200);
        for (double top = 0; top < size.Height; top += 7)
        {
            double start = SkeletonPlaceholder.Ripple(TimeSpan.Zero, size, top);
            double rest = SkeletonPlaceholder.Ripple(SkeletonPlaceholder.SweepPeriod * 0.8, size, top);

            Assert.True(start + 75 <= 0);
            Assert.True(rest - 150 >= size.Width);
        }
    }

    [Fact]
    public Task A_dialog_closed_while_surfacing_leaves_with_its_answer() => Held(async () =>
    {
        DialogHost host = Shown(new DialogHost());
        Task<DialogResult> shown = host.ShowAsync("Body", "Title", closeText: "Close");
        Advance(60);

        host.Close(DialogResult.Close);
        Advance(600);

        Assert.Equal(DialogResult.Close, await shown.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
        Assert.Empty(host.Children);
    });

    [Fact]
    public Task A_dialog_asked_for_while_another_leaves_keeps_the_dimming() => Held(() =>
    {
        DialogHost host = Shown(new DialogHost());
        _ = host.ShowAsync("First", "First", closeText: "Close");
        Advance(600);
        host.Close();
        Advance(80);

        _ = host.ShowAsync("Second", "Second", closeText: "Close");
        Control scrim = host.Children[0];
        double lowest = 1;
        for (int i = 0; i < 40; i++)
        {
            double before = scrim.Opacity;
            Advance(10);
            lowest = Math.Min(lowest, Math.Min(before, scrim.Opacity));
        }

        Assert.True(host.IsOpen);
        Assert.Same(scrim, host.Children[0]);
        Assert.True(lowest > 0.2);
        Assert.Equal(1, scrim.Opacity);
    });

    [Fact]
    public Task A_dialog_without_animations_opens_and_closes_at_once() => Held(() =>
    {
        Motion.Override = false;
        DialogHost host = Shown(new DialogHost());

        Task<DialogResult> shown = host.ShowAsync("Body", "Title", primaryText: "Ok");
        Assert.All(host.Children, child => Assert.Equal(1, child.Opacity));
        host.Close(DialogResult.Primary);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(DialogResult.Primary, shown.Result);
        Assert.Empty(host.Children);
    });

    private static T Shown<T>(T control)
        where T : Control
    {
        HeadlessUi.Layout(control);
        return control;
    }

    private static void Advance(int milliseconds)
    {
        for (int passed = 0; passed < milliseconds; passed += 10)
        {
            MotionFrames.Advance(TimeSpan.FromMilliseconds(10));
            Dispatcher.UIThread.RunJobs();
        }
    }

    private static Task Held(Action test) => Held(() =>
    {
        test();
        return Task.CompletedTask;
    });

    private static Task Held(Func<Task> test) => HeadlessUi.RunAsync(async () =>
    {
        Motion.Override = true;
        using IDisposable held = MotionFrames.Hold();
        try
        {
            await test();
        }
        finally
        {
            Motion.Override = null;
        }
    });
}
