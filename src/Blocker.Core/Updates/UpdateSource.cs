namespace Blocker.Core.Updates;

/// <summary>Where releases come from and the limits every download is held to.</summary>
internal static class UpdateSource
{
    public const string Owner = "NelexstarMain";
    public const string Repository = "WindowsDetox";
    public const string SetupAssetName = "WindowsDetox-Setup.exe";
    public const string ChecksumAssetName = SetupAssetName + ".sha256";
    public const string BuildChannelTag = "latest-build";
    public const string InstallerArguments = "--upgrade --quiet";
    public const long MaxSetupBytes = 600L * 1024 * 1024;
    public const int MaxChecksumBytes = 4096;
    public const int MaxReleaseJsonBytes = 1024 * 1024;
    public const int MaxNotesLength = 4000;
    public const int MaxRedirects = 5;
    public const int InstallerSessionActiveExitCode = 4;

    public static Uri LatestReleaseUrl { get; } = new($"https://api.github.com/repos/{Owner}/{Repository}/releases/latest");
}
