using System.Diagnostics;
using System.Text.Json;
using Blocker.Contracts;
using Blocker.Core.AppRules;
using Blocker.Core.Ipc;
using Blocker.Sdk.Session;
using Blocker.UI.Native;
using Blocker.UI.Services;
using Blocker.UI.ViewModels;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Blocker.UI.Agent;

/// <summary>
/// The user-session agent (<c>--agent</c>): registers with the service, reports foreground-window changes and idle state, and answers
/// the service's requests to close a process gracefully or show a toast. It never decides anything.
/// </summary>
internal sealed partial class AgentService : IHostedService, IConnectionInitializer, IDisposable
{
    /// <summary>Protocol version announced in <c>agent.register</c>.</summary>
    public const int ProtocolVersion = 1;

    /// <summary>No input for this long counts as idle.</summary>
    public static readonly TimeSpan IdleThreshold = TimeSpan.FromMinutes(2);

    private static readonly TimeSpan EmergencyWarning = TimeSpan.FromSeconds(65);

    private readonly ServiceConnection _connection;
    private readonly IUiDispatcher _dispatcher;
    private readonly IToastPresenter _toasts;
    private readonly TimeProvider _time;
    private readonly ILogger<AgentService> _logger;
    private readonly List<IDisposable> _registrations = [];
    private readonly CancellationTokenSource _stop = new();
    private Task _sampling = Task.CompletedTask;
    private bool _isIdle;
    private bool _idleReported;
    private int _foregroundProcessId;
    private long _foregroundStartTicks;

    /// <summary>Creates the agent.</summary>
    /// <param name="connection">Connection to the service.</param>
    /// <param name="dispatcher">UI-thread marshalling.</param>
    /// <param name="toasts">Toast presenter.</param>
    /// <param name="time">Time source.</param>
    /// <param name="logger">Logger.</param>
    public AgentService(ServiceConnection connection, IUiDispatcher dispatcher, IToastPresenter toasts, TimeProvider time, ILogger<AgentService> logger)
    {
        _connection = connection;
        _dispatcher = dispatcher;
        _toasts = toasts;
        _time = time;
        _logger = logger;
    }

