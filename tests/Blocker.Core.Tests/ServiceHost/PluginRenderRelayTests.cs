using Blocker.Contracts;
using Blocker.Core.ServiceHost;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace Blocker.Core.Tests.ServiceHost;

public sealed class PluginRenderRelayTests
{
    private static readonly RenderRequestedNotification Forest = new("com.windowsdetox.forest", "page");

    private static (PluginRenderRelay Relay, List<RenderRequestedNotification> Published, FakeTimeProvider Time) Create()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 4, 12, 0, 0, TimeSpan.Zero));
        List<RenderRequestedNotification> published = [];
        var relay = new PluginRenderRelay(time, (n, _) =>
        {
            published.Add(n);
            return ValueTask.CompletedTask;
        });
        return (relay, published, time);
    }

    [Fact]
    public async Task A_render_request_reaches_the_ui()
    {
        (PluginRenderRelay relay, List<RenderRequestedNotification> published, _) = Create();

        await relay.RelayAsync(Forest, CancellationToken.None);

        Assert.Equal([Forest], published);
    }

    [Fact]
    public async Task Requests_of_one_contribution_closer_than_the_minimum_interval_are_dropped()
    {
        (PluginRenderRelay relay, List<RenderRequestedNotification> published, FakeTimeProvider time) = Create();

        await relay.RelayAsync(Forest, CancellationToken.None);
        time.Advance(PluginRenderRelay.MinimumInterval / 2);
        await relay.RelayAsync(Forest, CancellationToken.None);
        time.Advance(PluginRenderRelay.MinimumInterval);
        await relay.RelayAsync(Forest, CancellationToken.None);

        Assert.Equal(2, published.Count);
    }

    [Fact]
    public async Task Different_contributions_are_throttled_separately()
    {
        (PluginRenderRelay relay, List<RenderRequestedNotification> published, _) = Create();

        await relay.RelayAsync(Forest, CancellationToken.None);
        await relay.RelayAsync(Forest with { ContributionId = "widget" }, CancellationToken.None);
        await relay.RelayAsync(new RenderRequestedNotification("com.windowsdetox.goals", "page"), CancellationToken.None);

        Assert.Equal(3, published.Count);
    }
}
