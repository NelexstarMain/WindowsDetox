using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Blocker.Contracts;
using Blocker.Sdk.Session;
using Blocker.UI.Controls.Services;
using Blocker.UI.Sdk;
using Blocker.UI.Services;
using Blocker.UI.ViewModels;
using Blocker.UI.Views;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace Blocker.UI.Tests;

public sealed class SnackbarPlacementTests
{
    private const int MaxVisible = 4;

    public static TheoryData<string, double, double> PagesAndSizes()
    {
        TheoryData<string, double, double> data = [];
        foreach (string page in new[] { "Dashboard idle", "Dashboard running", "Session setup", "App limits", "Plugins", "Plugin page", "Settings", "Update banner" })
        {
            foreach ((double width, double height) in new[] { (900d, 600d), (1100d, 700d), (1280d, 800d) })
            {
                data.Add(page, width, height);
            }
        }

        return data;
    }

    [Fact]
    public async Task Showing_the_same_message_three_times_leaves_one_visible_snackbar()
    {
        int visible = await HeadlessUi.RunAsync(() =>
        {
            (BlockerSnackbarService service, SnackbarHost host) = CreateStandaloneHost();

            for (int i = 0; i < 3; i++)
            {
                service.Show("Allowlist", "Allowlist saved", NotificationSeverity.Success);
            }

            Dispatcher.UIThread.RunJobs();
            return CardsWithMessage(host, "Allowlist saved");
        });

        Assert.Equal(1, visible);
    }

    [Fact]
    public async Task A_message_evicted_by_newer_ones_is_visible_again_when_shown_again()
    {
        int visible = await HeadlessUi.RunAsync(() =>
        {
            (BlockerSnackbarService service, SnackbarHost host) = CreateStandaloneHost();
            for (int i = 0; i <= MaxVisible; i++)
            {
                service.Show("Note", $"message {i}", NotificationSeverity.Info);
            }

            service.Show("Note", "message 0", NotificationSeverity.Info);
            Dispatcher.UIThread.RunJobs();
            return CardsWithMessage(host, "message 0");
        });

        Assert.Equal(1, visible);
    }

    [Theory]
    [MemberData(nameof(PagesAndSizes))]
    public async Task Snackbar_does_not_cover_any_page_control(string page, double width, double height)
    {
        List<string> covered = await HeadlessUi.RunAsync(() => CoveredControls(page, width, height));

        Assert.True(covered.Count == 0, $"On '{page}' at {width}x{height} the snackbar covers: {string.Join("; ", covered)}");
    }

    private static (BlockerSnackbarService Service, SnackbarHost Host) CreateStandaloneHost()
    {
        SnackbarHost host = new();
        Window window = new() { Width = 900, Height = 700, Content = host };
        window.Show();
        BlockerSnackbarService service = new(new FakeTimeProvider());
        service.SetPresenter(host);
        return (service, host);
    }

    private static int CardsWithMessage(SnackbarHost host, string message) =>
        host.Children.Count(c => AutomationProperties.GetName(c)?.EndsWith(message, StringComparison.Ordinal) == true);

    private static List<string> CoveredControls(string page, double width, double height)
    {
        FakeServiceConnection connection = new();
        FakeSnackbarService fake = new();
        FakeTimeProvider time = new();
        Navigator navigator = new();
        connection.On<ScanAppsResponse>(IpcMethods.AllowlistScanApps, () => new ScanAppsResponse([]));
        connection.On<AllowlistDto>(IpcMethods.AllowlistGet, () => new AllowlistDto([], []));
        connection.On<SettingsDto>(IpcMethods.SettingsGet, () => new SettingsDto(new Dictionary<string, string>()));
        if (page == "Plugin page")
        {
            UiNode content = Ui.Page("Goals", Ui.Button("add", "Add goal", UiButtonVariant.Primary), Ui.Button("archive", "Archive"));
            connection.On<GetContributionsRequest, GetContributionsResponse>(
                IpcMethods.UiGetContributions,
                r => new GetContributionsResponse(r.Slot, r.Slot == UiSlot.Page ? [new UiContributionDto("goals", "page", "Goals", UiJson.Serialize(content), null)] : []));
        }
        else
        {
            UiContributionDto widget = new("com.windowsdetox.goals", "widget", "Widget", UiJson.Serialize(Ui.Card(Ui.Text("x"))), "M0 0 H1 V1 Z");
            connection.On<GetContributionsRequest, GetContributionsResponse>(IpcMethods.UiGetContributions, r => new GetContributionsResponse(r.Slot, r.Slot == UiSlot.DashboardWidget ? [widget] : []));
        }

        if (page == "Update banner")
        {
            connection.PushUpdate(new UpdateStatusDto(UpdateState.Ready, "1.5.5", "9.9.9"));
        }

        WidgetBoardViewModel board = new(new InMemoryWidgetLayoutStore(), navigator);
        DashboardViewModel dashboard = new(connection, new FakeDialogService(), new FakeAppDialogs(), fake, navigator, new FakeTicker(), time, board);
        if (page == "Dashboard running")
        {
            connection.Push(new SessionSnapshot(SessionPhase.Active, Guid.NewGuid(), TimeSpan.FromHours(1), null, 2, 2, TimeSpan.FromMinutes(10)));
            dashboard.Refresh();
        }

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
        switch (page)
        {
            case "Session setup": navigator.GoTo(AppPage.Setup); break;
            case "App limits": navigator.GoTo(AppPage.AppLimits); break;
            case "Plugins": navigator.GoTo(AppPage.Plugins); break;
            case "Settings": navigator.GoTo(AppPage.Settings); break;
            case "Plugin page": navigator.GoToPluginPage("goals"); break;
            default: navigator.GoTo(AppPage.Dashboard); break;
        }

        Settle(window);

        snackbars.Show("Allowlist", "Allowlist saved", NotificationSeverity.Success);
        Settle(window);

        SnackbarHost host = window.FindControl<SnackbarHost>("RootSnackbar")!;
        Rect snackbar = BoundsIn(window, host.Children.Single());
        List<string> covered = [];
        foreach (Control control in window.GetVisualDescendants().OfType<Control>().Where(IsInteractive))
        {
            if (control.IsEffectivelyVisible && control.IsEffectivelyEnabled && !host.IsVisualAncestorOf(control)
                && VisibleBounds(window, control) is { } bounds && bounds.Intersects(snackbar))
            {
                covered.Add($"{control.GetType().Name} '{Label(control)}' {bounds}");
            }
        }

        return covered.Distinct().ToList();
    }

    private static bool IsInteractive(Control control) =>
        control is Button or ToggleButton or TextBox or NumericUpDown;

    private static string Label(Control control) =>
        AutomationProperties.GetName(control) is { Length: > 0 } name ? name : control.GetValue(ContentControl.ContentProperty) as string ?? control.Name ?? string.Empty;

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
