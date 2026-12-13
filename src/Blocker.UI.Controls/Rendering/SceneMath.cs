using Avalonia;
using Avalonia.Media;
using Blocker.UI.Sdk;

namespace Blocker.UI.Controls.Rendering;

/// <summary>Which texture a polygon gets.</summary>
internal enum SceneMaterial
{
    /// <summary>Part of a scene item.</summary>
    Item,

    /// <summary>A tile top.</summary>
    Grass,

    /// <summary>Slab sides and pebbles.</summary>
    Soil,

    /// <summary>Small details drawn plain.</summary>
    Detail,
}

/// <summary>One shaded polygon of a projected scene, in unscaled screen units, in back-to-front drawing order.</summary>
/// <param name="Points">Screen vertices.</param>
/// <param name="Fill">Shaded colour.</param>
/// <param name="ItemId">Id of the scene item the polygon belongs to, or <see langword="null"/> for the ground.</param>
/// <param name="Surface">Texture class.</param>
/// <param name="Opacity">1 for solid faces, less for translucent ones.</param>
internal sealed record ScenePolygon(Point[] Points, Color Fill, string? ItemId, SceneMaterial Surface = SceneMaterial.Item, double Opacity = 1);

/// <summary>A soft contact shadow on the ground, in unscaled screen units.</summary>
/// <param name="Centre">Centre of the shadow ellipse.</param>
/// <param name="RadiusX">Horizontal radius.</param>
/// <param name="RadiusY">Vertical radius.</param>
internal readonly record struct SceneShadow(Point Centre, double RadiusX, double RadiusY);

/// <summary>A projected scene: polygons in drawing order, ground shadows and the bounds used to fit it into the control.</summary>
/// <param name="Polygons">Back-to-front polygons; ground polygons (no item) come first.</param>
/// <param name="Shadows">Soft contact shadows, drawn after the ground and before the items.</param>
/// <param name="CastShadows">Item faces projected onto the ground along the light; drawn as one translucent layer clipped to <paramref name="GroundOutline"/>.</param>
/// <param name="GroundOutline">Outline of the ground top, or empty without ground.</param>
/// <param name="Bounds">Bounds of the ground slab and the tallest object.</param>
internal sealed record SceneProjection(
    IReadOnlyList<ScenePolygon> Polygons,
    IReadOnlyList<SceneShadow> Shadows,
    IReadOnlyList<Point[]> CastShadows,
    Point[] GroundOutline,
    Rect Bounds);

/// <summary>
/// Isometric projection of a <see cref="UiScene"/>. World space: tile (c, r) covers x in c..c+1 and z in r..r+1, y up. The camera turns by
/// any yaw in degrees around the grid centre; light and view are fixed relative to the camera so every view is shaded the same way.
/// </summary>
internal static class SceneMath
{
    /// <summary>Screen x per unit of (x - z).</summary>
    public const double Cos30 = SceneCamera.Cos30;

    /// <summary>Screen y per unit of (x + z).</summary>
    public const double Sin30 = SceneCamera.Sin30;

    /// <summary>Screen y per unit of height; true isometric foreshortening of the vertical axis.</summary>
    public const double Vertical = SceneCamera.Vertical;

    /// <summary>Thickness of the ground slab below the tile tops.</summary>
    public const double GroundDepth = 0.35;

    // Direction towards the camera: the vector the projection maps to a single point (x = z, (x + z) * Sin30 = y * Vertical).
    private static readonly Vec3 ToCamera = new(1, 2 * Sin30 / Vertical, 1);

    // Fixed light from the upper left of the screen: tops brightest, left-facing sides lighter than right-facing ones.
    private static readonly Vec3 Light = new Vec3(0.3, 1.0, 0.6).Normalized();

    private static readonly Color Dirt = Color.FromRgb(0x8D, 0x6E, 0x63);
    private static readonly Color DeepDirt = Color.FromRgb(0x6D, 0x52, 0x48);
    private static readonly Color Pebble = Color.FromRgb(0xA8, 0x9F, 0x94);

    // Depth of the turf band at the top of the slab sides.
    private const double TurfDepth = 0.07;

    /// <summary>Models are drawn this much smaller than their tile so neighbours keep some breathing room.</summary>
    public const double ItemScale = 0.85;

