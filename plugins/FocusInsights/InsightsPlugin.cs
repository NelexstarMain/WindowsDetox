// Focus Insights: records sessions, blocked attempts and emergency passes and shows them as charts.
//
// The base app has no statistics on purpose; this plugin is where they live. Data never leaves the device:
//   * events      SessionStarted/SessionEnded/EmergencyPassStarted (events.session), ProcessBlocked (events.process)
//   * storage     compact per-day aggregates, 90 days of history (see InsightsStore)
//   * UI          a page (ui.page), a small dashboard widget (ui.dashboard) and a settings section (ui.settings)
//   * 50 ms rule  every render combines at most 90 cached day records; storage is never read while rendering

using Blocker.Sdk;
using Blocker.Sdk.Events;
using Blocker.UI.Sdk;

namespace FocusInsights;

/// <summary>Entry point named in plugin.json.</summary>
public sealed class InsightsPlugin : IBlockerPlugin
{
    private InsightsStore? _store;

    /// <inheritdoc/>
    public async ValueTask InitializeAsync(IPluginContext context, CancellationToken cancellationToken)
    {
        var store = new InsightsStore(context.Storage, context.Time, context.Logger);
        await store.LoadAsync(cancellationToken);
        _store = store;

        context.Events.Subscribe<SessionStarted>((e, ct) => store.OnSessionStartedAsync(e, ct));
        context.Events.Subscribe<SessionEnded>((e, ct) => store.OnSessionEndedAsync(e, ct));
        context.Events.Subscribe<EmergencyPassStarted>((e, ct) => store.OnEmergencyPassAsync(e, ct));
        context.Events.Subscribe<ProcessBlocked>((e, ct) => store.OnProcessBlockedAsync(e, ct));

        context.Extensions.Add(new InsightsPage(store));
        context.Extensions.Add(new InsightsWidget(store));
        context.Extensions.Add(new TopAppsWidget(store));
        context.Extensions.Add(new InsightsSettings(store));
    }

    /// <inheritdoc/>
    public async ValueTask ShutdownAsync(CancellationToken cancellationToken)
    {
        if (_store is { } store)
        {
            await store.FlushAsync(cancellationToken);
        }
    }
}

/// <summary>The plugin's own logo: three ascending bar strokes (0..100 box, even-odd safe).</summary>
public static class InsightsLogo
{
    /// <summary>Path data using only M, A, L, H, V and Z.</summary>
    public const string PathData =
        "M81.07 15.28 L57.71 40.43 L44.63 28.99 A4 4 0 0 0 39.17 29.17 L13.17 55.17 A4 4 0 0 0 12 58 L12 84 A4 4 0 0 0 16 88 L84 88 A4 4 0 0 0 84 80 L20 80 L20 59.66 L42.18 37.47 L55.37 49.01 A4 4 0 0 0 60.93 48.72 L86.93 20.72 A4 4 0 0 0 81.07 15.28 Z";

    /// <summary>Creates the glyph.</summary>
    public static UiGlyph Glyph(double size) => new(PathData, size, UiTone.Accent);
}

/// <summary>Builds the visualizations from an <see cref="InsightsView"/>. Pure: no state, no I/O.</summary>
public static class InsightsLayout
{
    private static readonly string[] Weekdays = ["Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun"];
    private static readonly string[] HourLabels = ["0", string.Empty, "4", string.Empty, "8", string.Empty, "12", string.Empty, "16", string.Empty, "20", string.Empty];

    /// <summary>Charts, heatmap and table, in page order.</summary>
    public static List<UiNode> Body(InsightsView view, TimeZoneInfo zone) =>
    [
        Figures(view),
        FocusChart(view),
        Ui.Grid(2, TopApps(view), Outcomes(view)),
        Heatmap(view),
        RecentSessions(view, zone),
    ];

    private static UiGrid Figures(InsightsView v) => Ui.Grid(
        4,
        new UiStatTile("Focus today", InsightsFormat.Hours(v.FocusSecondsToday / 60)),
        new UiStatTile("Focus, 7 days", InsightsFormat.Hours(v.FocusSeconds7d / 60)),
        new UiStatTile("Streak", InsightsFormat.Count(v.Streak, "day")),
        new UiStatTile("Blocked, 7 days", InsightsFormat.Count(v.Blocked7d, "time")));

