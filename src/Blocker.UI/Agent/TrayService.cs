using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;
using Blocker.UI.Native;
using Blocker.UI.Services;
using Blocker.UI.ViewModels;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Blocker.UI.Agent;

/// <summary>
/// The agent's notification-area icon: "Open Blocker", the live remaining time as tooltip and, while no session runs, "Exit".
/// A message-only window receives the shell callbacks; all presentation rules live in <see cref="TrayModel"/>. The icon is removed
/// (<c>NIM_DELETE</c>) when the host stops.
/// </summary>
internal sealed partial class TrayService : IHostedService, IDisposable
{
    private const uint IconId = 1;
    private const uint CallbackMessage = 0x8001; // WM_APP + 1
    private const string WindowClassName = "WindowsDetox.Tray";

    private readonly IServiceConnection _connection;
    private readonly IUiDispatcher _dispatcher;
    private readonly IMainWindowLauncher _launcher;
    private readonly SessionTimeline _timeline;
    private readonly ILogger<TrayService> _logger;
    private readonly uint _taskbarCreated = TrayNative.TaskbarCreatedMessage();
    private nint _window;
    private DispatcherTimer? _timer;
    private nint _icon;
    private string _tooltip = string.Empty;

    /// <summary>Creates the tray service.</summary>
    /// <param name="connection">Service connection; its snapshots feed the tooltip and menu.</param>
    /// <param name="dispatcher">UI-thread marshalling.</param>
    /// <param name="launcher">Opens the main window.</param>
    /// <param name="time">Time source for the local countdown.</param>
    /// <param name="logger">Logger.</param>
    public TrayService(IServiceConnection connection, IUiDispatcher dispatcher, IMainWindowLauncher launcher, TimeProvider time, ILogger<TrayService> logger)
    {
        _connection = connection;
        _dispatcher = dispatcher;
        _launcher = launcher;
        _timeline = new SessionTimeline(time);
        _logger = logger;
    }

    /// <inheritdoc />
    public Task StartAsync(CancellationToken cancellationToken)
    {
        _dispatcher.Post(Create);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task StopAsync(CancellationToken cancellationToken)
    {
        _dispatcher.Post(Destroy);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public void Dispose() => Destroy();

    private void Create()
    {
        if (_window != 0)
        {
            return;
        }

        _window = TrayNative.CreateMessageWindow(WindowClassName, HandleMessage);
        _icon = Environment.ProcessPath is { } path ? TrayNative.ExtractSmallIcon(path) : 0;
        _timeline.Update(_connection.Session);
        _tooltip = TrayModel.Tooltip(_timeline, _connection.IsConnected);
        if (!TrayNative.Add(_window, IconId, CallbackMessage, _icon, _tooltip))
        {
            LogAddFailed(_logger);
        }

        _connection.SessionChanged += OnSessionChanged;
        _connection.ConnectionChanged += OnConnectionChanged;
        _timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += (_, _) => RefreshTooltip();
        _timer.Start();
    }

    private void Destroy()
    {
        if (_window == 0)
        {
            return;
        }

        _timer?.Stop();
        _timer = null;
        _connection.SessionChanged -= OnSessionChanged;
        _connection.ConnectionChanged -= OnConnectionChanged;
        TrayNative.Remove(_window, IconId);
        TrayNative.DestroyMessageWindow(_window, WindowClassName);
        _window = 0;
        TrayNative.DestroyIconHandle(_icon);
        _icon = 0;
    }

    private void OnSessionChanged(object? sender, EventArgs e)
    {
        _timeline.Update(_connection.Session);
        RefreshTooltip();
    }

    private void OnConnectionChanged(object? sender, EventArgs e) => RefreshTooltip();

    private void RefreshTooltip()
    {
        string tooltip = TrayModel.Tooltip(_timeline, _connection.IsConnected);
        if (_window == 0 || tooltip == _tooltip)
        {
            return;
        }

        _tooltip = tooltip;
        TrayNative.SetTooltip(_window, IconId, tooltip);
    }

    private nint? HandleMessage(nint window, uint message, nint wParam, nint lParam)
    {
        if (message == CallbackMessage)
        {
            try
            {
                OnTrayNotification(window, (int)(lParam & 0xFFFF), wParam);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                LogTrayActionFailed(_logger, ex);
            }

            return 0;
        }

        if (message == _taskbarCreated && _window != 0)
        {
            // Explorer restarted: its notification area is empty again.
            _ = TrayNative.Add(window, IconId, CallbackMessage, _icon, _tooltip);
            return 0;
        }

        return null;
    }

    private void OnTrayNotification(nint window, int notification, nint wParam)
    {
        switch (notification)
        {
            case TrayNative.NinSelect or TrayNative.NinKeySelect:
                _launcher.OpenOrActivate();
                break;
            case TrayNative.WmContextMenu:
                ShowMenu(window, (short)(wParam & 0xFFFF), (short)((wParam >> 16) & 0xFFFF));
                break;
        }
    }

    private void ShowMenu(nint window, int x, int y)
    {
        IReadOnlyList<TrayMenuItem> items = TrayModel.Menu(_connection.Session);
        uint chosen = TrayNative.ShowMenu(window, x, y, [.. items.Select(i => ((uint)i.Command + 1, i.Text))]);
        if (chosen == 0)
        {
            return;
        }

        if ((TrayCommand)(chosen - 1) == TrayCommand.Open)
        {
            _launcher.OpenOrActivate();
        }
        else if (!_connection.Session.IsSessionRunning)
        {
            // Re-checked here: a session may have started while the menu was open.
            (Application.Current?.ApplicationLifetime as IControlledApplicationLifetime)?.Shutdown();
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "A tray icon action failed; the agent keeps running.")]
    private static partial void LogTrayActionFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The shell did not accept the tray icon.")]
    private static partial void LogAddFailed(ILogger logger);
}
