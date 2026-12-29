using Avalonia;
using Blocker.Contracts;
using Blocker.Sdk.Session;
using Blocker.UI.Agent;
using Blocker.UI.Controls.Notices;
using Blocker.UI.Controls.Services;
using Blocker.UI.ViewModels;
using Microsoft.Extensions.Time.Testing;

namespace Blocker.UI.Tests;

public sealed class ServiceNoticesTests
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(8);

    [Fact]
    public void The_last_minute_of_a_pass_counts_down_for_exactly_the_time_left()
    {
        Notice notice = ServiceNotices.From(
            new NotificationDto("Pass ending", "Save your work", NotificationLevel.Warning, NotificationTopic.PassEnding),
            Snapshots.Pass(TimeSpan.FromMinutes(10), TimeSpan.FromSeconds(42)),
            Lifetime);

        Assert.Equal(new Notice("Pass ending", "Save your work", NotificationSeverity.Warning, TimeSpan.FromSeconds(42)) { ShowsCountdown = true, IsMilestone = true }, notice);
    }

    [Fact]
    public void A_session_that_ended_is_good_news()
    {
        NotificationDto ended = new("Session ended", "Everything is unlocked", NotificationLevel.Info, NotificationTopic.SessionEnded);

        Assert.Equal(NotificationSeverity.Success, ServiceNotices.From(ended, SessionSnapshot.Idle, Lifetime).Severity);
    }

    [Theory]
    [InlineData(NotificationTopic.Protection, NotificationLevel.Warning, false)]
    [InlineData(NotificationTopic.General, NotificationLevel.Info, false)]
    [InlineData(NotificationTopic.PassEnded, NotificationLevel.Info, false)]
    [InlineData(NotificationTopic.SessionEnded, NotificationLevel.Info, true)]
    public void Other_news_during_a_pass_stays_its_usual_time(NotificationTopic topic, NotificationLevel level, bool milestone)
    {
        Notice notice = ServiceNotices.From(new NotificationDto("t", "m", level, topic), Snapshots.Pass(TimeSpan.FromMinutes(10), TimeSpan.FromSeconds(42)), Lifetime);

        Assert.Equal((Lifetime, false, milestone), (notice.Lifetime, notice.ShowsCountdown, notice.IsMilestone));
    }

    [Theory]
    [InlineData(NotificationTopic.SessionEnded, true, false)]
    [InlineData(NotificationTopic.SessionEnded, false, true)]
    [InlineData(NotificationTopic.Protection, true, false)]
    [InlineData(NotificationTopic.General, true, true)]
    [InlineData(NotificationTopic.General, false, true)]
    public void The_agent_leaves_service_news_to_a_window_in_front(NotificationTopic topic, bool windowInFront, bool agentShows) =>
        Assert.Equal(agentShows, ServiceNotices.AgentShows(topic, windowInFront));

    [Theory]
    [InlineData(2u, @"C:\App\blocker.ui.exe", true)]
    [InlineData(1u, @"C:\App\Blocker.UI.exe", false)]
    [InlineData(2u, @"C:\App\Other.exe", false)]
    [InlineData(2u, null, false)]
    public void The_app_window_is_another_process_of_the_same_program(uint foreground, string? path, bool expected) =>
        Assert.Equal(expected, ServiceNotices.IsAppWindow(foreground, path, 1, @"C:\App\Blocker.UI.exe"));

    [Fact]
    public void The_window_shows_pushed_news_only_while_it_is_in_front()
    {
        FakeServiceConnection connection = new();
        FakeSnackbarService snackbar = new();
        bool active = false;
        PluginsViewModel plugins = new(connection, new FakeDialogService(), new FakeAppDialogs(), new FakeFileDialogs(), new FakeSnackbarService());
        _ = new ShellViewModel(connection, plugins, snackbar, new FakeTimeProvider(), () => active);
        NotificationDto ended = new("Session ended", "Well done", NotificationLevel.Info, NotificationTopic.SessionEnded);

        connection.Notify(ended);
        Assert.Empty(snackbar.Notices);

        active = true;
        connection.Notify(ended);
        Notice notice = Assert.Single(snackbar.Notices);
        Assert.Equal((TimeSpan.FromSeconds(4), true), (notice.Lifetime, notice.IsMilestone));
    }

    [Fact]
    public void A_notification_without_a_topic_is_general()
    {
        using System.Text.Json.JsonDocument json = System.Text.Json.JsonDocument.Parse("""{"title":"t","message":"m","level":"Info"}""");

        Assert.Equal(NotificationTopic.General, IpcJson.FromElement<NotificationDto>(json.RootElement).Topic);
    }

    [Theory]
    [InlineData(1.0, 1464, 320, 720)]
    [InlineData(1.5, 1236, 0, 693.33)]
    public Task The_toast_window_sits_in_the_corner_of_the_work_area_and_fits_into_it(double scaling, int x, int y, double height) => HeadlessUi.RunAsync(() =>
    {
        (PixelPoint position, double fitted) = ToastWindow.Place(new PixelRect(0, 0, 1920, 1040), scaling, 456, 720);

        Assert.Equal(new PixelPoint(x, y), position);
        Assert.Equal(height, fitted, 0.01);
    });
}
