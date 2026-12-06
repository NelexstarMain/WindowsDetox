// Tests of the living forest (ForestLife): who lives where, what they do at which hour, and the movement invariants.

using Xunit;

namespace FocusForest.Tests;

/// <summary>Deterministic tests of the keeper and the animals: explicit clock, UTC, views built by hand.</summary>
public sealed class ForestLifeTests
{
    private static readonly string[] KeeperActivities = ["walk", "idle", "chop", "water", "plant", "carry", "sit", "read", "eat", "sleep", "stretch", "wave", "fish", "sweep", "feed", "inspect", "gather", "indoors"];
    private static readonly string[] WorkActivities = ["walk", "idle", "chop", "water", "plant", "carry", "sweep", "feed", "inspect", "gather"];
    private static readonly string[] Movers = ["walk", "hop", "run", "carry"];

    private static readonly Dictionary<ForestCreatureKind, string[]> Allowed = new()
    {
        [ForestCreatureKind.Keeper] = KeeperActivities,
        [ForestCreatureKind.Hare] = ["idle", "hop", "eat", "alert", "sleep"],
        [ForestCreatureKind.Squirrel] = ["idle", "run", "eat", "sleep"],
        [ForestCreatureKind.Hedgehog] = ["walk", "sniff", "curl"],
        [ForestCreatureKind.Deer] = ["walk", "graze", "alert", "rest"],
        [ForestCreatureKind.Hut] = ["day", "night"],
    };

    private static DateTimeOffset At(int hour, int minute = 0) => new(2026, 1, 1, hour, minute, 0, TimeSpan.Zero);

    private static ForestObject Obj(string species, int column, int row, ForestStage stage = ForestStage.Mature) =>
        new() { Id = (row * 100) + column + 1, Species = species, Stage = (int)stage, Column = column, Row = row };

    private static ForestView View(int size, IEnumerable<ForestObject>? objects = null, IEnumerable<ForestPathTile>? paths = null) =>
        new(0, "oak", new HashSet<string>(), new Dictionary<string, int>(), size, [.. objects ?? []], null, null) { Paths = [.. paths ?? []] };

    private static List<ForestObject> Plants(int trees, int bushes, int size, ForestStage stage = ForestStage.Mature) =>
        [.. Enumerable.Range(0, trees + bushes).Select(i => Obj(i < trees ? "oak" : "bush", i % size, i / size, stage))];

    private static List<ForestObject> Busy(int size) =>
    [
        Obj("cabin", 1, 4), Obj("bench", 4, 5), Obj("pond", 6, 7), Obj("woodpile", 2, 8),
        .. Plants(10, 6, size),
        Obj("oak", 9, 9, ForestStage.Sapling), Obj("pine", 8, 6, ForestStage.Majestic), Obj("flowers", 7, 4),
    ];

    private static List<ForestCreature> Run(ForestLife life, ForestView view, DateTimeOffset start, int steps, List<IReadOnlyList<ForestCreature>>? history = null)
    {
        IReadOnlyList<ForestCreature> last = life.Update(view, start, TimeZoneInfo.Utc);
        history?.Add(last);
        for (int i = 1; i <= steps; i++)
        {
            last = life.Update(view, start + (ForestLife.Step * i), TimeZoneInfo.Utc);
            history?.Add(last);
        }

        return [.. last];
    }

    private static ForestCreature Keeper(IEnumerable<ForestCreature> all) => all.Single(c => c.Kind == ForestCreatureKind.Keeper);

    private static ForestCreature Hut(IEnumerable<ForestCreature> all) => all.Single(c => c.Kind == ForestCreatureKind.Hut);

    private static int Count(IEnumerable<ForestCreature> all, ForestCreatureKind kind) => all.Count(c => c.Kind == kind);

    private static int Distance(ForestCreature a, ForestCreature b) => Math.Abs(a.Column - b.Column) + Math.Abs(a.Row - b.Row);

    private static HashSet<(int, int)> Taken(ForestView view) =>
        [.. view.Objects.Select(o => (o.Column, o.Row)), .. view.Paths.Select(p => (p.Column, p.Row))];

    // ---- presence and invariants ---------------------------------------------------------------------------------

    [Theory]
    [InlineData(6)]
    [InlineData(4)]
    public void The_keeper_is_there_on_the_first_update_of_an_empty_forest(int size)
    {
        IReadOnlyList<ForestCreature> creatures = new ForestLife().Update(View(size), At(10), TimeZoneInfo.Utc);

        ForestCreature keeper = Keeper(creatures);
        Assert.Equal("keeper", keeper.Id);
        Assert.InRange(keeper.Column, 0, size - 1);
        Assert.InRange(keeper.Row, 0, size - 1);
    }