    /// <summary>Projects the scene for the given camera yaw in degrees.</summary>
    public static SceneProjection Project(UiScene scene, double yawDegrees, IReadOnlyDictionary<string, (double X, double Z)>? offsets = null)
    {
        var view = new View(scene.Columns, scene.Rows, yawDegrees);
        Vec3 light = scene.Sun is { } sun ? SunLight(sun, yawDegrees) : Light;
        List<ScenePolygon> polygons = [];
        List<SceneShadow> shadows = [];
        List<Point[]> cast = [];
        double maxHeight = 0;
        if (scene.ShowGround)
        {
            AddGround(scene, view, polygons);
        }

        Dictionary<string, UiSceneModel> models = scene.Models.ToDictionary(m => m.Key, StringComparer.Ordinal);
        (double X, double Z) OffsetOf(UiSceneItem item) => offsets is not null && offsets.TryGetValue(item.Id, out (double X, double Z) o) ? o : (0, 0);
        foreach (UiSceneItem item in scene.Items.OrderBy(i => view.Depth(i.Column + 0.5 + OffsetOf(i).X, i.Row + 0.5 + OffsetOf(i).Z)))
        {
            (double offsetX, double offsetZ) = OffsetOf(item);
            if (!models.TryGetValue(item.Model, out UiSceneModel? model))
            {
                continue;
            }

            List<(double Depth, ScenePolygon Polygon)> faces = [];
            double itemHeight = 0;
            foreach (UiSceneFace face in model.Faces)
            {
                Vec3[] world = new Vec3[face.Points.Count / 3];
                for (int i = 0; i < world.Length; i++)
                {
                    (double x, double z) = Turn(face.Points[3 * i], face.Points[(3 * i) + 2], item.Rotation);
                    double scale = item.Scale * ItemScale;
                    double y = face.Points[(3 * i) + 1] * scale;
                    world[i] = view.ToCamera(item.Column + 0.5 + offsetX + (x * scale), y, item.Row + 0.5 + offsetZ + (z * scale));
                    maxHeight = Math.Max(maxHeight, y);
                    itemHeight = Math.Max(itemHeight, y);
                }

                if (scene.ShowGround && item.CastsShadow && world.Any(p => p.Y > 0.005))
                {
                    cast.Add(CastOnGround(world, light));
                }

                if (TryShade(world, ParseColour(face.Color), out Color fill, light))
                {
                    // Ambient occlusion: faces close to the ground (trunk bases, canopy undersides near it) get less sky light.
                    fill = Scale(fill, 0.74 + (0.26 * Math.Clamp(Centroid(world).Y / 0.55, 0, 1)));
                    faces.Add((Centroid(world).Dot(ToCamera), new ScenePolygon([.. world.Select(Screen)], fill, item.Id, Opacity: 1 - face.Transparency)));
                }
            }

            polygons.AddRange(faces.OrderBy(f => f.Depth).Select(f => f.Polygon));
            if (scene.ShowGround && item.CastsShadow && itemHeight > 0.02)
            {
                shadows.Add(Shadow(view, item, itemHeight, light, offsetX, offsetZ));
            }
        }

        Point[] outline = scene.ShowGround ? TileOutlineSpan(view, 0, 0, scene.Columns, scene.Rows) : [];
        return new SceneProjection(polygons, shadows, cast, outline, Bounds(view, scene.ShowGround, scene.AllowRotate, maxHeight));
    }

    /// <summary>The top outline of a tile, for selection and hover marks.</summary>
    public static Point[] TileOutline(int columns, int rows, double yawDegrees, int column, int row)
    {
        var view = new View(columns, rows, yawDegrees);
        return
        [
            Screen(view.ToCamera(column, 0, row)),
            Screen(view.ToCamera(column + 1, 0, row)),
            Screen(view.ToCamera(column + 1, 0, row + 1)),
            Screen(view.ToCamera(column, 0, row + 1)),
        ];
    }

