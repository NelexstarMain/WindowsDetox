using Avalonia.LogicalTree;
using Blocker.UI.Controls.Rendering;
using Blocker.UI.Sdk;

namespace Blocker.UI.Controls.Tests;

public sealed class ChartRevealTests
{
    [Theory]
    [InlineData(0, 100, 40, 100)]
    [InlineData(1, 100, 40, 40)]
    [InlineData(0.5, 100, 40, 70)]
    [InlineData(-3, 100, 40, 100)]
    [InlineData(7, 100, 40, 40)]
    public void A_value_travels_from_the_baseline_to_its_target_without_overshoot(double reveal, double baseline, double target, double expected)
    {
        Assert.Equal(expected, ChartReveal.Rise(baseline, target, reveal), 6);
    }

    [Fact]
    public void A_negative_value_grows_downwards_from_the_baseline()
    {
        Assert.Equal(130, ChartReveal.Rise(100, 160, 0.5), 6);
    }
}

public sealed class ChartRevealArrivalTests
{
    [Fact]
    public async Task Charts_start_flat_when_a_view_first_shows_them()
    {
        double reveal = await HeadlessUi.RunAsync(() =>
        {
            UiNodeView view = new() { Node = Tree(3) };
            return Charts(view).Single().Reveal;
        });

        Assert.Equal(Motion.Enabled ? 0 : 1, reveal);
    }

    [Fact]
    public async Task A_refresh_of_the_same_view_does_not_replay_the_reveal()
    {
        double reveal = await HeadlessUi.RunAsync(() =>
        {
            UiNodeView view = new() { Node = Tree(3) };
            view.Node = Tree(5);
            return Charts(view).Single().Reveal;
        });

        Assert.Equal(1, reveal);
    }

    private static UiNode Tree(double value) =>
        new UiStack([new UiBarChart([new UiDataPoint("Mon", value), new UiDataPoint("Tue", 2)], null, null)]);

    private static IEnumerable<ChartElementBase> Charts(ILogical root) =>
        root.GetLogicalDescendants().OfType<ChartElementBase>();
}
