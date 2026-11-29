using System.Net;
using System.Net.Http.Headers;
using Blocker.Core.Updates;

namespace Blocker.Core.Tests.Updates;

public sealed class GitHubReleaseClientTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);

    private readonly StubHttpHandler _http = new();
    private readonly GitHubReleaseClient _client;

    public GitHubReleaseClientTests() => _client = new GitHubReleaseClient(new HttpClient(_http), "1.5.5");

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_latest_release_is_requested_from_the_repository_api_with_the_required_headers()
    {
        _http.Respond = _ => StubHttpHandler.Json(ReleaseJson.Serialize(ReleaseJson.Release()), "\"abc\"");

        _ = await _client.FetchLatestAsync(null, Now, Ct);

        HttpRequestMessage request = Assert.Single(_http.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal("https://api.github.com/repos/NelexstarMain/WindowsDetox/releases/latest", request.RequestUri!.AbsoluteUri);
        Assert.Contains(request.Headers.Accept, h => h.MediaType == "application/vnd.github+json");
        Assert.Equal("2022-11-28", Assert.Single(request.Headers.GetValues("X-GitHub-Api-Version")));
        Assert.Equal("WindowsDetox-Updater/1.5.5", request.Headers.UserAgent.ToString());
        Assert.Null(request.Headers.IfNoneMatch.FirstOrDefault());
        Assert.Null(request.Headers.Authorization);
    }

    [Fact]
    public async Task A_stored_etag_is_sent_back_as_if_none_match()
    {
        _http.Respond = _ => new HttpResponseMessage(HttpStatusCode.NotModified);

        _ = await _client.FetchLatestAsync("\"abc\"", Now, Ct);

        Assert.Equal("\"abc\"", Assert.Single(_http.Requests).Headers.IfNoneMatch.Single().ToString());
    }

    [Fact]
    public async Task A_200_response_yields_the_release_and_its_etag()
    {
        _http.Respond = _ => StubHttpHandler.Json(ReleaseJson.Serialize(ReleaseJson.Release("v1.6.0", body: "Notes")), "\"v1\"");

        LatestReleaseResult result = await _client.FetchLatestAsync(null, Now, Ct);

        Assert.Equal(LatestReleaseKind.Release, result.Kind);
        Assert.Equal("\"v1\"", result.ETag);
        GitHubRelease release = Assert.IsType<GitHubRelease>(result.Release);
        Assert.Equal("v1.6.0", release.TagName);
        Assert.Equal("Notes", release.Body);
        Assert.Equal([UpdateSource.SetupAssetName, UpdateSource.ChecksumAssetName], release.Assets!.Select(a => a.Name));
        Assert.Equal(1024, release.Assets![0].Size);
    }

    [Fact]
    public async Task A_304_response_means_nothing_changed()
    {
        _http.Respond = _ => new HttpResponseMessage(HttpStatusCode.NotModified);

        Assert.Equal(LatestReleaseKind.NotModified, (await _client.FetchLatestAsync("\"abc\"", Now, Ct)).Kind);
    }

    [Fact]
    public async Task A_404_response_means_there_is_no_published_release()
    {
        _http.Respond = _ => new HttpResponseMessage(HttpStatusCode.NotFound);

        Assert.Equal(LatestReleaseKind.NoRelease, (await _client.FetchLatestAsync(null, Now, Ct)).Kind);
    }

    [Fact]
    public async Task An_exhausted_rate_limit_postpones_until_its_reset_time()
    {
        DateTimeOffset reset = Now.AddMinutes(37);
        _http.Respond = _ => StubHttpHandler.WithHeader(
            StubHttpHandler.WithHeader(new HttpResponseMessage(HttpStatusCode.Forbidden), "x-ratelimit-remaining", "0"),
            "x-ratelimit-reset",
            reset.ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture));

        LatestReleaseResult result = await _client.FetchLatestAsync(null, Now, Ct);

        Assert.Equal(LatestReleaseKind.RateLimited, result.Kind);
        Assert.Equal(reset, result.RetryAt);
    }

    [Fact]
    public async Task A_retry_after_header_postpones_by_that_many_seconds()
    {
        _http.Respond = _ => StubHttpHandler.WithHeader(new HttpResponseMessage((HttpStatusCode)429), "Retry-After", "7200");

        LatestReleaseResult result = await _client.FetchLatestAsync(null, Now, Ct);

        Assert.Equal(LatestReleaseKind.RateLimited, result.Kind);
        Assert.Equal(Now.AddSeconds(7200), result.RetryAt);
    }

    [Fact]
    public async Task A_rate_limit_without_a_usable_time_waits_an_hour()
    {
        _http.Respond = _ => new HttpResponseMessage((HttpStatusCode)429);

        Assert.Equal(Now.AddHours(1), (await _client.FetchLatestAsync(null, Now, Ct)).RetryAt);
    }

    [Fact]
    public async Task A_postponement_is_never_shorter_than_a_minute_or_longer_than_a_day()
    {
        _http.Respond = _ => StubHttpHandler.WithHeader(new HttpResponseMessage((HttpStatusCode)429), "Retry-After", "1");
        Assert.Equal(Now.AddMinutes(1), (await _client.FetchLatestAsync(null, Now, Ct)).RetryAt);

        _http.Respond = _ => StubHttpHandler.WithHeader(new HttpResponseMessage((HttpStatusCode)429), "Retry-After", "99999999");
        Assert.Equal(Now.AddDays(1), (await _client.FetchLatestAsync(null, Now, Ct)).RetryAt);
    }

    [Fact]
    public async Task A_403_that_is_not_a_rate_limit_is_a_plain_failure()
    {
        _http.Respond = _ => StubHttpHandler.WithHeader(new HttpResponseMessage(HttpStatusCode.Forbidden), "x-ratelimit-remaining", "42");

        Assert.Equal(LatestReleaseKind.Failed, (await _client.FetchLatestAsync(null, Now, Ct)).Kind);
    }

    [Fact]
    public async Task A_server_error_is_a_failure_with_a_readable_message()
    {
        _http.Respond = _ => new HttpResponseMessage(HttpStatusCode.BadGateway);

        LatestReleaseResult result = await _client.FetchLatestAsync(null, Now, Ct);

        Assert.Equal(LatestReleaseKind.Failed, result.Kind);
        Assert.Contains("502", result.Error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_unreachable_network_is_a_failure_not_an_exception()
    {
        _http.Respond = _ => throw new HttpRequestException("no route");

        LatestReleaseResult result = await _client.FetchLatestAsync(null, Now, Ct);

        Assert.Equal(LatestReleaseKind.Failed, result.Kind);
        Assert.Equal("Could not reach GitHub.", result.Error);
    }

    [Fact]
    public async Task Malformed_json_is_a_failure()
    {
        _http.Respond = _ => StubHttpHandler.Json("{ not json");

        Assert.Equal(LatestReleaseKind.Failed, (await _client.FetchLatestAsync(null, Now, Ct)).Kind);
    }

    [Fact]
    public async Task A_response_over_the_size_cap_is_a_failure()
    {
        _http.Respond = _ => StubHttpHandler.Json("{\"tag_name\":\"v1.6.0\",\"body\":\"" + new string('x', UpdateSource.MaxReleaseJsonBytes) + "\"}");

        LatestReleaseResult result = await _client.FetchLatestAsync(null, Now, Ct);

        Assert.Equal(LatestReleaseKind.Failed, result.Kind);
        Assert.Contains("too large", result.Error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_cancellation_of_the_caller_is_not_swallowed()
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        _http.Respond = _ => throw new OperationCanceledException(cts.Token);

        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await _client.FetchLatestAsync(null, Now, cts.Token));
    }

    [Fact]
    public async Task A_download_follows_github_redirects_and_returns_the_byte_count()
    {
        byte[] content = [.. Enumerable.Range(0, 200).Select(static i => (byte)i)];
        _http.Respond = request => request.RequestUri!.Host switch
        {
            "github.com" => StubHttpHandler.Redirect("https://release-assets.githubusercontent.com/x/y?sig=1"),
            "release-assets.githubusercontent.com" => StubHttpHandler.Bytes(content),
            _ => new HttpResponseMessage(HttpStatusCode.NotFound),
        };
        using var destination = new MemoryStream();

        long written = await _client.DownloadAsync(new Uri(ReleaseJson.Url("v1.6.0", "WindowsDetox-Setup.exe")), destination, 1024, Ct);

        Assert.Equal(200, written);
        Assert.Equal(content, destination.ToArray());
        Assert.All(_http.Requests, r => Assert.Null(r.Headers.Authorization));
    }

    [Fact]
    public async Task A_redirect_to_another_host_is_refused_before_it_is_followed()
    {
        _http.Respond = _ => StubHttpHandler.Redirect("https://evil.example/payload.exe");
        using var destination = new MemoryStream();

        UpdateException ex = await Assert.ThrowsAsync<UpdateException>(async () =>
            await _client.DownloadAsync(new Uri(ReleaseJson.Url("v1.6.0", "WindowsDetox-Setup.exe")), destination, 1024, Ct));

        Assert.Contains("untrusted", ex.Message, StringComparison.Ordinal);
        Assert.Equal(0, _http.Count("evil.example"));
        Assert.Equal(0, destination.Length);
    }

    [Fact]
    public async Task A_redirect_to_plain_http_is_refused()
    {
        _http.Respond = _ => StubHttpHandler.Redirect("http://objects.githubusercontent.com/x");
        using var destination = new MemoryStream();

        _ = await Assert.ThrowsAsync<UpdateException>(async () =>
            await _client.DownloadAsync(new Uri(ReleaseJson.Url("v1.6.0", "WindowsDetox-Setup.exe")), destination, 1024, Ct));
    }

    [Fact]
    public async Task A_redirect_loop_is_cut_off()
    {
        _http.Respond = _ => StubHttpHandler.Redirect("https://github.com/again");
        using var destination = new MemoryStream();

        _ = await Assert.ThrowsAsync<UpdateException>(async () =>
            await _client.DownloadAsync(new Uri(ReleaseJson.Url("v1.6.0", "WindowsDetox-Setup.exe")), destination, 1024, Ct));
        Assert.Equal(UpdateSource.MaxRedirects + 1, _http.Requests.Count);
    }

    [Fact]
    public async Task A_download_whose_start_url_is_not_a_github_host_is_refused_without_a_request()
    {
        using var destination = new MemoryStream();

        _ = await Assert.ThrowsAsync<UpdateException>(async () =>
            await _client.DownloadAsync(new Uri("https://evil.example/a.exe"), destination, 1024, Ct));
        Assert.Empty(_http.Requests);
    }

    [Fact]
    public async Task A_declared_length_over_the_cap_is_refused_without_reading_the_body()
    {
        _http.Respond = _ => StubHttpHandler.Bytes(new byte[2048]);
        using var destination = new MemoryStream();

        UpdateException ex = await Assert.ThrowsAsync<UpdateException>(async () =>
            await _client.DownloadAsync(new Uri(ReleaseJson.Url("v1.6.0", "WindowsDetox-Setup.exe")), destination, 1024, Ct));

        Assert.Contains("larger", ex.Message, StringComparison.Ordinal);
        Assert.Equal(0, destination.Length);
    }

    [Fact]
    public async Task A_body_that_outgrows_the_cap_without_a_declared_length_is_cut_off()
    {
        _http.Respond = _ =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new UnknownLengthStream(new byte[4096])) };
            response.Content.Headers.ContentLength = null;
            return response;
        };
        using var destination = new MemoryStream();

        _ = await Assert.ThrowsAsync<UpdateException>(async () =>
            await _client.DownloadAsync(new Uri(ReleaseJson.Url("v1.6.0", "WindowsDetox-Setup.exe")), destination, 1024, Ct));
        Assert.True(destination.Length <= 1024);
    }

    [Fact]
    public async Task A_download_that_times_out_is_a_failure_while_the_callers_cancellation_still_propagates()
    {
        _http.Respond = _ => throw new TaskCanceledException("timed out");
        using var destination = new MemoryStream();

        UpdateException ex = await Assert.ThrowsAsync<UpdateException>(async () =>
            await _client.DownloadAsync(new Uri(ReleaseJson.Url("v1.6.0", "WindowsDetox-Setup.exe")), destination, 1024, Ct));
        Assert.Contains("too long", ex.Message, StringComparison.Ordinal);

        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await _client.DownloadAsync(new Uri(ReleaseJson.Url("v1.6.0", "WindowsDetox-Setup.exe")), destination, 1024, cts.Token));
    }

    [Fact]
    public async Task A_non_200_download_is_a_failure()
    {
        _http.Respond = _ => new HttpResponseMessage(HttpStatusCode.NotFound);
        using var destination = new MemoryStream();

        UpdateException ex = await Assert.ThrowsAsync<UpdateException>(async () =>
            await _client.DownloadAsync(new Uri(ReleaseJson.Url("v1.6.0", "WindowsDetox-Setup.exe")), destination, 1024, Ct));

        Assert.Contains("404", ex.Message, StringComparison.Ordinal);
    }

    private sealed class UnknownLengthStream(byte[] content) : Stream
    {
        private readonly MemoryStream _inner = new(content);

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count) => _inner.Read(buffer, offset, Math.Min(count, 512));

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
