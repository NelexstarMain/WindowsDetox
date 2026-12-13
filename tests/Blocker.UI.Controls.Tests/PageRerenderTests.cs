using Avalonia;
using Avalonia.Controls;
using Blocker.UI.Controls.Rendering;
using Blocker.UI.Sdk;

namespace Blocker.UI.Controls.Tests;

public sealed class PageRerenderTests
{
    [Fact]
    public async Task A_redrawn_page_keeps_where_the_user_scrolled_to()
    {
        double offset = await HeadlessUi.RunAsync(() =>
        {
            UiNodeView view = new();
            view.Node = Page("Forest", "first");
            Layout(view);
            ((ScrollViewer)view.Content!).Offset = new Vector(0, 300);
            Layout(view);

            view.Node = Page("Forest", "second");
            Layout(view);
            return ((ScrollViewer)view.Content!).Offset.Y;
        });

        Assert.Equal(300, offset);
    }

    [Fact]
    public async Task Another_page_starts_at_the_top()
    {
        double offset = await HeadlessUi.RunAsync(() =>
        {
            UiNodeView view = new();
            view.Node = Page("Forest", "first");
            Layout(view);
            ((ScrollViewer)view.Content!).Offset = new Vector(0, 300);
            Layout(view);

            view.Node = Page("Goals", "first");
            Layout(view);
            return ((ScrollViewer)view.Content!).Offset.Y;
        });

        Assert.Equal(0, offset);
    }

    [Fact]
    public async Task A_page_arriving_never_hides_its_content_completely()
    {
        double lowest = await HeadlessUi.RunAsync(() =>
        {
            UiNodeView view = new();
            view.Node = Page("Goals", "first");
            Layout(view);
            Panel body = (Panel)((ScrollViewer)view.Content!).Content!;
            return body.Children.Min(child => child.Opacity);
        });

        Assert.True(lowest >= Motion.PageFloor);
    }

    [Fact]
    public async Task An_element_arriving_late_ends_fully_visible()
    {
        double opacity = await HeadlessUi.RunAsync(async () =>
        {
            Border element = new();
            Motion.Enter(element, Motion.ContentOffset, Motion.PageFloor, TimeSpan.FromMilliseconds(30));
            using CancellationTokenSource deadline = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
            deadline.CancelAfter(TimeSpan.FromSeconds(5));
            while (element.Opacity < 1 && !deadline.IsCancellationRequested)
            {
                await Task.Delay(15, CancellationToken.None);
            }

            return element.Opacity;
        });

        Assert.Equal(1, opacity);
    }

    private static UiPage Page(string title, string tag) =>
        Ui.Page(title, [.. Enumerable.Range(0, 60).Select(i => (UiNode)new UiText($"{tag} line {i}"))]);

    private static void Layout(Control view) => HeadlessUi.Layout(view, 400, 200);
}
