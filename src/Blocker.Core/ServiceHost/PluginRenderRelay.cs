using Blocker.Contracts;

namespace Blocker.Core.ServiceHost;

/// <summary>Passes the plugin host's render requests on to subscribed clients, at most once per <see cref="MinimumInterval"/> per contribution.</summary>
internal sealed class PluginRenderRelay(TimeProvider time, Func<RenderRequestedNotification, CancellationToken, ValueTask> publish)
{
    /// <summary>Shortest time between two pushes for the same contribution; requests in between are dropped.</summary>
    public static readonly TimeSpan MinimumInterval = TimeSpan.FromSeconds(1);

    private readonly Lock _gate = new();
    private readonly Dictionary<(string PluginId, string ContributionId), long> _lastPublished = [];

    /// <summary>Publishes <paramref name="request"/> unless the same contribution was published less than <see cref="MinimumInterval"/> ago.</summary>
    public ValueTask RelayAsync(RenderRequestedNotification request, CancellationToken cancellationToken)
    {
        long now = time.GetTimestamp();
        lock (_gate)
        {
            (string, string) key = (request.PluginId, request.ContributionId);
            if (_lastPublished.TryGetValue(key, out long last) && time.GetElapsedTime(last, now) < MinimumInterval)
            {
                return ValueTask.CompletedTask;
            }

            _lastPublished[key] = now;
        }

        return publish(request, cancellationToken);
    }
}
