using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.VisualTree;
using Blocker.UI.Controls.Rendering;
using Blocker.UI.Sdk;

namespace Blocker.UI.Controls.Tests;

public sealed class WidgetFillsCardTests
{
    private const string DayPrefix = "day-";

    [Theory]
    [InlineData(260, 140)]
    [InlineData(540, 300)]
    [InlineData(540, 460)]
    public async Task A_bar_chart_takes_the_height_of_its_card_up_to_its_largest_size(double width, double height)
    {
        Rect chart = default;

        await HeadlessUi.RunAsync(() =>
        {
            Grid slot = Show(InsightsCard(), width, height);
            chart = BoundsIn(slot, slot.GetVisualDescendants().OfType<BarChartElement>().Single());
        });

        Assert.InRange(chart.Height, Math.Min(height, 320) * 0.85, Math.Min(height, 320) + 0.5);
        Assert.Equal(width, chart.Width, 1);
    }

    [Theory]
    [InlineData(540, 300)]
    [InlineData(540, 460)]
    [InlineData(540, 620)]
    public async Task The_calendar_month_grid_fills_its_card_without_clipping(double width, double height)
    {
        Rect lastDay = default;
        double firstDayTop = 0;
        double gridBottom = 0;

        await HeadlessUi.RunAsync(() =>
        {
            Grid slot = Show(CalendarCard(), width, height);
            Button[] days = [.. slot.GetVisualDescendants().OfType<Button>().Where(b => (AutomationProperties.GetAutomationId(b) ?? string.Empty).StartsWith(DayPrefix, StringComparison.Ordinal))];
            lastDay = BoundsIn(slot, days[^1]);
            firstDayTop = BoundsIn(slot, days[0]).Top;
            gridBottom = lastDay.Bottom;
        });

        Assert.True(firstDayTop >= 0);
        Assert.InRange(gridBottom, Math.Max(height * 0.6, 1), height + 0.5);
    }

    [Fact]
    public async Task The_calendar_month_cells_grow_with_the_card()
    {
        double small = 0;
        double large = 0;

        await HeadlessUi.RunAsync(() =>
        {
            small = FirstDayHeight(Show(CalendarCard(), 540, 320));
            large = FirstDayHeight(Show(CalendarCard(), 540, 620));
        });

        Assert.True(large > small + 20, $"cell height {small} -> {large}");
    }

    private static double FirstDayHeight(Grid slot) =>
        slot.GetVisualDescendants().OfType<Button>().First(b => (AutomationProperties.GetAutomationId(b) ?? string.Empty).StartsWith(DayPrefix, StringComparison.Ordinal)).Bounds.Height;

    private static Grid Show(UiNode node, double width, double height)
    {
        Grid slot = new() { Width = width, Height = height, ClipToBounds = true };
        slot.Children.Add(new UiNodeView { IsFlat = true, VerticalAlignment = VerticalAlignment.Top, Node = node });
        HeadlessUi.Layout(slot, width, height);
        return slot;
    }

    private static Rect BoundsIn(Visual root, Visual element) =>
        new(element.TranslatePoint(default, root) ?? default, element.Bounds.Size);

    private static UiCard InsightsCard() =>
        Ui.Card(new UiBarChart([.. Enumerable.Range(0, 7).Select(i => Ui.Point("D" + i, 10 + (i * 7)))], null, "min"));

    private static UiCard CalendarCard()
    {
        UiMonthCell[] cells = [.. Enumerable.Range(1, 42).Select(i => new UiMonthCell(DayPrefix + i, ((i - 1) % 30) + 1, i % 3, IsToday: i == 10))];
        return Ui.Card(
            new UiProgress(2, 5, null, UiTone.Accent),
            Ui.MonthGrid(["M", "T", "W", "T", "F", "S", "S"], cells, "December 2026", "prev", "next", isCompact: true),
            Ui.Toggle("t1", "First task", false),
            Ui.Toggle("t2", "Second task", false));
    }
}
