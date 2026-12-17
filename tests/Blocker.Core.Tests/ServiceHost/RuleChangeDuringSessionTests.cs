using System.Text.Json;
using Blocker.Contracts;
using Blocker.Core.Ipc;
using static Blocker.Core.Tests.AppRules.AppRuleTestData;

namespace Blocker.Core.Tests.ServiceHost;

/// <summary>
/// The restrictiveness order of the per-app and per-website rules, seen through <c>appRules.set</c>: while a session runs a rule may only
/// get stricter (a bigger blocked schedule, a smaller pool, a new rule), whether or not its app is blocked at that moment; outside a
/// session anything may change. Every range below lies outside the fake noon, so no rule blocks while the change is made.
/// </summary>
public sealed class RuleChangeDuringSessionTests
{
    private static readonly AllowlistEntryDto Chat = new("Chat", ChatPath, null, null);
    private const string GameHash = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    private static readonly AllowlistEntryDto GameByHashAndPath = new("Game", GamePath, GameHash, null);
    private static readonly AllowlistEntryDto GameByHashOnly = new("Game", null, GameHash, null);
    private static readonly AllowlistEntryDto GameByHashAtOtherPath = new("Game", ChatPath, GameHash, null);

    private static readonly Dictionary<string, (AppRulesDto Before, AppRulesDto After, bool Stricter)> Order = new()
    {
        ["daily_pool_shrinks"] = (Apps(Rule(Daily(60))), Apps(Rule(Daily(30))), true),
        ["daily_pool_grows"] = (Apps(Rule(Daily(60))), Apps(Rule(Daily(120))), false),
        ["daily_pool_removed"] = (Apps(Rule(Daily(60), Range(0, 0, 60))), Apps(Rule(null, Range(0, 0, 60))), false),
        ["pool_added_to_a_rule_without_one"] = (Apps(Rule(null, Range(0, 0, 60))), Apps(Rule(Daily(60), Range(0, 0, 60))), true),
        ["daily_pool_turned_into_weekly"] = (Apps(Rule(Daily(60))), Apps(Rule(Weekly(60))), false),
        ["weekly_pool_shrinks"] = (Apps(Rule(Weekly(120))), Apps(Rule(Weekly(60))), true),
        ["blocked_range_widens"] = (Apps(Rule(null, Range(0, 0, 60))), Apps(Rule(null, Range(0, 0, 120))), true),
        ["blocked_range_shrinks"] = (Apps(Rule(null, Range(0, 0, 60))), Apps(Rule(null, Range(0, 0, 30))), false),
        ["blocked_range_moves_to_another_day"] = (Apps(Rule(null, Range(0, 0, 60))), Apps(Rule(null, Range(2, 0, 60))), false),
        ["app_rule_removed"] = (Apps(Rule(null, Range(0, 0, 60))), Apps(), false),
        ["app_rule_added_for_another_app"] = (Apps(Rule(Daily(60))), Apps(Rule(Daily(60)), RuleFor(Chat, Daily(30))), true),
        ["hash_kept_path_changed"] = (Apps(RuleFor(GameByHashAndPath, Daily(60))), Apps(RuleFor(GameByHashAtOtherPath, Daily(60))), false),
        ["path_removed_from_hash_rule"] = (Apps(RuleFor(GameByHashAndPath, Daily(60))), Apps(RuleFor(GameByHashOnly, Daily(60))), false),
        ["path_added_to_hash_only_rule"] = (Apps(RuleFor(GameByHashOnly, Daily(60))), Apps(RuleFor(GameByHashAndPath, Daily(60))), true),
        ["site_range_widens"] = (Sites(Site("example.com", Range(0, 0, 60))), Sites(Site("example.com", Range(0, 0, 120))), true),
        ["site_range_shrinks"] = (Sites(Site("example.com", Range(0, 0, 60))), Sites(Site("example.com", Range(0, 0, 30))), false),
        ["site_removed"] = (Sites(Site("example.com", Range(0, 0, 60))), Sites(), false),
        ["site_added"] = (Sites(Site("example.com", Range(0, 0, 60))), Sites(Site("example.com", Range(0, 0, 60)), Site("news.example.org", Range(0, 0, 60))), true),
    };

