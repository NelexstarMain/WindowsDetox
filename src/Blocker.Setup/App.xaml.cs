using System.ComponentModel;
using System.Windows;

namespace Blocker.Setup;

/// <summary>
/// Installer entry point. With the embedded payload it installs; the copy in the install directory uninstalls.
/// <c>--quiet</c> runs without a window and reports through the exit code (0 success, 1 failure, 3 files pending a restart after an uninstall,
/// 4 a detox session is running so nothing was changed). <c>--upgrade</c> asks for an in-place upgrade of an existing installation and fails when
/// there is none; without it an existing installation is upgraded all the same. The quiet run's progress goes to the console and to
/// <c>{ProgramData}\WindowsDetox\logs\setup.log</c>, because the service starts it without anyone watching.
/// </summary>
internal sealed partial class App : Application
{
    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        bool uninstall = !SetupEngine.HasPayload || e.Args.Any(a => string.Equals(a, "--uninstall", StringComparison.OrdinalIgnoreCase));
        if (uninstall && SetupEngine.TryRelocateUninstaller(e.Args))
        {
            Shutdown(0); // the copy in %TEMP% continues, so every file in the install directory can be deleted
            return;
        }

        if (!e.Args.Any(a => string.Equals(a, "--quiet", StringComparison.OrdinalIgnoreCase)))
        {
            MainWindow = new MainWindow(uninstall);
            MainWindow.Show();
            return;
        }

        var engine = new SetupEngine(new Progress<string>(SetupLog.Write));
        try
        {
            if (e.Args.Any(a => string.Equals(a, "--upgrade", StringComparison.OrdinalIgnoreCase)) && !SetupEngine.IsInstalled)
            {
                throw new SetupException("There is no installation to upgrade.");
            }

            int code = uninstall ? (await engine.UninstallAsync(CancellationToken.None) ? 3 : 0) : await InstallAsync(engine);
            Shutdown(code);
        }
        catch (Exception ex) when (ex is SetupException or IOException or UnauthorizedAccessException or Win32Exception or InvalidOperationException)
        {
            SetupLog.Write(ex.Message);
            Shutdown(ex is SetupException setup ? setup.ExitCode : 1);
        }
    }

    private static async Task<int> InstallAsync(SetupEngine engine)
    {
        await engine.InstallAsync(CancellationToken.None);
        return 0;
    }
}
