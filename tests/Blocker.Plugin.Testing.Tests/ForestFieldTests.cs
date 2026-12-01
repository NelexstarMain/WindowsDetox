using Blocker.Plugin.Testing;
using FocusForest;

namespace Blocker.Plugin.Testing.Tests;

public sealed class ForestFieldTests
{
    private const int FormerSizeCap = 16;

    private const string PluginId = "com.windowsdetox.forest";

    private static async Task<ForestStore> VillageAsync()
    {
        var ctx = new FakePluginContext(PluginId, []);
        var store = new ForestStore(ctx.Storage, ctx.Time, ctx.Logger);
        await store.LoadAsync(CancellationToken.None);
        await GiveCoinsAsync(store, 2000);
        foreach (string decoration in new[] { "bench", "lantern", "flowers", "well", "pond", "cabin" })
        {
            await store.BuyDecorationAsync(decoration, CancellationToken.None);
        }

        for (int i = 0; i < 8; i++)
        {
            await GiveCoinsAsync(store, 30);
        }

        await PlaceAsync(store, "cabin", 0, 0);
        await PlaceAsync(store, "well", 1, 5);
        return store;
    }

    private static async Task PlaceAsync(ForestStore store, string decoration, int column, int row)
    {
        ForestView view = store.GetView();
        HashSet<(int, int)> taken = [.. view.Objects.Select(o => (o.Column, o.Row)), .. RoadTiles(view)];
        (int Column, int Row) tile = Enumerable.Range(0, view.Size * view.Size)
            .Select(i => (Column: i % view.Size, Row: i / view.Size))
            .Where(t => !taken.Contains(t) && !ForestWorld.IsPlazaApproach(view.Size, new GridTile(t.Column, t.Row)))
            .OrderBy(t => Math.Abs(t.Column - column) + Math.Abs(t.Row - row))
            .First();
        store.TogglePlacing(decoration);
        Assert.True(await store.PickAsync(tile.Column, tile.Row, CancellationToken.None));
    }

    private static async Task GiveCoinsAsync(ForestStore store, int minutes)
    {
        var start = new DateTimeOffset(2026, 1, 1, 9, 0, 0, TimeSpan.Zero);
        Guid id = Guid.NewGuid();
        await store.OnSessionStartedAsync(new Blocker.Sdk.Events.SessionStarted(id, TimeSpan.FromMinutes(minutes), start), CancellationToken.None);
        await store.OnSessionEndedAsync(new Blocker.Sdk.Events.SessionEnded(id, Blocker.Sdk.Events.SessionEndReason.Expired, start.AddMinutes(minutes)), CancellationToken.None);
    }

    private static HashSet<(int, int)> RoadTiles(ForestView view) => [.. view.Paths.Select(p => (p.Column, p.Row))];

    private static IEnumerable<(int Column, int Row)> EmptyGrassTiles(ForestView view)
    {
        HashSet<(int, int)> taken = [.. view.Objects.Select(o => (o.Column, o.Row)), .. RoadTiles(view)];
        return Enumerable.Range(0, view.Size * view.Size)
            .Select(i => (Column: i % view.Size, Row: i / view.Size))
            .Where(t => !taken.Contains(t) && !ForestWorld.IsPlazaApproach(view.Size, new GridTile(t.Column, t.Row)));
    }

    [Fact]
    public async Task A_plant_can_be_moved_to_every_empty_grass_tile()
    {
        List<(int, int)> refused = [];
        foreach ((int column, int row) in EmptyGrassTiles((await VillageAsync()).GetView()))
        {
            ForestStore store = await VillageAsync();
            store.ToggleSelect(store.GetView().Objects.First(o => ForestCatalog.Find(o.Species)!.Kind == ForestKind.Tree).Id);
            if (!await store.PickAsync(column, row, CancellationToken.None))
            {
                refused.Add((column, row));
            }
        }

        Assert.True(refused.Count == 0, "Refused empty grass tiles: " + string.Join(" ", refused));
    }

    [Fact]
    public async Task A_decoration_cannot_be_placed_on_a_road_and_the_road_stays()
    {
        ForestStore store = await VillageAsync();
        ForestView before = store.GetView();
        (int column, int row) = RoadTiles(before).First(t => !ForestWorld.IsPlazaApproach(before.Size, new GridTile(t.Item1, t.Item2)));
        store.TogglePlacing("bench");

        bool placed = await store.PickAsync(column, row, CancellationToken.None);

        Assert.False(placed);
        Assert.Contains((column, row), RoadTiles(store.GetView()));
        Assert.DoesNotContain(store.GetView().Objects, o => (o.Column, o.Row) == (column, row));
    }

    [Fact]
    public void The_field_keeps_growing_when_it_is_full_instead_of_stopping_at_a_maximum()
    {
        List<WorldObject> oaks = [.. Enumerable.Range(1, 300).Select(i => new WorldObject(i, "oak", ForestKind.Tree, ForestStage.Mature, null, false))];

        WorldLayout layout = ForestWorld.Arrange(FormerSizeCap, oaks);

        Assert.True(layout.Size > FormerSizeCap && layout.Positions.Count == oaks.Count, $"Size {layout.Size}, placed {layout.Positions.Count} of {oaks.Count}.");
    }
}
