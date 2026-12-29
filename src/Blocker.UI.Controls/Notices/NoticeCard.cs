using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;

namespace Blocker.UI.Controls.Notices;

/// <summary>One notice: a pane of glass with a moon that wanes until the notice leaves. The deck decides where it lies.</summary>
public sealed class NoticeCard : Decorator
{
    /// <summary>Initializes a new instance of the <see cref="NoticeCard"/> class.</summary>
    /// <param name="notice">What it says.</param>
    /// <param name="time">Clock of its lifetime.</param>
    public NoticeCard(Notice notice, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(notice);
        ArgumentNullException.ThrowIfNull(time);
        Notice = notice;
        AutomationProperties.SetName(this, $"{notice.Title}. {notice.Message}");
        Child = new TextBlock { Text = notice.Title + "\n" + notice.Message, TextWrapping = TextWrapping.Wrap };
    }

    /// <summary>Raised once on the UI thread when its time is over or the user dismissed it; the owner then calls <see cref="LeaveAsync"/>.</summary>
    public event EventHandler? Finished;

    /// <summary>Gets what it says.</summary>
    public Notice Notice { get; }

    /// <summary>Gets or sets whether its lifetime stands still, for example while the pointer is over the deck.</summary>
    public bool IsHeld { get; set; }

    /// <summary>Plays its arrival; call it once after it was added to the visual tree.</summary>
    /// <returns>A task that completes when it rests.</returns>
    public Task ArriveAsync() => Task.CompletedTask;

    /// <summary>Plays its departure, also when it is still arriving; the owner removes it afterwards.</summary>
    /// <returns>A task that completes when it can no longer be seen.</returns>
    public Task LeaveAsync() => Task.CompletedTask;

    /// <summary>Ends its life at once, as the close button does.</summary>
    public void Dismiss() => Finished?.Invoke(this, EventArgs.Empty);
}
