using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Styling;

namespace Blocker.UI.Controls.Tests;

public sealed class GlassTests
{
    private const double MinimumRatio = 4.5;

    [Theory]
    [InlineData("paper", false)]
    [InlineData("mist", false)]
    [InlineData("ink", true)]
    public async Task Text_is_readable_on_every_spot_of_the_frost(string frost, bool dark)
    {
        string[] unreadable = await HeadlessUi.RunAsync(() =>
        {
            Color[] spots = Pixels(frost);
            return new[] { "Blocker.Text.Primary", "Blocker.Text.Secondary", "Blocker.Text.Muted" }
                .Select(key => (key, Worst: spots.Min(spot => Ratio(Solid(key, dark), spot))))
                .Where(text => text.Worst < MinimumRatio)
                .Select(text => $"{text.key} {text.Worst:0.00}:1")
                .ToArray();
        });

        Assert.Empty(unreadable);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Text_on_a_filled_control_is_readable(bool dark)
    {
        double worst = await HeadlessUi.RunAsync(() =>
            ((LinearGradientBrush)Resource("Blocker.Primary.Container", dark)).GradientStops.Min(stop => Ratio(Solid("Blocker.On.Primary.Container", dark), stop.Color)));

        Assert.True(worst >= MinimumRatio, $"{worst:0.00}:1");
    }

    [Fact]
    public async Task An_empty_heatmap_cell_is_a_faint_step_towards_a_full_one()
    {
        (Color empty, Color full) = await HeadlessUi.RunAsync(() => (Solid("Blocker.Heat.Low", dark: false), Solid("Blocker.Heat.High", dark: false)));

        Assert.Equal((full.R, full.G, full.B), (empty.R, empty.G, empty.B));
        Assert.InRange(empty.A, 10, 40);
    }

    [Fact]
    public async Task A_pane_shows_the_part_of_the_landscape_behind_it_and_follows_when_it_moves()
    {
        await HeadlessUi.RunAsync(() =>
        {
            GlassLandscape landscape = new();
            Border pane = new() { Width = 100, Height = 80, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top, Margin = new Thickness(40, 30, 0, 0) };
            Glass.SetMaterial(pane, GlassMaterial.Paper);
            Grid root = new() { Children = { landscape, pane } };
            HeadlessUi.Layout(root);
            Rect picture = Glass.Cover(new Size(2560, 1664), landscape.Bounds.Size);

            Assert.Equal(picture.Translate(new Vector(-40, -30)), Assert.IsType<ImageBrush>(pane.Background).DestinationRect.Rect);

            pane.Margin = new Thickness(90, 10, 0, 0);
            HeadlessUi.Layout(root);

            Assert.Equal(picture.Translate(new Vector(-90, -10)), Assert.IsType<ImageBrush>(pane.Background).DestinationRect.Rect);
        });
    }

    [Fact]
    public async Task A_window_without_a_landscape_keeps_the_solid_background()
    {
        await HeadlessUi.RunAsync(() =>
        {
            Border pane = new() { Background = Brushes.Teal };
            Glass.SetMaterial(pane, GlassMaterial.Paper);
            HeadlessUi.Layout(pane);

            Assert.Same(Brushes.Teal, pane.Background);
        });
    }

    [Theory]
    [InlineData(1000, 400, 0, -250, 1000, 900)]
    [InlineData(400, 900, -300, 0, 1000, 900)]
    public void The_landscape_covers_the_window_without_distortion(double width, double height, double x, double y, double coveredWidth, double coveredHeight) =>
        Assert.Equal(new Rect(x, y, coveredWidth, coveredHeight), Glass.Cover(new Size(500, 450), new Size(width, height)));

    private static Color[] Pixels(string frost)
    {
        using Stream stream = AssetLoader.Open(new Uri($"avares://Blocker.UI.Controls/Assets/frost-{frost}.jpg"));
        using WriteableBitmap bitmap = WriteableBitmap.Decode(stream);
        using ILockedFramebuffer frame = bitmap.Lock();
        byte[] bytes = new byte[frame.RowBytes * frame.Size.Height];
        Marshal.Copy(frame.Address, bytes, 0, bytes.Length);
        bool bgra = frame.Format == PixelFormat.Bgra8888;
        return [.. Enumerable.Range(0, bytes.Length / 4).Select(i => Color.FromRgb(bytes[(i * 4) + (bgra ? 2 : 0)], bytes[(i * 4) + 1], bytes[(i * 4) + (bgra ? 0 : 2)]))];
    }

    private static object Resource(string key, bool dark) =>
        Application.Current!.TryFindResource(key, dark ? ThemeVariant.Dark : ThemeVariant.Light, out object? value) && value is not null ? value : throw new InvalidOperationException(key);

    private static Color Solid(string key, bool dark) => ((ISolidColorBrush)Resource(key, dark)).Color;

    private static double Ratio(Color a, Color b)
    {
        (double hi, double lo) = Luminance(a) >= Luminance(b) ? (Luminance(a), Luminance(b)) : (Luminance(b), Luminance(a));
        return (hi + 0.05) / (lo + 0.05);
    }

    private static double Luminance(Color color)
    {
        static double Channel(byte value)
        {
            double c = value / 255.0;
            return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        }

        return (0.2126 * Channel(color.R)) + (0.7152 * Channel(color.G)) + (0.0722 * Channel(color.B));
    }
}
