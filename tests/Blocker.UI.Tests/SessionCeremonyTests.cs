using Avalonia.Controls;
using Blocker.Sdk.Session;
using Blocker.UI.Controls;
using Blocker.UI.Services;
using Blocker.UI.ViewModels;
using Blocker.UI.Views;
using Microsoft.Extensions.Time.Testing;

namespace Blocker.UI.Tests;

public sealed class SessionCeremonyTests
{
    private static readonly SessionSnapshot HalfHour = Snapshots.Active(TimeSpan.FromMinutes(30));

    [Theory]
    [InlineData(SessionAct.Start, true)]
    [InlineData(SessionAct.Open, true)]
    [InlineData(SessionAct.Pause, true)]
    [InlineData(SessionAct.Resume, true)]
    [InlineData(SessionAct.End, false)]
    public Task Every_act_lands_exactly_at_rest_without_a_last_jump(object act, bool running) => Filmed(() =>
    {
        SessionCeremony ceremony = new();
        ceremony.Play(running ? SessionAct.Idle : SessionAct.Running);
        SessionPose rest = running ? SessionPose.Running : SessionPose.Idle;

        ceremony.Play((SessionAct)act);
        Advance(SessionCeremony.Length((SessionAct)act) - TimeSpan.FromMilliseconds(5));
        SessionPose last = ceremony.Pose;
        Advance(TimeSpan.FromMilliseconds(5));

        Assert.Equal(rest, ceremony.Pose);
        Assert.InRange(Shown(last, rest), 0, 0.02);
    });

    [Fact]
    public Task The_ticks_light_up_before_the_arc_reaches_them() => Filmed(() =>
    {
        SessionCeremony ceremony = new();
        ceremony.Play(SessionAct.Start);
        for (int time = 20; time < 1000; time += 20)
        {
            Advance(TimeSpan.FromMilliseconds(20));
            Assert.True(ceremony.Pose.Wave > ceremony.Pose.Sweep, $"The arc overtakes the light after {time} ms.");
        }
    });

    [Fact]
    public Task A_start_cut_short_by_the_end_bends_and_never_jumps() => Filmed(() =>
    {
        SessionCeremony ceremony = new();
        ceremony.Play(SessionAct.Start);
        Advance(TimeSpan.FromMilliseconds(400));
        SessionPose before = ceremony.Pose;

        ceremony.Play(SessionAct.End);
        Assert.Equal(before, ceremony.Pose);
        for (int i = 0; i < 190; i++)
        {
            before = ceremony.Pose;
            Advance(TimeSpan.FromMilliseconds(8));
            Assert.InRange(Shown(before, ceremony.Pose), 0, 0.09);
        }

        Assert.Equal(SessionPose.Idle, ceremony.Pose);
    });

    [Fact]
    public Task Without_motion_every_act_shows_its_end_at_once() => Filmed(
        () =>
        {
            SessionCeremony ceremony = new();
            ceremony.Play(SessionAct.Start);
            Assert.Equal(SessionPose.Running, ceremony.Pose);
            ceremony.Play(SessionAct.End);
            Assert.Equal(SessionPose.Idle, ceremony.Pose);
        },
        motion: false);

    [Fact]
    public Task The_dial_glides_to_a_new_fraction_and_lands_on_it() => Filmed(() =>
    {
        GlassDial dial = new() { Fraction = 1, IsRunning = true, Pose = SessionPose.Running };
        HeadlessUi.Layout(dial, 320, 320);

        dial.Fraction = 0.4;
        Advance(TimeSpan.FromMilliseconds(100));
        Assert.InRange(dial.Level, 0.45, 0.99);

        Advance(TimeSpan.FromSeconds(2));
        Assert.Equal(0.4, dial.Level);
    });

    [Fact]
    public Task The_dial_keeps_its_level_when_the_session_ends_so_the_arc_can_run_home() => Filmed(() =>
    {
        GlassDial dial = new() { IsRunning = true, Fraction = 0.7 };
        HeadlessUi.Layout(dial, 320, 320);

        dial.IsRunning = false;
        dial.Fraction = 0;
        Advance(TimeSpan.FromSeconds(1));

        Assert.Equal(0.7, dial.Level);
    });

