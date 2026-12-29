using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Blocker.UI.Controls.Notices;
using Blocker.UI.Controls.Services;
using Microsoft.Extensions.Time.Testing;

namespace Blocker.UI.Controls.Tests;

public sealed class NoticeDeckTests
{
    [Fact]
    public Task The_newest_lies_in_front_and_two_older_ones_peek_out_behind_it() => Still(stage =>
    {
        NoticeCard[] cards = stage.Show("one", "two", "three", "four");

        Rect front = stage.Of(cards[3]);
        Assert.Equal(front.Top - 10, stage.Of(cards[2]).Top, 0.5);
        Assert.Equal(front.Top - 20, stage.Of(cards[1]).Top, 0.5);
        Assert.Equal(front.Width * 0.95, stage.Of(cards[2]).Width, 0.5);
        Assert.Equal(front.Width * 0.90, stage.Of(cards[1]).Width, 0.5);
        Assert.Equal(front.Center.X, stage.Of(cards[1]).Center.X, 0.5);
        Assert.Equal([0d, 1, 1, 1], cards.Select(Opacity));
    });

    [Fact]
    public Task A_taller_card_behind_never_sticks_out_below_the_front_one() => Still(stage =>
    {
        NoticeCard tall = stage.Show(new Notice("tall", string.Join(' ', Enumerable.Repeat("words", 60)), NotificationSeverity.Info, Life));
        NoticeCard front = stage.Show("short")[0];

        Assert.True(stage.Of(tall).Bottom <= stage.Of(front).Bottom + 0.5);
    });

    [Fact]
    public Task While_folded_time_runs_for_the_front_card_and_for_countdowns_only() => Still(stage =>
    {
        NoticeCard countdown = stage.Show(new Notice("pass", "ends", NotificationSeverity.Warning, Life) { ShowsCountdown = true });
        NoticeCard[] cards = stage.Show("one", "two");

        Assert.False(countdown.IsHeld);
        Assert.True(cards[0].IsHeld);
        Assert.False(cards[1].IsHeld);
        Assert.False(cards[0].IsHitTestVisible);
        Assert.True(cards[1].IsHitTestVisible);
    });

    [Fact]
    public Task Nothing_covers_a_countdown() => Still(stage =>
    {
        NoticeCard countdown = stage.Show(new Notice("pass", "ends", NotificationSeverity.Warning, Life) { ShowsCountdown = true });
        NoticeCard[] cards = stage.Show("one", "two");

        Assert.Equal(stage.Of(countdown).Top - 8, stage.Of(cards[1]).Bottom, 0.5);
        Assert.Equal(stage.Of(cards[1]).Top - 10, stage.Of(cards[0]).Top, 0.5);
        Assert.True(countdown.IsHitTestVisible);
    });

    [Fact]
    public Task The_pointer_fans_the_deck_into_a_column_that_holds_every_card_and_survives_the_gaps() => Still(stage =>
    {
        NoticeCard[] cards = stage.Show("one", "two", "three");

        stage.PointAt(stage.Of(cards[2]).Center);

        Assert.Equal(stage.Of(cards[2]).Top - 8, stage.Of(cards[1]).Bottom, 0.5);
        Assert.Equal(stage.Of(cards[1]).Top - 8, stage.Of(cards[0]).Bottom, 0.5);
        Assert.All(cards, card => Assert.True(card.IsHeld && card.IsHitTestVisible));

        stage.PointAt(new Point(stage.Of(cards[1]).Center.X, stage.Of(cards[1]).Bottom + 4));
        Assert.All(cards, card => Assert.True(card.IsHeld));

        stage.PointAt(new Point(5, 5));
        Assert.False(cards[2].IsHeld);
        Assert.Equal(stage.Of(cards[2]).Top - 10, stage.Of(cards[1]).Top, 0.5);
    });

    [Fact]
    public Task A_card_dismissed_from_the_middle_lets_the_others_close_the_gap() => Still(stage =>
    {
        NoticeCard[] cards = stage.Show("one", "two", "three");
        stage.PointAt(stage.Of(cards[2]).Center);
        double middle = stage.Of(cards[1]).Bottom;

        cards[1].Dismiss();
        stage.Settle();

        Assert.Equal([cards[0], cards[2]], stage.Deck.Cards);
        Assert.DoesNotContain(cards[1], stage.Deck.GetVisualDescendants());
        Assert.Equal(middle, stage.Of(cards[0]).Bottom, 0.5);
        Assert.True(cards[0].IsHeld);
    });

    [Fact]
    public Task An_identical_notice_takes_the_place_of_the_one_still_shown() => Still(stage =>
    {
        NoticeCard[] cards = stage.Show("one", "two");

        NoticeCard again = stage.Show("one")[0];

        Assert.NotSame(cards[0], again);
        Assert.Equal([again, cards[1]], stage.Deck.Cards);
        Assert.Null(cards[0].GetVisualParent());
        Assert.True(again.IsHeld);
        cards[0].Dismiss();
        Assert.Equal(2, stage.Deck.Cards.Count);
    });

    [Fact]
    public Task The_oldest_beyond_eight_is_dropped_but_never_a_countdown() => Still(stage =>
    {
        NoticeCard countdown = stage.Show(new Notice("pass", "ends", NotificationSeverity.Warning, Life) { ShowsCountdown = true });

        NoticeCard[] cards = stage.Show("1", "2", "3", "4", "5", "6", "7", "8");

        Assert.Equal([countdown, .. cards[1..]], stage.Deck.Cards);
    });

