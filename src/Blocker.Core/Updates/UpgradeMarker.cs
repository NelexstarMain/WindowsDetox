namespace Blocker.Core.Updates;

/// <summary>
/// The file the installer leaves in the updates directory when an upgrade starts, holding the version it installs. The service reads it at
/// start: a running version at least that new means the upgrade finished, an older one means it did not. <c>Blocker.Setup</c> writes it.
/// </summary>
internal static class UpgradeMarker
{
    public const string FileName = "upgrade-pending.txt";

    public static bool TryParse(string text, out ReleaseVersion version)
    {
        string[] lines = text.TrimStart('﻿').Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        version = default;
        return lines.Length == 1 && ReleaseVersion.TryParse(lines[0], out version);
    }
}
