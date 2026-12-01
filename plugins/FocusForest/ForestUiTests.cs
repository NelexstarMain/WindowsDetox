// UI tests of the Focus Forest page, widget and settings: layout, validity and every interaction flow.
// FakePluginContext starts at 2026-01-01T09:00:00Z with UTC as the local time zone.

using System.Globalization;
using System.Text;
using Blocker.Plugin.Testing;
using Blocker.Sdk;
using Blocker.Sdk.Events;
using Blocker.UI.Sdk;
using Xunit;

namespace FocusForest.Tests;

/// <summary>Behaviour tests of what the Focus Forest page shows and what its controls do.</summary>
public sealed class ForestUiTests
{
    private const string PluginId = "com.windowsdetox.forest";

    private static readonly PluginCapability[] AllCapabilities =
    [
        PluginCapability.SessionEvents,
        PluginCapability.UiPage,
        PluginCapability.UiDashboardWidget,
        PluginCapability.UiSettingsSection,
    ];

    // ---- helpers -------------------------------------------------------------------------------------------------

    private static async Task<FakePluginContext> StartAsync(Func<FakePluginContext, ValueTask>? arrange = null)
    {
        var ctx = new FakePluginContext(PluginId, AllCapabilities);
        if (arrange is not null)
        {
            await arrange(ctx);
        }

        await new ForestPlugin().InitializeAsync(ctx, CancellationToken.None);
        return ctx;
    }

    private static async Task<ForestStore> LoadAsync(FakePluginContext ctx)
    {
        var store = new ForestStore(ctx.Storage, ctx.Time, ctx.Logger);
        await store.LoadAsync(CancellationToken.None);
        return store;
    }

    private static async Task RunSessionAsync(FakePluginContext ctx, int minutes, SessionEndReason reason = SessionEndReason.Expired)
    {
        Guid id = Guid.NewGuid();
        await ctx.PublishAsync(new SessionStarted(id, TimeSpan.FromMinutes(minutes), ctx.FakeTime.GetUtcNow()), CancellationToken.None);
        ctx.FakeTime.Advance(TimeSpan.FromMinutes(minutes));
        await ctx.PublishAsync(new SessionEnded(id, reason, ctx.FakeTime.GetUtcNow()), CancellationToken.None);
    }

    private static async Task<UiPage> RenderPageAsync(FakePluginContext ctx) =>
        Assert.IsType<UiPage>(await ctx.RenderAsync(ctx.GetExtension<IUiPagePlugin>(), CancellationToken.None));

    private static IEnumerable<UiNode> Descendants(UiNode node)
    {
        yield return node;
        IReadOnlyList<UiNode> children = node switch
        {
            UiPage page => page.Children,
            UiStack stack => stack.Children,
            UiGrid grid => grid.Children,
            UiCard card => card.Children,
            _ => Array.Empty<UiNode>(),
        };
        foreach (UiNode child in children)
        {
            foreach (UiNode inner in Descendants(child))
            {
                yield return inner;
            }
        }
    }

    private static UiScene Garden(UiPage page) => Descendants(page).OfType<UiScene>().Single(s => s.Id == ForestIds.Scene);

    private static UiButton? FindButton(UiPage page, string id) => Descendants(page).OfType<UiButton>().SingleOrDefault(b => b.Id == id);

    private static UiButton ButtonWithId(UiPage page, string id) => FindButton(page, id) ?? throw new Xunit.Sdk.XunitException($"No button {id}.");

    private static bool HasText(UiPage page, string text) => Descendants(page).OfType<UiText>().Any(t => t.Text == text);

    private static UiAction Pick(int column, int row) =>
        new(ForestIds.Scene, UiActionKind.Pick, null, new Dictionary<string, string> { ["column"] = column.ToString(CultureInfo.InvariantCulture), ["row"] = row.ToString(CultureInfo.InvariantCulture) });

    private static (int Column, int Row) FreeTile(ForestView view)
    {
        var taken = view.Objects.Select(o => (o.Column, o.Row)).Concat(view.Paths.Select(p => (p.Column, p.Row))).ToHashSet();
        for (int row = view.Size - 1; row >= 0; row--)
        {
            for (int column = view.Size - 1; column >= 0; column--)
            {
                if (!taken.Contains((column, row)))
                {
                    return (column, row);
                }
            }
        }

        throw new Xunit.Sdk.XunitException("No free tile.");
    }

