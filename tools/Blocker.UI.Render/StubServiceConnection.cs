using Blocker.Contracts;
using Blocker.Sdk.Session;
using Blocker.UI.Services;

namespace Blocker.UI.Render;

/// <summary>
/// The UI's service connection without a service: canned answers for the IPC methods the view models call, plugin contributions
/// and actions served by the in-process <see cref="PluginWorld"/>, and a session state the scenario sets.
/// </summary>
internal sealed class StubServiceConnection : IServiceConnection
{
    private static readonly Guid SessionId = new("5e5510a0-0000-4000-8000-00000000d0e5");

    private static readonly InstalledAppDto[] InstalledApps =
    [
        App("Visual Studio Code", @"C:\Users\Anna\AppData\Local\Programs\Microsoft VS Code\Code.exe", 'V', 0x2F7FD0, AppSourceDto.StartMenu | AppSourceDto.Registry | AppSourceDto.Running),
        App("Microsoft Edge", @"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe", 'E', 0x1B9E8C, AppSourceDto.StartMenu | AppSourceDto.Registry | AppSourceDto.Running),
        App("Windows Terminal", null, 'T', 0x4D4D5C, AppSourceDto.StartMenu | AppSourceDto.StorePackage, "Microsoft.WindowsTerminal_8wekyb3d8bbwe"),
        App("Obsidian", @"C:\Users\Anna\AppData\Local\Obsidian\Obsidian.exe", 'O', 0x7C5CD6, AppSourceDto.StartMenu | AppSourceDto.Registry),
        App("Microsoft Word", @"C:\Program Files\Microsoft Office\root\Office16\WINWORD.EXE", 'W', 0x2B579A, AppSourceDto.StartMenu | AppSourceDto.Registry),
        App("Microsoft Excel", @"C:\Program Files\Microsoft Office\root\Office16\EXCEL.EXE", 'X', 0x217346, AppSourceDto.StartMenu | AppSourceDto.Registry),
        App("Firefox", @"C:\Program Files\Mozilla Firefox\firefox.exe", 'F', 0xE66000, AppSourceDto.StartMenu | AppSourceDto.Registry),
        App("Notepad", @"C:\Windows\System32\notepad.exe", 'N', 0x5A6A7A, AppSourceDto.StartMenu),
        App("Calculator", null, 'C', 0x3A7A5C, AppSourceDto.StartMenu | AppSourceDto.StorePackage, "Microsoft.WindowsCalculator_8wekyb3d8bbwe"),
        App("Slack", @"C:\Users\Anna\AppData\Local\slack\slack.exe", 'S', 0x611F69, AppSourceDto.StartMenu | AppSourceDto.Registry | AppSourceDto.Running),
        App("Discord", @"C:\Users\Anna\AppData\Local\Discord\app-1.0.9172\Discord.exe", 'D', 0x5865F2, AppSourceDto.StartMenu | AppSourceDto.Registry),
        App("Spotify", @"C:\Users\Anna\AppData\Roaming\Spotify\Spotify.exe", 'S', 0x1DB954, AppSourceDto.StartMenu | AppSourceDto.Registry | AppSourceDto.Running),
        App("Steam", @"C:\Program Files (x86)\Steam\steam.exe", 'S', 0x1B2838, AppSourceDto.StartMenu | AppSourceDto.Registry),
        App("Zoom", @"C:\Users\Anna\AppData\Roaming\Zoom\bin\Zoom.exe", 'Z', 0x2D8CFF, AppSourceDto.StartMenu | AppSourceDto.Registry),
        App("Figma", @"C:\Users\Anna\AppData\Local\Figma\Figma.exe", 'F', 0xA259FF, AppSourceDto.StartMenu | AppSourceDto.Registry),
        App("7-Zip File Manager", @"C:\Program Files\7-Zip\7zFM.exe", '7', 0x3A4A5A, AppSourceDto.StartMenu | AppSourceDto.Registry),
        App("Windows Media Player", null, 'M', 0x0F6CBD, AppSourceDto.StartMenu | AppSourceDto.StorePackage, "Microsoft.ZuneMusic_8wekyb3d8bbwe"),
        App("Paint", @"C:\Windows\System32\mspaint.exe", 'P', 0xD9534F, AppSourceDto.StartMenu),
    ];

