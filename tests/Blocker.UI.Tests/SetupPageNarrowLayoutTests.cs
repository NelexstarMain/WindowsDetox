using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Blocker.Contracts;
using Blocker.UI.Services;
using Blocker.UI.ViewModels;
using Blocker.UI.Views;
using Microsoft.Extensions.Time.Testing;

namespace Blocker.UI.Tests;

public sealed class SetupPageNarrowLayoutTests
{
    [Theory]
    [InlineData(900)]
    [InlineData(760)]
    public async Task All_websites_toggle_does_not_overlap_the_save_button_on_narrow_windows(double windowWidth)
    {
        (Rect toggle, Rect save) = await HeadlessUi.RunAsync(() =>
        {
            FakeServiceConnection connection = new();
            FakeSnackbarService snackbar = new();
            connection.On<ScanAppsResponse>(IpcMethods.AllowlistScanApps, () => new ScanAppsResponse([]));
            connection.On<AllowlistDto>(IpcMethods.AllowlistGet, () => new AllowlistDto([], []));
            AllowlistViewModel allowlist = new(connection, snackbar);
            SetupViewModel setup = new(connection, allowlist, new FakeDialogService(), new FakeAppDialogs(), snackbar, new Navigator(), new FakeTicker(), new FakeTimeProvider());
            AppSetsViewModel sets = new(connection, snackbar, new FakeDialogService(), allowlist);
            SetupPage page = new(setup, allowlist, sets);

            HeadlessUi.Layout(page, windowWidth, 700);
            page.FindControl<ListBox>("PickerTabs")!.SelectedIndex = 1;
            HeadlessUi.Layout(page, windowWidth, 700);

            Control toggleControl = page.GetVisualDescendants().OfType<ToggleSwitch>().Single(t => t.IsEffectivelyVisible && t.Content as string == "All websites");
            Button saveButton = page.GetVisualDescendants().OfType<Button>().First(b => b.IsEffectivelyVisible && b.Content as string == "Save as default");
            return (BoundsIn(page, toggleControl), BoundsIn(page, saveButton));
        });

        Assert.False(toggle.Intersects(save), $"All websites toggle {toggle} overlaps Save as default {save}");
    }

    private static Rect BoundsIn(Visual root, Control control) =>
        new(control.TranslatePoint(default, root) ?? default, control.Bounds.Size);
}
