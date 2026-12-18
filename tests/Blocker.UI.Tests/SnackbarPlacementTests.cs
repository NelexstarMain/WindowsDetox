using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Blocker.Contracts;
using Blocker.UI.Controls.Services;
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

    private static Rect BoundsIn(Visual root, Control control) =>
        new(control.TranslatePoint(default, root) ?? default, control.Bounds.Size);
}
