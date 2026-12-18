using Avalonia;
using Avalonia.Threading;
using Blocker.UI.Render.Explore;

namespace Blocker.UI.Render;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        RunOptions options;
        ExploreCommandOptions? explore = null;
        try
        {
            if (ExploreCommandOptions.IsExplore(args))
            {
                explore = ExploreCommandOptions.Parse(args);
            }

            options = explore is null ? RunOptions.Parse(args) : RunOptions.Parse([]);
        }
        catch (ArgumentException ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 2;
        }

        _ = RenderApp.BuildAvaloniaApp().SetupWithoutStarting();

        int exitCode = 0;
        using CancellationTokenSource finished = new();
        _ = Dispatcher.UIThread.InvokeAsync(async () =>
        {
            try
            {
                exitCode = explore is null
                    ? await new ScenarioRunner(options).RunAsync(Console.WriteLine) == 0 ? 0 : 1
                    : await ExploreCommand.RunAsync(explore, Console.WriteLine) == 0 ? 0 : 1;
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
