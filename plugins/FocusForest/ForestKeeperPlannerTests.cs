// Tests of the keeper planner through its interface: path validity, the neediest plant first, several tasks ahead, hour of day and determinism.

using Xunit;

namespace FocusForest.Tests;

/// <summary>Tests of <see cref="ForestKeeperPlanner"/> on small hand-drawn forests.</summary>
public sealed class ForestKeeperPlannerTests
{
    private static KeeperWorld World(string[] rows, params int[] occupied)
    {
        int size = rows.Length;
        bool[] blocked = new bool[size * size];
        List<KeeperPlant> plants = [];
        List<int> paths = [];
        List<int> gather = [];
        for (int row = 0; row < size; row++)
        {
            for (int column = 0; column < size; column++)
            {
                int tile = (row * size) + column;
                char c = rows[row][column];
                blocked[tile] = c != '.';
                switch (c)
                {
                    case 'S': plants.Add(new KeeperPlant(tile, true, ForestStage.Sapling, false)); break;
                    case 'Y': plants.Add(new KeeperPlant(tile, true, ForestStage.Young, false)); break;
                    case 'M': plants.Add(new KeeperPlant(tile, true, ForestStage.Mature, false)); break;
                    case 'W': plants.Add(new KeeperPlant(tile, true, ForestStage.Withered, true)); break;
                    case 'B': plants.Add(new KeeperPlant(tile, false, ForestStage.Mature, false)); gather.Add(tile); break;
                    case '=': paths.Add(tile); break;
                }
            }
        }

        return new KeeperWorld(size, blocked, plants, paths, gather, new HashSet<int>(occupied));
    }

    private static string[] Empty(int size) => [.. Enumerable.Repeat(new string('.', size), size)];

    private static string[] With(int size, params (int Column, int Row, char Mark)[] marks)
    {
        char[][] grid = [.. Empty(size).Select(r => r.ToCharArray())];
        foreach ((int column, int row, char mark) in marks)
        {
            grid[row][column] = mark;
        }

        return [.. grid.Select(r => new string(r))];
    }

    private static int Tile(KeeperWorld world, int column, int row) => (row * world.Size) + column;

    private static bool Adjacent(KeeperWorld world, int a, int b) => Math.Abs((a % world.Size) - (b % world.Size)) + Math.Abs((a / world.Size) - (b / world.Size)) == 1;

    [Fact]
    public void A_path_goes_around_walls_by_the_shortest_way_and_never_enters_a_blocked_tile()
    {
        KeeperWorld world = World([".....", "####.", ".....", ".####", "....."]);

        IReadOnlyList<int>? path = ForestKeeperPlanner.Path(world, 0, 24);

        Assert.NotNull(path);
        Assert.Equal(17, path.Count);
        Assert.Equal((0, 24), (path[0], path[^1]));
        Assert.All(path, t => Assert.False(world.Blocked[t]));
        Assert.All(path.Zip(path.Skip(1)), pair => Assert.True(Adjacent(world, pair.First, pair.Second)));
    }

    [Fact]
    public void There_is_no_path_to_a_sealed_off_tile_and_a_path_from_a_tile_to_itself_is_that_tile()
    {
        KeeperWorld world = World([".#.", "#..", "..."]);

        Assert.Null(ForestKeeperPlanner.Path(world, 0, 8));
        Assert.Equal([4], ForestKeeperPlanner.Path(world, 4, 4));
    }

    [Fact]
    public void A_path_goes_around_tiles_to_avoid_when_it_can()
    {
        KeeperWorld world = World(Empty(3));

        IReadOnlyList<int>? path = ForestKeeperPlanner.Path(world, 3, 5, new HashSet<int> { 4 });

        Assert.NotNull(path);
        Assert.Equal(5, path.Count);
        Assert.DoesNotContain(4, path);
    }

    [Fact]
    public void The_keeper_waters_the_thirstiest_plant_first_and_looks_ahead_to_the_next_one()
    {
        KeeperWorld world = World(With(9, (1, 4, 'S'), (7, 4, 'Y'), (4, 4, 'M')));
        ForestKeeperPlanner planner = new(3);

        IReadOnlyList<KeeperTask> plan = planner.Plan(world, Tile(world, 4, 0), 8, 100);

        Assert.Equal(KeeperGoal.Water, plan[0].Goal);
        Assert.Equal(Tile(world, 1, 4), plan[0].Target);
        Assert.Equal(Tile(world, 7, 4), plan[1].Target);
    }

