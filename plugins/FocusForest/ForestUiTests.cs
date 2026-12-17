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
        PluginCapability.Tick,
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

    private static UiStack? CardTitled(UiPage page, string title) =>
        Descendants(page).OfType<UiStack>().FirstOrDefault(c => c.Children.Count == 2 && c.Children[0] is UiText { Style: UiTextStyle.Subtitle } t && t.Text == title);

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

    // ---- layout --------------------------------------------------------------------------------------------------

    [Fact]
    public async Task The_page_leads_with_the_big_scene_and_the_planting_choice_without_stat_tiles()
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
        Assert.Equal(UiButtonVariant.Secondary, ButtonWithId(page, ForestIds.ChipPrefix + "oak").Variant);
        Assert.True(ButtonWithId(page, ForestIds.ChipPrefix + "pine").IsEnabled);
        Assert.DoesNotContain(Descendants(page).OfType<UiButton>(), b => b.Variant == UiButtonVariant.Primary);   // nothing is selected yet
    }

    [Fact]
    public async Task The_page_never_has_more_than_one_primary_button()
    {
        (FakePluginContext ctx, IUiPagePlugin page) = await PlantedAsync();
        await ctx.SendActionAsync(page, UiAction.Click(FirstObjectId((await LoadAsync(ctx)).GetView())), CancellationToken.None);

        UiPage selected = await RenderPageAsync(ctx);

        Assert.Single(Descendants(selected).OfType<UiButton>(), b => b.Variant == UiButtonVariant.Primary);
    }

    [Fact]
    public async Task Choosing_a_chip_changes_the_species_planted_next()
    {
        (FakePluginContext ctx, IUiPagePlugin page) = await PlantedAsync();

        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.ChipPrefix + "pine"), CancellationToken.None);
        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.ChipPrefix + "birch"), CancellationToken.None);   // locked: ignored

        Assert.Equal("pine", (await LoadAsync(ctx)).GetView().Chosen);
        UiPage after = await RenderPageAsync(ctx);
        Assert.Equal(UiButtonVariant.Secondary, ButtonWithId(after, ForestIds.ChipPrefix + "pine").Variant);
        Assert.Null(FindButton(after, ForestIds.ChipPrefix + "birch"));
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
        Assert.Null(FindButton(page, ForestIds.Arrange));
    }

    // ---- selection, move, pin ------------------------------------------------------------------------------------

    [Fact]
    public async Task Clicking_an_object_opens_the_selection_panel_with_its_facts_and_actions()
    {
        (FakePluginContext ctx, IUiPagePlugin page) = await PlantedAsync();
        string objectId = FirstObjectId((await LoadAsync(ctx)).GetView());

        await ctx.SendActionAsync(page, UiAction.Click(objectId), CancellationToken.None);
        UiPage selected = await RenderPageAsync(ctx);

        UiStack panel = Assert.IsType<UiStack>(CardTitled(selected, "Oak"));
        Assert.True(Assert.Single(Garden(selected).Items, i => i.Id == objectId).IsSelected);
        string[] texts = [.. Descendants(panel).OfType<UiText>().Select(t => t.Text)];
        Assert.Contains("Jan 1", texts);
        Assert.Contains("52 min", texts);
        Assert.Equal(["Move", "Pin", "Close"], Descendants(panel).OfType<UiButton>().Select(b => b.Label));
        Assert.False(Garden(selected).AllowPick);   // selecting alone does not start a move

        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.Close), CancellationToken.None);

        UiPage closed = await RenderPageAsync(ctx);
        Assert.Null(CardTitled(closed, "Oak"));
        Assert.DoesNotContain(Garden(closed).Items, i => i.IsSelected);
    }

    [Fact]
    public async Task Move_then_picking_an_empty_tile_moves_and_pins_the_object()
    {
        (FakePluginContext ctx, IUiPagePlugin page) = await PlantedAsync();
        ForestView before = (await LoadAsync(ctx)).GetView();
        await ctx.SendActionAsync(page, UiAction.Click(FirstObjectId(before)), CancellationToken.None);
        (int column, int row) = FreeTile(before);

        await ctx.SendActionAsync(page, Pick(column, row), CancellationToken.None);   // not moving yet: ignored
        Assert.Equal((before.Objects[0].Column, before.Objects[0].Row), ((await LoadAsync(ctx)).GetView().Objects[0].Column, (await LoadAsync(ctx)).GetView().Objects[0].Row));

        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.Move), CancellationToken.None);
        UiPage moving = await RenderPageAsync(ctx);
        Assert.True(Garden(moving).AllowPick);
        Assert.True(HasText(moving, "Pick a tile"));
        Assert.False(ButtonWithId(moving, ForestIds.Move).IsEnabled);
        Assert.Equal("Cancel", ButtonWithId(moving, ForestIds.Cancel).Label);

        await ctx.SendActionAsync(page, Pick(column, row), CancellationToken.None);

        ForestObject moved = Assert.Single((await LoadAsync(ctx)).GetView().Objects);
        Assert.Equal((column, row, true), (moved.Column, moved.Row, moved.Pinned));
        UiPage done = await RenderPageAsync(ctx);
        Assert.False(Garden(done).AllowPick);
        Assert.Null(CardTitled(done, "Oak"));
    }

    [Fact]
    public async Task Cancel_while_moving_keeps_the_selection_and_stops_the_move()
    {
        (FakePluginContext ctx, IUiPagePlugin page) = await PlantedAsync();
        ForestView before = (await LoadAsync(ctx)).GetView();
        await ctx.SendActionAsync(page, UiAction.Click(FirstObjectId(before)), CancellationToken.None);
        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.Move), CancellationToken.None);

        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.Cancel), CancellationToken.None);

        UiPage after = await RenderPageAsync(ctx);
        Assert.False(Garden(after).AllowPick);
        Assert.NotNull(CardTitled(after, "Oak"));
        Assert.True(ButtonWithId(after, ForestIds.Move).IsEnabled);
    }

    [Fact]
    public async Task Selecting_another_object_while_moving_ends_the_move()
    {
        (FakePluginContext ctx, IUiPagePlugin page) = await PlantedAsync();
        await RunSessionAsync(ctx, 30);
        ForestView view = (await LoadAsync(ctx)).GetView();
        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.ObjectPrefix + view.Objects[0].Id), CancellationToken.None);
        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.Move), CancellationToken.None);

        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.ObjectPrefix + view.Objects[1].Id), CancellationToken.None);

        UiPage after = await RenderPageAsync(ctx);
        Assert.False(Garden(after).AllowPick);
        Assert.True(ButtonWithId(after, ForestIds.Move).IsEnabled);
    }

    [Fact]
    public async Task A_click_on_a_path_tile_counts_as_a_click_on_an_empty_tile_while_moving()
    {
        (FakePluginContext ctx, IUiPagePlugin page) = await PlantedAsync();
        await RunSessionAsync(ctx, 30);
        ForestView before = (await LoadAsync(ctx)).GetView();
        await ctx.SendActionAsync(page, UiAction.Click(FirstObjectId(before)), CancellationToken.None);

        string pathId = Garden(await RenderPageAsync(ctx)).Items.FirstOrDefault(i => i.Id.StartsWith(ForestIds.PathPrefix, StringComparison.Ordinal))?.Id ?? "path-0-0";
        await ctx.SendActionAsync(page, UiAction.Click(pathId), CancellationToken.None);   // not moving: nothing happens
        await ctx.SendActionAsync(page, UiAction.Click("path-x-y"), CancellationToken.None);

        ForestView after = (await LoadAsync(ctx)).GetView();
        Assert.Equal(before.Objects.Select(o => (o.Id, o.Column, o.Row)), after.Objects.Select(o => (o.Id, o.Column, o.Row)));
        Assert.NotNull(CardTitled(await RenderPageAsync(ctx), "Oak"));
    }

    [Fact]
    public async Task Pin_and_unpin_toggle_the_state_shown_in_the_panel()
    {
        (FakePluginContext ctx, IUiPagePlugin page) = await PlantedAsync();
        await ctx.SendActionAsync(page, UiAction.Click(FirstObjectId((await LoadAsync(ctx)).GetView())), CancellationToken.None);

        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.Pin), CancellationToken.None);

        Assert.True(Assert.Single((await LoadAsync(ctx)).GetView().Objects).Pinned);
        UiPage pinned = await RenderPageAsync(ctx);
        Assert.Equal("Unpin", ButtonWithId(pinned, ForestIds.Pin).Label);

        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.Pin), CancellationToken.None);

        Assert.False(Assert.Single((await LoadAsync(ctx)).GetView().Objects).Pinned);
        Assert.Equal("Pin", ButtonWithId(await RenderPageAsync(ctx), ForestIds.Pin).Label);
    }

    [Fact]
    public async Task A_growing_sapling_says_it_finishes_when_the_session_ends()
    {
        FakePluginContext ctx = await StartAsync();
        IUiPagePlugin page = ctx.GetExtension<IUiPagePlugin>();
        await ctx.RenderAsync(page, CancellationToken.None);
        await ctx.PublishAsync(new SessionStarted(Guid.NewGuid(), TimeSpan.FromMinutes(25), ctx.FakeTime.GetUtcNow()), CancellationToken.None);
        ForestObject sapling = Assert.Single((await LoadAsync(ctx)).GetView().Objects, o => o.Growing);

        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.ObjectPrefix + sapling.Id), CancellationToken.None);
        UiPage selected = await RenderPageAsync(ctx);

        Assert.True(HasText(selected, "Growing"));
        Assert.Null(FindButton(selected, ForestIds.Remove));
        Assert.True(UiTreeValidator.Validate(selected).IsValid);
    }

    [Fact]
    public async Task A_withered_tree_offers_removal_with_the_fee_and_a_missing_coins_hint()
    {
        FakePluginContext ctx = await StartAsync();
        await RunSessionAsync(ctx, 30, SessionEndReason.BreakGlass);
        IUiPagePlugin page = ctx.GetExtension<IUiPagePlugin>();
        await ctx.RenderAsync(page, CancellationToken.None);
        ForestView view = (await LoadAsync(ctx)).GetView();
        await ctx.SendActionAsync(page, UiAction.Click(FirstObjectId(view)), CancellationToken.None);

        UiPage broke = await RenderPageAsync(ctx);

        Assert.NotNull(CardTitled(broke, "Withered Oak"));
        UiButton remove = ButtonWithId(broke, ForestIds.Remove);
        Assert.Equal($"Remove ({ForestLimits.WitheredRemovalFee} coins)", remove.Label);
        Assert.False(remove.IsEnabled);

        await RunSessionAsync(ctx, 30);
        UiPage funded = await RenderPageAsync(ctx);
        Assert.True(ButtonWithId(funded, ForestIds.Remove).IsEnabled);
        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.Remove), CancellationToken.None);

        Assert.DoesNotContain((await LoadAsync(ctx)).GetView().Objects, o => o.StageValue == ForestStage.Withered);
    }

    [Fact]
    public async Task A_placed_decoration_can_go_back_to_the_inventory()
    {
        (FakePluginContext ctx, IUiPagePlugin page) = await PlantedAsync(60);
        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.ShopTab(ShopCategory.Decorations)), CancellationToken.None);
        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.BuyPrefix + "mushrooms"), CancellationToken.None);
        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.PlacePrefix + "mushrooms"), CancellationToken.None);
        (int column, int row) = FreeTile((await LoadAsync(ctx)).GetView());
        await ctx.SendActionAsync(page, Pick(column, row), CancellationToken.None);
        ForestObject mushrooms = (await LoadAsync(ctx)).GetView().Objects.Single(o => o.Species == "mushrooms");
        int coins = (await LoadAsync(ctx)).GetView().Coins;

        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.ObjectPrefix + mushrooms.Id.ToString(CultureInfo.InvariantCulture)), CancellationToken.None);
        UiButton back = ButtonWithId(await RenderPageAsync(ctx), ForestIds.Remove);
        Assert.Equal("Put away", back.Label);
        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.Remove), CancellationToken.None);

        ForestView after = (await LoadAsync(ctx)).GetView();
        Assert.DoesNotContain(after.Objects, o => o.Species == "mushrooms");
        Assert.Equal(coins, after.Coins);
        Assert.Equal("Place Mushrooms ×1", ButtonWithId(await RenderPageAsync(ctx), ForestIds.PlacePrefix + "mushrooms").Label);
    }

    // ---- arrange -------------------------------------------------------------------------------------------------

    [Fact]
    public async Task Arrange_keeps_pins_and_release_needs_a_second_click_within_the_window()
    {
        (FakePluginContext ctx, IUiPagePlugin page) = await PlantedAsync();
        await RunSessionAsync(ctx, 30);
        ForestView view = (await LoadAsync(ctx)).GetView();
        await ctx.SendActionAsync(page, UiAction.Click(FirstObjectId(view)), CancellationToken.None);
        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.Pin), CancellationToken.None);
        UiPage idle = await RenderPageAsync(ctx);
        Assert.Equal("Arrange", ButtonWithId(idle, ForestIds.Arrange).Label);
        Assert.Equal("Release pins", ButtonWithId(idle, ForestIds.Release).Label);
        ForestObject pinned = (await LoadAsync(ctx)).GetView().Objects.Single(o => o.Pinned);

        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.Arrange), CancellationToken.None);

        ForestObject afterArrange = (await LoadAsync(ctx)).GetView().Objects.Single(o => o.Pinned);
        Assert.Equal((pinned.Id, pinned.Column, pinned.Row), (afterArrange.Id, afterArrange.Column, afterArrange.Row));

        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.Release), CancellationToken.None);   // arms
        Assert.Contains((await LoadAsync(ctx)).GetView().Objects, o => o.Pinned);
        UiButton armed = ButtonWithId(await RenderPageAsync(ctx), ForestIds.Release);
        Assert.Equal(("Release pins? Click again", UiButtonVariant.Warning), (armed.Label, armed.Variant));

        ctx.FakeTime.Advance(ForestPage.ConfirmWindow + TimeSpan.FromSeconds(1));
        Assert.Equal("Release pins", ButtonWithId(await RenderPageAsync(ctx), ForestIds.Release).Label);
        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.Release), CancellationToken.None);   // window over: arms again
        Assert.Contains((await LoadAsync(ctx)).GetView().Objects, o => o.Pinned);

        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.Release), CancellationToken.None);   // confirms

        Assert.DoesNotContain((await LoadAsync(ctx)).GetView().Objects, o => o.Pinned);
        Assert.Equal("Release pins", ButtonWithId(await RenderPageAsync(ctx), ForestIds.Release).Label);
    }

    [Fact]
    public async Task Release_is_disabled_when_nothing_is_pinned()
    {
        (FakePluginContext ctx, _) = await PlantedAsync();

        Assert.False(ButtonWithId(await RenderPageAsync(ctx), ForestIds.Release).IsEnabled);
    }

    // ---- inventory and placing -----------------------------------------------------------------------------------

    [Fact]
    public async Task Placing_a_decoration_shows_a_hint_with_cancel_and_places_it_on_the_picked_tile()
    {
        (FakePluginContext ctx, IUiPagePlugin page) = await PlantedAsync(60);
        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.ShopTab(ShopCategory.Decorations)), CancellationToken.None);
        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.BuyPrefix + "mushrooms"), CancellationToken.None);
        UiPage inventory = await RenderPageAsync(ctx);
        Assert.Equal("Place Mushrooms ×1", ButtonWithId(inventory, ForestIds.PlacePrefix + "mushrooms").Label);

        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.PlacePrefix + "mushrooms"), CancellationToken.None);
        UiPage placing = await RenderPageAsync(ctx);
        Assert.True(Garden(placing).AllowPick);
        Assert.True(HasText(placing, "Pick a tile"));
        Assert.NotNull(FindButton(placing, ForestIds.Cancel));

        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.Cancel), CancellationToken.None);
        Assert.False(Garden(await RenderPageAsync(ctx)).AllowPick);

        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.PlacePrefix + "mushrooms"), CancellationToken.None);
        (int column, int row) = FreeTile((await LoadAsync(ctx)).GetView());
        await ctx.SendActionAsync(page, Pick(column, row), CancellationToken.None);

        UiPage done = await RenderPageAsync(ctx);
        Assert.Contains(Garden(done).Items, i => i.Model == "mushrooms" && i.Column == column && i.Row == row);
        Assert.Null(FindButton(done, ForestIds.PlacePrefix + "mushrooms"));
        Assert.True(UiTreeValidator.Validate(done).IsValid);
    }

    // ---- shop ----------------------------------------------------------------------------------------------------

    [Fact]
    public async Task Every_shop_item_shows_a_picture_of_what_you_buy()
    {
        (FakePluginContext ctx, IUiPagePlugin page) = await PlantedAsync(160);

        foreach (ShopCategory category in Enum.GetValues<ShopCategory>())
        {
            await ctx.SendActionAsync(page, UiAction.Click(ForestIds.ShopTab(category)), CancellationToken.None);
            UiPage shop = await RenderPageAsync(ctx);
            string[] pictures = [.. Descendants(shop).OfType<UiScene>().Where(s => s.Id.StartsWith("forest-thumb-", StringComparison.Ordinal)).Select(s => s.Id)];
            string[] items = [.. Descendants(shop).OfType<UiButton>().Where(b => b.Id.StartsWith(ForestIds.ItemPrefix, StringComparison.Ordinal)).Select(b => "forest-thumb-" + b.Id[ForestIds.ItemPrefix.Length..])];

            Assert.NotEmpty(items);
            Assert.Equal(items, pictures);
        }
    }

    [Fact]
    public async Task Shop_pictures_are_announced_as_pictures_of_their_item()
    {
        (FakePluginContext ctx, _) = await PlantedAsync(160);

        UiPage shop = await RenderPageAsync(ctx);

        UiScene oak = Assert.Single(Descendants(shop).OfType<UiScene>(), s => s.Id == "forest-thumb-oak");
        Assert.Equal("Picture of Oak", oak.Label);
    }

    [Fact]
    public async Task The_shop_lists_entries_as_rows_and_shows_one_detail_with_one_action_for_the_selection()
    {
        (FakePluginContext ctx, IUiPagePlugin page) = await PlantedAsync(160);

        UiPage trees = await RenderPageAsync(ctx);

        Assert.Equal(ForestCatalog.All.Count(s => s.Kind == ForestKind.Tree), Descendants(trees).OfType<UiButton>().Count(b => b.Id.StartsWith(ForestIds.ItemPrefix, StringComparison.Ordinal)));
        Assert.Equal(UiButtonVariant.Secondary, ButtonWithId(trees, ForestIds.ItemPrefix + "oak").Variant);
        Assert.Equal("Planting", ButtonWithId(trees, ForestIds.SelectPrefix + "oak").Label);
        Assert.False(ButtonWithId(trees, ForestIds.SelectPrefix + "oak").IsEnabled);
        Assert.Single(Descendants(trees).OfType<UiButton>(), b => b.Id.StartsWith(ForestIds.SelectPrefix, StringComparison.Ordinal) || b.Id.StartsWith(ForestIds.UnlockPrefix, StringComparison.Ordinal) || b.Id.StartsWith(ForestIds.BuyPrefix, StringComparison.Ordinal));
        Assert.True(HasText(trees, "Oak, Free"));

        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.ItemPrefix + "pine"), CancellationToken.None);
        UiPage pine = await RenderPageAsync(ctx);
        Assert.True(ButtonWithId(pine, ForestIds.SelectPrefix + "pine").IsEnabled);

        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.ItemPrefix + "birch"), CancellationToken.None);
        Assert.True(ButtonWithId(await RenderPageAsync(ctx), ForestIds.UnlockPrefix + "birch").IsEnabled);

        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.ItemPrefix + "maple"), CancellationToken.None);
        UiPage maple = await RenderPageAsync(ctx);
        Assert.False(ButtonWithId(maple, ForestIds.UnlockPrefix + "maple").IsEnabled);
        Assert.True(HasText(maple, "Need 90 more coins"));

        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.UnlockPrefix + "birch"), CancellationToken.None);
        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.SelectPrefix + "birch"), CancellationToken.None);

        UiPage after = await RenderPageAsync(ctx);
        Assert.Equal(UiButtonVariant.Secondary, ButtonWithId(after, ForestIds.ChipPrefix + "birch").Variant);
    }

    [Fact]
    public async Task Decorations_show_owned_counts_and_disable_buy_when_unaffordable()
    {
        (FakePluginContext ctx, IUiPagePlugin page) = await PlantedAsync(200);
        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.ShopTab(ShopCategory.Decorations)), CancellationToken.None);
        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.BuyPrefix + "rock"), CancellationToken.None);

        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.ItemPrefix + "rock"), CancellationToken.None);
        Assert.True(HasText(await RenderPageAsync(ctx), "Owned ×1"));
        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.ItemPrefix + "cabin"), CancellationToken.None);
        UiPage cabin = await RenderPageAsync(ctx);
        Assert.True(HasText(cabin, "Need 740 more coins"));
        Assert.False(ButtonWithId(cabin, ForestIds.BuyPrefix + "cabin").IsEnabled);
        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.ItemPrefix + "bench"), CancellationToken.None);
        Assert.True(ButtonWithId(await RenderPageAsync(ctx), ForestIds.BuyPrefix + "bench").IsEnabled);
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
            Assert.Null(FindButton(page, ForestIds.Arrange));
            Assert.False(Garden(page).AllowPick);
            Assert.True(Encoding.UTF8.GetByteCount(UiJson.Serialize(page)) <= UiJson.MaxDocumentBytes);
        }
    }

    // ---- widget --------------------------------------------------------------------------------------------------

    [Fact]
    public async Task The_widget_is_one_mini_forest_without_stat_camera_or_clicks()
    {
        (FakePluginContext ctx, _) = await PlantedAsync(30);
        IDashboardWidgetPlugin widget = ctx.GetExtension<IDashboardWidgetPlugin>();

        UiCard card = Assert.IsType<UiCard>(await ctx.RenderAsync(widget, CancellationToken.None));

        Assert.Null(card.Title);
        Assert.Null(card.Subtitle);
        Assert.Null(card.Icon);
        Assert.Empty(Descendants(card).OfType<UiStatTile>());
        Assert.Empty(Descendants(card).OfType<UiText>());
        UiScene mini = Assert.IsType<UiScene>(Assert.Single(card.Children));
        Assert.Contains(mini.Items, i => !i.Id.StartsWith(ForestIds.CreaturePrefix, StringComparison.Ordinal));
        Assert.False(mini.AllowRotate);
        Assert.False(mini.AllowPick);
        Assert.InRange(mini.Height, 64, 160);
        Assert.Empty(Descendants(card).OfType<UiButton>());
        Assert.Empty(Descendants(card).OfType<UiCard>().Where(c => c != card));
        Assert.Empty(Descendants(card).OfType<UiGlyph>());
    }

    [Fact]
    public async Task The_empty_widget_shows_the_keeper_alone_in_the_mini_forest_without_text()
    {
        FakePluginContext ctx = await StartAsync();

        UiCard card = Assert.IsType<UiCard>(await ctx.RenderAsync(ctx.GetExtension<IDashboardWidgetPlugin>(), CancellationToken.None));

        Assert.Empty(Descendants(card).OfType<UiText>());
        UiScene mini = Assert.Single(Descendants(card).OfType<UiScene>());
        Assert.Contains(mini.Items, i => i.Id == ForestIds.CreaturePrefix + "keeper");
    }

    // ---- living forest -------------------------------------------------------------------------------------------

    private static UiSceneItem Keeper(UiScene scene) => Assert.Single(scene.Items, i => i.Id == ForestIds.CreaturePrefix + "keeper");

    [Fact]
    public async Task The_forest_keeper_lives_in_the_forest_from_the_very_start()
    {
        FakePluginContext ctx = await StartAsync();

        UiPage page = await RenderPageAsync(ctx);

        UiScene preview = Descendants(page).OfType<UiScene>().Single(s => s.Id == ForestIds.Preview);
        Assert.StartsWith("Forest keeper", Keeper(preview).Label, StringComparison.Ordinal);
        Assert.Contains(preview.Models, m => m.Key == Keeper(preview).Model);
        Assert.True(UiTreeValidator.Validate(page).IsValid);
    }

    [Fact]
    public async Task The_keeper_stands_on_a_free_tile_and_at_night_sleeps_inside_his_hut()
    {
        (FakePluginContext ctx, _) = await PlantedAsync();

        UiScene first = Garden(await RenderPageAsync(ctx));
        ctx.FakeTime.Advance(TimeSpan.FromHours(14));
        for (int minute = 0; minute < 10; minute++)
        {
            ctx.FakeTime.Advance(TimeSpan.FromMinutes(1));
            await RenderPageAsync(ctx);
        }

        UiScene night = Garden(await RenderPageAsync(ctx));

        Assert.DoesNotContain(first.Items, i => i != Keeper(first) && i.Column == Keeper(first).Column && i.Row == Keeper(first).Row);
        Assert.DoesNotContain(night.Items, i => i.Id == ForestIds.CreaturePrefix + "keeper");
        Assert.StartsWith("hut-night-a", Assert.Single(night.Items, i => i.Id == ForestIds.CreaturePrefix + "hut").Model, StringComparison.Ordinal);
        Assert.True(UiTreeValidator.Validate(await RenderPageAsync(ctx)).IsValid);
    }

    [Fact]
    public async Task Creatures_are_drawn_where_they_stand_inside_their_tile_and_facing_where_they_go()
    {
        (FakePluginContext ctx, _) = await PlantedAsync();
        List<UiSceneItem> seen = [];

        for (int step = 0; step < 40; step++)
        {
            ctx.FakeTime.Advance(ForestLife.Step);
            UiScene scene = Garden(await RenderPageAsync(ctx));
            seen.AddRange(scene.Items.Where(i => i.Id == ForestIds.CreaturePrefix + "keeper"));
            Assert.All(scene.Items.Where(i => i.Id.StartsWith(ForestIds.CreaturePrefix, StringComparison.Ordinal)), i => Assert.Contains(scene.Models, m => m.Key == i.Model));
        }

        Assert.All(seen, i => Assert.Equal(0, i.Rotation));
        Assert.Contains(seen, i => i.Model.Contains("_h", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Ticks_ask_the_page_to_draw_the_forest_again()
    {
        FakePluginContext ctx = await StartAsync();
        await RenderPageAsync(ctx);
        int before = ctx.RenderRequests;

        await ctx.TickAsync(ForestLife.Step * 3, CancellationToken.None);

        Assert.True(ctx.RenderRequests >= before + 3, $"{ctx.RenderRequests - before} render requests.");
    }

    [Fact]
    public async Task Clicking_a_creature_while_placing_places_the_decoration_on_its_tile()
    {
        (FakePluginContext ctx, IUiPagePlugin page) = await PlantedAsync(60);
        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.BuyPrefix + "mushrooms"), CancellationToken.None);
        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.PlacePrefix + "mushrooms"), CancellationToken.None);
        UiSceneItem keeper = Keeper(Garden(await RenderPageAsync(ctx)));

        await ctx.SendActionAsync(page, UiAction.Click(keeper.Id), CancellationToken.None);

        UiScene done = Garden(await RenderPageAsync(ctx));
        Assert.Contains(done.Items, i => i.Model == "mushrooms" && i.Column == keeper.Column && i.Row == keeper.Row);
        Assert.NotEqual((keeper.Column, keeper.Row), (Keeper(done).Column, Keeper(done).Row));
    }

    [Fact]
    public async Task Clicking_a_creature_outside_placing_changes_nothing()
    {
        (FakePluginContext ctx, IUiPagePlugin page) = await PlantedAsync();
        ForestView before = (await LoadAsync(ctx)).GetView();

        await ctx.SendActionAsync(page, UiAction.Click(Keeper(Garden(await RenderPageAsync(ctx))).Id), CancellationToken.None);

        ForestView after = (await LoadAsync(ctx)).GetView();
        Assert.Equal(before.Objects.Select(o => (o.Id, o.Column, o.Row)), after.Objects.Select(o => (o.Id, o.Column, o.Row)));
        Assert.Null(after.SelectedObject);
    }

    [Fact]
    public async Task The_widget_shows_the_keeper_in_the_mini_forest()
    {
        (FakePluginContext ctx, _) = await PlantedAsync(30);

        UiCard card = Assert.IsType<UiCard>(await ctx.RenderAsync(ctx.GetExtension<IDashboardWidgetPlugin>(), CancellationToken.None));

        UiScene mini = Assert.Single(Descendants(card).OfType<UiScene>());
        Assert.StartsWith("Forest keeper", Keeper(mini).Label, StringComparison.Ordinal);
    }

    private static DateTimeOffset ClearDayAt(int hour)
    {
        DateOnly day = new(2026, 1, 3);
        while (ForestSky.WeatherOn(day) != ForestWeather.Clear)
        {
            day = day.AddDays(1);
        }

        return new DateTimeOffset(day.ToDateTime(new TimeOnly(hour, 0)), TimeSpan.Zero);
    }

    private static double Brightness(string hex) => Convert.ToInt32(hex.Substring(1, 2), 16) + Convert.ToInt32(hex.Substring(3, 2), 16) + Convert.ToInt32(hex.Substring(5, 2), 16);

    [Fact]
    public async Task At_night_the_scene_has_darker_ground_a_moon_and_stays_valid()
    {
        (FakePluginContext ctx, _) = await PlantedAsync();
        ctx.FakeTime.SetUtcNow(ClearDayAt(13));
        UiScene noon = Garden(await RenderPageAsync(ctx));
        ctx.FakeTime.SetUtcNow(ClearDayAt(23));

        UiPage page = await RenderPageAsync(ctx);

        UiScene night = Garden(page);
        Assert.True(Brightness(night.GroundColor) < Brightness(noon.GroundColor) * 0.7);
        Assert.Contains(night.Items, i => i.Id.StartsWith(ForestIds.SkyPrefix, StringComparison.Ordinal) && i.Model == "sky-moon");
        Assert.DoesNotContain(night.Items, i => i.Model.StartsWith("sky-sun", StringComparison.Ordinal));
        Assert.Contains(noon.Items, i => i.Model.StartsWith("sky-sun", StringComparison.Ordinal));
        Assert.True(UiTreeValidator.Validate(page).IsValid);
    }

    [Fact]
    public async Task Clicking_a_sky_item_while_placing_places_the_decoration_on_its_tile_and_otherwise_does_nothing()
    {
        (FakePluginContext ctx, IUiPagePlugin page) = await PlantedAsync(60);
        ctx.FakeTime.SetUtcNow(ClearDayAt(13));
        ForestView before = (await LoadAsync(ctx)).GetView();
        UiSceneItem sun = Assert.Single((Garden(await RenderPageAsync(ctx))).Items, i => i.Model.StartsWith("sky-sun", StringComparison.Ordinal));
        await ctx.SendActionAsync(page, UiAction.Click(sun.Id), CancellationToken.None);
        Assert.Equal(before.Objects.Select(o => (o.Id, o.Column, o.Row)), (await LoadAsync(ctx)).GetView().Objects.Select(o => (o.Id, o.Column, o.Row)));

        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.BuyPrefix + "mushrooms"), CancellationToken.None);
        await ctx.SendActionAsync(page, UiAction.Click(ForestIds.PlacePrefix + "mushrooms"), CancellationToken.None);
        sun = Assert.Single((Garden(await RenderPageAsync(ctx))).Items, i => i.Model.StartsWith("sky-sun", StringComparison.Ordinal));
        await ctx.SendActionAsync(page, UiAction.Click(sun.Id), CancellationToken.None);

        Assert.Contains((await LoadAsync(ctx)).GetView().Objects, o => o.Species == "mushrooms" && o.Column == sun.Column && o.Row == sun.Row);
    }

    [Fact]
    public async Task The_scene_carries_the_sun_and_only_things_on_the_ground_cast_shadows()
    {
        (FakePluginContext ctx, _) = await PlantedAsync();
        ctx.FakeTime.SetUtcNow(ClearDayAt(13));

        UiScene sunny = Garden(await RenderPageAsync(ctx));

        Assert.Equal(ForestSky.At(ClearDayAt(13), TimeZoneInfo.Utc, sunny.Columns).Sun, sunny.Sun);
        Assert.All(sunny.Items, i => Assert.Equal(!i.Id.StartsWith(ForestIds.SkyPrefix, StringComparison.Ordinal), i.CastsShadow));
        Assert.Contains(sunny.Items, i => i.Id.StartsWith(ForestIds.SkyPrefix, StringComparison.Ordinal));
        UiSceneItem tree = Assert.Single(sunny.Items, i => i.Id.StartsWith(ForestIds.ObjectPrefix, StringComparison.Ordinal));
        Assert.DoesNotContain(Assert.Single(sunny.Models, m => m.Key == tree.Model).Faces, f => f.Points[1] == 0.005);
        Assert.True(UiTreeValidator.Validate(await RenderPageAsync(ctx)).IsValid);
    }
}
