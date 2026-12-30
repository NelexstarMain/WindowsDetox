extern alias StubApp;

using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Blocker.Contracts;
using Blocker.Sdk.Session;
using Blocker.UI.Agent;
using Blocker.UI.Controls;
using Microsoft.Extensions.Time.Testing;
using StubApp::Blocker.Stub;

namespace Blocker.UI.Tests;

public sealed class BlockWindowTests
{
    private static readonly Point OnDisc = new(52, 52);
    private static readonly Point OnRing = new(52, 24);
    private static readonly Point Outside = new(4, 4);

    [Fact]
    public Task Notice_never_takes_the_focus() => Shown(notice =>
    {
        Assert.True(notice.Window.IsVisible);
        Assert.False(notice.Window.ShowActivated);
    });

    [Fact]
    public Task Eclipse_ends_within_900_ms_and_shows_no_ring_by_itself() => Shown(notice =>
    {
        notice.Pass(840);
        Assert.Equal(notice.Disc.Settled, notice.Disc.Moon);
        Assert.Equal(1, notice.Disc.Flare);

        notice.Pass(2000);
        Assert.Equal(0, notice.Disc.Ring);
        Assert.True(notice.Window.IsVisible);
    });

    [Fact]
    public Task Notice_leaves_after_its_time_but_not_under_the_pointer() => Shown(notice =>
    {
        notice.Move(OnDisc);
        notice.Pass(7000);
        Assert.True(notice.Window.IsVisible);

        notice.Move(Outside);
        notice.Pass(1900);
        Assert.True(notice.Window.IsVisible);

        notice.Pass(500);
        Assert.False(notice.Window.IsVisible);
    });

    [Fact]
    public Task Ring_with_the_time_left_comes_out_under_the_pointer_and_goes_back() => Shown(notice =>
    {
        notice.Pass(1000);
        notice.Move(OnDisc);
        notice.Pass(500);
        Assert.InRange(notice.Disc.Ring, 0.98, 1.03);
        Assert.Equal(0.75, notice.Disc.ShareLeft, 2);

        notice.Move(Outside);
        notice.Pass(500);
        Assert.Equal(0, notice.Disc.Ring);
    });

    [Fact]
    public Task Ring_shrinks_as_time_passes() => Shown(notice =>
    {
        notice.Move(OnDisc);
        notice.Pass(1000);
        double before = notice.Disc.ShareLeft;
        notice.Skip(TimeSpan.FromMinutes(24));

        Assert.Equal(before - 0.25, notice.Disc.ShareLeft, 3);
        notice.Skip(TimeSpan.FromHours(3));
        Assert.Equal(0, notice.Disc.ShareLeft);
    });

    [Fact]
    public Task Ring_turns_round_halfway_without_a_jump() => Shown(notice =>
    {
        notice.Pass(1000);
        notice.Move(OnDisc);
        notice.Pass(100);
        double before = notice.Disc.Ring;
        Assert.InRange(before, 0.1, 0.9);

        notice.Move(Outside);
        Assert.Equal(before, notice.Disc.Ring);
        notice.Pass(10);
        Assert.InRange(notice.Disc.Ring, before - 0.05, before + 0.06);
    });

    [Fact]
    public Task Block_without_a_known_end_shows_no_ring() => Shown(
        notice =>
        {
            notice.Move(OnDisc);
            notice.Pass(1000);
            Assert.Null(notice.ViewModel.ShareLeft);
            Assert.Equal(0, notice.Disc.Ring);
        },
        endless: true);

    [Fact]
    public Task Pointing_at_the_notice_never_changes_its_size_and_a_click_closes_it() => Shown(notice =>
    {
        Size size = notice.Window.ClientSize;
        notice.Move(OnDisc);
        notice.Pass(600);
        Assert.Equal(size, notice.Window.ClientSize);

        notice.Click(OnDisc);
        notice.Pass(220);
        Assert.False(notice.Window.IsVisible);
    });

    [Fact]
    public Task Only_what_is_drawn_can_be_hit() => Shown(notice =>
    {
        notice.Pass(1000);
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Assert.True(notice.IsHit(OnDisc));
        Assert.False(notice.IsHit(OnRing));
        Assert.False(notice.IsHit(Outside));

        notice.Move(OnDisc);
        notice.Pass(600);
        Assert.True(notice.IsHit(OnRing));
        Assert.False(notice.IsHit(Outside));
    });

    [Fact]
    public Task Notice_shows_no_text_and_keeps_the_sentence_for_assistive_technology() => Shown(notice =>
    {
        Assert.Empty(notice.Window.GetVisualDescendants().OfType<TextBlock>());
        Assert.StartsWith("game is blocked right now \u00B7 01:12:00 left", AutomationProperties.GetName(notice.Disc), StringComparison.Ordinal);
    });

    [Fact]
    public Task Service_that_does_not_answer_leaves_a_notice_without_a_ring() => Shown(
        notice =>
        {
            Assert.Contains("isn't answering", AutomationProperties.GetName(notice.Disc), StringComparison.Ordinal);
            notice.Move(OnDisc);
            notice.Pass(1000);
            Assert.Equal(0, notice.Disc.Ring);
            notice.Move(Outside);
            notice.Pass(5000);
            Assert.False(notice.Window.IsVisible);
        },
        unreachable: true);

    [Fact]
    public Task Closing_sinks_away_within_220_ms_even_when_asked_twice() => Shown(notice =>
    {
        notice.Move(OnDisc);
        notice.Pass(1000);
        notice.Window.Close();
        notice.Pass(50);
        notice.Window.Close();
        Assert.True(notice.Window.IsVisible);

        notice.Pass(170);
        Assert.False(notice.Window.IsVisible);
    });