    /// <summary>
    /// The neighbour of <paramref name="tile"/> that lies most nearly in the screen <paramref name="direction"/> at this yaw, or
    /// <paramref name="tile"/> itself when no neighbour on the grid lies that way.
    /// </summary>
    public static (int Column, int Row) StepTile(int columns, int rows, double yawDegrees, (int Column, int Row) tile, Vector direction)
    {
        Point from = TileCentre(columns, rows, yawDegrees, tile);
        (int Column, int Row) best = tile;
        double bestScore = 0;
        foreach ((int dc, int dr) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
        {
            (int Column, int Row) next = (tile.Column + dc, tile.Row + dr);
            if (next.Column < 0 || next.Row < 0 || next.Column >= columns || next.Row >= rows)
            {
                continue;
            }

            Vector step = TileCentre(columns, rows, yawDegrees, next) - from;
            double score = ((step.X * direction.X) + (step.Y * direction.Y)) / step.Length;
            if (score > bestScore)
            {
                best = next;
                bestScore = score;
            }
        }

        return best;
    }

    private static Point TileCentre(int columns, int rows, double yawDegrees, (int Column, int Row) tile)
    {
        Point[] outline = TileOutline(columns, rows, yawDegrees, tile.Column, tile.Row);
        return new Point(outline.Average(p => p.X), outline.Average(p => p.Y));
    }

    /// <summary>The tile under an unscaled screen point on the ground plane, or <see langword="null"/> outside the grid.</summary>
    public static (int Column, int Row)? TileAt(int columns, int rows, double yawDegrees, Point screen) =>
        SceneCamera.TileAt(columns, rows, yawDegrees, screen.X, screen.Y);

    /// <summary>Flat shading of a polygon; <see langword="false"/> when it faces away from the camera.</summary>
    public static bool TryShade(IReadOnlyList<Vec3> polygon, Color baseColour, out Color shaded) => TryShade(polygon, baseColour, out shaded, Light);

    private static bool TryShade(IReadOnlyList<Vec3> polygon, Color baseColour, out Color shaded, Vec3 light)
    {
        shaded = baseColour;
        Vec3 normal = Normal(polygon);
        if (normal.Dot(ToCamera) <= 1e-9)
        {
            return false;
        }

        double brightness = 0.5 + (0.55 * Math.Max(0, normal.Normalized().Dot(light)));
        shaded = Color.FromRgb(Channel(baseColour.R, brightness), Channel(baseColour.G, brightness), Channel(baseColour.B, brightness));
        return true;
    }

    /// <summary>Parses a validated <c>#RRGGBB</c> colour.</summary>
    public static Color ParseColour(string hex) => Color.FromRgb(
        Convert.ToByte(hex.Substring(1, 2), 16),
        Convert.ToByte(hex.Substring(3, 2), 16),
        Convert.ToByte(hex.Substring(5, 2), 16));

    /// <summary>Quarter turn(s) of a point around the vertical axis (counter-clockwise seen from above).</summary>
    public static (double X, double Z) Turn(double x, double z, int turns) => (turns & 3) switch
    {
        1 => (-z, x),
        2 => (-x, -z),
        3 => (z, -x),
        _ => (x, z),
    };

    // A planar shadow: each vertex slides down the light direction onto y = 0.
    private static Point[] CastOnGround(Vec3[] world, Vec3 light) =>
        [.. world.Select(p => Screen(new Vec3(p.X - (light.X * p.Y / light.Y), 0, p.Z - (light.Z * p.Y / light.Y))))];

    // The sun is fixed to the grid, so its direction turns with the camera like every other world vector.
    private static Vec3 SunLight(UiSceneSun sun, double yawDegrees)
    {
        double azimuth = sun.Azimuth * Math.PI / 180, elevation = sun.Elevation * Math.PI / 180;
        (double x, double z) = SceneCamera.Rotate(Math.Cos(azimuth) * Math.Cos(elevation), Math.Sin(azimuth) * Math.Cos(elevation), yawDegrees);
        return new Vec3(x, Math.Sin(elevation), z);
    }

    private static Point[] TileOutlineSpan(View view, int column, int row, int columns, int rows) =>
    [
        Screen(view.ToCamera(column, 0, row)),
        Screen(view.ToCamera(column + columns, 0, row)),
        Screen(view.ToCamera(column + columns, 0, row + rows)),
        Screen(view.ToCamera(column, 0, row + rows)),
    ];

    // The shadow falls away from the light (which comes from +x, +z in camera space), further for taller objects.
    private static SceneShadow Shadow(View view, UiSceneItem item, double height, Vec3 light, double offsetX, double offsetZ)
    {
        Vec3 centre = view.ToCamera(item.Column + 0.5 + offsetX, 0, item.Row + 0.5 + offsetZ);
        double reach = Math.Min(height, 2.2) * 0.09;
        double radius = Math.Clamp(0.24 + (height * 0.04), 0.24, 0.36) * Math.Min(item.Scale, 1.3) * ItemScale;
        double rise = Math.Max(light.Y, 0.5);
        Point at = Screen(new Vec3(centre.X - (light.X * reach / rise), 0, centre.Z - (light.Z * reach / rise)));
        return new SceneShadow(at, radius * Cos30 * Math.Sqrt(2), radius * Sin30 * Math.Sqrt(2));
    }

    private static Color Scale(Color c, double f) => Color.FromRgb(Channel(c.R, f), Channel(c.G, f), Channel(c.B, f));

    // Deterministic per-tile noise in 0..1 so the ground texture is stable across renders and camera turns.
    private static double Noise(int column, int row, int salt)
    {
        uint h = (uint)((column * 73856093) ^ (row * 19349663) ^ (salt * 83492791));
        h ^= h >> 13;
        h *= 0x5bd1e995;
        h ^= h >> 15;
        return (h & 0xFFFF) / 65535.0;
    }

    private static Point Screen(Vec3 p)
    {
        (double x, double y) = SceneCamera.Screen(p.X, p.Y, p.Z);
        return new Point(x, y);
    }

    private static void AddGround(UiScene scene, View view, List<ScenePolygon> polygons)
    {
        Color grass = ParseColour(scene.GroundColor);
        Color turf = Scale(grass, 0.72);
        int c = scene.Columns, r = scene.Rows;
        double d = GroundDepth, t = TurfDepth;
        foreach ((Vec3 a, Vec3 b, Vec3 cc, Vec3 dd) in Sides(c, r))
        {
            // Each side: a turf band, then soil fading to deeper soil towards the bottom.
            AddFace(view, polygons, [a, Down(a, t), Down(dd, t), dd], turf, SceneMaterial.Grass);
            AddFace(view, polygons, [Down(a, t), Down(a, d * 0.62), Down(dd, d * 0.62), Down(dd, t)], Dirt, SceneMaterial.Soil);
            AddFace(view, polygons, [Down(a, d * 0.62), Down(a, d), Down(dd, d), Down(dd, d * 0.62)], DeepDirt, SceneMaterial.Soil);
        }

        AddPebbles(view, polygons, c, r);
        for (int row = 0; row < r; row++)
        {
            for (int column = 0; column < c; column++)
            {
                Color tile = Scale(grass, 0.93 + (0.1 * Noise(column, row, 1)));
                AddFace(view, polygons, [new(column, 0, row), new(column, 0, row + 1), new(column + 1, 0, row + 1), new(column + 1, 0, row)], tile, SceneMaterial.Grass);
                AddTufts(view, polygons, column, row, Scale(grass, 0.78), Scale(grass, 1.12));
            }
        }
    }

    // The four slab sides as (top start, -, -, top end), wound so their outward normals face away from the slab.
    private static IEnumerable<(Vec3, Vec3, Vec3, Vec3)> Sides(int c, int r)
    {
        yield return (new(0, 0, r), default, default, new(c, 0, r));
        yield return (new(c, 0, r), default, default, new(c, 0, 0));
        yield return (new(c, 0, 0), default, default, new(0, 0, 0));
        yield return (new(0, 0, 0), default, default, new(0, 0, r));
    }

    private static Vec3 Down(Vec3 p, double depth) => p with { Y = p.Y - depth };

    private static void AddFace(View view, List<ScenePolygon> polygons, Vec3[] points, Color colour, SceneMaterial surface)
    {
        Vec3[] world = [.. points.Select(p => view.ToCamera(p.X, p.Y, p.Z))];
        if (TryShade(world, colour, out Color fill))
        {
            polygons.Add(new ScenePolygon([.. world.Select(Screen)], fill, null, surface));
        }
    }

    // A few small two-sided grass blades per tile; flat to the camera so they read at any turn.
    private static void AddTufts(View view, List<ScenePolygon> polygons, int column, int row, Color dark, Color light)
    {
        int count = 2 + (int)(Noise(column, row, 2) * 3);
        for (int i = 0; i < count; i++)
        {
            double x = column + 0.12 + (0.76 * Noise(column, row, 10 + i));
            double z = row + 0.12 + (0.76 * Noise(column, row, 20 + i));
            Vec3 c = view.ToCamera(x, 0, z);
            Point foot = Screen(c);
            double h = 0.05 + (0.04 * Noise(column, row, 30 + i));
            Color colour = i % 2 == 0 ? dark : light;
            foreach (double lean in new[] { -0.035, 0.0, 0.035 })
            {
                polygons.Add(new ScenePolygon(
                [
                    new(foot.X - 0.012, foot.Y),
                    new(foot.X + lean, foot.Y - (h * Vertical)),
                    new(foot.X + 0.012, foot.Y),
                ], colour, null, SceneMaterial.Detail));
            }
        }
    }

    // Pebbles embedded in the two front sides, only where the side faces the camera.
    private static void AddPebbles(View view, List<ScenePolygon> polygons, int c, int r)
    {
        foreach ((Vec3 a, _, _, Vec3 b) in Sides(c, r))
        {
            Vec3[] probe = [view.ToCamera(a.X, 0, a.Z), view.ToCamera(a.X, -1, a.Z), view.ToCamera(b.X, -1, b.Z)];
            if (!TryShade(probe, Pebble, out Color fill))
            {
                continue;
            }

            double length = Math.Max(Math.Abs(b.X - a.X), Math.Abs(b.Z - a.Z));
            for (int i = 0; i < (int)(length * 2); i++)
            {
                double f = (i + 0.3 + (0.4 * Noise(i, (int)a.X + (int)a.Z, 40))) / (length * 2);
                double y = -TurfDepth - 0.05 - ((GroundDepth - TurfDepth - 0.1) * Noise(i, (int)b.X, 41));
                Point p = Screen(view.ToCamera(a.X + ((b.X - a.X) * f), y, a.Z + ((b.Z - a.Z) * f)));
                double w = 0.025 + (0.02 * Noise(i, 3, 42));
                polygons.Add(new ScenePolygon([new(p.X - w, p.Y), new(p.X - (w * 0.5), p.Y - (w * 0.6)), new(p.X + (w * 0.6), p.Y - (w * 0.5)), new(p.X + w, p.Y + (w * 0.2)), new(p.X, p.Y + (w * 0.5))], fill, null, SceneMaterial.Detail));
            }
        }
    }

    private static Rect Bounds(View view, bool ground, bool rotatable, double maxHeight)
    {
        double bottom = ground ? -GroundDepth : 0;
        double top = Math.Max(maxHeight, 0.5);
        if (rotatable)
        {
            // The same box at every yaw, so the world does not pulse in size while it turns.
            (double halfWidth, double halfHeight) = SceneCamera.GroundHalfExtent(view.Columns, view.Rows);
            return new Rect(-halfWidth, -(halfHeight + (top * Vertical)), 2 * halfWidth, (2 * halfHeight) + ((top - bottom) * Vertical));
        }

        Point[] corners = [.. new[] { (0.0, 0.0), (view.Columns, 0.0), (view.Columns, view.Rows), (0.0, view.Rows) }
            .SelectMany(c => new[] { Screen(view.ToCamera(c.Item1, bottom, c.Item2)), Screen(view.ToCamera(c.Item1, top, c.Item2)) })];
        double left = corners.Min(p => p.X);
        double upper = corners.Min(p => p.Y);
        return new Rect(left, upper, corners.Max(p => p.X) - left, corners.Max(p => p.Y) - upper);
    }

    private static Vec3 Normal(IReadOnlyList<Vec3> polygon)
    {
        // Newell's method: robust for slightly non-planar polygons; the right-hand winding of the contract gives an outward normal.
        double nx = 0, ny = 0, nz = 0;
        for (int i = 0; i < polygon.Count; i++)
        {
            Vec3 a = polygon[i], b = polygon[(i + 1) % polygon.Count];
            nx += (a.Y - b.Y) * (a.Z + b.Z);
            ny += (a.Z - b.Z) * (a.X + b.X);
            nz += (a.X - b.X) * (a.Y + b.Y);
        }

        return new Vec3(nx, ny, nz);
    }

    private static Vec3 Centroid(Vec3[] points) =>
        new(points.Average(p => p.X), points.Average(p => p.Y), points.Average(p => p.Z));

    private static byte Channel(byte value, double factor) => (byte)Math.Clamp(Math.Round(value * factor), 0, 255);

    /// <summary>A world-space vector.</summary>
    internal readonly record struct Vec3(double X, double Y, double Z)
    {
        public double Dot(Vec3 o) => (X * o.X) + (Y * o.Y) + (Z * o.Z);

        public Vec3 Normalized()
        {
            double length = Math.Sqrt(Dot(this));
            return length < 1e-12 ? this : new Vec3(X / length, Y / length, Z / length);
        }
    }

    /// <summary>Camera yaw in degrees around the grid centre.</summary>
    private readonly record struct View(int Columns, int Rows, double Yaw)
    {
        public Vec3 ToCamera(double x, double y, double z)
        {
            (double tx, double tz) = SceneCamera.Rotate(x - (Columns / 2.0), z - (Rows / 2.0), Yaw);
            return new Vec3(tx, y, tz);
        }

        public double Depth(double x, double z) => SceneCamera.Depth(Columns, Rows, Yaw, x, z);
    }
}

/// <summary>Pure interpolation rules of Forest's motion: creature glides, hover fades, drag inertia and turn legs.</summary>
internal static class SceneMotion
{
    /// <summary>How long a moved item glides from its old to its new place.</summary>
    public static readonly TimeSpan GlideDuration = TimeSpan.FromMilliseconds(900);

