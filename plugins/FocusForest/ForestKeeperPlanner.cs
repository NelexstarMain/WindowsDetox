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

/// <summary>Plans keeper work.</summary>
internal sealed class ForestKeeperPlanner(int seed)
{
    public IReadOnlyList<KeeperTask> Plan(KeeperWorld world, int from, int hour, long tick) => [];

    public void Done(KeeperTask task, long tick)
    {
    }

    public static bool IsValid(KeeperWorld world, KeeperTask task) => false;

    public static IReadOnlyList<int>? Path(KeeperWorld world, int from, int to, IReadOnlySet<int>? avoid = null) => null;
}
