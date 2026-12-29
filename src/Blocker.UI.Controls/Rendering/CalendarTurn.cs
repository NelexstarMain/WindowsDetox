using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Blocker.UI.Sdk;

namespace Blocker.UI.Controls.Rendering;

/// <summary>Which calendar a tree shows, and the short slide with a fade when the next tree shows another period or view.</summary>
/// <param name="Rank">0 a single day, 1 several days, 2 a month.</param>
/// <param name="Period">Identifies the days or the month shown.</param>
/// <param name="Month">The month grid, when that is what is shown.</param>
internal sealed record CalendarTurn(int Rank, string Period, UiMonthGrid? Month)
{
    private const double Travel = 36;
    private const double Faintest = 0.25;

    private static readonly TimeSpan Duration = TimeSpan.FromMilliseconds(320);

    public static CalendarTurn? Of(UiNode? node) => node switch
    {
        UiTimeGrid time => new CalendarTurn(time.Days.Count > 1 ? 1 : 0, string.Join('|', time.Days.Select(d => d.Id)), null),
        UiMonthGrid month => new CalendarTurn(2, month.Title + "|" + month.Cells.FirstOrDefault()?.Id, month),
        UiPage page => First(page.Children),
        UiStack stack => First(stack.Children),
        UiGrid grid => First(grid.Children),
        UiCard card => First(card.Children),
        _ => null,
    };

    /// <summary>
    /// Where the new calendar comes from: 1 from the right (forward in time or to a wider view), -1 from the left, 0 when it is the
    /// same calendar.
    /// </summary>
    /// <param name="previous">The calendar that was shown.</param>
    /// <param name="action">The id of the control that asked for the change, if the user did.</param>
    public int Direction(CalendarTurn previous, string? action)
    {
        if (Rank != previous.Rank)
        {
            return Math.Sign(Rank - previous.Rank);
        }

        if (Period == previous.Period)
        {
            return 0;
        }

        bool back = action is not null && (action == previous.Month?.PreviousId || action.EndsWith("prev", StringComparison.Ordinal));
        return back ? -1 : 1;
    }

    public void Play(object? content, int direction)
    {
        if (!Motion.Enabled || direction == 0 || content is not ILogical root)
        {
            return;
        }

        Control? calendar = root.GetSelfAndLogicalDescendants().OfType<Control>()
            .FirstOrDefault(c => Month is null ? c is TimeGridElement : c is Panel && AutomationProperties.GetName(c) == (Month.Title ?? "Month"));
        if (calendar is null)
        {
            return;
        }

        var shift = new TranslateTransform(direction * Travel, 0);
        calendar.RenderTransform = shift;
        _ = Motion.Animate(calendar, Visual.OpacityProperty, Faintest, 1, Duration);
        _ = Motion.Animate(shift, TranslateTransform.XProperty, direction * Travel, 0, Duration, hold: true);
    }

    private static CalendarTurn? First(IReadOnlyList<UiNode> children) => children.Select(Of).FirstOrDefault(found => found is not null);
}
