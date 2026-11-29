using System.Collections.Frozen;

namespace Blocker.Core.Updates;

/// <summary>Which addresses the updater may talk to: GitHub over HTTPS and nothing else, on every hop of a redirect.</summary>
internal static class UpdateUrlPolicy
{
    private const string GitHubHost = "github.com";

    private static readonly FrozenSet<string> DownloadHosts = new[] { GitHubHost, "objects.githubusercontent.com", "release-assets.githubusercontent.com" }
        .ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    public static bool IsAllowedDownloadHop(Uri url) => IsPlainHttps(url) && DownloadHosts.Contains(url.Host);

    public static bool IsReleaseAsset(Uri url, string tag, string assetName) =>
        IsPlainHttps(url)
        && string.Equals(url.Host, GitHubHost, StringComparison.OrdinalIgnoreCase)
        && url.Query.Length == 0
        && url.Fragment.Length == 0
        && string.Equals(url.AbsolutePath, $"/{UpdateSource.Owner}/{UpdateSource.Repository}/releases/download/{tag}/{assetName}", StringComparison.Ordinal);

    private static bool IsPlainHttps(Uri url) =>
        url.IsAbsoluteUri && url.Scheme == Uri.UriSchemeHttps && url.IsDefaultPort && url.UserInfo.Length == 0;
}
