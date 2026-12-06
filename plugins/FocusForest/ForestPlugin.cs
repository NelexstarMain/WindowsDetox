// Focus Forest: every finished detox session grows a small isometric forest.
//
// The plugin keeps its own session tracking (plugins are isolated and share no stores):
//   * events      SessionStarted/SessionEnded (events.session) drive coins and plantings
//   * storage     one compact document under the key "forest" (see ForestStore), the running session included
//   * UI          a page (ui.page), a small dashboard widget (ui.dashboard) and a settings section (ui.settings)
//   * life        the forest keeper and the animals (ForestLife) move on with the clock; a tick listener (tick) redraws the page
//   * 50 ms rule  renders read the in-memory snapshot only; storage is never read while rendering

using System.Globalization;
using Blocker.Sdk;
using Blocker.Sdk.Events;
using Blocker.Sdk.Extensions;
using Blocker.UI.Sdk;

namespace FocusForest;

/// <summary>Entry point named in plugin.json.</summary>
public sealed class ForestPlugin : IBlockerPlugin
{
    /// <inheritdoc/>
    public async ValueTask InitializeAsync(IPluginContext context, CancellationToken cancellationToken)
    {
        var store = new ForestStore(context.Storage, context.Time, context.Logger);
        await store.LoadAsync(cancellationToken);

        context.Events.Subscribe<SessionStarted>((e, ct) => store.OnSessionStartedAsync(e, ct));
        context.Events.Subscribe<SessionEnded>((e, ct) => store.OnSessionEndedAsync(e, ct));

        var life = new ForestLife();
        var page = new ForestPage(store, life);
        context.Extensions.Add(page);
        context.Extensions.Add(new ForestWidget(store, life));
        context.Extensions.Add(new ForestLifeTicker(page));
        context.Extensions.Add(new ForestSettings(store));
    }

    /// <inheritdoc/>
    public ValueTask ShutdownAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;
}

/// <summary>The plugin's own logo: two chevron strokes and a trunk (0..100 box, even-odd safe, strokes disjoint).</summary>
public static class ForestLogo
{
    /// <summary>Path data using only M, A, L, H, V and Z.</summary>
    public const string PathData =
        "M54 88 L54 58 A4 4 0 0 0 50 54 L34 54 A9 9 0 0 1 32.64 36.1 A4 4 0 0 0 36.03 31.89 A14 14 0 1 1 63.97 31.89 A4 4 0 0 0 67.36 36.1 A9 9 0 0 1 66 54 L62 54 A4 4 0 0 0 62 62 L66 62 A17 17 0 0 0 71.91 29.06 A22 22 0 0 0 28.09 29.06 A17 17 0 0 0 34 62 L46 62 L46 88 A4 4 0 0 0 54 88 Z";
}

/// <summary>Remembers the surface of a contribution and re-renders it whenever the forest changes.</summary>
public abstract class ForestContribution : IUiContribution
{
    private IUiSurface? _surface;

    private readonly ForestLife? _life;

    /// <summary>Subscribes to store changes; <paramref name="life"/> is the shared forest life, if this contribution shows it.</summary>
    protected ForestContribution(ForestStore store, ForestLife? life = null)
    {
        Store = store;
        _life = life;
        store.Changed += RequestRender;
    }

    /// <summary>The shared, cached state.</summary>
    protected ForestStore Store { get; }

    /// <summary>The creatures as of now, living in the forest of <paramref name="view"/> or, while it is empty, in the first-run preview.</summary>
    protected IReadOnlyList<ForestCreature> Creatures(ForestView view) =>
        _life?.Update(view.Objects.Count == 0 ? ForestSampleData.Preview(view) : view, Store.Time.GetUtcNow(), Store.Time.LocalTimeZone) ?? [];

    /// <summary>The sky over the forest of <paramref name="view"/> as of now.</summary>
    protected ForestSkyState Sky(ForestView view) => ForestSky.At(Store.Time.GetUtcNow(), Store.Time.LocalTimeZone, view.Objects.Count == 0 ? ForestSampleData.Preview(view).Size : view.Size);

    /// <summary>The creature drawn as scene item <paramref name="itemId"/> at the last update, if any.</summary>
    protected ForestCreature? CreatureOf(string itemId) =>
        _life?.Current.FirstOrDefault(c => ForestIds.CreaturePrefix + c.Id == itemId);

