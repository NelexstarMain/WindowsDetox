using System.Globalization;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Media;
using Avalonia.Automation;
using Avalonia.VisualTree;
using Blocker.Contracts;
using Blocker.UI.Services;
using Blocker.UI.ViewModels;
using Blocker.UI.Views;
using Microsoft.Extensions.Time.Testing;

namespace Blocker.UI.Tests;

public sealed class NumberFieldFocusTests
{
    [Fact]
    public async Task Focused_number_fields_on_the_session_page_leave_room_for_their_digits()
    {
        List<string> cramped = await HeadlessUi.RunAsync(() =>
        {
            FakeServiceConnection connection = new();
            FakeSnackbarService snackbar = new();
            FakeDialogService dialogs = new();
            connection.On<ScanAppsResponse>(IpcMethods.AllowlistScanApps, () => new ScanAppsResponse([]));
            connection.On<AllowlistDto>(IpcMethods.AllowlistGet, () => new AllowlistDto([], []));
            AllowlistViewModel allowlist = new(connection, snackbar);
            SetupViewModel setup = new(connection, allowlist, dialogs, new FakeAppDialogs(), snackbar, new Navigator(), new FakeTicker(), new FakeTimeProvider());
            setup.SelectedDuration = setup.DurationOptions.Single(o => o.IsCustom);
            AppSetsViewModel sets = new(connection, snackbar, dialogs, allowlist);

            return CrampedFieldsWhenFocused(new SetupPage(setup, allowlist, sets), expectedFields: 4);
        });

        Assert.Empty(cramped);
    }

    [Theory]
    [InlineData(AppBudgetMode.Daily, 2)]
    [InlineData(AppBudgetMode.Weekly, 2)]
    [InlineData(AppBudgetMode.PerWeekday, 7)]
    public async Task Focused_number_fields_on_the_app_limits_page_leave_room_for_their_digits(AppBudgetMode mode, int expectedFields)
    {
        List<string> cramped = await HeadlessUi.RunAsync(() =>
        {
            FakeServiceConnection connection = new();
            InstalledAppDto notepad = new("Notepad", @"C:\n.exe", "nn", null, null, AppSourceDto.StartMenu);
            connection.On<ScanAppsResponse>(IpcMethods.AllowlistScanApps, () => new ScanAppsResponse([notepad]));
            connection.On<AppRulesDto>(IpcMethods.AppRulesGet, () => new AppRulesDto([]));
            connection.On<AppRulesStatusResponse>(IpcMethods.AppRulesStatus, () => new AppRulesStatusResponse([]));
            AppLimitsViewModel limits = new(connection, new FakeSnackbarService(), new FakeDialogService(), new FakeTimeProvider());
            limits.RefreshAsync(CancellationToken.None).GetAwaiter().GetResult();
            limits.SelectedItem = limits.Items.Single();
            limits.BudgetModeIndex = (int)mode;
            AppLimitsPage page = new(limits);
            page.FindControl<ListBox>("EditorTabs")!.SelectedIndex = 1;

            return CrampedFieldsWhenFocused(page, expectedFields);
        });

        Assert.Empty(cramped);
    }

    private static List<string> CrampedFieldsWhenFocused(Control page, int expectedFields)
    {
        HeadlessUi.Layout(page);
        List<NumericUpDown> fields = page.GetVisualDescendants().OfType<NumericUpDown>().Where(f => f.IsVisible && f.IsEffectivelyVisible).ToList();
        Assert.Equal(expectedFields, fields.Count);

        List<string> cramped = [];
        foreach (NumericUpDown field in fields)
        {
            field.Focus();
            HeadlessUi.Layout(page);
            TextBox textBox = field.GetVisualDescendants().OfType<TextBox>().First(t => t.Name == "PART_TextBox");
            TextPresenter presenter = textBox.GetVisualDescendants().OfType<TextPresenter>().First();
            double needed = DigitsWidth(field);
            if (presenter.Bounds.Width < needed)
            {
                cramped.Add(string.Create(CultureInfo.InvariantCulture, $"{AutomationName(field)}: text area {presenter.Bounds.Width:F1}px of {field.Bounds.Width:F1}px, needs {needed:F1}px"));
            }
        }

        return cramped;
    }

    private static string AutomationName(NumericUpDown field) =>
        AutomationProperties.GetName(field) is { Length: > 0 } name ? name : $"field of width {field.Width}";

    private static double DigitsWidth(NumericUpDown field)
    {
        string widest = new('8', field.Maximum.ToString("0", CultureInfo.InvariantCulture).Length);
        FormattedText text = new(
            widest,
            CultureInfo.CurrentUICulture,
            FlowDirection.LeftToRight,
            new Typeface(field.FontFamily, field.FontStyle, field.FontWeight, field.FontStretch),
            field.FontSize,
            Brushes.Black);
        return text.WidthIncludingTrailingWhitespace;
    }
}
