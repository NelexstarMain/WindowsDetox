// Life of the Focus Forest: a forest keeper and a few small animals that walk smooth curved routes between free tiles and change activities over the day.
// Pure and deterministic: time is passed in, nothing is drawn here; the scene maps each creature to a model by its ModelKey.

namespace FocusForest;

/// <summary>Who lives in the forest.</summary>
public enum ForestCreatureKind
{
    /// <summary>The person who tends the forest.</summary>
    Keeper,

    /// <summary>Hops between plants.</summary>
    Hare,

    /// <summary>Stays close to trees.</summary>
    Squirrel,

    /// <summary>Active at night.</summary>
    Hedgehog,

    /// <summary>Walks and grazes in larger forests.</summary>
    Deer,

    /// <summary>The keeper's own hut, standing where the forest has no cabin; its window is lit while he sleeps inside.</summary>
    Hut,
}

/// <summary>One creature at one moment: where it stands, what it does and which way it faces.</summary>
/// <param name="Id">Stable id such as "keeper" or "hare-1".</param>
/// <param name="Kind">Who it is.</param>
/// <param name="Activity">What it does (the models exist only for the activities of its kind).</param>
/// <param name="Column">Tile column: the tile containing <see cref="X"/>.</param>
/// <param name="Row">Tile row: the tile containing <see cref="Z"/>.</param>
/// <param name="Rotation">The heading rounded to quarter turns (0-3); models face +x at 0.</param>
/// <param name="Frame">Animation frame 'a' to 'f' advancing once per redraw for lively activities; calm activities breathe through 'a', 'b' and 'c'; indoors and the hut always 'a'.</param>
public sealed record ForestCreature(string Id, ForestCreatureKind Kind, string Activity, int Column, int Row, int Rotation, char Frame)
{
    /// <summary>Continuous position in tile units; the centre of column c is X == c and X is at most 0.4 from it.</summary>
    public double X { get; init; }

    /// <summary>Continuous position along the rows in tile units.</summary>
    public double Z { get; init; }

    /// <summary>Degrees in [0, 360): the creature faces (cos h, sin h) in (x, z); 0 is +x, 90 is +z.</summary>
    public double Heading { get; init; }

    /// <summary>Scene model key, for example "keeper-chop-a".</summary>
    public string ModelKey => $"{Kind.ToString().ToLowerInvariant()}-{Activity}-{Frame}";

    /// <summary>Short text for a tooltip, for example "Forest keeper · chopping wood".</summary>
    public string Label => ForestCreatureLabels.Of(Kind, Activity);

    /// <summary>Whether the keeper sleeps inside his hut or the cabin: he stands at its door and is not drawn.</summary>
    public bool IsIndoors => Kind == ForestCreatureKind.Keeper && Activity == ForestLife.Indoors;
}

internal static class ForestCreatureLabels
{
    private static readonly Dictionary<string, string> Texts = new()
    {
        ["keeper-walk"] = "walking",
        ["keeper-idle"] = "resting",
        ["keeper-chop"] = "chopping wood",
        ["keeper-water"] = "watering plants",
        ["keeper-plant"] = "planting",
        ["keeper-carry"] = "carrying logs",
        ["keeper-sit"] = "sitting",
        ["keeper-read"] = "reading",
        ["keeper-eat"] = "having a meal",
        ["keeper-sleep"] = "sleeping",
        ["keeper-stretch"] = "stretching",
        ["keeper-wave"] = "waving",
        ["keeper-fish"] = "fishing",
        ["keeper-sweep"] = "sweeping the path",
        ["keeper-feed"] = "feeding the animals",
        ["keeper-inspect"] = "checking on a plant",
        ["keeper-gather"] = "gathering berries",
        ["keeper-indoors"] = "asleep at home",
        ["hut-night"] = "the keeper is asleep",
        ["hare-idle"] = "sitting",
        ["hare-hop"] = "hopping",
        ["hare-eat"] = "eating",
        ["hare-alert"] = "alert",
        ["hare-sleep"] = "sleeping",
        ["squirrel-idle"] = "sitting",
        ["squirrel-run"] = "running",
        ["squirrel-eat"] = "eating",
        ["squirrel-sleep"] = "sleeping",
        ["hedgehog-walk"] = "walking",
        ["hedgehog-sniff"] = "sniffing around",
        ["hedgehog-curl"] = "curled up",
        ["deer-walk"] = "walking",
        ["deer-graze"] = "grazing",
        ["deer-alert"] = "alert",
        ["deer-rest"] = "resting",
    };

    public static string Of(ForestCreatureKind kind, string activity)
    {
        string name = kind switch
        {
            ForestCreatureKind.Keeper => "Forest keeper",
            ForestCreatureKind.Hut => "Keeper's hut",
            _ => kind.ToString(),
        };
        string key = $"{kind.ToString().ToLowerInvariant()}-{activity}";
        return Texts.TryGetValue(key, out string? text) ? $"{name} · {text}" : name;
    }
}

/// <summary>The animation clock: a lively activity steps one frame of the walk cycle per redraw, a calm one holds still.</summary>
public static class ForestAnimation
{
    /// <summary>The frame of a creature doing <paramref name="activity"/> at <paramref name="now"/>.</summary>
    public static char FrameAt(DateTimeOffset now, string activity)
    {
        long redraw = now.UtcTicks / ForestLife.RenderInterval.Ticks;
        return activity == ForestLife.Indoors ? Cycle[0]
            : Calm.Contains(activity) ? Breath[(int)(redraw % Breath.Length)]
            : Cycle[(int)(redraw % Cycle.Length)];
    }

    private const string Cycle = "acdbef";

    private const string Breath = "abc";

    private static readonly HashSet<string> Calm = new(StringComparer.Ordinal) { "sleep", "curl", "idle", "alert", "rest", "sit" };
}

/// <summary>
/// The simulation. The first <see cref="Update"/> places everyone; later ones advance whole <see cref="Step"/>s of the passed-in clock.
/// Creatures stand only on free tiles of the passed view, never two on one tile.
/// </summary>
public sealed class ForestLife
{
    /// <summary>Time between two moves.</summary>
    public static readonly TimeSpan Step = TimeSpan.FromSeconds(2);

    /// <summary>How often the page is redrawn.</summary>
    public static readonly TimeSpan RenderInterval = TimeSpan.FromSeconds(1);

    /// <summary>The keeper's activity while he sleeps inside his hut or the cabin.</summary>
    public const string Indoors = "indoors";

    private const int MaxCatchUp = 30;
    private const string Sleep = "sleep";
    private static readonly (int Column, int Row)[] Directions = [(1, 0), (0, 1), (-1, 0), (0, -1)];
    private static readonly string[] HareFood = ["flowers", "berry"];

