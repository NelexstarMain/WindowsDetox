using Avalonia;
using Avalonia.Media;
using Blocker.UI.Controls.Rendering;
using Blocker.UI.Sdk;
using Vec3 = Blocker.UI.Controls.Rendering.SceneMath.Vec3;

namespace Blocker.UI.Controls.Tests;

public sealed class SceneMathTests
{
    private static readonly Color Grey = Color.FromRgb(200, 200, 200);

    // A unit tile top wound as the SDK documents: (-x,-z), (-x,+z), (+x,+z), (+x,-z).
    private static readonly Vec3[] Top = [new(0, 1, 0), new(0, 1, 1), new(1, 1, 1), new(1, 1, 0)];

    [Fact]
    public void A_top_face_is_visible_and_the_brightest_side()
    {
        Assert.True(SceneMath.TryShade(Top, Grey, out Color top));
        Assert.True(SceneMath.TryShade([new(0, 0, 1), new(1, 0, 1), new(1, 1, 1), new(0, 1, 1)], Grey, out Color front));   // normal +z
        Assert.True(SceneMath.TryShade([new(1, 0, 0), new(1, 1, 0), new(1, 1, 1), new(1, 0, 1)], Grey, out Color right));   // normal +x

        Assert.True(top.R > front.R && front.R > right.R);
    }

    [Fact]
    public void A_face_wound_the_other_way_is_culled() =>
        Assert.False(SceneMath.TryShade([.. Top.Reverse()], Grey, out _));

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void TileAt_inverts_the_tile_outline_for_every_quarter_turn(int turns)
    {
        for (int row = 0; row < 3; row++)
        {
            for (int column = 0; column < 5; column++)
            {
                Point[] outline = SceneMath.TileOutline(5, 3, turns * 90, column, row);
                var centre = new Point(outline.Average(p => p.X), outline.Average(p => p.Y));

                Assert.Equal((column, row), SceneMath.TileAt(5, 3, turns * 90, centre));
            }
        }
    }

    [Theory]
    [InlineData(37)]
    [InlineData(213)]
    public void TileAt_inverts_the_tile_outline_between_quarter_turns(double yaw)
    {
        for (int row = 0; row < 3; row++)
        {
            for (int column = 0; column < 5; column++)
            {
                Point[] outline = SceneMath.TileOutline(5, 3, yaw, column, row);
                var centre = new Point(outline.Average(p => p.X), outline.Average(p => p.Y));

                Assert.Equal((column, row), SceneMath.TileAt(5, 3, yaw, centre));
            }
        }
    }

    [Fact]
    public void Items_are_drawn_back_to_front_at_45_degrees()
    {
        var cube = new UiSceneModel("m", [new UiSceneFace([-0.3, 0.5, -0.3, -0.3, 0.5, 0.3, 0.3, 0.5, 0.3, 0.3, 0.5, -0.3], "#336633")]);
        var scene = new UiScene("s", 4, 4, [cube], [new UiSceneItem("near", "m", 3, 1), new UiSceneItem("far", "m", 0, 2)], ShowGround: false);

        string?[] order = [.. SceneMath.Project(scene, 45).Polygons.Select(p => p.ItemId)];

        Assert.Equal(["far", "near"], order);
    }

    [Fact]
    public void A_rotatable_scene_keeps_the_same_bounds_at_every_yaw()
    {
        var scene = new UiScene("s", 5, 3, [], []);

        Rect reference = SceneMath.Project(scene, 0).Bounds;

        Assert.Equal(reference, SceneMath.Project(scene, 37).Bounds);
        Assert.Equal(reference, SceneMath.Project(scene, 213).Bounds);
    }

    [Fact]
    public void TileAt_outside_the_grid_is_null() =>
        Assert.Null(SceneMath.TileAt(4, 4, 0, new Point(0, -50)));

    [Fact]
    public void Items_are_drawn_back_to_front()
    {
        var cube = new UiSceneModel("m", [new UiSceneFace([-0.3, 0.5, -0.3, -0.3, 0.5, 0.3, 0.3, 0.5, 0.3, 0.3, 0.5, -0.3], "#336633")]);
        var scene = new UiScene("s", 3, 3, [cube], [new UiSceneItem("front", "m", 2, 2), new UiSceneItem("back", "m", 0, 0)], ShowGround: false);

        string?[] order = [.. SceneMath.Project(scene, 0).Polygons.Select(p => p.ItemId)];

        Assert.Equal(["back", "front"], order);
        Assert.Equal(["front", "back"], SceneMath.Project(scene, 180).Polygons.Select(p => p.ItemId));
    }

    [Fact]
    public void Ground_draws_tiles_textured_sides_and_no_shadows_without_items()
    {
        var scene = new UiScene("s", 2, 3, [], []);

        SceneProjection projection = SceneMath.Project(scene, 0);

        // Six tiles plus two visible sides of three bands each, then grass tufts and pebbles.
        Assert.True(projection.Polygons.Count > (2 * 3) + (2 * 3));
        Assert.All(projection.Polygons, p => Assert.Null(p.ItemId));
        Assert.Empty(projection.Shadows);
        Assert.True(projection.Bounds.Width > 0 && projection.Bounds.Height > 0);
    }

