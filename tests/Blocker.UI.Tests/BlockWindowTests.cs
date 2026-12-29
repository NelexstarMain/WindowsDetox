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
    private static readonly Point OnDisc = new(404, 56);
    private static readonly Point OnDrawer = new(150, 40);
    private static readonly Point Outside = new(4, 4);

    [Fact]
    public Task Notice_never_takes_the_focus() => Shown(notice =>
    {
        Assert.True(notice.Window.IsVisible);
        Assert.False(notice.Window.ShowActivated);
    });

    [Fact]
    public Task Eclipse_ends_within_900_ms_and_then_the_drawer_shows_itself_once() => Shown(notice =>
    {
        notice.Pass(840);
        Assert.Equal(notice.Disc.Settled, notice.Disc.Moon);
        Assert.Equal(1, notice.Disc.Flare);
        Assert.True(notice.ViewModel.IsRevealed);

        notice.Pass(600);
        Assert.InRange(notice.Drawer.Open, 0.99, 1.01);

        notice.Pass(2500);
        Assert.Equal(0, notice.Drawer.Open);
        Assert.True(notice.Window.IsVisible);
    });

    [Fact]
    public Task Notice_leaves_after_its_time_but_not_under_the_pointer() => Shown(notice =>
    {
        notice.Move(OnDisc);
        notice.Pass(7000);
        Assert.True(notice.Window.IsVisible);
        Assert.Equal(1, notice.Drawer.Open);

        notice.Move(Outside);
        notice.Pass(1900);
        Assert.True(notice.Window.IsVisible);

        notice.Pass(500);
        Assert.False(notice.Window.IsVisible);
    });

    [Fact]
    public Task Drawer_turns_round_halfway_without_a_jump() => Shown(notice =>
    {
        notice.Rest();
        notice.Move(OnDisc);
        notice.Pass(120);
        double before = notice.Drawer.Open;
        Assert.InRange(before, 0.1, 0.9);

        notice.Move(Outside);
        Assert.Equal(before, notice.Drawer.Open);
        notice.Pass(10);
        Assert.InRange(notice.Drawer.Open, before - 0.02, before + 0.06);

        notice.Pass(80);
        double folding = notice.Drawer.Open;
        notice.Move(OnDisc);
        Assert.Equal(folding, notice.Drawer.Open);
        notice.Pass(800);
        Assert.Equal(1, notice.Drawer.Open);
    });

    [Fact]
    public Task Drawer_starts_softly_and_is_out_within_420_ms() => Shown(notice =>
    {
        notice.Rest();
        notice.Move(OnDisc);
        notice.Pass(30);
        Assert.InRange(notice.Drawer.Open, 0.001, 0.12);
        notice.Pass(390);
        Assert.InRange(notice.Drawer.Open, 0.98, 1.02);
    });

    [Fact]
    public Task Nothing_in_the_drawer_is_ever_seen_behind_the_disc() => Shown(notice =>
    {
        notice.Rest();
        notice.Move(OnDisc);
        double disc = notice.Window.Bounds.Width - 32 - EclipseDisc.Diameter;
        for (int passed = 0; passed < 700; passed += 10)
        {
            notice.Pass(10);
            notice.Window.UpdateLayout();
            foreach (Control part in notice.Drawer.Parts.Where(part => part.IsEffectivelyVisible && part.Opacity > 0.03))
            {
                double right = part.TranslatePoint(new Point(part.Bounds.Width, 0), notice.Window)!.Value.X;
                Assert.True(right <= disc + 1, $"{part.Name} reaches {right:0.0} at {passed} ms, the disc starts at {disc}");
            }
        }

        Assert.All(notice.Drawer.Parts.Where(part => part.IsEffectivelyVisible), part => Assert.Equal(1, part.Opacity));
    });

    [Fact]
    public Task Clicking_the_notice_opens_nothing() => Shown(notice =>
    {
        notice.PullOut();
        Size size = notice.Window.ClientSize;
        Rect drawer = notice.Drawer.Shown;
        foreach (Point point in new[] { OnDrawer, OnDisc })
        {
            notice.Click(point);
            notice.Pass(400);
        }

        Assert.Equal(size, notice.Window.ClientSize);
        Assert.Equal(drawer, notice.Drawer.Shown);
        Assert.False(notice.ViewModel.IsConfirming);
        Assert.True(notice.Window.IsVisible);
    });

    [Fact]
    public Task Only_the_drawn_glass_can_be_hit() => Shown(notice =>
    {
        notice.Rest();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Assert.False(notice.IsHit(OnDrawer));
        Assert.True(notice.IsHit(OnDisc));
        Assert.False(notice.IsHit(new Point(OnDisc.X - 28, OnDisc.Y - 28)));
    });

    [Fact]
    public Task Actions_show_only_while_the_pointer_is_over_the_drawer() => Shown(notice =>
    {
        Control actions = notice.Find("Actions");
        notice.Pass(1500);
        Assert.Equal(0, actions.Opacity);

        notice.Move(OnDrawer);
        notice.Pass(300);
        Assert.Equal(1, actions.Opacity);

        notice.Move(OnDisc);
        notice.Pass(300);
        Assert.Equal(0, actions.Opacity);
    });

    [Fact]
    public Task Drawer_says_the_name_and_keeps_the_sentence_for_assistive_technology() => Shown(notice =>
    {
        notice.Pass(1500);
        string[] seen = [.. notice.Window.GetVisualDescendants().OfType<TextBlock>().Where(text => text.IsEffectivelyVisible).Select(text => text.Text ?? string.Empty)];

        Assert.Contains("game", seen);
        Assert.DoesNotContain(seen, text => text.Contains("blocked", StringComparison.OrdinalIgnoreCase) || text.Contains("left", StringComparison.OrdinalIgnoreCase));
        Assert.StartsWith("game is blocked right now \u00B7 1:11:5", AutomationProperties.GetName(notice.Find("Words")), StringComparison.Ordinal);
    });

    [Fact]
    public Task Confirming_happens_in_place_and_keeps_the_drawer_out() => Shown(notice =>
    {
        notice.PullOut();
        Rect drawer = notice.Drawer.Shown;

        notice.ViewModel.UseEmergencyExitCommand.Execute(null);
        notice.Pass(60);
        Assert.True(notice.Find("Face").IsVisible && notice.Find("Question").IsVisible);
        notice.Pass(240);
        Assert.False(notice.Find("Face").IsVisible);
        Assert.Equal(1, notice.Find("Question").Opacity);

        notice.Move(Outside);
        notice.Pass(9000);
        Assert.True(notice.Window.IsVisible);
        Assert.Equal(drawer, notice.Drawer.Shown);

        notice.ViewModel.CancelEmergencyExitCommand.Execute(null);
        notice.Pass(300);
        Assert.True(notice.Find("Face").IsVisible);
        Assert.False(notice.Find("Question").IsVisible);
    });

    [Fact]
    public Task Result_of_the_emergency_exit_takes_the_place_of_the_name() => Shown(notice =>
    {
        notice.Rest();
        notice.ViewModel.UseEmergencyExitCommand.Execute(null);
        notice.ViewModel.ConfirmEmergencyExitCommand.Execute(null);
        notice.Pass(800);

        Assert.Equal("Blocking is paused. Open the app again.", notice.ViewModel.Message);
        Assert.InRange(notice.Drawer.Open, 0.99, 1.01);
        Assert.False(notice.ViewModel.CanUseEmergencyExit);

        notice.Pass(3000);
        Assert.False(notice.Window.IsVisible);
    });

    [Fact]
    public Task Service_that_does_not_answer_is_said_in_the_drawer() => Shown(
        notice =>
        {
            Assert.NotNull(notice.ViewModel.Message);
            Assert.False(notice.ViewModel.CanUseEmergencyExit);
            notice.Pass(9500);
            Assert.True(notice.Window.IsVisible);
            notice.Pass(1000);
            Assert.False(notice.Window.IsVisible);
        },
        unreachable: true);

    [Fact]
    public Task Closing_folds_away_within_220_ms_even_when_asked_twice() => Shown(notice =>
    {
        notice.PullOut();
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
        Assert.False(notice.ViewModel.IsAnnouncing);
    });

    [Fact]
    public Task Without_animations_everything_is_at_rest_at_once() => Shown(
        notice =>
        {
            Assert.Equal(notice.Disc.Settled, notice.Disc.Moon);
            Assert.Equal(1, notice.Find("Strip").Opacity);
            Assert.Equal(1, notice.Drawer.Open);
            Assert.All(notice.Drawer.Parts, part => Assert.Equal(1, part.Opacity));

            notice.Pass(2500);
            Assert.Equal(0, notice.Drawer.Open);

            notice.Window.Close();
            Assert.False(notice.Window.IsVisible);
        },
        animated: false);

    [Theory]
    [InlineData(29)]
    [InlineData(14)]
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

    private static async Task Shown(Action<OpenNotice> test, bool unreachable = false, bool animated = true) => await HeadlessUi.RunAsync(() =>
    {
        Application.Current!.Resources["ExeIcon"] = new FuncValueConverter<string?, IImage?>(_ => null);
        Motion.Override = animated;
        using IDisposable held = MotionFrames.Hold();
        var notice = new OpenNotice(unreachable);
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

        public OpenNotice(bool unreachable)
        {
            ViewModel = new BlockScreenViewModel(new FakeStubService(unreachable), new StubArguments(@"C:\Apps\game.exe", "AppScheduledBlock", "test"), _ticker, _time);
            ViewModel.InitializeCommand.Execute(null);
            Window = new BlockWindow(ViewModel);
            Window.Show();
            Dispatcher.UIThread.RunJobs();
        }

        public BlockScreenViewModel ViewModel { get; }

        public BlockWindow Window { get; }

        public GlassDrawer Drawer => Window.GetVisualDescendants().OfType<GlassDrawer>().Single();

        public EclipseDisc Disc => Window.GetVisualDescendants().OfType<EclipseDisc>().Single();

        public Control Find(string name) => Window.GetVisualDescendants().OfType<Control>().Single(control => control.Name == name);

        public bool IsHit(Point point) => Window.InputHitTest(point) is Visual hit && hit.GetSelfAndVisualAncestors().Contains(Find("Strip"));

        public void Rest() => Pass(4000);

        public void PullOut()
        {
            Rest();
            Move(OnDisc);
            Pass(800);
            Move(OnDrawer);
            Pass(300);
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

    private sealed class FakeStubService(bool unreachable) : IStubService
    {
        public event EventHandler<SessionSnapshot>? SessionChanged
        {
            add { }
            remove { }
        }

        public ValueTask<BlockInfoResponse> GetBlockInfoAsync(string blockId, CancellationToken cancellationToken) =>
            unreachable
                ? ValueTask.FromException<BlockInfoResponse>(new TimeoutException())
                : ValueTask.FromResult(new BlockInfoResponse("game.exe", new SessionStatusDto(SessionPhase.Active, Guid.NewGuid(), 4320, null, 2, 2, 600)));

        public ValueTask<EmergencyPassResponse> UseEmergencyPassAsync(CancellationToken cancellationToken) =>
            ValueTask.FromResult(new EmergencyPassResponse(EmergencyPassOutcome.Started, new SessionStatusDto(SessionPhase.EmergencyPass, Guid.NewGuid(), 4320, 300, 1, 2, 600)));
    }
}
