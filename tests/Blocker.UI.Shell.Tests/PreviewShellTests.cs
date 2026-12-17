using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Blocker.UI.Views;
using Microsoft.Extensions.DependencyInjection;

namespace Blocker.UI.Shell.Tests;

public sealed class PreviewShellTests
{
    [Fact]
    public async Task Preview_shell_opens_on_the_session_dashboard()
    {
        IReadOnlyList<string> texts = await HeadlessShell.RunAsync(async () =>
        {
            using ServiceProvider services = new ServiceCollection().AddLogging().AddPreviewShell().BuildServiceProvider();
            MainWindow window = services.GetRequiredService<MainWindow>();
            window.Show();
            IReadOnlyList<string> shown = await ShownTextsAsync(window);
            window.Close();
            return shown;
        });

        Assert.Contains("Session", texts);
        Assert.Contains("Session setup", texts);
    }

    [Fact]
    public async Task Shell_view_runs_without_the_main_window()
    {
        IReadOnlyList<string> texts = await HeadlessShell.RunAsync(async () =>
        {
            using ServiceProvider services = new ServiceCollection().AddLogging().AddPreviewShell().BuildServiceProvider();
            ShellView view = services.GetRequiredService<ShellView>();
            Window phone = new() { Width = 412, Height = 915, Content = view };
            phone.Show();
            IReadOnlyList<string> shown = await ShownTextsAsync(view);
            phone.Close();
            return shown;
        });

        Assert.Contains("Session setup", texts);
    }

    [Fact]
    public async Task Ctrl_1_returns_to_the_session_page_after_searching_apps_and_opening_settings()
    {
        bool onDashboard = await HeadlessShell.RunAsync(async () =>
        {
            using ServiceProvider services = new ServiceCollection().AddLogging().AddPreviewShell().BuildServiceProvider();
            MainWindow window = services.GetRequiredService<MainWindow>();
            window.Show();
            await ShownTextsAsync(window);
            Press(window, PhysicalKey.Digit2);
            Press(window, PhysicalKey.F);
            window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            Press(window, PhysicalKey.Comma);
            bool settingsShown = Shows<SettingsPage>(window);
            Press(window, PhysicalKey.Digit1);
            bool dashboardShown = Shows<DashboardPage>(window) && !Shows<SettingsPage>(window);
            window.Close();
            return settingsShown && dashboardShown;
        });

        Assert.True(onDashboard);
    }

    private static void Press(Window window, PhysicalKey key)
    {
        window.KeyPressQwerty(key, RawInputModifiers.Control);
        Dispatcher.UIThread.RunJobs();
    }

    private static bool Shows<TPage>(Window window)
        where TPage : Control => window.GetVisualDescendants().OfType<TPage>().Any(page => page.IsEffectivelyVisible);

    private static async Task<IReadOnlyList<string>> ShownTextsAsync(Control root)
    {
        List<string> shown = [];
        Stopwatch deadline = Stopwatch.StartNew();
        while (!shown.Contains("Session setup") && deadline.Elapsed < TimeSpan.FromSeconds(10))
        {
            await Task.Yield();
            Dispatcher.UIThread.RunJobs();
            shown = [.. root.GetLogicalDescendants().OfType<TextBlock>().Select(t => t.Text ?? string.Empty)];
        }

        return shown;
    }
}
