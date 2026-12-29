using Avalonia;
using Avalonia.Threading;
using Blocker.UI.Controls.Notices;

namespace Blocker.UI.Agent;

/// <summary>Shows agent toasts on the UI thread.</summary>
internal interface IToastPresenter
{
    /// <summary>Shows a notice on the desktop.</summary>
    /// <param name="notice">The notice.</param>
    void Show(Notice notice);
}

/// <summary>
/// Keeps one <see cref="ToastWindow"/> for all toasts on screen: it opens for the first and closes after the last has left. While it is
/// open, the pointer position is checked so that clicks on its empty parts reach the windows behind it.
/// </summary>
internal sealed class ToastPresenter(TimeProvider time) : IToastPresenter
{
    private static readonly TimeSpan PointerCheck = TimeSpan.FromMilliseconds(30);

    private ToastWindow? _window;
    private DispatcherTimer? _timer;

    /// <inheritdoc />
    public void Show(Notice notice)
    {
        ToastWindow window = _window ?? Open();
        _ = window.Deck.Show(notice, time);
    }

    private ToastWindow Open()
    {
        ToastWindow window = new();
        _window = window;
        window.PlaceBottomRight();
        window.Show();
        window.PlaceBottomRight();
        window.ClearBlockNotice(animated: false);
        window.PassClicksThrough();

        DispatcherTimer timer = new(DispatcherPriority.Background) { Interval = PointerCheck };
        timer.Tick += (_, _) =>
        {
            window.PlaceBottomRight();
            window.ClearBlockNotice(animated: true);
            window.PassClicksThrough();
        };
        _timer = timer;
        timer.Start();
        window.Deck.Emptied += (_, _) => Close();
        return window;
    }

    private void Close()
    {
        _timer?.Stop();
        _timer = null;
        _window?.Close();
        _window = null;
    }
}
