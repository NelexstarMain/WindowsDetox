using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Blocker.UI.Controls.Rendering;
using Blocker.UI.Sdk;

namespace Blocker.UI.Controls.Tests;

[Trait("Category", "WindowsOnly")]
public sealed class PageRerenderTests
{
    private static readonly Lazy<Dispatcher> UiThread = new(StartUiThread);

    [Fact]
    public void A_redrawn_page_keeps_where_the_user_scrolled_to()
    {
        double offset = UiThread.Value.Invoke(() =>
        {
            UiNodeView view = new();
            view.Node = Page("Forest", "first");
            Layout(view);
            ((ScrollViewer)view.Content).ScrollToVerticalOffset(300);
            Layout(view);

            view.Node = Page("Forest", "second");
            Layout(view);
            return ((ScrollViewer)view.Content).VerticalOffset;
        });

        Assert.Equal(300, offset);
    }

    [Fact]
    public void Another_page_starts_at_the_top()
    {
        double offset = UiThread.Value.Invoke(() =>
        {
            UiNodeView view = new();
            view.Node = Page("Forest", "first");
            Layout(view);
            ((ScrollViewer)view.Content).ScrollToVerticalOffset(300);
            Layout(view);

            view.Node = Page("Goals", "first");
            Layout(view);
            return ((ScrollViewer)view.Content).VerticalOffset;
        });

        Assert.Equal(0, offset);
    }

    [Fact]
    public void A_page_arriving_never_hides_its_content_completely()
    {
        double lowest = UiThread.Value.Invoke(() =>
        {
            UiNodeView view = new();
            view.Node = Page("Goals", "first");
            Layout(view);
            Panel body = (Panel)((ScrollViewer)view.Content).Content;
            return body.Children.Cast<UIElement>().Min(child => child.Opacity);
        });

        Assert.True(lowest >= Motion.PageFloor);
    }

    [Fact]
    public async Task An_element_arriving_late_ends_fully_visible()
    {
        TaskCompletionSource<double> arrived = new(TaskCreationOptions.RunContinuationsAsynchronously);
        UiThread.Value.Invoke(() =>
        {
            Border element = new();
            Motion.Enter(element, Motion.ContentOffset, Motion.PageFloor, TimeSpan.FromMilliseconds(30));
            DispatcherTimer poll = new(TimeSpan.FromMilliseconds(15), DispatcherPriority.Background, (sender, _) =>
            {
                if (!element.HasAnimatedProperties)
                {
                    ((DispatcherTimer)sender!).Stop();
                    arrived.TrySetResult(element.Opacity);
                }
            }, Dispatcher.CurrentDispatcher);
            poll.Start();
        });

        double opacity = await arrived.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.Equal(1, opacity);
    }

    private static UiPage Page(string title, string tag) =>
        Ui.Page(title, [.. Enumerable.Range(0, 60).Select(i => (UiNode)new UiText($"{tag} line {i}"))]);

    private static void Layout(UIElement view)
    {
        view.Measure(new Size(400, 200));
        view.Arrange(new Rect(0, 0, 400, 200));
        view.UpdateLayout();
    }

    private static Dispatcher StartUiThread()
    {
        Dispatcher? dispatcher = null;
        using ManualResetEventSlim ready = new();
        Thread thread = new(() =>
        {
            dispatcher = Dispatcher.CurrentDispatcher;
            ready.Set();
            Dispatcher.Run();
        })
        {
            IsBackground = true,
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        ready.Wait();
        return dispatcher!;
    }
}
