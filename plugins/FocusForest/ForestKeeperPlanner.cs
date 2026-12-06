// Goal planner of the forest keeper: picks what the forest needs most at this hour, plans a few tasks ahead and finds walkable paths. Pure and deterministic.

namespace FocusForest;

/// <summary>What a keeper task is for.</summary>
internal enum KeeperGoal { Water, Inspect, Clear, Plant, Gather, Sweep }

/// <summary>One step of a plan: walk to <paramref name="Stand"/>, then do <paramref name="Activity"/> facing <paramref name="Target"/> for <paramref name="Steps"/> steps. Tiles are row * size + column.</summary>
internal sealed record KeeperTask(KeeperGoal Goal, string Activity, int Stand, int Target, int Steps);

/// <summary>A living or withered plant on its tile.</summary>
internal sealed record KeeperPlant(int Tile, bool IsTree, ForestStage Stage, bool Withered);

/// <summary>What the planner knows of the forest. <paramref name="Blocked"/> marks every tile nobody can walk on; <paramref name="Occupied"/> the tiles other creatures stand on.</summary>
internal sealed record KeeperWorld(int Size, IReadOnlyList<bool> Blocked, IReadOnlyList<KeeperPlant> Plants, IReadOnlyList<int> PathTiles, IReadOnlyList<int> GatherTiles, IReadOnlySet<int> Occupied);

/// <summary>
/// Plans keeper work. <see cref="Plan"/> scores everything the forest needs (withered plants, thirsty young plants, bare spots beside plants, bushes to gather from,
/// paths to sweep, grown trees to look over) by need, hour of day and walking distance, then repeats from where the first task ends, so a plan is a few tasks deep.
/// <see cref="Done"/> remembers when a target was last tended, which makes the driest plant the neediest.
/// </summary>
internal sealed class ForestKeeperPlanner(int seed)
{
    private const int Lookahead = 3;
    private const int NeverTended = 600;
    private const double DistanceCost = 0.05;
    private const double TiredAfterGoal = 0.5;
    private const int GoalRecoveryTicks = 120;

    private static readonly (int Column, int Row)[] Directions = [(1, 0), (0, 1), (-1, 0), (0, -1)];

    private readonly Dictionary<int, long> _tended = [];
    private readonly Dictionary<KeeperGoal, long> _goalDone = [];

    /// <summary>Up to three tasks from tile <paramref name="from"/> at local <paramref name="hour"/>; empty when nothing needs doing or nothing can be reached. Same inputs, same plan.</summary>
    public IReadOnlyList<KeeperTask> Plan(KeeperWorld world, int from, int hour, long tick)
    {
        List<KeeperTask> plan = [];
        Dictionary<int, long> tended = new(_tended);
        Dictionary<KeeperGoal, long> goalDone = new(_goalDone);
        HashSet<int> claimed = [];
        int at = from;
        while (plan.Count < Lookahead && Best(world, at, hour, tick, tended, goalDone, claimed) is { } task)
        {
            plan.Add(task);
            claimed.Add(task.Target);
            tended[task.Target] = tick;
            goalDone[task.Goal] = tick;
            at = task.Stand;
        }

        return plan;
    }

    /// <summary>Remembers that the target of <paramref name="task"/> was tended at <paramref name="tick"/>.</summary>
    public void Done(KeeperTask task, long tick)
    {
        _tended[task.Target] = tick;
        _goalDone[task.Goal] = tick;
    }

    /// <summary>Whether the task can still be done: its target is still there and its stand is free.</summary>
    public static bool IsValid(KeeperWorld world, KeeperTask task)
    {
        if (task.Stand < 0 || task.Stand >= world.Blocked.Count || world.Blocked[task.Stand] || world.Occupied.Contains(task.Stand))
        {
            return false;
        }

        KeeperPlant? plant = world.Plants.FirstOrDefault(p => p.Tile == task.Target);
        return task.Goal switch
        {
            KeeperGoal.Water or KeeperGoal.Inspect => plant is { Withered: false },
            KeeperGoal.Clear => plant is not null,
            KeeperGoal.Gather => world.GatherTiles.Contains(task.Target),
            KeeperGoal.Sweep => world.PathTiles.Contains(task.Target),
            _ => task.Target >= 0 && task.Target < world.Blocked.Count && !world.Blocked[task.Target] && !world.Occupied.Contains(task.Target),
        };
    }

