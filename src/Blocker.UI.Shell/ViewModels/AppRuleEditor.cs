using Blocker.Contracts;

namespace Blocker.UI.ViewModels;

/// <summary>
/// The editable state of one app rule or one website rule: the blocked week, the pool, the order in which the kinds of rule decide.
/// It knows what was loaded, whether the user changed it, and which rule to submit.
/// </summary>
internal sealed class AppRuleEditor
{
    /// <summary>Pool length offered when an app has none yet, in minutes per day.</summary>
    public const int DefaultDailyMinutes = 60;

    /// <summary>Pool length offered for "Per week" when an app has none yet, in minutes.</summary>
    public const int DefaultWeeklyMinutes = 300;

    private const int MaxDailyMinutes = WeeklyBlockSchedule.MinutesPerDay;
    private const int MaxWeeklyMinutes = MaxDailyMinutes * WeeklyBlockSchedule.DaysPerWeek;

    private static readonly AppBudgetDto NoBudget = new(AppBudgetMode.None, 0, null, 0);

    private readonly List<AppRuleKind> _precedence = [.. AppRulePrecedence.Default];
    private Source _source = Source.Nothing;
    private AppRuleDto? _savedApp;
    private SiteRuleDto? _savedSite;

    private enum Source
    {
        Nothing,
        App,
        Site,
    }

    /// <summary>Gets the blocked ranges being edited.</summary>
    public WeeklyBlockSchedule Schedule { get; private set; } = new([]);

    /// <summary>Gets or sets the chosen pool mode, a value of <see cref="AppBudgetMode"/>.</summary>
    public int BudgetModeIndex { get; set; }

    /// <summary>Gets or sets the hours of the "Every day" pool.</summary>
    public double DailyHours { get; set; } = 1;

    /// <summary>Gets or sets the minutes of the "Every day" pool.</summary>
    public double DailyMinutes { get; set; }

    /// <summary>Gets or sets the hours of the "Per week" pool.</summary>
    public double WeeklyHours { get; set; } = 5;

    /// <summary>Gets or sets the minutes of the "Per week" pool.</summary>
    public double WeeklyMinutes { get; set; }

    /// <summary>Gets the minutes of each weekday of the "Each day" pool, Monday first.</summary>
    public double[] WeekdayMinutes { get; } = [.. Enumerable.Repeat((double)DefaultDailyMinutes, WeeklyBlockSchedule.DaysPerWeek)];

    /// <summary>Gets the order of the kinds of rule, the one that decides first at the front.</summary>
    public IReadOnlyList<AppRuleKind> Precedence => _precedence;

    /// <summary>Gets whether the values differ from what was loaded in a way that changes what would be stored.</summary>
    public bool IsDirty => _source switch
    {
        Source.App => IsAppDirty(),
        Source.Site => !new WeeklyBlockSchedule(_savedSite?.BlockedRanges ?? []).Ranges.SequenceEqual(Schedule.Ranges),
        _ => false,
    };

    /// <summary>Loads the rule of an app, or the defaults for an app without one.</summary>
    /// <param name="rule">The saved rule, if any.</param>
    public void LoadApp(AppRuleDto? rule)
    {
        _source = Source.App;
        _savedApp = rule;
        Schedule = new WeeklyBlockSchedule(rule?.BlockedRanges ?? []);
        _precedence.Clear();
        _precedence.AddRange(rule is null ? AppRulePrecedence.Default : AppRulePrecedence.Of(rule));
        AppBudgetDto budget = rule?.Budget ?? NoBudget;
        BudgetModeIndex = (int)budget.Mode;
        SplitMinutes(budget.DailyMinutes > 0 ? budget.DailyMinutes : DefaultDailyMinutes, out double dailyHours, out double dailyMinutes);
        DailyHours = dailyHours;
        DailyMinutes = dailyMinutes;
        SplitMinutes(budget.WeeklyMinutes > 0 ? budget.WeeklyMinutes : DefaultWeeklyMinutes, out double weeklyHours, out double weeklyMinutes);
        WeeklyHours = weeklyHours;
        WeeklyMinutes = weeklyMinutes;
        for (int day = 0; day < WeekdayMinutes.Length; day++)
        {
            WeekdayMinutes[day] = budget.PerWeekdayMinutes is { Count: WeeklyBlockSchedule.DaysPerWeek } perDay ? perDay[day] : DefaultDailyMinutes;
        }
    }