    [Fact]
    public Task A_fanned_column_taller_than_the_room_keeps_the_oldest_behind_its_top() => Still(stage =>
    {
        NoticeCard[] cards = stage.Show("1", "2", "3", "4", "5", "6", "7", "8");

        stage.PointAt(stage.Of(cards[7]).Center);

        Assert.Equal(8, stage.Deck.Cards.Count);
        Assert.Equal(0, Opacity(cards[0]));
        Assert.All(cards.Where(card => Opacity(card) > 0), card => Assert.True(stage.Of(card).Top >= 0));
    }, height: 220);

    [Fact]
    public Task The_deck_reports_when_the_last_card_has_left() => Still(stage =>
    {
        NoticeCard[] cards = stage.Show("one", "two");
        int emptied = 0;
        stage.Deck.Emptied += (_, _) => emptied++;

        cards[0].Dismiss();
        stage.Settle();
        Assert.Equal(0, emptied);

        cards[1].Dismiss();
        stage.Settle();
        Assert.Equal(1, emptied);
    });

    [Fact]
    public Task The_card_that_replaces_an_identical_one_starts_a_new_lifetime() => Still(stage =>
    {
        _ = stage.Show("one");
        stage.Pass(TimeSpan.FromSeconds(3));
        _ = stage.Show("one");

        stage.Pass(TimeSpan.FromSeconds(3));
        _ = Assert.Single(stage.Deck.Cards);
        stage.Pass(TimeSpan.FromSeconds(2));
        Assert.Empty(stage.Deck.Cards);
    });

    [Fact]
    public Task A_countdown_under_the_pointer_still_tells_the_real_time() => Still(stage =>
    {
        NoticeCard countdown = stage.Show(new Notice("pass", "ends", NotificationSeverity.Warning, Life) { ShowsCountdown = true });
        stage.PointAt(stage.Of(countdown).Center);

        stage.Pass(Life + TimeSpan.FromSeconds(1));

        Assert.Empty(stage.Deck.Cards);
    });

    [Fact]
    public Task Keyboard_focus_fans_the_deck_and_dismisses() => Still(stage =>
    {
        NoticeCard[] cards = stage.Show("one", "two");
        Button close = cards[0].GetVisualDescendants().OfType<Button>().Single();

        Assert.True(close.Focus(NavigationMethod.Tab));
        stage.Settle();

        Assert.All(cards, card => Assert.True(card.IsHeld));
        Assert.Equal(stage.Of(cards[1]).Top - 8, stage.Of(cards[0]).Bottom, 0.5);

        stage.Press(Key.Space);

        Assert.Equal([cards[1]], stage.Deck.Cards);
        Assert.False(cards[1].IsHeld);
    });

    [Fact]
    public Task A_newcomer_makes_the_older_card_move_back_and_not_jump() => HeadlessUi.RunAsync(() =>
    {
        Motion.Override = true;
        using IDisposable held = MotionFrames.Hold();
        try
        {
            Stage stage = new(400);
            NoticeCard first = stage.Show("one")[0];
            double start = stage.Of(first).Width;

            _ = stage.Show("two");

            Assert.Equal(start, stage.Of(first).Width, 0.5);
            MotionFrames.Advance(TimeSpan.FromMilliseconds(100));
            Assert.InRange(stage.Of(first).Width, (start * 0.95) + 0.5, start - 0.5);
            MotionFrames.Advance(TimeSpan.FromSeconds(2));
            Assert.Equal(start * 0.95, stage.Of(first).Width, 0.5);
        }
        finally
        {
            Motion.Override = null;
        }
    });

    private static readonly TimeSpan Life = TimeSpan.FromSeconds(4);

    // The slot around the card carries the opacity.
    private static double Opacity(NoticeCard card) => ((Control)card.GetVisualParent()!).Opacity;

    private static Task Still(Action<Stage> test, double height = 400) => HeadlessUi.RunAsync(() =>
    {
        Motion.Override = false;
        try
        {
            test(new Stage(height));
        }
        finally
        {
            Motion.Override = null;
        }
    });

    private sealed class Stage
    {
        private readonly Window _window;
        private readonly FakeTimeProvider _time = new();

        public Stage(double height)
        {
            _window = new Window { Width = 600, Height = height, Content = Deck };
            _window.Show();
            Settle();
        }

        public NoticeDeck Deck { get; } = new();

        public NoticeCard Show(Notice notice)
        {
            NoticeCard card = Deck.Show(notice, _time);
            Settle();
            return card;
        }

        public NoticeCard[] Show(params string[] titles) =>
            [.. titles.Select(title => Show(new Notice(title, "message", NotificationSeverity.Info, Life)))];

        public Rect Of(NoticeCard card) => new Rect(card.Bounds.Size).TransformToAABB(card.TransformToVisual(_window)!.Value);

        public void PointAt(Point point)
        {
            _window.MouseMove(point);
            Settle();
        }

        public void Pass(TimeSpan time)
        {
            _time.Advance(time);
            Settle();
        }

        public void Press(Key key)
        {
            _window.KeyPressQwerty(key == Key.Space ? PhysicalKey.Space : PhysicalKey.Enter, RawInputModifiers.None);
            _window.KeyReleaseQwerty(key == Key.Space ? PhysicalKey.Space : PhysicalKey.Enter, RawInputModifiers.None);
            Settle();
        }

        public void Settle()
        {
            Dispatcher.UIThread.RunJobs();
            _window.UpdateLayout();
            Dispatcher.UIThread.RunJobs();
        }
    }
}
