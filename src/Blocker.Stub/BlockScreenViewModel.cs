using System.Globalization;
using Blocker.Contracts;
using Blocker.Sdk.Session;
using Blocker.UI.ViewModels;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Blocker.Stub;

/// <summary>
/// The block notice: the icon of the blocked app in a round glass and a drawer with its name and
/// the emergency exit (inline confirmation, no dialog). The drawer slides out once by itself and while the pointer is over the notice.
/// The notice closes itself after <see cref="CompactCloseDelay"/>, but never while the pointer is over it or the emergency exit is being
/// confirmed, and after <see cref="UnreachableCloseDelay"/> when the service cannot be reached, which it then says neutrally.
/// </summary>
internal sealed partial class BlockScreenViewModel : ObservableObject
{
    /// <summary>How long the window stays when the service is unreachable.</summary>
    public static readonly TimeSpan UnreachableCloseDelay = TimeSpan.FromSeconds(10);

    /// <summary>How long the notice stays by itself; it only says what happened and must not get in the way.</summary>
    public static readonly TimeSpan CompactCloseDelay = TimeSpan.FromSeconds(5);

    /// <summary>The grace after the pointer leaves, so the notice does not vanish the instant the pointer slips off it.</summary>
    private static readonly TimeSpan PointerLeftCloseDelay = TimeSpan.FromSeconds(2);

    /// <summary>How long the drawer stays out by itself: after the arrival, so the user learns why the app did not open, and with every new message.</summary>
    public static readonly TimeSpan AnnounceDuration = TimeSpan.FromSeconds(2.25);

    private static readonly TimeSpan PassStartedCloseDelay = TimeSpan.FromSeconds(3);