    [Fact]
    public Task A_session_that_starts_on_the_page_gets_the_whole_ceremony() => Filmed(() =>
    {
        Scene scene = new();
        scene.Open();
        scene.Connection.Push(HalfHour);
        Assert.Equal(SessionAct.Start, scene.Page.Ceremony.Act);

        scene.Connection.Push(HalfHour with { Phase = SessionPhase.EmergencyPass, EmergencyPassRemaining = TimeSpan.FromMinutes(5) });
        Assert.Equal(SessionAct.Pause, scene.Page.Ceremony.Act);

        scene.Connection.Push(HalfHour);
        Assert.Equal(SessionAct.Resume, scene.Page.Ceremony.Act);

        scene.Connection.Push(HalfHour with { Phase = SessionPhase.EmergencyPass, EmergencyPassRemaining = TimeSpan.FromMinutes(5) });
        scene.Connection.Push(SessionSnapshot.Idle);
        Assert.Equal(SessionAct.End, scene.Page.Ceremony.Act);
        scene.Close();
    });

    [Fact]
    public Task A_session_started_elsewhere_gets_it_when_the_page_opens_and_later_visits_are_short() => Filmed(() =>
    {
        Scene scene = new();
        scene.Connection.Push(HalfHour);
        scene.Open();
        Assert.Equal(SessionAct.Start, scene.Page.Ceremony.Act);

        scene.Window.Content = null;
        Assert.Equal(SessionPose.Running, scene.Page.Ceremony.Pose);
        scene.Window.Content = scene.Page;
        Assert.Equal(SessionAct.Open, scene.Page.Ceremony.Act);
        Assert.True(SessionCeremony.Length(SessionAct.Open) < TimeSpan.FromMilliseconds(600));
        scene.Close();
    });

    [Fact]
    public Task A_session_found_when_the_app_connects_is_not_a_start() => Filmed(() =>
    {
        Scene scene = new(connected: false);
        scene.Open();
        scene.Connection.Push(HalfHour);
        Assert.Equal(SessionAct.Open, scene.Page.Ceremony.Act);
        scene.Close();
    });

    private static double Shown(in SessionPose a, in SessionPose b) => new[]
    {
        Math.Abs(a.Sweep - b.Sweep),
        Math.Abs(a.Bead - b.Bead),
        Math.Abs(a.Lit - b.Lit),
        Math.Abs(a.Glow - b.Glow),
        Math.Abs(a.Haze - b.Haze),
        Math.Abs(a.Bank - b.Bank),
        Math.Abs(a.Wisps - b.Wisps),
        Math.Abs(a.Swell - b.Swell),
        Math.Max(a.Bank, a.Wisps) * Math.Abs(a.Spread - b.Spread),
        Math.Max(a.Bank, a.Wisps) * Math.Abs(a.Lift - b.Lift),
    }.Max();

    private static void Advance(TimeSpan time) => MotionFrames.Advance(time);

    private static Task Filmed(Action test, bool motion = true) => HeadlessUi.RunAsync(() =>
    {
        Motion.Override = motion;
        try
        {
            using IDisposable held = MotionFrames.Hold();
            test();
        }
        finally
        {
            Motion.Override = null;
        }
    });

    private sealed class Scene
    {
        public Scene(bool connected = true)
        {
            Connection.SetConnected(connected);
            FakeDialogService dialogs = new();
            FakeAppDialogs appDialogs = new();
            FakeSnackbarService snackbar = new();
            FakeTicker ticker = new();
            FakeTimeProvider time = new();
            Navigator navigator = new();
            SetupViewModel plan = new(Connection, new AllowlistViewModel(Connection, snackbar), dialogs, appDialogs, snackbar, navigator, ticker, time);
            Page = new DashboardPage(new DashboardViewModel(Connection, dialogs, appDialogs, snackbar, navigator, ticker, time, new WidgetBoardViewModel(new InMemoryWidgetLayoutStore(), navigator), plan));
        }

        public FakeServiceConnection Connection { get; } = new();

        public DashboardPage Page { get; }

        public Window Window { get; } = new() { Width = 1100, Height = 800 };

        public void Open()
        {
            Window.Content = Page;
            Window.Show();
        }

        public void Close() => Window.Close();
    }
}
