using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Blocker.UI.Controls;
using Blocker.UI.Views;

namespace Blocker.UI.Tests;

public sealed class WidgetGridMotionTests
{
    [Fact]
    public Task Widgets_make_way_and_a_drop_settles_in_the_slot() => HeadlessUi.RunAsync(() =>
    {
        Motion.Override = true;
        using IDisposable held = MotionFrames.Hold();
        try
        {
            Border first = new();
            Border second = new();
            WidgetGridPanel panel = new() { Children = { first, second } };
            new Window { Width = 900, Height = 700, Content = panel }.Show();
            Frames(panel, 600);
            double home = first.Bounds.X;
            double next = second.Bounds.X;

            Assert.True(panel.BeginDrag(first, first.Bounds.Center));
            panel.MoveDragTo(1);
            Frames(panel, 60);
            Assert.InRange(second.Bounds.X, home + 1, next - 1);

            panel.EndDrag();
            panel.Children.Move(0, 1);
            Frames(panel, 2000);
            Assert.Equal(home, second.Bounds.X, 1);
            Assert.Equal(next, first.Bounds.X, 1);
            Assert.Null(first.Effect);
        }
        finally
        {
            Motion.Override = null;
        }
    });

    private static void Frames(WidgetGridPanel panel, int milliseconds)
    {
        for (int passed = 0; passed < milliseconds; passed += 10)
        {
            MotionFrames.Advance(TimeSpan.FromMilliseconds(10));
            Dispatcher.UIThread.RunJobs();
            panel.UpdateLayout();
        }
    }
}