    private static readonly Dictionary<string, string[]> Places = new(StringComparer.Ordinal)
    {
        ["eat"] = ["bench", "stump", "rock"],
        ["sit"] = ["bench", "stump", "rock", "pond", "flowers"],
        ["read"] = ["bench", "stump", "rock", "lantern"],
        ["carry"] = ["woodpile", "cabin", "stump"],
        [Sleep] = [],
    };
    private static readonly string[] SquirrelFood = ["oak", "apple", "pine", "rowan"];
    private static readonly ForestCreatureKind[] KindOrder = [ForestCreatureKind.Hare, ForestCreatureKind.Squirrel, ForestCreatureKind.Hedgehog, ForestCreatureKind.Deer];

    private readonly object _gate = new();
    private (int Column, int Row, int Rotation)? _hut;
    private readonly int _seed;
    private readonly ForestKeeperPlanner _planner;
    private readonly List<Being> _beings = [];
    private DateTimeOffset _clock;
    private bool _started;
    private long _tick;
    private DateTimeOffset _now;

    /// <summary>Creates a forest life; the same seed and inputs always give the same result.</summary>
    public ForestLife(int seed = 1)
    {
        _seed = seed;
        _planner = new ForestKeeperPlanner(seed);
    }

    /// <summary>The creatures as of the last update.</summary>
    public IReadOnlyList<ForestCreature> Current
    {
        get
        {
            lock (_gate)
            {
                return Snapshot();
            }
        }
    }

    /// <summary>Places creatures on the first call, then advances the simulation to <paramref name="now"/>; returns a snapshot.</summary>
    public IReadOnlyList<ForestCreature> Update(ForestView view, DateTimeOffset now, TimeZoneInfo zone)
    {
        lock (_gate)
        {
            Field field = new(view);
            _now = now;
            _hut = field.Hut < 0 ? null : (field.Hut % field.Size, field.Hut / field.Size, DoorRotation(field));
            if (field.FreeTiles.Count == 0)
            {
                _beings.Clear();
                _clock = now;
                _started = true;
                return Snapshot();
            }

            bool first = !_started;
            if (first || now < _clock)
            {
                _clock = now;
            }

            _started = true;
            int hour = LocalHour(now, zone);
            Relocate(field);
            Reconcile(field, view, PeriodOf(hour), hour);
            if (!first)
            {
                Advance(field, now, zone);
            }

            return Snapshot();
        }
    }

    private static int LocalHour(DateTimeOffset time, TimeZoneInfo zone) => TimeZoneInfo.ConvertTime(time, zone).Hour;

    private void Advance(Field field, DateTimeOffset now, TimeZoneInfo zone)
    {
        long due = (now - _clock).Ticks / Step.Ticks;
        if (due <= 0)
        {
            return;
        }

        long steps = due;
        if (due > MaxCatchUp)
        {
            steps = 1;
            _clock = now;
        }
        else
        {
            _clock += TimeSpan.FromTicks(Step.Ticks * due);
        }

        for (long i = 0; i < steps; i++)
        {
            _tick++;
            DateTimeOffset at = now - TimeSpan.FromTicks(Step.Ticks * (steps - 1 - i));
            int hour = LocalHour(at, zone);
            foreach (Being being in _beings)
            {
                being.Moved = false;
                if (being.Kind == ForestCreatureKind.Keeper)
                {
                    StepKeeper(field, being, PeriodOf(hour), hour);
                }
                else
                {
                    StepAnimal(field, being, hour);
                }

                Settle(field, being, false);
            }
        }
    }

    private IReadOnlyList<ForestCreature> Snapshot()
    {
        List<ForestCreature> all = [.. _beings.Select(b => new ForestCreature(b.Id, b.Kind, b.Activity, b.Column, b.Row, QuarterTurns(b.Heading), ForestAnimation.FrameAt(_now, b.Activity)) { X = b.X, Z = b.Z, Heading = b.Heading })];
        if (_hut is { } hut && all.Count > 0)
        {
            bool asleep = all.Any(c => c.IsIndoors);
            all.Add(new ForestCreature("hut", ForestCreatureKind.Hut, asleep ? "night" : "day", hut.Column, hut.Row, hut.Rotation, 'a') { X = hut.Column, Z = hut.Row, Heading = hut.Rotation * 90.0 });
        }

        return all;
    }

    private static int QuarterTurns(double heading) => (int)Math.Round(heading / 90) % 4;

    private static int DoorRotation(Field field) =>
        Math.Max(0, Array.IndexOf(Directions, ((field.Home % field.Size) - (field.Hut % field.Size), (field.Home / field.Size) - (field.Hut / field.Size))));

    // ---- population ----------------------------------------------------------------------------------------------

    private void Relocate(Field field)
    {
        List<Being> placed = [];
        foreach (Being being in _beings.ToList())
        {
            bool taken = !field.IsFree(being.Column, being.Row) || placed.Any(p => p.Column == being.Column && p.Row == being.Row);
            if (taken)
            {
                int tile = NearestFreeTile(field, being.Column, being.Row, placed);
                if (tile < 0)
                {
                    _beings.Remove(being);
                    continue;
                }

                being.Column = tile % field.Size;
                being.Row = tile / field.Size;
                being.X = being.Column;
                being.Z = being.Row;
                being.Reset();
            }

            placed.Add(being);
        }
    }

    private static int NearestFreeTile(Field field, int column, int row, List<Being> occupied)
    {
        int best = -1;
        int bestDistance = int.MaxValue;
        foreach (int tile in field.FreeTiles)
        {
            int distance = Math.Abs((tile % field.Size) - column) + Math.Abs((tile / field.Size) - row);
            if (distance < bestDistance && !occupied.Any(o => o.Column == tile % field.Size && o.Row == tile / field.Size))
            {
                best = tile;
                bestDistance = distance;
            }
        }

        return best;
    }

    private void Reconcile(Field field, ForestView view, Period period, int hour)
    {
        if (!_beings.Any(b => b.Kind == ForestCreatureKind.Keeper))
        {
            Spawn(field, ForestCreatureKind.Keeper, 1, period, hour);
        }

        foreach (ForestCreatureKind kind in KindOrder)
        {
            int wanted = WantedCount(field, view, kind);
            foreach (Being extra in _beings.Where(b => b.Kind == kind && b.Index > wanted).ToList())
            {
                _beings.Remove(extra);
            }

            for (int index = 1; index <= wanted; index++)
            {
                if (!_beings.Any(b => b.Kind == kind && b.Index == index))
                {
                    Spawn(field, kind, index, period, hour);
                }
            }
        }

        _beings.Sort((a, b) => a.Kind != b.Kind ? a.Kind.CompareTo(b.Kind) : a.Index.CompareTo(b.Index));
    }

