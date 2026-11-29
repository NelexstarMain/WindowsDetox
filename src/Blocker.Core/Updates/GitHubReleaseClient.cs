using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

namespace Blocker.Core.Updates;

internal enum LatestReleaseKind
{
    Release,
    NotModified,
    NoRelease,
    RateLimited,
    Failed,
}

internal sealed record LatestReleaseResult(
    LatestReleaseKind Kind,
    GitHubRelease? Release = null,
    string? ETag = null,
    DateTimeOffset? RetryAt = null,
    string? Error = null);

/// <summary>
/// Talks to GitHub without credentials: asks for the latest release (conditional on an ETag, so an unchanged answer costs no rate limit) and
/// downloads release files, following redirects by hand so that every hop is checked against <see cref="UpdateUrlPolicy"/>.
/// </summary>
/// <param name="http">Client whose handler must not follow redirects on its own.</param>
/// <param name="version">Running version, sent in the <c>User-Agent</c> header (GitHub requires one).</param>
internal sealed class GitHubReleaseClient(HttpClient http, string version)
{
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan DownloadTimeout = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan MinPostponement = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan MaxPostponement = TimeSpan.FromDays(1);
    private static readonly TimeSpan DefaultPostponement = TimeSpan.FromHours(1);
    private const int CopyBufferBytes = 81920;

    public async Task<LatestReleaseResult> FetchLatestAsync(string? etag, DateTimeOffset now, CancellationToken cancellationToken)
    {
        using HttpRequestMessage request = NewRequest(UpdateSource.LatestReleaseUrl);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        request.Headers.Add("X-GitHub-Api-Version", "2022-11-28");
        if (etag is not null && EntityTagHeaderValue.TryParse(etag, out EntityTagHeaderValue? tag))
        {
            request.Headers.IfNoneMatch.Add(tag);
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(RequestTimeout);
        try
        {
            using HttpResponseMessage response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false);
            return await ReadLatestAsync(response, now, timeout.Token).ConfigureAwait(false);
        }
        catch (HttpRequestException)
        {
            return Failed("Could not reach GitHub.");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Failed("GitHub did not answer in time.");
        }
    }

    public async Task<long> DownloadAsync(Uri url, Stream destination, long maxBytes, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(url);
        ArgumentNullException.ThrowIfNull(destination);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(DownloadTimeout);
        Uri current = url;
        for (int redirects = 0; ; redirects++)
        {
            if (!UpdateUrlPolicy.IsAllowedDownloadHop(current))
            {
                throw new UpdateException("The download was sent to an untrusted address and was refused.");
            }

            using HttpRequestMessage request = NewRequest(current);
            try
            {
                using HttpResponseMessage response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false);
                if (IsRedirect(response.StatusCode))
                {
                    current = NextHop(response, current, redirects);
                    continue;
                }

                if (response.StatusCode != HttpStatusCode.OK)
                {
                    throw new UpdateException($"The download failed (HTTP {(int)response.StatusCode}).");
                }

                return await CopyCappedAsync(response.Content, destination, maxBytes, timeout.Token).ConfigureAwait(false);
            }
            catch (HttpRequestException)
            {
                throw new UpdateException("Could not reach GitHub.");
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                throw new UpdateException("The download took too long.");
            }
        }
    }

    private HttpRequestMessage NewRequest(Uri url)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.UserAgent.Add(new ProductInfoHeaderValue("WindowsDetox-Updater", version));
        return request;
    }

    private static async Task<LatestReleaseResult> ReadLatestAsync(HttpResponseMessage response, DateTimeOffset now, CancellationToken cancellationToken)
    {
        switch (response.StatusCode)
        {
            case HttpStatusCode.NotModified:
                return new LatestReleaseResult(LatestReleaseKind.NotModified);
            case HttpStatusCode.NotFound:
                return new LatestReleaseResult(LatestReleaseKind.NoRelease);
            case HttpStatusCode.OK:
                return await ParseReleaseAsync(response, cancellationToken).ConfigureAwait(false);
            default:
                return IsRateLimit(response)
                    ? new LatestReleaseResult(LatestReleaseKind.RateLimited, RetryAt: RetryAt(response, now))
                    : Failed($"GitHub answered with HTTP {(int)response.StatusCode}.");
        }
    }

    private static async Task<LatestReleaseResult> ParseReleaseAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        try
        {
            _ = await CopyCappedAsync(response.Content, buffer, UpdateSource.MaxReleaseJsonBytes, cancellationToken).ConfigureAwait(false);
        }
        catch (UpdateException)
        {
            return Failed("The release information from GitHub was too large.");
        }

        try
        {
            GitHubRelease? release = JsonSerializer.Deserialize(buffer.ToArray(), GitHubJsonContext.Default.GitHubRelease);
            return release is null
                ? Failed("GitHub sent an unexpected answer.")
                : new LatestReleaseResult(LatestReleaseKind.Release, release, response.Headers.ETag?.ToString());
        }
        catch (JsonException)
        {
            return Failed("GitHub sent an unexpected answer.");
        }
    }

    private static bool IsRateLimit(HttpResponseMessage response) =>
        response.StatusCode == HttpStatusCode.TooManyRequests
        || (response.StatusCode == HttpStatusCode.Forbidden
            && (response.Headers.RetryAfter is not null || FirstHeader(response, "x-ratelimit-remaining") == "0"));

    private static DateTimeOffset RetryAt(HttpResponseMessage response, DateTimeOffset now)
    {
        DateTimeOffset target = now + DefaultPostponement;
        if (response.Headers.RetryAfter is { } retryAfter)
        {
            target = retryAfter.Delta is { } delta ? now + delta : retryAfter.Date ?? target;
        }
        else if (long.TryParse(FirstHeader(response, "x-ratelimit-reset"), NumberStyles.None, CultureInfo.InvariantCulture, out long reset)
            && reset is > 0 and < 253402300799)
        {
            target = DateTimeOffset.FromUnixTimeSeconds(reset);
        }

        return target < now + MinPostponement ? now + MinPostponement : target > now + MaxPostponement ? now + MaxPostponement : target;
    }

    private static string? FirstHeader(HttpResponseMessage response, string name) =>
        response.Headers.TryGetValues(name, out IEnumerable<string>? values) ? values.FirstOrDefault() : null;

    private static bool IsRedirect(HttpStatusCode status) =>
        status is HttpStatusCode.MovedPermanently or HttpStatusCode.Found or HttpStatusCode.SeeOther or HttpStatusCode.TemporaryRedirect or HttpStatusCode.PermanentRedirect;

    private static Uri NextHop(HttpResponseMessage response, Uri current, int redirects)
    {
        if (redirects >= UpdateSource.MaxRedirects)
        {
            throw new UpdateException("The download was redirected too many times.");
        }

        Uri location = response.Headers.Location ?? throw new UpdateException("The download was redirected without a destination.");
        return location.IsAbsoluteUri ? location : new Uri(current, location);
    }

    private static async Task<long> CopyCappedAsync(HttpContent content, Stream destination, long maxBytes, CancellationToken cancellationToken)
    {
        if (content.Headers.ContentLength is { } declared && declared > maxBytes)
        {
            throw new UpdateException("The download is larger than announced.");
        }

        await using Stream source = await content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        byte[] buffer = new byte[CopyBufferBytes];
        long total = 0;
        int read;
        while ((read = await source.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
        {
            if (total + read > maxBytes)
            {
                throw new UpdateException("The download is larger than announced.");
            }

            await destination.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
            total += read;
        }

        return total;
    }

    private static LatestReleaseResult Failed(string error) => new(LatestReleaseKind.Failed, Error: error);
}
