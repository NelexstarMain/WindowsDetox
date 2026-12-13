using Avalonia;
using Avalonia.Headless;
using Avalonia.Threading;

namespace Blocker.UI.Render;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        RunOptions options;
        try
        {
            options = RunOptions.Parse(args);
        }
        catch (ArgumentException ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 2;
        }

        _ = AppBuilder.Configure<RenderApp>()
            .UseSkia()
            .WithInterFont()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
            .SetupWithoutStarting();

        int exitCode = 0;
        using CancellationTokenSource finished = new();
        _ = Dispatcher.UIThread.InvokeAsync(async () =>
        {
            try
            {
                exitCode = await new ScenarioRunner(options).RunAsync(Console.WriteLine) == 0 ? 0 : 1;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex);
                exitCode = 1;
            }
            finally
            {
                finished.Cancel();
            }
        });
        Dispatcher.UIThread.MainLoop(finished.Token);
        return exitCode;
    }
}
