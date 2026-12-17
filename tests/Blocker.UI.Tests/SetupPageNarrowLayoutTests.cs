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

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task Tab_row_controls_stay_apart_and_inside_the_picker_at_the_window_minimum_width(int selectedTab)
    {
        const double pageWidthAtMinimumWindow = 900 - 240;
        (Rect panel, Dictionary<string, Rect> controls) = await HeadlessUi.RunAsync(() =>
        {
            FakeServiceConnection connection = new();
            FakeSnackbarService snackbar = new();
            connection.On<ScanAppsResponse>(IpcMethods.AllowlistScanApps, () => new ScanAppsResponse([]));
            connection.On<AllowlistDto>(IpcMethods.AllowlistGet, () => new AllowlistDto([], []));
            AllowlistViewModel allowlist = new(connection, snackbar);
            SetupViewModel setup = new(connection, allowlist, new FakeDialogService(), new FakeAppDialogs(), snackbar, new Navigator(), new FakeTicker(), new FakeTimeProvider());
            AppSetsViewModel sets = new(connection, snackbar, new FakeDialogService(), allowlist);
            SetupPage page = new(setup, allowlist, sets);

            HeadlessUi.Layout(page, pageWidthAtMinimumWindow, 700);
            page.FindControl<ListBox>("PickerTabs")!.SelectedIndex = selectedTab;
            HeadlessUi.Layout(page, pageWidthAtMinimumWindow, 700);

            Control pickerHost = page.FindControl<Control>("PickerHost")!;
            Border pickerPanel = pickerHost.GetVisualAncestors().OfType<Border>().First();
            Dictionary<string, Rect> visible = new();
            void Add(string name, Control? control)
            {
                if (control is { IsEffectivelyVisible: true })
                {
                    visible[name] = BoundsIn(page, control);
                }
            }

            Add("tabs", page.FindControl<ListBox>("PickerTabs"));
            Add("appsTab", page.FindControl<ListBoxItem>("AppsTab"));
            Add("websitesTab", page.FindControl<ListBoxItem>("WebsitesTab"));
            Add("toggle", page.GetVisualDescendants().OfType<ToggleSwitch>().FirstOrDefault(t => t.Content as string == "All websites"));
            Add("rescan", page.GetVisualDescendants().OfType<Button>().FirstOrDefault(b => b.IsEffectivelyVisible && Avalonia.Automation.AutomationProperties.GetName(b) == "Rescan"));
            Add("save", page.GetVisualDescendants().OfType<Button>().FirstOrDefault(b => b.Content as string == "Save as default"));
            return (BoundsIn(page, pickerPanel), visible);
        });

        foreach ((string name, Rect bounds) in controls)
        {
            Assert.True(panel.Contains(bounds.TopLeft) && panel.Contains(bounds.BottomRight - new Point(0.5, 0.5)), $"{name} {bounds} is not inside the picker {panel}");
        }

        foreach ((string a, Rect first) in controls)
        {
            foreach ((string b, Rect second) in controls.Where(c => string.CompareOrdinal(c.Key, a) > 0 && c.Key != "tabs" && a != "tabs"))
            {
                Assert.False(first.Intersects(second), $"{a} {first} overlaps {b} {second}");
            }
        }
    }

    private static Rect BoundsIn(Visual root, Control control) =>
        new(control.TranslatePoint(default, root) ?? default, control.Bounds.Size);
}