    /// <summary>Largest jump, in tiles, that still glides; anything further snaps.</summary>
    public const double MaxGlideTiles = 1.5;

    /// <summary>Time constant of the yaw inertia after a drag is released.</summary>
    public static readonly TimeSpan InertiaTau = TimeSpan.FromMilliseconds(120);

    /// <summary>Window of the drag the release velocity is measured over.</summary>
    public static readonly TimeSpan VelocityWindow = TimeSpan.FromMilliseconds(80);

    private const double RestingDegreesPerSecond = 2;
    private static readonly TimeSpan HoverIn = Motion.Fast;
    private static readonly TimeSpan HoverOut = Motion.Exit;
    private static readonly TimeSpan MinTurn = TimeSpan.FromMilliseconds(200);

    /// <summary>The world centre of an item: its tile centre plus the middle of its model's x/z points, turned and scaled like the drawing.</summary>
    public static (double X, double Z) Centroid(UiSceneItem item, UiSceneModel model)
    {
        double sumX = 0, sumZ = 0;
        int count = 0;
        foreach (UiSceneFace face in model.Faces)
        {
            for (int i = 0; i + 2 < face.Points.Count; i += 3)
            {
                sumX += face.Points[i];
                sumZ += face.Points[i + 2];
                count++;
            }
        }

        double scale = item.Scale * SceneMath.ItemScale;
        (double x, double z) = count == 0 ? (0, 0) : SceneMath.Turn(sumX / count, sumZ / count, item.Rotation);
        return (item.Column + 0.5 + (x * scale), item.Row + 0.5 + (z * scale));
    }