    private static UiCard Section(string title, UiNode body) => Ui.Card(title, body);

    private static UiNode FocusChart(InsightsView v)
    {
        UiDataPoint[] points =
        [
            .. v.DailySeconds14.Select((seconds, i) => Ui.Point(InsightsFormat.DayLabel(v.Today - 13 + i), Math.Round(seconds / 60.0))),
        ];
        var chart = new UiLineChart([new UiSeries("Focus minutes", points)], null, "min");
        return Section("Focus, 14 days", chart) with { Surface = UiSurface.Ink };
    }

    private static UiNode TopApps(InsightsView v)
    {
        UiNode body = v.TopApps.Count > 0
            ? new UiBarChart([.. v.TopApps.Select(a => Ui.Point(InsightsFormat.AppLabel(a.App), a.Count))], null, null)
            : Ui.Text("No data", UiTextStyle.Caption);
        return Section("Top blocked apps", body);
    }

    private static UiNode Outcomes(InsightsView v)
    {
        int total = v.OutcomeCompleted + v.OutcomeEndedEarly + v.OutcomeOther;
        List<UiNode> body = [];
        if (total > 0)
        {
            List<UiDataPoint> slices = [Ui.Point("Completed", v.OutcomeCompleted), Ui.Point("Ended early", v.OutcomeEndedEarly)];
            if (v.OutcomeOther > 0)
            {
                slices.Add(Ui.Point("Other", v.OutcomeOther));
            }

            body.Add(new UiDonutChart(slices, null, total.ToString(System.Globalization.CultureInfo.InvariantCulture), total == 1 ? "session" : "sessions"));
        }
        else
        {
            body.Add(Ui.Text("No data", UiTextStyle.Caption));
        }

        body.Add(Ui.Text($"Emergency passes used: {v.Passes30d}", UiTextStyle.Caption));
        return Section("Outcomes", Ui.Column([.. body]));
    }

    private static UiNode Heatmap(InsightsView v)
    {
        UiNode body = v.Blocked30d > 0
            ? new UiHeatmap(Weekdays, HourLabels, v.Heatmap, null, "blocked")
            : Ui.Text("No data", UiTextStyle.Caption);
        return Section("When distractions happen", body);
    }

    private static UiNode RecentSessions(InsightsView v, TimeZoneInfo zone)
    {
        UiNode body = v.Recent.Count > 0
            ? new UiTable(
                [
                    new UiTableColumn("Started"),
                    new UiTableColumn("Outcome"),
                    new UiTableColumn("Planned", UiAlignment.End, Monospace: true),
                    new UiTableColumn("Actual", UiAlignment.End, Monospace: true),
                ],
                [
                    .. v.Recent.Select(s => new UiTableRow(
                    [
                        InsightsFormat.StartLabel(s.Start, zone),
                        InsightsFormat.OutcomeLabel(s.Reason),
                        InsightsFormat.Duration(s.Planned),
                        InsightsFormat.Duration(s.Actual),
                    ])),
                ])
            : Ui.Text("No data", UiTextStyle.Caption);
        return Section("Recent sessions", body);
    }
}

/// <summary>Remembers the surface of a contribution and re-renders it whenever the recorded data changes.</summary>
public abstract class InsightsContribution : IUiContribution
{
    private IUiSurface? _surface;

    /// <summary>Subscribes to store changes.</summary>
    protected InsightsContribution(InsightsStore store)
    {
        Store = store;
        store.Changed += () => Volatile.Read(ref _surface)?.RequestRender();
    }

    /// <summary>The shared, cached state.</summary>
    protected InsightsStore Store { get; }

    /// <inheritdoc/>
    public virtual ValueTask OnActionAsync(UiAction action, UiRenderContext context, CancellationToken cancellationToken)
    {
        Remember(context);
        return ValueTask.CompletedTask;
    }

    /// <summary>Call at the start of every render and action so a later render can be requested.</summary>
    protected void Remember(UiRenderContext context) => Volatile.Write(ref _surface, context.Surface);
}

