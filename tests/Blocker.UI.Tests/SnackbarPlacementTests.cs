using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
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
    [Fact]
    public async Task Showing_the_same_message_three_times_leaves_one_visible_snackbar()
    {
        int visible = await HeadlessUi.RunAsync(() =>
        {
            SnackbarHost host = new();
            Window window = new() { Width = 900, Height = 700, Content = host };
            window.Show();
            BlockerSnackbarService service = new(new FakeTimeProvider());
            service.SetPresenter(host);

            for (int i = 0; i < 3; i++)
            {
                service.Show("Allowlist", "Allowlist saved", NotificationSeverity.Success);
            }

            Dispatcher.UIThread.RunJobs();
            return host.Children.Count;
        });

        Assert.Equal(1, visible);
    }

    [Theory]
    [InlineData(1280, 800)]
    [InlineData(900, 640)]
    public async Task Snackbar_does_not_cover_the_Start_session_button_on_the_session_setup_page(double width, double height)
    {
        (Rect snackbar, Rect start) = await HeadlessUi.RunAsync(() =>
        {
            FakeServiceConnection connection = new();
            FakeSnackbarService fake = new();
            connection.On<ScanAppsResponse>(IpcMethods.AllowlistScanApps, () => new ScanAppsResponse([]));
            connection.On<AllowlistDto>(IpcMethods.AllowlistGet, () => new AllowlistDto([], []));
            AllowlistViewModel allowlist = new(connection, fake);
            SetupViewModel setup = new(connection, allowlist, new FakeDialogService(), new FakeAppDialogs(), fake, new Navigator(), new FakeTicker(), new FakeTimeProvider());
            AppSetsViewModel sets = new(connection, fake, new FakeDialogService(), allowlist);
            ServiceCollection services = new();
            services.AddSingleton(new SetupPage(setup, allowlist, sets));
            PluginsViewModel plugins = new(connection, new FakeDialogService(), new FakeAppDialogs(), new FakeFileDialogs(), fake);
            ShellViewModel shell = new(connection, plugins, fake, new FakeTimeProvider());
            Navigator navigator = new();
            BlockerSnackbarService snackbars = new(new FakeTimeProvider());
            MainWindow window = new(shell, new UpdatesViewModel(connection, fake), new BlockerDialogService(),
                snackbars, navigator, new DiPageProvider(services.BuildServiceProvider()))
            {
                Width = width,
                Height = height,
            };
            window.Show();
            navigator.GoTo(AppPage.Setup);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            snackbars.Show("Allowlist", "Allowlist saved", NotificationSeverity.Success);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Control card = window.FindControl<SnackbarHost>("RootSnackbar")!.Children.Single();
            Button startButton = window.GetVisualDescendants().OfType<Button>().First(b => b.IsEffectivelyVisible && b.Content as string == "Start session");
            return (BoundsIn(window, card), BoundsIn(window, startButton));
        });

        Assert.False(snackbar.Intersects(start), $"snackbar {snackbar} covers the Start session button {start}");
    }

    [Theory]
    [InlineData(1280, 800, false)]
    [InlineData(900, 600, false)]
    [InlineData(1280, 800, true)]
    [InlineData(900, 600, true)]
    public async Task Snackbar_does_not_cover_the_dashboard_actions(double width, double height, bool sessionRunning)
    {
        (Rect snackbar, List<(string Name, Rect Bounds)> actions) = await HeadlessUi.RunAsync(() =>
        {
            FakeServiceConnection connection = new();
            FakeSnackbarService fake = new();
            Navigator navigator = new();
            WidgetBoardViewModel board = new(new InMemoryWidgetLayoutStore(), navigator);
            UiContributionDto dto = new("com.windowsdetox.goals", "widget", "Widget", UiJson.Serialize(Ui.Card(Ui.Text("x"))), "M0 0 H1 V1 Z");
            connection.On<GetContributionsRequest, GetContributionsResponse>(IpcMethods.UiGetContributions, r => new GetContributionsResponse(r.Slot, [dto]));
            DashboardViewModel dashboard = new(connection, new FakeDialogService(), new FakeAppDialogs(), fake, navigator, new FakeTicker(), new FakeTimeProvider(), board);
            if (sessionRunning)
            {
                connection.Push(new SessionSnapshot(SessionPhase.Active, Guid.NewGuid(), TimeSpan.FromHours(1), null, 2, 2, TimeSpan.FromMinutes(10)));
                dashboard.Refresh();
            }

            ServiceCollection services = new();
            services.AddSingleton(new DashboardPage(dashboard));
            PluginsViewModel plugins = new(connection, new FakeDialogService(), new FakeAppDialogs(), new FakeFileDialogs(), fake);
            ShellViewModel shell = new(connection, plugins, fake, new FakeTimeProvider());
            BlockerSnackbarService snackbars = new(new FakeTimeProvider());
            MainWindow window = new(shell, new UpdatesViewModel(connection, fake), new BlockerDialogService(),
                snackbars, navigator, new DiPageProvider(services.BuildServiceProvider()))
            {
                Width = width,
                Height = height,
            };
            window.Show();
            navigator.GoTo(AppPage.Dashboard);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            snackbars.Show("Allowlist", "Allowlist saved", NotificationSeverity.Success);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Control card = window.FindControl<SnackbarHost>("RootSnackbar")!.Children.Single();
            string[] names = sessionRunning ? ["Emergency exit", "Break-glass code"] : ["Start session"];
            List<(string, Rect)> found = [];
            foreach (Button button in window.GetVisualDescendants().OfType<Button>().Where(b => b.IsEffectivelyVisible))
            {
                string label = button.Content as string ?? AutomationProperties.GetName(button) ?? string.Empty;
                if (names.Contains(label) || label == "Add widgets")
                {
                    found.Add((label, BoundsIn(window, button)));
                }
            }

            return (BoundsIn(window, card), found);
        });

        Assert.True(actions.Count == (sessionRunning ? 3 : 2), string.Join(",", actions.Select(a => a.Name)));
        foreach ((string name, Rect bounds) in actions)
        {
            Assert.False(snackbar.Intersects(bounds), $"snackbar {snackbar} covers {name} {bounds}");
        }
    }

    private static Rect BoundsIn(Visual root, Control control) =>
        new(control.TranslatePoint(default, root) ?? default, control.Bounds.Size);
}