    /// <summary>The shortest walk from <paramref name="from"/> to <paramref name="to"/> over free tiles, both ends included, going around <paramref name="avoid"/> when it can; null when there is none.</summary>
    public static IReadOnlyList<int>? Path(KeeperWorld world, int from, int to, IReadOnlySet<int>? avoid = null)
    {
        if (from == to)
        {
            return [from];
        }

        if (world.Blocked[to])
        {
            return null;
        }

        Dictionary<int, int> cameFrom = [];
        Dictionary<int, int> cost = new() { [from] = 0 };
        PriorityQueue<int, (int Estimate, int Remaining, int Tile)> open = new();
        open.Enqueue(from, (Remaining(world, from, to), Remaining(world, from, to), from));
        while (open.TryDequeue(out int tile, out _))
        {
            if (tile == to)
            {
                List<int> path = [to];
                while (path[^1] != from)
                {
                    path.Add(cameFrom[path[^1]]);
                }

                path.Reverse();
                return path;
            }

            foreach (int next in Neighbors(world, tile))
            {
                if (next != to && avoid is not null && avoid.Contains(next))
                {
                    continue;
                }

                int through = cost[tile] + 1;
                if (!cost.TryGetValue(next, out int known) || through < known)
                {
                    cost[next] = through;
                    cameFrom[next] = tile;
                    int remaining = Remaining(world, next, to);
                    open.Enqueue(next, (through + remaining, remaining, next));
                }
            }
        }

        return null;
    }

    private KeeperTask? Best(KeeperWorld world, int at, int hour, long tick, Dictionary<int, long> tended, Dictionary<KeeperGoal, long> goalDone, HashSet<int> claimed)
    {
        int[] distance = Distances(world, at);
        KeeperTask? best = null;
        double bestScore = 0;

        void Consider(KeeperGoal goal, int target, double need)
        {
            if (claimed.Contains(target) || Stand(world, distance, target) is not { } stand)
            {
                return;
            }

            double score = need * Weight(goal, hour) * Freshness(goal, tick, goalDone) / (1 + (DistanceCost * distance[stand]));
            if (score > bestScore || (score == bestScore && best is not null && target < best.Target))
            {
                bestScore = score;
                best = new KeeperTask(goal, Activity(goal), stand, target, Steps(goal, target, tick));
            }
        }

        double Dryness(int tile, int cap) => 1 + (Math.Min(tick - (tended.TryGetValue(tile, out long last) ? last : tick - NeverTended), NeverTended) / (double)cap);

        foreach (KeeperPlant plant in world.Plants)
        {
            if (plant.Withered)
            {
                Consider(KeeperGoal.Clear, plant.Tile, 400);
                continue;
            }

            switch (plant.Stage)
            {
                case ForestStage.Sapling:
                    Consider(KeeperGoal.Water, plant.Tile, 48 * Dryness(plant.Tile, 300));
                    break;
                case ForestStage.Young:
                    Consider(KeeperGoal.Water, plant.Tile, 30 * Dryness(plant.Tile, 300));
                    break;
                default:
                    Consider(KeeperGoal.Inspect, plant.Tile, 22 * Dryness(plant.Tile, NeverTended));
                    if (plant.IsTree)
                    {
                        Consider(KeeperGoal.Clear, plant.Tile, 36);
                    }

                    break;
            }
        }

        foreach (int tile in world.GatherTiles)
        {
            Consider(KeeperGoal.Gather, tile, 28 * Dryness(tile, NeverTended));
        }

        foreach (int tile in world.PathTiles)
        {
            Consider(KeeperGoal.Sweep, tile, 22 * Dryness(tile, NeverTended));
        }

        foreach (int spot in PlantingSpots(world))
        {
            Consider(KeeperGoal.Plant, spot, 20 * Dryness(spot, NeverTended));
        }

        return best;
    }

