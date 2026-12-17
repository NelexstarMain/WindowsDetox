using Blocker.Contracts;
using Blocker.Sdk.Session;

namespace Blocker.UI.Services;

/// <summary>
/// The connection of a platform head whose engine does not exist yet (ADR 0009): it keeps what the user saves for this run, lists no
/// apps and no plugins, and refuses to start a session, because nothing on this platform could enforce it.
/// </summary>
internal sealed class PreviewServiceConnection : IServiceConnection
{
    /// <summary>The reason every enforcing request is refused.</summary>
    public const string NotAvailable = "Blocking is not available on this platform yet. This build is a preview of the app.";

    private AllowlistDto _allowlist = new([], []);
    private AppSetsDto _sets = new([]);
    private AppRulesDto _rules = new([], []);
    private SettingsDto _settings = new(new Dictionary<string, string>());

    /// <inheritdoc />
    public event EventHandler? ConnectionChanged
    {
        add { }
        remove { }
    }

    /// <inheritdoc />
    public event EventHandler? SessionChanged
    {
        add { }
        remove { }
    }

    /// <inheritdoc />
    public event EventHandler<NotificationEventArgs>? NotificationReceived
    {
        add { }
        remove { }
    }

    /// <inheritdoc />
    public event EventHandler? UpdateChanged
    {
        add { }
        remove { }
    }

    /// <inheritdoc />
    public event EventHandler<RenderRequestedNotification>? PluginRenderRequested
    {
        add { }
        remove { }
    }

    /// <inheritdoc />
    public bool IsConnected => true;

    /// <inheritdoc />
    public SessionSnapshot Session => SessionSnapshot.Idle;

    /// <inheritdoc />
    public UpdateStatusDto Update { get; } = new(UpdateState.Idle, ApplicationVersion.Current);

    /// <inheritdoc />
    public ValueTask<TResponse> InvokeAsync<TRequest, TResponse>(string method, TRequest request, CancellationToken cancellationToken)
    {
        object response = method switch
        {
            IpcMethods.SessionStart => new StartSessionResponse(false, [NotAvailable], null, null),
            IpcMethods.AllowlistSet => Saved(() => _allowlist = (AllowlistDto)(object)request!),
            IpcMethods.AppSetsSet => Saved(() => _sets = (AppSetsDto)(object)request!),
            IpcMethods.AppRulesSet => Saved(() => _rules = (AppRulesDto)(object)request!),
            IpcMethods.SettingsSet => Saved(() => _settings = (SettingsDto)(object)request!),
            IpcMethods.UiGetContributions => new GetContributionsResponse(((GetContributionsRequest)(object)request!).Slot, []),
            IpcMethods.UiSendAction => new EmptyDto(),
            IpcMethods.PluginsInstall => new InstallPluginResponse(false, null, [NotAvailable]),
            IpcMethods.PluginsRemove or IpcMethods.PluginsSetEnabled => new OperationResponse(false, [NotAvailable]),
            _ => throw new IpcException(IpcErrorCode.NotFound, $"The preview has no answer for {method}."),
        };
        return ValueTask.FromResult((TResponse)response);
    }

    /// <inheritdoc />
    public ValueTask<TResponse> InvokeAsync<TResponse>(string method, CancellationToken cancellationToken)
    {
        object response = method switch
        {
            IpcMethods.AllowlistScanApps => new ScanAppsResponse([]),
            IpcMethods.AllowlistGet => _allowlist,
            IpcMethods.AppSetsGet => _sets,
            IpcMethods.AppRulesGet => _rules,
            IpcMethods.AppRulesStatus => new AppRulesStatusResponse([]),
            IpcMethods.SettingsGet => _settings,
            IpcMethods.PluginsList => new ListPluginsResponse([]),
            IpcMethods.UpdatesGetStatus or IpcMethods.UpdatesCheck => Update,
            IpcMethods.UpdatesInstall => new OperationResponse(false, [NotAvailable]),
            _ => throw new IpcException(IpcErrorCode.NotFound, $"The preview has no answer for {method}."),
        };
        return ValueTask.FromResult((TResponse)response);
    }

    private static OperationResponse Saved(Action save)
    {
        save();
        return new OperationResponse(true, []);
    }
}
