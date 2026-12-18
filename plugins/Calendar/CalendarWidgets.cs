// Dashboard widgets. The host draws the surface, the header (icon and name) and tap-to-open; the trees contain only content.
// The widget API does not tell a widget how many cells it has and starts every widget one column wide, with as many rows (at most 3,
// each about 140 px tall minus the host header) as the content estimate needs, so the content is ordered by importance and the host clips the rest:
//   * CalendarWidget  "Calendar": a progress bar, a compact month with its own previous/next buttons and the selected
//                     day's tasks with tick boxes; designed for one column and three rows. It draws no data as text.

using Blocker.UI.Sdk;

namespace CalendarPlanner;

/// <summary>The rich dashboard widget. Requires "ui.dashboard".</summary>
public sealed class CalendarWidget(CalendarStore store, CalendarUiState state, CalendarController controller) : CalendarContribution(store, state, controller), IDashboardWidgetPlugin
{
    /// <summary>Rows shown for the selected day.</summary>
    public const int MaxDayRows = 3;

    /// <summary>Entries listed under "Coming up".</summary>
    public const int MaxUpcoming = 2;

    /// <inheritdoc/>
    public UiWidgetSize Size => UiWidgetSize.Medium;

    /// <inheritdoc/>
    public ValueTask<UiCard> RenderAsync(UiRenderContext context, CancellationToken cancellationToken)
    {
        Remember(context);
        return ValueTask.FromResult(Build(CalendarView.Of(Store), State));
    }

    /// <inheritdoc/>
    public override ValueTask OnActionAsync(UiAction action, UiRenderContext context, CancellationToken cancellationToken)
    {
        Remember(context);
        return Controller.HandleWidgetAsync(action, cancellationToken);
    }

    /// <summary>Builds the widget from a snapshot.</summary>
    public static UiCard Build(CalendarView view, CalendarUiState state)
    {
        int today = view.Today;
        int month = state.WidgetMonth ?? today;
        int selected = state.WidgetSelected ?? today;
        List<UiNode> body =
        [
            NextProgress(view),
            CalendarPage.MonthGrid(view, month, selected, CalendarIds.WidgetDayPrefix, compact: true, trim: true, CalTime.MonthTitle(month), CalendarIds.WidgetPrev, CalendarIds.WidgetNext),
        ];
        body.AddRange(view.Between(selected, selected).Where(o => o.Entry.Kind == EntryKind.Task).Take(MaxDayRows).Select(o => Row(o)));
        return Ui.Card([.. body]);
    }

    /// <summary>The progress visual of the widget: how far the running session has come, otherwise how much of today's plan is done.</summary>
    private static UiProgress NextProgress(CalendarView view)
    {
        NextSession? next = view.NextSession();
        if (next is { InProgress: true })
        {
            double length = (next.EndUtc - next.StartUtc).TotalSeconds;
            return new UiProgress(Math.Clamp((view.Now - next.StartUtc).TotalSeconds, 0, length), length, null, UiTone.Accent);
        }

        DayProgress today = view.ProgressOf(view.Today);
        return today.Total == 0 ? new UiProgress(0, 1, null, UiTone.Accent) : new UiProgress(today.Done, today.Total, null, UiTone.Accent);
    }
    private static UiToggle Row(Occurrence occurrence) =>
        Ui.Toggle(CalendarIds.Make(CalendarIds.WidgetDonePrefix, occurrence.Entry.Id, occurrence.OriginalDay), occurrence.Title, occurrence.Done);
}
