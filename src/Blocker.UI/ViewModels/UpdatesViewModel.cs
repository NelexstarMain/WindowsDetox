using Blocker.Contracts;
using Blocker.UI.Controls.Services;
using Blocker.UI.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Blocker.UI.ViewModels;

/// <summary>
/// The update notice of the main window and the Updates section of the settings. The service looks for, downloads and verifies an update on
/// its own; this view model only shows where it stands and asks the service to install it once the user presses Install.
/// </summary>
internal sealed partial class UpdatesViewModel : ServiceViewModel
{
    private const string AutoCheckKey = "updates.autoCheck";

    private UpdateStatusDto _status;
    private bool _applyingStored;

    [ObservableProperty]
    private bool _autoCheck = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanCheck))]
    private bool _isChecking;

    /// <summary>Creates the view model.</summary>
    /// <param name="connection">Service connection.</param>
    /// <param name="snackbar">Snackbars.</param>
    public UpdatesViewModel(IServiceConnection connection, ISnackbarService snackbar)
        : base(connection, snackbar)
    {
        _status = connection.Update;
        connection.UpdateChanged += (_, _) => Apply(connection.Update);
        connection.SessionChanged += (_, _) => RaiseAll();
        connection.ConnectionChanged += OnConnectionChanged;
        OnConnectionChanged(this, EventArgs.Empty);
    }

    /// <summary>Gets whether the banner is shown: only while an update is pending, being installed or has failed.</summary>
    public bool IsBannerVisible => _status.State != UpdateState.Idle;

    /// <summary>Gets the first part of the banner line.</summary>
    public string Headline => _status.State switch
    {
        UpdateState.Installing => $"Installing version {_status.Version}",
        UpdateState.Failed when _status.Version is null => "The update could not be installed",
        UpdateState.Failed => $"Version {_status.Version} could not be installed",
        UpdateState.Idle => string.Empty,
        _ => $"Version {_status.Version} is available",
    };

    /// <summary>Gets the quieter second part of the banner line.</summary>
    public string Detail => _status.State switch
    {
        UpdateState.UpdateAvailable or UpdateState.Downloading => "Downloading",
        UpdateState.Ready when Connection.Session.IsSessionRunning => "You can install it after the session ends",
        UpdateState.Installing => "Windows Detox restarts when it is done",
        UpdateState.Failed => _status.Error ?? string.Empty,
        _ => string.Empty,
    };

    /// <summary>Gets the label of the single update button.</summary>
    public string ActionLabel => $"Update to {_status.Version}";

    /// <summary>Gets the text of the quiet note under the button: progress, the reason it waits, or what failed.</summary>
    public string NoteText => _status.State switch
    {
        UpdateState.Ready => Detail,
        _ when Detail.Length == 0 => Headline,
        _ => $"{Headline} · {Detail}",
    };

    /// <summary>Gets whether the quiet note is shown.</summary>
    public bool ShowNote => IsBannerVisible && NoteText.Length > 0;

    /// <summary>Gets the release notes shown when the banner is hovered.</summary>
    public string Notes => _status.Notes ?? string.Empty;

    /// <summary>Gets whether there are release notes to show.</summary>
    public bool HasNotes => Notes.Length > 0;

    /// <summary>Gets whether the Install button is shown.</summary>
    public bool ShowInstall => _status.State == UpdateState.Ready;

    /// <summary>Gets whether Install can be pressed: the service refuses it during a session and an emergency pass.</summary>
    public bool CanInstall => ShowInstall && Connection.IsConnected && !Connection.Session.IsSessionRunning;

    /// <summary>Gets whether the Try again button is shown.</summary>
    public bool ShowRetry => _status.State == UpdateState.Failed;

    /// <summary>Gets whether a check can be started now.</summary>
    public bool CanCheck => Connection.IsConnected && !IsChecking && _status.State is UpdateState.Idle or UpdateState.Failed;

    /// <summary>Gets whether the automatic-check switch can be flipped: the service refuses settings changes during a session.</summary>
    public bool CanChangeAutoCheck => Connection.IsConnected && !Connection.Session.IsSessionRunning;

    /// <summary>Gets what the Updates section says about the last check.</summary>
    public string CheckStatus => _status.State switch
    {
        UpdateState.Idle when _status.Error is { Length: > 0 } error => $"Could not check for updates: {error}",
        UpdateState.Idle when _status.LastCheckedUtc is null => $"Windows Detox {_status.CurrentVersion}",
        UpdateState.Idle => $"Windows Detox {_status.CurrentVersion} is up to date",
        _ => Headline,
    };

    [RelayCommand]
    private async Task InstallAsync(CancellationToken cancellationToken)
    {
        OperationResponse? response = null;
        if (await TryAsync(async () => response = await Connection.InstallUpdateAsync(cancellationToken), "Could not start the update") && response is { Success: false })
        {
            Snackbar.Show("The update was not started", string.Join(" ", response.Errors), NotificationSeverity.Warning);
        }
    }

    [RelayCommand(CanExecute = nameof(CanCheck))]
    private async Task CheckAsync(CancellationToken cancellationToken)
    {
        IsChecking = true;
        try
        {
            UpdateStatusDto? result = null;
            if (await TryAsync(async () => result = await Connection.CheckForUpdatesAsync(cancellationToken), "Could not check for updates") && result is not null)
            {
                Apply(result);
            }
        }
        finally
        {
            IsChecking = false;
        }
    }

    partial void OnIsCheckingChanged(bool value) => CheckCommand.NotifyCanExecuteChanged();

    partial void OnAutoCheckChanged(bool value)
    {
        if (!_applyingStored)
        {
            _ = SaveAutoCheckAsync(value);
        }
    }

    private async Task SaveAutoCheckAsync(bool enabled)
    {
        OperationResponse? response = null;
        bool sent = await TryAsync(
            async () => response = await Connection.SetSettingsAsync(new SettingsDto(new Dictionary<string, string> { [AutoCheckKey] = enabled ? "on" : "off" }), CancellationToken.None),
            "Could not save the setting");
        if (sent && response is { Success: true })
        {
            return;
        }

        if (response is { Success: false })
        {
            Snackbar.Show("Could not save the setting", string.Join(" ", response.Errors), NotificationSeverity.Error);
        }

        ApplyStoredAutoCheck(!enabled);
    }

    private async Task LoadSettingAsync()
    {
        SettingsDto? settings = null;
        if (await TryAsync(async () => settings = await Connection.GetSettingsAsync(CancellationToken.None), "Could not load settings") && settings is not null)
        {
            ApplyStoredAutoCheck(!settings.Values.TryGetValue(AutoCheckKey, out string? value) || value != "off");
        }
    }

    private void ApplyStoredAutoCheck(bool enabled)
    {
        _applyingStored = true;
        AutoCheck = enabled;
        _applyingStored = false;
    }

    private void Apply(UpdateStatusDto status)
    {
        _status = status;
        RaiseAll();
    }

    private void OnConnectionChanged(object? sender, EventArgs e)
    {
        RaiseAll();
        if (Connection.IsConnected)
        {
            _ = LoadSettingAsync();
        }
    }

    private void RaiseAll()
    {
        OnPropertyChanged(string.Empty);
        CheckCommand.NotifyCanExecuteChanged();
    }
}