    [Fact]
    public void A_forest_without_free_tiles_has_no_creatures()
    {
        List<ForestObject> full = [.. Enumerable.Range(0, 9).Select(i => Obj("rock", i % 3, i / 3))];

        Assert.Empty(new ForestLife().Update(View(3, full), At(10), TimeZoneInfo.Utc));
    }

    [Theory]
    [InlineData(5)]
    [InlineData(10)]
    [InlineData(19)]
    [InlineData(23)]
    public void Creatures_keep_to_free_tiles_alone_and_move_at_most_one_tile_per_step(int hour)
    {
        ForestView view = View(12, Busy(12), [new ForestPathTile(3, 6, ForestPathShape.Single, 0), new ForestPathTile(3, 7, ForestPathShape.Single, 0), new ForestPathTile(5, 9, ForestPathShape.Single, 0)]);
        HashSet<(int, int)> taken = Taken(view);
        List<IReadOnlyList<ForestCreature>> history = [];

        Run(new ForestLife(3), view, At(hour), 500, history);

        for (int i = 0; i < history.Count; i++)
        {
            Assert.Equal(history[i].Count, history[i].Select(c => (c.Column, c.Row)).Distinct().Count());
            foreach (ForestCreature c in history[i])
            {
                Assert.DoesNotContain((c.Column, c.Row), taken);
                Assert.InRange(c.Column, 0, 11);
                Assert.InRange(c.Row, 0, 11);
                Assert.Contains(c.Activity, Allowed[c.Kind]);
                Assert.InRange(c.Rotation, 0, 3);
                if (i > 0)
                {
                    ForestCreature before = history[i - 1].Single(b => b.Id == c.Id);
                    int moved = Distance(before, c);
                    Assert.True(moved <= 1, $"{c.Id} moved {moved} tiles");
                    Assert.True(moved == 0 || Movers.Contains(c.Activity), $"{c.Id} moved while {c.Activity}");
                }
            }
        }
    }

    // ---- free movement -------------------------------------------------------------------------------------------

    private static ForestView FreeMovementView() =>
        View(12, Busy(12), [new ForestPathTile(3, 6, ForestPathShape.Single, 0), new ForestPathTile(3, 7, ForestPathShape.Single, 0), new ForestPathTile(5, 9, ForestPathShape.Single, 0)]);

    private static List<IReadOnlyList<ForestCreature>> FreeMovementHistory(int hour = 9, int steps = 600)
    {
        List<IReadOnlyList<ForestCreature>> history = [];
        Run(new ForestLife(3), FreeMovementView(), At(hour), steps, history);
        return history;
    }

    private static double TurnBetween(double from, double to) => Math.Abs((((to - from) % 360) + 540) % 360 - 180);

    private static double AngleTo(double fromX, double fromZ, double toX, double toZ) => Math.Atan2(toZ - fromZ, toX - fromX) * 180 / Math.PI;

    [Fact]
    public void Positions_stay_on_their_own_free_tile_and_hop_between_neighbours_over_600_steps()
    {
        ForestView view = FreeMovementView();
        HashSet<(int, int)> taken = Taken(view);
        List<IReadOnlyList<ForestCreature>> history = FreeMovementHistory();

        for (int i = 0; i < history.Count; i++)
        {
            Assert.Equal(history[i].Count, history[i].Select(c => (c.Column, c.Row)).Distinct().Count());
            foreach (ForestCreature c in history[i])
            {
                Assert.Equal((c.Column, c.Row), ((int)Math.Floor(c.X + 0.5), (int)Math.Floor(c.Z + 0.5)));
                Assert.InRange(c.X - c.Column, -0.4, 0.4);
                Assert.InRange(c.Z - c.Row, -0.4, 0.4);
                Assert.DoesNotContain((c.Column, c.Row), taken);
                Assert.InRange(c.Heading, 0, 359.999999);
                Assert.Equal(((int)Math.Round(c.Heading / 90)) % 4, c.Rotation);
                if (i > 0 && c.Kind != ForestCreatureKind.Hut)
                {
                    Assert.True(Distance(history[i - 1].Single(b => b.Id == c.Id), c) <= 1, $"{c.Id} jumped");
                }
            }
        }
    }

    [Fact]
    public void The_hut_stands_on_its_tile_centre_facing_its_door()
    {
        IReadOnlyList<ForestCreature> all = new ForestLife(3).Update(View(8, Plants(10, 6, 8)), At(10), TimeZoneInfo.Utc);

        ForestCreature hut = Hut(all);
        Assert.Equal((double)hut.Column, hut.X);
        Assert.Equal((double)hut.Row, hut.Z);
        Assert.Equal(hut.Rotation * 90.0, hut.Heading);
    }

