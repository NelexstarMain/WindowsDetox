using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;

namespace Blocker.UI.Tests;

public sealed class SelectedStateContrastTests
{
    private const double MinimumRatio = 4.5;

    [Theory]
    [InlineData("Blocker.Secondary.Container", "Blocker.On.Secondary.Container")]
    [InlineData("Blocker.Primary.Container", "Blocker.On.Primary.Container")]
    [InlineData("Blocker.Nav.Indicator", "Blocker.Nav.Active")]
    public async Task Selected_text_is_readable_on_its_fill(string fillKey, string textKey)
    {
        var ratio = await HeadlessUi.RunAsync(() => Ratio(Fill(fillKey), Text(textKey)));

        Assert.True(ratio >= MinimumRatio, $"{textKey} on {fillKey} is {ratio:0.0}:1");
    }

    private static object? Resource(string key) =>
        Application.Current!.TryFindResource(key, ThemeVariant.Dark, out var value) ? value : throw new InvalidOperationException(key);

    private static Color Fill(string key) => Resource(key) switch
    {
        ISolidColorBrush solid => solid.Color,
        LinearGradientBrush gradient => gradient.GradientStops.OrderBy(stop => Luminance(stop.Color)).Last().Color,
        _ => throw new InvalidOperationException(key),
    };

    private static Color Text(string key) => ((ISolidColorBrush)Resource(key)!).Color;

    private static double Ratio(Color a, Color b)
    {
        var (hi, lo) = Luminance(a) >= Luminance(b) ? (Luminance(a), Luminance(b)) : (Luminance(b), Luminance(a));
        return (hi + 0.05) / (lo + 0.05);
    }

    private static double Luminance(Color color)
    {
        static double Channel(byte value)
        {
            var c = value / 255.0;
            return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        }

        return (0.2126 * Channel(color.R)) + (0.7152 * Channel(color.G)) + (0.0722 * Channel(color.B));
    }
}
