namespace Blocker.Core.AppRules;

/// <summary>The window in front: its process and its title, which never leaves the user's session.</summary>
/// <param name="ProcessId">Owning process id.</param>
/// <param name="ProcessName">Process name without extension.</param>
/// <param name="Title">Window title.</param>
public sealed record WindowSnapshot(int ProcessId, string ProcessName, string Title);

/// <summary>One look at the user's session.</summary>
/// <param name="Window">The foreground window, or <see langword="null"/> when none could be read.</param>
/// <param name="IsIdle">Whether the last input is older than the idle threshold.</param>
/// <param name="IdleFor">Time since the last input.</param>
public sealed record ForegroundSample(WindowSnapshot? Window, bool IsIdle, TimeSpan IdleFor);

/// <summary>Idle-time arithmetic on the 32-bit tick counts Windows reports.</summary>
public static class UserIdle
{
    /// <summary>Returns the time between the last input tick and the current tick count, correct across the 49.7-day wraparound.</summary>
    /// <param name="lastInputTick">The <c>dwTime</c> of <c>GetLastInputInfo</c>.</param>
    /// <param name="tickCount">The current <c>Environment.TickCount</c>.</param>
    /// <returns>The idle time.</returns>
    public static TimeSpan IdleFor(uint lastInputTick, int tickCount) => TimeSpan.FromMilliseconds(unchecked((uint)tickCount - lastInputTick));
}

/// <summary>Looks at the foreground window and the idle time once a second and hands every sample to a callback.</summary>
/// <param name="readWindow">Reads the foreground window.</param>
/// <param name="readLastInputTick">Reads the tick of the last user input.</param>
/// <param name="readTickCount">Reads the current tick count.</param>
/// <param name="idleThreshold">No input for this long is idle.</param>
/// <param name="time">Time source driving the one-second timer.</param>
public sealed class ForegroundSampler(
    Func<WindowSnapshot?> readWindow,
    Func<uint> readLastInputTick,
    Func<int> readTickCount,
    TimeSpan idleThreshold,
    TimeProvider time)
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(1);

    /// <summary>Samples every second until cancelled.</summary>
    /// <param name="onSample">Receives each sample.</param>
    /// <param name="cancellationToken">Stops the loop.</param>
    /// <returns>A task that ends when the loop is cancelled.</returns>
    public async Task RunAsync(Func<ForegroundSample, ValueTask> onSample, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(onSample);
        using PeriodicTimer timer = new(Interval, time);
        try
        {
            while (await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false))
            {
                TimeSpan idleFor = UserIdle.IdleFor(readLastInputTick(), readTickCount());
                await onSample(new ForegroundSample(readWindow(), idleFor >= idleThreshold, idleFor)).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return;
        }
    }
}
