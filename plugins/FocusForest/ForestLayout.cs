// Focus Forest visualization: the isometric scene, the pick-a-tile row and one compact shop. Pure: no state, no I/O.
// The scene itself is built by ForestSceneBuilder; this file only decides what surrounds it.

using System.Globalization;
using Blocker.UI.Sdk;

namespace FocusForest;

/// <summary>Ids of the forest controls; dynamic ones are a prefix followed by an object id or a catalogue id.</summary>
public static class ForestIds
{
    /// <summary>The big scene (empty-tile clicks arrive as Pick with this id).</summary>
    public const string Scene = "forest-scene";

    /// <summary>The small scene of the first-run preview.</summary>
    public const string Preview = "forest-preview";

    /// <summary>Prefix of a placed object, followed by its numeric id; clicking one picks it up.</summary>
    public const string ObjectPrefix = "forest-obj-";

    /// <summary>Prefix of a path tile of the scene, followed by column and row; clicking one counts as clicking that tile.</summary>
    public const string PathPrefix = "path-";

    /// <summary>Prefix of a shop item that selects an entry, followed by a catalogue id.</summary>
    public const string ItemPrefix = "forest-item-";

    /// <summary>Prefix of "Unlock", followed by a catalogue id.</summary>
    public const string UnlockPrefix = "forest-unlock-";

    /// <summary>Prefix of the shop's "Plant next", followed by a catalogue id.</summary>
    public const string SelectPrefix = "forest-select-";

    /// <summary>Prefix of "Buy" (which also starts placing the bought piece), followed by a catalogue id.</summary>
    public const string BuyPrefix = "forest-buy-";

    /// <summary>Prefix of "Place" for an owned decoration, followed by a catalogue id.</summary>
    public const string PlacePrefix = "forest-place-";

    /// <summary>Puts the picked up object or the decoration being placed down again.</summary>
    public const string Cancel = "forest-cancel";

    /// <summary>Removes the picked up withered plant for a fee, or puts the picked up decoration away into the inventory.</summary>
    public const string Remove = "forest-remove";

    /// <summary>Id of the shop category button for <paramref name="category"/>.</summary>
    public static string ShopTab(ShopCategory category) => ShopTabPrefix + category.ToString().ToLowerInvariant();

    /// <summary>Prefix of the shop category buttons.</summary>
    public const string ShopTabPrefix = "forest-shop-";
}

/// <summary>Which part of the catalogue the shop lists.</summary>
public enum ShopCategory
{
    /// <summary>Trees.</summary>
    Trees,

    /// <summary>Bushes.</summary>
    Bushes,

    /// <summary>Decorations.</summary>
    Decorations,
}

/// <summary>Builds the Forest page body.</summary>
public static class ForestLayout
{
    private const double SceneHeight = 600;
    private const double PreviewHeight = 340;
    private const double MiniSceneHeight = 120;
    private const int MiniSceneObjects = 40;

    /// <summary>Forest scene, the row shown while something is picked up, and the shop. With <paramref name="interactive"/> off (the example) nothing can be clicked.</summary>
    public static List<UiNode> Body(ForestView view, TimeZoneInfo zone, bool interactive, ShopCategory shop = ShopCategory.Trees, string? shopItem = null)
    {
        bool empty = view.Objects.Count == 0;
        List<UiNode> body = [empty ? FirstRun(view) : Garden(view, zone, interactive)];
        body.Add(Shop(view, interactive, shop, shopItem));
        return body;
    }

    /// <summary>The small scene of the dashboard widget: the most recent plants, nothing clickable, no camera.</summary>
    public static UiScene MiniScene(ForestView view)
    {
        ForestView recent = view with { Objects = [.. view.Objects.OrderByDescending(o => o.Planted).ThenByDescending(o => o.Id).Take(MiniSceneObjects)], SelectedObject = null, PlacingDecoration = null };
        return ForestSceneBuilder.Build(recent, "forest-mini", MiniSceneHeight, allowPick: false, selectedObjectId: null) with { AllowRotate = false };
    }

    /// <summary>Tooltip of a placed object: "Oak · 52 min · Nov 22", "Withered Oak · 20 min · Nov 22" or the decoration name.</summary>
    public static string LabelOf(ForestObject o, TimeZoneInfo zone)
    {
        ForestSpecies? species = ForestCatalog.Find(o.Species);
        string name = species?.Name ?? o.Species;
        if (species is not { Kind: not ForestKind.Decoration })
        {
            return name;
        }

        string prefix = o.StageValue == ForestStage.Withered ? "Withered " : string.Empty;
        return string.Create(CultureInfo.InvariantCulture, $"{prefix}{name} · {o.Minutes} min · {ForestFormat.DayLabel(DayOf(o, zone))}");
    }

