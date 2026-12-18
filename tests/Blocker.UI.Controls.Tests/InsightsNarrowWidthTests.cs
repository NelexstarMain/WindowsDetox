using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.VisualTree;
using Blocker.UI.Controls.Rendering;
using Blocker.UI.Sdk;

namespace Blocker.UI.Controls.Tests;

public sealed class InsightsNarrowWidthTests
{
    [Theory]
    [InlineData(560)]
    [InlineData(660)]
    [InlineData(760)]
    [InlineData(860)]
    public async Task Outcomes_legend_names_stay_on_one_line(double pageWidth)
    {
        List<string> wrapped = [];

        await HeadlessUi.RunAsync(() =>
        {
            Grid host = Show(Ui.Grid(2, TopAppsSection(), OutcomesSection()), pageWidth);
            foreach (TextBlock name in host.GetVisualDescendants().OfType<TextBlock>().Where(t => LegendNames.Contains(t.Text)))
            {
                int lines = name.TextLayout.TextLines.Count;
                if (lines != 1)
                {
                    wrapped.Add($"'{name.Text}' wraps to {lines} lines at width {name.Bounds.Width}");
                }
            }
        });

        Assert.True(wrapped.Count == 0, string.Join("; ", wrapped));
    }

    private static readonly string[] LegendNames = ["Completed", "Ended early", "Other"];

    private static UiNode TopAppsSection() =>
        Ui.Column(Ui.Text("Top blocked apps", UiTextStyle.Subtitle), new UiBarChart([.. Enumerable.Range(0, 5).Select(i => Ui.Point("app" + i + ".exe", 50 - (i * 7)))], null, null));

    private static UiNode OutcomesSection() =>
        Ui.Column(
            Ui.Text("Outcomes", UiTextStyle.Subtitle),
            new UiDonutChart([Ui.Point("Completed", 21), Ui.Point("Ended early", 6), Ui.Point("Other", 2)], null, "29", "sessions"));

    private static Grid Show(UiNode node, double width)
    {
        Grid slot = new() { Width = width, Height = 500, ClipToBounds = true };
        slot.Children.Add(new UiNodeView { IsFlat = true, VerticalAlignment = VerticalAlignment.Top, Node = node });
        HeadlessUi.Layout(slot, width, 500);
        return slot;
    }
}
