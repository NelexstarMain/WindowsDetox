using System.Collections.ObjectModel;
using Blocker.Contracts;
using Blocker.UI.Controls.Services;
using Blocker.UI.Sdk;
using Blocker.UI.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Blocker.UI.ViewModels;

/// <summary>Main window: connection banner, plugin navigation pages and service notifications as snackbars.</summary>
internal sealed partial class ShellViewModel : ServiceViewModel
{
    /// <summary>
    /// The plugin host starts after the service and answers an empty slot until it is up, so a UI that connects early would otherwise show
    /// no plugin pages until the next reconnect.
    /// </summary>
    private static readonly TimeSpan[] EmptyPagesRetryDelays =
        [TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(4), TimeSpan.FromSeconds(8), TimeSpan.FromSeconds(15), TimeSpan.FromSeconds(30)];

    private static readonly TimeSpan BundledPluginUpgradePollInterval = TimeSpan.FromSeconds(30);

    private readonly TimeProvider _time;
    private readonly IServiceConnection _connection;
    private readonly Func<bool> _isActive;
    private int _loadGeneration;
    private bool _renderRefreshing;

    [ObservableProperty]
    private bool _isDisconnected;

    [ObservableProperty]
    private ContributionViewModel? _currentPluginPage;

    /// <summary>Creates the view model.</summary>
    /// <param name="connection">Service connection.</param>
    /// <param name="plugins">Plugins page, whose changes reload plugin pages.</param>
    /// <param name="snackbar">Snackbars.</param>
    /// <param name="time">Time source for the retry delays.</param>
    /// <param name="isActive">Whether this window is the one in front; asks Windows when <see langword="null"/>.</param>
    public ShellViewModel(IServiceConnection connection, PluginsViewModel plugins, ISnackbarService snackbar, TimeProvider time, Func<bool>? isActive = null)
        : base(connection, snackbar)
    {
        _time = time;
        _connection = connection;
        _isActive = isActive ?? ServiceNotices.OwnWindowIsForeground;
        IsDisconnected = !connection.IsConnected;
        connection.ConnectionChanged += OnConnectionChanged;
        connection.NotificationReceived += OnNotification;
        connection.PluginRenderRequested += OnPluginRenderRequested;
        plugins.PluginsChanged += (_, _) => _ = RefreshPagesAsync(CancellationToken.None);
        OnConnectionChanged(this, EventArgs.Empty);
    }

    /// <summary>Gets the pages contributed by plugins; shown as extra navigation items.</summary>
    public ObservableCollection<ContributionViewModel> PluginPages { get; } = [];

    /// <summary>Finds the page to open for a plugin.</summary>
    /// <param name="pluginId">The plugin.</param>
    /// <returns>Its first page, or <see langword="null"/> when it contributes none.</returns>
    public ContributionViewModel? FindPluginPage(string pluginId) =>
        PluginPages.FirstOrDefault(p => string.Equals(p.PluginId, pluginId, StringComparison.Ordinal));

    /// <summary>Gets the text of the disconnected banner.</summary>
    public string DisconnectedMessage => "Can't reach the Blocker service. Blocking continues if a session is running. Reconnecting automatically.";

    /// <summary>Reloads the plugin pages.</summary>
    /// <param name="cancellationToken">Cancellation.</param>
    /// <returns>A task that completes when the pages are current.</returns>
    [RelayCommand]
    public async Task RefreshPagesAsync(CancellationToken cancellationToken)
    {
        if (!Connection.IsConnected)
        {
            return;
        }

        GetContributionsResponse? response = null;
        if (await TryAsync(async () => response = await Connection.GetContributionsAsync(UiSlot.Page, cancellationToken), "Could not load plugin pages") && response is not null)
        {
            ContributionViewModel.Synchronize(PluginPages, response.Items);
        }
    }

    /// <summary>Forwards an interaction on a plugin page to its plugin and reloads the page.</summary>
    /// <param name="action">The interaction.</param>
    /// <param name="cancellationToken">Cancellation.</param>
    /// <returns>A task that completes when the plugin handled the action.</returns>
    [RelayCommand]
    private async Task SendPageActionAsync(ContributionAction? action, CancellationToken cancellationToken)
    {
        if (action is null)
        {
            return;
        }

        bool sent = await TryAsync(
            async () => await Connection.SendActionAsync(action.Contribution.PluginId, action.Contribution.ContributionId, action.Action, cancellationToken),
            "Plugin action failed");
        if (sent)
        {
            await RefreshPagesAsync(cancellationToken);
        }
    }

    // Only the page on screen is reloaded, and a reload already in flight absorbs further requests.
    private void OnPluginRenderRequested(object? sender, RenderRequestedNotification e)
    {
        if (CurrentPluginPage is not { } page || page.PluginId != e.PluginId || page.ContributionId != e.ContributionId || _renderRefreshing)
        {
            return;
        }

        _ = RefreshForRenderAsync();
    }

    private async Task RefreshForRenderAsync()
    {
        _renderRefreshing = true;
        try
        {
            await RefreshPagesAsync(CancellationToken.None);
        }
        finally
        {
            _renderRefreshing = false;
        }
    }

    private void OnConnectionChanged(object? sender, EventArgs e)
    {
        IsDisconnected = !Connection.IsConnected;
        if (Connection.IsConnected)
        {
            _ = LoadPagesAfterConnectAsync();
        }
    }

    private async Task LoadPagesAfterConnectAsync()
    {
        int generation = ++_loadGeneration;
        await RefreshPagesAsync(CancellationToken.None);
        foreach (TimeSpan delay in EmptyPagesRetryDelays)
        {
            if (generation != _loadGeneration || !Connection.IsConnected)
            {
                return;
            }

            await Task.Delay(delay, _time);
            await RefreshPagesAsync(CancellationToken.None);
        }

        while (generation == _loadGeneration && Connection.IsConnected)
        {
            await Task.Delay(BundledPluginUpgradePollInterval, _time);
            await RefreshPagesAsync(CancellationToken.None);
        }
    }

    // While another window is in front the agent shows the same news on the desktop instead.
    private void OnNotification(object? sender, NotificationEventArgs e)
    {
        if (_isActive())
        {
            TimeSpan lifetime = TimeSpan.FromSeconds(e.Notification.Level == NotificationLevel.Error ? 8 : 4);
            Snackbar.Show(ServiceNotices.From(e.Notification, _connection.Session, lifetime));
        }
    }
}
