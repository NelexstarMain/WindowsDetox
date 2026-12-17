using Avalonia;
using Avalonia.Controls;

namespace Blocker.Stub;

/// <summary>Process entry of the block screen.</summary>
internal static class Program
{
    [STAThread]
    private static int Main(string[] args) =>
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args, ShutdownMode.OnMainWindowClose);

    /// <summary>Builds the application; also used by design-time and render tooling.</summary>
    /// <returns>The configured builder.</returns>
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UsePlatformDetect().WithInterFont().LogToTrace();
}
