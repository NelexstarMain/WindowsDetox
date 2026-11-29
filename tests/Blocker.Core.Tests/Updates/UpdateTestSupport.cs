using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Blocker.Core.Updates;

namespace Blocker.Core.Tests.Updates;

internal sealed class StubHttpHandler : HttpMessageHandler
{
    private readonly Lock _gate = new();
    private readonly List<HttpRequestMessage> _requests = [];

    public Func<HttpRequestMessage, HttpResponseMessage> Respond { get; set; } = static _ => new HttpResponseMessage(HttpStatusCode.NotFound);

    public IReadOnlyList<HttpRequestMessage> Requests
    {
        get
        {
            lock (_gate)
            {
                return [.. _requests];
            }
        }
    }

    public int Count(string host) => Requests.Count(r => r.RequestUri!.Host == host);

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            _requests.Add(request);
        }

        return Task.FromResult(Respond(request));
    }

    public static HttpResponseMessage Bytes(byte[] content, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new ByteArrayContent(content) };

    public static HttpResponseMessage Text(string content, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(content, Encoding.UTF8) };

    public static HttpResponseMessage Redirect(string location, HttpStatusCode status = HttpStatusCode.Found)
    {
        var response = new HttpResponseMessage(status);
        response.Headers.Location = new Uri(location, UriKind.RelativeOrAbsolute);
        return response;
    }

    public static HttpResponseMessage WithHeader(HttpResponseMessage response, string name, string value)
    {
        _ = response.Headers.TryAddWithoutValidation(name, value);
        return response;
    }

    public static HttpResponseMessage Json(string json, string? etag = null)
    {
        HttpResponseMessage response = Text(json);
        response.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        if (etag is not null)
        {
            response.Headers.ETag = new EntityTagHeaderValue(etag);
        }

        return response;
    }
}

internal sealed class FakeInstallerProcess(TaskCompletionSource<int> exit) : IInstallerProcess
{
    public Task<int> WaitForExitAsync(CancellationToken cancellationToken) => exit.Task.WaitAsync(cancellationToken);

    public void Dispose()
    {
    }
}

internal sealed class FakeInstallerLauncher : IInstallerLauncher
{
    private readonly TaskCompletionSource<int> _exit = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public List<(string Path, string Arguments)> Started { get; } = [];

    public Action<string>? OnStart { get; set; }

    public Exception? Failure { get; set; }

    public void Exit(int code) => _exit.TrySetResult(code);

    public IInstallerProcess Start(string executablePath, string arguments)
    {
        if (Failure is { } failure)
        {
            throw failure;
        }

        OnStart?.Invoke(executablePath);
        Started.Add((executablePath, arguments));
        return new FakeInstallerProcess(_exit);
    }
}

internal static class ReleaseJson
{
    public const string Repo = "NelexstarMain/WindowsDetox";

    public static string Url(string tag, string asset) => $"https://github.com/{Repo}/releases/download/{tag}/{asset}";

    public static GitHubRelease Release(
        string tag = "v1.6.0",
        bool draft = false,
        bool prerelease = false,
        string? body = "Fixes.",
        bool includeSetup = true,
        bool includeChecksum = true,
        long setupSize = 1024,
        string? setupUrl = null,
        string? checksumUrl = null)
    {
        List<GitHubAsset> assets = [];
        if (includeSetup)
        {
            assets.Add(new GitHubAsset(UpdateSource.SetupAssetName, setupSize, setupUrl ?? Url(tag, UpdateSource.SetupAssetName)));
        }

        if (includeChecksum)
        {
            assets.Add(new GitHubAsset(UpdateSource.ChecksumAssetName, 100, checksumUrl ?? Url(tag, UpdateSource.ChecksumAssetName)));
        }

        return new GitHubRelease(tag, draft, prerelease, body, assets);
    }

    public static HttpResponseMessage Serve(HttpRequestMessage request, GitHubRelease release, byte[] installer, string? checksumLine = null)
    {
        Uri url = request.RequestUri!;
        if (url.Host == "api.github.com")
        {
            return request.Headers.IfNoneMatch.Any(t => t.Tag == "\"e1\"")
                ? new HttpResponseMessage(HttpStatusCode.NotModified)
                : StubHttpHandler.Json(Serialize(release), "\"e1\"");
        }

        return url.AbsolutePath.EndsWith(".sha256", StringComparison.Ordinal)
            ? StubHttpHandler.Text(checksumLine ?? $"{Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(installer))}  {UpdateSource.SetupAssetName}\n")
            : StubHttpHandler.Bytes(installer);
    }

    public static string Serialize(GitHubRelease release) => JsonSerializer.Serialize(
        new
        {
            tag_name = release.TagName,
            draft = release.Draft,
            prerelease = release.Prerelease,
            body = release.Body,
            html_url = "https://github.com/ignored",
            assets = release.Assets!.Select(a => new { name = a.Name, size = a.Size, browser_download_url = a.BrowserDownloadUrl, content_type = "application/octet-stream" }),
        });
}
