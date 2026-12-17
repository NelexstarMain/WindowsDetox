using System.Diagnostics;
using Avalonia.Controls;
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
    public async Task Shell_content_runs_as_a_single_view_without_its_window()
    {
        IReadOnlyList<string> texts = await HeadlessShell.RunAsync(async () =>
        {
            using ServiceProvider services = new ServiceCollection().AddLogging().AddPreviewShell().BuildServiceProvider();
            Control view = services.GetRequiredService<MainWindow>().DetachContent();
            Window phone = new() { Width = 412, Height = 915, Content = view };
            phone.Show();
            IReadOnlyList<string> shown = await ShownTextsAsync(view);
            phone.Close();
            return shown;
        });

        Assert.Contains("Session setup", texts);
    }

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
