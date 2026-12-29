using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Blocker.UI.Controls.Tests;

public sealed class DisplayFontTests
{
    [Theory]
    [InlineData("0/3")]
    [InlineData("None")]
    [InlineData("Zażółć 42%")]
    public Task Hero_and_clock_text_is_drawn_with_the_bundled_display_font(string text) => HeadlessUi.RunAsync(() =>
    {
        Application app = Application.Current!;
        Assert.True(app.TryFindResource("Blocker.Font.Clock", app.ActualThemeVariant, out object? resource));
        var family = Assert.IsType<FontFamily>(resource);

        foreach (char character in text.Where(c => !char.IsWhiteSpace(c)))
        {
            Assert.True(FontManager.Current.TryMatchCharacter(character, FontStyle.Normal, FontWeight.Light, FontStretch.Normal, family, null, out Typeface typeface));
            Assert.StartsWith("Figtree", typeface.GlyphTypeface.FamilyName, StringComparison.Ordinal);
            Assert.Equal(FontWeight.Light, typeface.GlyphTypeface.Weight);
        }
    });
}