/// <summary>The Insights page. Requires "ui.page".</summary>
public sealed class InsightsPage(InsightsStore store) : InsightsContribution(store), IUiPagePlugin
{
    /// <summary>Id of the "Show example" button of the empty state.</summary>
    public const string ExampleButtonId = "insights-example";

    /// <summary>Id of the "Hide example" button of the preview.</summary>
    public const string HideExampleButtonId = "insights-example-hide";

    /// <summary>Caption shown above the example data.</summary>
    public const string ExampleCaption = "Example data";

    private int _showExample;
    private ExampleCache? _example;

    /// <inheritdoc/>
    public UiNavigationItem Navigation { get; } = new("Insights", UiIcon.Chart);

    /// <inheritdoc/>
    public ValueTask<UiPage> RenderAsync(UiRenderContext context, CancellationToken cancellationToken)
    {
        Remember(context);
        bool example = Volatile.Read(ref _showExample) == 1;
        List<UiNode> children = [];
        if (example)
        {
            children.Add(Ui.Row(Ui.Text(ExampleCaption, UiTextStyle.Caption), Ui.Button(HideExampleButtonId, "Hide example", UiButtonVariant.Secondary)));
            InsightsView sample = ExampleView();
            children.AddRange(InsightsLayout.Body(sample, Store.LocalTimeZone));
        }
        else
        {
            InsightsView view = Store.GetView();
            if (view.HasData)
            {
                children.AddRange(InsightsLayout.Body(view, Store.LocalTimeZone));
            }
            else
            {
                children.Add(EmptyState());
            }
        }

        return ValueTask.FromResult(new UiPage("Insights", null, children));
    }

    /// <inheritdoc/>
    public override async ValueTask OnActionAsync(UiAction action, UiRenderContext context, CancellationToken cancellationToken)
    {
        await base.OnActionAsync(action, context, cancellationToken);
        if (action.Kind != UiActionKind.Click)
        {
            return;
        }

        switch (action.ElementId)
        {
            case ExampleButtonId:
                Volatile.Write(ref _showExample, 1);
                context.Surface.RequestRender();
                break;
            case HideExampleButtonId:
                Volatile.Write(ref _showExample, 0);
                context.Surface.RequestRender();
                break;
        }
    }

    private static UiNode EmptyState() => Ui.Column(
        Ui.Text("No data yet. Stats appear after your first session."),
        Ui.Button(ExampleButtonId, "Show example", UiButtonVariant.Secondary));

    // The example depends only on the current day and time zone, so it is built once per day.
    private InsightsView ExampleView()
    {
        int today = Store.CurrentDay;
        TimeZoneInfo zone = Store.LocalTimeZone;
        if (Volatile.Read(ref _example) is { } cached && cached.Day == today && cached.Zone == zone)
        {
            return cached.View;
        }

        var created = new ExampleCache(today, zone, InsightsSampleData.Create(today, zone));
        Volatile.Write(ref _example, created);
        return created.View;
    }

    private sealed record ExampleCache(int Day, TimeZoneInfo Zone, InsightsView View);
}

/// <summary>Dashboard widget "Focus today": today's hours, the streak and the last 7 days as a line, on ink. Requires "ui.dashboard".</summary>
public sealed class InsightsWidget(InsightsStore store) : InsightsContribution(store), IDashboardWidgetPlugin
{
    /// <summary>Days drawn by the widget chart.</summary>
    public const int ChartDays = 7;

    /// <inheritdoc/>
    public UiWidgetSize Size => UiWidgetSize.Medium;

    /// <inheritdoc/>
    public ValueTask<UiCard> RenderAsync(UiRenderContext context, CancellationToken cancellationToken)
    {
        Remember(context);
        InsightsView view = Store.GetView();
        int[] seconds = [.. view.DailySeconds14.TakeLast(ChartDays)];
        UiDataPoint[] points =
        [
            .. Enumerable.Range(0, ChartDays).Select(i => Ui.Point(
                InsightsFormat.WeekdayLabel(view.Today - ChartDays + 1 + i),
                i < seconds.Length ? Math.Round(seconds[i] / 60.0) : 0)),
        ];
        return ValueTask.FromResult(Ui.Card(
            new UiStatTile("Focus today", InsightsFormat.Hours(view.FocusSecondsToday / 60), InsightsFormat.Streak(view)),
            new UiLineChart([new UiSeries("Focus minutes", points)], null, "min")) with { Surface = UiSurface.Ink });
    }
}

