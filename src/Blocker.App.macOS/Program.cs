using Avalonia;
using Blocker.UI;

namespace Blocker.App.MacOS;

/// <summary>Process entry point of the macOS head.</summary>
internal static class Program
{
    /// <summary>Starts the shared shell with the classic desktop lifetime.</summary>
    /// <param name="args">Command-line arguments.</param>
    /// <returns>The process exit code.</returns>
    [STAThread]
    public static int Main(string[] args) => BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);

    /// <summary>Configures Avalonia for the shared <see cref="HeadApp"/>.</summary>
    /// <returns>The builder.</returns>
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<HeadApp>().UsePlatformDetect().WithInterFont().LogToTrace();
}