    [Fact]
    public Task Closing_during_the_arrival_leaves_nothing_behind() => Shown(notice =>
    {
        notice.Pass(400);
        notice.Window.Close();
        notice.Pass(220);
        Assert.False(notice.Window.IsVisible);
    });

    [Fact]
    public Task Without_animations_everything_is_at_rest_at_once() => Shown(
        notice =>
        {
            Assert.Equal(notice.Disc.Settled, notice.Disc.Moon);
            Assert.Equal(1, notice.Disc.Opacity);
            notice.Move(OnDisc);
            Assert.Equal(1, notice.Disc.Ring);
            notice.Move(Outside);
            Assert.Equal(0, notice.Disc.Ring);

            notice.Window.Close();
            Assert.False(notice.Window.IsVisible);
        },
        animated: false);

    [Theory]
    [InlineData(20)]
    [InlineData(9.6)]
    public void Moon_covers_the_icon_once_and_never_turns_back(double settled)
    {
        double[] path = [.. Enumerable.Range(0, 101).Select(i => EclipseDisc.MoonAt(i / 100d, settled))];

        Assert.Equal(EclipseDisc.Rising, path[0]);
        Assert.Equal(settled, path[^1], 6);
        Assert.Equal(path.Order(), path);
        Assert.InRange(path.Count(position => Math.Abs(position) <= 1), 8, 40);
    }

    [Fact]
    public Task Toasts_glide_above_the_notice_and_come_back_when_it_leaves() => Shown(notice =>
    {
        ToastWindow toasts = new();
        toasts.Show();
        HeadlessUi.Layout(toasts);
        double Bottom() => toasts.Deck.TranslatePoint(new Point(0, toasts.Deck.Bounds.Height), toasts)!.Value.Y;
        double home = Bottom();

        Assert.Equal(ToastWindow.BlockNoticeTitle, notice.Window.Title);
        toasts.MakeRoom(notice.Window.Height, animated: true);
        HeadlessUi.Layout(toasts);
        Assert.True(Bottom() <= toasts.Height - notice.Window.Height, $"the deck ends at {Bottom()} of {toasts.Height}");

        toasts.MakeRoom(0, animated: true);
        HeadlessUi.Layout(toasts);
        Assert.Equal(home, Bottom());
        toasts.Close();
    });

    private static async Task Shown(Action<OpenNotice> test, bool unreachable = false, bool endless = false, bool animated = true) => await HeadlessUi.RunAsync(() =>
    {
        Application.Current!.Resources["ExeIcon"] = new FuncValueConverter<string?, IImage?>(_ => null);
        Motion.Override = animated;
        using IDisposable held = MotionFrames.Hold();
        var notice = new OpenNotice(unreachable, endless);
        try
        {
            test(notice);
        }
        finally
        {
            Motion.Override = false;
            notice.Window.Close();
            Motion.Override = null;
        }
    });

    private sealed class OpenNotice
    {
        private readonly FakeTimeProvider _time = new();
        private readonly FakeStubTicker _ticker = new();

        public OpenNotice(bool unreachable, bool endless)
        {
            ViewModel = new BlockScreenViewModel(new FakeStubService(unreachable, endless), new StubArguments(Path.Combine("Apps", "game.exe"), "AppScheduledBlock", "test"), _ticker, _time);
            ViewModel.InitializeCommand.Execute(null);
            Window = new BlockWindow(ViewModel);
            Window.Show();
            Dispatcher.UIThread.RunJobs();
        }

        public BlockScreenViewModel ViewModel { get; }

        public BlockWindow Window { get; }

        public EclipseDisc Disc => Window.GetVisualDescendants().OfType<EclipseDisc>().Single();

        public bool IsHit(Point point) => Window.InputHitTest(point) == Disc;

        public void Skip(TimeSpan time)
        {
            _time.Advance(time);
            _ticker.Raise();
        }

        public void Pass(int milliseconds)
        {
            for (int passed = 0; passed < milliseconds; passed += 10)
            {
                MotionFrames.Advance(TimeSpan.FromMilliseconds(10));
                _time.Advance(TimeSpan.FromMilliseconds(10));
                _ticker.Raise();
                Dispatcher.UIThread.RunJobs();
            }
        }

        public void Move(Point point)
        {
            Window.MouseMove(point);
            Dispatcher.UIThread.RunJobs();
        }

        public void Click(Point point)
        {
            Move(point);
            Window.MouseDown(point, MouseButton.Left);
            Window.MouseUp(point, MouseButton.Left);
            Dispatcher.UIThread.RunJobs();
        }
    }

    private sealed class FakeStubTicker : IStubTicker
    {
        public event EventHandler? Tick;

        public void Raise() => Tick?.Invoke(this, EventArgs.Empty);
    }

    private sealed class FakeStubService(bool unreachable, bool endless) : IStubService
    {
        public ValueTask<BlockInfoResponse> GetBlockInfoAsync(string blockId, CancellationToken cancellationToken) =>
            unreachable
                ? ValueTask.FromException<BlockInfoResponse>(new TimeoutException())
                : ValueTask.FromResult(new BlockInfoResponse("game.exe", new SessionStatusDto(SessionPhase.Active, Guid.NewGuid(), 4320, null, 2, 2, 600), true, endless ? null : 4320, endless ? null : 5760));
    }
}
