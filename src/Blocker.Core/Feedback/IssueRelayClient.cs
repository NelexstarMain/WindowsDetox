using System.Text;
using System.Text.Json;

namespace Blocker.Core.Feedback;

/// <summary>The outcome of submitting a report: the created issue or a message for the user.</summary>
/// <param name="IssueUrl">Link of the created issue, or <see langword="null"/> on failure.</param>
/// <param name="Error">Message for the user, or <see langword="null"/> on success.</param>
public sealed record IssueRelayResult(Uri? IssueUrl, string? Error)
{
    /// <summary>Creates a success result.</summary>
    /// <param name="issueUrl">Link of the created issue.</param>
    /// <returns>The result.</returns>
    public static IssueRelayResult Success(Uri issueUrl) => new(issueUrl, null);

    /// <summary>Creates a failure result.</summary>
    /// <param name="error">Message for the user.</param>
    /// <returns>The result.</returns>
    public static IssueRelayResult Failure(string error) => new(null, error);
}

/// <summary>Sends problem reports to the issue relay.</summary>
public interface IIssueRelay
{
    /// <summary>Gets whether a relay address is configured.</summary>
    bool IsConfigured { get; }

    /// <summary>Submits a report.</summary>
    /// <param name="report">The report.</param>
    /// <param name="cancellationToken">Cancellation.</param>
    /// <returns>The created issue or a message for the user; expected failures do not throw.</returns>
    Task<IssueRelayResult> SubmitAsync(ProblemReport report, CancellationToken cancellationToken);
}

/// <summary>Posts a report as JSON to the Cloudflare relay that creates the GitHub issue. The client holds no credentials.</summary>
public sealed class IssueRelayClient : IIssueRelay
{
    private const int MaxErrorLength = 300;
    private const string GitHubHost = "github.com";

    private readonly HttpClient _http;
    private readonly Uri? _endpoint;
    private readonly TimeSpan _timeout;

    /// <summary>Creates the client.</summary>
    /// <param name="http">HTTP client; its own timeout is not used.</param>
    /// <param name="configuredUrl">Relay address; unset, relative or plain http (other than loopback) means not configured.</param>
    /// <param name="timeout">How long a submission may take.</param>
    public IssueRelayClient(HttpClient http, string? configuredUrl, TimeSpan timeout)
    {
        ArgumentNullException.ThrowIfNull(http);
        (_http, _endpoint, _timeout) = (http, ParseEndpoint(configuredUrl), timeout);
    }

    /// <inheritdoc />
    public bool IsConfigured => _endpoint is not null;

    /// <inheritdoc />
    public async Task<IssueRelayResult> SubmitAsync(ProblemReport report, CancellationToken cancellationToken)
    {
        if (_endpoint is null)
        {
            return IssueRelayResult.Failure("Problem reports are not configured in this build.");
        }

        PayloadResult payload = ProblemReportPayload.Build(report);
        if (!payload.IsValid)
        {
            return IssueRelayResult.Failure(string.Join(' ', payload.Errors));
        }

        using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(_timeout);
        try
        {
            using StringContent content = new(payload.Json!, Encoding.UTF8, "application/json");
            using HttpResponseMessage response = await _http.PostAsync(_endpoint, content, timeout.Token).ConfigureAwait(false);
            string body = await response.Content.ReadAsStringAsync(timeout.Token).ConfigureAwait(false);
            return response.IsSuccessStatusCode ? ReadIssueUrl(body) : IssueRelayResult.Failure(ReadError(body) ?? $"The report service answered with HTTP {(int)response.StatusCode}. Try again later.");
        }
        catch (HttpRequestException)
        {
            return IssueRelayResult.Failure("Could not reach the report service. Check your internet connection.");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return IssueRelayResult.Failure("The report service did not answer in time. Try again later.");
        }
    }

    private static Uri? ParseEndpoint(string? url)
    {
        if (!Uri.TryCreate(url?.Trim(), UriKind.Absolute, out Uri? uri))
        {
            return null;
        }

        bool secure = uri.Scheme == Uri.UriSchemeHttps;
        bool localDevelopment = uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback;
        return secure || localDevelopment ? uri : null;
    }

    private static IssueRelayResult ReadIssueUrl(string body)
    {
        IssueRelayResult unexpected = IssueRelayResult.Failure("The report service sent an unexpected answer.");
        try
        {
            using JsonDocument document = JsonDocument.Parse(body);
            bool hasUrl = document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty("url", out JsonElement url)
                && url.ValueKind == JsonValueKind.String;
            return hasUrl
                && Uri.TryCreate(document.RootElement.GetProperty("url").GetString(), UriKind.Absolute, out Uri? issue)
                && issue.Scheme == Uri.UriSchemeHttps
                && issue.Host.Equals(GitHubHost, StringComparison.OrdinalIgnoreCase)
                    ? IssueRelayResult.Success(issue)
                    : unexpected;
        }
        catch (JsonException)
        {
            return unexpected;
        }
    }

    private static string? ReadError(string body)
    {
        try
        {
            using JsonDocument document = JsonDocument.Parse(body);
            bool hasError = document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty("error", out JsonElement error)
                && error.ValueKind == JsonValueKind.String;
            string? text = hasError ? document.RootElement.GetProperty("error").GetString() : null;
            return string.IsNullOrWhiteSpace(text) ? null : text.Length <= MaxErrorLength ? text : text[..MaxErrorLength];
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
