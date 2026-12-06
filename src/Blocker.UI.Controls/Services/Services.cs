using Wpf.Ui;
using Wpf.Ui.Controls;
using Wpf.Ui.Extensions;

namespace Blocker.UI.Controls.Services;

/// <summary>Severity of a snackbar notification.</summary>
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
    /// <summary>Sets the host that shows dialogs, usually a <c>ContentDialogHost</c> at the root of the main window.</summary>
    /// <param name="host">The dialog host.</param>
    void SetHost(ContentDialogHost host);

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
    /// <summary>Sets the presenter that hosts snackbars, usually at the bottom of the main window.</summary>
    /// <param name="presenter">The presenter.</param>
    void SetPresenter(SnackbarPresenter presenter);

    /// <summary>Shows a notification.</summary>
    /// <param name="title">Title.</param>
    /// <param name="message">Message text.</param>
    /// <param name="severity">Severity.</param>
    /// <param name="timeout">Display time; <see langword="null"/> uses four seconds.</param>
    void Show(string title, string message, NotificationSeverity severity = NotificationSeverity.Info, TimeSpan? timeout = null);
}

/// <summary>Thin wrapper over the WPF-UI content dialog service.</summary>
public sealed class BlockerDialogService : IDialogService
{
    private readonly IContentDialogService _inner;

    /// <summary>Initializes a new instance of the <see cref="BlockerDialogService"/> class.</summary>
    /// <param name="inner">The WPF-UI service to wrap; a new one when <see langword="null"/>.</param>
    public BlockerDialogService(IContentDialogService? inner = null) => _inner = inner ?? new ContentDialogService();

    /// <inheritdoc />
    public void SetHost(ContentDialogHost host) => _inner.SetDialogHost(host);

    /// <inheritdoc />
    public async Task ShowMessageAsync(string title, string message, string closeText = "Close", CancellationToken cancellationToken = default) =>
        _ = await FadingContentDialog.ShowAsync(_inner,
            new SimpleContentDialogCreateOptions { Title = title, Content = message, CloseButtonText = closeText },
            cancellationToken);

    /// <inheritdoc />
    public async Task<bool> ConfirmAsync(string title, string message, string confirmText, string cancelText = "Cancel", CancellationToken cancellationToken = default)
    {
        ContentDialogResult result = await FadingContentDialog.ShowAsync(_inner,
            new SimpleContentDialogCreateOptions { Title = title, Content = message, PrimaryButtonText = confirmText, CloseButtonText = cancelText },
            cancellationToken);
        return result == ContentDialogResult.Primary;
    }
}

/// <summary>
/// Thin wrapper over the WPF-UI snackbar service. WPF-UI would hide a notification after a fixed time, so the countdown is owned
/// here instead: it holds while the pointer is over the notification or the keyboard focus is inside it.
/// </summary>
public sealed class BlockerSnackbarService : ISnackbarService
{
    private static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(4);

    private readonly Wpf.Ui.ISnackbarService _inner;
    private readonly TimeProvider _time;
    private Snackbar? _snackbar;
    private PausableCountdown? _countdown;
    private int _generation;

    /// <summary>Initializes a new instance of the <see cref="BlockerSnackbarService"/> class.</summary>
    /// <param name="inner">The WPF-UI service that keeps the presenter; a new one when <see langword="null"/>.</param>
    /// <param name="time">Clock of the countdown; the system clock when <see langword="null"/>.</param>
    public BlockerSnackbarService(Wpf.Ui.ISnackbarService? inner = null, TimeProvider? time = null)
    {
        _inner = inner ?? new SnackbarService();
        _time = time ?? TimeProvider.System;
    }

    /// <inheritdoc />
    public void SetPresenter(SnackbarPresenter presenter) => _inner.SetSnackbarPresenter(presenter);

    /// <inheritdoc />
    public void Show(string title, string message, NotificationSeverity severity = NotificationSeverity.Info, TimeSpan? timeout = null)
    {
        SnackbarPresenter presenter = _inner.GetSnackbarPresenter() ?? throw new InvalidOperationException("The SnackbarPresenter was never set");
        Snackbar snackbar = _snackbar ??= CreateSnackbar(presenter);
        snackbar.Title = title;
        snackbar.Content = message;
        snackbar.Appearance = severity == NotificationSeverity.Error ? ControlAppearance.Danger : ControlAppearance.Secondary;
        snackbar.Timeout = Timeout.InfiniteTimeSpan;
        _countdown?.Dispose();
        int generation = ++_generation;
        _countdown = new PausableCountdown(_time, timeout ?? DefaultTimeout, () => Expire(presenter, generation))
        {
            Paused = IsHeld(snackbar),
        };
        snackbar.Show(immediately: true);
    }

    private Snackbar CreateSnackbar(SnackbarPresenter presenter)
    {
        Snackbar snackbar = new(presenter);
        snackbar.MouseEnter += (_, _) => Hold(snackbar);
        snackbar.MouseLeave += (_, _) => Hold(snackbar);
        snackbar.IsKeyboardFocusWithinChanged += (_, _) => Hold(snackbar);
        return snackbar;
    }

    private void Hold(Snackbar snackbar)
    {
        if (_countdown is { } countdown)
        {
            countdown.Paused = IsHeld(snackbar);
        }
    }

    private static bool IsHeld(Snackbar snackbar) => snackbar.IsMouseOver || snackbar.IsKeyboardFocusWithin;

    private void Expire(SnackbarPresenter presenter, int generation) =>
        _ = presenter.Dispatcher.InvokeAsync(async () =>
        {
            if (_generation == generation)
            {
                await presenter.HideCurrent();
            }
        });
}