    /// <summary>Asks the host to draw this contribution again, once it has been drawn.</summary>
    public void RequestRender() => Volatile.Read(ref _surface)?.RequestRender();

    /// <inheritdoc/>
    public virtual ValueTask OnActionAsync(UiAction action, UiRenderContext context, CancellationToken cancellationToken)
    {
        Remember(context);
        return ValueTask.CompletedTask;
    }

    /// <summary>Call at the start of every render and action so a later render can be requested.</summary>
    protected void Remember(UiRenderContext context) => Volatile.Write(ref _surface, context.Surface);
}

/// <summary>The Forest page: scene, selection panel, planting choice, inventory and shop. Requires "ui.page".</summary>
public sealed class ForestPage(ForestStore store, ForestLife life) : ForestContribution(store, life), IUiPagePlugin
{
    /// <summary>How long "Release all pins and arrange" waits for its confirming second click.</summary>
    public static readonly TimeSpan ConfirmWindow = TimeSpan.FromSeconds(10);

    private int _shopCategory;
    private string? _shopItem;
    private int _movingObject;   // id of the object waiting for a tile, 0 = none (ids start at 1)
    private long _releaseArmedAt;
    private int _releaseArmed;

    /// <inheritdoc/>
    public UiNavigationItem Navigation { get; } = new("Forest", UiIcon.Leaf);

    /// <inheritdoc/>
    public ValueTask<UiPage> RenderAsync(UiRenderContext context, CancellationToken cancellationToken)
    {
        Remember(context);
        ForestView view = Store.GetView();
        var state = new ForestUiState(view.SelectedObject is { } id && id == Volatile.Read(ref _movingObject), ReleaseArmed());
        List<UiNode> body = ForestLayout.Body(view, Store.Time.LocalTimeZone, interactive: true, (ShopCategory)Volatile.Read(ref _shopCategory), state, Volatile.Read(ref _shopItem), Creatures(view), Sky(view));
        return ValueTask.FromResult(new UiPage("Forest", ForestLayout.Summary(view), body));
    }

    /// <inheritdoc/>
    public override async ValueTask OnActionAsync(UiAction action, UiRenderContext context, CancellationToken cancellationToken)
    {
        await base.OnActionAsync(action, context, cancellationToken);
        if (action.Kind == UiActionKind.Pick && action.ElementId == ForestIds.Scene
            && action.FormValues.TryGetValue("column", out string? column) && int.TryParse(column, NumberStyles.None, CultureInfo.InvariantCulture, out int c)
            && action.FormValues.TryGetValue("row", out string? row) && int.TryParse(row, NumberStyles.None, CultureInfo.InvariantCulture, out int r))
        {
            await PickTileAsync(c, r, cancellationToken);
            return;
        }

        if (action.Kind != UiActionKind.Click)
        {
            return;
        }

        string id = action.ElementId;
        if (id.StartsWith(ForestIds.ShopTabPrefix, StringComparison.Ordinal))
        {
            foreach (ShopCategory category in Enum.GetValues<ShopCategory>())
            {
                if (id == ForestIds.ShopTab(category))
                {
                    Volatile.Write(ref _shopCategory, (int)category);
                    Volatile.Write(ref _shopItem, null);
                    context.Surface.RequestRender();
                }
            }

            return;
        }

        if (id.StartsWith(ForestIds.ItemPrefix, StringComparison.Ordinal))
        {
            Volatile.Write(ref _shopItem, id[ForestIds.ItemPrefix.Length..]);
            context.Surface.RequestRender();
            return;
        }

        if (id.StartsWith(ForestIds.CreaturePrefix, StringComparison.Ordinal))
        {
            if (CreatureOf(id) is { } creature)
            {
                await PickTileAsync(creature.Column, creature.Row, cancellationToken);
            }

            return;
        }

        if (id.StartsWith(ForestIds.SkyPrefix, StringComparison.Ordinal))
        {
            string[] skyParts = id.Split('-');
            if (skyParts.Length >= 2
                && int.TryParse(skyParts[^2], NumberStyles.None, CultureInfo.InvariantCulture, out int skyColumn)
                && int.TryParse(skyParts[^1], NumberStyles.None, CultureInfo.InvariantCulture, out int skyRow))
            {
                await PickTileAsync(skyColumn, skyRow, cancellationToken);
            }

            return;
        }

        if (id.StartsWith(ForestIds.PathPrefix, StringComparison.Ordinal))
        {
            string[] parts = id[ForestIds.PathPrefix.Length..].Split('-');
            if (parts.Length == 2
                && int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out int pathColumn)
                && int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out int pathRow))
            {
                await PickTileAsync(pathColumn, pathRow, cancellationToken);
            }