    [Fact]
    public void A_plant_that_was_just_watered_waits_while_a_drier_one_is_served()
    {
        KeeperWorld world = World(With(9, (1, 4, 'S'), (7, 4, 'Y')));
        ForestKeeperPlanner planner = new(3);
        KeeperTask first = planner.Plan(world, Tile(world, 4, 0), 8, 100)[0];

        planner.Done(first, 100);
        IReadOnlyList<KeeperTask> next = planner.Plan(world, first.Stand, 8, 101);

        Assert.Equal(Tile(world, 7, 4), next[0].Target);
    }

    [Fact]
    public void A_plan_has_several_tasks_each_reachable_from_the_one_before_with_distinct_targets()
    {
        KeeperWorld world = World(With(10, (1, 1, 'S'), (8, 1, 'Y'), (3, 6, 'Y'), (6, 7, 'B'), (5, 5, 'M'), (4, 2, '#'), (4, 3, '#'), (4, 4, '#'), (2, 8, '=')));
        int start = Tile(world, 0, 9);

        IReadOnlyList<KeeperTask> plan = new ForestKeeperPlanner(7).Plan(world, start, 9, 40);

        Assert.InRange(plan.Count, 2, 3);
        Assert.Equal(plan.Count, plan.Select(t => t.Target).Distinct().Count());
        int at = start;
        foreach (KeeperTask task in plan)
        {
            Assert.False(world.Blocked[task.Stand]);
            Assert.NotNull(ForestKeeperPlanner.Path(world, at, task.Stand));
            if (task.Goal != KeeperGoal.Plant)
            {
                Assert.True(Adjacent(world, task.Stand, task.Target));
            }

            Assert.True(ForestKeeperPlanner.IsValid(world, task));
            Assert.True(task.Steps > 0);
            at = task.Stand;
        }
    }

    [Fact]
    public void Withered_plants_are_cleared_before_anything_else()
    {
        KeeperWorld world = World(With(8, (1, 1, 'S'), (6, 6, 'W')));

        KeeperTask first = new ForestKeeperPlanner(1).Plan(world, Tile(world, 0, 0), 8, 0)[0];

        Assert.Equal((KeeperGoal.Clear, "chop"), (first.Goal, first.Activity));
        Assert.Equal(Tile(world, 6, 6), first.Target);
    }

    [Fact]
    public void A_forest_with_nothing_to_water_gets_planted_on_free_tiles_beside_the_plants_and_off_the_paths()
    {
        KeeperWorld world = World(With(8, (3, 3, 'M'), (4, 3, 'M'), (3, 5, '=')));

        KeeperTask first = new ForestKeeperPlanner(1).Plan(world, Tile(world, 0, 0), 11, 0)[0];

        Assert.Equal((KeeperGoal.Plant, "plant"), (first.Goal, first.Activity));
        Assert.False(world.Blocked[first.Target]);
        Assert.NotEqual(first.Stand, first.Target);
        Assert.Contains(world.Plants, p => Math.Abs((p.Tile % 8) - (first.Target % 8)) + Math.Abs((p.Tile / 8) - (first.Target / 8)) <= 1);
    }

    [Fact]
    public void Mornings_are_for_watering_and_late_afternoons_for_gathering()
    {
        KeeperWorld world = World(With(9, (2, 4, 'Y'), (6, 4, 'B')));
        int start = Tile(world, 4, 0);
        ForestKeeperPlanner morning = new(2), afternoon = new(2);
        KeeperTask watered = new(KeeperGoal.Water, "water", Tile(world, 2, 5), Tile(world, 2, 4), 5);
        afternoon.Done(watered, 100);

        Assert.Equal(KeeperGoal.Water, morning.Plan(world, start, 8, 100)[0].Goal);
        Assert.Equal(KeeperGoal.Gather, afternoon.Plan(world, start, 15, 100)[0].Goal);
    }

    [Fact]
    public void The_same_seed_world_and_time_give_the_same_plan_and_a_forest_with_nothing_to_do_gives_none()
    {
        KeeperWorld world = World(With(9, (1, 1, 'S'), (7, 6, 'B'), (4, 4, 'M')));

        Assert.Equal(new ForestKeeperPlanner(5).Plan(world, 0, 10, 77), new ForestKeeperPlanner(5).Plan(world, 0, 10, 77));
        Assert.Empty(new ForestKeeperPlanner(5).Plan(World(["#M", "##"]), 0, 10, 0));
    }

    [Fact]
    public void A_task_stops_being_valid_when_its_target_is_gone()
    {
        KeeperWorld world = World(With(8, (3, 3, 'Y')));
        KeeperTask task = new ForestKeeperPlanner(1).Plan(world, 0, 8, 0)[0];

        Assert.True(ForestKeeperPlanner.IsValid(world, task));
        Assert.False(ForestKeeperPlanner.IsValid(World(Empty(8)), task));
    }
}