    private readonly Func<PluginWorld> _world;
    private readonly Dictionary<string, string> _settings = new(StringComparer.Ordinal);
    private readonly Dictionary<string, bool> _pluginEnabled = new(StringComparer.Ordinal);
    private readonly HashSet<string> _removedPlugins = new(StringComparer.Ordinal);
    private AppSetsDto _sets = SeedSets();
    private AppRulesDto _rules = SeedRules();
    private TimeSpan _sessionLeft;
    private TimeSpan _passLeft;
    private int _passesLeft = 2;

    public StubServiceConnection(Func<PluginWorld> world) => _world = world;

    public event EventHandler? ConnectionChanged
    {
        add { }
        remove { }
    }

    public event EventHandler? SessionChanged;

    public event EventHandler<NotificationEventArgs>? NotificationReceived
    {
        add { }
        remove { }
    }

    public event EventHandler? UpdateChanged;

    public event EventHandler<RenderRequestedNotification>? PluginRenderRequested
    {
        add { }
        remove { }
    }

    public bool IsConnected => true;

    public SessionSnapshot Session { get; private set; } = SessionSnapshot.Idle;

    public UpdateStatusDto Update { get; private set; } = Updates.None;

    /// <summary>Sets the session the dashboard shows. An active session is pushed twice so its progress bar is partly filled.</summary>
    /// <param name="kind"><c>idle</c>, <c>active</c> or <c>pass</c>.</param>
    public void SetSession(string kind)
    {
        TimeSpan pass = TimeSpan.FromMinutes(10);
        switch (kind)
        {
            case "active":
                Push(new SessionSnapshot(SessionPhase.Active, SessionId, TimeSpan.FromHours(2), null, 2, 2, pass));
                Push(new SessionSnapshot(SessionPhase.Active, SessionId, TimeSpan.FromMinutes(72), null, 2, 2, pass));
                break;
            case "pass":
                Push(new SessionSnapshot(SessionPhase.Active, SessionId, TimeSpan.FromHours(2), null, 2, 2, pass));
                Push(new SessionSnapshot(SessionPhase.EmergencyPass, SessionId, TimeSpan.FromMinutes(64), TimeSpan.FromSeconds(48), 1, 2, pass));
                break;
            default:
                Push(SessionSnapshot.Idle);
                break;
        }
    }

    /// <summary>Sets the update state the banner and the Updates section show.</summary>
    /// <param name="kind"><c>none</c>, <c>downloading</c>, <c>ready</c>, <c>installing</c>, <c>failed</c> or <c>checkFailed</c>.</param>
    public void SetUpdate(string kind)
    {
        Update = Updates.For(kind);
        UpdateChanged?.Invoke(this, EventArgs.Empty);
    }

    public async ValueTask<TResponse> InvokeAsync<TRequest, TResponse>(string method, TRequest request, CancellationToken cancellationToken)
    {
        object response = method switch
        {
            IpcMethods.UiGetContributions => await _world().RenderSlotAsync(((GetContributionsRequest)(object)request!).Slot, cancellationToken),
            IpcMethods.UiSendAction => await SendAsync((SendActionRequest)(object)request!, cancellationToken),
            IpcMethods.AllowlistSet => new OperationResponse(true, []),
            IpcMethods.AppSetsSet => SaveSets((AppSetsDto)(object)request!),
            IpcMethods.AppRulesSet => SaveRules((AppRulesDto)(object)request!),
            IpcMethods.SessionStart => StartSession((StartSessionRequest)(object)request!),
            IpcMethods.SessionBreakGlass when Interactive => BreakGlass(),
            IpcMethods.SettingsSet when Interactive => SaveSettings((SettingsDto)(object)request!),
            IpcMethods.PluginsSetEnabled when Interactive => SetPluginEnabled((SetPluginEnabledRequest)(object)request!),
            IpcMethods.PluginsRemove when Interactive => RemovePlugin((RemovePluginRequest)(object)request!),
            IpcMethods.PluginsInstall when Interactive => new InstallPluginResponse(false, null, ["The package is not a valid plugin."], "Package"),
            _ => throw new IpcException(IpcErrorCode.NotFound, $"The render harness has no answer for {method}."),
        };
        return (TResponse)response;
    }