    /// <summary>The offset (old minus new) to draw a moved item with, or <see langword="null"/> when it did not move or jumped too far.</summary>
    public static (double X, double Z)? GlideOffset((double X, double Z) old, (double X, double Z) current)
    {
        double dx = old.X - current.X, dz = old.Z - current.Z;
        double distance = Math.Sqrt((dx * dx) + (dz * dz));
        return distance < 1e-9 || distance > MaxGlideTiles ? null : (dx, dz);
    }

    /// <summary>The glide state of one item: where it was last placed and the offset it is still gliding away from.</summary>
    /// <param name="X">World x of the item's centre.</param>
    /// <param name="Z">World z of the item's centre.</param>
    /// <param name="OffsetX">Offset in x at <paramref name="Start"/>.</param>
    /// <param name="OffsetZ">Offset in z at <paramref name="Start"/>.</param>
    /// <param name="Start">When the glide began.</param>
    public readonly record struct Glide(double X, double Z, double OffsetX, double OffsetZ, TimeSpan Start)
    {
        /// <summary>Gets the offset still to be drawn at <paramref name="now"/>.</summary>
        /// <param name="now">The current time.</param>
        /// <returns>The remaining offset.</returns>
        public (double X, double Z) Remaining(TimeSpan now) => Decayed((OffsetX, OffsetZ), now - Start, GlideDuration);

        /// <summary>Gets whether the glide is still moving at <paramref name="now"/>.</summary>
        /// <param name="now">The current time.</param>
        /// <returns><see langword="true"/> while an offset remains.</returns>
        public bool IsActive(TimeSpan now) => (OffsetX != 0 || OffsetZ != 0) && now - Start < GlideDuration;
    }

