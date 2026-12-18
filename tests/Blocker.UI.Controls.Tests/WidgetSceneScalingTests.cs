using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Blocker.UI.Controls.Rendering;
using Blocker.UI.Sdk;

namespace Blocker.UI.Controls.Tests;

public sealed class WidgetSceneScalingTests
{
    [Theory]
    [InlineData(110)]
    [InlineData(232)]
    [InlineData(448)]
    public async Task A_lone_scene_in_a_widget_card_fills_the_height_of_the_card(double contentHeight)
    {
        double sceneHeight = 0;

        await HeadlessUi.RunAsync(() =>
        {
            Grid slot = new() { Width = 300, Height = contentHeight, ClipToBounds = true };
            slot.Children.Add(new UiNodeView { IsFlat = true, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top, Node = Ui.Card(MiniScene()) });
            HeadlessUi.Layout(slot, 300, contentHeight);
            sceneHeight = slot.GetVisualDescendants().OfType<SceneElement>().Single().Bounds.Height;
        });

        Assert.Equal(contentHeight, sceneHeight, 1);
    }

    private static UiScene MiniScene() => new("mini", 6, 6, [], [], Height: 120);
}