    private static int WantedCount(Field field, ForestView view, ForestCreatureKind kind) => kind switch
    {
        ForestCreatureKind.Hare => Math.Min(3, field.Plants.Count / 5),
        ForestCreatureKind.Squirrel => Math.Min(2, field.Trees.Count / 6),
        ForestCreatureKind.Hedgehog => field.Bushes.Count >= 2 ? 1 : 0,
        ForestCreatureKind.Deer => field.Plants.Count >= 25 && view.Size >= 10 ? 1 : 0,
        _ => 0,
    };

    private void Spawn(Field field, ForestCreatureKind kind, int index, Period period, int hour)
    {
        Being being = new(kind == ForestCreatureKind.Keeper ? "keeper" : $"{kind.ToString().ToLowerInvariant()}-{index}", kind, index);
        int tile;
        if (kind == ForestCreatureKind.Keeper)
        {
            tile = field.Home;
            being.Period = period;
            being.Activity = period == Period.Sleep ? Indoors : "idle";
        }
        else
        {
            List<int> spots = [.. SpawnTiles(field, kind).Where(t => !IsOccupied(field, t, null) && t != field.Home)];
            if (spots.Count == 0)
            {
                spots = [.. field.FreeTiles.Where(t => !IsOccupied(field, t, null))];
            }

            if (spots.Count == 0)
            {
                return;
            }

            tile = spots[Pick(being, 1, spots.Count)];
            being.Activity = RestingActivity(kind, hour);
        }

        being.Column = tile % field.Size;
        being.Row = tile / field.Size;
        being.X = being.Column;
        being.Z = being.Row;
        being.Heading = Roll(being, 42) * 360;
        _beings.Add(being);
        Settle(field, being, true);
    }

    private static IEnumerable<int> SpawnTiles(Field field, ForestCreatureKind kind) => kind switch
    {
        ForestCreatureKind.Hare => NeighborsOfAll(field, field.Plants),
        ForestCreatureKind.Squirrel => NeighborsOfAll(field, field.Trees),
        ForestCreatureKind.Hedgehog => NeighborsOfAll(field, field.Bushes),
        _ => field.FreeTiles,
    };

    private static string RestingActivity(ForestCreatureKind kind, int hour)
    {
        bool night = IsNight(hour);
        return kind switch
        {
            ForestCreatureKind.Hare => night ? Sleep : "idle",
            ForestCreatureKind.Squirrel => night ? Sleep : "idle",
            ForestCreatureKind.Hedgehog => IsHedgehogActive(hour) ? "sniff" : "curl",
            _ => night ? "rest" : "graze",
        };
    }

    private static bool IsNight(int hour) => hour >= 22 || hour < 6;

    private static bool IsHedgehogActive(int hour) => hour >= 20 || hour < 6;

    // ---- shared mechanics ----------------------------------------------------------------------------------------

    private double Roll(Being being, int salt) =>
        ForestMeshes.Noise(unchecked((_seed * 31) + ((int)_tick * 7919) + (being.Index * 104729) + ((int)being.Kind * 1299709) + (salt * 15485863)));

    private int Pick(Being being, int salt, int count) => Math.Min(count - 1, (int)(Roll(being, salt) * count));

    private int Range(Being being, int salt, int low, int high) => low + Pick(being, salt, high - low + 1);

    private bool IsOccupied(Field field, int tile, Being? except) =>
        _beings.Any(o => o != except && o.Column == tile % field.Size && o.Row == tile / field.Size);

    private static int[] Distances(Field field, int from, Func<int, bool>? avoid = null)
    {
        int[] distance = new int[field.Size * field.Size];
        Array.Fill(distance, -1);
        Queue<int> queue = new();
        distance[from] = 0;
        queue.Enqueue(from);
        while (queue.Count > 0)
        {
            int tile = queue.Dequeue();
            foreach (int next in FreeNeighbors(field, tile))
            {
                if (distance[next] < 0 && (avoid is null || !avoid(next)))
                {
                    distance[next] = distance[tile] + 1;
                    queue.Enqueue(next);
                }
            }
        }

        return distance;
    }

    private static IEnumerable<int> FreeNeighbors(Field field, int tile)
    {
        foreach ((int dc, int dr) in Directions)
        {
            int column = (tile % field.Size) + dc;
            int row = (tile / field.Size) + dr;
            if (field.IsFree(column, row))
            {
                yield return (row * field.Size) + column;
            }
        }
    }

    private static List<int> NeighborsOfAll(Field field, IEnumerable<int> tiles)
    {
        SortedSet<int> result = [];
        foreach (int tile in tiles)
        {
            result.UnionWith(FreeNeighbors(field, tile));
        }

        return [.. result];
    }

    private static int Manhattan(Being a, Being b) => Math.Abs(a.Column - b.Column) + Math.Abs(a.Row - b.Row);

    private static int Chebyshev(Being a, Being b) => Math.Max(Math.Abs(a.Column - b.Column), Math.Abs(a.Row - b.Row));

    private static int TileOf(Field field, Being being) => (being.Row * field.Size) + being.Column;

    private static void Start(Being being, string activity, int steps)
    {
        being.Set(activity);
        being.Remaining = steps - 1;
    }

    private static void GoTo(Field field, Being being, int tile, string moveActivity, string? arrival, int steps)
    {
        if (tile == TileOf(field, being))
        {
            Start(being, arrival ?? "idle", arrival is null ? 2 : steps);
            return;
        }

        being.Goal = tile;
        being.Route = null;
        being.MoveActivity = moveActivity;
        being.Arrival = arrival;
        being.ArrivalSteps = steps;
    }

    private void Walk(Field field, Being being, int tile)
    {
        being.Reset();
        GoTo(field, being, tile, MoveActivity(being.Kind), null, 0);
        AdvanceGoal(field, being);
    }

    private bool AdvanceGoal(Field field, Being being)
    {
        if (being.Goal < 0)
        {
            return false;
        }

        int here = TileOf(field, being);
        if (being.Route is null ? here == being.Goal : being.Route.Finished)
        {
            string? arrival = being.Arrival;
            int steps = being.ArrivalSteps;
            being.Reset();
            if (arrival is null || HasStaleTask(field, being))
            {
                return false;
            }

            Start(being, arrival, steps);
            return true;
        }

        Route? route = field.IsFree(being.Goal % field.Size, being.Goal / field.Size) ? being.Route ?? PlanRoute(field, being, here) : null;
        if (route is null)
        {
            being.Reset();
            return false;
        }

        being.Route = route;
        being.Set(being.MoveActivity);
        (bool advanced, Being? blocker) = Travel(field, being, route, here);
        if (advanced)
        {
            being.Blocked = 0;
            return true;
        }

        if (blocker is not null)
        {
            blocker.Yield = blocker.Kind != ForestCreatureKind.Keeper;
        }
        else
        {
            being.Route = null;
        }

        if (++being.Blocked >= 3)
        {
            being.Reset();
        }

        return true;
    }

