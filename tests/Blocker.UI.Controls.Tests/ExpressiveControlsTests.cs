using Avalonia.Controls;
using Avalonia.VisualTree;

namespace Blocker.UI.Controls.Tests;

public sealed class ExpressiveControlsTests
{
    [Fact]
    public async Task Rolling_text_shows_one_block_per_character()
    {
        await HeadlessUi.RunAsync(() =>
        {
            RollingText text = new() { Text = "04:59" };
            HeadlessUi.Layout(text);

            Assert.Equal(5, text.GetVisualDescendants().OfType<TextBlock>().Count());
        });
    }
}
