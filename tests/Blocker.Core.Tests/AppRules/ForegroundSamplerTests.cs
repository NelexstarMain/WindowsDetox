using System.Threading.Channels;
using Blocker.Core.AppRules;
using Microsoft.Extensions.Time.Testing;

namespace Blocker.Core.Tests.AppRules;

public sealed class ForegroundSamplerTests
{
    private static readonly TimeSpan Second = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan Threshold = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(10);

    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 11, 23, 10, 0, 0, TimeSpan.Zero));
    private readonly Channel<ForegroundSample> _samples = Channel.CreateUnbounded<ForegroundSample>();
    private readonly CancellationTokenSource _stop = new();

    private WindowSnapshot? _window = new(42, "Claude", "Claude - chat");
    private uint _lastInputTick = 1_000;
    private int _tickCount = 1_000;

    [Theory]
    [InlineData(10_000u, 10_000, 0)]
    [InlineData(10_000u, 15_000, 5_000)]
    [InlineData(uint.MaxValue - 999, 1_000, 2_000)]
    public void Idle_time_is_the_gap_between_the_last_input_tick_and_the_tick_count_even_across_the_wraparound(uint lastInputTick, int tickCount, int expectedMilliseconds) =>
        Assert.Equal(TimeSpan.FromMilliseconds(expectedMilliseconds), UserIdle.IdleFor(lastInputTick, tickCount));

    [Fact]
    public void Idle_time_survives_a_negative_tick_count_after_24_days_of_uptime() =>
        Assert.Equal(TimeSpan.FromSeconds(3), UserIdle.IdleFor((uint)(int.MaxValue - 1_999), unchecked(int.MaxValue + 1_001)));

    [Fact]
    public async Task A_sample_with_the_window_process_name_and_title_arrives_every_second()
    {
        Task run = StartSampler();

        ForegroundSample first = await NextAfterAsync(Second);
        ForegroundSample second = await NextAfterAsync(Second);

        Assert.Equal(new WindowSnapshot(42, "Claude", "Claude - chat"), first.Window);
        Assert.Equal(new WindowSnapshot(42, "Claude", "Claude - chat"), second.Window);
        Assert.False(_samples.Reader.TryRead(out _));
        await StopAsync(run);
    }

    [Fact]
    public async Task A_sample_has_no_window_when_nothing_is_in_front()
    {
        _window = null;
        Task run = StartSampler();

        ForegroundSample sample = await NextAfterAsync(Second);

        Assert.Null(sample.Window);
        await StopAsync(run);
    }

    [Fact]
    public async Task The_user_is_idle_once_the_last_input_is_older_than_the_threshold_even_with_the_app_open()
    {
        Task run = StartSampler();

        ForegroundSample active = await NextAfterAsync(Second);
        _tickCount += (int)Threshold.TotalMilliseconds;
        ForegroundSample idle = await NextAfterAsync(Second);
        _lastInputTick = (uint)_tickCount;
        ForegroundSample back = await NextAfterAsync(Second);

        Assert.Equal([false, true, false], [active.IsIdle, idle.IsIdle, back.IsIdle]);
        Assert.Equal(Threshold, idle.IdleFor);
        Assert.Equal(new WindowSnapshot(42, "Claude", "Claude - chat"), idle.Window);
        await StopAsync(run);
    }

    private Task StartSampler()
    {
        ForegroundSampler sampler = new(() => _window, () => _lastInputTick, () => _tickCount, Threshold, _time);
        return sampler.RunAsync(sample => _samples.Writer.WriteAsync(sample), _stop.Token);
    }

    private async Task<ForegroundSample> NextAfterAsync(TimeSpan advance)
    {
        _time.Advance(advance);
        using CancellationTokenSource deadline = new(Deadline);
        return await _samples.Reader.ReadAsync(deadline.Token);
    }

    private async Task StopAsync(Task run)
    {
        await _stop.CancelAsync();
        await Task.WhenAny(run, Task.Delay(Deadline));
    }
}