    [Fact]
    public void Headings_take_any_value_and_turn_smoothly()
    {
        List<IReadOnlyList<ForestCreature>> history = FreeMovementHistory();
        int oblique = 0;

        for (int i = 1; i < history.Count; i++)
        {
            foreach (ForestCreature c in history[i].Where(c => c.Kind != ForestCreatureKind.Hut))
            {
                ForestCreature before = history[i - 1].Single(b => b.Id == c.Id);
                Assert.True(TurnBetween(before.Heading, c.Heading) <= 70.0001, $"{c.Id} turned {TurnBetween(before.Heading, c.Heading):F0} degrees");
                if (Math.Abs(c.Heading - (Math.Round(c.Heading / 90) * 90)) > 10)
                {
                    oblique++;
                }
            }
        }

        Assert.True(oblique > 200, $"only {oblique} oblique headings");
    }

    [Fact]
    public void Walkers_stand_between_tile_centres()
    {
        List<IReadOnlyList<ForestCreature>> history = FreeMovementHistory();

        IEnumerable<ForestCreature> walkers = history.SelectMany(h => h).Where(c => Movers.Contains(c.Activity));

        Assert.Contains(walkers, c => Math.Abs(c.X - Math.Round(c.X)) > 0.15);
        Assert.Contains(walkers, c => Math.Abs(c.Z - Math.Round(c.Z)) > 0.15);
    }

    [Fact]
    public void Walks_wander_sideways_off_the_straight_line_between_tile_centres()
    {
        List<IReadOnlyList<ForestCreature>> history = FreeMovementHistory();
        int sideways = 0;

        for (int i = 1; i < history.Count; i++)
        {
            foreach (ForestCreature c in history[i].Where(c => Movers.Contains(c.Activity)))
            {
                ForestCreature before = history[i - 1].Single(b => b.Id == c.Id);
                bool alongRow = c.Column != before.Column && c.Row == before.Row;
                bool alongColumn = c.Row != before.Row && c.Column == before.Column;
                if ((alongRow && Math.Abs(c.Z - c.Row) > 0.1) || (alongColumn && Math.Abs(c.X - c.Column) > 0.1))
                {
                    sideways++;
                }
            }
        }

        Assert.True(sideways >= 10, $"only {sideways} sideways steps");
    }

    [Fact]
    public void The_keeper_faces_the_tree_he_chops()
    {
        ForestView view = FreeMovementView();
        List<(double X, double Z)> trees = [.. view.Objects.Where(o => o.Species is "oak" or "pine" && o.Stage >= (int)ForestStage.Mature).Select(o => ((double)o.Column, (double)o.Row))];
        List<IReadOnlyList<ForestCreature>> history = FreeMovementHistory();
        int checkedSteps = 0;

        for (int i = 3; i < history.Count; i++)
        {
            if (Enumerable.Range(i - 3, 4).All(j => Keeper(history[j]).Activity == "chop"))
            {
                ForestCreature keeper = Keeper(history[i]);
                Assert.Contains(trees, t => Math.Sqrt(Math.Pow(t.X - keeper.X, 2) + Math.Pow(t.Z - keeper.Z, 2)) < 1.9 && TurnBetween(keeper.Heading, AngleTo(keeper.X, keeper.Z, t.X, t.Z)) <= 30);
                checkedSteps++;
            }
        }

        Assert.True(checkedSteps > 0, "the keeper never chopped for four steps");
    }

    [Fact]
    public void The_frame_alternates_while_an_activity_runs()
    {
        List<IReadOnlyList<ForestCreature>> history = [];
        Run(new ForestLife(), View(8, Busy(8)), At(23), 6, history);

        for (int i = 2; i < history.Count; i++)
        {
            ForestCreature before = history[i - 1].Single(c => c.Id == "hare-1");
            ForestCreature now = history[i].Single(c => c.Id == "hare-1");
            Assert.Equal("sleep", now.Activity);
            Assert.NotEqual(before.Frame, now.Frame);
        }
    }

    [Fact]
    public void Labels_name_the_creature_and_what_it_does()
    {
        ForestCreature chopping = new("keeper", ForestCreatureKind.Keeper, "chop", 0, 0, 0, 'a');
        ForestCreature eating = new("hare-1", ForestCreatureKind.Hare, "eat", 0, 0, 0, 'b');

        Assert.Equal("keeper-chop-a", chopping.ModelKey);
        Assert.Equal("Forest keeper · chopping wood", chopping.Label);
        Assert.Equal("Hare · eating", eating.Label);
    }

