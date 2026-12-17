using Blocker.Contracts;
using Blocker.UI.Services;

namespace Blocker.UI.Shell.Tests;

public sealed class PreviewServiceConnectionTests
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Preview_keeps_the_rules_saved_in_this_run()
    {
        PreviewServiceConnection preview = new();
        AppRulesDto rules = new([], [new SiteRuleDto("youtube.com", [new WeeklyRangeDto(0, 9 * 60, 17 * 60)])]);

        OperationResponse saved = await preview.InvokeAsync<AppRulesDto, OperationResponse>(IpcMethods.AppRulesSet, rules, Cancel);
        AppRulesDto read = await preview.InvokeAsync<AppRulesDto>(IpcMethods.AppRulesGet, Cancel);

        Assert.True(saved.Success);
        Assert.Equal("youtube.com", Assert.Single(read.Sites!).Domain);
    }

    [Fact]
    public async Task Preview_refuses_a_session_because_it_cannot_block()
    {
        PreviewServiceConnection preview = new();
        StartSessionRequest request = new(25, 2, 10, false, [], []);

        StartSessionResponse response = await preview.InvokeAsync<StartSessionRequest, StartSessionResponse>(IpcMethods.SessionStart, request, Cancel);

        Assert.False(response.Success);
        Assert.Contains("not available", Assert.Single(response.Errors), StringComparison.OrdinalIgnoreCase);
        Assert.Equal(Blocker.Sdk.Session.SessionPhase.Idle, preview.Session.Phase);
    }

    [Fact]
    public async Task Preview_has_no_apps_and_no_plugins_to_show()
    {
        PreviewServiceConnection preview = new();

        ScanAppsResponse apps = await preview.InvokeAsync<ScanAppsResponse>(IpcMethods.AllowlistScanApps, Cancel);
        ListPluginsResponse plugins = await preview.InvokeAsync<ListPluginsResponse>(IpcMethods.PluginsList, Cancel);

        Assert.Empty(apps.Apps);
        Assert.Empty(plugins.Plugins);
        Assert.True(preview.IsConnected);
    }
}
