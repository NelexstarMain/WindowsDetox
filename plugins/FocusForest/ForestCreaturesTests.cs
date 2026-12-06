// Tests of the Focus Forest creature models: the key set, validation inside a scene, face and footprint budgets, animation frames and colours.

using Blocker.UI.Sdk;
using Xunit;

namespace FocusForest.Tests;

/// <summary>Tests of <see cref="ForestCreatures"/>.</summary>
public sealed class ForestCreaturesTests
{
    private static readonly string[] KeeperActivities =
        ["walk", "idle", "chop", "water", "plant", "carry", "sit", "read", "eat", "sleep", "stretch", "wave", "fish", "sweep", "feed", "inspect", "gather"];

    private static readonly Dictionary<string, string[]> AnimalActivities = new()
    {
        ["hare"] = ["idle", "hop", "eat", "alert", "sleep"],
        ["squirrel"] = ["idle", "run", "eat", "sleep"],
        ["hedgehog"] = ["walk", "sniff", "curl"],
        ["deer"] = ["walk", "graze", "alert", "rest"],
    };

    private static IEnumerable<(string Kind, string Activity)> Activities() =>
        KeeperActivities.Select(a => ("keeper", a)).Concat(AnimalActivities.SelectMany(kv => kv.Value.Select(a => (kv.Key, a))));

    private static readonly string[] HutKeys = ["hut-day-a", "hut-night-a"];

    private static string[] ExpectedKeys() => [.. Activities().SelectMany(x => "abcdef".Select(frame => $"{x.Kind}-{x.Activity}-{frame}")), .. HutKeys];

    private static Vec[] Points(UiSceneFace face) =>
        [.. Enumerable.Range(0, face.Points.Count / 3).Select(i => new Vec(face.Points[3 * i], face.Points[(3 * i) + 1], face.Points[(3 * i) + 2]))];

    private static string Signature(UiSceneModel model) =>
        string.Join(';', model.Faces.Select(f => f.Color + ":" + string.Join(',', f.Points)));

