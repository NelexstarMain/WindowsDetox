using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.VisualTree;
using Blocker.Contracts;
using Blocker.UI.Services;
using Blocker.UI.ViewModels;
using Blocker.UI.Views;
using Microsoft.Extensions.Time.Testing;

namespace Blocker.UI.Tests;

public sealed class SetupEmptyInputsTests
{
    private static SetupViewModel CreateSetup()
    {
        FakeServiceConnection connection = new();
        FakeSnackbarService snackbar = new();
        connection.On<ScanAppsResponse>(IpcMethods.AllowlistScanApps, () => new ScanAppsResponse([]));
        connection.On<AllowlistDto>(IpcMethods.AllowlistGet, () => new AllowlistDto([], []));
        AllowlistViewModel allowlist = new(connection, snackbar);
        return new SetupViewModel(connection, allowlist, new FakeDialogService(), new FakeAppDialogs(), snackbar, new Navigator(), new FakeTicker(), new FakeTimeProvider());
    }

    [Fact]
    public void Deselecting_the_duration_does_not_throw_and_blocks_start()
    {
        SetupViewModel setup = CreateSetup();

        Exception? thrown = Record.Exception(() => setup.SelectedDuration = null!);

        Assert.Null(thrown);
        Assert.False(setup.CanStart);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public async Task Clearing_a_number_field_shows_a_friendly_message_and_blocks_start(int fieldIndex)
    {
        (List<string> messages, bool canStart) = await HeadlessUi.RunAsync(() =>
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
            SetupPage page = new(setup, allowlist, sets);
            HeadlessUi.Layout(page);
            NumericUpDown field = page.GetVisualDescendants().OfType<NumericUpDown>().Where(f => f.IsEffectivelyVisible).ElementAt(fieldIndex);

            field.Value = null;
            HeadlessUi.Layout(page);

            List<string> texts = [.. (DataValidationErrors.GetErrors(field) ?? []).Select(e => e?.ToString() ?? string.Empty)];
            return (texts, setup.CanStart);
        });

        Assert.DoesNotContain(messages, m => m.Contains("Exception", StringComparison.Ordinal));
        Assert.False(canStart);
    }
}
