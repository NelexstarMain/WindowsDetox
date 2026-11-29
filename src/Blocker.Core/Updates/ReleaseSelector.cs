using System.Text;

namespace Blocker.Core.Updates;

/// <summary>An installer file of a release with the address it is downloaded from.</summary>
/// <param name="Name">File name.</param>
/// <param name="Url">Validated download address.</param>
/// <param name="Size">Announced size in bytes.</param>
internal sealed record UpdateAsset(string Name, Uri Url, long Size);

/// <summary>A release worth installing: newer than the running version, with its installer and checksum.</summary>
/// <param name="Version">The release version.</param>
/// <param name="Tag">Git tag of the release.</param>
/// <param name="Notes">Release notes as plain text, control characters removed and length capped.</param>
/// <param name="Setup">The installer.</param>
/// <param name="Checksum">The SHA-256 file of the installer.</param>
internal sealed record UpdateOffer(ReleaseVersion Version, string Tag, string Notes, UpdateAsset Setup, UpdateAsset Checksum);

internal enum ReleaseSkip
{
    None,
    BuildChannel,
    Draft,
    Prerelease,
    UnreadableTag,
    NotNewer,
    MissingAssets,
    UntrustedAssetUrl,
    ImplausibleSize,
}

internal sealed record ReleaseDecision(UpdateOffer? Offer, ReleaseSkip Skip);

internal static class ReleaseSelector
{
    public static ReleaseDecision Select(GitHubRelease release, ReleaseVersion current)
    {
        ArgumentNullException.ThrowIfNull(release);
        if (string.Equals(release.TagName, UpdateSource.BuildChannelTag, StringComparison.Ordinal))
        {
            return Skipped(ReleaseSkip.BuildChannel);
        }

        if (release.Draft)
        {
            return Skipped(ReleaseSkip.Draft);
        }

        if (release.Prerelease)
        {
            return Skipped(ReleaseSkip.Prerelease);
        }

        if (!ReleaseVersion.TryParse(release.TagName, out ReleaseVersion version))
        {
            return Skipped(ReleaseSkip.UnreadableTag);
        }

        if (version.CompareTo(current) <= 0)
        {
            return Skipped(ReleaseSkip.NotNewer);
        }

        GitHubAsset? setup = Find(release, UpdateSource.SetupAssetName);
        GitHubAsset? checksum = Find(release, UpdateSource.ChecksumAssetName);
        if (setup is null || checksum is null)
        {
            return Skipped(ReleaseSkip.MissingAssets);
        }

        if (!TryTrust(release.TagName, setup, out Uri? setupUrl) || !TryTrust(release.TagName, checksum, out Uri? checksumUrl))
        {
            return Skipped(ReleaseSkip.UntrustedAssetUrl);
        }

        if (setup.Size is <= 0 or > UpdateSource.MaxSetupBytes)
        {
            return Skipped(ReleaseSkip.ImplausibleSize);
        }

        var offer = new UpdateOffer(
            version,
            release.TagName,
            Sanitize(release.Body),
            new UpdateAsset(setup.Name, setupUrl, setup.Size),
            new UpdateAsset(checksum.Name, checksumUrl, checksum.Size));
        return new ReleaseDecision(offer, ReleaseSkip.None);
    }

    private static ReleaseDecision Skipped(ReleaseSkip reason) => new(null, reason);

    private static GitHubAsset? Find(GitHubRelease release, string name) =>
        release.Assets?.FirstOrDefault(a => string.Equals(a.Name, name, StringComparison.Ordinal));

    private static bool TryTrust(string tag, GitHubAsset asset, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out Uri? url) =>
        Uri.TryCreate(asset.BrowserDownloadUrl, UriKind.Absolute, out url) && UpdateUrlPolicy.IsReleaseAsset(url, tag, asset.Name);

    private static string Sanitize(string? notes)
    {
        if (string.IsNullOrEmpty(notes))
        {
            return string.Empty;
        }

        var text = new StringBuilder(Math.Min(notes.Length, UpdateSource.MaxNotesLength));
        foreach (char c in notes)
        {
            if (text.Length == UpdateSource.MaxNotesLength)
            {
                break;
            }

            if (c == '\n' || !char.IsControl(c))
            {
                _ = text.Append(c);
            }
        }

        if (text.Length > 0 && char.IsHighSurrogate(text[^1]))
        {
            text.Length--;
        }

        return text.ToString();
    }
}
