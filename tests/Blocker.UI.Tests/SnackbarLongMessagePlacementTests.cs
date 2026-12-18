using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Blocker.Contracts;
using Blocker.Sdk.Session;
using Blocker.UI.Controls.Services;
using Blocker.UI.Services;
using Blocker.UI.ViewModels;
using Blocker.UI.Views;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace Blocker.UI.Tests;

public sealed class SnackbarLongMessagePlacementTests
{
    private const string LongMessage = "The Blocker service did not answer in time. Try again in a moment, or restart the service from the Settings page.";

    public static TheoryData<string, int, double, double> Cases()
    {
        TheoryData<string, int, double, double> data = [];
        foreach (string page in new[] { "Dashboard", "Session setup", "Plugins", "Settings" })
        {
            foreach (int cards in new[] { 1, 4 })
            {
                foreach ((double width, double height) in new[] { (900d, 600d), (1100d, 700d), (1280d, 800d) })
                {
                    data.Add(page, cards, width, height);
                }
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public async Task Long_snackbars_do_not_cover_page_controls_or_header_text(string page, int cards, double width, double height)
    {
        List<string> covered = await HeadlessUi.RunAsync(() => Covered(page, cards, width, height));

        Assert.True(covered.Count == 0, $"On '{page}' at {width}x{height} {cards} long snackbar(s) cover: {string.Join("; ", covered)}");
    }

    private static List<string> Covered(string page, int cards, double width, double height)
    {
        FakeServiceConnection connection = new();
        FakeSnackbarService fake = new();
        FakeTimeProvider time = new();
        Navigator navigator = new();
        connection.On<ScanAppsResponse>(IpcMethods.AllowlistScanApps, () => new ScanAppsResponse([]));
        connection.On<AllowlistDto>(IpcMethods.AllowlistGet, () => new AllowlistDto([], []));
        connection.On<SettingsDto>(IpcMethods.SettingsGet, () => new SettingsDto(new Dictionary<string, string>()));
        connection.On<GetContributionsRequest, GetContributionsResponse>(IpcMethods.UiGetContributions, r => new GetContributionsResponse(r.Slot, []));
        WidgetBoardViewModel board = new(new InMemoryWidgetLayoutStore(), navigator);
        DashboardViewModel dashboard = new(connection, new FakeDialogService(), new FakeAppDialogs(), fake, navigator, new FakeTicker(), time, board);
        AllowlistViewModel allowlist = new(connection, fake);
        SetupViewModel setup = new(connection, allowlist, new FakeDialogService(), new FakeAppDialogs(), fake, navigator, new FakeTicker(), time);
        AppSetsViewModel sets = new(connection, fake, new FakeDialogService(), allowlist);
        PluginsViewModel plugins = new(connection, new FakeDialogService(), new FakeAppDialogs(), new FakeFileDialogs(), fake);
        ShellViewModel shell = new(connection, plugins, fake, time);
        UpdatesViewModel updates = new(connection, fake);
        ServiceCollection services = new();
        services.AddSingleton(new DashboardPage(dashboard));
        services.AddSingleton(new SetupPage(setup, allowlist, sets));
        services.AddSingleton(new AppLimitsPage(new AppLimitsViewModel(connection, fake, new FakeDialogService(), time)));
        services.AddSingleton(new PluginsPage(plugins));
        services.AddSingleton(new PluginPage(shell));
        services.AddSingleton(new SettingsPage(new SettingsViewModel(connection, fake, new FakeReportProblemWindow()), updates));
        BlockerSnackbarService snackbars = new(time);
        MainWindow window = new(shell, updates, new BlockerDialogService(), snackbars, navigator, new DiPageProvider(services.BuildServiceProvider()))
        {
            Width = width,
            Height = height,
        };
        window.Show();
        Settle(window);
        navigator.GoTo(page switch { "Session setup" => AppPage.Setup, "Plugins" => AppPage.Plugins, "Settings" => AppPage.Settings, _ => AppPage.Dashboard });
        Settle(window);

        for (int i = 0; i < cards; i++)
        {
            snackbars.Show("Could not save the setting", $"{LongMessage} ({i})", NotificationSeverity.Error);
        }

        Settle(window);
        SnackbarHost host = window.FindControl<SnackbarHost>("RootSnackbar")!;
        List<Rect> snackbarBounds = host.Children.Select(c => BoundsIn(window, c)).ToList();
        List<string> covered = [];
        foreach (Control control in window.GetVisualDescendants().OfType<Control>())
        {
            bool interactive = control is Button or ToggleButton or TextBox or NumericUpDown && control.IsEffectivelyEnabled;
            bool headerText = control is TextBlock { Text.Length: > 0 } && BoundsIn(window, control).Top < 160;
            if ((interactive || headerText) && control.IsEffectivelyVisible && !host.IsVisualAncestorOf(control)
                && VisibleBounds(window, control) is { } bounds && snackbarBounds.Any(s => s.Intersects(bounds)))
            {
                covered.Add($"{control.GetType().Name} '{(control as TextBlock)?.Text ?? control.Name}' {bounds}");
            }
        }

        return covered.Distinct().ToList();
    }

    private static void Settle(Window window)
    {
        for (int i = 0; i < 3; i++)
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
        }
    }

    private static Rect BoundsIn(Visual root, Control control) =>
        new(control.TranslatePoint(default, root) ?? default, control.Bounds.Size);

    private static Rect? VisibleBounds(Visual root, Control control)
    {
        Rect bounds = BoundsIn(root, control);
        foreach (ScrollViewer viewer in control.GetVisualAncestors().OfType<ScrollViewer>())
        {
            bounds = bounds.Intersect(BoundsIn(root, viewer));
        }

        bounds = bounds.Intersect(new Rect(root.Bounds.Size));
        return bounds.Width > 0 && bounds.Height > 0 ? bounds : null;
    }
}