    [Fact]
    public void Each_standing_item_casts_one_shadow_and_the_same_texture_every_time()
    {
        var cube = new UiSceneModel("m", [new UiSceneFace([-0.3, 0.5, -0.3, -0.3, 0.5, 0.3, 0.3, 0.5, 0.3, 0.3, 0.5, -0.3], "#336633")]);
        var scene = new UiScene("s", 3, 3, [cube], [new UiSceneItem("a", "m", 0, 0), new UiSceneItem("b", "m", 2, 1)]);

        SceneProjection first = SceneMath.Project(scene, 90);

        Assert.Equal(2, first.Shadows.Count);
        Assert.Equal(first.Polygons.Select(p => p.Fill), SceneMath.Project(scene, 90).Polygons.Select(p => p.Fill));
    }
    private static readonly UiSceneModel Pillar = new("pillar", [new UiSceneFace([-0.1, 1, -0.1, -0.1, 1, 0.1, 0.1, 1, 0.1, 0.1, 1, -0.1], "#336633")]);

    private static (int Column, int Row)? TileUnder(Point[] polygon, double yaw) =>
        SceneMath.TileAt(5, 5, yaw, new Point(polygon.Average(p => p.X), polygon.Average(p => p.Y)));

    [Theory]
    [InlineData(0)]
    [InlineData(90)]
    [InlineData(200)]
    public void A_sun_throws_shadows_away_from_it_onto_the_same_tiles_at_every_yaw(double yaw)
    {
        var scene = new UiScene("s", 5, 5, [Pillar], [new UiSceneItem("p", "pillar", 2, 2)]) { Sun = new UiSceneSun(0, 45) };

        Point[] cast = Assert.Single(SceneMath.Project(scene, yaw).CastShadows);

        Assert.Equal((1, 2), TileUnder(cast, yaw));
    }

    [Fact]
    public void Moving_the_sun_moves_the_shadow()
    {
        var scene = new UiScene("s", 5, 5, [Pillar], [new UiSceneItem("p", "pillar", 2, 2)]) { Sun = new UiSceneSun(90, 45) };

        Assert.Equal((2, 1), TileUnder(Assert.Single(SceneMath.Project(scene, 0).CastShadows), 0));
    }

    [Fact]
    public void Items_that_cast_no_shadow_leave_the_ground_clear()
    {
        var scene = new UiScene("s", 5, 5, [Pillar], [new UiSceneItem("p", "pillar", 2, 2) { CastsShadow = false }]) { Sun = new UiSceneSun(0, 45) };

        SceneProjection projection = SceneMath.Project(scene, 0);

        Assert.Empty(projection.CastShadows);
        Assert.Empty(projection.Shadows);
        Assert.NotEmpty(projection.Polygons);
    }
    [Fact]
    public void A_translucent_face_is_drawn_see_through_and_an_opaque_one_solid()
    {
        UiSceneFace top = Pillar.Faces[0];
        var cloud = new UiSceneModel("cloud", [top with { Transparency = 0.6 }]);
        var scene = new UiScene("s", 2, 1, [cloud, Pillar], [new UiSceneItem("c", "cloud", 0, 0), new UiSceneItem("p", "pillar", 1, 0)]);

        SceneProjection projection = SceneMath.Project(scene, 0);

        Assert.Equal(0.4, Assert.Single(projection.Polygons, p => p.ItemId == "c").Opacity, 3);
        Assert.Equal(1, Assert.Single(projection.Polygons, p => p.ItemId == "p").Opacity);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(37)]
    [InlineData(90)]
    [InlineData(200)]
    public void A_keyboard_step_moves_to_the_neighbour_shown_in_that_direction(double yaw)
    {
        (int Column, int Row) start = (2, 2);
        Point from = Centre(SceneMath.TileOutline(5, 5, yaw, start.Column, start.Row));
        foreach (Vector direction in new Vector[] { new(0, -1), new(0, 1), new(-1, 0), new(1, 0) })
        {
            (int Column, int Row) next = SceneMath.StepTile(5, 5, yaw, start, direction);
            Point to = Centre(SceneMath.TileOutline(5, 5, yaw, next.Column, next.Row));

            Assert.Equal(1, Math.Abs(next.Column - start.Column) + Math.Abs(next.Row - start.Row));
            Point travel = to - from;
            Assert.True((travel.X * direction.X) + (travel.Y * direction.Y) > 0);
        }
    }

    [Fact]
    public void A_keyboard_step_stays_on_the_grid_at_its_edge()
    {
        foreach (Vector direction in new Vector[] { new(0, -1), new(0, 1), new(-1, 0), new(1, 0) })
        {
            (int Column, int Row) next = SceneMath.StepTile(1, 1, 0, (0, 0), direction);

            Assert.Equal((0, 0), next);
        }
    }

    private static Point Centre(Point[] outline) =>
        new(outline.Average(p => p.X), outline.Average(p => p.Y));
}