    public static TheoryData<string> Cases => [.. Order.Keys];

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [MemberData(nameof(Cases))]
    public async Task During_a_session_a_rule_change_is_accepted_only_when_it_is_not_looser(string name)
    {
        (AppRulesDto before, AppRulesDto after, bool stricter) = Order[name];
        await using ServiceHostHarness h = await ServiceHostHarness.StartAsync();
        IpcClient client = await h.ConnectAsync(IpcCallerRole.User);
        Assert.True((await SetAsync(client, before)).Accepted);
        string stored = await StoredAsync(client);
        await StartSessionAsync(client);

        (bool accepted, string detail) = await SetAsync(client, after);

        Assert.True(accepted == stricter, $"'{name}' should be {(stricter ? "accepted" : "refused")} during a session, but it was {(accepted ? "accepted" : "refused: " + detail)}.");
        Assert.Equal(stricter ? Json(after) : stored, await StoredAsync(client));
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public async Task Outside_a_session_every_rule_change_is_accepted(string name)
    {
        (AppRulesDto before, AppRulesDto after, _) = Order[name];
        await using ServiceHostHarness h = await ServiceHostHarness.StartAsync();
        IpcClient client = await h.ConnectAsync(IpcCallerRole.User);
        Assert.True((await SetAsync(client, before)).Accepted);

        (bool accepted, string detail) = await SetAsync(client, after);

        Assert.True(accepted, $"'{name}' was refused outside a session: {detail}");
        Assert.Equal(Json(after), await StoredAsync(client));
    }

    [Fact]
    public async Task During_a_session_a_change_that_loosens_one_rule_is_refused_as_a_whole_even_if_it_tightens_another()
    {
        await using ServiceHostHarness h = await ServiceHostHarness.StartAsync();
        IpcClient client = await h.ConnectAsync(IpcCallerRole.User);
        Assert.True((await SetAsync(client, Apps(Rule(Daily(60)), RuleFor(Chat, Daily(60))))).Accepted);
        string stored = await StoredAsync(client);
        await StartSessionAsync(client);

        (bool accepted, _) = await SetAsync(client, Apps(Rule(Daily(30)), RuleFor(Chat, Daily(120))));

        Assert.False(accepted);
        Assert.Equal(stored, await StoredAsync(client));
    }

    private static AppRulesDto Apps(params AppRuleDto[] rules) => new(rules);

    private static AppRulesDto Sites(params SiteRuleDto[] sites) => new([], sites);

    private static string Json(AppRulesDto rules) => JsonSerializer.Serialize(rules with { Sites = rules.Sites ?? [] }, IpcJson.TypeInfo<AppRulesDto>());

    private static async Task<string> StoredAsync(IpcClient client) => Json(await client.InvokeAsync<AppRulesDto>(IpcMethods.AppRulesGet, Ct));

    private static async Task StartSessionAsync(IpcClient client) =>
        Assert.True((await client.InvokeAsync<StartSessionRequest, StartSessionResponse>(IpcMethods.SessionStart, ServiceHostHarness.Request(), Ct)).Success);

    private static async Task<(bool Accepted, string Detail)> SetAsync(IpcClient client, AppRulesDto rules)
    {
        try
        {
            OperationResponse response = await client.InvokeAsync<AppRulesDto, OperationResponse>(IpcMethods.AppRulesSet, rules, Ct);
            return (response.Success, string.Join(" ", response.Errors));
        }
        catch (IpcException ex)
        {
            return (false, $"{ex.Code}: {ex.Message}");
        }
    }
}