            return;
        }

        switch (id)
        {
            case ForestIds.Cancel:
                if (Interlocked.Exchange(ref _movingObject, 0) != 0 && Store.GetView().PlacingDecoration is null)
                {
                    context.Surface.RequestRender();   // back to the selected state
                }
                else
                {
                    Store.CancelSelection();
                }

                return;
            case ForestIds.Close:
                Volatile.Write(ref _movingObject, 0);
                Store.CancelSelection();
                return;
            case ForestIds.Move:
                if (Store.GetView().SelectedObject is { } toMove)
                {
                    Volatile.Write(ref _movingObject, toMove);
                    context.Surface.RequestRender();
                }

                return;
            case ForestIds.Pin:
                if (Store.GetView() is { SelectedObject: { } selectedId } view && view.Objects.FirstOrDefault(o => o.Id == selectedId) is { } target)
                {
                    await Store.SetPinnedAsync(selectedId.ToString(CultureInfo.InvariantCulture), !target.Pinned, cancellationToken);
                }

                return;
            case ForestIds.Remove:
                if (Store.GetView().SelectedObject is { } selected)
                {
                    // A decoration goes back to the inventory; anything else is a withered plant cleared for a fee.
                    if (!await Store.RemoveDecorationAsync(selected, cancellationToken))
                    {
                        await Store.RemoveWitheredAsync(selected, cancellationToken);
                    }
                }

                return;
            case ForestIds.Arrange:
                Volatile.Write(ref _releaseArmed, 0);
                await Store.ArrangeAsync(unpinAll: false, cancellationToken);
                context.Surface.RequestRender();
                return;
            case ForestIds.Release:
                if (ReleaseArmed())
                {
                    Volatile.Write(ref _releaseArmed, 0);
                    await Store.ArrangeAsync(unpinAll: true, cancellationToken);
                }
                else
                {
                    Volatile.Write(ref _releaseArmedAt, Store.Time.GetTimestamp());
                    Volatile.Write(ref _releaseArmed, 1);
                }

                context.Surface.RequestRender();
                return;
        }

        if (id.StartsWith(ForestIds.ObjectPrefix, StringComparison.Ordinal))
        {
            if (int.TryParse(id.AsSpan(ForestIds.ObjectPrefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out int objectId))
            {
                Volatile.Write(ref _movingObject, 0);
                Store.ToggleSelect(objectId);
            }
        }
        else if (id.StartsWith(ForestIds.UnlockPrefix, StringComparison.Ordinal))
        {
            await Store.UnlockAsync(id[ForestIds.UnlockPrefix.Length..], cancellationToken);
        }
        else if (id.StartsWith(ForestIds.SelectPrefix, StringComparison.Ordinal))
        {
            await Store.SelectSpeciesAsync(id[ForestIds.SelectPrefix.Length..], cancellationToken);
        }
        else if (id.StartsWith(ForestIds.ChipPrefix, StringComparison.Ordinal))
        {
            await Store.SelectSpeciesAsync(id[ForestIds.ChipPrefix.Length..], cancellationToken);
        }
        else if (id.StartsWith(ForestIds.BuyPrefix, StringComparison.Ordinal))
        {
            await Store.BuyDecorationAsync(id[ForestIds.BuyPrefix.Length..], cancellationToken);
        }
        else if (id.StartsWith(ForestIds.PlacePrefix, StringComparison.Ordinal))
        {
            Volatile.Write(ref _movingObject, 0);
            Store.TogglePlacing(id[ForestIds.PlacePrefix.Length..]);
        }
    }

    // A tile click only does something while an object is being moved or a decoration is being placed; the store ignores the rest.
    private async ValueTask PickTileAsync(int column, int row, CancellationToken cancellationToken)
    {
        ForestView view = Store.GetView();
        bool moving = view.SelectedObject is { } id && id == Volatile.Read(ref _movingObject);
        if (view.PlacingDecoration is null && !moving)
        {
            return;
        }

        if (await Store.PickAsync(column, row, cancellationToken))
        {
            Volatile.Write(ref _movingObject, 0);
        }
    }

    private bool ReleaseArmed() =>
        Volatile.Read(ref _releaseArmed) == 1 && Store.Time.GetElapsedTime(Volatile.Read(ref _releaseArmedAt)) < ConfirmWindow;
}

