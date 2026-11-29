using System.Net;
using System.Text;
using Blocker.Core.Feedback;

namespace Blocker.Core.Tests.Feedback;

public sealed class IssueRelayClientTests
{
    private const string Endpoint = "https://relay.example.workers.dev/report";
    private const string IssueUrl = "https://github.com/NelexstarMain/WindowsDetox/issues/42";

    private static HttpResponseMessage Json(HttpStatusCode status, string json) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    private static IssueRelayClient Client(ScriptedHandler handler, string? url = Endpoint, TimeSpan? timeout = null) =>
        new(new HttpClient(handler), url, timeout ?? TimeSpan.FromSeconds(5));

    private static Task<HttpResponseMessage> UntilCancelled(CancellationToken cancellationToken)
    {
        TaskCompletionSource<HttpResponseMessage> never = new();
        _ = cancellationToken.Register(() => never.TrySetCanceled(cancellationToken));
        return never.Task;
    }

    private static ScriptedHandler NeverCalled() => new((_, _) => throw new InvalidOperationException("must not be called"));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not a url")]
    [InlineData("/report")]
    [InlineData("http://relay.example.com/report")]
    [InlineData("ftp://relay.example.com/report")]
    public void An_unset_or_unusable_url_means_not_configured(string? url)
    {
        Assert.False(Client(NeverCalled(), url).IsConfigured);
    }

    [Theory]
    [InlineData("https://relay.example.workers.dev/report")]
    [InlineData("http://localhost:8787/report")]
    [InlineData("http://127.0.0.1:8787/report")]
    public void An_https_url_or_a_loopback_url_is_configured(string url)
    {
        Assert.True(Client(NeverCalled(), url).IsConfigured);
    }

    [Fact]
    public async Task Without_configuration_nothing_is_sent_and_the_error_says_so()
    {
        ScriptedHandler handler = NeverCalled();

        IssueRelayResult result = await Client(handler, url: null).SubmitAsync(ReportSamples.Report(), TestContext.Current.CancellationToken);

        Assert.Null(result.IssueUrl);
        Assert.Equal("Problem reports are not configured in this build.", result.Error);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task The_report_is_posted_as_json_to_the_configured_url_and_the_issue_link_is_returned()
    {
        ProblemReport report = ReportSamples.Report(screenshots: [ReportSamples.Screenshot("a.png", 100)]);
        ScriptedHandler handler = new((_, _) => Task.FromResult(Json(HttpStatusCode.Created, $$"""{"url":"{{IssueUrl}}"}""")));

        IssueRelayResult result = await Client(handler).SubmitAsync(report, TestContext.Current.CancellationToken);

        Assert.Equal(new Uri(IssueUrl), result.IssueUrl);
        Assert.Null(result.Error);
        SentRequest sent = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Post, sent.Method);
        Assert.Equal(new Uri(Endpoint), sent.Uri);
        Assert.Equal("application/json", sent.ContentType);
        Assert.Equal(ProblemReportPayload.Build(report).Json, sent.Body);
        Assert.Null(sent.Authorization);
    }

