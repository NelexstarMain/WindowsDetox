namespace Blocker.Setup;

/// <summary>A setup failure with a message meant for the user; <see cref="ExitCode"/> is what a <c>--quiet</c> run exits with.</summary>
internal sealed class SetupException(string message, int exitCode = 1) : Exception(message)
{
    /// <summary>Gets the process exit code of a quiet run that ends with this failure.</summary>
    public int ExitCode { get; } = exitCode;
}

/// <summary>
/// Reads the exit code of <c>Blocker.Service.exe --prepare-upgrade</c>. Unlike <c>--uninstall</c> it removes nothing, so a failure leaves the
/// installation as it was. Exit code 2 (unknown argument) means the installed service predates the command.
/// </summary>
internal static class ServiceUpgradeCheck
{
    public const int SessionActiveExitCode = 4;

    private const int UnknownArguments = 2;
    private const int SessionActive = 3;

    public static bool IsLegacyService(int exitCode) => exitCode == UnknownArguments;

    /// <exception cref="SetupException">The exit code is not 0.</exception>
    public static void EnsureSucceeded(int exitCode)
    {
        switch (exitCode)
        {
            case 0:
                return;
            case SessionActive:
                throw new SetupException("A detox session is running. Update after it ends.", SessionActiveExitCode);
            default:
                throw new SetupException(
                    $"Preparing the update failed (code {exitCode}). Nothing was changed. Restart Windows and try again.");
        }
    }
}

/// <summary>
/// Reads the exit code of <c>Blocker.Service.exe --uninstall</c> (see <c>ExitCodes</c> in <c>src/Blocker.Service/ServiceCommands.cs</c>).
/// Everything but 0 means the services or the system changes are still there, so deleting the files, the data directory (which holds the id
/// that marks our changes) and the uninstall entry would strand them: the check must stop Setup before anything is removed.
/// </summary>
internal static class ServiceUninstallCheck
{
    private const int SessionActive = 3;
    private const int Incomplete = 4;

    /// <exception cref="SetupException">The exit code is not 0.</exception>
    public static void EnsureSucceeded(int exitCode, string sessionActiveMessage, string incompleteMessage)
    {
        switch (exitCode)
        {
            case 0:
                return;
            case SessionActive:
                throw new SetupException(sessionActiveMessage);
            case Incomplete:
                throw new SetupException(incompleteMessage);
            default:
                throw new SetupException(
                    $"Removing the installed services failed (code {exitCode}). Nothing was removed. Restart Windows, or run \"Blocker.Service.exe --recover\" as an administrator, then try again.");
        }
    }
}
