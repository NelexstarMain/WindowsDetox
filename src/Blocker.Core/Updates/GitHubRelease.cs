using System.Text.Json.Serialization;

namespace Blocker.Core.Updates;

/// <summary>One file attached to a release.</summary>
/// <param name="Name">File name.</param>
/// <param name="Size">Size in bytes as GitHub reports it.</param>
/// <param name="BrowserDownloadUrl">Address the file is downloaded from.</param>
internal sealed record GitHubAsset(string Name, long Size, string BrowserDownloadUrl);

/// <summary>The members of GitHub's release object the updater reads; everything else in the answer is ignored.</summary>
/// <param name="TagName">Git tag of the release.</param>
/// <param name="Draft">Whether the release is an unpublished draft.</param>
/// <param name="Prerelease">Whether the release is marked as a prerelease.</param>
/// <param name="Body">Release notes (markdown); untrusted text.</param>
/// <param name="Assets">Attached files.</param>
internal sealed record GitHubRelease(string TagName, bool Draft, bool Prerelease, string? Body = null, IReadOnlyList<GitHubAsset>? Assets = null);

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Skip,
    MaxDepth = 16,
    RespectNullableAnnotations = true,
    RespectRequiredConstructorParameters = true)]
[JsonSerializable(typeof(GitHubRelease))]
internal sealed partial class GitHubJsonContext : JsonSerializerContext;
