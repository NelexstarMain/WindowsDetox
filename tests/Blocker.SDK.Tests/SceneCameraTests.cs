using Blocker.UI.Controls.Rendering;

namespace Blocker.SDK.Tests;

public sealed class SceneCameraTests
{
    private const double Tolerance = 1e-9;

    [Theory]
    [InlineData(0)]
    [InlineData(37)]
    [InlineData(90)]
    [InlineData(213)]
    public void Projecting_a_ground_point_and_unprojecting_it_returns_the_same_point(double yaw)
    {
        foreach ((double x, double z) in new[] { (0.0, 0.0), (4.25, 0.5), (1.1, 2.9), (5.0, 3.0), (2.5, 1.5) })
        {
            (double sx, double sy) = SceneCamera.WorldToScreen(5, 3, yaw, x, 0, z);
            (double rx, double rz) = SceneCamera.ScreenToGround(5, 3, yaw, sx, sy);

            Assert.Equal(x, rx, Tolerance);
            Assert.Equal(z, rz, Tolerance);
        }
    }

    [Fact]
    public void A_quarter_turn_matches_the_exact_quarter_turn_projection()
    {
        (double sx, double sy) = SceneCamera.WorldToScreen(4, 4, 90, 4, 0, 2);

        Assert.Equal(-2 * SceneCamera.Cos30, sx, 1e-12);
        Assert.Equal(1.0, sy, 1e-12);
    }

    [Theory]
    [InlineData(37)]
    [InlineData(213)]
    public void The_tile_under_a_point_is_found_at_a_yaw_between_quarter_turns(double yaw)
    {
        for (int row = 0; row < 3; row++)
        {
            for (int column = 0; column < 5; column++)
            {
                foreach ((double fx, double fz) in new[] { (0.5, 0.5), (0.1, 0.9), (0.85, 0.15) })
                {
                    (double sx, double sy) = SceneCamera.WorldToScreen(5, 3, yaw, column + fx, 0, row + fz);

                    Assert.Equal((column, row), SceneCamera.TileAt(5, 3, yaw, sx, sy));
                }
            }
        }
    }

    [Fact]
    public void A_point_beyond_the_grid_edge_is_no_tile_at_a_yaw_between_quarter_turns()
    {
        (double sx, double sy) = SceneCamera.WorldToScreen(5, 3, 37, 5.2, 0, 1.5);

        Assert.Null(SceneCamera.TileAt(5, 3, 37, sx, sy));
    }

    [Fact]
    public void At_45_degrees_depth_follows_the_column_and_ties_across_a_column()
    {
        Assert.True(SceneCamera.Depth(4, 4, 45, 2.5, 0.5) > SceneCamera.Depth(4, 4, 45, 1.5, 3.5));
        Assert.Equal(SceneCamera.Depth(4, 4, 45, 1.5, 0.5), SceneCamera.Depth(4, 4, 45, 1.5, 3.5), Tolerance);
    }

    [Fact]
    public void Depth_at_a_quarter_turn_matches_the_exact_turn()
    {
        Assert.True(SceneCamera.Depth(4, 4, 0, 3.5, 3.5) > SceneCamera.Depth(4, 4, 0, 0.5, 0.5));
        Assert.True(SceneCamera.Depth(4, 4, 180, 0.5, 0.5) > SceneCamera.Depth(4, 4, 180, 3.5, 3.5));
    }

    [Theory]
    [InlineData(-90, 270)]
    [InlineData(450, 90)]
    [InlineData(360, 0)]
    [InlineData(37, 37)]
    public void Yaw_is_normalized_into_a_full_turn(double yaw, double expected) =>
        Assert.Equal(expected, SceneCamera.Normalize(yaw), Tolerance);

    [Theory]
    [InlineData(37, true, 90)]
    [InlineData(37, false, 0)]
    [InlineData(90, true, 180)]
    [InlineData(90, false, 0)]
    [InlineData(0, false, 270)]
    [InlineData(270, true, 0)]
    [InlineData(213, true, 270)]
    [InlineData(213, false, 180)]
    public void A_turn_button_snaps_to_the_next_quarter_from_the_current_yaw(double yaw, bool counterClockwise, double expected) =>
        Assert.Equal(expected, SceneCamera.NextQuarter(yaw, counterClockwise), Tolerance);

    [Fact]
    public void Dragging_right_turns_the_near_side_right_and_wraps()
    {
        Assert.Equal(60, SceneCamera.Dragged(90, 60), Tolerance);
        Assert.Equal(330, SceneCamera.Dragged(10, 80), Tolerance);
        Assert.Equal(40, SceneCamera.Dragged(10, -60), Tolerance);
    }

    [Fact]
    public void The_ground_stays_inside_the_half_extent_at_every_yaw()
    {
        (double halfWidth, double halfHeight) = SceneCamera.GroundHalfExtent(5, 3);

        for (double yaw = 0; yaw < 360; yaw += 7)
        {
            foreach ((double x, double z) in new[] { (0.0, 0.0), (5.0, 0.0), (5.0, 3.0), (0.0, 3.0) })
            {
                (double sx, double sy) = SceneCamera.WorldToScreen(5, 3, yaw, x, 0, z);

                Assert.InRange(Math.Abs(sx), 0, halfWidth + Tolerance);
                Assert.InRange(Math.Abs(sy), 0, halfHeight + Tolerance);
            }
        }
    }

    [Fact]
    public void A_square_ground_half_extent_equals_its_unturned_extent()
    {
        (double halfWidth, double halfHeight) = SceneCamera.GroundHalfExtent(4, 4);

        Assert.Equal(4 * SceneCamera.Cos30, halfWidth, Tolerance);
        Assert.Equal(2.0, halfHeight, Tolerance);
    }

    [Theory]
    [InlineData(0, 0, false)]
    [InlineData(3, 2, false)]
    [InlineData(-3, -3, false)]
    [InlineData(5, 0, true)]
    [InlineData(-6, 1, true)]
    [InlineData(0, 8, true)]
    public void A_left_press_turns_the_view_only_once_it_moved_past_the_click_slop(double deltaX, double deltaY, bool turns)
    {
        Assert.Equal(turns, SceneCamera.IsTurnDrag(deltaX, deltaY));
    }

    [Theory]
    [InlineData(0, 90, 0.5, 45)]
    [InlineData(90, 0, 0.5, 45)]
    [InlineData(350, 10, 0.5, 0)]
    [InlineData(10, 350, 0.25, 5)]
    [InlineData(270, 0, 0.5, 315)]
    [InlineData(0, 270, 0.5, 315)]
    public void A_turn_takes_the_shorter_way_around(double from, double to, double progress, double expected)
    {
        Assert.Equal(expected, SceneCamera.Between(from, to, progress), Tolerance);
    }

    [Theory]
    [InlineData(0, 90)]
    [InlineData(350, 80)]
    [InlineData(180, 90)]
    public void A_turn_starts_at_its_origin_and_lands_exactly_on_its_target(double from, double to)
    {
        Assert.Equal(SceneCamera.Normalize(from), SceneCamera.Between(from, to, 0), Tolerance);
        Assert.Equal(to, SceneCamera.Between(from, to, 1));
    }
}
