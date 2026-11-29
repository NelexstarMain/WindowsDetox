namespace Blocker.Core.Updates;

/// <summary>A running installer started for an update.</summary>
public interface IInstallerProcess : IDisposable
{
    /// <summary>Completes with the exit code when the installer ends.</summary>
    /// <param name="cancellationToken">Stops waiting; the installer keeps running.</param>
    /// <returns>The exit code.</returns>
    Task<int> WaitForExitAsync(CancellationToken cancellationToken);
}

/// <summary>Starts the downloaded installer detached from the service, with administrator rights (the service is SYSTEM).</summary>
public interface IInstallerLauncher
{
    /// <summary>Starts <paramref name="executablePath"/> without a window and without a shell.</summary>
    /// <param name="executablePath">The verified installer.</param>
    /// <param name="arguments">Its command line.</param>
    /// <returns>The running installer.</returns>
    IInstallerProcess Start(string executablePath, string arguments);
}

/// <summary>What the service needs to check for, download and start updates.</summary>
public sealed record UpdatePorts
{
    /// <summary>Gets the HTTP client used for GitHub; its handler must not follow redirects (every hop is validated by the updater).</summary>
    public required HttpClient Http { get; init; }

    /// <summary>Gets the launcher of the verified installer.</summary>
    public required IInstallerLauncher Launcher { get; init; }

    /// <summary>Gets the version of the running service; only major, minor and patch are used.</summary>
    public required Version CurrentVersion { get; init; }
}