    private static bool IsOrange(string hex)
    {
        double r = Convert.ToInt32(hex.Substring(1, 2), 16) / 255.0, g = Convert.ToInt32(hex.Substring(3, 2), 16) / 255.0, b = Convert.ToInt32(hex.Substring(5, 2), 16) / 255.0;
        double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b)), delta = max - min;
        if (delta < 1e-9 || max < 1e-9)
        {
            return false;
        }

        double hue = 60 * (max == r ? ((((g - b) / delta) % 6) + 6) % 6 : max == g ? ((b - r) / delta) + 2 : ((r - g) / delta) + 4);
        return hue is >= 15 and <= 45 && delta / max >= 0.6 && max >= 0.7;
    }

    [Fact]
    public void Keys_are_exactly_the_two_hundred_creature_models()
    {
        Assert.Equal(200, ExpectedKeys().Length);
        Assert.Equal(ExpectedKeys().Order(StringComparer.Ordinal), ForestCreatures.Keys.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Every_model_carries_its_key_and_is_cached()
    {
        foreach (string key in ForestCreatures.Keys)
        {
            UiSceneModel model = ForestCreatures.For(key);
            Assert.Equal(key, model.Key);
            Assert.Same(model, ForestCreatures.For(key));
        }
    }

    [Fact]
    public void Models_pass_the_scene_validator_in_scenes_within_the_limits()
    {
        List<UiNode> scenes = [];
        foreach (string[] group in ForestCreatures.Keys.GroupBy(k => k.Split('-')[0]).SelectMany(g => g.Chunk(20)))
        {
            UiSceneModel[] models = [.. group.Select(ForestCreatures.For)];
            UiSceneItem[] items = [.. models.Select((m, i) => new UiSceneItem("item-" + m.Key, m.Key, i, 0))];
            scenes.Add(new UiScene("scene-" + scenes.Count, models.Length, 1, models, items));
        }

        UiValidationResult result = UiTreeValidator.Validate(Ui.Page("Creatures", [.. scenes]));

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Errors));
    }

    [Fact]
    public void Face_budgets_hold_and_every_face_is_a_proper_polygon()
    {
        foreach (string key in ForestCreatures.Keys)
        {
            UiSceneModel model = ForestCreatures.For(key);
            int limit = key.StartsWith("hut-", StringComparison.Ordinal) ? 220 : key.StartsWith("keeper-", StringComparison.Ordinal) ? 160 : 100;
            Assert.True(model.Faces.Count is >= 12 && model.Faces.Count <= limit, $"{key} has {model.Faces.Count} faces (limit {limit}).");
            foreach (UiSceneFace face in model.Faces)
            {
                Vec[] points = Points(face);
                Assert.InRange(points.Length, 3, 16);
                Assert.True(Mesh.Normal(points).Length > 1e-7, $"{key} has a degenerate face.");
            }
        }
    }

    [Fact]
    public void Creatures_stay_within_the_footprint_and_stand_on_the_ground()
    {
        foreach (string key in ForestCreatures.Keys)
        {
            Vec[] all = [.. ForestCreatures.For(key).Faces.SelectMany(Points)];
            Assert.True(all.All(p => Math.Abs(p.X) <= 0.45 && Math.Abs(p.Z) <= 0.45), $"{key} leaves its footprint: x {all.Min(p => p.X)}..{all.Max(p => p.X)}, z {all.Min(p => p.Z)}..{all.Max(p => p.Z)}.");
            Assert.True(all.All(p => p.Y >= -0.001), $"{key} sinks below the ground.");
            Assert.True(all.Min(p => p.Y) <= 0.05, $"{key} floats above the ground.");
        }
    }

    [Fact]
    public void Creatures_have_the_sizes_of_their_kind()
    {
        double Height(string key) => ForestCreatures.For(key).Faces.SelectMany(Points).Max(p => p.Y);

        Assert.InRange(Height("keeper-idle-a"), 0.65, 0.95);
        Assert.InRange(Height("hare-idle-a"), 0.18, 0.4);
        Assert.InRange(Height("squirrel-idle-a"), 0.15, 0.35);
        Assert.InRange(Height("hedgehog-walk-a"), 0.08, 0.2);
        Assert.InRange(Height("deer-alert-a"), 0.5, 0.85);
        Assert.InRange(Height("hut-day-a"), 0.9, 1.4);
        Assert.InRange(Height("hut-night-a"), 0.9, 1.4);
    }

    [Fact]
    public void The_two_frames_of_every_creature_activity_differ()
    {
        foreach ((string kind, string activity) in Activities())
        {
            Assert.NotEqual(Signature(ForestCreatures.For($"{kind}-{activity}-a")), Signature(ForestCreatures.For($"{kind}-{activity}-b")));
        }
    }

    [Fact]
    public void The_hut_has_no_second_frame()
    {
        Assert.DoesNotContain("hut-day-b", ForestCreatures.Keys);
        Assert.DoesNotContain("hut-night-b", ForestCreatures.Keys);
    }

    [Fact]
    public void Only_the_night_hut_has_a_lit_window_and_smoke()
    {
        UiSceneModel day = ForestCreatures.For("hut-day-a");
        UiSceneModel night = ForestCreatures.For("hut-night-a");

        Assert.DoesNotContain(day.Faces, f => f.Color == "#FFF0A8");
        Assert.Contains(night.Faces, f => f.Color == "#FFF0A8");
        Assert.True(night.Faces.SelectMany(Points).Max(p => p.Y) > day.Faces.SelectMany(Points).Max(p => p.Y) + 0.2);
    }

    [Fact]
    public void The_hut_door_faces_plus_x()
    {
        foreach (string key in HutKeys)
        {
            Vec[] all = [.. ForestCreatures.For(key).Faces.SelectMany(Points)];
            Assert.True(all.Max(p => p.X) >= 0.34, $"{key} has nothing at its +x side.");
        }
    }

    [Fact]
    public void A_creature_placed_at_the_tile_centre_facing_plus_x_is_its_model()
    {
        Assert.Same(ForestCreatures.For("hare-hop-a"), ForestCreatures.Placed("hare-hop-a", 0, 0, 0));
    }

    [Fact]
    public void A_placed_creature_is_moved_within_its_tile_and_turned_to_any_heading()
    {
        Vec[] model = [.. ForestCreatures.For("deer-walk-a").Faces.SelectMany(Points)];
        UiSceneModel placed = ForestCreatures.Placed("deer-walk-a", 0.3, -0.2, 90);
        Vec[] moved = [.. placed.Faces.SelectMany(Points)];

        Assert.NotEqual("deer-walk-a", placed.Key);
        Assert.Equal(ForestCreatures.For("deer-walk-a").Faces.Count, placed.Faces.Count);
        Assert.Equal(model.Max(p => p.X), moved.Max(p => p.Z) + 0.2, 2);
        Assert.Equal(-model.Min(p => p.Z), moved.Max(p => p.X) - 0.3, 2);
        Assert.Equal(model.Max(p => p.Y), moved.Max(p => p.Y), 6);
    }

    [Fact]
    public void Placements_that_differ_by_less_than_a_step_share_one_model()
    {
        Assert.Same(ForestCreatures.Placed("keeper-walk-b", 0.301, 0.199, 44), ForestCreatures.Placed("keeper-walk-b", 0.299, 0.201, 46));
    }

    [Fact]
    public void Placed_creatures_stay_valid_and_inside_the_model_limits_at_the_tile_edge()
    {
        UiSceneModel[] models = [.. ForestCreatures.Keys.Where(k => !k.StartsWith("hut", StringComparison.Ordinal)).Take(20).Select(k => ForestCreatures.Placed(k, 0.5, -0.5, 135))];
        UiSceneItem[] items = [.. models.Select((m, i) => new UiSceneItem("item-" + i, m.Key, i, 0))];

        UiValidationResult result = UiTreeValidator.Validate(Ui.Page("Placed", new UiScene("placed", models.Length, 1, models, items)));

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Errors));
        Assert.All(ForestCreatures.Keys.Select(k => ForestCreatures.Placed(k, -0.5, 0.5, 222)).SelectMany(m => m.Faces).SelectMany(Points), p =>
        {
            Assert.InRange(p.X, -1, 1);
            Assert.InRange(p.Z, -1, 1);
        });
    }

    [Fact]
    public void Creatures_face_plus_x()
    {
        foreach (string key in ForestCreatures.Keys.Where(k => k.EndsWith("-a", StringComparison.Ordinal) && !k.Contains("sleep") && !k.Contains("curl")))
        {
            Vec[] all = [.. ForestCreatures.For(key).Faces.SelectMany(Points)];
            Assert.True(all.Max(p => p.X) > 0.08, $"{key} does not reach towards +x.");
        }
    }

    [Fact]
    public void No_creature_uses_orange()
    {
        foreach (string key in ForestCreatures.Keys)
        {
            Assert.DoesNotContain(ForestCreatures.For(key).Faces, f => IsOrange(f.Color));
        }
    }

    [Fact]
    public void An_unknown_key_throws()
    {
        Assert.Throws<ArgumentException>(() => ForestCreatures.For("keeper-dance-a"));
        Assert.Throws<ArgumentException>(() => ForestCreatures.For("dragon-idle-a"));
    }

    [Fact]
    public void Every_creature_activity_has_six_frames_with_in_between_poses()
    {
        foreach ((string kind, string activity) in Activities())
        {
            int distinct = "abcdef".Select(frame => Signature(ForestCreatures.For($"{kind}-{activity}-{frame}"))).Distinct().Count();
            Assert.True(distinct >= 3, $"{kind}-{activity} has only {distinct} different frames.");
        }

        Assert.Equal(6, "abcdef".Select(frame => Signature(ForestCreatures.For($"keeper-walk-{frame}"))).Distinct().Count());
    }

    [Fact]
    public void Building_scenes_while_a_creature_walks_does_not_grow_the_size_cache()
    {
        ForestView view = new(0, "oak", new HashSet<string>(), new Dictionary<string, int>(), 8, [], null, null);
        ForestSceneBuilder.Build(view, "s", 400, false, null, creatures: [Walker(0)]);
        int before = ForestSceneBuilder.CachedModelSizeCount;

        for (int step = 1; step < 300; step++)
        {
            ForestSceneBuilder.Build(view, "s", 400, false, null, creatures: [Walker(step)]);
        }

        Assert.Equal(before, ForestSceneBuilder.CachedModelSizeCount);
    }

    [Fact]
    public void The_size_counted_for_a_placed_creature_is_never_below_its_real_size()
    {
        foreach (string key in ForestCreatures.Keys.Where(k => !k.StartsWith("hut", StringComparison.Ordinal)))
        {
            UiSceneModel placed = ForestCreatures.Placed(key, -0.37, 0.41, 137);
            int real = UiJson.Serialize(new UiScene("m", 1, 1, [placed], [])).Length;
            Assert.True(ForestSceneBuilder.SizeOf(placed) >= real, key);
        }
    }

    private static ForestCreature Walker(int step) =>
        new("hare-1", ForestCreatureKind.Hare, "hop", 3, 3, 0, 'a') { X = 3 + ((step % 17) - 8) / 20.0, Z = 3 + ((step % 13) - 6) / 20.0, Heading = step * 7 };
}