    private static async Task<(FakePluginContext Ctx, IUiPagePlugin Page)> PlantedAsync(int minutes = 52)
    {
        FakePluginContext ctx = await StartAsync();
        await RunSessionAsync(ctx, minutes);
        IUiPagePlugin page = ctx.GetExtension<IUiPagePlugin>();
        await ctx.RenderAsync(page, CancellationToken.None);   // gives the page its surface
        return (ctx, page);
    }

    private static string FirstObjectId(ForestView view) => ForestIds.ObjectPrefix + view.Objects[0].Id.ToString(CultureInfo.InvariantCulture);

    private static string[] PickRowIds(UiPage page) =>
        [.. Descendants(page).OfType<UiButton>().Select(b => b.Id).Where(id => id == ForestIds.Cancel || id == ForestIds.Remove)];

    private static UiButton[] ShopActions(UiPage page) =>
        [.. Descendants(page).OfType<UiButton>().Where(b =>
            b.Id.StartsWith(ForestIds.SelectPrefix, StringComparison.Ordinal)
            || b.Id.StartsWith(ForestIds.UnlockPrefix, StringComparison.Ordinal)
            || b.Id.StartsWith(ForestIds.BuyPrefix, StringComparison.Ordinal)
            || b.Id.StartsWith(ForestIds.PlacePrefix, StringComparison.Ordinal))];

