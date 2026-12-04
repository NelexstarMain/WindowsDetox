using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using Blocker.UI.Controls.Rendering;
using Blocker.UI.Sdk;

namespace Blocker.UI.Controls.Tests;

[Trait("Category", "WindowsOnly")]
public sealed class ToggleRerenderTests
{
    private static readonly Lazy<Dispatcher> UiThread = new(StartUiThread);

    [Theory]
    [InlineData(UiToggleStyle.Switch)]
    [InlineData(UiToggleStyle.Checkbox)]
    public void A_re_rendered_toggle_keeps_its_control_so_its_state_change_can_animate(UiToggleStyle style)
    {
        (bool same, bool? isChecked, int actions) = UiThread.Value.Invoke(() =>
        {
            List<UiAction> raised = [];
            UiNodeView view = new();
            view.ActionInvoked += (_, action) => raised.Add(action);

            view.Node = Tree(style, isOn: false);
            ToggleButton before = Toggle(view);
            view.Node = Tree(style, isOn: true);
            ToggleButton after = Toggle(view);

            return (ReferenceEquals(before, after), after.IsChecked, raised.Count);
        });

        Assert.True(same);
        Assert.True(isChecked);
        Assert.Equal(0, actions);
    }

    [Fact]
    public void A_kept_toggle_still_reports_the_users_flip_once()
    {
        List<UiAction> raised = UiThread.Value.Invoke(() =>
        {
            List<UiAction> actions = [];
            UiNodeView view = new();
            view.ActionInvoked += (_, action) => actions.Add(action);
            view.Node = Tree(UiToggleStyle.Checkbox, isOn: false);
            view.Node = Tree(UiToggleStyle.Checkbox, isOn: false);

            Toggle(view).IsChecked = true;
            return actions;
        });

        UiAction flip = Assert.Single(raised);
        Assert.Equal(("task", UiActionKind.Toggle, "true"), (flip.ElementId, flip.Kind, flip.Value));
    }

    private static UiNode Tree(UiToggleStyle style, bool isOn) =>
        new UiStack([new UiText("Today"), new UiToggle("task", "Plan the sprint", isOn) { Style = style }]);

    private static ToggleButton Toggle(DependencyObject root) =>
        LogicalDescendants(root).OfType<ToggleButton>().Single();

    private static IEnumerable<DependencyObject> LogicalDescendants(DependencyObject root)
    {
        foreach (object child in LogicalTreeHelper.GetChildren(root))
        {
            if (child is DependencyObject element)
            {
                yield return element;
                foreach (DependencyObject descendant in LogicalDescendants(element))
                {
                    yield return descendant;
                }
            }
        }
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
