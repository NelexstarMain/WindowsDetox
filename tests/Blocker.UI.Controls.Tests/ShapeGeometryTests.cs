using Avalonia;
using Avalonia.Media;

namespace Blocker.UI.Controls.Tests;

public sealed class ShapeGeometryTests
{
    public static TheoryData<ExpressiveShape> AllShapes() => [.. Enum.GetValues<ExpressiveShape>()];

    [Theory]
    [MemberData(nameof(AllShapes))]
    public Task Shape_fills_the_requested_box(ExpressiveShape shape) => HeadlessUi.RunAsync(() =>
    {
        Rect bounds = ShapeGeometry.Create(shape, new Size(64, 64)).Bounds;

        Assert.Equal(0, bounds.Left, 0.5);
        Assert.Equal(0, bounds.Top, 0.5);
        Assert.Equal(64, bounds.Width, 0.5);
        Assert.Equal(64, bounds.Height, 0.5);
    });

    [Theory]
    [MemberData(nameof(AllShapes))]
    public Task Shape_fills_a_wide_box(ExpressiveShape shape) => HeadlessUi.RunAsync(() =>
    {
        Rect bounds = ShapeGeometry.Create(shape, new Size(120, 56)).Bounds;

        Assert.Equal(120, bounds.Width, 0.5);
        Assert.Equal(56, bounds.Height, 0.5);
    });

    [Theory]
    [MemberData(nameof(AllShapes))]
    public Task Empty_box_gives_empty_bounds(ExpressiveShape shape) => HeadlessUi.RunAsync(() =>
    {
        Rect bounds = ShapeGeometry.Create(shape, new Size(0, 0)).Bounds;

        Assert.True(bounds.Width == 0 && bounds.Height == 0);
    });

    [Theory]
    [InlineData(ExpressiveShape.Cookie4, 4)]
    [InlineData(ExpressiveShape.Cookie6, 6)]
    [InlineData(ExpressiveShape.Cookie9, 9)]
    [InlineData(ExpressiveShape.Cookie12, 12)]
    [InlineData(ExpressiveShape.Flower, 8)]
    [InlineData(ExpressiveShape.SoftBurst, 10)]
    public Task Scalloped_shape_has_one_radius_minimum_per_scallop(ExpressiveShape shape, int scallops) => HeadlessUi.RunAsync(() =>
    {
        const int steps = 1440;
        double[] radii = [.. Enumerable.Range(0, steps).Select(i => ShapeMath.Radius(shape, 2 * Math.PI * i / steps))];

        int minima = Enumerable.Range(0, steps).Count(i => radii[i] < radii[(i + steps - 1) % steps] && radii[i] < radii[(i + 1) % steps]);

        Assert.Equal(scallops, minima);
    });

    [Theory]
    [InlineData(ExpressiveShape.Cookie4, 0.16)]
    [InlineData(ExpressiveShape.Cookie6, 0.12)]
    [InlineData(ExpressiveShape.Cookie9, 0.09)]
    [InlineData(ExpressiveShape.Cookie12, 0.07)]
    [InlineData(ExpressiveShape.Flower, 0.22)]
    [InlineData(ExpressiveShape.SoftBurst, 0.14)]
    public Task Scallop_depth_matches_the_style_guide(ExpressiveShape shape, double depth) => HeadlessUi.RunAsync(() =>
    {
        const int steps = 1440;
        double[] radii = [.. Enumerable.Range(0, steps).Select(i => ShapeMath.Radius(shape, 2 * Math.PI * i / steps))];

        Assert.Equal(1, radii.Max(), 6);
        Assert.Equal(1 - depth, radii.Min(), 3);
    });

    [Fact]
    public Task Blob_follows_the_style_guide_formula() => HeadlessUi.RunAsync(() =>
    {
        double angle = 0.7;
        double expected = 1 + (0.06 * Math.Sin(2 * angle)) + (0.05 * Math.Sin(3 * angle)) + (0.03 * Math.Cos(5 * angle));

        Assert.Equal(expected, ShapeMath.Radius(ExpressiveShape.Blob, angle), 9);
    });

    [Fact]
    public Task Pill_has_fully_round_ends() => HeadlessUi.RunAsync(() =>
    {
        Geometry pill = ShapeGeometry.Create(ExpressiveShape.Pill, new Size(100, 40));

        Assert.True(pill.FillContains(new Point(50, 20)));
        Assert.False(pill.FillContains(new Point(2, 2)));
        Assert.True(pill.FillContains(new Point(20, 20)));
    });

    [Fact]
    public Task Arch_is_rounder_on_top_than_at_the_bottom() => HeadlessUi.RunAsync(() =>
    {
        Geometry arch = ShapeGeometry.Create(ExpressiveShape.Arch, new Size(64, 64));

        Assert.False(arch.FillContains(new Point(4, 4)));
        Assert.True(arch.FillContains(new Point(4, 60)));
    });

    [Fact]
    public Task Squircle_covers_more_of_the_box_than_a_circle() => HeadlessUi.RunAsync(() =>
    {
        Geometry squircle = ShapeGeometry.Create(ExpressiveShape.Squircle, new Size(64, 64));
        Geometry circle = ShapeGeometry.Create(ExpressiveShape.Circle, new Size(64, 64));
        Point corner = new(6, 6);

        Assert.True(squircle.FillContains(corner));
        Assert.False(circle.FillContains(corner));
    });
}