    private Route? PlanRoute(Field field, Being being, int here)
    {
        List<int> tiles = TilePath(field, being, here);
        if (tiles.Count < 2)
        {
            return null;
        }

        List<(double X, double Z)> waypoints = [(being.X, being.Z)];
        for (int i = 1; i < tiles.Count; i++)
        {
            double wobble = i == tiles.Count - 1 ? 0.15 : 0.22;
            int key = unchecked((_seed * 31) + (being.Index * 104729) + ((int)being.Kind * 1299709) + (tiles[i] * 7919) + (being.Goal * 15485863));
            waypoints.Add(((tiles[i] % field.Size) + ((ForestMeshes.Noise(key) - 0.5) * 2 * wobble), (tiles[i] / field.Size) + ((ForestMeshes.Noise(key + 1) - 0.5) * 2 * wobble)));
        }

        return Route.Through(waypoints);
    }

    private List<int> TilePath(Field field, Being being, int here)
    {
        if (being.Kind == ForestCreatureKind.Keeper && ForestKeeperPlanner.Path(WorldOf(field, being), here, being.Goal, new HashSet<int>(_beings.Where(b => b != being).Select(b => TileOf(field, b)))) is { } walk)
        {
            return [.. walk];
        }

        int[] toGoal = Distances(field, being.Goal, t => t != here && IsOccupied(field, t, being));
        if (toGoal[here] < 0)
        {
            toGoal = Distances(field, being.Goal);
        }

        List<int> path = [here];
        if (toGoal[here] <= 0)
        {
            return path;
        }

        int current = here;
        int previous = -1;
        while (current != being.Goal)
        {
            List<int> options = [.. FreeNeighbors(field, current).Where(n => toGoal[n] == toGoal[current] - 1)];
            int ahead = previous < 0 ? -1 : (2 * current) - previous;
            bool straight = options.Contains(ahead) && ForestMeshes.Noise(unchecked((_seed * 17) + (current * 7919) + (being.Index * 31))) < 0.7;
            int next = straight ? ahead : options[(int)((_tick + being.Index + path.Count) % options.Count)];
            path.Add(next);
            previous = current;
            current = next;
        }

        return path;
    }

    private (bool Advanced, Being? Blocker) Travel(Field field, Being being, Route route, int here)
    {
        double speed = SpeedOf(being);
        double aim = Math.Min(route.Length, route.Position + speed);
        foreach (double s in Candidates(route, aim, speed))
        {
            (double x, double z) = route.At(s);
            int column = (int)Math.Floor(x + 0.5);
            int row = (int)Math.Floor(z + 0.5);
            int tile = (row * field.Size) + column;
            bool sameTile = tile == here;
            bool neighbor = Math.Abs(column - being.Column) + Math.Abs(row - being.Row) == 1 && field.IsFree(column, row);
            if (Math.Abs(x - column) > MaxOffset || Math.Abs(z - row) > MaxOffset || !(sameTile || neighbor))
            {
                continue;
            }

            Being? other = sameTile ? null : _beings.FirstOrDefault(o => o != being && TileOf(field, o) == tile);
            if (other is not null)
            {
                return (false, other);
            }

            if (Math.Abs(x - being.X) + Math.Abs(z - being.Z) > 1e-6)
            {
                Turn(being, AngleTo(being.X, being.Z, x, z), MaxTurn);
            }

            (being.X, being.Z, route.Position) = (x, z, s);
            (being.Column, being.Row, being.Moved) = (column, row, true);
            return (true, null);
        }

        return (false, null);
    }

    private static IEnumerable<double> Candidates(Route route, double aim, double speed)
    {
        for (double extra = 0; extra <= 0.3; extra += 0.02)
        {
            yield return Math.Min(route.Length, aim + extra);
        }

        for (double back = 0.05; back < speed; back += 0.05)
        {
            yield return Math.Max(route.Position, aim - back);
        }
    }

    private static double SpeedOf(Being being) => being.Kind switch
    {
        ForestCreatureKind.Keeper => being.Activity == "carry" ? 0.35 : 0.45,
        ForestCreatureKind.Hare => 0.7,
        ForestCreatureKind.Squirrel => 0.8,
        ForestCreatureKind.Deer => 0.5,
        _ => 0.2,
    };

    // ---- heading and standing still --------------------------------------------------------------------------------

    private const double MaxTurn = 70;
    private const double MaxOffset = 0.39;
    private const double MaxSpotOffset = 0.3;

    private static double AngleTo(double fromX, double fromZ, double toX, double toZ) => Math.Atan2(toZ - fromZ, toX - fromX) * 180 / Math.PI;

    private static void Turn(Being being, double desired, double limit)
    {
        double delta = (((desired - being.Heading) % 360) + 540) % 360 - 180;
        being.Heading = (((being.Heading + Math.Clamp(delta, -limit, limit)) % 360) + 360) % 360;
    }

    private static bool Restless(string activity) => activity is "idle" or "sit" or "read" or "eat" or "graze" or "sniff" or "stretch";

    private void Settle(Field field, Being being, bool instant)
    {
        if (being.Moved)
        {
            being.Settled = null;
            return;
        }

        if (being.Settled != being.Activity)
        {
            being.Settled = being.Activity;
            bool inside = being.Activity == Indoors;
            being.SpotX = inside ? 0 : (Roll(being, 40) - 0.5) * 0.5;
            being.SpotZ = inside ? 0 : (Roll(being, 41) - 0.5) * 0.5;
        }
        else if (Restless(being.Activity) && Roll(being, 33) < 0.15)
        {
            being.SpotX = Math.Clamp(being.SpotX + ((Roll(being, 34) - 0.5) * 0.2), -MaxSpotOffset, MaxSpotOffset);
            being.SpotZ = Math.Clamp(being.SpotZ + ((Roll(being, 35) - 0.5) * 0.2), -MaxSpotOffset, MaxSpotOffset);
        }

        double reach = instant ? double.MaxValue : 0.25;
        (being.X, being.Z) = (Approach(being.X, being.Column + being.SpotX, reach), Approach(being.Z, being.Row + being.SpotZ, reach));

        if (FacingTarget(field, being) is var (x, z))
        {
            Turn(being, AngleTo(being.X, being.Z, x, z), instant ? 360 : MaxTurn);
        }
        else if (Restless(being.Activity) && Roll(being, 31) < 0.25)
        {
            Turn(being, being.Heading + ((Roll(being, 32) - 0.5) * 70), MaxTurn);
        }
    }

