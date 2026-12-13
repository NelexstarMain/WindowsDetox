using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Blocker.UI.Controls.Rendering;
using Blocker.UI.Sdk;

namespace Blocker.UI.Controls.Tests;

public sealed class TimeGridHostingTests
{
    private const double HostHeight = 1400;

    [Fact]
    public async Task Time_grid_on_a_page_fills_the_height_of_the_scrolling_host()
    {
        double gridBottom = 0;
        double hostBottom = 0;

        await HeadlessUi.RunAsync(() =>
        {
            ScrollViewer host = new()
            {
                VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
                Content = new UiNodeView { Margin = new Thickness(40), Node = PageWithTimeGrid() },
            };
            HeadlessUi.Layout(host, 1200, HostHeight);
            TimeGridElement grid = host.GetVisualDescendants().OfType<TimeGridElement>().Single();
            gridBottom = grid.TranslatePoint(new Point(0, grid.Bounds.Height), host)!.Value.Y;
            hostBottom = host.Bounds.Height;
        });

        Assert.True(hostBottom - gridBottom <= 80, $"The time grid ends at {gridBottom} but the host is {hostBottom} tall.");
    }

    private static UiPage PageWithTimeGrid() =>
        Ui.Page("Calendar", [Ui.TimeGrid("week", [new UiTimeGridDay("d0", "Mon", 23, true)], [])]);
}
