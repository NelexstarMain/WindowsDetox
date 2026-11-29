// Settings: week start, clock, default session length, reminder lead time, auto-start and clearing past entries.

using System.Globalization;
using Blocker.UI.Sdk;

namespace CalendarPlanner;

/// <summary>Settings section. Requires "ui.settings".</summary>
public sealed class CalendarSettingsSection(CalendarStore store, CalendarUiState state, CalendarController controller) : CalendarContribution(store, state, controller), ISettingsSectionPlugin
{
    /// <inheritdoc/>
    public string Title => "Calendar";

    /// <inheritdoc/>
    public ValueTask<UiNode> RenderAsync(UiRenderContext context, CancellationToken cancellationToken)
    {
        Remember(context);
        return ValueTask.FromResult(Build(Store.Settings, State, Store.Entries.Count(e => CalendarStore.IsPast(e, Store.Today)), Store.ReadOnly));
    }

    /// <inheritdoc/>
    public override ValueTask OnActionAsync(UiAction action, UiRenderContext context, CancellationToken cancellationToken)
    {
        Remember(context);
        return Controller.HandleSettingsAsync(action, cancellationToken);
    }

    /// <summary>Builds the section.</summary>
    public static UiNode Build(CalendarSettings s, CalendarUiState state, int pastEntries, bool readOnly = false)
    {
        UiButton clear = state.IsArmed(CalendarIds.SetClear)
            ? Ui.Button(CalendarIds.SetClear, "Clear past entries? Click again", UiButtonVariant.Warning)
            : new UiButton(CalendarIds.SetClear, "Clear past entries", UiButtonVariant.Secondary, null, pastEntries > 0);
        List<UiNode> body = [];
        if (readOnly)
        {
            body.Add(Ui.Text(CalendarController.ReadOnlyText, UiTextStyle.Caption, UiTone.Warning));
        }

        body.AddRange(
        [
            Ui.Toggle(CalendarIds.SetAuto, "Auto-start sessions", s.AutoStart),
            Ui.Toggle(CalendarIds.SetWeek, "Week starts on Sunday", s.WeekStartsOnSunday),
            Ui.Toggle(CalendarIds.Set24h, "24-hour clock", s.Use24Hour),
            Ui.Row(
                Ui.Text($"Session length: {CalTime.Length(s.DefaultSessionMinutes)}"),
                new UiButton(CalendarIds.SetLengthDown, "Length -15 min", UiButtonVariant.Secondary, IsEnabled: s.DefaultSessionMinutes > CalendarLimits.MinSessionMinutes, ShortLabel: "\u2212"),
                new UiButton(CalendarIds.SetLengthUp, "Length +15 min", UiButtonVariant.Secondary, IsEnabled: s.DefaultSessionMinutes < CalendarLimits.MaxSessionMinutes, ShortLabel: "+")),
            Ui.Row(
                Ui.Text(s.ReminderMinutes == 0 ? "Reminder: off" : $"Reminder: {s.ReminderMinutes.ToString(CultureInfo.InvariantCulture)} min"),
                new UiButton(CalendarIds.SetLeadDown, "Reminder -1 min", UiButtonVariant.Secondary, IsEnabled: s.ReminderMinutes > 0, ShortLabel: "\u2212"),
                new UiButton(CalendarIds.SetLeadUp, "Reminder +1 min", UiButtonVariant.Secondary, IsEnabled: s.ReminderMinutes < 30, ShortLabel: "+")),
        ]);
        if (state.Message is { } message)
        {
            body.Add(Ui.Text(message.Text, UiTextStyle.Caption, message.IsError ? UiTone.Danger : UiTone.Success));
        }

        body.Add(clear);
        return Ui.Column([.. body]);
    }
}