    private static double Approach(double value, double target, double reach) => value + Math.Clamp(target - value, -reach, reach);

    private (double X, double Z)? FacingTarget(Field field, Being being)
    {
        if (being.Kind == ForestCreatureKind.Keeper && being.Activity == Indoors)
        {
            IEnumerable<int> home = field.Hut >= 0 ? [field.Hut] : field.Decor("cabin");
            return Nearest(field, being, home, field.Size);
        }

        if (being.Kind == ForestCreatureKind.Keeper && being.Task is { } task && task.Activity == being.Activity)
        {
            return (task.Target % field.Size, task.Target / field.Size);
        }

        if (being.Activity is "feed" or "wave")
        {
            return NearestBeing(being, b => b.Kind != ForestCreatureKind.Keeper, being.Activity == "wave" ? 3 : 2);
        }

        if (being.Activity == "alert")
        {
            return NearestBeing(being, b => b.Kind == ForestCreatureKind.Keeper, 4);
        }

        IEnumerable<int> targets = (being.Kind, being.Activity) switch
        {
            (ForestCreatureKind.Keeper, "fish") => field.Decor("pond"),
            (ForestCreatureKind.Keeper, "sweep") => field.PathTiles,
            (ForestCreatureKind.Keeper, "sit" or "read" or "eat") => Places[being.Activity].SelectMany(field.Decor).Concat(field.Trees),
            (not ForestCreatureKind.Keeper, "eat" or "graze" or "sniff") => field.Plants,
            _ => [],
        };

        return Nearest(field, being, targets, 2);
    }

    private static (double X, double Z)? Nearest(Field field, Being being, IEnumerable<int> tiles, int radius)
    {
        (double X, double Z)? best = null;
        double bestDistance = double.MaxValue;
        foreach (int tile in tiles)
        {
            int column = tile % field.Size;
            int row = tile / field.Size;
            double distance = Math.Sqrt(Math.Pow(column - being.X, 2) + Math.Pow(row - being.Z, 2));
            if (Math.Max(Math.Abs(column - being.Column), Math.Abs(row - being.Row)) <= radius && distance < bestDistance)
            {
                best = (column, row);
                bestDistance = distance;
            }
        }

        return best;
    }

    private (double X, double Z)? NearestBeing(Being being, Func<Being, bool> match, int radius)
    {
        Being? best = _beings.Where(o => o != being && match(o) && Math.Max(Math.Abs(o.Column - being.Column), Math.Abs(o.Row - being.Row)) <= radius)
            .MinBy(o => Math.Pow(o.X - being.X, 2) + Math.Pow(o.Z - being.Z, 2));
        return best is null ? null : (best.X, best.Z);
    }

    // ---- keeper --------------------------------------------------------------------------------------------------

    private static Period PeriodOf(int hour) => hour switch
    {
        >= 22 or < 6 => Period.Sleep,
        6 => Period.Wake,
        12 => Period.Meal,
        >= 17 => Period.Leisure,
        _ => Period.Work,
    };

    private void StepKeeper(Field field, Being keeper, Period period, int hour)
    {
        if (period != keeper.Period)
        {
            keeper.Period = period;
            keeper.Reset();
            keeper.CarryNext = false;
            keeper.Plan.Clear();
            keeper.Task = null;
        }

        if (keeper.FeedCooldown > 0)
        {
            keeper.FeedCooldown--;
        }

        if (period == Period.Work && keeper.FeedCooldown == 0 && TryFeed(keeper))
        {
            return;
        }

        if (keeper.Remaining > 0)
        {
            keeper.Remaining--;
            return;
        }

        if (AdvanceGoal(field, keeper))
        {
            return;
        }

        DecideKeeper(field, keeper, period, hour);
        AdvanceGoal(field, keeper);
    }

    private bool TryFeed(Being keeper)
    {
        Being? animal = null;
        foreach (Being other in _beings)
        {
            if (other.Kind != ForestCreatureKind.Keeper && Manhattan(keeper, other) <= 2 && (animal is null || Manhattan(keeper, other) < Manhattan(keeper, animal)))
            {
                animal = other;
            }
        }

        if (animal is null)
        {
            return false;
        }

        int steps = Range(keeper, 11, 3, 6);
        keeper.Reset();
        keeper.Task = null;
        Start(keeper, "feed", steps);
        keeper.FeedCooldown = steps + 15;
        animal.Reset();
        animal.Fed = steps;
        animal.Set(EatingActivity(animal.Kind));
        return true;
    }

    private static string EatingActivity(ForestCreatureKind kind) => kind switch
    {
        ForestCreatureKind.Deer => "graze",
        ForestCreatureKind.Hedgehog => "sniff",
        _ => "eat",
    };

    private void DecideKeeper(Field field, Being keeper, Period period, int hour)
    {
        int here = TileOf(field, keeper);
        switch (period)
        {
            case Period.Sleep:
                GoTo(field, keeper, field.Home, "walk", Indoors, 10);
                break;
            case Period.Wake:
                bool waking = keeper.Activity is Indoors or Sleep;
                Start(keeper, waking ? "stretch" : "idle", waking ? 4 : 15);
                break;
            case Period.Meal:
                int table = PlaceFor(field, keeper, Distances(field, here), "eat");
                GoTo(field, keeper, table >= 0 ? table : field.Home, "walk", "eat", 12);
                break;
            case Period.Work:
                DecideWork(field, keeper, here, hour);
                break;
            default:
                DecideLeisure(field, keeper, here);
                break;
        }
    }

    private void DecideWork(Field field, Being keeper, int here, int hour)
    {
        if (keeper.Task is { } finished)
        {
            if (!HasStaleTask(field, keeper))
            {
                _planner.Done(finished, _tick);
            }

            keeper.Task = null;
        }

        bool justChopped = keeper.CarryNext && keeper.Activity == "chop";
        keeper.CarryNext = false;
        if (justChopped && StartCarry(field, keeper, here))
        {
            return;
        }

        KeeperWorld world = WorldOf(field, keeper);
        while (keeper.Plan.Count > 0 && !ForestKeeperPlanner.IsValid(world, keeper.Plan.Peek()))
        {
            keeper.Plan.Dequeue();
        }

        if (keeper.Plan.Count == 0)
        {
            foreach (KeeperTask planned in _planner.Plan(world, here, hour, _tick))
            {
                keeper.Plan.Enqueue(planned);
            }
        }

        if (keeper.Plan.Count == 0)
        {
            Wander(field, keeper, Distances(field, here));
            return;
        }

        KeeperTask task = keeper.Plan.Dequeue();
        keeper.Task = task;
        keeper.CarryNext = task.Goal == KeeperGoal.Clear;
        GoTo(field, keeper, task.Stand, "walk", task.Activity, task.Steps);
    }

