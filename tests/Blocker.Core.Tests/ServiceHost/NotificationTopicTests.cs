using Blocker.Contracts;
using Blocker.Core.Orchestration;
using Blocker.Core.ServiceHost;

namespace Blocker.Core.Tests.ServiceHost;

public sealed class NotificationTopicTests
{
    [Theory]
    [InlineData(EnforcementNotificationKind.PassEndingSoon, NotificationTopic.PassEnding)]
    [InlineData(EnforcementNotificationKind.PassEnded, NotificationTopic.PassEnded)]
    [InlineData(EnforcementNotificationKind.SessionEnded, NotificationTopic.SessionEnded)]
    public void A_notification_says_what_happened(EnforcementNotificationKind kind, NotificationTopic topic) =>
        Assert.Equal(topic, NotificationPump.Map(new EnforcementNotification(kind, "text")).Topic);
}