    /// <summary>Gets or sets how long an app scan takes to answer.</summary>
    public TimeSpan ScanDelay { get; set; }

    /// <summary>Gets or sets whether the stub behaves like a service that changes state (sessions start, settings and plugins persist); renders leave it off.</summary>
    public bool Interactive { get; set; }

    /// <summary>Lets <paramref name="elapsed"/> of session time pass: the session ends at zero and an emergency pass falls back to the session.</summary>
    /// <param name="elapsed">The time that passed.</param>
    public void AdvanceSession(TimeSpan elapsed)
    {
        if (Session.Phase == SessionPhase.Idle)
        {
            return;
        }

        _sessionLeft -= elapsed;
        if (_sessionLeft <= TimeSpan.Zero)
        {
            Push(SessionSnapshot.Idle);
            return;
        }

        if (Session.Phase == SessionPhase.EmergencyPass)
        {
            _passLeft -= elapsed;
            if (_passLeft <= TimeSpan.Zero)
            {
                Push(new SessionSnapshot(SessionPhase.Active, Session.SessionId, _sessionLeft, null, _passesLeft, 2, TimeSpan.FromMinutes(10)));
                return;
            }

            Push(new SessionSnapshot(SessionPhase.EmergencyPass, Session.SessionId, _sessionLeft, _passLeft, _passesLeft, 2, TimeSpan.FromMinutes(10)));
            return;
        }

        Push(new SessionSnapshot(SessionPhase.Active, Session.SessionId, _sessionLeft, null, _passesLeft, 2, TimeSpan.FromMinutes(10)));
    }

    private async ValueTask<TResponse> SlowScanAsync<TResponse>(CancellationToken cancellationToken)
    {
        await Task.Delay(ScanDelay, cancellationToken);
        return (TResponse)(object)new ScanAppsResponse(InstalledApps);
    }

    public ValueTask<TResponse> InvokeAsync<TResponse>(string method, CancellationToken cancellationToken)
    {
        if (method == IpcMethods.AllowlistScanApps && ScanDelay > TimeSpan.Zero)
        {
            return SlowScanAsync<TResponse>(cancellationToken);
        }

        object response = method switch
        {
            IpcMethods.PluginsList => new ListPluginsResponse(PluginList()),
            IpcMethods.AllowlistScanApps => new ScanAppsResponse(InstalledApps),
            IpcMethods.AllowlistGet => StoredAllowlist(),
            IpcMethods.AppSetsGet => _sets,
            IpcMethods.AppRulesGet => _rules,
            IpcMethods.AppRulesStatus => new AppRulesStatusResponse([.. _rules.Rules.Select(RuleStatus)]),
            IpcMethods.SettingsGet => new SettingsDto(new Dictionary<string, string>(_settings)),
            IpcMethods.SessionUseEmergencyPass when Interactive => UseEmergencyPass(),
            IpcMethods.UpdatesGetStatus or IpcMethods.UpdatesCheck => Update,
            IpcMethods.UpdatesInstall => new OperationResponse(true, []),
            _ => throw new IpcException(IpcErrorCode.NotFound, $"The render harness has no answer for {method}."),
        };
        return ValueTask.FromResult((TResponse)response);
    }

    private static AllowlistDto StoredAllowlist() => new(
        [.. InstalledApps.Where(a => a.DisplayName is "Visual Studio Code" or "Microsoft Edge" or "Windows Terminal" or "Obsidian" or "Microsoft Word")
            .Select(a => new AllowlistEntryDto(a.DisplayName, a.ExecutablePath, a.Sha256, a.PackageFamilyName))],
        ["github.com", "learn.microsoft.com", "*.stackoverflow.com", "docs.rs"]);