    private static async Task<(FakePluginContext Ctx, IUiPagePlugin Page, ForestObject Mushrooms)> WithPlacedMushroomsAsync()
    {
        (FakePluginContext ctx, IUiPagePlugin page) = await PlantedAsync(60);
        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.ShopTab(ShopCategory.Decorations)), CancellationToken.None);
        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.ItemPrefix + "mushrooms"), CancellationToken.None);
        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.BuyPrefix + "mushrooms"), CancellationToken.None);
        (int column, int row) = FreeTile((await LoadAsync(ctx)).GetView());
        await ctx.SendActionAsync(page, Pick(column, row), CancellationToken.None);
        return (ctx, page, (await LoadAsync(ctx)).GetView().Objects.Single(o => o.Species == "mushrooms"));
    }

    // ---- layout --------------------------------------------------------------------------------------------------

    [Fact]
    public async Task The_page_is_the_big_scene_and_one_compact_shop_without_chips_or_stat_tiles()
    {
        (FakePluginContext ctx, _) = await PlantedAsync();

        UiPage page = await RenderPageAsync(ctx);

        Assert.True(UiTreeValidator.Validate(page).IsValid);
        Assert.Empty(Descendants(page).OfType<UiGlyph>());
        Assert.Empty(Descendants(page).OfType<UiStatTile>());
        Assert.Matches("^[0-9]+ plants?, [0-9]+ coins?, [0-9]+-day streak$", page.Subtitle);
        UiScene garden = Garden(page);
        Assert.InRange(garden.Height, 560, 640);
        Assert.False(garden.AllowPick);
        Assert.All(
            Descendants(page).OfType<UiButton>(),
            b => Assert.True(b.Id.StartsWith(ForestIds.ShopTabPrefix, StringComparison.Ordinal) || b.Id.StartsWith(ForestIds.ItemPrefix, StringComparison.Ordinal) || ShopActions(page).Contains(b), $"Unexpected button {b.Id}."));
        Assert.DoesNotContain(Descendants(page).OfType<UiButton>(), b => b.Variant == UiButtonVariant.Primary);
        Assert.Empty(Descendants(page).OfType<UiButton>().Where(b => b.Icon is not null));
    }

    [Fact]
    public async Task The_page_has_no_arrange_pin_release_or_selection_controls_before_or_after_picking_up_an_object()
    {
        (FakePluginContext ctx, IUiPagePlugin page) = await PlantedAsync();
        string[] gone = ["forest-arrange", "forest-release", "forest-pin", "forest-close", "forest-move"];

        UiPage idle = await RenderPageAsync(ctx);
        await ctx.SendActionAsync(page, UiAction.Click(FirstObjectId((await LoadAsync(ctx)).GetView())), CancellationToken.None);
        UiPage picked = await RenderPageAsync(ctx);

        Assert.All([idle, picked], p => Assert.DoesNotContain(Descendants(p).OfType<UiButton>(), b => gone.Contains(b.Id)));
        Assert.All([idle, picked], p => Assert.DoesNotContain(Descendants(p).OfType<UiButton>(), b => b.Variant == UiButtonVariant.Primary));
    }

    // ---- empty state ---------------------------------------------------------------------------------------------

    [Fact]
    public async Task An_empty_forest_shows_a_small_preview()
    {
        FakePluginContext ctx = await StartAsync();

        UiPage page = await RenderPageAsync(ctx);

        Assert.True(UiTreeValidator.Validate(page).IsValid);
        UiScene preview = Assert.Single(Descendants(page).OfType<UiScene>(), s => s.Id == ForestIds.Preview);
        Assert.Equal(ForestIds.Preview, preview.Id);
        Assert.False(preview.AllowPick);
        Assert.False(preview.AllowRotate);
        Assert.NotEmpty(preview.Items);
        Assert.DoesNotContain(Descendants(page).OfType<UiScene>(), s => s.Id == ForestIds.Scene);
        Assert.Empty(Descendants(page).OfType<UiCard>());
    }

    // ---- picking up and moving -----------------------------------------------------------------------------------

    [Fact]
    public async Task Clicking_an_object_picks_it_up_at_once_with_only_a_pick_a_tile_row()
    {
        (FakePluginContext ctx, IUiPagePlugin page) = await PlantedAsync();
        string objectId = FirstObjectId((await LoadAsync(ctx)).GetView());

        await ctx.SendActionAsync(page, UiAction.Click(objectId), CancellationToken.None);
        UiPage picked = await RenderPageAsync(ctx);

        Assert.True(Assert.Single(Garden(picked).Items, i => i.Id == objectId).IsSelected);
        Assert.True(Garden(picked).AllowPick);
        Assert.True(HasText(picked, "Pick a tile"));
        Assert.Equal([ForestIds.Cancel], PickRowIds(picked));
        Assert.Equal(UiButtonVariant.Subtle, ButtonWithId(picked, ForestIds.Cancel).Variant);
        Assert.False(HasText(picked, "Jan 1"));
        Assert.False(HasText(picked, "52 min"));
        Assert.True(UiTreeValidator.Validate(picked).IsValid);
    }

    [Fact]
    public async Task Clicking_the_picked_up_object_again_puts_it_down()
    {
        (FakePluginContext ctx, IUiPagePlugin page) = await PlantedAsync();
        string objectId = FirstObjectId((await LoadAsync(ctx)).GetView());
        await ctx.SendActionAsync(page, UiAction.Click(objectId), CancellationToken.None);

        await ctx.SendActionAsync(page, UiAction.Click(objectId), CancellationToken.None);

        UiPage after = await RenderPageAsync(ctx);
        Assert.False(Garden(after).AllowPick);
        Assert.DoesNotContain(Garden(after).Items, i => i.IsSelected);
        Assert.False(HasText(after, "Pick a tile"));
    }

    [Fact]
    public async Task Picking_an_empty_tile_drops_the_picked_up_object_there_and_pins_it()
    {
        (FakePluginContext ctx, IUiPagePlugin page) = await PlantedAsync();
        ForestView before = (await LoadAsync(ctx)).GetView();
        (int column, int row) = FreeTile(before);
        await ctx.SendActionAsync(page, Pick(column, row), CancellationToken.None);   // nothing picked up: ignored
        Assert.Equal((before.Objects[0].Column, before.Objects[0].Row), ((await LoadAsync(ctx)).GetView().Objects[0].Column, (await LoadAsync(ctx)).GetView().Objects[0].Row));
        await ctx.SendActionAsync(page, UiAction.Click(FirstObjectId(before)), CancellationToken.None);

        await ctx.SendActionAsync(page, Pick(column, row), CancellationToken.None);

        ForestObject moved = Assert.Single((await LoadAsync(ctx)).GetView().Objects);
        Assert.Equal((column, row, true), (moved.Column, moved.Row, moved.Pinned));
        UiPage done = await RenderPageAsync(ctx);
        Assert.False(Garden(done).AllowPick);
        Assert.False(HasText(done, "Pick a tile"));
    }

    [Fact]
    public async Task Cancel_puts_the_picked_up_object_down_without_moving_it()
    {
        (FakePluginContext ctx, IUiPagePlugin page) = await PlantedAsync();
        ForestObject before = Assert.Single((await LoadAsync(ctx)).GetView().Objects);
        await ctx.SendActionAsync(page, UiAction.Click(FirstObjectId((await LoadAsync(ctx)).GetView())), CancellationToken.None);

        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.Cancel), CancellationToken.None);

        UiPage after = await RenderPageAsync(ctx);
        Assert.False(Garden(after).AllowPick);
        Assert.DoesNotContain(Garden(after).Items, i => i.IsSelected);
        Assert.Null(FindButton(after, ForestIds.Cancel));
        ForestObject same = Assert.Single((await LoadAsync(ctx)).GetView().Objects);
        Assert.Equal((before.Column, before.Row, before.Pinned), (same.Column, same.Row, same.Pinned));
    }

    [Fact]
    public async Task Clicking_another_object_while_one_is_picked_up_picks_up_that_one_instead()
    {
        (FakePluginContext ctx, IUiPagePlugin page) = await PlantedAsync();
        await RunSessionAsync(ctx, 30);
        ForestView view = (await LoadAsync(ctx)).GetView();
        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.ObjectPrefix + view.Objects[0].Id), CancellationToken.None);

        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.ObjectPrefix + view.Objects[1].Id), CancellationToken.None);

        UiPage after = await RenderPageAsync(ctx);
        UiSceneItem selected = Assert.Single(Garden(after).Items, i => i.IsSelected);
        Assert.Equal(ForestIds.ObjectPrefix + view.Objects[1].Id, selected.Id);
        Assert.True(Garden(after).AllowPick);
    }

    [Fact]
    public async Task A_click_on_a_path_tile_changes_nothing_and_keeps_the_object_picked_up()
    {
        (FakePluginContext ctx, IUiPagePlugin page) = await PlantedAsync();
        await RunSessionAsync(ctx, 30);
        ForestView before = (await LoadAsync(ctx)).GetView();
        string pathId = Garden(await RenderPageAsync(ctx)).Items.FirstOrDefault(i => i.Id.StartsWith(ForestIds.PathPrefix, StringComparison.Ordinal))?.Id ?? "path-0-0";
        await ctx.SendActionAsync(page, UiAction.Click(pathId), CancellationToken.None);   // nothing picked up
        await ctx.SendActionAsync(page, UiAction.Click(FirstObjectId(before)), CancellationToken.None);

        await ctx.SendActionAsync(page, UiAction.Click(pathId), CancellationToken.None);
        await ctx.SendActionAsync(page, UiAction.Click("path-x-y"), CancellationToken.None);

        ForestView after = (await LoadAsync(ctx)).GetView();
        Assert.Equal(before.Objects.Select(o => (o.Id, o.Column, o.Row)), after.Objects.Select(o => (o.Id, o.Column, o.Row)));
        Assert.True(Garden(await RenderPageAsync(ctx)).AllowPick);
    }

    [Fact]
    public async Task A_growing_sapling_can_be_picked_up_but_never_removed()
    {
        FakePluginContext ctx = await StartAsync();
        IUiPagePlugin page = ctx.GetExtension<IUiPagePlugin>();
        await ctx.RenderAsync(page, CancellationToken.None);
        await ctx.PublishAsync(new SessionStarted(Guid.NewGuid(), TimeSpan.FromMinutes(25), ctx.FakeTime.GetUtcNow()), CancellationToken.None);
        ForestObject sapling = Assert.Single((await LoadAsync(ctx)).GetView().Objects, o => o.Growing);

        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.ObjectPrefix + sapling.Id), CancellationToken.None);
        UiPage picked = await RenderPageAsync(ctx);

        Assert.Equal([ForestIds.Cancel], PickRowIds(picked));
        Assert.True(UiTreeValidator.Validate(picked).IsValid);
    }

    [Fact]
    public async Task A_picked_up_withered_tree_offers_removal_with_the_fee_enabled_only_when_affordable()
    {
        FakePluginContext ctx = await StartAsync();
        await RunSessionAsync(ctx, 30, SessionEndReason.BreakGlass);
        IUiPagePlugin page = ctx.GetExtension<IUiPagePlugin>();
        await ctx.RenderAsync(page, CancellationToken.None);
        ForestView view = (await LoadAsync(ctx)).GetView();
        await ctx.SendActionAsync(page, UiAction.Click(FirstObjectId(view)), CancellationToken.None);

        UiPage broke = await RenderPageAsync(ctx);

        Assert.Equal([ForestIds.Cancel, ForestIds.Remove], PickRowIds(broke));
        UiButton remove = ButtonWithId(broke, ForestIds.Remove);
        Assert.Equal($"Remove ({ForestLimits.WitheredRemovalFee} coins)", remove.Label);
        Assert.Equal(UiButtonVariant.Subtle, remove.Variant);
        Assert.False(remove.IsEnabled);

        await RunSessionAsync(ctx, 30);
        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.Cancel), CancellationToken.None);
        await ctx.SendActionAsync(page, UiAction.Click(FirstObjectId(view)), CancellationToken.None);
        UiPage funded = await RenderPageAsync(ctx);
        Assert.True(ButtonWithId(funded, ForestIds.Remove).IsEnabled);
        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.Remove), CancellationToken.None);

        Assert.DoesNotContain((await LoadAsync(ctx)).GetView().Objects, o => o.StageValue == ForestStage.Withered);
        Assert.False(Garden(await RenderPageAsync(ctx)).AllowPick);
    }

    [Fact]
    public async Task A_picked_up_decoration_can_be_put_away_into_the_inventory()
    {
        (FakePluginContext ctx, IUiPagePlugin page, ForestObject mushrooms) = await WithPlacedMushroomsAsync();
        int coins = (await LoadAsync(ctx)).GetView().Coins;

        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.ObjectPrefix + mushrooms.Id.ToString(CultureInfo.InvariantCulture)), CancellationToken.None);
        UiPage picked = await RenderPageAsync(ctx);
        Assert.Equal([ForestIds.Cancel, ForestIds.Remove], PickRowIds(picked));
        UiButton putAway = ButtonWithId(picked, ForestIds.Remove);
        Assert.Equal(("Put away", UiButtonVariant.Subtle), (putAway.Label, putAway.Variant));
        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.Remove), CancellationToken.None);

        ForestView after = (await LoadAsync(ctx)).GetView();
        Assert.DoesNotContain(after.Objects, o => o.Species == "mushrooms");
        Assert.Equal(coins, after.Coins);
        UiPage shop = await RenderPageAsync(ctx);
        Assert.Equal("Mushrooms ×1", ButtonWithId(shop, ForestIds.ItemPrefix + "mushrooms").Label);
        Assert.Equal("Place", ButtonWithId(shop, ForestIds.PlacePrefix + "mushrooms").Label);
    }

    // ---- placing -------------------------------------------------------------------------------------------------

    [Fact]
    public async Task Buying_a_decoration_starts_placing_it_at_once_and_a_tile_pick_places_it()
    {
        (FakePluginContext ctx, IUiPagePlugin page) = await PlantedAsync(60);
        int coins = (await LoadAsync(ctx)).GetView().Coins;
        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.ShopTab(ShopCategory.Decorations)), CancellationToken.None);
        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.ItemPrefix + "mushrooms"), CancellationToken.None);

        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.BuyPrefix + "mushrooms"), CancellationToken.None);

        UiPage placing = await RenderPageAsync(ctx);
        Assert.Equal(coins - 60, (await LoadAsync(ctx)).GetView().Coins);
        Assert.True(Garden(placing).AllowPick);
        Assert.True(HasText(placing, "Pick a tile"));
        Assert.Equal([ForestIds.Cancel], PickRowIds(placing));
        Assert.DoesNotContain(Descendants(placing).OfType<UiButton>(), b => b.Label.StartsWith("Place Mushrooms", StringComparison.Ordinal));

        (int column, int row) = FreeTile((await LoadAsync(ctx)).GetView());
        await ctx.SendActionAsync(page, Pick(column, row), CancellationToken.None);

        UiPage done = await RenderPageAsync(ctx);
        Assert.Contains(Garden(done).Items, i => i.Model == "mushrooms" && i.Column == column && i.Row == row);
        Assert.False(Garden(done).AllowPick);
        Assert.Equal("Mushrooms", ButtonWithId(done, ForestIds.ItemPrefix + "mushrooms").Label);
        Assert.Equal("Buy", ButtonWithId(done, ForestIds.BuyPrefix + "mushrooms").Label);
        Assert.True(UiTreeValidator.Validate(done).IsValid);
    }

    [Fact]
    public async Task Cancel_while_placing_keeps_the_decoration_in_the_inventory_and_place_starts_placing_again()
    {
        (FakePluginContext ctx, IUiPagePlugin page) = await PlantedAsync(60);
        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.ShopTab(ShopCategory.Decorations)), CancellationToken.None);
        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.ItemPrefix + "mushrooms"), CancellationToken.None);
        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.BuyPrefix + "mushrooms"), CancellationToken.None);

        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.Cancel), CancellationToken.None);

        UiPage kept = await RenderPageAsync(ctx);
        Assert.False(Garden(kept).AllowPick);
        Assert.Equal(1, (await LoadAsync(ctx)).GetView().Inventory["mushrooms"]);
        Assert.Equal("Mushrooms ×1", ButtonWithId(kept, ForestIds.ItemPrefix + "mushrooms").Label);
        UiButton place = Assert.Single(ShopActions(kept));
        Assert.Equal(("Place", ForestIds.PlacePrefix + "mushrooms"), (place.Label, place.Id));

        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.PlacePrefix + "mushrooms"), CancellationToken.None);

        UiPage placing = await RenderPageAsync(ctx);
        Assert.True(Garden(placing).AllowPick);
        Assert.True(HasText(placing, "Pick a tile"));
        (int column, int row) = FreeTile((await LoadAsync(ctx)).GetView());
        await ctx.SendActionAsync(page, Pick(column, row), CancellationToken.None);
        Assert.Contains(Garden(await RenderPageAsync(ctx)).Items, i => i.Model == "mushrooms" && i.Column == column && i.Row == row);
    }

    // ---- shop ----------------------------------------------------------------------------------------------------

    [Fact]
    public async Task The_shop_lists_names_only_and_shows_one_short_line_with_one_action_for_the_selection()
    {
        (FakePluginContext ctx, IUiPagePlugin page) = await PlantedAsync(160);

        UiPage trees = await RenderPageAsync(ctx);

        Assert.DoesNotContain(Descendants(trees).OfType<UiScene>(), s => s.Id != ForestIds.Scene);
        Assert.Equal(
            [.. ForestCatalog.All.Where(s => s.Kind == ForestKind.Tree).Select(s => s.Name)],
            [.. Descendants(trees).OfType<UiButton>().Where(b => b.Id.StartsWith(ForestIds.ItemPrefix, StringComparison.Ordinal)).Select(b => b.Label)]);
        Assert.Equal(UiButtonVariant.Secondary, ButtonWithId(trees, ForestIds.ItemPrefix + "oak").Variant);
        UiButton planting = Assert.Single(ShopActions(trees));
        Assert.Equal(("Planting", ForestIds.SelectPrefix + "oak", false), (planting.Label, planting.Id, planting.IsEnabled));
        Assert.True(HasText(trees, "Oak"));
        Assert.DoesNotContain(Descendants(trees).OfType<UiText>(), t => t.Text.StartsWith("Need", StringComparison.Ordinal));

        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.ItemPrefix + "pine"), CancellationToken.None);
        UiPage pine = await RenderPageAsync(ctx);
        UiButton plantNext = Assert.Single(ShopActions(pine));
        Assert.Equal(("Plant next", ForestIds.SelectPrefix + "pine", true), (plantNext.Label, plantNext.Id, plantNext.IsEnabled));
        Assert.True(HasText(pine, "Pine"));

        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.ItemPrefix + "birch"), CancellationToken.None);
        UiPage birch = await RenderPageAsync(ctx);
        UiButton unlock = Assert.Single(ShopActions(birch));
        Assert.Equal(("Unlock", ForestIds.UnlockPrefix + "birch", true), (unlock.Label, unlock.Id, unlock.IsEnabled));
        Assert.True(HasText(birch, "Birch · 150"));

        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.ItemPrefix + "maple"), CancellationToken.None);
        UiPage maple = await RenderPageAsync(ctx);
        Assert.False(Assert.Single(ShopActions(maple)).IsEnabled);
        Assert.True(HasText(maple, "Autumn maple · 250"));
        Assert.DoesNotContain(Descendants(maple).OfType<UiText>(), t => t.Text.StartsWith("Need", StringComparison.Ordinal));

        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.UnlockPrefix + "birch"), CancellationToken.None);
        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.ItemPrefix + "birch"), CancellationToken.None);
        UiPage unlocked = await RenderPageAsync(ctx);
        Assert.Equal("Plant next", Assert.Single(ShopActions(unlocked)).Label);
        Assert.True(HasText(unlocked, "Birch"));
        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.SelectPrefix + "birch"), CancellationToken.None);

        UiPage after = await RenderPageAsync(ctx);
        Assert.Equal("birch", (await LoadAsync(ctx)).GetView().Chosen);
        Assert.Equal(("Planting", false), (Assert.Single(ShopActions(after)).Label, Assert.Single(ShopActions(after)).IsEnabled));
    }

    [Fact]
    public async Task A_locked_species_cannot_be_planted_next()
    {
        (FakePluginContext ctx, IUiPagePlugin page) = await PlantedAsync();

        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.SelectPrefix + "birch"), CancellationToken.None);

        Assert.Equal("oak", (await LoadAsync(ctx)).GetView().Chosen);
    }

    [Fact]
    public async Task Decorations_show_owned_counts_and_disable_buy_when_unaffordable_without_a_need_sentence()
    {
        (FakePluginContext ctx, IUiPagePlugin page) = await PlantedAsync(200);
        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.ShopTab(ShopCategory.Decorations)), CancellationToken.None);
        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.ItemPrefix + "rock"), CancellationToken.None);
        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.BuyPrefix + "rock"), CancellationToken.None);
        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.Cancel), CancellationToken.None);

        UiPage rock = await RenderPageAsync(ctx);
        Assert.Equal("Mossy rock ×1", ButtonWithId(rock, ForestIds.ItemPrefix + "rock").Label);
        Assert.True(HasText(rock, "Mossy rock"));
        Assert.Equal("Place", Assert.Single(ShopActions(rock)).Label);

        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.ItemPrefix + "cabin"), CancellationToken.None);
        UiPage cabin = await RenderPageAsync(ctx);
        Assert.True(HasText(cabin, "Cabin · 900"));
        UiButton buyCabin = Assert.Single(ShopActions(cabin));
        Assert.Equal(("Buy", ForestIds.BuyPrefix + "cabin", false), (buyCabin.Label, buyCabin.Id, buyCabin.IsEnabled));
        Assert.DoesNotContain(Descendants(cabin).OfType<UiText>(), t => t.Text.StartsWith("Need", StringComparison.Ordinal));

        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.ItemPrefix + "bench"), CancellationToken.None);
        Assert.True(Assert.Single(ShopActions(await RenderPageAsync(ctx))).IsEnabled);
    }

    [Fact]
    public async Task Shop_tabs_switch_between_trees_bushes_and_decorations()
    {
        (FakePluginContext ctx, IUiPagePlugin page) = await PlantedAsync();
        foreach ((ShopCategory category, string id) in new[] { (ShopCategory.Bushes, "bush"), (ShopCategory.Decorations, "rock"), (ShopCategory.Trees, "oak") })
        {
            await ctx.SendActionAsync(page, UiAction.Click(ForestIds.ShopTab(category)), CancellationToken.None);

            UiPage shown = await RenderPageAsync(ctx);

            Assert.Contains(Descendants(shown).OfType<UiButton>(), b => b.Id == ForestIds.ItemPrefix + id);
            Assert.Equal(UiButtonVariant.Secondary, ButtonWithId(shown, ForestIds.ShopTab(category)).Variant);
        }
    }

    // ---- limits --------------------------------------------------------------------------------------------------

    [Fact]
    public async Task A_forest_with_every_species_and_stage_stays_under_the_document_limit_on_every_tab()
    {
        List<string> objects = [];
        int index = 0;
        foreach (ForestSpecies species in ForestCatalog.All)
        {
            foreach (int stage in species.Kind == ForestKind.Decoration ? [2] : new[] { 0, 1, 2, 3, 4 })
            {
                objects.Add($$"""{"i":{{index + 1}},"k":"{{species.Id}}","g":{{stage}},"c":{{index % 10}},"r":{{index / 10}},"m":30}""");
                index++;
            }
        }

        string json = $$"""{"v":1,"z":10,"o":[{{string.Join(",", objects)}}]}""";
        FakePluginContext ctx = await StartAsync(c => c.Storage.WriteAsync(ForestStore.DataKey, json, CancellationToken.None));
        IUiPagePlugin plugin = ctx.GetExtension<IUiPagePlugin>();

        foreach (ShopCategory category in Enum.GetValues<ShopCategory>())
        {
            await ctx.SendActionAsync(plugin, UiAction.Click(ForestIds.ShopTab(category)), CancellationToken.None);
            await ctx.SendActionAsync(plugin, UiAction.Click(ForestIds.ObjectPrefix + "1"), CancellationToken.None);
            UiPage page = await RenderPageAsync(ctx);

            Assert.True(UiTreeValidator.Validate(page).IsValid);
            Assert.True(Encoding.UTF8.GetByteCount(UiJson.Serialize(page)) <= UiJson.MaxDocumentBytes, $"The {category} page is over the document limit.");
        }
    }

    [Fact]
    public void The_example_forest_renders_without_interactive_controls_and_fits_the_document_limit()
    {
        ForestView view = ForestSampleData.Create(1000, TimeZoneInfo.Utc);

        foreach (ShopCategory category in Enum.GetValues<ShopCategory>())
        {
            UiPage page = Ui.Page("Forest", [.. ForestLayout.Body(view, TimeZoneInfo.Utc, false, category)]);

            Assert.True(UiTreeValidator.Validate(page).IsValid);
            Assert.False(Garden(page).AllowPick);
            Assert.True(Encoding.UTF8.GetByteCount(UiJson.Serialize(page)) <= UiJson.MaxDocumentBytes);
        }
    }

    // ---- widget --------------------------------------------------------------------------------------------------

    [Fact]
    public async Task The_widget_leads_with_one_stat_then_a_mini_forest_without_camera_or_clicks()
    {
        (FakePluginContext ctx, _) = await PlantedAsync(30);
        IDashboardWidgetPlugin widget = ctx.GetExtension<IDashboardWidgetPlugin>();

        UiCard card = Assert.IsType<UiCard>(await ctx.RenderAsync(widget, CancellationToken.None));

        Assert.Null(card.Title);
        Assert.Null(card.Subtitle);
        Assert.Null(card.Icon);
        Assert.IsType<UiStatTile>(card.Children[0]);
        UiStatTile tile = Assert.Single(Descendants(card).OfType<UiStatTile>());
        Assert.Equal(("1 plant", "30 coins"), (tile.Value, tile.Caption));
        UiScene mini = Assert.Single(Descendants(card).OfType<UiScene>());
        Assert.False(mini.AllowRotate);
        Assert.False(mini.AllowPick);
        Assert.InRange(mini.Height, 64, 160);
        Assert.Empty(Descendants(card).OfType<UiButton>());
        Assert.Empty(Descendants(card).OfType<UiCard>().Where(c => c != card));
        Assert.Empty(Descendants(card).OfType<UiGlyph>());
    }

    [Fact]
    public async Task The_empty_widget_shows_one_calm_line_and_no_scene()
    {
        FakePluginContext ctx = await StartAsync();

        UiCard card = Assert.IsType<UiCard>(await ctx.RenderAsync(ctx.GetExtension<IDashboardWidgetPlugin>(), CancellationToken.None));

        Assert.Contains(Descendants(card).OfType<UiText>(), t => t.Text == "Finish a session to plant your first tree.");
        Assert.Empty(Descendants(card).OfType<UiScene>());
    }
}
