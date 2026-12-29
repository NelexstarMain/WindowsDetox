using Avalonia.Threading;
using Blocker.UI.Controls.Notices;

namespace Blocker.UI.Controls.Services;

/// <summary>Severity of a notice.</summary>
public enum NotificationSeverity
{
    /// <summary>Neutral information.</summary>
    Info,

    /// <summary>A completed action.</summary>
    Success,

    /// <summary>Something needs attention.</summary>
    Warning,

    /// <summary>Something failed.</summary>
    Error,
}

/// <summary>In-app dialogs. Apps use this instead of <c>MessageBox</c>.</summary>
public interface IDialogService
{
    /// <summary>Sets the host that shows dialogs, usually a <see cref="DialogHost"/> at the root of the main window.</summary>
    /// <param name="host">The dialog host.</param>
    void SetHost(DialogHost host);

    /// <summary>Shows a dialog with custom content and waits for the button the user chose.</summary>
    /// <param name="content">The body: a string, or any control.</param>
    /// <param name="title">Dialog title.</param>
    /// <param name="primaryText">Primary button text; empty for none.</param>
    /// <param name="closeText">Close button text; empty for none.</param>
    /// <param name="cancellationToken">Closes the dialog when cancelled.</param>
    /// <returns>The chosen button.</returns>
    Task<DialogResult> ShowAsync(object content, string title, string primaryText = "", string closeText = "", CancellationToken cancellationToken = default);

    /// <summary>Shows a message with a single close button.</summary>
    /// <param name="title">Dialog title.</param>
    /// <param name="message">Message text.</param>
    /// <param name="closeText">Close button text.</param>
    /// <param name="cancellationToken">Cancels the dialog.</param>
    /// <returns>A task that completes when the dialog closes.</returns>
    Task ShowMessageAsync(string title, string message, string closeText = "Close", CancellationToken cancellationToken = default);

    /// <summary>Asks for confirmation.</summary>
    /// <param name="title">Dialog title.</param>
    /// <param name="message">Message text.</param>
    /// <param name="confirmText">Confirm button text; name the action, for example "Start session".</param>
    /// <param name="cancelText">Cancel button text.</param>
    /// <param name="cancellationToken">Cancels the dialog.</param>
    /// <returns><see langword="true"/> when the user confirmed.</returns>
    Task<bool> ConfirmAsync(string title, string message, string confirmText, string cancelText = "Cancel", CancellationToken cancellationToken = default);
}

/// <summary>Transient notifications.</summary>
public interface ISnackbarService
{
    /// <summary>Sets the deck that shows the notices, usually at the bottom right of the main window.</summary>
    /// <param name="presenter">The deck.</param>
    void SetPresenter(NoticeDeck presenter);

    /// <summary>Shows a notification.</summary>
    /// <param name="title">Title.</param>
    /// <param name="message">Message text.</param>
    /// <param name="severity">Severity.</param>
    /// <param name="timeout">Display time; <see langword="null"/> uses four seconds, eight for errors.</param>
    void Show(string title, string message, NotificationSeverity severity = NotificationSeverity.Info, TimeSpan? timeout = null);

    /// <summary>Shows a notice.</summary>
    /// <param name="notice">The notice.</param>
    void Show(Notice notice);
}

/// <summary>Shows dialogs in the <see cref="DialogHost"/> of the main window.</summary>
public sealed class BlockerDialogService : IDialogService
{
    private DialogHost? _host;

    /// <inheritdoc />
    public void SetHost(DialogHost host) => _host = host;

    /// <inheritdoc />
    public async Task ShowMessageAsync(string title, string message, string closeText = "Close", CancellationToken cancellationToken = default) =>
        _ = await ShowAsync(message, title, string.Empty, closeText, cancellationToken);

    /// <inheritdoc />
    public async Task<bool> ConfirmAsync(string title, string message, string confirmText, string cancelText = "Cancel", CancellationToken cancellationToken = default) =>
        await ShowAsync(message, title, confirmText, cancelText, cancellationToken) == DialogResult.Primary;

    /// <inheritdoc />
    public Task<DialogResult> ShowAsync(object content, string title, string primaryText = "", string closeText = "", CancellationToken cancellationToken = default)
    {
        DialogHost host = _host ?? throw new InvalidOperationException("The DialogHost was never set");
        return Dispatcher.UIThread.CheckAccess()
            ? host.ShowAsync(content, title, primaryText, closeText, cancellationToken)
            : Dispatcher.UIThread.InvokeAsync(() => host.ShowAsync(content, title, primaryText, closeText, cancellationToken));
    }
}

/// <summary>Shows notifications in the <see cref="NoticeDeck"/> of the main window.</summary>
public sealed class BlockerSnackbarService : ISnackbarService
{
    private static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(4);
    private static readonly TimeSpan ErrorTimeout = TimeSpan.FromSeconds(8);

    private readonly TimeProvider _time;
    private NoticeDeck? _deck;

    /// <summary>Initializes a new instance of the <see cref="BlockerSnackbarService"/> class.</summary>
    /// <param name="time">Clock of the countdowns; the system clock when <see langword="null"/>.</param>
    public BlockerSnackbarService(TimeProvider? time = null) => _time = time ?? TimeProvider.System;

    /// <inheritdoc />
    public void SetPresenter(NoticeDeck presenter) => _deck = presenter;

    /// <inheritdoc />
    public void Show(string title, string message, NotificationSeverity severity = NotificationSeverity.Info, TimeSpan? timeout = null) =>
        Show(new Notice(title, message, severity, timeout ?? (severity == NotificationSeverity.Error ? ErrorTimeout : DefaultTimeout)));

    /// <inheritdoc />
    public void Show(Notice notice)
    {
        NoticeDeck deck = _deck ?? throw new InvalidOperationException("The NoticeDeck was never set");
        if (Dispatcher.UIThread.CheckAccess())
        {
            _ = deck.Show(notice, _time);
        }
        else
        {
            Dispatcher.UIThread.Post(() => deck.Show(notice, _time));
        }
    }
}