    private static int DayOf(ForestObject o, TimeZoneInfo zone) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.FromUnixTimeSeconds(o.Planted), zone).DateTime).DayNumber;

    private static bool IsPlant(ForestObject o) => ForestCatalog.Find(o.Species)?.Kind != ForestKind.Decoration;

    /// <summary>One calm line with the key numbers.</summary>
    public static string Summary(ForestView v) =>
        string.Create(CultureInfo.InvariantCulture, $"{ForestFormat.Count(v.Objects.Count(IsPlant), "plant")}, {ForestFormat.Count(v.Coins, "coin")}, {Short(v.Streak)}-day streak");

    private static string Short(int n) => n < 10_000
        ? n.ToString(CultureInfo.InvariantCulture)
        : string.Create(CultureInfo.InvariantCulture, $"{n / 1000.0:0.#}k");

    // ---- forest and the pick-a-tile row ----------------------------------------------------------------------------

    private static UiNode Garden(ForestView v, TimeZoneInfo zone, bool interactive)
    {
        ForestObject? pickedUp = interactive ? v.Objects.FirstOrDefault(o => o.Id == v.SelectedObject) : null;
        bool placing = interactive && v.PlacingDecoration is not null;
        UiScene scene = ForestSceneBuilder.Build(v, ForestIds.Scene, SceneHeight, allowPick: pickedUp is not null || placing, SelectedItemId(pickedUp), zone);
        return pickedUp is null && !placing ? scene : Ui.Column(scene, PickRow(v, pickedUp));
    }

    private static string? SelectedItemId(ForestObject? o) =>
        o is null ? null : ForestIds.ObjectPrefix + o.Id.ToString(CultureInfo.InvariantCulture);

    private static UiNode PickRow(ForestView v, ForestObject? pickedUp)
    {
        List<UiNode> row = [Ui.Text("Pick a tile", UiTextStyle.Body), Ui.Button(ForestIds.Cancel, "Cancel", UiButtonVariant.Subtle)];
        if (pickedUp?.StageValue == ForestStage.Withered)
        {
            int fee = ForestLimits.WitheredRemovalFee;
            row.Add(new UiButton(ForestIds.Remove, string.Create(CultureInfo.InvariantCulture, $"Remove ({fee} coins)"), UiButtonVariant.Subtle, null, v.Coins >= fee));
        }
        else if (pickedUp is not null && ForestCatalog.Find(pickedUp.Species)?.Kind == ForestKind.Decoration)
        {
            row.Add(Ui.Button(ForestIds.Remove, "Put away", UiButtonVariant.Subtle));
        }

        return Ui.Row([.. row]);
    }

    // ---- first run -------------------------------------------------------------------------------------------------

    private static UiNode FirstRun(ForestView v)
    {
        UiScene preview = ForestSceneBuilder.Build(ForestSampleData.Preview(v), ForestIds.Preview, PreviewHeight, allowPick: false, selectedObjectId: null);
        return preview with { AllowRotate = false };
    }

    // ---- shop ------------------------------------------------------------------------------------------------------

    private static UiNode Shop(ForestView v, bool interactive, ShopCategory category, string? itemId)
    {
        UiNode[] tabs =
        [
            .. Enum.GetValues<ShopCategory>().Select(c => (UiNode)Ui.Button(
                ForestIds.ShopTab(c),
                c.ToString(),
                c == category ? UiButtonVariant.Secondary : UiButtonVariant.Subtle)),
        ];
        ForestSpecies[] items = [.. ForestCatalog.All.Where(s => CategoryOf(s) == category)];
        ForestSpecies selected = items.FirstOrDefault(s => s.Id == itemId) ?? items.FirstOrDefault(s => s.Id == v.Chosen) ?? items[0];
        UiNode[] buttons =
        [
            .. items.Select(s => (UiNode)new UiButton(
                ForestIds.ItemPrefix + s.Id,
                ItemLabel(s, v),
                s.Id == selected.Id ? UiButtonVariant.Secondary : UiButtonVariant.Subtle,
                null,
                interactive)),
        ];
        return Ui.Column(
            new UiStack(tabs, UiOrientation.Horizontal),
            Ui.Grid(4, buttons),
            ShopDetail(selected, v, interactive));
    }

    private static string ItemLabel(ForestSpecies s, ForestView v)
    {
        int owned = v.Inventory.GetValueOrDefault(s.Id);
        return owned > 0 ? string.Create(CultureInfo.InvariantCulture, $"{s.Name} ×{owned}") : s.Name;
    }

    private static ShopCategory CategoryOf(ForestSpecies s) => s.Kind switch
    {
        ForestKind.Tree => ShopCategory.Trees,
        ForestKind.Bush => ShopCategory.Bushes,
        _ => ShopCategory.Decorations,
    };

    private static UiNode ShopDetail(ForestSpecies s, ForestView v, bool interactive)
    {
        bool decoration = s.Kind == ForestKind.Decoration;
        bool owned = decoration ? v.Inventory.GetValueOrDefault(s.Id) > 0 : v.Unlocked.Contains(s.Id);
        bool affordable = v.Coins >= s.Price;
        UiButton button = (decoration, owned) switch
        {
            (true, true) => new UiButton(ForestIds.PlacePrefix + s.Id, "Place", UiButtonVariant.Secondary, null, interactive),
            (true, false) => new UiButton(ForestIds.BuyPrefix + s.Id, "Buy", UiButtonVariant.Secondary, null, interactive && affordable),
            (false, false) => new UiButton(ForestIds.UnlockPrefix + s.Id, "Unlock", UiButtonVariant.Secondary, null, interactive && affordable),
            _ => new UiButton(
                ForestIds.SelectPrefix + s.Id,
                v.Chosen == s.Id ? "Planting" : "Plant next",
                UiButtonVariant.Secondary,
                null,
                interactive && v.Chosen != s.Id),
        };

        string line = owned || s.Price == 0 ? s.Name : string.Create(CultureInfo.InvariantCulture, $"{s.Name} · {s.Price}");
        return Ui.Column(Ui.Text(line, UiTextStyle.Subtitle), button);
    }
}

