using Blocker.Contracts;
using Blocker.UI.ViewModels;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Blocker.Stub;

/// <summary>
/// The block notice: the eclipsed icon of the blocked app and, while the pointer is over it, a ring with the time the block has left.
/// The notice closes itself after <see cref="CloseDelay"/>, but never while the pointer is over it.
/// </summary>
internal sealed partial class BlockScreenViewModel : ObservableObject
{
    /// <summary>How long the notice stays by itself; it only says what happened and must not get in the way.</summary>
    public static readonly TimeSpan CloseDelay = TimeSpan.FromSeconds(5);

    /// <summary>The grace after the pointer leaves, so the notice does not vanish the instant the pointer slips off it.</summary>
    private static readonly TimeSpan PointerLeftCloseDelay = TimeSpan.FromSeconds(2);

    private readonly IStubService _service;
    private readonly StubArguments _arguments;
    private readonly TimeProvider _time;
    private long? _closeAt;
    private long _loadedAt;
    private TimeSpan _remainingAtLoad;
    private TimeSpan _total;

    [ObservableProperty]
    private string _subject;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Summary))]
    private bool _isUnreachable;

    /// <summary>The part of the block that is still ahead, from 1 at its start to 0 at its end; <see langword="null"/> when its end is unknown.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Summary))]
    private double? _shareLeft;

    [ObservableProperty]
    private bool _isPointerOver;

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
        _subject = arguments.BlockedPath ?? "An app";
        ReasonText = arguments.DescribeReason();
        ticker.Tick += (_, _) => Refresh();
    }

    /// <summary>Raised when the window should close.</summary>
    public event EventHandler? CloseRequested;

    /// <summary>Gets what happened in full, for assistive technology; the notice itself shows it as an eclipse and a ring.</summary>
    public string Summary => IsUnreachable
        ? $"{AppName} is blocked. Blocker isn't answering right now."
        : $"{AppName} is blocked right now{(ShareLeft is null ? string.Empty : $" \u00B7 {DurationFormat.Clock(Remaining)} left")}\n{ReasonText}";

    /// <summary>Gets the path of the blocked executable, if known.</summary>
    public string? BlockedPath => _arguments.BlockedPath;

    /// <summary>Gets the name of the blocked app: the file name without extension.</summary>
    public string AppName => BlockedPath is { Length: > 0 } path ? Path.GetFileNameWithoutExtension(path) : Subject;

    /// <summary>Gets the reason in plain words.</summary>
    public string ReasonText { get; }

    /// <summary>Gets whether the notice should appear; false when the user turned block notices off (unknown counts as shown).</summary>
    public bool ShouldShow { get; private set; } = true;

    private TimeSpan Remaining
    {
        get
        {
            TimeSpan left = _remainingAtLoad - _time.GetElapsedTime(_loadedAt);
            return left > TimeSpan.Zero ? left : TimeSpan.Zero;
        }
    }

    /// <summary>Loads block info. Call once before the window is shown.</summary>
    /// <param name="cancellationToken">Cancellation.</param>
    /// <returns>A task that completes when the load is done.</returns>
    [RelayCommand]
    public async Task InitializeAsync(CancellationToken cancellationToken)
    {
        try
        {
            BlockInfoResponse info = await _service.GetBlockInfoAsync(_arguments.BlockId, cancellationToken);
            ShouldShow = info.ShowNotice;
            Subject = info.Subject;
            if (info is { RemainingSeconds: { } remaining, TotalSeconds: { } total and > 0 })
            {
                _loadedAt = _time.GetTimestamp();
                _remainingAtLoad = TimeSpan.FromSeconds(remaining);
                _total = TimeSpan.FromSeconds(total);
            }
        }
        catch (Exception ex) when (ex is IpcException or IOException or TimeoutException or UnauthorizedAccessException or ObjectDisposedException)
        {
            IsUnreachable = true;
        }

        _closeAt = _time.GetTimestamp() + ToTicks(CloseDelay);
        Refresh();
    }

    /// <summary>Recomputes the time left and closes the notice when it is due.</summary>
    public void Refresh()
    {
        ShareLeft = _total > TimeSpan.Zero ? Math.Clamp(Remaining / _total, 0, 1) : null;
        if (_closeAt is { } due && _time.GetTimestamp() >= due && !IsPointerOver)
        {
            _closeAt = null;
            Close();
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

    [RelayCommand]
    private void Close() => CloseRequested?.Invoke(this, EventArgs.Empty);

    private long ToTicks(TimeSpan delay) => (long)(delay.TotalSeconds * _time.TimestampFrequency);
}