    private bool HasStaleTask(Field field, Being being)
    {
        if (being.Kind != ForestCreatureKind.Keeper || being.Task is not { } task || ForestKeeperPlanner.IsValid(WorldOf(field, being), task))
        {
            return false;
        }

        being.Task = null;
        return true;
    }

    private KeeperWorld WorldOf(Field field, Being keeper)
    {
        KeeperPlant[] plants = [.. field.Things.Where(t => t.Value.Species.Kind != ForestKind.Decoration).OrderBy(t => t.Key)
            .Select(t => new KeeperPlant(t.Key, t.Value.Species.Kind == ForestKind.Tree, t.Value.Object.StageValue, !t.Value.IsAlive))];
        int[] gather = [.. field.Bushes.Concat(field.Decor("mushrooms")).Concat(field.Decor("flowers")).Order()];
        HashSet<int> occupied = [.. _beings.Where(b => b != keeper).Select(b => TileOf(field, b))];
        return new KeeperWorld(field.Size, field.Blocked, plants, field.PathTiles, gather, occupied);
    }

    private bool Reachable(Field field, Being being, int[] reach, int tile) =>
        reach[tile] >= 0 && (reach[tile] == 0 || !IsOccupied(field, tile, being));

    private bool StartCarry(Field field, Being keeper, int here)
    {
        int pile = PlaceFor(field, keeper, Distances(field, here), "carry");
        if (pile < 0)
        {
            int[] toHome = Distances(field, field.Home);
            pile = here;
            for (int i = 0; i < 3 && toHome[pile] > 0; i++)
            {
                pile = FreeNeighbors(field, pile).First(n => toHome[n] == toHome[pile] - 1);
            }
        }

        if (pile == here)
        {
            return false;
        }

        GoTo(field, keeper, pile, "carry", null, 0);
        return true;
    }

    private void DecideLeisure(Field field, Being keeper, int here)
    {
        int[] reach = Distances(field, here);
        if (keeper.Activity != "wave" && _beings.Any(b => b.Kind != ForestCreatureKind.Keeper && Manhattan(keeper, b) <= 3))
        {
            Start(keeper, "wave", 3);
            return;
        }

        List<int> ponds = [.. NeighborsOfAll(field, field.Decor("pond")).Where(t => Reachable(field, keeper, reach, t))];
        List<string> options = ["sit", "read", "idle", "wander", "sit", Sleep];
        if (ponds.Count > 0)
        {
            options.AddRange(["fish", "fish"]);
        }

        string option = options[Pick(keeper, 5, options.Count)];
        int steps = Range(keeper, 6, 5, 15);
        switch (option)
        {
            case "idle":
                Start(keeper, "idle", Range(keeper, 6, 3, 8));
                break;
            case "wander":
                Wander(field, keeper, reach);
                break;
            case "fish":
                GoTo(field, keeper, ponds[Pick(keeper, 7, ponds.Count)], "walk", "fish", steps);
                break;
            default:
                int seat = PlaceFor(field, keeper, reach, option);
                int shade = NearestStand(field, keeper, reach, field.MatureTrees);
                int spot = (option == "read" ? 0 : Pick(keeper, 8, 3)) switch
                {
                    0 => seat >= 0 ? seat : shade,
                    1 => shade >= 0 ? shade : seat,
                    _ => -1,
                };
                if (spot >= 0)
                {
                    GoTo(field, keeper, spot, "walk", option, steps);
                }
                else
                {
                    Start(keeper, option, steps);
                }

                break;
        }
    }

    private void Wander(Field field, Being keeper, int[] reach)
    {
        List<int> spots = [.. WanderTiles(field).Where(t => reach[t] > 0 && !IsOccupied(field, t, keeper))];
        if (spots.Count == 0 || Pick(keeper, 9, 2) == 0)
        {
            Start(keeper, "idle", Range(keeper, 10, 2, 5));
            return;
        }

        GoTo(field, keeper, spots[Pick(keeper, 12, spots.Count)], "walk", null, 0);
    }

    private static IReadOnlyList<int> WanderTiles(Field field)
    {
        List<int> beside = NeighborsOfAll(field, field.Plants);
        return beside.Count > 0 ? beside : field.FreeTiles;
    }

    // The stand next to the first kind of place in Places[activity] that the forest has; -1 sends the caller to its own fallback.
    private int PlaceFor(Field field, Being being, int[] reach, string activity)
    {
        foreach (string place in Places[activity])
        {
            int stand = NearestStand(field, being, reach, field.Decor(place));
            if (stand >= 0)
            {
                return stand;
            }
        }

        return -1;
    }

    private int NearestStand(Field field, Being being, int[] reach, IEnumerable<int> objects)
    {
        int best = -1;
        foreach (int tile in NeighborsOfAll(field, objects))
        {
            if (Reachable(field, being, reach, tile) && (best < 0 || reach[tile] < reach[best]))
            {
                best = tile;
            }
        }

        return best;
    }

    // ---- animals -------------------------------------------------------------------------------------------------

    private void StepAnimal(Field field, Being animal, int hour)
    {
        if (animal.Fed > 0)
        {
            animal.Fed--;
            return;
        }

        if (animal.Yield)
        {
            animal.Yield = false;
            StepAside(field, animal);
            return;
        }

        Being? keeper = _beings.FirstOrDefault(b => b.Kind == ForestCreatureKind.Keeper);
        if (keeper is not null && keeper.Activity is not (Sleep or Indoors) && Chebyshev(keeper, animal) <= 1)
        {
            React(field, animal, keeper);
            return;
        }

        if (keeper is not null && TileOf(field, animal) == field.Home && TileOf(field, keeper) != field.Home)
        {
            StepAside(field, animal);
            return;
        }

        if (IsNight(hour) && animal.Kind != ForestCreatureKind.Hedgehog)
        {
            animal.Reset();
            animal.Set(RestingActivity(animal.Kind, hour));
            return;
        }

        if (animal.Kind == ForestCreatureKind.Hedgehog && !IsHedgehogActive(hour))
        {
            StepSleepyHedgehog(animal);
            return;
        }

        if (animal.Remaining > 0)
        {
            animal.Remaining--;
            return;
        }

        if (AdvanceGoal(field, animal))
        {
            return;
        }

        DecideAnimal(field, animal, hour);
        AdvanceGoal(field, animal);
    }

