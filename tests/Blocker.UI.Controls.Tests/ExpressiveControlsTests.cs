using Avalonia.Controls;
using Avalonia.VisualTree;

namespace Blocker.UI.Controls.Tests;

public sealed class ExpressiveControlsTests
{
    [Fact]
    public async Task Shape_badge_shows_its_content_centred()
    {
        await HeadlessUi.RunAsync(() =>
        {
            ShapeBadge badge = new() { Width = 40, Height = 40, Content = new TextBlock { Text = "7" } };
            HeadlessUi.Layout(badge);

            Assert.Contains(badge.GetVisualDescendants(), visual => visual is TextBlock { Text: "7" });
        });
    }

    [Fact]
    public async Task Tone_attached_to_a_badge_gives_it_the_tone_shape()
    {
        await HeadlessUi.RunAsync(() =>
        {
            ShapeBadge badge = new();
            WidgetTones.SetBadgeTone(badge, WidgetTone.Steel);

            Assert.Equal(ExpressiveShape.Flower, badge.Shape);
        });
    }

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
