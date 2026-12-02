using Blocker.Contracts;
using Blocker.UI.ViewModels;

namespace Blocker.UI.Tests;

public sealed class AppRuleEditorTests
{
    private static readonly AllowlistEntryDto App = new("Spotify", @"C:\s.exe", "ss", null);
    private static readonly AppBudgetDto NoBudget = new(AppBudgetMode.None, 0, null, 0);
    private static readonly AppBudgetDto DailyHour = new(AppBudgetMode.Daily, 60, null, 0);

    private static AppRuleEditor EditorWith(AppRuleDto? rule)
    {
        AppRuleEditor editor = new();
        editor.LoadApp(rule);
        return editor;
    }

    [Fact]
    public void Loading_a_rule_then_building_it_round_trips()
    {
        AppRuleDto[] rules =
        [
            new(App, [new WeeklyRangeDto(0, 540, 1020)], NoBudget),
            new(App, [], new AppBudgetDto(AppBudgetMode.Daily, 90, null, 0)),
            new(App, [new WeeklyRangeDto(2, 60, 120)], new AppBudgetDto(AppBudgetMode.PerWeekday, 0, [10, 20, 30, 40, 50, 60, 70], 0), [AppRuleKind.TimePool, AppRuleKind.Session, AppRuleKind.ScheduledBlock]),
            new(App, [], new AppBudgetDto(AppBudgetMode.Weekly, 0, null, 305)),
        ];

        foreach (AppRuleDto rule in rules)
        {
            AppRuleEditor editor = EditorWith(rule);

            AppRuleDto built = editor.BuildApp(App);

            Assert.Equal(rule.BlockedRanges, built.BlockedRanges);
            Assert.Equal(rule.Budget.Mode, built.Budget.Mode);
            Assert.Equal(rule.Budget.DailyMinutes, built.Budget.DailyMinutes);
            Assert.Equal(rule.Budget.PerWeekdayMinutes, built.Budget.PerWeekdayMinutes);
            Assert.Equal(rule.Budget.WeeklyMinutes, built.Budget.WeeklyMinutes);
            Assert.Equal(rule.Precedence, built.Precedence);
            Assert.False(editor.IsDirty);
        }
    }

    [Fact]
    public void Loading_no_rule_offers_the_default_pool_values()
    {
        AppRuleEditor editor = EditorWith(null);

        Assert.Equal((int)AppBudgetMode.None, editor.BudgetModeIndex);
        Assert.Equal((1.0, 0.0), (editor.DailyHours, editor.DailyMinutes));
        Assert.Equal((5.0, 0.0), (editor.WeeklyHours, editor.WeeklyMinutes));
        Assert.All(editor.WeekdayMinutes, minutes => Assert.Equal(AppRuleEditor.DefaultDailyMinutes, minutes));
        Assert.Equal(AppRulePrecedence.Default, editor.Precedence);
        Assert.False(editor.IsDirty);
    }

    [Fact]
    public void Changing_a_value_makes_the_editor_dirty_and_changing_it_back_clears_it()
    {
        AppRuleEditor editor = EditorWith(new AppRuleDto(App, [], DailyHour));

        editor.DailyMinutes = 15;
        Assert.True(editor.IsDirty);
        editor.DailyMinutes = 0;
        Assert.False(editor.IsDirty);

        _ = editor.Schedule.Add(1, 60, 120);
        Assert.True(editor.IsDirty);
        editor.Schedule.Clear();
        Assert.False(editor.IsDirty);
    }

    [Fact]
    public void Values_of_a_pool_mode_that_is_not_chosen_do_not_count_as_an_edit()
    {
        AppRuleEditor editor = EditorWith(new AppRuleDto(App, [], DailyHour));

        editor.WeeklyHours = 9;
        editor.WeekdayMinutes[2] = 5;

        Assert.False(editor.IsDirty);
    }

