using System.Security;
using Blocker.Core.Ports;
using Microsoft.Extensions.Logging;

namespace Blocker.Core.AppRules;

/// <summary>
/// Keeps the browsers' blocklist equal to the websites whose rule blocks them right now: it applies the set on start, as soon as it changes (a
/// rule was saved, a blocked range began or ended) and again every minute, so a value removed behind the service's back comes back. Sessions do
/// not matter here; a website rule is only about its weekly ranges. A write that fails is logged and tried again when the set changes or after the
/// minute.
/// </summary>
/// <param name="engine">Rules and their frozen zone.</param>
/// <param name="blocklist">Writes the browser policies.</param>
/// <param name="time">Time source for the timer and the re-assert interval.</param>
/// <param name="logger">Logger.</param>
internal sealed partial class SiteBlockEnforcer(AppRuleEngine engine, IBrowserBlocklist blocklist, TimeProvider time, ILogger<SiteBlockEnforcer> logger)
{
    /// <summary>How often the blocked set is read.</summary>
    internal static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(1);

    /// <summary>How often the set is written again although it did not change.</summary>
    internal static readonly TimeSpan ReassertInterval = TimeSpan.FromSeconds(60);

    private string[]? _applied;
    private long _appliedStamp;

    /// <summary>Applies the set that is blocked now.</summary>
    public void Start() => Tick();

    /// <summary>Checks the set every <see cref="CheckInterval"/> until cancelled.</summary>
    /// <param name="cancellationToken">Stops the loop.</param>
    /// <returns>A task that completes when the loop ended.</returns>
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(CheckInterval, time);
        while (await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false))
        {
            Tick();
        }
    }

    /// <summary>Reads the blocked set and writes it when it changed or the minute is up.</summary>
    internal void Tick()
    {
        string[] blocked = [.. engine.BlockedSites()];
        if (_applied is not null && blocked.AsSpan().SequenceEqual(_applied) && time.GetElapsedTime(_appliedStamp) < ReassertInterval)
        {
            return;
        }

        (_applied, _appliedStamp) = (blocked, time.GetTimestamp());
        try
        {
            blocklist.Apply(blocked);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
        {
            LogApplyFailed(logger, ex);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The blocked websites could not be written to the browser policies; the next change or the next minute tries again.")]
    private static partial void LogApplyFailed(ILogger logger, Exception exception);
}
