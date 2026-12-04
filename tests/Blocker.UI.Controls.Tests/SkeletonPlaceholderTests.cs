using System.Windows;

namespace Blocker.UI.Controls.Tests;

public sealed class SkeletonPlaceholderTests
{
    [Fact]
    public void Tiles_fill_the_width_and_height_in_the_steps_of_the_app_grid()
    {
        IReadOnlyList<SkeletonPlaceholder.Bone> bones = SkeletonPlaceholder.Layout(SkeletonShape.Tiles, new Size(360, 200));

        List<Rect> icons = bones.Where(b => b.IsIcon).Select(b => b.Bounds).ToList();
        Assert.Equal(8, icons.Count);
        Assert.Equal([26, 114, 202, 290], icons.Take(4).Select(r => r.X));
        Assert.All(bones, b => Assert.True(new Rect(0, 0, 360, 200).Contains(b.Bounds)));
    }

    [Fact]
    public void Rows_stack_down_the_list_and_their_text_bars_vary_in_length()
    {
        IReadOnlyList<SkeletonPlaceholder.Bone> bones = SkeletonPlaceholder.Layout(SkeletonShape.Rows, new Size(250, 130));

        List<Rect> icons = bones.Where(b => b.IsIcon).Select(b => b.Bounds).ToList();
        Assert.Equal(3, icons.Count);
        Assert.True(icons[1].Y > icons[0].Bottom);
        List<double> titleWidths = bones.Where(b => !b.IsIcon && b.Bounds.Height > 8).Select(b => b.Bounds.Width).ToList();
        Assert.True(titleWidths.Distinct().Count() > 1);
    }

    [Fact]
    public void The_shimmer_band_sweeps_from_beyond_the_left_edge_to_beyond_the_right_and_repeats()
    {
        double start = SkeletonPlaceholder.BandCenter(TimeSpan.Zero, 400);
        double middle = SkeletonPlaceholder.BandCenter(SkeletonPlaceholder.SweepPeriod * 0.35, 400);
        double again = SkeletonPlaceholder.BandCenter(SkeletonPlaceholder.SweepPeriod, 400);

        Assert.True(start < 0);
        Assert.Equal(200, middle, 6);
        Assert.Equal(start, again, 6);
        Assert.True(SkeletonPlaceholder.BandCenter(SkeletonPlaceholder.SweepPeriod * 0.99, 400) > 400);
    }
}