    /// <summary>Loads the rule of a website; the pool and the order are left as they are.</summary>
    /// <param name="rule">The saved rule, or <see langword="null"/> for a website that was only added.</param>
    /// <param name="rangesWithoutRule">The blocked ranges a website without a saved rule starts with.</param>
    public void LoadSite(SiteRuleDto? rule, IReadOnlyList<WeeklyRangeDto> rangesWithoutRule)
    {
        ArgumentNullException.ThrowIfNull(rangesWithoutRule);
        _source = Source.Site;
        _savedSite = rule;
        Schedule = new WeeklyBlockSchedule(rule?.BlockedRanges ?? rangesWithoutRule);
    }

    /// <summary>Empties the schedule and forgets what was loaded: nothing is open.</summary>
    public void Clear()
    {
        _source = Source.Nothing;
        _savedApp = null;
        _savedSite = null;
        Schedule = new WeeklyBlockSchedule([]);
    }

    /// <summary>Moves a step of the order into the slot of another one.</summary>
    /// <param name="from">Index of the step being moved.</param>
    /// <param name="to">Index of the slot it takes.</param>
    /// <returns><see langword="true"/> when the order changed.</returns>
    public bool MovePrecedence(int from, int to)
    {
        if (from < 0 || to < 0 || from >= _precedence.Count || to >= _precedence.Count || from == to)
        {
            return false;
        }

        AppRuleKind kind = _precedence[from];
        _precedence.RemoveAt(from);
        _precedence.Insert(to, kind);
        return true;
    }

    /// <summary>Builds the app rule the editor describes.</summary>
    /// <param name="app">The app the rule is for.</param>
    /// <returns>The rule to submit; its order is <see langword="null"/> when it is the default one.</returns>
    public AppRuleDto BuildApp(AllowlistEntryDto app)
    {
        ArgumentNullException.ThrowIfNull(app);
        return new AppRuleDto(app, Schedule.Ranges, BuildBudget(), AppRulePrecedence.Default.SequenceEqual(_precedence) ? null : [.. _precedence]);
    }

    /// <summary>Builds the website rule the editor describes.</summary>
    /// <param name="domain">The website's domain.</param>
    /// <returns>The rule to submit.</returns>
    public SiteRuleDto BuildSite(string domain)
    {
        ArgumentNullException.ThrowIfNull(domain);
        return new SiteRuleDto(domain, Schedule.Ranges);
    }

    private bool IsAppDirty()
    {
        AppBudgetDto budget = BuildBudget();
        bool storesNothing = Schedule.Ranges.Count == 0 && budget.Mode == AppBudgetMode.None;
        bool same = new WeeklyBlockSchedule(_savedApp?.BlockedRanges ?? []).Ranges.SequenceEqual(Schedule.Ranges)
            && BudgetEquals(_savedApp?.Budget ?? NoBudget, budget)
            && (storesNothing || (_savedApp is null ? AppRulePrecedence.Default : AppRulePrecedence.Of(_savedApp)).SequenceEqual(_precedence));
        return !same;
    }

    private AppBudgetDto BuildBudget() => (AppBudgetMode)Math.Clamp(BudgetModeIndex, 0, 3) switch
    {
        AppBudgetMode.Daily => new AppBudgetDto(AppBudgetMode.Daily, JoinMinutes(DailyHours, DailyMinutes, MaxDailyMinutes), null, 0),
        AppBudgetMode.PerWeekday => new AppBudgetDto(AppBudgetMode.PerWeekday, 0, [.. WeekdayMinutes.Select(static minutes => ClampMinutes(minutes, MaxDailyMinutes))], 0),
        AppBudgetMode.Weekly => new AppBudgetDto(AppBudgetMode.Weekly, 0, null, JoinMinutes(WeeklyHours, WeeklyMinutes, MaxWeeklyMinutes)),
        _ => NoBudget,
    };

    // Only the fields of the chosen mode count, so a stored rule with leftovers in the others does not look edited.
    private static bool BudgetEquals(AppBudgetDto a, AppBudgetDto b) =>
        a.Mode == b.Mode
        && a.Mode switch
        {
            AppBudgetMode.Daily => a.DailyMinutes == b.DailyMinutes,
            AppBudgetMode.PerWeekday => (a.PerWeekdayMinutes ?? []).SequenceEqual(b.PerWeekdayMinutes ?? []),
            AppBudgetMode.Weekly => a.WeeklyMinutes == b.WeeklyMinutes,
            _ => true,
        };

    private static int ClampMinutes(double minutes, int max) => (int)Math.Clamp(Math.Round(minutes), 0, max);

    private static int JoinMinutes(double hours, double minutes, int max) => (int)Math.Clamp((Math.Round(hours) * 60) + Math.Round(minutes), 0, max);

    private static void SplitMinutes(int total, out double hours, out double minutes)
    {
        hours = total / 60;
        minutes = total % 60;
    }
}
