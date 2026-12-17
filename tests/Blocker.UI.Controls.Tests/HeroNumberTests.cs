using Blocker.UI.Controls.Rendering;

namespace Blocker.UI.Controls.Tests;

public sealed class HeroNumberTests
{
    [Theory]
    [InlineData("1 h 30 min", "1:30", "h")]
    [InlineData("19 h 5 min", "19:05", "h")]
    [InlineData("2 h", "2", "h")]
    [InlineData("2 / 4 tasks", "2/4", "tasks")]
    [InlineData("42 plants", "42", "plants")]
    [InlineData("45 min", "45", "min")]
    [InlineData("75%", "75%", null)]
    public void Figures_go_to_the_display_digits_and_words_beside_them(string value, string figures, string? unit) =>
        Assert.Equal((figures, unit), HeroNumber.Split(value));

    [Fact]
    public void A_value_without_digits_stays_as_written() =>
        Assert.Equal(("now", (string?)null), HeroNumber.Split("now"));
}
