using Avalonia;
using Avalonia.Controls;

namespace Blocker.UI;

/// <summary>Process entry point.</summary>
internal static class Program
{
    /// <summary>Starts the application with the classic desktop lifetime; the app decides when to shut down.</summary>
    /// <param name="args">Command-line arguments.</param>
    /// <returns>The process exit code.</returns>
    [STAThread]
    public static int Main(string[] args) =>
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args, ShutdownMode.OnExplicitShutdown);

    /// <summary>Configures Avalonia for <see cref="App"/>; also used by tools that host the real UI.</summary>
    /// <returns>The builder.</returns>
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UsePlatformDetect().WithInterFont().LogToTrace();
}
