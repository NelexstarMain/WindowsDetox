namespace Blocker.UI.Controls.Services;

/// <summary>A one-shot countdown that can be held: time spent paused does not count, so a notification being read is not taken away.</summary>
internal sealed class PausableCountdown : IDisposable
{
    private readonly object _gate = new();
    private readonly TimeProvider _time;
    private readonly ITimer _timer;
    private TimeSpan _remaining;
    private long _startedAt;
    private bool _paused;
    private bool _finished;

    /// <summary>Initializes a new instance of the <see cref="PausableCountdown"/> class and starts counting.</summary>
    /// <param name="time">Clock the countdown follows.</param>
    /// <param name="duration">Time until <paramref name="elapsed"/> runs.</param>
    /// <param name="elapsed">Runs once, on a pool thread, when the countdown reaches zero while not paused.</param>
    public PausableCountdown(TimeProvider time, TimeSpan duration, Action elapsed)
    {
        _time = time;
        _remaining = duration;
        _startedAt = time.GetTimestamp();
        _timer = time.CreateTimer(_ => Finish(elapsed), null, duration, Timeout.InfiniteTimeSpan);
    }

    /// <summary>Gets or sets whether the countdown is held; setting it to the value it already has changes nothing.</summary>
    public bool Paused
    {
        get
        {
            lock (_gate)
            {
                return _paused;
            }
        }

        set
        {
            lock (_gate)
            {
                if (_finished || _paused == value)
                {
                    return;
                }

                _paused = value;
                if (value)
                {
                    _remaining -= _time.GetElapsedTime(_startedAt);
                    _timer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
                }
                else
                {
                    _startedAt = _time.GetTimestamp();
                    _timer.Change(_remaining, Timeout.InfiniteTimeSpan);
                }
            }
        }
    }

    /// <summary>Gets the time left; it stands still while paused and is zero at the end.</summary>
    public TimeSpan Remaining
    {
        get
        {
            lock (_gate)
            {
                TimeSpan left = _paused ? _remaining : _remaining - _time.GetElapsedTime(_startedAt);
                return left > TimeSpan.Zero ? left : TimeSpan.Zero;
            }
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        lock (_gate)
        {
            _finished = true;
        }

        _timer.Dispose();
    }

    private void Finish(Action elapsed)
    {
        lock (_gate)
        {
            if (_finished || _paused)
            {
                return;
            }

            _finished = true;
        }

        elapsed();
    }
}
