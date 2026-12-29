using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.VisualTree;
using Blocker.UI.Controls.Rendering;
using Blocker.UI.Sdk;

namespace Blocker.UI.Controls.Tests;

public sealed class WidgetHeaderTests
{
    [Fact]
    public async Task A_widget_without_a_title_shows_the_name_the_host_gives_it() =>
        Assert.Equal(["Goals", "Buy milk"], await TextsAsync(Ui.Card(Ui.Text("Buy milk"))));

    [Fact]
    public async Task A_leading_stat_names_the_widget_and_its_label_is_not_repeated() =>
        Assert.Equal(["Focus today", "hours", "9-day streak"], await TextsAsync(Ui.Card(Ui.Stat("Focus today", "1.5 hours", "9-day streak"))));

    [Fact]
    public async Task A_leading_progress_node_becomes_a_ring_with_its_count()
    {
        string ring = await HeadlessUi.RunAsync(() => Show(Ui.Card(new UiProgress(2, 4), Ui.Text("Buy milk"))).GetVisualDescendants().OfType<ProgressRing>().Single().Text);

        Assert.Equal("2/4", ring);
    }

    [Fact]
    public async Task A_leading_month_puts_its_name_and_arrows_in_the_header()
    {
        UiMonthCell[] days = [.. Enumerable.Range(1, 28).Select(day => new UiMonthCell("d" + day, day))];
        UiCard card = Ui.Card(Ui.MonthGrid(["Mo", "Tu", "We", "Th", "Fr", "Sa", "Su"], days, "May 2026", "back", "forward", isCompact: true));

        string[] arrows = await HeadlessUi.RunAsync(() => Show(card).GetVisualDescendants().OfType<Button>()
            .Select(button => AutomationProperties.GetAutomationId(button)).Where(id => id is "back" or "forward").Select(id => id!).ToArray());

        Assert.Equal(["back", "forward"], arrows);
        Assert.Equal("May 2026", (await TextsAsync(card))[0]);
    }

    [Theory]
    [InlineData(2, 4, "2/4")]
    [InlineData(6, 4, "4/4")]
    [InlineData(0.5, 2, "25%")]
    [InlineData(3600, 14400, "25%")]
    public void The_ring_counts_small_whole_numbers_and_gives_a_percentage_otherwise(double value, double maximum, string expected) =>
        Assert.Equal(expected, ProgressRing.Label(value, maximum));

    [Fact]
    public async Task Loose_nodes_of_a_page_share_one_card_and_cards_stay_as_they_are()
    {
        int panes = await HeadlessUi.RunAsync(() =>
        {
            UiNodeView view = new() { Node = new UiPage("Page", null, [Ui.Text("a"), Ui.Text("b"), Ui.Card(Ui.Text("c"))]) };
            HeadlessUi.Layout(view);
            return view.GetVisualDescendants().OfType<Border>().Count(border => Glass.GetMaterial(border) != GlassMaterial.None);
        });

        Assert.Equal(2, panes);
    }

    [Fact]
    public async Task Text_on_an_ink_card_is_light()
    {
        Color colour = await HeadlessUi.RunAsync(() =>
        {
            UiNodeView view = new() { Node = Ui.Card(Ui.Text("a")) with { Surface = UiSurface.Ink } };
            HeadlessUi.Layout(view);
            return ((ISolidColorBrush)view.GetVisualDescendants().OfType<TextBlock>().Single(block => block.Text == "a").Foreground!).Color;
        });

        Assert.Equal(Color.Parse("#F3F6F7"), colour);
    }

    private static Task<string[]> TextsAsync(UiCard card) => HeadlessUi.RunAsync(() => Show(card).GetVisualDescendants().OfType<TextBlock>()
        .Where(block => block.IsEffectivelyVisible && block.FindAncestorOfType<RollingText>() is null).Select(block => block.Text ?? string.Empty).ToArray());

    private static UiNodeView Show(UiCard card)
    {
        UiNodeView view = new() { Node = card, IsFlat = true, HostTitle = "Goals" };
        HeadlessUi.Layout(view);
        return view;
    }
}