/// <summary>Dashboard widget "Top blocked apps": the most blocked apps of the last 30 days as bars, on mist. Requires "ui.dashboard".</summary>
public sealed class TopAppsWidget(InsightsStore store) : InsightsContribution(store), IDashboardWidgetPlugin
{
    /// <summary>Apps drawn by the widget.</summary>
    public const int VisibleApps = 5;

    private const string Title = "Top blocked apps";

    /// <inheritdoc/>
    public UiWidgetSize Size => UiWidgetSize.Medium;

    /// <inheritdoc/>
    public ValueTask<UiCard> RenderAsync(UiRenderContext context, CancellationToken cancellationToken)
    {
        Remember(context);
        UiDataPoint[] apps = [.. Store.GetView().TopApps.Take(VisibleApps).Select(a => Ui.Point(InsightsFormat.AppLabel(a.App), a.Count))];
        UiCard card = apps.Length > 0
            ? Ui.Card(new UiBarChart(apps, Title))
            : Ui.Card(Title, Ui.Text("Nothing blocked yet", UiTextStyle.Caption));
        return ValueTask.FromResult(card with { Surface = UiSurface.Mist });
    }
}

/// <summary>Settings: privacy toggle and clearing the recorded data. Requires "ui.settings".</summary>
public sealed class InsightsSettings(InsightsStore store) : InsightsContribution(store), ISettingsSectionPlugin
{
    /// <summary>Id of the privacy toggle.</summary>
    public const string RecordNamesToggleId = "insights-record-names";

    /// <summary>Id of the clear button.</summary>
    public const string ClearButtonId = "insights-clear";

    /// <summary>How long the clear button waits for its confirming second click.</summary>
    public static readonly TimeSpan ConfirmWindow = TimeSpan.FromSeconds(10);

    private long _armedAt;
    private int _armed;

    /// <inheritdoc/>
    public string Title => "Focus Insights";

    /// <inheritdoc/>
    public ValueTask<UiNode> RenderAsync(UiRenderContext context, CancellationToken cancellationToken)
    {
        Remember(context);
        InsightsView view = Store.GetView();
        UiButton clear = IsArmed()
            ? Ui.Button(ClearButtonId, "Clear recorded data? Click again", UiButtonVariant.Warning)
            : Ui.Button(ClearButtonId, "Clear recorded data", UiButtonVariant.Secondary);
        return ValueTask.FromResult<UiNode>(Ui.Column(
            Ui.Toggle(
                RecordNamesToggleId,
                "Record blocked app names",
                Store.RecordNames),
            clear));
    }

    /// <inheritdoc/>
    public override async ValueTask OnActionAsync(UiAction action, UiRenderContext context, CancellationToken cancellationToken)
    {
        await base.OnActionAsync(action, context, cancellationToken);
        if (action.Kind == UiActionKind.Toggle && action.ElementId == RecordNamesToggleId && bool.TryParse(action.Value, out bool on))
        {
            await Store.SetRecordNamesAsync(on, cancellationToken);
        }
        else if (action.Kind == UiActionKind.Click && action.ElementId == ClearButtonId)
        {
            if (IsArmed())
            {
                Volatile.Write(ref _armed, 0);
                await Store.ClearAsync(cancellationToken);   // raises Changed, which requests a render
            }
            else
            {
                Volatile.Write(ref _armedAt, Store.Time.GetTimestamp());
                Volatile.Write(ref _armed, 1);
                context.Surface.RequestRender();
            }
        }
    }

    private bool IsArmed() =>
        Volatile.Read(ref _armed) == 1 && Store.Time.GetElapsedTime(Volatile.Read(ref _armedAt)) < ConfirmWindow;
}
