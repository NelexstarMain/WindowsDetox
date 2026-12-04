// Builds the isometric scene of the forest: path tiles, plants, decorations and creatures, and the models they use. Pure: no state, no I/O.

using System.Globalization;
using Blocker.UI.Sdk;

namespace FocusForest;

/// <summary>Turns a <see cref="ForestView"/> into a <see cref="UiScene"/>.</summary>
public static class ForestSceneBuilder
{
    // The host refuses documents over 512 KiB (UiJson.MaxDocumentBytes) and one model is 2-20 KiB of JSON, so the scene (creatures included) gets a fixed share:
    // the shop thumbnails of one category need up to about 100 KiB and the rest of the page about 50 KiB. Models beyond the budget are
    // drawn with the closest model that did fit. The path models (about 3 KiB each) are sent in any case and are not part of the budget.
    private const int SceneModelBudgetChars = 300_000;

    private const string DefaultGround = "#8BC34A";
    private const int ShadowChars = 600, ShadowReserveChars = 60 * ShadowChars, MaxSceneFaces = 12_000, MaxSceneModels = 128;

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, int> ModelSizes = new(StringComparer.Ordinal);

    /// <summary>
    /// The scene of the view. Path tiles come first (<c>path-column-row</c>, unlabelled, drawn at <see cref="ForestPaths.ItemScale"/>);
    /// <paramref name="selectedObjectId"/> is the scene item id of the selected object (<see cref="ForestIds.ObjectPrefix"/> and its
    /// number). Labels are the tooltips of <see cref="ForestLayout.LabelOf"/> when a time zone is given, else just the name.
    /// <paramref name="creatures"/> stand on the tiles left free (<see cref="ForestIds.CreaturePrefix"/> and their id); one on a taken tile, or indoors, is left out; each is drawn at its offset and heading inside its tile.
    /// <paramref name="sky"/> tints every model and the ground, and adds its sun, moon and clouds last on the free tiles nearest to where they belong (<see cref="ForestIds.SkyPrefix"/>).
    /// </summary>
    public static UiScene Build(ForestView view, string sceneId, double height, bool allowPick, string? selectedObjectId, TimeZoneInfo? zone = null,
        IReadOnlyList<ForestCreature>? creatures = null, ForestSkyState? sky = null)
    {
        ForestSkyObject[] skyObjects = [.. sky?.Objects ?? []];
        UiSceneModel[] skyModels = [.. skyObjects.Select(o => o.ModelKey).Distinct().Select(ForestSky.Model)];
        ForestCreature[] living = [.. (creatures ?? []).Where(c => !c.IsIndoors && c.Column < view.Size && c.Row < view.Size)];
        UiSceneModel[] creatureModels = [.. living.Select(Placed).DistinctBy(m => m.Key)];
        List<UiSceneModel> models =
        [
            .. view.Paths.Select(p => p.Shape).Distinct().Order().Select(ForestPaths.Model),
            .. ModelsFor(view.Objects, SceneModelBudgetChars - creatureModels.Sum(SizeOf) - skyModels.Sum(SizeOf) - (sky?.Shadow is null ? 0 : ShadowReserveChars)),
        ];
        List<UiSceneItem> items =
        [
            .. view.Paths.Select(p => new UiSceneItem(
                string.Create(CultureInfo.InvariantCulture, $"{ForestIds.PathPrefix}{p.Column}-{p.Row}"),
                ForestPaths.Key(p.Shape),
                p.Column,
                p.Row,
                p.Rotation,
                ForestPaths.ItemScale)),
            .. view.Objects.Select(o =>
            {
                string id = ForestIds.ObjectPrefix + o.Id.ToString(CultureInfo.InvariantCulture);
                return new UiSceneItem(
                    id,
                    ResolveModel(o, models),
                    o.Column,
                    o.Row,
                    ForestStore.RotationOf(o.Id),
                    IsSelected: selectedObjectId == id,
                    Label: zone is null ? ForestCatalog.Find(o.Species)?.Name ?? o.Species : ForestLayout.LabelOf(o, zone));
            }),
        ];
        HashSet<(int Column, int Row)> taken = [.. items.Select(i => (i.Column, i.Row))];
        ForestCreature[] standing = [.. living.Where(c => taken.Add((c.Column, c.Row)))];
        HashSet<string> drawn = [.. standing.Select(c => Placed(c).Key)];
        models.AddRange(creatureModels.Where(m => drawn.Contains(m.Key)));
        items.AddRange(standing.Select(c => new UiSceneItem(ForestIds.CreaturePrefix + c.Id, Placed(c).Key, c.Column, c.Row, Label: c.Label)));
        if (sky is not null)
        {
            HashSet<string> placed = [];
            foreach (ForestSkyObject o in skyObjects)
            {
                if (NearestFree(taken, view.Size, o.Column, o.Row) is { } tile)
                {
                    taken.Add(tile);
                    placed.Add(o.ModelKey);
                    items.Add(new UiSceneItem(string.Create(CultureInfo.InvariantCulture, $"{ForestIds.SkyPrefix}{o.Name}-{tile.Column}-{tile.Row}"), o.ModelKey, tile.Column, tile.Row));
                }
            }

            models.AddRange(skyModels.Where(m => placed.Contains(m.Key)));
            DressScene(models, items, sky, [.. skyObjects.Where(o => !o.Tinted).Select(o => o.ModelKey)]);
        }

        return new UiScene(sceneId, view.Size, view.Size, models, items, height, sky is null ? DefaultGround : sky.Ground(DefaultGround), AllowPick: allowPick, Label: "Your focus forest");
    }

