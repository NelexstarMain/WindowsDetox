using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Blocker.UI.Controls.Notices;
using Blocker.UI.Controls.Services;
using Microsoft.Extensions.Time.Testing;

namespace Blocker.UI.Controls.Tests;

public sealed class NoticeCardTests
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(6);

    private readonly FakeTimeProvider _time = new();
    private int _finished;

    [Fact]
    public Task It_finishes_once_when_its_time_is_over() => Moving(() =>
    {
        NoticeCard card = Arrived(Info);

        Live(Lifetime - TimeSpan.FromMilliseconds(1));
        Assert.Equal(0, _finished);

        Live(TimeSpan.FromMilliseconds(1));
        card.Dismiss();
        Live(Lifetime);
        Assert.Equal(1, _finished);
    });

    [Fact]
    public Task The_close_button_finishes_it_once() => Moving(() =>
    {
        NoticeCard card = Arrived(Info);
        Button close = card.GetVisualDescendants().OfType<Button>().Single(button => AutomationProperties.GetName(button) == "Dismiss");

        close.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        close.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Live(Lifetime);

        Assert.Equal(1, _finished);
    });

    [Fact]
    public Task A_card_the_owner_sends_away_does_not_finish_any_more() => Moving(() =>
    {
        NoticeCard card = Arrived(Info);

        _ = card.LeaveAsync();
        Live(Lifetime);

        Assert.Equal(0, _finished);
    });

    [Fact]
    public Task The_moon_shows_the_share_of_time_left() => Moving(() =>
    {
        NoticeCard card = Arrived(Info);
        Assert.Equal(1, Moon(card).Phase);

        Live(Lifetime / 4);
        Assert.Equal(0.75, Moon(card).Phase, 0.02);

        Live(Lifetime / 2);
        Assert.Equal(0.25, Moon(card).Phase, 0.02);

        Live(Lifetime / 4);
        Assert.Equal(0, Moon(card).Phase, 0.02);
    });

    [Fact]
    public Task Holding_it_stops_its_time_and_its_moon() => Moving(() =>
    {
        NoticeCard card = Arrived(Info);
        Live(Lifetime / 2);

        card.IsHeld = true;
        double phase = Moon(card).Phase;
        Live(Lifetime * 10);
        Assert.Equal((0, phase), (_finished, Moon(card).Phase));

        card.IsHeld = false;
        Live(Lifetime / 4);
        Assert.Equal(0, _finished);
        Assert.InRange(Moon(card).Phase, 0.2, 0.3);

        Live(Lifetime / 4);
        Assert.Equal(1, _finished);
    });

    [Fact]
    public Task A_card_held_before_it_arrives_waits() => Moving(() =>
    {
        NoticeCard card = Placed(Info);
        card.IsHeld = true;
        _ = card.ArriveAsync();
        Live(Lifetime * 2);

        Assert.Equal(0, _finished);
    });

    [Fact]
    public Task The_pointer_over_it_holds_it_even_when_the_deck_lets_go() => Moving(() =>
    {
        NoticeCard card = Arrived(Info);
        Window window = (Window)TopLevel.GetTopLevel(card)!;

        window.MouseMove(card.TranslatePoint(new Point(60, 30), window)!.Value);
        card.IsHeld = true;
        card.IsHeld = false;
        Live(Lifetime * 2);
        Assert.Equal(0, _finished);

        window.MouseMove(new Point(2, 2));
        Live(Lifetime);
        Assert.Equal(1, _finished);
    });

    [Fact]
    public Task The_countdown_is_written_in_minutes_and_seconds() => Moving(() =>
    {
        NoticeCard card = Arrived(Info with { Lifetime = TimeSpan.FromSeconds(62), ShowsCountdown = true });
        RollingText countdown = card.GetVisualDescendants().OfType<RollingText>().Single();
        Assert.Equal("1:02", countdown.Text);

        Live(TimeSpan.FromSeconds(3));
        Assert.Equal("0:59", countdown.Text);

        Live(TimeSpan.FromSeconds(59));
        Assert.Equal("0:00", countdown.Text);
    });

    [Fact]
    public Task It_comes_up_from_below_and_rests_within_half_a_second() => Moving(async () =>
    {
        NoticeCard card = Placed(Info);
        Task arrival = card.ArriveAsync();
        Assert.True(PaneTop(card) > card.Bounds.Height);
        Assert.Equal(0, Moon(card).Light);

        Film(490);

        await Done(arrival);
        Assert.InRange(PaneTop(card), -0.3, 0.3);
        Assert.Equal(1, Moon(card).Light);
        Film(400);
        Assert.Equal(0, PaneTop(card));
    });

    [Fact]
    public Task Leaving_while_it_arrives_bends_the_movement() => Moving(async () =>
    {
        NoticeCard card = Placed(Info);
        Task arrival = card.ArriveAsync();
        Film(100);
        double before = PaneTop(card);
        Film(10);
        double turn = PaneTop(card);
        double rise = before - turn;

        Task departure = card.LeaveAsync();
        Assert.Equal(turn, PaneTop(card));
        Film(10);
        Assert.InRange(turn - PaneTop(card), rise * 0.2, rise * 1.2);

        Film(200);
        await Done(departure);
        Assert.Equal(0, Scene(card).Opacity);
        Assert.Same(departure, card.LeaveAsync());
        Film(200);
        await Done(arrival);
        Assert.Equal(0, Scene(card).Opacity);
    });

    [Fact]
    public Task Without_animations_it_is_there_and_gone_at_once() => Still(() =>
    {
        NoticeCard card = Placed(Info with { IsMilestone = true });

        Assert.True(card.ArriveAsync().IsCompleted);
        Assert.Equal((0d, 1d, 1d), (PaneTop(card), Moon(card).Light, Scene(card).Opacity));

        Live(Lifetime / 2);
        Assert.Equal(0.5, Moon(card).Phase, 0.13);
        Live(Lifetime / 2);
        Assert.Equal(1, _finished);

        Assert.True(card.LeaveAsync().IsCompleted);
        Assert.Equal(0, Scene(card).Opacity);
    });

    [Fact]
    public Task Long_text_makes_it_taller_and_never_wider() => Moving(() =>
    {
        NoticeCard brief = Placed(Info with { Message = string.Empty });
        NoticeCard full = Placed(Info with { Message = string.Join(' ', Enumerable.Repeat("detox", 34)) });
        NoticeCard narrow = Placed(Info, width: 300);

        Assert.Equal((NoticeCard.WidestCard, NoticeCard.WidestCard, 300), (brief.Bounds.Width, full.Bounds.Width, narrow.Bounds.Width));
        Assert.True(full.Bounds.Height > brief.Bounds.Height + 50);
        Assert.Equal(Info.Title, AutomationProperties.GetName(brief));
        Assert.All(full.GetVisualDescendants().OfType<TextBlock>(), text => Assert.True(text.TextLayout.Height <= text.Bounds.Height + 0.5));
    });

    private static Notice Info => new("Set saved", "Deep work", NotificationSeverity.Info, Lifetime);

    private NoticeCard Arrived(Notice notice)
    {
        NoticeCard card = Placed(notice);
        _ = card.ArriveAsync();
        Film(1000);
        return card;
    }

    private NoticeCard Placed(Notice notice, double width = 600)
    {
        NoticeCard card = new(notice, _time) { VerticalAlignment = VerticalAlignment.Center };
        card.Finished += (_, _) => _finished++;
        HeadlessUi.Layout(card, width);
        return card;
    }

    private void Live(TimeSpan time)
    {
        _time.Advance(time);
        Dispatcher.UIThread.RunJobs();
    }

    private static MoonPhase Moon(NoticeCard card) => card.GetVisualDescendants().OfType<MoonPhase>().Single();

    private static Control Scene(NoticeCard card) => card.Child!;

    private static double PaneTop(NoticeCard card) =>
        card.GetVisualDescendants().OfType<Border>().Single(border => Glass.GetMaterial(border) == GlassMaterial.Paper).TranslatePoint(default, card)!.Value.Y;

    private static void Film(int milliseconds)
    {
        for (int passed = 0; passed < milliseconds; passed += 10)
        {
            MotionFrames.Advance(TimeSpan.FromMilliseconds(10));
        }
    }

    private static Task Done(Task movement) => movement.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

    private static Task Moving(Action test) => With(motion: true, () => Finished(test));

    private static Task Moving(Func<Task> test) => With(motion: true, test);

    private static Task Still(Action test) => With(motion: false, () => Finished(test));

    private static Task Finished(Action test)
    {
        test();
        return Task.CompletedTask;
    }

    private static Task With(bool motion, Func<Task> test) => HeadlessUi.RunAsync(async () =>
    {
        Motion.Override = motion;
        using IDisposable held = MotionFrames.Hold();
        try
        {
            await test();
        }
        finally
        {
            Motion.Override = null;
        }
    });
}
