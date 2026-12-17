using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Blocker.UI.Controls.Rendering;
using Blocker.UI.Sdk;

namespace Blocker.UI.Controls.Tests;

public sealed class TaskLabelTests
{
    [Fact]
    public async Task An_open_task_label_is_drawn_in_the_primary_text_colour()
    {
        Color? colour = await HeadlessUi.RunAsync(() => LabelColour(isOn: false));

        Assert.Equal(Color.Parse("#E8ECEA"), colour);
    }

    [Fact]
    public async Task A_done_task_label_is_muted()
    {
        Color? colour = await HeadlessUi.RunAsync(() => LabelColour(isOn: true));

        Assert.Equal(Color.Parse("#818884"), colour);
    }

    private static Color? LabelColour(bool isOn)
    {
        UiNodeView view = new() { Node = new UiToggle("task", "Plan the sprint", isOn) { Style = UiToggleStyle.Checkbox } };
        HeadlessUi.Layout(view);
        TextBlock label = view.GetLogicalDescendants().OfType<TextBlock>().Single(text => text.Text == "Plan the sprint");
        return (label.Foreground as ISolidColorBrush)?.Color;
    }
}