    // Tints every model but the glowing ones; while the sun shines, items also get a copy of their model with the shadow baked in (one per
    // model and rotation), as many as the scene budget allows, the most used first.
    private static void DressScene(List<UiSceneModel> models, List<UiSceneItem> items, ForestSkyState sky, HashSet<string> glowing)
    {
        Dictionary<string, UiSceneModel> plain = models.ToDictionary(m => m.Key);
        Dictionary<string, UiSceneModel> result = models.ToDictionary(m => m.Key, m => glowing.Contains(m.Key) ? m : ForestDress.Dress(m, sky.Tint, null, string.Empty, 0));
        Dictionary<(string Model, int Rotation), string> replaced = [];
        if (sky.Shadow is { } shadow)
        {
            bool Shadowable(UiSceneItem i) => !i.Id.StartsWith(ForestIds.PathPrefix, StringComparison.Ordinal) && !i.Id.StartsWith(ForestIds.SkyPrefix, StringComparison.Ordinal);
            HashSet<string> pathModels = [.. items.Where(i => i.Id.StartsWith(ForestIds.PathPrefix, StringComparison.Ordinal)).Select(i => i.Model)];
            int size = result.Values.Where(m => !pathModels.Contains(m.Key)).Sum(SizeOf);
            int faces = result.Values.Sum(m => m.Faces.Count);
            foreach (IGrouping<string, UiSceneItem> users in items.Where(Shadowable).GroupBy(i => i.Model).OrderByDescending(g => g.Count()))
            {
                UiSceneModel original = plain[users.Key];
                int[] rotations = [.. users.Select(EffectiveRotation).Distinct()];
                UiSceneModel[] variants = [.. rotations.Select(r => ForestDress.Dress(original, sky.Tint, shadow, sky.ShadowColour, r))];
                int netSize = (variants.Length * (SizeOf(original) + ShadowChars)) - SizeOf(original);
                int netFaces = variants.Sum(v => v.Faces.Count) - original.Faces.Count;
                if (variants.Any(v => v.Faces.Count == original.Faces.Count) || size + netSize > SceneModelBudgetChars || faces + netFaces > MaxSceneFaces || result.Count + variants.Length - 1 > MaxSceneModels)
                {
                    continue;
                }

                size += netSize;
                faces += netFaces;
                result.Remove(users.Key);
                for (int v = 0; v < variants.Length; v++)
                {
                    result[variants[v].Key] = variants[v];
                    replaced[(users.Key, rotations[v])] = variants[v].Key;
                }
            }
        }

        for (int i = 0; i < items.Count; i++)
        {
            if (replaced.TryGetValue((items[i].Model, EffectiveRotation(items[i])), out string? key) && !items[i].Id.StartsWith(ForestIds.PathPrefix, StringComparison.Ordinal) && !items[i].Id.StartsWith(ForestIds.SkyPrefix, StringComparison.Ordinal))
            {
                items[i] = items[i] with { Model = key, Rotation = EffectiveRotation(items[i]) };
            }
        }

        models.Clear();
        models.AddRange(result.Values);
    }