    // ---- the keeper's day ----------------------------------------------------------------------------------------

    [Fact]
    public void The_keeper_sleeps_inside_the_cabin_at_23_00_and_needs_no_hut_of_his_own()
    {
        ForestView view = View(8, [Obj("cabin", 3, 3)]);

        List<ForestCreature> end = Run(new ForestLife(), view, At(23), 20);

        ForestCreature keeper = Keeper(end);
        Assert.True(keeper.IsIndoors);
        Assert.Equal("Forest keeper · asleep at home", keeper.Label);
        Assert.Equal(1, Math.Abs(keeper.Column - 3) + Math.Abs(keeper.Row - 3));
        Assert.DoesNotContain(end, c => c.Kind == ForestCreatureKind.Hut);
    }

    [Fact]
    public void Without_a_cabin_the_keeper_lives_in_his_own_hut_from_the_first_update()
    {
        ForestView view = View(6, [Obj("oak", 2, 2)]);

        IReadOnlyList<ForestCreature> first = new ForestLife().Update(view, At(10), TimeZoneInfo.Utc);

        ForestCreature hut = Hut(first);
        Assert.Equal(("hut-day-a", "Keeper's hut"), (hut.ModelKey, hut.Label));
        Assert.DoesNotContain((hut.Column, hut.Row), Taken(view));
        Assert.Equal(1, Distance(hut, Keeper(first)));
    }

    [Fact]
    public void At_night_the_keeper_sleeps_inside_his_hut_and_its_window_is_lit()
    {
        ForestView view = View(10, Plants(8, 0, 10));
        ForestLife life = new(2);
        ForestCreature morning = Hut(Run(life, view, At(12, 30), 5));

        List<ForestCreature> night = Run(life, view, At(22), 90);

        ForestCreature keeper = Keeper(night);
        ForestCreature hut = Hut(night);
        Assert.True(keeper.IsIndoors);
        Assert.Equal((morning.Column, morning.Row), (hut.Column, hut.Row));
        Assert.Equal(("hut-night-a", "Keeper's hut · the keeper is asleep"), (hut.ModelKey, hut.Label));
        Assert.Equal(1, Distance(hut, keeper));
        Assert.Equal("stretch", Keeper(Run(life, view, At(6), 2)).Activity);
    }

    [Fact]
    public void The_keeper_walks_home_when_night_falls()
    {
        ForestView view = View(10, [Obj("cabin", 1, 1), .. Plants(8, 0, 10)]);
        ForestLife life = new(2);
        Run(life, view, At(12, 30), 5);

        List<ForestCreature> end = Run(life, view, At(22), 60);

        ForestCreature keeper = Keeper(end);
        Assert.True(keeper.IsIndoors);
        Assert.Equal(1, Math.Abs(keeper.Column - 1) + Math.Abs(keeper.Row - 1));
    }

    [Fact]
    public void The_keeper_works_at_09_00_in_a_forest_with_trees_paths_and_young_plants()
    {
        ForestView view = View(12, Busy(12), [new ForestPathTile(3, 6, ForestPathShape.Single, 0)]);
        List<IReadOnlyList<ForestCreature>> history = [];

        Run(new ForestLife(5), view, At(9), 300, history);

        string[] seen = [.. history.Select(h => Keeper(h).Activity).Distinct()];
        Assert.All(seen, a => Assert.Contains(a, WorkActivities));
        Assert.Contains("chop", seen);
    }

    [Fact]
    public void The_keeper_carries_logs_after_chopping()
    {
        List<IReadOnlyList<ForestCreature>> history = [];

        Run(new ForestLife(5), View(12, Busy(12)), At(9), 400, history);

        Assert.Contains(history, h => Keeper(h).Activity == "carry");
    }

    [Fact]
    public void The_keeper_eats_at_12_30_at_home_without_a_bench()
    {
        List<ForestCreature> end = Run(new ForestLife(), View(8, [Obj("cabin", 3, 3)]), At(12, 30), 8);

        Assert.Equal("eat", Keeper(end).Activity);
    }

    [Fact]
    public void The_keeper_eats_next_to_the_bench()
    {
        List<ForestCreature> end = Run(new ForestLife(), View(8, [Obj("cabin", 1, 1), Obj("bench", 6, 6)]), At(12, 30), 40);

        ForestCreature keeper = Keeper(end);
        Assert.Equal("eat", keeper.Activity);
        Assert.Equal(1, Math.Abs(keeper.Column - 6) + Math.Abs(keeper.Row - 6));
    }