    [Fact]
    public async Task An_invalid_report_is_not_sent_and_its_problems_are_returned()
    {
        ScriptedHandler handler = NeverCalled();

        IssueRelayResult result = await Client(handler).SubmitAsync(ReportSamples.Report(title: " ", description: ""), TestContext.Current.CancellationToken);

        Assert.Null(result.IssueUrl);
        Assert.Equal("Enter a title. Describe the problem.", result.Error);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task The_relay_error_text_is_shown_for_a_refused_report()
    {
        ScriptedHandler handler = new((_, _) => Task.FromResult(Json((HttpStatusCode)429, """{"error":"Too many reports. Try again in an hour."}""")));

        IssueRelayResult result = await Client(handler).SubmitAsync(ReportSamples.Report(), TestContext.Current.CancellationToken);

        Assert.Null(result.IssueUrl);
        Assert.Equal("Too many reports. Try again in an hour.", result.Error);
    }

    [Fact]
    public async Task A_very_long_relay_error_is_cut()
    {
        string error = new('x', 2000);
        ScriptedHandler handler = new((_, _) => Task.FromResult(Json(HttpStatusCode.BadRequest, $$"""{"error":"{{error}}"}""")));

        IssueRelayResult result = await Client(handler).SubmitAsync(ReportSamples.Report(), TestContext.Current.CancellationToken);

        Assert.True(result.Error!.Length <= 300);
    }

    [Theory]
    [InlineData("<html>Bad gateway</html>")]
    [InlineData("")]
    [InlineData("{\"message\":\"nope\"}")]
    public async Task A_failure_without_a_relay_error_names_the_http_status(string body)
    {
        ScriptedHandler handler = new((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadGateway) { Content = new StringContent(body) }));

        IssueRelayResult result = await Client(handler).SubmitAsync(ReportSamples.Report(), TestContext.Current.CancellationToken);

        Assert.Equal("The report service answered with HTTP 502. Try again later.", result.Error);
    }

    [Theory]
    [InlineData("""{"url":"https://evil.example/phish"}""")]
    [InlineData("""{"url":"http://github.com/NelexstarMain/WindowsDetox/issues/1"}""")]
    [InlineData("""{"url":"https://github.com.evil.example/x"}""")]
    [InlineData("""{"url":"not a url"}""")]
    [InlineData("""{"other":1}""")]
    [InlineData("""[1,2]""")]
    [InlineData("not json")]
    public async Task A_success_without_a_github_https_link_is_an_error(string body)
    {
        ScriptedHandler handler = new((_, _) => Task.FromResult(Json(HttpStatusCode.Created, body)));

        IssueRelayResult result = await Client(handler).SubmitAsync(ReportSamples.Report(), TestContext.Current.CancellationToken);

        Assert.Null(result.IssueUrl);
        Assert.Equal("The report service sent an unexpected answer.", result.Error);
    }

    [Fact]
    public async Task A_network_failure_asks_to_check_the_connection()
    {
        ScriptedHandler handler = new((_, _) => throw new HttpRequestException("no route"));

        IssueRelayResult result = await Client(handler).SubmitAsync(ReportSamples.Report(), TestContext.Current.CancellationToken);

        Assert.Null(result.IssueUrl);
        Assert.Equal("Could not reach the report service. Check your internet connection.", result.Error);
    }

    [Fact]
    public async Task A_slow_service_ends_in_a_timeout_message()
    {
        ScriptedHandler handler = new((_, ct) => UntilCancelled(ct));

        IssueRelayResult result = await Client(handler, timeout: TimeSpan.FromMilliseconds(50)).SubmitAsync(ReportSamples.Report(), TestContext.Current.CancellationToken);

        Assert.Null(result.IssueUrl);
        Assert.Equal("The report service did not answer in time. Try again later.", result.Error);
    }

    [Fact]
    public async Task Cancelling_by_the_caller_is_not_reported_as_a_timeout()
    {
        using CancellationTokenSource cancel = new();
        ScriptedHandler handler = new(async (_, ct) =>
        {
            await cancel.CancelAsync();
            return await UntilCancelled(ct);
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            async () => await Client(handler).SubmitAsync(ReportSamples.Report(), cancel.Token));
    }
}

internal sealed record SentRequest(HttpMethod Method, Uri? Uri, string? ContentType, string Body, string? Authorization);

internal sealed class ScriptedHandler(Func<SentRequest, CancellationToken, Task<HttpResponseMessage>> respond) : HttpMessageHandler
{
    public List<SentRequest> Requests { get; } = [];

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        string body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
        SentRequest sent = new(request.Method, request.RequestUri, request.Content?.Headers.ContentType?.MediaType, body, request.Headers.Authorization?.ToString());
        Requests.Add(sent);
        return await respond(sent, cancellationToken);
    }
}