    private static IEnumerable<int> PlantingSpots(KeeperWorld world)
    {
        SortedSet<int> spots = [];
        foreach (KeeperPlant plant in world.Plants.Where(p => !p.Withered))
        {
            spots.UnionWith(Neighbors(world, plant.Tile).Where(t => !world.Occupied.Contains(t)));
        }

        return spots;
    }

    private static int? Stand(KeeperWorld world, int[] distance, int target)
    {
        int? best = null;
        foreach (int tile in Neighbors(world, target))
        {
            if (distance[tile] >= 0 && !world.Occupied.Contains(tile) && (best is null || distance[tile] < distance[best.Value]))
            {
                best = tile;
            }
        }

        return best;
    }

    private static double Freshness(KeeperGoal goal, long tick, Dictionary<KeeperGoal, long> goalDone) =>
        goalDone.TryGetValue(goal, out long last) ? TiredAfterGoal + ((1 - TiredAfterGoal) * Math.Min(1, (tick - last) / (double)GoalRecoveryTicks)) : 1;

    private static double Weight(KeeperGoal goal, int hour) => (goal, hour) switch
    {
        (KeeperGoal.Water, < 10) => 1.5,
        (KeeperGoal.Water, < 14) => 0.7,
        (KeeperGoal.Water, _) => 0.8,
        (KeeperGoal.Clear, >= 10 and < 14) => 1.3,
        (KeeperGoal.Plant, >= 10 and < 14) => 1.3,
        (KeeperGoal.Plant, >= 14) => 1.2,
        (KeeperGoal.Gather, < 10) => 0.6,
        (KeeperGoal.Gather, >= 14) => 2,
        (KeeperGoal.Sweep, < 10) => 1.3,
        (KeeperGoal.Inspect, >= 14) => 1.5,
        _ => 1,
    };

    private static string Activity(KeeperGoal goal) => goal switch
    {
        KeeperGoal.Water => "water",
        KeeperGoal.Inspect => "inspect",
        KeeperGoal.Clear => "chop",
        KeeperGoal.Plant => "plant",
        KeeperGoal.Gather => "gather",
        _ => "sweep",
    };

    private int Steps(KeeperGoal goal, int target, long tick)
    {
        (int low, int high) = goal switch
        {
            KeeperGoal.Water => (6, 10),
            KeeperGoal.Inspect => (3, 4),
            KeeperGoal.Clear => (6, 12),
            KeeperGoal.Plant => (5, 9),
            KeeperGoal.Gather => (5, 8),
            _ => (6, 12),
        };
        double roll = ForestMeshes.Noise(unchecked((seed * 31) + (target * 7919) + ((int)tick * 131) + ((int)goal * 17)));
        return Math.Min(high, low + (int)(roll * (high - low + 1)));
    }

    private static int Remaining(KeeperWorld world, int tile, int to) => Math.Abs((tile % world.Size) - (to % world.Size)) + Math.Abs((tile / world.Size) - (to / world.Size));

    private static int[] Distances(KeeperWorld world, int from)
    {
        int[] distance = new int[world.Size * world.Size];
        Array.Fill(distance, -1);
        distance[from] = 0;
        Queue<int> queue = new([from]);
        while (queue.Count > 0)
        {
            int tile = queue.Dequeue();
            foreach (int next in Neighbors(world, tile))
            {
                if (distance[next] < 0 && !world.Occupied.Contains(next))
                {
                    distance[next] = distance[tile] + 1;
                    queue.Enqueue(next);
                }
            }
        }

        return distance;
    }

    private static IEnumerable<int> Neighbors(KeeperWorld world, int tile)
    {
        foreach ((int dc, int dr) in Directions)
        {
            int column = (tile % world.Size) + dc;
            int row = (tile / world.Size) + dr;
            if (column >= 0 && row >= 0 && column < world.Size && row < world.Size && !world.Blocked[(row * world.Size) + column])
            {
                yield return (row * world.Size) + column;
            }
        }
    }
}