    private void StepSleepyHedgehog(Being hedgehog)
    {
        hedgehog.Goal = -1;
        if (hedgehog.Remaining > 0)
        {
            hedgehog.Remaining--;
        }
        else if (Roll(hedgehog, 13) < 0.1)
        {
            Start(hedgehog, "sniff", 2);
        }
        else
        {
            hedgehog.Set("curl");
        }
    }

    private static string MoveActivity(ForestCreatureKind kind) => kind switch
    {
        ForestCreatureKind.Hare => "hop",
        ForestCreatureKind.Squirrel => "run",
        _ => "walk",
    };

    private void StepAside(Field field, Being animal)
    {
        List<int> options = [.. FreeNeighbors(field, TileOf(field, animal)).Where(t => !IsOccupied(field, t, animal))];
        if (options.Count > 0)
        {
            Walk(field, animal, options[Pick(animal, 14, options.Count)]);
        }
    }

    private void React(Field field, Being animal, Being keeper)
    {
        animal.Reset();
        switch (animal.Kind)
        {
            case ForestCreatureKind.Hedgehog:
                Start(animal, "curl", 3);
                break;
            case ForestCreatureKind.Squirrel:
                RunToAnotherTree(field, animal, keeper);
                break;
            default:
                if (animal.Activity != "alert")
                {
                    animal.Set("alert");
                }
                else
                {
                    Flee(field, animal, keeper);
                }

                break;
        }
    }

    private void Flee(Field field, Being animal, Being keeper)
    {
        int best = -1;
        int bestDistance = -1;
        foreach (int tile in FreeNeighbors(field, TileOf(field, animal)))
        {
            int distance = Math.Abs((tile % field.Size) - keeper.Column) + Math.Abs((tile / field.Size) - keeper.Row);
            if (!IsOccupied(field, tile, animal) && distance > bestDistance)
            {
                best = tile;
                bestDistance = distance;
            }
        }

        if (best >= 0)
        {
            Walk(field, animal, best);
        }
    }

    private void RunToAnotherTree(Field field, Being animal, Being keeper)
    {
        int here = TileOf(field, animal);
        int[] reach = Distances(field, here);
        List<int> spots = [.. NeighborsOfAll(field, field.Trees).Where(t => t != here && reach[t] > 0 && !IsOccupied(field, t, animal)
            && Math.Max(Math.Abs((t % field.Size) - keeper.Column), Math.Abs((t / field.Size) - keeper.Row)) > 1)];
        if (spots.Count == 0)
        {
            animal.Set("idle");
            return;
        }

        GoTo(field, animal, spots[Pick(animal, 15, spots.Count)], "run", "idle", 2);
        AdvanceGoal(field, animal);
    }

    private void DecideAnimal(Field field, Being animal, int hour)
    {
        int here = TileOf(field, animal);
        int[] reach = Distances(field, here);
        IEnumerable<int> pool = animal.Kind switch
        {
            ForestCreatureKind.Hare when field.Plants.Count > 0 => NeighborsOfAll(field, field.Plants),
            ForestCreatureKind.Squirrel when field.Trees.Count > 0 => NeighborsOfAll(field, field.Trees),
            _ => WanderTiles(field),
        };

        List<int> spots = [.. pool.Where(t => t != here && t != field.Home && reach[t] > 0 && !IsOccupied(field, t, animal))];
        if (spots.Count == 0)
        {
            string rest = RestingActivity(animal.Kind, hour);
            Start(animal, rest == Sleep ? "idle" : rest, 3);
            return;
        }

        int spot = spots[Pick(animal, 16, spots.Count)];
        (string arrival, int steps) = Arrival(field, animal, spot, hour);
        GoTo(field, animal, spot, MoveActivity(animal.Kind), arrival, steps);
    }

    private (string Activity, int Steps) Arrival(Field field, Being animal, int tile, int hour)
    {
        switch (animal.Kind)
        {
            case ForestCreatureKind.Hare:
                return Beside(field, tile, t => field.Things.TryGetValue(t, out Thing? thing) && (HareFood.Contains(thing.Species.Id) || (thing.Species.Kind == ForestKind.Bush && thing.IsAlive)))
                    ? ("eat", Range(animal, 17, 4, 10))
                    : ("idle", Range(animal, 17, 2, 5));
            case ForestCreatureKind.Squirrel:
                return Beside(field, tile, t => field.Things.TryGetValue(t, out Thing? thing) && thing.IsAlive && SquirrelFood.Contains(thing.Species.Id))
                    ? ("eat", Range(animal, 17, 3, 8))
                    : ("idle", Range(animal, 17, 2, 4));
            case ForestCreatureKind.Hedgehog:
                return ("sniff", Range(animal, 17, 3, 8));
            default:
                bool dawnOrDusk = (hour >= 5 && hour < 8) || (hour >= 17 && hour < 21);
                return Roll(animal, 18) < (dawnOrDusk ? 0.85 : 0.5) ? ("graze", Range(animal, 17, 5, 12)) : ("alert", 2);
        }
    }

    private static bool Beside(Field field, int tile, Func<int, bool> match)
    {
        foreach ((int dc, int dr) in Directions)
        {
            int column = (tile % field.Size) + dc;
            int row = (tile / field.Size) + dr;
            if (field.Inside(column, row) && match((row * field.Size) + column))
            {
                return true;
            }
        }

        return false;
    }

    // ---- state ---------------------------------------------------------------------------------------------------

    private enum Period
    {
        Sleep,
        Wake,
        Work,
        Meal,
        Leisure,
    }

    private sealed record Thing(ForestSpecies Species, ForestObject Object)
    {
        public bool IsAlive => Species.Kind != ForestKind.Decoration && Object.StageValue != ForestStage.Withered;
    }

    private sealed class Route
    {
        private readonly List<(double X, double Z)> _points;
        private readonly List<double> _lengths = [0];

        private Route(List<(double X, double Z)> points)
        {
            _points = points;
            for (int i = 1; i < points.Count; i++)
            {
                _lengths.Add(_lengths[i - 1] + Math.Sqrt(Math.Pow(points[i].X - points[i - 1].X, 2) + Math.Pow(points[i].Z - points[i - 1].Z, 2)));
            }
        }

        public double Position { get; set; }

        public double Length => _lengths[^1];

        public bool Finished => Position >= Length - 1e-9;