    private static AllowlistEntryDto Entry(string name)
    {
        InstalledAppDto app = InstalledApps.First(a => a.DisplayName == name);
        return new AllowlistEntryDto(app.DisplayName, app.ExecutablePath, app.Sha256, app.PackageFamilyName);
    }

    private static AppSetsDto SeedSets() => new(
    [
        new AppSetDto("Daily setup", [.. new[] { "Visual Studio Code", "Microsoft Edge", "Windows Terminal", "Obsidian", "Microsoft Word" }.Select(Entry)], ["github.com", "learn.microsoft.com", "*.stackoverflow.com", "docs.rs"]),
        new AppSetDto("Deep work", [Entry("Visual Studio Code"), Entry("Windows Terminal"), Entry("Obsidian")], ["github.com", "docs.rs"]),
        new AppSetDto("Writing", [Entry("Obsidian"), Entry("Microsoft Word")], []),
    ]);

    // Discord is blocked on weekdays 9-17 (it is Monday 10:30 in every render), Spotify has a 60 minute pool, Steam a weekly one;
    // youtube.com is blocked on weekdays 9-17, reddit.com in the evenings, x.com all week.
    private static AppRulesDto SeedRules() => new(
    [
        new AppRuleDto(
            Entry("Discord"),
            [.. Enumerable.Range(0, 5).Select(day => new WeeklyRangeDto(day, 9 * 60, 17 * 60))],
            new AppBudgetDto(AppBudgetMode.None, 0, null, 0)),
        new AppRuleDto(Entry("Spotify"), [], new AppBudgetDto(AppBudgetMode.Daily, 60, null, 0)),
        new AppRuleDto(Entry("Steam"), [new WeeklyRangeDto(5, 10 * 60, 12 * 60)], new AppBudgetDto(AppBudgetMode.Weekly, 0, null, 300)),
    ],
    [
        new SiteRuleDto("youtube.com", [.. Enumerable.Range(0, 5).Select(day => new WeeklyRangeDto(day, 9 * 60, 17 * 60))]),
        new SiteRuleDto("reddit.com", [.. Enumerable.Range(0, 7).Select(day => new WeeklyRangeDto(day, 18 * 60, 23 * 60))]),
        new SiteRuleDto("x.com", [.. Enumerable.Range(0, 7).Select(day => new WeeklyRangeDto(day, 0, 24 * 60))]),
    ]);

    private static AppRuleStatusDto RuleStatus(AppRuleDto rule) => rule.App.DisplayName switch
    {
        "Discord" => new AppRuleStatusDto(rule.App, AppRuleState.ScheduledBlock, 0, null, ScenarioRunner.Now.Date.AddHours(17)),
        "Spotify" => new AppRuleStatusDto(rule.App, AppRuleState.Allowed, 42 * 60, 18 * 60, null),
        _ => new AppRuleStatusDto(rule.App, AppRuleState.Allowed, 190 * 60, 110 * 60, null),
    };

    private OperationResponse SaveSets(AppSetsDto sets)
    {
        _sets = sets;
        return new OperationResponse(true, []);
    }

    private OperationResponse SaveRules(AppRulesDto rules)
    {
        _rules = rules;
        return new OperationResponse(true, []);
    }