    // A plant or decoration cannot be turned once its shadow is baked in (a turned copy per rotation would not fit the scene budget).
    private static int EffectiveRotation(UiSceneItem item) => item.Id.StartsWith(ForestIds.ObjectPrefix, StringComparison.Ordinal) ? 0 : item.Rotation;

    private static (int Column, int Row)? NearestFree(HashSet<(int Column, int Row)> taken, int size, double column, double row)
    {
        (int Column, int Row)? best = null;
        double bestDistance = double.MaxValue;
        for (int r = 0; r < size; r++)
        {
            for (int c = 0; c < size; c++)
            {
                double distance = ((c - column) * (c - column)) + ((r - row) * (r - row));
                if (distance < bestDistance && !taken.Contains((c, r)))
                {
                    bestDistance = distance;
                    best = (c, r);
                }
            }
        }

        return best;
    }

    private static string ModelKeyOf(ForestObject o) =>
        ForestCatalog.ModelKey(ForestCatalog.Find(o.Species)!, o.StageValue);

    // Only models that are used are sent. Every used species gets one model first (its most used stage), so that no species is missing from
    // the scene; the other stages follow, most used first, as many as fit the budget. The first model is always sent.
    private static UiSceneModel Placed(ForestCreature c) => ForestCreatures.Placed(c.ModelKey, c.X - c.Column, c.Z - c.Row, c.Heading);

    private static int SizeOf(UiSceneModel model) =>
        ModelSizes.GetOrAdd(model.Key, _ => UiJson.Serialize(new UiScene("m", 1, 1, [model], [])).Length);

    private static List<UiSceneModel> ModelsFor(IReadOnlyList<ForestObject> objects, int budget)
    {
        List<IGrouping<string, ForestObject>> byUse = [.. objects.GroupBy(ModelKeyOf).OrderByDescending(g => g.Count())];
        IEnumerable<IGrouping<string, ForestObject>> mostUsedPerSpecies = byUse.GroupBy(g => g.First().Species).Select(species => species.First());
        List<UiSceneModel> models = [];
        HashSet<string> seen = [];
        int total = 0;
        foreach (IGrouping<string, ForestObject> group in mostUsedPerSpecies.Concat(byUse))
        {
            if (!seen.Add(group.Key))
            {
                continue;
            }

            ForestObject sample = group.First();
            UiSceneModel model = ForestModels.For(ForestCatalog.Find(sample.Species)!, sample.StageValue);
            int size = SizeOf(model);
            if (models.Count > 0 && total + size > budget)
            {
                continue;
            }

            total += size;
            models.Add(model);
        }

        return models;
    }

    // The model of the object itself, or the closest one that fit the budget: the same species at the nearest stage, else the same kind
    // (nearest stage first), else any plant or decoration model.
    private static string ResolveModel(ForestObject o, List<UiSceneModel> models)
    {
        string key = ModelKeyOf(o);
        if (models.Any(m => m.Key == key))
        {
            return key;
        }

        ForestSpecies species = ForestCatalog.Find(o.Species)!;
        (string Key, ForestSpecies Species, int Distance)[] ranked =
        [
            .. models.Where(m => !m.Key.StartsWith(ForestIds.PathPrefix, StringComparison.Ordinal)).Select(m =>
            {
                ForestSpecies owner = ForestCatalog.All.First(s => m.Key == s.Id || m.Key.StartsWith(s.Id + "-", StringComparison.Ordinal));
                ForestStage stage = m.Key == owner.Id ? ForestStage.Mature : Enum.Parse<ForestStage>(m.Key[(owner.Id.Length + 1)..], ignoreCase: true);
                return (m.Key, owner, (stage == ForestStage.Withered) != (o.StageValue == ForestStage.Withered) ? 10 : Math.Abs(stage - o.StageValue));
            }),
        ];
        return ranked.Where(r => r.Species == species).OrderBy(r => r.Distance).Select(r => r.Key).FirstOrDefault()
            ?? ranked.Where(r => r.Species.Kind == species.Kind).OrderBy(r => r.Distance).Select(r => r.Key).FirstOrDefault()
            ?? ranked[0].Key;
    }
}
