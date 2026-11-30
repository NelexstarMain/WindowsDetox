using Blocker.UI.Controls.Rendering;

namespace Blocker.UI.Controls.Tests;

public sealed class DonutHeatmapMathTests
{
    [Fact]
    public void Donut_arcs_are_proportional_and_contiguous()
    {
        var arcs = DonutMath.Arcs([1, 1, 2]);

        Assert.Equal(3, arcs.Count);
        Assert.Equal(0, arcs[0].StartAngle, 6);
        Assert.Equal(90, arcs[0].Sweep, 6);
        Assert.Equal(90, arcs[1].StartAngle, 6);
        Assert.Equal(180, arcs[2].StartAngle, 6);
        Assert.Equal(180, arcs[2].Sweep, 6);
        Assert.Equal(0.5, arcs[2].Fraction, 6);
    }

    [Fact]
    public void Donut_with_no_positive_values_has_zero_sweeps()
    {
        var arcs = DonutMath.Arcs([0, -2, double.NaN]);

        Assert.All(arcs, arc => Assert.Equal(0, arc.Sweep));
    }

    [Fact]
    public void Donut_single_slice_stays_below_a_full_turn()
    {
        var arcs = DonutMath.Arcs([5]);

        Assert.Equal(DonutMath.MaxSweep, arcs[0].Sweep, 6);
        Assert.Equal(1, arcs[0].Fraction, 6);
    }

    [Theory]
    [InlineData(0, 100, 50, 50)]
    [InlineData(90, 150, 100, 50)]
    [InlineData(180, 100, 150, 50)]
    [InlineData(270, 50, 100, 50)]
    public void Arc_points_run_clockwise_from_twelve_oclock(double angle, double x, double y, double radius)
    {
        var point = DonutMath.ArcPoint(100, 100, radius, angle);

        Assert.Equal(x, point.X, 6);
        Assert.Equal(y, point.Y, 6);
    }

    [Fact]
    public void Donut_thickness_is_sixteen_percent_of_the_diameter() =>
        Assert.Equal(25.6, DonutMath.Thickness(160), 6);

    [Theory]
    [InlineData(0.5, "50%")]
    [InlineData(0.4256, "42.6%")]
    public void Percent_is_formatted_invariantly(double fraction, string expected) =>
        Assert.Equal(expected, DonutMath.Percent(fraction));

    [Theory]
    [InlineData(5, 10, 0.5)]
    [InlineData(20, 10, 1)]
    [InlineData(0, 10, 0)]
    [InlineData(3, 0, 0)]
    public void Heatmap_intensity_is_clamped(double value, double max, double expected) =>
        Assert.Equal(expected, HeatmapMath.Intensity(value, max));

    [Fact]
    public void Heatmap_blend_runs_from_the_empty_surface_to_the_accent()
    {
        Assert.Equal((0x24, 0x27, 0x1E), HeatmapMath.Blend(0));
        Assert.Equal((0x7C, 0x91, 0x3D), HeatmapMath.Blend(1));
        Assert.Equal(HeatmapMath.Blend(1), HeatmapMath.Blend(7));
        Assert.Equal(HeatmapMath.Blend(0), HeatmapMath.Blend(-3));
    }

    [Fact]
    public void Heatmap_blend_gets_lighter_and_more_colourful_with_every_step()
    {
        (double L, double C, double H)[] steps = [.. Enumerable.Range(0, 21).Select(i => Lch(HeatmapMath.Blend(i / 20.0)))];

        for (int i = 1; i < steps.Length; i++)
        {
            Assert.True(steps[i].L >= steps[i - 1].L, $"lightness drops at step {i}");
            Assert.True(steps[i].C >= steps[i - 1].C - 0.002, $"chroma drops at step {i}");
        }
    }

    [Fact]
    public void Heatmap_blend_never_leaves_the_hue_range_of_its_endpoints()
    {
        double from = Lch(HeatmapMath.Blend(0)).H;
        double to = Lch(HeatmapMath.Blend(1)).H;
        double low = Math.Min(from, to) - 4;
        double high = Math.Max(from, to) + 4;

        foreach (double hue in Enumerable.Range(1, 19).Select(i => Lch(HeatmapMath.Blend(i / 20.0)).H))
        {
            Assert.InRange(hue, low, high);
        }
    }

    [Fact]
    public void Heatmap_blend_steps_are_perceptually_even()
    {
        double[] distances = [.. Enumerable.Range(0, 10).Select(i => Distance(HeatmapMath.Blend(i / 10.0), HeatmapMath.Blend((i + 1) / 10.0)))];
        double mean = distances.Average();

        Assert.All(distances, d => Assert.InRange(d, mean * 0.75, mean * 1.25));
    }

    [Fact]
    public void Heatmap_lift_makes_the_faintest_cell_distinct_from_an_empty_one()
    {
        Assert.Equal(0, HeatmapMath.Lift(0));
        Assert.True(Distance(HeatmapMath.Blend(HeatmapMath.Lift(0.001)), HeatmapMath.Blend(0)) > 0.03);
        Assert.Equal(1, HeatmapMath.Lift(1), 6);
        Assert.True(HeatmapMath.Lift(0.7) > HeatmapMath.Lift(0.3));
    }

    private static double Distance((byte R, byte G, byte B) a, (byte R, byte G, byte B) b)
    {
        (double l1, double a1, double b1) = Oklab(a);
        (double l2, double a2, double b2) = Oklab(b);
        return Math.Sqrt(Math.Pow(l1 - l2, 2) + Math.Pow(a1 - a2, 2) + Math.Pow(b1 - b2, 2));
    }

    private static (double L, double C, double H) Lch((byte R, byte G, byte B) rgb)
    {
        (double l, double a, double b) = Oklab(rgb);
        return (l, Math.Sqrt((a * a) + (b * b)), Math.Atan2(b, a) * 180 / Math.PI);
    }

    private static (double L, double A, double B) Oklab((byte R, byte G, byte B) rgb)
    {
        static double Linear(byte v)
        {
            double c = v / 255.0;
            return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        }

        double r = Linear(rgb.R);
        double g = Linear(rgb.G);
        double bl = Linear(rgb.B);
        double l = Math.Cbrt((0.4122214708 * r) + (0.5363325363 * g) + (0.0514459929 * bl));
        double m = Math.Cbrt((0.2119034982 * r) + (0.6806995451 * g) + (0.1073969566 * bl));
        double s = Math.Cbrt((0.0883024619 * r) + (0.2817188376 * g) + (0.6299787005 * bl));
        return (
            (0.2104542553 * l) + (0.7936177850 * m) - (0.0040720468 * s),
            (1.9779984951 * l) - (2.4285922050 * m) + (0.4505937099 * s),
            (0.0259040371 * l) + (0.7827717662 * m) - (0.8086757660 * s));
    }

    [Fact]
    public void Heatmap_max_ignores_invalid_values() =>
        Assert.Equal(7, HeatmapMath.Max([[1, double.NaN], [7, 3], []]));
}
