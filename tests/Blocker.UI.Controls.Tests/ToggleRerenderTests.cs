using Avalonia.Controls.Primitives;
using Avalonia.LogicalTree;
using Blocker.UI.Controls.Rendering;
using Blocker.UI.Sdk;

namespace Blocker.UI.Controls.Tests;

public sealed class ToggleRerenderTests
{
    [Theory]
    [InlineData(UiToggleStyle.Switch)]
    [InlineData(UiToggleStyle.Checkbox)]
    public async Task A_re_rendered_toggle_keeps_its_control_so_its_state_change_can_animate(UiToggleStyle style)
    {
        (bool same, bool? isChecked, int actions) = await HeadlessUi.RunAsync(() =>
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
    public async Task A_kept_toggle_still_reports_the_users_flip_once()
    {
        List<UiAction> raised = await HeadlessUi.RunAsync(() =>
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

    private static ToggleButton Toggle(ILogical root) =>
        root.GetLogicalDescendants().OfType<ToggleButton>().Single();
}