    private static InstalledAppDto App(string name, string? path, char letter, int color, AppSourceDto sources, string? family = null) =>
        new(name, path, path is null ? null : Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(path))), family, AppIcons.Png(letter, color), sources);

    private List<PluginInfoDto> PluginList() =>
    [
        .. _world().Plugins.Where(p => !_removedPlugins.Contains(p.Id)).Select(p => new PluginInfoDto(p.Id, p.Name, p.Version, p.Author, _pluginEnabled.GetValueOrDefault(p.Id, true), p.Capabilities)),
        .. (_removedPlugins.Contains("com.example.weekly-review") ? [] : (PluginInfoDto[])[new PluginInfoDto("com.example.weekly-review", "Weekly Review", "0.3.2", "Jan Kowalski", _pluginEnabled.GetValueOrDefault("com.example.weekly-review", false), ["ui.page", "ui.settings"])]),
    ];

    private StartSessionResponse StartSession(StartSessionRequest request)
    {
        if (Interactive)
        {
            _sessionLeft = TimeSpan.FromMinutes(Math.Max(request.DurationMinutes, 1));
            _passesLeft = request.EmergencyPassesPerDay;
            Push(new SessionSnapshot(SessionPhase.Active, SessionId, _sessionLeft, null, _passesLeft, request.EmergencyPassesPerDay, TimeSpan.FromMinutes(Math.Max(request.EmergencyPassDurationMinutes, 1))));
        }

        return new StartSessionResponse(true, [], SessionId, "WD7K-9QXM-2PLA-4HTR");
    }

    private EmergencyPassResponse UseEmergencyPass()
    {
        if (Session.Phase == SessionPhase.Idle)
        {
            return new EmergencyPassResponse(EmergencyPassOutcome.NotInSession, SessionStatusDto.From(Session));
        }

        if (Session.Phase == SessionPhase.EmergencyPass)
        {
            return new EmergencyPassResponse(EmergencyPassOutcome.AlreadyActive, SessionStatusDto.From(Session));
        }

        if (_passesLeft <= 0)
        {
            return new EmergencyPassResponse(EmergencyPassOutcome.NoPassesLeft, SessionStatusDto.From(Session));
        }

        _passesLeft--;
        _passLeft = Session.EmergencyPassDuration;
        Push(new SessionSnapshot(SessionPhase.EmergencyPass, Session.SessionId, _sessionLeft, _passLeft, _passesLeft, Session.EmergencyPassesPerDay, Session.EmergencyPassDuration));
        return new EmergencyPassResponse(EmergencyPassOutcome.Started, SessionStatusDto.From(Session));
    }

    private BreakGlassResponse BreakGlass()
    {
        bool running = Session.Phase != SessionPhase.Idle;
        if (running)
        {
            Push(SessionSnapshot.Idle);
        }

        return new BreakGlassResponse(running);
    }

    private OperationResponse SaveSettings(SettingsDto settings)
    {
        foreach ((string key, string value) in settings.Values)
        {
            _settings[key] = value;
        }

        return new OperationResponse(true, []);
    }

    private OperationResponse SetPluginEnabled(SetPluginEnabledRequest request)
    {
        _pluginEnabled[request.PluginId] = request.Enabled;
        return new OperationResponse(true, []);
    }

    private OperationResponse RemovePlugin(RemovePluginRequest request)
    {
        _ = _removedPlugins.Add(request.PluginId);
        return new OperationResponse(true, []);
    }

    private async ValueTask<EmptyDto> SendAsync(SendActionRequest request, CancellationToken cancellationToken)
    {
        await _world().SendActionAsync(request, cancellationToken);
        return new EmptyDto();
    }

    private void Push(SessionSnapshot snapshot)
    {
        Session = snapshot;
        _world().SetSession(snapshot);
        SessionChanged?.Invoke(this, EventArgs.Empty);
    }
}

/// <summary>The canned update states of the render scenarios.</summary>
internal static class Updates
{
    private const string Current = "1.5.5";
    private const string Next = "1.6.0";
    private const string Notes = "Updates install in place and keep every setting.\nThe block notice no longer takes focus.\nSmaller fixes in the calendar and the forest.";

    public static UpdateStatusDto None { get; } = new(UpdateState.Idle, Current, LastCheckedUtc: new DateTimeOffset(2026, 11, 23, 9, 0, 0, TimeSpan.Zero));

    public static UpdateStatusDto For(string kind) => kind switch
    {
        "downloading" => new UpdateStatusDto(UpdateState.Downloading, Current, Next, Notes),
        "ready" => new UpdateStatusDto(UpdateState.Ready, Current, Next, Notes),
        "installing" => new UpdateStatusDto(UpdateState.Installing, Current, Next, Notes),
        "failed" => new UpdateStatusDto(UpdateState.Failed, Current, Next, Notes, "The downloaded installer did not match its checksum and was discarded."),
        "checkFailed" => new UpdateStatusDto(UpdateState.Idle, Current, Error: "Could not reach GitHub."),
        _ => None,
    };
}