/// <summary>Dashboard widget: coins, plants and a mini forest. The host draws the surface, icon, name and tap-to-open. Requires "ui.dashboard".</summary>
public sealed class ForestWidget(ForestStore store, ForestLife life) : ForestContribution(store, life), IDashboardWidgetPlugin
{
    /// <inheritdoc/>
    public UiWidgetSize Size => UiWidgetSize.Small;

    /// <inheritdoc/>
    public ValueTask<UiCard> RenderAsync(UiRenderContext context, CancellationToken cancellationToken)
    {
        Remember(context);
        ForestView view = Store.GetView();
        int plants = view.Objects.Count(o => ForestCatalog.Find(o.Species)?.Kind != ForestKind.Decoration);
        List<UiNode> body = [Ui.Stat("Forest", ForestFormat.Count(plants, "plant"), ForestFormat.Count(view.Coins, "coin"), UiTone.Neutral)];
        body.Add(plants == 0
            ? Ui.Text("Finish a session to plant your first tree.", UiTextStyle.Caption)
            : ForestLayout.MiniScene(view, Creatures(view), Sky(view)));
        return ValueTask.FromResult(Ui.Card([.. body]));
    }
}

/// <summary>Redraws the page every <see cref="ForestLife.RenderInterval"/> so the keeper and the animals keep moving. Requires "tick".</summary>
public sealed class ForestLifeTicker(ForestContribution page) : ITickListener
{
    /// <inheritdoc/>
    public TimeSpan Interval => ForestLife.RenderInterval;

    /// <inheritdoc/>
    public ValueTask OnTickAsync(TickContext context, CancellationToken cancellationToken)
    {
        page.RequestRender();
        return ValueTask.CompletedTask;
    }
}

/// <summary>Settings: resetting the forest. Requires "ui.settings".</summary>
public sealed class ForestSettings(ForestStore store) : ForestContribution(store), ISettingsSectionPlugin
{
    /// <summary>Id of the reset button.</summary>
    public const string ResetButtonId = "forest-reset";

    /// <summary>How long the reset button waits for its confirming second click.</summary>
    public static readonly TimeSpan ConfirmWindow = TimeSpan.FromSeconds(10);

    private long _armedAt;
    private int _armed;

    /// <inheritdoc/>
    public string Title => "Focus Forest";

    /// <inheritdoc/>
    public ValueTask<UiNode> RenderAsync(UiRenderContext context, CancellationToken cancellationToken)
    {
        Remember(context);
        ForestView view = Store.GetView();
        UiButton reset = IsArmed()
            ? Ui.Button(ResetButtonId, "Reset forest? Click again", UiButtonVariant.Warning)
            : Ui.Button(ResetButtonId, "Reset forest", UiButtonVariant.Secondary);
        return ValueTask.FromResult<UiNode>(reset);
    }

    /// <inheritdoc/>
    public override async ValueTask OnActionAsync(UiAction action, UiRenderContext context, CancellationToken cancellationToken)
    {
        await base.OnActionAsync(action, context, cancellationToken);
        if (action.Kind != UiActionKind.Click || action.ElementId != ResetButtonId)
        {
            return;
        }

        if (IsArmed())
        {
            Volatile.Write(ref _armed, 0);
            await Store.ResetAsync(cancellationToken);   // raises Changed, which requests a render
        }
        else
        {
            Volatile.Write(ref _armedAt, Store.Time.GetTimestamp());
            Volatile.Write(ref _armed, 1);
            context.Surface.RequestRender();
        }
    }

    private bool IsArmed() =>
        Volatile.Read(ref _armed) == 1 && Store.Time.GetElapsedTime(Volatile.Read(ref _armedAt)) < ConfirmWindow;
}

/// <summary>Small text helpers.</summary>
public static class ForestFormat
{
    /// <summary>"1 coin", "3 coins".</summary>
    public static string Count(int n, string noun) =>
        string.Create(CultureInfo.InvariantCulture, $"{n} {noun}{(n == 1 ? string.Empty : "s")}");

    /// <summary>"Nov 5".</summary>
    public static string DayLabel(int dayNumber) => DateOnly.FromDayNumber(dayNumber).ToString("MMM d", CultureInfo.InvariantCulture);
}