    /// <inheritdoc />
    public Task StartAsync(CancellationToken cancellationToken)
    {
        _registrations.Add(_connection.Client.Register(IpcMethods.AgentCloseProcess, HandleCloseProcessAsync));
        _registrations.Add(_connection.Client.Register(IpcMethods.AgentNotify, HandleNotify));

        ForegroundSampler sampler = new(
            ReadForegroundWindow,
            Win32Interop.GetLastInputTick,
            static () => Environment.TickCount,
            IdleThreshold,
            _time);
        _sampling = Task.Run(() => sampler.RunAsync(OnSampleAsync, _stop.Token));
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public async Task StopAsync(CancellationToken cancellationToken)
    {
        await _stop.CancelAsync().ConfigureAwait(false);
        await _sampling.WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task OnConnectedAsync(IpcClient client, CancellationToken cancellationToken)
    {
        AgentRegisterResponse response = await client.InvokeAsync<AgentRegisterRequest, AgentRegisterResponse>(
            IpcMethods.AgentRegister,
            new AgentRegisterRequest(ProtocolVersion, Process.GetCurrentProcess().SessionId),
            cancellationToken).ConfigureAwait(false);
        if (!response.Accepted)
        {
            throw new IOException("The service did not accept the agent.");
        }

        // A fresh connection knows nothing: resend the current state.
        _idleReported = false;
        _foregroundProcessId = 0;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        foreach (IDisposable registration in _registrations)
        {
            registration.Dispose();
        }

        _registrations.Clear();
        _stop.Dispose();
    }

    private async ValueTask<JsonElement> HandleCloseProcessAsync(JsonElement parameters, CancellationToken cancellationToken)
    {
        CloseProcessRequest request = ParseOrThrow<CloseProcessRequest>(parameters);
        bool closed = await ProcessCloser.CloseAsync(
            request.ProcessId,
            request.StartTimeTicks,
            TimeSpan.FromMilliseconds(request.TimeoutMilliseconds),
            cancellationToken).ConfigureAwait(false);
        return IpcJson.ToElement(new CloseProcessResponse(closed));
    }

    private ValueTask<JsonElement> HandleNotify(JsonElement parameters, CancellationToken cancellationToken)
    {
        NotificationDto notification = ParseOrThrow<NotificationDto>(parameters);
        _dispatcher.Post(() =>
        {
            SessionSnapshot session = _connection.Session;
            // The emergency-pass warning carries no number on the wire; the live countdown comes from the pushed session state.
            TimeSpan? countdown = notification.Level == NotificationLevel.Warning
                && session.Phase == SessionPhase.EmergencyPass
                && session.EmergencyPassRemaining is { } left
                && left <= EmergencyWarning
                    ? left
                    : null;
            _toasts.Show(new ToastViewModel(notification, countdown, _time));
        });
        return ValueTask.FromResult(IpcJson.ToElement(new EmptyDto()));
    }

    private static T ParseOrThrow<T>(JsonElement element)
    {
        try
        {
            return IpcJson.FromElement<T>(element);
        }
        catch (JsonException)
        {
            throw new IpcException(IpcErrorCode.InvalidRequest, "Malformed request.");
        }
    }

    private static WindowSnapshot? ReadForegroundWindow()
    {
        nint window = Win32Interop.GetForegroundWindowHandle();
        uint processId = window != 0 ? Win32Interop.GetWindowProcessId(window) : 0;
        if (processId == 0)
        {
            return null;
        }

        try
        {
            using Process process = Process.GetProcessById((int)processId);
            return new WindowSnapshot((int)processId, process.ProcessName, Win32Interop.GetWindowTitle(window));
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return null;
        }
    }

    // Only changes go to the service: it meters the foreground app every second on its own.
    private async ValueTask OnSampleAsync(ForegroundSample sample)
    {
        if (!_connection.Client.IsConnected)
        {
            return;
        }

        try
        {
            if (!_idleReported || sample.IsIdle != _isIdle)
            {
                _isIdle = sample.IsIdle;
                _idleReported = true;
                await SendAsync(IpcMethods.AgentIdleChanged, IpcJson.ToElement(new IdleChangedDto(sample.IsIdle, (int)sample.IdleFor.TotalSeconds))).ConfigureAwait(false);
            }

            await ReportForegroundAsync(sample.Window).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or JsonException)
        {
            LogForegroundFailed(_logger, ex);
        }
    }

    private async Task ReportForegroundAsync(WindowSnapshot? window)
    {
        if (window is null || !Win32Interop.TryGetProcessInfo((uint)window.ProcessId, out long startTicks, out string? imagePath))
        {
            return;
        }

        if (window.ProcessId == _foregroundProcessId && startTicks == _foregroundStartTicks)
        {
            return;
        }

        _foregroundProcessId = window.ProcessId;
        _foregroundStartTicks = startTicks;
        await SendAsync(IpcMethods.AgentForegroundWindow, IpcJson.ToElement(new ForegroundWindowDto(window.ProcessId, startTicks, imagePath))).ConfigureAwait(false);
    }

    private async Task SendAsync(string method, JsonElement payload)
    {
        try
        {
            await _connection.Client.NotifyAsync(method, payload, CancellationToken.None);
        }
        catch (Exception ex) when (ex is IOException or TimeoutException or IpcException or ObjectDisposedException)
        {
            LogSendFailed(_logger, ex, method);
        }
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "Could not report the foreground window.")]
    private static partial void LogForegroundFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Could not send {Method} to the service.")]
    private static partial void LogSendFailed(ILogger logger, Exception exception, string method);
}