    /// <summary>Carries the glides of the previous scene over to the new item centres: an item that moved glides from where it was last drawn.</summary>
    public static Dictionary<string, Glide> Reconcile(
        IReadOnlyDictionary<string, Glide> previous, IReadOnlyDictionary<string, (double X, double Z)> centres, TimeSpan now, bool animate)
    {
        Dictionary<string, Glide> result = [];
        foreach ((string id, (double x, double z)) in centres)
        {
            if (!animate || !previous.TryGetValue(id, out Glide before))
            {
                result[id] = new Glide(x, z, 0, 0, now);
            }
            else if (Math.Abs(before.X - x) < 1e-9 && Math.Abs(before.Z - z) < 1e-9)
            {
                result[id] = before;
            }
            else
            {
                (double shownX, double shownZ) = (before.X + before.Remaining(now).X, before.Z + before.Remaining(now).Z);
                (double X, double Z) offset = GlideOffset((shownX, shownZ), (x, z)) ?? (0, 0);
                result[id] = new Glide(x, z, offset.X, offset.Z, now);
            }
        }

        return result;
    }

    /// <summary>The glide offset left after <paramref name="elapsed"/>, easing to zero with a sine in-out.</summary>
    public static (double X, double Z) Decayed((double X, double Z) offset, TimeSpan elapsed, TimeSpan duration)
    {
        double progress = duration <= TimeSpan.Zero ? 1 : Math.Clamp(elapsed / duration, 0, 1);
        double remaining = 1 - (0.5 - (0.5 * Math.Cos(Math.PI * progress)));
        return progress >= 1 ? (0, 0) : (offset.X * remaining, offset.Z * remaining);
    }