    [Fact]
    public void Without_a_bench_the_keeper_eats_by_a_tree_stump()
    {
        List<ForestCreature> end = Run(new ForestLife(), View(8, [Obj("cabin", 1, 1), Obj("stump", 6, 6), Obj("rock", 6, 2)]), At(12, 30), 40);

        ForestCreature keeper = Keeper(end);
        Assert.Equal("eat", keeper.Activity);
        Assert.Equal(1, Math.Abs(keeper.Column - 6) + Math.Abs(keeper.Row - 6));
    }

    [Fact]
    public void Without_a_bench_the_keeper_sits_and_reads_by_a_rock_or_in_the_shade_of_a_tree()
    {
        List<IReadOnlyList<ForestCreature>> history = [];
        ForestView view = View(12, [Obj("rock", 3, 3), Obj("oak", 9, 9)]);

        Run(new ForestLife(4), view, At(17), 1500, history);

        List<ForestCreature> resting = [.. history.Select(Keeper).Where(k => k.Activity is "sit" or "read")];
        Assert.NotEmpty(resting);
        Assert.Contains(resting, k => Math.Abs(k.Column - 3) + Math.Abs(k.Row - 3) == 1);
        Assert.Contains(resting, k => Math.Abs(k.Column - 9) + Math.Abs(k.Row - 9) == 1);
    }

    [Fact]
    public void Without_a_woodpile_the_keeper_stacks_the_logs_by_the_cabin()
    {
        List<IReadOnlyList<ForestCreature>> history = [];
        ForestView view = View(12, [Obj("cabin", 1, 1), Obj("oak", 9, 9), Obj("pine", 10, 6, ForestStage.Majestic)]);

        Run(new ForestLife(5), view, At(9), 900, history);

        List<ForestCreature> keeper = [.. history.Select(Keeper)];
        int[] carryEnds = [.. Enumerable.Range(1, keeper.Count - 1).Where(i => keeper[i - 1].Activity == "carry" && keeper[i].Activity != "carry")];
        Assert.NotEmpty(carryEnds);
        Assert.All(carryEnds, i => Assert.Equal(1, Math.Abs(keeper[i - 1].Column - 1) + Math.Abs(keeper[i - 1].Row - 1)));
    }

    [Fact]
    public void A_forest_without_any_decoration_still_gives_the_keeper_a_full_day()
    {
        List<IReadOnlyList<ForestCreature>> history = [];
        ForestView view = View(10, [.. Plants(8, 4, 10), Obj("birch", 7, 7, ForestStage.Sapling)], [new ForestPathTile(5, 5, ForestPathShape.Straight, 0)]);

        var life = new ForestLife(3);
        foreach ((int hour, int steps) in new[] { (5, 60), (6, 30), (9, 600), (12, 60), (14, 600), (17, 900), (23, 60) })
        {
            Run(life, view, At(hour), steps, history);
        }

        string[] done = [.. history.Select(Keeper).Select(k => k.Activity).Distinct()];
        Assert.Superset(new HashSet<string>(["indoors", "stretch", "eat", "sit", "read", "chop", "water", "carry", "sweep"]), new HashSet<string>(done));
        Assert.DoesNotContain("fish", done);
    }

    [Fact]
    public void The_keeper_never_fishes_without_a_pond()
    {
        List<IReadOnlyList<ForestCreature>> history = [];

        Run(new ForestLife(4), View(12, Busy(12).Where(o => o.Species != "pond")), At(18), 800, history);

        Assert.DoesNotContain(history, h => Keeper(h).Activity == "fish");
        Assert.Contains(history, h => Keeper(h).Activity == "sit");
    }

    [Fact]
    public void The_keeper_fishes_next_to_the_pond()
    {
        List<IReadOnlyList<ForestCreature>> history = [];

        Run(new ForestLife(4), View(12, [Obj("pond", 6, 6)]), At(18), 800, history);

        List<ForestCreature> fishing = [.. history.Select(Keeper).Where(k => k.Activity == "fish")];
        Assert.NotEmpty(fishing);
        Assert.All(fishing, k => Assert.Equal(1, Math.Abs(k.Column - 6) + Math.Abs(k.Row - 6)));
    }

    [Fact]
    public void The_keeper_never_chops_without_a_tree()
    {
        List<IReadOnlyList<ForestCreature>> history = [];

        Run(new ForestLife(4), View(10, [Obj("bush", 4, 4), Obj("oak", 2, 2, ForestStage.Young)]), At(9), 300, history);

        Assert.DoesNotContain(history, h => Keeper(h).Activity is "chop" or "carry");
    }

