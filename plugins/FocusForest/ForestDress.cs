// Dresses scene models for the sky: the colour tint and one baked ground shadow that follows the sun. Pure and cached per tint and sun step.

using Blocker.UI.Sdk;

namespace FocusForest;

/// <summary>Tints models and bakes a sun shadow face into them.</summary>
public static class ForestDress
{
    private const int CombinationsKept = 8;
    private const int MaxFaces = 400;
    private const int MaxShadowVertices = 16;
    private const double ShadowHeight = 0.005;

    private static readonly object Gate = new();
    private static readonly List<string> Order = [];
    private static readonly Dictionary<string, Dictionary<string, UiSceneModel>> Cache = [];

    /// <summary>
    /// <paramref name="model"/> with every colour shifted by <paramref name="tint"/> and, when <paramref name="shadow"/> is given, one more face: the
    /// shadow of the whole model on the ground in <paramref name="shadowColour"/>, clipped to the model limits. The model is meant to stand
    /// with <paramref name="rotation"/> quarter turns, so the shadow is baked turned back; a shadowed copy keeps the key at rotation 0 and else has the key "&lt;key&gt;_r&lt;rotation&gt;".
    /// A model that already has 400 faces gets no shadow and keeps its key.
    /// </summary>
    public static UiSceneModel Dress(UiSceneModel model, ForestTint tint, ForestShadow? shadow, string shadowColour, int rotation)
    {
        bool shadowed = shadow is not null && model.Faces.Count < MaxFaces;
        if (tint.IsNone && !shadowed)
        {
            return model;
        }

        int turns = rotation & 3;
        string combination = $"{tint.Key}|{(shadowed ? shadow!.Key + shadowColour : "-")}";
        string entry = shadowed ? $"{model.Key}|{turns}" : model.Key;
        lock (Gate)
        {
            if (!Cache.TryGetValue(combination, out Dictionary<string, UiSceneModel>? byModel))
            {
                byModel = [];
                Cache[combination] = byModel;
                Order.Add(combination);
                if (Order.Count > CombinationsKept)
                {
                    Cache.Remove(Order[0]);
                    Order.RemoveAt(0);
                }
            }

            if (!byModel.TryGetValue(entry, out UiSceneModel? dressed))
            {
                List<UiSceneFace> faces = [.. model.Faces.Select(f => tint.IsNone || IsGlowing(f.Color) ? f : f with { Color = tint.Apply(f.Color) })];
                string key = model.Key;
                if (shadowed && ShadowFace(model, shadow!, shadowColour, turns) is { } face)
                {
                    faces.Add(face);
                    key = turns == 0 ? model.Key : $"{model.Key}_r{turns}";
                }

                dressed = new UiSceneModel(key, faces);
                byModel[entry] = dressed;
            }

            return dressed;
        }
    }

    private static bool IsGlowing(string hex)
    {
        Rgb c = hex;
        return c.R >= 240 && c.G >= 225 && c.B is >= 140 and <= 210;
    }

    private static UiSceneFace? ShadowFace(UiSceneModel model, ForestShadow shadow, string colour, int turns)
    {
        (double sx, double sz) = Turn(shadow.SunX, shadow.SunZ, (4 - turns) & 3);
        List<(double X, double Z)> points = [];
        foreach (UiSceneFace face in model.Faces)
        {
            for (int i = 0; i + 2 < face.Points.Count; i += 3)
            {
                double y = face.Points[i + 1];
                points.Add((face.Points[i] - (sx * shadow.Reach * y), face.Points[i + 2] - (sz * shadow.Reach * y)));
            }
        }

        List<(double X, double Z)> outline = Simplify(Clip(Hull(points)), MaxShadowVertices);
        if (outline.Count < 3 || Math.Abs(Area(outline)) < 1e-3)
        {
            return null;
        }

        if (Area(outline) > 0)
        {
            outline.Reverse();
        }

        return new UiSceneFace([.. outline.SelectMany(p => new[] { Math.Round(p.X, 2), ShadowHeight, Math.Round(p.Z, 2) })], colour);
    }

