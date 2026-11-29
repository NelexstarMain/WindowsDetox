using System.Diagnostics;
using Blocker.Core.Updates;

namespace Blocker.Service;

/// <summary>Starts the verified installer as a process of its own: no shell, no window, and it keeps running when the service that started it stops.</summary>
internal sealed class ProcessInstallerLauncher : IInstallerLauncher
{
    /// <inheritdoc />
    public IInstallerProcess Start(string executablePath, string arguments)
    {
        var info = new ProcessStartInfo(executablePath, arguments)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = Path.GetDirectoryName(executablePath) ?? string.Empty,
        };
        Process process = Process.Start(info) ?? throw new InvalidOperationException("The installer did not start.");
        return new RunningInstaller(process);
    }

    private sealed class RunningInstaller(Process process) : IInstallerProcess
    {
        public async Task<int> WaitForExitAsync(CancellationToken cancellationToken)
        {
            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
            return process.ExitCode;
        }

        public void Dispose() => process.Dispose();
    }
}