        public static Route Through(List<(double X, double Z)> waypoints)
        {
            List<(double X, double Z)> points = [waypoints[0]];
            for (int i = 1; i < waypoints.Count - 1; i++)
            {
                (double X, double Z) from = Mid(waypoints[i - 1], waypoints[i]);
                (double X, double Z) to = Mid(waypoints[i], waypoints[i + 1]);
                for (int step = 0; step <= 6; step++)
                {
                    double t = step / 6.0;
                    double a = (1 - t) * (1 - t);
                    double b = 2 * t * (1 - t);
                    double c = t * t;
                    points.Add(((a * from.X) + (b * waypoints[i].X) + (c * to.X), (a * from.Z) + (b * waypoints[i].Z) + (c * to.Z)));
                }
            }

            points.Add(waypoints[^1]);
            return new Route(points);
        }

        public (double X, double Z) At(double distance)
        {
            int i = 1;
            while (i < _lengths.Count - 1 && _lengths[i] < distance)
            {
                i++;
            }

            double span = _lengths[i] - _lengths[i - 1];
            double t = span <= 1e-12 ? 1 : Math.Clamp((distance - _lengths[i - 1]) / span, 0, 1);
            return (_points[i - 1].X + ((_points[i].X - _points[i - 1].X) * t), _points[i - 1].Z + ((_points[i].Z - _points[i - 1].Z) * t));
        }

        private static (double X, double Z) Mid((double X, double Z) a, (double X, double Z) b) => ((a.X + b.X) / 2, (a.Z + b.Z) / 2);
    }

    private sealed class Being(string id, ForestCreatureKind kind, int index)
    {
        public string Id { get; } = id;

        public ForestCreatureKind Kind { get; } = kind;

        public int Index { get; } = index;

        public int Column { get; set; }

        public int Row { get; set; }

        public double X { get; set; }

        public double Z { get; set; }

        public double Heading { get; set; }

        public Route? Route { get; set; }

        public bool Moved { get; set; }

        public string? Settled { get; set; }

        public double SpotX { get; set; }

        public double SpotZ { get; set; }

        public string Activity { get; set; } = "idle";

        public int Remaining { get; set; }

        public int Goal { get; set; } = -1;

        public string MoveActivity { get; set; } = "walk";

        public string? Arrival { get; set; }

        public int ArrivalSteps { get; set; }

        public int Blocked { get; set; }

        public int Fed { get; set; }

        public int FeedCooldown { get; set; }

        public bool CarryNext { get; set; }

        public Queue<KeeperTask> Plan { get; } = new();

        public KeeperTask? Task { get; set; }

        public bool Yield { get; set; }

        public Period Period { get; set; }

        public void Set(string activity)
        {
            if (activity != Activity)
            {
                Activity = activity;
            }
        }

        public void Reset()
        {
            Goal = -1;
            Route = null;
            Arrival = null;
            Remaining = 0;
            Blocked = 0;
        }
    }

    private sealed class Field
    {
        private readonly Dictionary<string, List<int>> _decorations = [];

        public Field(ForestView view)
        {
            Size = Math.Max(0, view.Size);
            Blocked = new bool[Size * Size];
            foreach (ForestObject obj in view.Objects)
            {
                if (!Inside(obj.Column, obj.Row))
                {
                    continue;
                }

                ForestSpecies species = ForestCatalog.Find(obj.Species) ?? new ForestSpecies(obj.Species, obj.Species, ForestKind.Decoration, 0);
                int tile = (obj.Row * Size) + obj.Column;
                Blocked[tile] = true;
                Thing thing = new(species, obj);
                Things[tile] = thing;
                Classify(tile, thing);
            }

            foreach (ForestPathTile path in view.Paths.Where(p => Inside(p.Column, p.Row)))
            {
                Blocked[(path.Row * Size) + path.Column] = true;
                PathTiles.Add((path.Row * Size) + path.Column);
            }

            for (int tile = 0; tile < Blocked.Length; tile++)
            {
                if (!Blocked[tile])
                {
                    FreeTiles.Add(tile);
                }
            }

            (Hut, Home) = ChooseHome();
            if (Hut >= 0)
            {
                Blocked[Hut] = true;
                FreeTiles.Remove(Hut);
            }
        }

        public int Size { get; }

        public bool[] Blocked { get; }

        public Dictionary<int, Thing> Things { get; } = [];

        public List<int> FreeTiles { get; } = [];

        public List<int> Plants { get; } = [];

        public List<int> Trees { get; } = [];

        public List<int> Bushes { get; } = [];

        public List<int> MatureTrees { get; } = [];

        public List<int> PathTiles { get; } = [];

        public int Home { get; }

        public int Hut { get; }

        public bool Inside(int column, int row) => column >= 0 && row >= 0 && column < Size && row < Size;

        public bool IsFree(int column, int row) => Inside(column, row) && !Blocked[(row * Size) + column];

        public IReadOnlyList<int> Decor(string id) => _decorations.TryGetValue(id, out List<int>? tiles) ? tiles : [];

        private void Classify(int tile, Thing thing)
        {
            if (thing.Species.Kind == ForestKind.Decoration)
            {
                if (!_decorations.TryGetValue(thing.Species.Id, out List<int>? tiles))
                {
                    _decorations[thing.Species.Id] = tiles = [];
                }

                tiles.Add(tile);
                return;
            }

            if (!thing.IsAlive)
            {
                return;
            }

            Plants.Add(tile);
            (thing.Species.Kind == ForestKind.Tree ? Trees : Bushes).Add(tile);
            if (thing.Species.Kind == ForestKind.Tree && thing.Object.StageValue >= ForestStage.Mature)
            {
                MatureTrees.Add(tile);
            }
        }

        private (int Hut, int Door) ChooseHome()
        {
            if (FreeTiles.Count == 0)
            {
                return (-1, -1);
            }

            foreach (int cabin in Decor("cabin"))
            {
                List<int> around = NeighborsOfAll(this, [cabin]);
                if (around.Count > 0)
                {
                    return (-1, around[0]);
                }
            }

            int EdgeDistance(int tile) => Math.Min(Math.Min(tile % Size, tile / Size), Math.Min(Size - 1 - (tile % Size), Size - 1 - (tile / Size)));
            List<int> sites = [.. FreeTiles.Where(t => FreeNeighbors(this, t).Any())];
            if (sites.Count == 0)
            {
                return (-1, FreeTiles[0]);
            }

            int edge = sites.Min(EdgeDistance);
            List<int> nearEdge = [.. sites.Where(t => EdgeDistance(t) == edge)];
            int hut = nearEdge[(int)(ForestMeshes.Noise(Size * 977) * nearEdge.Count)];
            return (hut, FreeNeighbors(this, hut).OrderByDescending(EdgeDistance).First());
        }
    }
}