/// <summary>A deterministic example forest for the "Show example" preview; nothing of it is stored.</summary>
public static class ForestSampleData
{
    private static readonly string[] Plants = ["oak", "pine", "birch", "maple", "bush", "cherry", "spruce", "rose", "palm", "willow", "berry", "apple", "fern", "cypress"];
    private static readonly string[] Decorations = ["pond", "bench", "lantern", "flowers", "rock", "mushrooms", "well", "cabin"];

    /// <summary>A tiny, tidy forest for the first-run preview: <paramref name="template"/> supplies the coins, unlocks and everything else the view carries.</summary>
    public static ForestView Preview(ForestView template)
    {
        (string Species, ForestStage Stage, int Column, int Row, int Minutes)[] layout =
        [
            ("oak", ForestStage.Mature, 1, 1, 60),
            ("pine", ForestStage.Majestic, 2, 1, 95),
            ("cherry", ForestStage.Young, 1, 2, 30),
            ("bush", ForestStage.Mature, 2, 2, 55),
            ("birch", ForestStage.Sapling, 0, 1, 15),
            ("pond", ForestStage.Mature, 3, 3, 0),
            ("bench", ForestStage.Mature, 0, 3, 0),
        ];
        List<ForestObject> objects =
        [
            .. layout.Select((p, i) => new ForestObject { Id = i + 1, Species = p.Species, Stage = (int)p.Stage, Column = p.Column, Row = p.Row, Planted = 0, Minutes = p.Minutes }),
        ];
        return template with { Size = 4, Objects = objects, Paths = [], SelectedObject = null, PlacingDecoration = null };
    }

    /// <summary>Builds a forest with every plant species at several stages, a few withered plants and a few decorations, laid out by <see cref="ForestWorld"/>.</summary>
    public static ForestView Create(int today, TimeZoneInfo zone)
    {
        const int size = 8;
        long baseTime = new DateTimeOffset(DateOnly.FromDayNumber(today).ToDateTime(TimeOnly.MinValue), zone.GetUtcOffset(DateOnly.FromDayNumber(today).ToDateTime(TimeOnly.MinValue))).ToUnixTimeSeconds();
        int[] minutes = [25, 45, 60, 90, 30, 120, 50, 25, 60, 45, 90, 30];
        List<ForestObject> objects = [];
        for (int i = 0; i < 42; i++)
        {
            bool withered = i is 17 or 26 or 38;
            string species = Plants[i % Plants.Length];
            int m = minutes[(i * 5) % minutes.Length];
            objects.Add(new ForestObject
            {
                Id = i + 1,
                Species = species,
                Stage = (int)(withered ? ForestStage.Withered : ForestCatalog.StageFor(m)),
                Planted = baseTime - ((41 - i) * 86_400L / 2),
                Minutes = withered ? m / 2 : m,
            });
        }

        for (int i = 0; i < Decorations.Length; i++)
        {
            objects.Add(new ForestObject { Id = 100 + i, Species = Decorations[i], Stage = (int)ForestStage.Mature, Planted = baseTime });
        }

        WorldLayout world = ForestWorld.Arrange(
            size,
            [.. objects.Select(o => new WorldObject(o.Id, o.Species, ForestCatalog.Find(o.Species)!.Kind, (ForestStage)o.Stage, null, false))]);
        objects = [.. objects.Where(o => world.Positions.ContainsKey(o.Id))];
        foreach (ForestObject o in objects)
        {
            (o.Column, o.Row) = (world.Positions[o.Id].Column, world.Positions[o.Id].Row);
        }

        HashSet<string> unlocked = [.. ForestCatalog.All.Where(s => s.Kind != ForestKind.Decoration && (s.Price <= 400 || Plants.Contains(s.Id))).Select(s => s.Id)];
        return new ForestView(1260, "cherry", unlocked, new Dictionary<string, int> { ["bench"] = 1, ["flowers"] = 2 }, world.Size, objects, null, null) { Paths = world.Paths };
    }
}