    // ---- animals -------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(4, 0)]
    [InlineData(4, 1)]
    [InlineData(5, 5)]
    [InlineData(12, 3)]
    [InlineData(18, 6)]
    public void Animal_counts_follow_the_plants(int trees, int bushes)
    {
        ForestView view = View(12, Plants(trees, bushes, 12));

        IReadOnlyList<ForestCreature> creatures = new ForestLife().Update(view, At(10), TimeZoneInfo.Utc);

        Assert.Equal(Math.Min(3, (trees + bushes) / 5), Count(creatures, ForestCreatureKind.Hare));
        Assert.Equal(Math.Min(2, trees / 6), Count(creatures, ForestCreatureKind.Squirrel));
        Assert.Equal(bushes >= 2 ? 1 : 0, Count(creatures, ForestCreatureKind.Hedgehog));
        Assert.Equal(trees + bushes >= 25 ? 1 : 0, Count(creatures, ForestCreatureKind.Deer));
    }

    [Fact]
    public void Deer_need_a_large_forest_and_withered_plants_do_not_count()
    {
        Assert.Equal(0, Count(new ForestLife().Update(View(8, Plants(15, 12, 8)), At(10), TimeZoneInfo.Utc), ForestCreatureKind.Deer));
        Assert.Equal(0, Count(new ForestLife().Update(View(12, Plants(30, 0, 12, ForestStage.Withered)), At(10), TimeZoneInfo.Utc), ForestCreatureKind.Hare));
        Assert.Equal(1, Count(new ForestLife().Update(View(12, Plants(15, 12, 12)), At(10), TimeZoneInfo.Utc), ForestCreatureKind.Deer));
    }

    [Fact]
    public void Creature_ids_are_stable()
    {
        IReadOnlyList<ForestCreature> creatures = new ForestLife().Update(View(12, Plants(15, 12, 12)), At(10), TimeZoneInfo.Utc);

        Assert.Equal(["keeper", "hare-1", "hare-2", "hare-3", "squirrel-1", "squirrel-2", "hedgehog-1", "deer-1", "hut"], creatures.Select(c => c.Id));
    }

    [Fact]
    public void Animals_sleep_at_night()
    {
        List<ForestCreature> end = Run(new ForestLife(), View(12, Plants(15, 12, 12)), At(1), 10);

        Assert.All(end.Where(c => c.Kind is ForestCreatureKind.Hare or ForestCreatureKind.Squirrel), c => Assert.Equal("sleep", c.Activity));
        Assert.All(end.Where(c => c.Kind == ForestCreatureKind.Deer), c => Assert.Equal("rest", c.Activity));
    }

    [Fact]
    public void The_hedgehog_is_awake_at_night_and_curled_up_by_day()
    {
        ForestView view = View(12, Plants(6, 4, 12));
        List<IReadOnlyList<ForestCreature>> night = [];
        List<IReadOnlyList<ForestCreature>> day = [];

        Run(new ForestLife(), view, At(0), 60, night);
        Run(new ForestLife(), view, At(11), 60, day);

        int awake = night.Count(h => h.Single(c => c.Kind == ForestCreatureKind.Hedgehog).Activity != "curl");
        int curled = day.Count(h => h.Single(c => c.Kind == ForestCreatureKind.Hedgehog).Activity == "curl");
        Assert.True(awake > night.Count / 2);
        Assert.True(curled > day.Count / 2);
    }

    [Fact]
    public void A_hare_next_to_the_keeper_turns_alert_and_then_flees()
    {
        ForestView view = View(5, [.. Plants(0, 5, 5), Obj("cabin", 2, 3)]);
        (ForestLife life, IReadOnlyList<ForestCreature> first) = FindSeed(view, At(19), (keeper, hare) => Chebyshev(keeper, hare) <= 1);

        IReadOnlyList<ForestCreature> alert = life.Update(view, At(19) + ForestLife.Step, TimeZoneInfo.Utc);
        IReadOnlyList<ForestCreature> fled = life.Update(view, At(19) + (ForestLife.Step * 2), TimeZoneInfo.Utc);

        ForestCreature hare = first.First(c => c.Kind == ForestCreatureKind.Hare && Chebyshev(Keeper(first), c) <= 1);
        Assert.Equal("alert", alert.Single(c => c.Id == hare.Id).Activity);
        Assert.Equal("hop", fled.Single(c => c.Id == hare.Id).Activity);
        Assert.NotEqual((hare.Column, hare.Row), (fled.Single(c => c.Id == hare.Id).Column, fled.Single(c => c.Id == hare.Id).Row));
    }

