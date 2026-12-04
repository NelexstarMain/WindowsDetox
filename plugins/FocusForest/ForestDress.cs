// Dresses scene models for the sky: the colour tint of the moment. Pure and cached per tint. Shadows are cast live by the host from the scene's sun.

using Blocker.UI.Sdk;

namespace FocusForest;

/// <summary>Tints models for the sky of the moment.</summary>
public static class ForestDress
{
    private const int TintsKept = 8;

    private static readonly object Gate = new();
    private static readonly List<string> Order = [];
    private static readonly Dictionary<string, Dictionary<string, UiSceneModel>> Cache = [];

    /// <summary><paramref name="model"/> with every colour but the glowing ones shifted by <paramref name="tint"/>; same key, same faces.</summary>
    public static UiSceneModel Dress(UiSceneModel model, ForestTint tint)
    {
        if (tint.IsNone)
        {
            return model;
        }

        lock (Gate)
        {
            if (!Cache.TryGetValue(tint.Key, out Dictionary<string, UiSceneModel>? byModel))
            {
                byModel = [];
                Cache[tint.Key] = byModel;
                Order.Add(tint.Key);
                if (Order.Count > TintsKept)
                {
                    Cache.Remove(Order[0]);
                    Order.RemoveAt(0);
                }
            }

            if (!byModel.TryGetValue(model.Key, out UiSceneModel? dressed))
            {
                dressed = new UiSceneModel(model.Key, [.. model.Faces.Select(f => IsGlowing(f.Color) ? f : f with { Color = tint.Apply(f.Color) })]);
                byModel[model.Key] = dressed;
            }

            return dressed;
        }
    }

    private static bool IsGlowing(string hex)
    {
        Rgb c = hex;
        return c.R >= 240 && c.G >= 225 && c.B is >= 140 and <= 210;
    }
}