    [Fact]
    public void Pool_values_are_joined_and_clamped_to_the_longest_period()
    {
        AppRuleEditor editor = EditorWith(null);

        editor.BudgetModeIndex = (int)AppBudgetMode.Daily;
        editor.DailyHours = 24;
        editor.DailyMinutes = 59;
        Assert.Equal(1440, editor.BuildApp(App).Budget.DailyMinutes);

        editor.BudgetModeIndex = (int)AppBudgetMode.Weekly;
        editor.WeeklyHours = 168;
        editor.WeeklyMinutes = 59;
        Assert.Equal(10080, editor.BuildApp(App).Budget.WeeklyMinutes);
    }

    [Fact]
    public void Moving_a_step_takes_the_slot_of_the_target()
    {
        AppRuleEditor editor = EditorWith(new AppRuleDto(App, [], DailyHour));

        bool moved = editor.MovePrecedence(2, 0);

        Assert.True(moved);
        Assert.Equal([AppRuleKind.TimePool, AppRuleKind.Session, AppRuleKind.ScheduledBlock], editor.Precedence);
        Assert.Equal(editor.Precedence, editor.BuildApp(App).Precedence);
        Assert.True(editor.IsDirty);
    }

    [Fact]
    public void Moving_a_step_back_to_the_stored_order_clears_dirty_and_builds_no_explicit_order()
    {
        AppRuleEditor editor = EditorWith(new AppRuleDto(App, [], DailyHour));

        _ = editor.MovePrecedence(2, 0);
        _ = editor.MovePrecedence(0, 1);
        _ = editor.MovePrecedence(1, 2);

        Assert.Equal(AppRulePrecedence.Default, editor.Precedence);
        Assert.False(editor.IsDirty);
        Assert.Null(editor.BuildApp(App).Precedence);
    }

    [Fact]
    public void Moving_onto_itself_or_out_of_range_changes_nothing()
    {
        AppRuleEditor editor = EditorWith(null);

        Assert.False(editor.MovePrecedence(1, 1));
        Assert.False(editor.MovePrecedence(-1, 0));
        Assert.False(editor.MovePrecedence(0, 3));
        Assert.Equal(AppRulePrecedence.Default, editor.Precedence);
    }

    [Fact]
    public void Reordering_a_rule_that_stores_nothing_is_not_an_edit()
    {
        AppRuleEditor editor = EditorWith(null);

        _ = editor.MovePrecedence(2, 0);

        Assert.False(editor.IsDirty);
    }

    [Fact]
    public void A_new_website_starts_with_the_whole_week_and_is_dirty_until_saved()
    {
        AppRuleEditor editor = new();
        IReadOnlyList<WeeklyRangeDto> allWeek = [.. Enumerable.Range(0, 7).Select(static day => new WeeklyRangeDto(day, 0, 1440))];

        editor.LoadSite(null, allWeek);

        Assert.Equal(allWeek, editor.Schedule.Ranges);
        Assert.True(editor.IsDirty);
        Assert.Equal(allWeek, editor.BuildSite("example.com").BlockedRanges);
    }

    [Fact]
    public void A_saved_website_is_clean_and_editing_its_schedule_makes_it_dirty_and_back()
    {
        AppRuleEditor editor = new();
        SiteRuleDto saved = new("example.com", [new WeeklyRangeDto(0, 540, 1020)]);
        editor.LoadSite(saved, []);

        Assert.False(editor.IsDirty);
        Assert.Equal(saved.BlockedRanges, editor.BuildSite("example.com").BlockedRanges);

        _ = editor.Schedule.Add(3, 60, 120);
        Assert.True(editor.IsDirty);
        _ = editor.Schedule.Remove(new WeeklyRangeDto(3, 60, 120));
        Assert.False(editor.IsDirty);
    }

    [Fact]
    public void An_editor_with_nothing_open_is_never_dirty()
    {
        AppRuleEditor editor = EditorWith(null);
        _ = editor.Schedule.Add(0, 60, 120);

        editor.Clear();

        Assert.False(editor.IsDirty);
        Assert.Empty(editor.Schedule.Ranges);
    }
}