    private static (double X, double Z) Turn(double x, double z, int turns) => turns switch
    {
        1 => (-z, x),
        2 => (-x, -z),
        3 => (z, -x),
        _ => (x, z),
    };

    private static double Area(List<(double X, double Z)> polygon)
    {
        double sum = 0;
        for (int i = 0; i < polygon.Count; i++)
        {
            (double ax, double az) = polygon[i];
            (double bx, double bz) = polygon[(i + 1) % polygon.Count];
            sum += (ax * bz) - (bx * az);
        }

        return sum / 2;
    }

    private static List<(double X, double Z)> Hull(List<(double X, double Z)> points)
    {
        (double X, double Z)[] sorted = [.. points.Distinct().OrderBy(p => p.X).ThenBy(p => p.Z)];
        if (sorted.Length < 3)
        {
            return [.. sorted];
        }

        double Cross((double X, double Z) o, (double X, double Z) a, (double X, double Z) b) => ((a.X - o.X) * (b.Z - o.Z)) - ((a.Z - o.Z) * (b.X - o.X));
        List<(double X, double Z)> hull = [];
        foreach (bool lower in new[] { true, false })
        {
            int start = hull.Count;
            foreach ((double X, double Z) p in lower ? sorted : sorted.Reverse())
            {
                while (hull.Count >= start + 2 && Cross(hull[^2], hull[^1], p) <= 1e-9)
                {
                    hull.RemoveAt(hull.Count - 1);
                }

                hull.Add(p);
            }

            hull.RemoveAt(hull.Count - 1);
        }

        return hull;
    }

    // Sutherland-Hodgman against the square of the model limits; a convex polygon stays convex.
    private static List<(double X, double Z)> Clip(List<(double X, double Z)> polygon)
    {
        (Func<(double X, double Z), bool> Inside, Func<(double X, double Z), (double X, double Z), (double X, double Z)> Cut)[] edges =
        [
            (p => p.X >= -1, (a, b) => (-1, a.Z + ((b.Z - a.Z) * (-1 - a.X) / (b.X - a.X)))),
            (p => p.X <= 1, (a, b) => (1, a.Z + ((b.Z - a.Z) * (1 - a.X) / (b.X - a.X)))),
            (p => p.Z >= -1, (a, b) => (a.X + ((b.X - a.X) * (-1 - a.Z) / (b.Z - a.Z)), -1)),
            (p => p.Z <= 1, (a, b) => (a.X + ((b.X - a.X) * (1 - a.Z) / (b.Z - a.Z)), 1)),
        ];
        foreach ((Func<(double X, double Z), bool> inside, Func<(double X, double Z), (double X, double Z), (double X, double Z)> cut) in edges)
        {
            List<(double X, double Z)> next = [];
            for (int i = 0; i < polygon.Count; i++)
            {
                (double X, double Z) current = polygon[i], previous = polygon[(i + polygon.Count - 1) % polygon.Count];
                if (inside(current))
                {
                    if (!inside(previous))
                    {
                        next.Add(cut(previous, current));
                    }

                    next.Add(current);
                }
                else if (inside(previous))
                {
                    next.Add(cut(previous, current));
                }
            }

            polygon = next;
        }

        return polygon;
    }

    // Drops the corner that changes the outline least until few enough remain.
    private static List<(double X, double Z)> Simplify(List<(double X, double Z)> polygon, int limit)
    {
        while (polygon.Count > limit)
        {
            int least = 0;
            double smallest = double.MaxValue;
            for (int i = 0; i < polygon.Count; i++)
            {
                double area = Math.Abs(Area([polygon[(i + polygon.Count - 1) % polygon.Count], polygon[i], polygon[(i + 1) % polygon.Count]]));
                if (area < smallest)
                {
                    smallest = area;
                    least = i;
                }
            }

            polygon.RemoveAt(least);
        }

        return polygon;
    }
}