    [Fact]
    public void A_fed_animal_eats_instead_of_fleeing()
    {
        ForestView view = View(5, [.. Plants(0, 5, 5), Obj("cabin", 2, 3)]);
        (ForestLife life, IReadOnlyList<ForestCreature> first) = FindSeed(view, At(9), (keeper, hare) => Manhattan(keeper, hare) <= 2);

        IReadOnlyList<ForestCreature> next = life.Update(view, At(9) + ForestLife.Step, TimeZoneInfo.Utc);

        ForestCreature hare = first.First(c => c.Kind == ForestCreatureKind.Hare && Manhattan(Keeper(first), c) <= 2);
        Assert.Equal("feed", Keeper(next).Activity);
        Assert.Equal("eat", next.Single(c => c.Id == hare.Id).Activity);
    }

    private static int Chebyshev(ForestCreature a, ForestCreature b) => Math.Max(Math.Abs(a.Column - b.Column), Math.Abs(a.Row - b.Row));

    private static int Manhattan(ForestCreature a, ForestCreature b) => Distance(a, b);

    private static (ForestLife Life, IReadOnlyList<ForestCreature> First) FindSeed(ForestView view, DateTimeOffset at, Func<ForestCreature, ForestCreature, bool> near)
    {
        for (int seed = 1; seed < 400; seed++)
        {
            ForestLife life = new(seed);
            IReadOnlyList<ForestCreature> first = life.Update(view, at, TimeZoneInfo.Utc);
            if (first.Any(c => c.Kind == ForestCreatureKind.Hare && near(Keeper(first), c)))
            {
                return (life, first);
            }
        }

        throw new InvalidOperationException("No seed puts a hare next to the keeper.");
    }

    // ---- changing views, determinism -----------------------------------------------------------------------------

    [Fact]
    public void A_creature_on_a_newly_occupied_tile_moves_to_a_free_one()
    {
        ForestLife life = new();
        ForestView empty = View(6);
        ForestCreature keeper = Keeper(life.Update(empty, At(10), TimeZoneInfo.Utc));

        ForestView built = View(6, [Obj("cabin", keeper.Column, keeper.Row)]);
        IReadOnlyList<ForestCreature> after = life.Update(built, At(10) + ForestLife.Step, TimeZoneInfo.Utc);

        ForestCreature moved = Keeper(after);
        Assert.NotEqual((keeper.Column, keeper.Row), (moved.Column, moved.Row));
        Assert.InRange(Distance(keeper, moved), 1, 2);
    }

    [Fact]
    public void A_creature_on_a_new_path_tile_moves_off_it()
    {
        ForestLife life = new();
        ForestCreature keeper = Keeper(life.Update(View(6), At(10), TimeZoneInfo.Utc));

        ForestView paved = View(6, null, [new ForestPathTile(keeper.Column, keeper.Row, ForestPathShape.Single, 0)]);
        ForestCreature moved = Keeper(life.Update(paved, At(10), TimeZoneInfo.Utc));

        Assert.NotEqual((keeper.Column, keeper.Row), (moved.Column, moved.Row));
    }

    [Fact]
    public void Far_behind_clocks_jump_instead_of_replaying_everything()
    {
        ForestLife life = new();
        ForestView view = View(10, Busy(10));
        life.Update(view, At(10), TimeZoneInfo.Utc);

        IReadOnlyList<ForestCreature> after = life.Update(view, At(10) + TimeSpan.FromDays(3), TimeZoneInfo.Utc);
        IReadOnlyList<ForestCreature> again = life.Update(view, At(10) + TimeSpan.FromDays(3) + ForestLife.Step, TimeZoneInfo.Utc);

        Assert.NotEmpty(after);
        Assert.All(again, c => Assert.True(Distance(c, after.Single(a => a.Id == c.Id)) <= 1));
    }

    [Fact]
    public void The_same_seed_and_inputs_give_the_same_forest_life()
    {
        ForestView view = View(12, Busy(12));
        List<IReadOnlyList<ForestCreature>> a = [];
        List<IReadOnlyList<ForestCreature>> b = [];

        Run(new ForestLife(9), view, At(8), 200, a);
        Run(new ForestLife(9), view, At(8), 200, b);

        Assert.Equal(a.Count, b.Count);
        for (int i = 0; i < a.Count; i++)
        {
            Assert.Equal(a[i], b[i]);
        }

        Assert.Contains(a[^1], c => c.Kind != ForestCreatureKind.Hut && c.X > 0);
    }

    [Fact]
    public void Current_is_the_last_snapshot()
    {
        ForestLife life = new();
        Assert.Empty(life.Current);

        IReadOnlyList<ForestCreature> update = life.Update(View(8, Busy(8)), At(10), TimeZoneInfo.Utc);

        Assert.Equal(update, life.Current);
    }

