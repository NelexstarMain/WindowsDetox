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
            List<string> shown = [];
            Stopwatch deadline = Stopwatch.StartNew();
            while (!shown.Contains("Session setup") && deadline.Elapsed < TimeSpan.FromSeconds(10))
            {
                await Task.Yield();
                Dispatcher.UIThread.RunJobs();
                shown = [.. window.GetLogicalDescendants().OfType<TextBlock>().Select(t => t.Text ?? string.Empty)];
            }

            window.Close();
            return shown;
        });

        Assert.Contains("Session", texts);
        Assert.Contains("Session setup", texts);
    }
}
