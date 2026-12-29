using Blocker.UI.Controls.Services;
using Microsoft.Extensions.Time.Testing;

namespace Blocker.UI.Controls.Tests;

public sealed class PausableCountdownTests
{
    private static readonly TimeSpan Duration = TimeSpan.FromSeconds(4);

    private readonly FakeTimeProvider _time = new();
    private int _elapsed;

    [Fact]
    public void Runs_once_after_its_duration()
    {
        using PausableCountdown countdown = Start();

        _time.Advance(Duration - TimeSpan.FromMilliseconds(1));
        Assert.Equal(0, _elapsed);

        _time.Advance(TimeSpan.FromMilliseconds(1));
        _time.Advance(Duration);
        Assert.Equal(1, _elapsed);
    }

    [Fact]
    public void Does_not_run_while_paused()
    {
        using PausableCountdown countdown = Start();

        _time.Advance(TimeSpan.FromSeconds(1));
        countdown.Paused = true;
        _time.Advance(TimeSpan.FromMinutes(10));

        Assert.Equal(0, _elapsed);
    }

    [Fact]
    public void Resumes_with_the_time_that_was_left()
    {
        using PausableCountdown countdown = Start();

        _time.Advance(TimeSpan.FromSeconds(3));
        countdown.Paused = true;
        _time.Advance(TimeSpan.FromMinutes(10));
        countdown.Paused = false;

        _time.Advance(TimeSpan.FromMilliseconds(999));
        Assert.Equal(0, _elapsed);

        _time.Advance(TimeSpan.FromMilliseconds(1));
        Assert.Equal(1, _elapsed);
    }

    [Fact]
    public void Pausing_twice_in_a_row_keeps_the_time_that_was_left()
    {
        using PausableCountdown countdown = Start();

        _time.Advance(TimeSpan.FromSeconds(3));
        countdown.Paused = true;
        countdown.Paused = true;
        _time.Advance(TimeSpan.FromSeconds(30));
        countdown.Paused = false;
        _time.Advance(TimeSpan.FromSeconds(1));

        Assert.Equal(1, _elapsed);
    }

    [Fact]
    public void A_disposed_countdown_never_runs()
    {
        PausableCountdown countdown = Start();

        countdown.Dispose();
        _time.Advance(Duration * 2);

        Assert.Equal(0, _elapsed);
    }

    [Fact]
    public void Tells_the_time_left_and_keeps_it_while_paused()
    {
        using PausableCountdown countdown = Start();
        Assert.Equal(Duration, countdown.Remaining);

        _time.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(TimeSpan.FromSeconds(3), countdown.Remaining);

        countdown.Paused = true;
        _time.Advance(TimeSpan.FromMinutes(1));
        Assert.Equal(TimeSpan.FromSeconds(3), countdown.Remaining);

        countdown.Paused = false;
        _time.Advance(TimeSpan.FromMinutes(1));
        Assert.Equal(TimeSpan.Zero, countdown.Remaining);
    }

    private PausableCountdown Start() => new(_time, Duration, () => Interlocked.Increment(ref _elapsed));
}
