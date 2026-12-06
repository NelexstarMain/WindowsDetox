using Blocker.UI.Controls.Rendering;
using Blocker.UI.Sdk;

namespace Blocker.UI.Controls.Tests;

public sealed class SceneMotionTests
{
    private static readonly TimeSpan Glide = TimeSpan.FromMilliseconds(900);

    [Fact]
    public void Centroid_adds_the_model_middle_to_the_tile_centre()
    {
        var model = new UiSceneModel("m", [new UiSceneFace([0.2, 0, 0.4, 0.4, 1, 0.4, 0.3, 0, 0.1], "#112233")]);
        var item = new UiSceneItem("a", "m", 2, 3);

        (double x, double z) = SceneMotion.Centroid(item, model);

        Assert.Equal(2.5 + (0.3 * SceneMath.ItemScale), x, 6);
        Assert.Equal(3.5 + (0.3 * SceneMath.ItemScale), z, 6);
    }

    [Fact]
    public void A_small_jump_starts_a_glide_from_the_old_position()
    {
        (double X, double Z)? offset = SceneMotion.GlideOffset((1, 1), (1.5, 1));

        Assert.Equal(-0.5, offset!.Value.X, 6);
        Assert.Equal(0, offset.Value.Z, 6);
    }

    [Theory]
    [InlineData(1.6, 0)]
    [InlineData(3, 4)]
    public void A_jump_larger_than_one_and_a_half_tiles_snaps(double dx, double dz) =>
        Assert.Null(SceneMotion.GlideOffset((0, 0), (dx, dz)));

    [Fact]
    public void No_movement_needs_no_glide() =>
        Assert.Null(SceneMotion.GlideOffset((2, 2), (2, 2)));

    [Fact]
    public void The_glide_offset_decays_to_zero_with_a_sine_in_out()
    {
        (double X, double Z) start = SceneMotion.Decayed((1, -2), TimeSpan.Zero, Glide);
        (double X, double Z) half = SceneMotion.Decayed((1, -2), TimeSpan.FromMilliseconds(450), Glide);
        (double X, double Z) end = SceneMotion.Decayed((1, -2), Glide, Glide);

        Assert.Equal((1, -2), start);
        Assert.Equal(0.5, half.X, 6);
        Assert.Equal(-1, half.Z, 6);
        Assert.Equal((0, 0), end);
    }

    [Fact]
    public void Hover_rises_in_120_ms_and_falls_in_160_ms()
    {
        Assert.Equal(0.5, SceneMotion.HoverStep(0, true, TimeSpan.FromMilliseconds(60)), 6);
        Assert.Equal(1, SceneMotion.HoverStep(0.9, true, TimeSpan.FromMilliseconds(120)), 6);
        Assert.Equal(0.5, SceneMotion.HoverStep(1, false, TimeSpan.FromMilliseconds(80)), 6);
        Assert.Equal(0, SceneMotion.HoverStep(0.1, false, TimeSpan.FromMilliseconds(160)), 6);
    }

    [Fact]
    public void Release_velocity_uses_only_the_last_80_ms_of_the_drag()
    {
        (TimeSpan, double)[] samples =
        [
            (TimeSpan.FromMilliseconds(0), 0),
            (TimeSpan.FromMilliseconds(110), 500),
            (TimeSpan.FromMilliseconds(140), 510),
            (TimeSpan.FromMilliseconds(180), 520),
        ];

        double velocity = SceneMotion.ReleaseVelocity(samples, TimeSpan.FromMilliseconds(180));

        Assert.Equal(-SceneCamera.DegreesPerPixel * 20 / 0.07, velocity, 6);
    }

    [Fact]
    public void A_drag_that_stopped_before_release_has_no_velocity()
    {
        (TimeSpan, double)[] samples = [(TimeSpan.FromMilliseconds(0), 0), (TimeSpan.FromMilliseconds(50), 100)];

        Assert.Equal(0, SceneMotion.ReleaseVelocity(samples, TimeSpan.FromMilliseconds(300)));
    }

    [Fact]
    public void Inertia_decays_exponentially_and_covers_velocity_times_tau_in_total()
    {
        TimeSpan step = TimeSpan.FromMilliseconds(1);
        double velocity = 300;
        double travelled = 0;
        for (int i = 0; i < 2000; i++)
        {
            (double advance, velocity) = SceneMotion.Inertia(velocity, step);
            travelled += advance;
        }

        Assert.Equal(300 * 0.12, travelled, 1);
        Assert.True(SceneMotion.IsResting(velocity));
    }

    [Theory]
    [InlineData(90, 320)]
    [InlineData(180, 320)]
    [InlineData(45, 200)]
    [InlineData(20, 200)]
    [InlineData(70, 248.888888)]
    public void A_turn_leg_lasts_in_proportion_to_its_angle(double degrees, double milliseconds) =>
        Assert.Equal(milliseconds, SceneMotion.TurnDuration(degrees).TotalMilliseconds, 3);

    [Fact]
    public void A_moved_item_glides_from_where_it_was_last_drawn()
    {
        var before = new Dictionary<string, SceneMotion.Glide> { ["a"] = new(1, 1, 0, 0, TimeSpan.Zero) };
        var centres = new Dictionary<string, (double X, double Z)> { ["a"] = (1.5, 1) };

        SceneMotion.Glide glide = SceneMotion.Reconcile(before, centres, TimeSpan.FromSeconds(5), animate: true)["a"];

        Assert.Equal(-0.5, glide.OffsetX, 6);
        Assert.Equal(TimeSpan.FromSeconds(5), glide.Start);
    }

    [Fact]
    public void A_glide_in_progress_is_continued_when_a_new_scene_changes_nothing()
    {
        var running = new SceneMotion.Glide(2, 2, -1, 0, TimeSpan.Zero);
        var centres = new Dictionary<string, (double X, double Z)> { ["a"] = (2, 2) };

        SceneMotion.Glide glide = SceneMotion.Reconcile(new Dictionary<string, SceneMotion.Glide> { ["a"] = running }, centres, TimeSpan.FromMilliseconds(300), animate: true)["a"];

        Assert.Equal(running, glide);
    }

    [Fact]
    public void A_new_move_during_a_glide_starts_from_the_position_shown()
    {
        var running = new SceneMotion.Glide(2, 2, -1, 0, TimeSpan.Zero);
        var centres = new Dictionary<string, (double X, double Z)> { ["a"] = (3, 2) };

        SceneMotion.Glide glide = SceneMotion.Reconcile(new Dictionary<string, SceneMotion.Glide> { ["a"] = running }, centres, TimeSpan.FromMilliseconds(450), animate: true)["a"];

        Assert.Equal(-1.5, glide.OffsetX, 6);
    }

    [Fact]
    public void New_items_and_disabled_motion_do_not_glide()
    {
        var before = new Dictionary<string, SceneMotion.Glide> { ["a"] = new(1, 1, 0, 0, TimeSpan.Zero) };
        var centres = new Dictionary<string, (double X, double Z)> { ["a"] = (1.5, 1), ["b"] = (4, 4) };

        Dictionary<string, SceneMotion.Glide> still = SceneMotion.Reconcile(before, centres, TimeSpan.FromSeconds(1), animate: false);
        Dictionary<string, SceneMotion.Glide> fresh = SceneMotion.Reconcile(before, centres, TimeSpan.FromSeconds(1), animate: true);

        Assert.Equal(0, still["a"].OffsetX);
        Assert.Equal(0, fresh["b"].OffsetX);
    }
}
