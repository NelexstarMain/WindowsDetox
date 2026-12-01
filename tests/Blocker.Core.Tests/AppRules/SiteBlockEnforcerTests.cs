using System.IO.Abstractions.TestingHelpers;
using Blocker.Contracts;
using Blocker.Core.AppRules;
using Blocker.Core.Security;
using Blocker.Core.Tests.Security;
using Blocker.Core.Tests.TestSupport;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using static Blocker.Core.Tests.AppRules.AppRuleTestData;

namespace Blocker.Core.Tests.AppRules;

public sealed class SiteBlockEnforcerTests
{
    private static readonly string Root = MockUnixSupport.Path(@"C:\ProgramData\WindowsDetox");

    private readonly MockFileSystem _fs = new();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 11, 23, 10, 0, 0, TimeSpan.Zero));
    private readonly FakeBrowserBlocklist _blocklist = new();
    private readonly AppRuleEngine _engine;
    private DateTimeOffset _utc = new(2026, 11, 23, 10, 0, 0, TimeSpan.Zero); // Monday 10:00

    public SiteBlockEnforcerTests()
    {
        var protector = new FakeSecretProtector();
        var store = new SecureFileStore(_fs, protector, new HmacKeyStore(_fs, protector, _fs.Path.Combine(Root, "hmac.key")));
        _engine = new AppRuleEngine(
            new AppRulesStore(store, _fs.Path.Combine(Root, "rules.bin"), NullLogger<AppRulesStore>.Instance),
            new AppUsageStore(store, _fs.Path.Combine(Root, "usage.bin"), NullLogger<AppUsageStore>.Instance),
            () => _utc,
            static () => "UTC",
            @"C:\Windows");
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private SiteBlockEnforcer NewEnforcer() => new(_engine, _blocklist, _time, NullLogger<SiteBlockEnforcer>.Instance);

    private async Task SaveAsync(params SiteRuleDto[] sites) => Assert.Empty(await _engine.SetAsync(new AppRulesDto([], sites), Ct));

    [Fact]
    public void Starting_applies_the_blocked_set_even_when_it_is_empty()
    {
        SiteBlockEnforcer enforcer = NewEnforcer();

        enforcer.Start();

        Assert.Equal([[]], _blocklist.Applied);
    }

    [Fact]
    public async Task Starting_applies_the_websites_that_are_blocked_now()
    {
        await SaveAsync(Site("example.com", Range(0, 0, 1440)), Site("later.example.com", Range(0, 20 * 60, 21 * 60)));

        NewEnforcer().Start();

        Assert.Equal(["example.com"], _blocklist.Last);
    }

    [Fact]
    public async Task A_changed_set_is_applied_on_the_next_check_and_an_unchanged_one_is_not_repeated()
    {
        SiteBlockEnforcer enforcer = NewEnforcer();
        enforcer.Start();
        enforcer.Tick();
        Assert.Single(_blocklist.Applied);

        await SaveAsync(Site("example.com", Range(0, 0, 1440)));
        enforcer.Tick();
        enforcer.Tick();

        Assert.Equal([[], ["example.com"]], _blocklist.Applied);
    }

    [Fact]
    public async Task A_website_is_applied_when_its_range_begins_and_lifted_when_it_ends()
    {
        await SaveAsync(Site("example.com", Range(0, 11 * 60, 12 * 60)));
        SiteBlockEnforcer enforcer = NewEnforcer();
        enforcer.Start();
        Assert.Equal([], _blocklist.Last);

        _utc = new DateTimeOffset(2026, 11, 23, 11, 0, 0, TimeSpan.Zero);
        enforcer.Tick();
        Assert.Equal(["example.com"], _blocklist.Last);

        _utc = new DateTimeOffset(2026, 11, 23, 12, 0, 0, TimeSpan.Zero);
        enforcer.Tick();
        Assert.Equal([], _blocklist.Last);
    }

    [Fact]
    public async Task The_set_is_applied_again_every_minute_in_case_something_removed_it()
    {
        await SaveAsync(Site("example.com", Range(0, 0, 1440)));
        SiteBlockEnforcer enforcer = NewEnforcer();
        enforcer.Start();

        _time.Advance(SiteBlockEnforcer.ReassertInterval - TimeSpan.FromSeconds(1));
        enforcer.Tick();
        Assert.Single(_blocklist.Applied);

        _time.Advance(TimeSpan.FromSeconds(1));
        enforcer.Tick();
        Assert.Equal([["example.com"], ["example.com"]], _blocklist.Applied);
    }

    [Fact]
    public async Task A_registry_failure_does_not_stop_the_enforcer_and_is_retried_when_the_set_changes_or_after_a_minute()
    {
        await SaveAsync(Site("example.com", Range(0, 0, 1440)));
        _blocklist.Fault = new UnauthorizedAccessException();
        SiteBlockEnforcer enforcer = NewEnforcer();

        enforcer.Start();
        enforcer.Tick();
        Assert.Single(_blocklist.Applied);

        _time.Advance(SiteBlockEnforcer.ReassertInterval);
        _blocklist.Fault = null;
        enforcer.Tick();

        Assert.Equal(2, _blocklist.Applied.Count);
    }

    [Fact]
    public async Task The_running_loop_applies_a_change_within_a_second_and_stops_when_cancelled()
    {
        SiteBlockEnforcer enforcer = NewEnforcer();
        enforcer.Start();
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        Task loop = enforcer.RunAsync(stop.Token);
        await SaveAsync(Site("example.com", Range(0, 0, 1440)));

        for (int i = 0; i < 50 && _blocklist.Last is not ["example.com"]; i++)
        {
            _time.Advance(SiteBlockEnforcer.CheckInterval);
            await Task.Yield();
        }

        Assert.Equal(["example.com"], _blocklist.Last);
        await stop.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => loop);
    }
}
