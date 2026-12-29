using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.VisualTree;
using Blocker.UI.Controls.Rendering;
using Blocker.UI.Sdk;

namespace Blocker.UI.Controls.Tests;

public sealed class DataMotionTests
{
    [Fact]
    public void Bars_start_one_after_another_and_all_land()
    {
        Assert.True(ChartReveal.Stagger(0.3, 0, 7) > ChartReveal.Stagger(0.3, 3, 7));
        Assert.Equal(0, ChartReveal.Stagger(0, 0, 7));
        Assert.All(Enumerable.Range(0, 7), i => Assert.Equal(1, ChartReveal.Stagger(1, i, 7), 6));
    }

    [Theory]
    [InlineData("1:12", "1:11", -1)]
    [InlineData("10", "9", -1)]
    [InlineData("9", "10", 1)]
    [InlineData("41", "42", 1)]
    public void Digits_travel_down_when_the_number_shrinks(string previous, string current, int expected)
    {
        Assert.Equal(expected, RollingText.Direction(previous, current));
    }

    [Fact]
    public void A_heatmap_fills_one_diagonal_at_a_time()
    {
        Assert.Equal(HeatmapGrid.WaveDelay(0, 2, 7, 12), HeatmapGrid.WaveDelay(2, 0, 7, 12));
        Assert.True(HeatmapGrid.WaveDelay(0, 1, 7, 12) > HeatmapGrid.WaveDelay(0, 0, 7, 12));
        Assert.True(HeatmapGrid.WaveDelay(6, 11, 7, 12) <= TimeSpan.FromMilliseconds(400));
    }

    [Theory]
    [InlineData("cal-prev", -1)]
    [InlineData("cal-next", 1)]
    public void Another_week_comes_from_the_side_it_lies_on(string action, int expected)
    {
        CalendarTurn before = new(1, "a", null);

        Assert.Equal(expected, new CalendarTurn(1, "b", null).Direction(before, action));
        Assert.Equal(0, new CalendarTurn(1, "a", null).Direction(before, action));
        Assert.Equal(1, new CalendarTurn(2, "c", null).Direction(before, action));
        Assert.Equal(-1, new CalendarTurn(0, "d", null).Direction(before, action));
    }

    [Fact]
    public Task Changed_values_glide_from_where_the_bar_was() => Held(() =>
    {
        UiNodeView view = new() { Node = Bars(1) };
        HeadlessUi.Layout(view);
        Advance(1000);
        double before = Chart(view).LevelAt(0);

        view.Node = Bars(4);
        HeadlessUi.Layout(view);
        BarChartElement chart = Chart(view);
        Assert.Equal(before, chart.LevelAt(0), 6);
        Assert.Equal(1, chart.Reveal);

        Advance(1000);
        Assert.Equal(1, chart.LevelAt(0), 6);
    });

    [Fact]
    public Task A_block_that_moved_glides_from_its_old_hour() => Held(() =>
    {
        UiNodeView view = new() { Node = Week(540) };
        HeadlessUi.Layout(view, 800, 2000);

        view.Node = Week(720);
        HeadlessUi.Layout(view, 800, 2000);
        TranslateTransform shift = Assert.Single(view.GetVisualDescendants().OfType<Control>().Select(c => c.RenderTransform).OfType<TranslateTransform>(), t => t.Y != 0);
        double start = shift.Y;

        Advance(1000);
        Assert.True(start < 0);
        Assert.Equal(0, shift.Y);
    });

    private static UiNode Week(int start) =>
        new UiTimeGrid("grid", [new UiTimeGridDay("mon", "Mon", 1, false)], [new UiTimeGridEvent("a", 0, start, start + 60, "Deep work", null, UiTone.Neutral, false, false)]);

    [Fact]
    public Task A_ring_carries_on_from_the_share_it_showed_and_ripples_when_full() => Held(() =>
    {
        UiNodeView view = new() { Node = Card(2), IsFlat = true, HostTitle = "Tasks" };
        HeadlessUi.Layout(view);
        Advance(1500);

        view.Node = Card(4);
        HeadlessUi.Layout(view);
        ProgressRing ring = view.GetVisualDescendants().OfType<ProgressRing>().Single();
        Assert.Equal(0.5, ring.Share, 2);

        Advance(400);
        Assert.InRange(ring.Pulse, 0.01, 0.99);

        Advance(1500);
        Assert.Equal(1, ring.Share);
    });

    [Fact]
    public Task A_shorter_number_keeps_one_cell_per_character() => Held(() =>
    {
        RollingText text = new() { Text = "10" };
        HeadlessUi.Layout(text);

        text.Text = "9";
        Advance(1000);
        HeadlessUi.Layout(text);

        Assert.Equal("9", Assert.Single(text.GetVisualDescendants().OfType<TextBlock>()).Text);
    });

    [Fact]
    public Task Without_animations_charts_rings_and_digits_are_already_there() => HeadlessUi.RunAsync(() =>
    {
        Motion.Override = false;
        try
        {
            UiNodeView view = new() { Node = Bars(1) };
            HeadlessUi.Layout(view);
            view.Node = Bars(4);
            ProgressRing ring = new();
            ring.TurnTo(0, 1);

            Assert.Equal((1d, 1d), (Chart(view).Reveal, Chart(view).LevelAt(0)));
            Assert.Equal((1d, 0d), (ring.Share, ring.Pulse));
        }
        finally
        {
            Motion.Override = null;
        }
    });

    private static UiNode Bars(double value) =>
        new UiStack([new UiBarChart([new UiDataPoint("Mon", value), new UiDataPoint("Tue", 4)], null, null)]);

    private static UiNode Card(double done) => Ui.Card(new UiProgress(done, 4), Ui.Text("Buy milk"));

    private static BarChartElement Chart(ILogical root) => root.GetLogicalDescendants().OfType<BarChartElement>().Single();

    private static void Advance(int milliseconds)
    {
        for (int passed = 0; passed < milliseconds; passed += 10)
        {
            MotionFrames.Advance(TimeSpan.FromMilliseconds(10));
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