    [Fact]
    public void Walking_frames_advance_one_step_of_the_cycle_per_redraw_and_hold_between_redraws()
    {
        DateTimeOffset start = At(10);
        string seen = "";

        for (int redraw = 0; redraw < 12; redraw++)
        {
            DateTimeOffset tick = start + redraw * ForestLife.RenderInterval;
            char frame = ForestAnimation.FrameAt(tick, "walk");
            Assert.Equal(frame, ForestAnimation.FrameAt(tick + TimeSpan.FromMilliseconds(900), "walk"));
            seen += frame;
        }

        Assert.Equal(seen[..6], seen[6..]);
        Assert.Equal("abcdef", string.Concat(seen[..6].OrderBy(c => c)));
        for (int i = 1; i < seen.Length; i++)
        {
            Assert.NotEqual(seen[i - 1], seen[i]);
        }
    }

    [Theory]
    [InlineData("sleep")]
    [InlineData("curl")]
    [InlineData("idle")]
    [InlineData("alert")]
    [InlineData("rest")]
    [InlineData("sit")]
    public void Calm_activities_breathe_through_three_frames(string activity)
    {
        char[] frames = [.. Enumerable.Range(0, 12).Select(redraw => ForestAnimation.FrameAt(At(10) + redraw * ForestLife.RenderInterval, activity))];

        Assert.Equal(['a', 'b', 'c'], frames.Distinct().Order());
        Assert.All(frames.Zip(frames.Skip(1)), pair => Assert.NotEqual(pair.First, pair.Second));
    }

    [Fact]
    public void Creatures_show_the_frame_of_their_activity_and_the_page_is_redrawn_every_second()
    {
        DateTimeOffset now = At(10) + TimeSpan.FromMilliseconds(350);

        ForestCreature keeper = Keeper(new ForestLife().Update(View(8, Busy(8)), now, TimeZoneInfo.Utc));

        Assert.Equal(ForestAnimation.FrameAt(now, keeper.Activity), keeper.Frame);
        Assert.Equal(TimeSpan.FromSeconds(1), ForestLife.RenderInterval);
    }

    [Fact]
    public void The_keeper_clears_a_withered_plant_before_tending_anything_else()
    {
        ForestView view = View(10, [Obj("oak", 7, 7, ForestStage.Withered), Obj("oak", 2, 2, ForestStage.Sapling)]);
        List<IReadOnlyList<ForestCreature>> history = [];

        Run(new ForestLife(4), view, At(9), 200, history);

        ForestCreature first = Assert.Single(history.Select(Keeper).Where(k => k.Activity is "chop" or "water" or "plant").Take(1));
        Assert.Equal("chop", first.Activity);
        Assert.True(Math.Abs(first.Column - 7) + Math.Abs(first.Row - 7) <= 2);
    }

    [Fact]
    public void The_keeper_inspects_trees_and_gathers_from_bushes_in_the_afternoon()
    {
        ForestView view = View(10, [Obj("oak", 2, 2), Obj("oak", 6, 3), Obj("bush", 5, 7), Obj("bush", 8, 8)]);
        List<IReadOnlyList<ForestCreature>> history = [];

        Run(new ForestLife(4), view, At(14), 500, history);

        string[] seen = [.. history.Select(h => Keeper(h).Activity).Distinct()];
        Assert.Contains("gather", seen);
        Assert.Contains("inspect", seen);
    }

    [Fact]
    public void The_keeper_drops_a_task_whose_target_disappeared_while_he_was_walking_to_it()
    {
        ForestView withWithered = View(10, [Obj("oak", 8, 8, ForestStage.Withered), Obj("oak", 1, 1, ForestStage.Sapling)]);
        ForestView withoutWithered = View(10, [Obj("oak", 1, 1, ForestStage.Sapling)]);
        var life = new ForestLife(4);
        DateTimeOffset now = At(9);
        ForestCreature keeper = Keeper(life.Update(withWithered, now, TimeZoneInfo.Utc));
        for (int i = 0; i < 200 && !(keeper.Activity == "walk" && Math.Abs(keeper.Column - 8) + Math.Abs(keeper.Row - 8) > 2); i++)
        {
            now += ForestLife.Step;
            keeper = Keeper(life.Update(withWithered, now, TimeZoneInfo.Utc));
        }

        List<IReadOnlyList<ForestCreature>> history = [];
        Run(life, withoutWithered, now + ForestLife.Step, 150, history);

        Assert.Equal("walk", keeper.Activity);
        Assert.DoesNotContain(history.Select(Keeper), k => k.Activity == "chop");
    }
}