    /// <summary>Moves the hover highlight amount (0 to 1) towards its target: in over 120 ms, out over 160 ms.</summary>
    public static double HoverStep(double amount, bool hovered, TimeSpan elapsed) => hovered
        ? Math.Min(1, amount + (elapsed / HoverIn))
        : Math.Max(0, amount - (elapsed / HoverOut));

    /// <summary>The yaw velocity in degrees per second at release, from (time, pointer x) samples; zero when the pointer rested for the whole window.</summary>
    public static double ReleaseVelocity(IReadOnlyList<(TimeSpan Time, double X)> samples, TimeSpan releasedAt)
    {
        var recent = samples.Where(s => releasedAt - s.Time <= VelocityWindow).ToList();
        if (recent.Count < 2)
        {
            return 0;
        }

        TimeSpan span = recent[^1].Time - recent[0].Time;
        return span <= TimeSpan.Zero ? 0 : -SceneCamera.DegreesPerPixel * (recent[^1].X - recent[0].X) / span.TotalSeconds;
    }

    /// <summary>One inertia step: the yaw advance in degrees and the velocity left, decaying exponentially.</summary>
    public static (double Advance, double Velocity) Inertia(double velocity, TimeSpan elapsed)
    {
        double tau = InertiaTau.TotalSeconds;
        double decay = Math.Exp(-elapsed.TotalSeconds / tau);
        return (velocity * tau * (1 - decay), velocity * decay);
    }

    /// <summary>Whether the inertia has slowed enough to stop.</summary>
    public static bool IsResting(double velocity) => Math.Abs(velocity) < RestingDegreesPerSecond;

    /// <summary>The length of a turn leg of <paramref name="degrees"/>: proportional to the angle, between 200 ms and <see cref="Motion.Turn"/>.</summary>
    public static TimeSpan TurnDuration(double degrees)
    {
        TimeSpan proportional = Motion.Turn * (Math.Abs(degrees) / 90);
        return proportional < MinTurn ? MinTurn : proportional > Motion.Turn ? Motion.Turn : proportional;
    }
}
