using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;

namespace Blocker.UI.Controls;

/// <summary>
/// The one clock behind every animation of <see cref="Motion"/>: all running animations step together, once per frame of the display,
/// with the same timestamp. It runs only while something moves. <see cref="Hold"/> stops real time, so that a test or the render tool
/// can film an animation frame by frame with <see cref="Advance"/>.
/// </summary>
public static class MotionFrames
{
    private static readonly TimeSpan FallbackInterval = TimeSpan.FromMilliseconds(8);
    private static readonly List<Action<TimeSpan>> Steps = [];
    private static TimeSpan? _held;
    private static Dispatcher? _requestedOn;

    /// <summary>Gets the time of the clock; only differences between two readings have a meaning.</summary>
    public static TimeSpan Now => _held ?? Stopwatch.GetElapsedTime(0);

    /// <summary>Stops real time: animations move only when <see cref="Advance"/> is called, until the result is disposed.</summary>
    /// <returns>Lets time run again when disposed; inside another hold, time stays with the outer one.</returns>
    public static IDisposable Hold()
    {
        bool outermost = _held is null;
        _held = Now;
        return new Release(outermost);
    }

    /// <summary>Moves held time forward and steps every animation once.</summary>
    /// <param name="time">How far to move.</param>
    public static void Advance(TimeSpan time)
    {
        _held = (_held ?? throw new InvalidOperationException("Call Hold before Advance.")) + time;
        Step();
    }

    internal static void Add(Action<TimeSpan> step)
    {
        Steps.Add(step);
        Request();
    }

    internal static void Remove(Action<TimeSpan> step) => _ = Steps.Remove(step);

    private static void Step()
    {
        TimeSpan now = Now;
        foreach (Action<TimeSpan> step in Steps.ToArray())
        {
            if (Steps.Contains(step))
            {
                step(now);
            }
        }
    }

    private static void Request()
    {
        Dispatcher dispatcher = Dispatcher.UIThread;
        if (_requestedOn == dispatcher || _held is not null || Steps.Count == 0)
        {
            return;
        }

        _requestedOn = dispatcher;
        if (FrameSource() is { } source)
        {
            source.RequestAnimationFrame(_ => OnFrame());
        }
        else
        {
            _ = DispatcherTimer.RunOnce(OnFrame, FallbackInterval, DispatcherPriority.Render);
        }
    }

    private static void OnFrame()
    {
        _requestedOn = null;
        if (_held is null)
        {
            Step();
            Request();
        }
    }

    private static Window? FrameSource() =>
        (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.Windows.FirstOrDefault(window => window.IsVisible);

    private sealed class Release(bool outermost) : IDisposable
    {
        public void Dispose()
        {
            if (!outermost)
            {
                return;
            }

            _held = null;
            Request();
        }
    }
}
