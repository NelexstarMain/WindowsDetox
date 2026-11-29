namespace Blocker.Setup;

/// <summary>
/// The file an upgrade leaves in <c>{ProgramData}\WindowsDetox\updates</c> before it stops the services, holding the version being installed.
/// The service reads it at its next start (see <c>UpgradeMarker</c> in <c>Blocker.Core</c>) to tell a finished upgrade from an interrupted one.
/// </summary>
internal static class UpgradeMarker
{
    public const string FileName = "upgrade-pending.txt";

    public static string Format(string version) => version + "\n";
}
