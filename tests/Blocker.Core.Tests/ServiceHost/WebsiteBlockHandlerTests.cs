using Blocker.Contracts;
using Blocker.Core.Ipc;
using Blocker.Core.Ports;
using Blocker.Core.ServiceHost;
using static Blocker.Core.Tests.AppRules.AppRuleTestData;

namespace Blocker.Core.Tests.ServiceHost;

public sealed class WebsiteBlockHandlerTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static ValueTask<OperationResponse> SetSitesAsync(IpcClient client, params SiteRuleDto[] sites) =>
        client.InvokeAsync<AppRulesDto, OperationResponse>(IpcMethods.AppRulesSet, new AppRulesDto([], sites), Ct);

    [Fact]
    public async Task The_service_clears_the_browser_blocklist_when_it_starts_without_websites()
    {
        await using ServiceHostHarness h = await ServiceHostHarness.StartAsync();

        Assert.Equal([], h.Blocklist.Last);
        Assert.NotEmpty(h.Blocklist.Applied);
    }

    [Fact]
    public async Task A_saved_website_reaches_the_browsers_and_comes_back_through_the_pipe()
    {
        await using ServiceHostHarness h = await ServiceHostHarness.StartAsync();
        IpcClient client = await h.ConnectAsync(IpcCallerRole.User);

        Assert.True((await SetSitesAsync(client, Site("Example.com", AllWeek))).Success);
        await h.AdvanceUntilAsync(() => h.Blocklist.Last is ["example.com"]);

        AppRulesDto read = await client.InvokeAsync<AppRulesDto>(IpcMethods.AppRulesGet, Ct);
        SiteRuleDto site = Assert.Single(read.Sites!);
        Assert.Equal("example.com", site.Domain);
        Assert.Equal(7, site.BlockedRanges.Count);
    }

    [Fact]
    public async Task A_website_that_is_blocked_cannot_be_removed_through_the_pipe()
    {
        await using ServiceHostHarness h = await ServiceHostHarness.StartAsync();
        IpcClient client = await h.ConnectAsync(IpcCallerRole.User);
        Assert.True((await SetSitesAsync(client, Site("example.com", AllWeek))).Success);

        OperationResponse removed = await SetSitesAsync(client);

        Assert.False(removed.Success);
        Assert.Contains(removed.Errors, static e => e.Contains("example.com", StringComparison.Ordinal));
        Assert.Single((await client.InvokeAsync<AppRulesDto>(IpcMethods.AppRulesGet, Ct)).Sites!);
    }

    [Fact]
    public async Task A_restarted_service_applies_the_saved_websites_again_and_keeps_them_while_a_session_runs()
    {
        await using ServiceHostHarness h = await ServiceHostHarness.StartAsync();
        IpcClient client = await h.ConnectAsync(IpcCallerRole.User);
        Assert.True((await SetSitesAsync(client, Site("example.com", AllWeek))).Success);

        await h.RestartAsync();

        Assert.Equal(["example.com"], h.Blocklist.Last);
        IpcClient again = await h.ConnectAsync(IpcCallerRole.User);
        Assert.True((await again.InvokeAsync<StartSessionRequest, StartSessionResponse>(IpcMethods.SessionStart, ServiceHostHarness.Request(), Ct)).Success);
        await h.AdvanceUntilAsync(() => h.Blocklist.Applied.Count >= 3);
        Assert.Equal(["example.com"], h.Blocklist.Last);
    }
}
