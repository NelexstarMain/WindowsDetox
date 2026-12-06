// Soft clouds for the Focus Forest sky: a random heap of domes, each a stack of see-through round layers, so the cloud is dense in the
// middle and fades out at its edges without visible facets. Pure and deterministic per shape.

using Blocker.UI.Sdk;
using static FocusForest.ForestMeshes;

namespace FocusForest;

/// <summary>Builds the see-through cloud models of the sky.</summary>
internal static class ForestClouds
{
    private const double Base = 2.75;
    private const int Sides = 16;

    /// <summary>The cloud of <paramref name="shape"/> (1-64) for a weather kind: <c>cloud</c>, <c>rain</c> or <c>snow</c>.</summary>
    public static UiSceneModel Model(string key, string kind, int shape)
    {
        (Rgb top, Rgb belly) = kind switch
        {
            "rain" => ((Rgb)"#C3CAD2", (Rgb)"#6E7884"),
            "snow" => ((Rgb)"#F7F9FC", (Rgb)"#B9C4D0"),
            _ => ((Rgb)"#FFFFFF", (Rgb)"#AEB9C6"),
        };
        int seed = shape * 7919;
        double length = 0.6 + (0.3 * Noise(seed + 1)), depth = 0.3 + (0.15 * Noise(seed + 2));
        int domes = 6 + (int)(Noise(seed + 3) * 4);
        List<UiSceneFace> faces = [];
        for (int k = 0; k < domes; k++)
        {
            double along = (2 * Noise(seed + 10 + k)) - 1, across = (2 * Noise(seed + 40 + k)) - 1;
            double centrality = 1 - (along * along);
            double radius = 0.16 + (0.22 * centrality * (0.5 + (0.5 * Noise(seed + 70 + k))));
            double x = Math.Clamp(along * length, -0.95 + radius, 0.95 - radius), z = Math.Clamp(across * depth * (0.4 + (0.6 * centrality)), -0.95 + radius, 0.95 - radius);
            faces.AddRange(Dome(x, z, radius, radius * (0.7 + (0.5 * centrality)), top, belly, seed + (k * 97)));
        }

        faces.AddRange(Falling(kind, seed, length, depth).ToModel(key).Faces.Select(f => f with { Transparency = 0.45 }));
        return new UiSceneModel(key, faces);
    }

    // Stacked horizontal layers that shrink towards the top like a dome; the belly is grey and fairly solid, the crown white and thin.
    private static IEnumerable<UiSceneFace> Dome(double x, double z, double radius, double height, Rgb top, Rgb belly, int seed)
    {
        int layers = 6;
        for (int i = 0; i < layers; i++)
        {
            double f = i / (double)layers;
            double r = radius * Math.Sqrt(1 - (f * f * 0.92));
            double y = Base + (height * f);
            Rgb colour = belly.Mix(top, Math.Min(1, 0.35 + (f * 1.1)));
            double[] points = [.. Enumerable.Range(0, Sides).SelectMany(s =>
            {
                double angle = -2 * Math.PI * s / Sides;
                double wobble = r * (1 + (0.14 * ((2 * Noise(seed + (i * 31) + s)) - 1)));
                return new[] { Math.Round(x + (wobble * Math.Cos(angle)), 2), Math.Round(y, 2), Math.Round(z + (wobble * Math.Sin(angle)), 2) };
            })];
            yield return new UiSceneFace(points, colour.Hex) { Transparency = Math.Round(0.62 + (0.22 * f), 2) };
        }
    }

    private static Mesh Falling(string kind, int seed, double length, double depth)
    {
        var mesh = new Mesh();
        int count = kind switch { "rain" => 7, "snow" => 5, _ => 0 };
        for (int i = 0; i < count; i++)
        {
            double x = length * ((2 * Noise(seed + 400 + i)) - 1) * 0.8, z = depth * ((2 * Noise(seed + 430 + i)) - 1) * 0.8;
            double top = Base - (0.05 * Noise(seed + 460 + i));
            mesh.Add(kind == "snow"
                ? Blob(x, top - (0.5 * Noise(seed + 490 + i)), z, 0.05, 0.05, 0.05, "#FFFFFF", -1, 0, i, 0, true, null, "#FFFFFF")
                : Limb(new Vec(x, top, z), new Vec(x - 0.03, top - 0.4, z), 0.022, 0.022, 3, "#9DB8D6"));
        }

        return mesh;
    }
}