    private readonly IStubService _service;
    private readonly StubArguments _arguments;
    private readonly TimeProvider _time;
    private readonly SessionTimeline _timeline;
    private long? _closeAt;
    private long _announceUntil;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AppName), nameof(Summary))]
    private string _subject;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Summary))]
    private string _clockText = DurationFormat.NoClock;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EmergencyLabel), nameof(PassesText))]
    private int _passesLeft;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Message), nameof(Summary))]
    private bool _isUnreachable;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsRevealed))]
    private bool _isConfirming;

    [ObservableProperty]
    private bool _canUseEmergencyExit;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Message), nameof(Summary))]
    private string? _statusMessage;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Summary))]
    private bool _sessionIsRunning;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsRevealed))]
    private bool _isPointerOver;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsRevealed))]
    private bool _isAnnouncing;

    /// <summary>Creates the view model.</summary>
    /// <param name="service">Service connection.</param>
    /// <param name="arguments">What the stub was started for.</param>
    /// <param name="ticker">Countdown tick.</param>
    /// <param name="time">Time source.</param>
    public BlockScreenViewModel(IStubService service, StubArguments arguments, IStubTicker ticker, TimeProvider time)
    {
        _service = service;
        _arguments = arguments;
        _time = time;
        _timeline = new SessionTimeline(time);
        _subject = arguments.BlockedPath ?? "An app";
        ReasonText = arguments.DescribeReason();
        service.SessionChanged += (_, snapshot) =>
        {
            _timeline.Update(snapshot);
            Refresh();
        };
        ticker.Tick += (_, _) => Refresh();
    }

    /// <summary>Raised when the window should close.</summary>
    public event EventHandler? CloseRequested;

    /// <summary>Gets whether the drawer is out: while the pointer is over the notice, the emergency exit is being confirmed or it announces something.</summary>
    public bool IsRevealed => IsPointerOver || IsConfirming || IsAnnouncing;

    /// <summary>Gets a short message shown in place of the name: the result of an action, or that the service cannot be reached.</summary>
    public string? Message => StatusMessage ?? (IsUnreachable ? "Blocker isn't answering right now." : null);

    /// <summary>Gets what happened in full, for the tooltip and assistive technology; the notice itself shows it as an eclipse.</summary>
    public string Summary => (Message ?? $"{AppName} is blocked right now{(SessionIsRunning ? $" \u00B7 {ClockText} left" : string.Empty)}") + "\n" + ReasonText;

    /// <summary>Gets the full name of the emergency exit button.</summary>
    public string EmergencyLabel => string.Create(CultureInfo.InvariantCulture, $"Use emergency exit ({PassesLeft} left)");

    /// <summary>Gets how many emergency exits are left today.</summary>
    public string PassesText => string.Create(CultureInfo.InvariantCulture, $"{PassesLeft} left today");

    /// <summary>Gets the path of the blocked executable, if known.</summary>
    public string? BlockedPath => _arguments.BlockedPath;

    /// <summary>Gets the name shown for the blocked app: the file name without extension.</summary>
    public string AppName => BlockedPath is { Length: > 0 } path ? Path.GetFileNameWithoutExtension(path) : Subject;

    /// <summary>Gets the reason in plain words.</summary>
    public string ReasonText { get; }

    /// <summary>Gets whether the notice should appear; false when the user turned block notices off (unknown counts as shown).</summary>
    public bool ShouldShow { get; private set; } = true;

    /// <summary>Loads block info and subscribes to updates. Call once before the window is shown.</summary>
    /// <param name="cancellationToken">Cancellation.</param>
    /// <returns>A task that completes when the first load is done.</returns>
    [RelayCommand]
    public async Task InitializeAsync(CancellationToken cancellationToken)
    {
        try
        {
            BlockInfoResponse info = await _service.GetBlockInfoAsync(_arguments.BlockId, cancellationToken);
            ShouldShow = info.ShowNotice;
            if (!ShouldShow)
            {
                return;
            }

            Subject = info.Subject;
            _timeline.Update(info.Status.ToSnapshot());
            Refresh();
            ScheduleClose(CompactCloseDelay);
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            IsUnreachable = true;
            ScheduleClose(UnreachableCloseDelay);
        }
    }

    /// <summary>Slides the drawer out by itself for <see cref="AnnounceDuration"/>. Call once when the notice has arrived.</summary>
    public void Announce()
    {
        _announceUntil = _time.GetTimestamp() + ToTicks(AnnounceDuration);
        IsAnnouncing = true;
    }

    /// <summary>Recomputes the clock and the emergency exit state; ends the announcement and closes the window when a scheduled close is due.</summary>
    public void Refresh()
    {
        SessionSnapshot snapshot = _timeline.Snapshot;
        SessionIsRunning = snapshot.IsSessionRunning;
        string clock = DurationFormat.Clock(_timeline.Remaining);
        ClockText = clock.StartsWith('0') ? clock[1..] : clock;
        PassesLeft = snapshot.EmergencyPassesLeftToday;
        CanUseEmergencyExit = !IsUnreachable && snapshot.Phase == SessionPhase.Active && snapshot.EmergencyPassesLeftToday > 0;
        UseEmergencyExitCommand.NotifyCanExecuteChanged();

        if (IsAnnouncing && _time.GetTimestamp() >= _announceUntil)
        {
            IsAnnouncing = false;
        }

        if (_closeAt is { } due && _time.GetTimestamp() >= due && !IsConfirming && !IsPointerOver)
        {
            _closeAt = null;
            CloseRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    partial void OnIsPointerOverChanged(bool value)
    {
        long graceEnd = _time.GetTimestamp() + ToTicks(PointerLeftCloseDelay);
        if (!value && _closeAt is { } due && due < graceEnd)
        {
            _closeAt = graceEnd;
        }
    }

    [RelayCommand(CanExecute = nameof(CanUseEmergencyExit))]
    private void UseEmergencyExit() => IsConfirming = true;

    [RelayCommand]
    private void CancelEmergencyExit()
    {
        IsConfirming = false;
        ScheduleClose(CompactCloseDelay);
    }

    [RelayCommand]
    private async Task ConfirmEmergencyExitAsync(CancellationToken cancellationToken)
    {
        ScheduleClose(UnreachableCloseDelay);
        IsConfirming = false;
        try
        {
            EmergencyPassResponse response = await _service.UseEmergencyPassAsync(cancellationToken);
            _timeline.Update(response.Status.ToSnapshot());
            Refresh();
            if (response.Outcome == EmergencyPassOutcome.Started)
            {
                Say("Blocking is paused. Open the app again.");
                ScheduleClose(PassStartedCloseDelay);
            }
            else
            {
                Say(response.Outcome switch
                {
                    EmergencyPassOutcome.NoPassesLeft => "No emergency passes left today.",
                    EmergencyPassOutcome.AlreadyActive => "An emergency pass is already running.",
                    _ => "No session is running.",
                });
                ScheduleClose(CompactCloseDelay);
            }
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            Say("The emergency exit could not reach Blocker. Try again.");
            ScheduleClose(CompactCloseDelay);
        }
    }

    [RelayCommand]
    private void Close() => CloseRequested?.Invoke(this, EventArgs.Empty);

    private void Say(string message)
    {
        StatusMessage = message;
        Announce();
    }

    private void ScheduleClose(TimeSpan delay) => _closeAt = _time.GetTimestamp() + ToTicks(delay);

    private long ToTicks(TimeSpan delay) => (long)(delay.TotalSeconds * _time.TimestampFrequency);

    private static bool IsExpected(Exception ex) => ex is IpcException or IOException or TimeoutException or UnauthorizedAccessException or ObjectDisposedException;
}
