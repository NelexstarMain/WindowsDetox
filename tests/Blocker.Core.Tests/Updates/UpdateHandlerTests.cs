using Blocker.Contracts;
using Blocker.Core.Ipc;
using Blocker.Core.ServiceHost;
using Blocker.Core.Tests.ServiceHost;

namespace Blocker.Core.Tests.Updates;

public sealed class UpdateHandlerTests
{
    private const IpcCallerRole User = IpcCallerRole.User;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task<IpcErrorCode> CodeOfAsync(Func<ValueTask> call)
    {
        IpcException error = await Assert.ThrowsAsync<IpcException>(async () => await call());
        return error.Code;
    }

    private static ValueTask<UpdateStatusDto> CheckAsync(IpcClient client) => client.InvokeAsync<UpdateStatusDto>(IpcMethods.UpdatesCheck, Ct);

    private static ValueTask<OperationResponse> InstallAsync(IpcClient client) => client.InvokeAsync<OperationResponse>(IpcMethods.UpdatesInstall, Ct);

    private static async Task<UpdateStatusDto> WaitForStateAsync(IpcClient client, UpdateState state)
    {
        var reached = new TaskCompletionSource<UpdateStatusDto>(TaskCreationOptions.RunContinuationsAsynchronously);
        client.NotificationReceived += (_, e) =>
        {
            if (e.Method == IpcMethods.EventUpdateChanged && IpcJson.FromElement<UpdateStatusDto>(e.Parameters) is { } pushed && pushed.State == state)
            {
                _ = reached.TrySetResult(pushed);
            }
        };
        _ = await client.InvokeAsync<SubscribeResponse>(IpcMethods.EventsSubscribe, Ct);
        UpdateStatusDto current = await client.InvokeAsync<UpdateStatusDto>(IpcMethods.UpdatesGetStatus, Ct);
        return current.State == state ? current : await reached.Task.WaitAsync(TimeSpan.FromSeconds(30), Ct);
    }

    [Fact]
    public async Task The_status_of_a_fresh_service_is_idle_and_names_the_running_version()
    {
        await using ServiceHostHarness h = await ServiceHostHarness.StartAsync();
        IpcClient client = await h.ConnectAsync(User);

        UpdateStatusDto status = await client.InvokeAsync<UpdateStatusDto>(IpcMethods.UpdatesGetStatus, Ct);

        Assert.Equal(UpdateState.Idle, status.State);
        Assert.Equal("1.5.5", status.CurrentVersion);
        Assert.Null(status.Version);
    }

    [Fact]
    public async Task A_check_finds_the_newer_release_and_the_service_downloads_it_in_the_background()
    {
        await using ServiceHostHarness h = await ServiceHostHarness.StartAsync();
        IpcClient client = await h.ConnectAsync(User);

        _ = await CheckAsync(client);
        UpdateStatusDto ready = await WaitForStateAsync(client, UpdateState.Ready);

        Assert.Equal("1.6.0", ready.Version);
        Assert.True(h.Fs.File.Exists(h.Fs.Path.Combine(h.Paths.UpdatesDirectory, "1.6.0", "WindowsDetox-Setup.exe")));
    }

    [Fact]
    public async Task Installing_launches_the_verified_installer_when_no_session_runs()
    {
        await using ServiceHostHarness h = await ServiceHostHarness.StartAsync();
        IpcClient client = await h.ConnectAsync(User);
        _ = await CheckAsync(client);
        _ = await WaitForStateAsync(client, UpdateState.Ready);

        OperationResponse response = await InstallAsync(client);

        Assert.True(response.Success);
        (string path, string arguments) = Assert.Single(h.UpdateLauncher.Started);
        Assert.StartsWith(h.Paths.UpdatesDirectory, path, StringComparison.Ordinal);
        Assert.Equal("--upgrade --quiet", arguments);
        Assert.Equal(UpdateState.Installing, (await client.InvokeAsync<UpdateStatusDto>(IpcMethods.UpdatesGetStatus, Ct)).State);
    }

    [Fact]
    public async Task Installing_is_refused_during_a_session_and_during_an_emergency_pass()
    {
        await using ServiceHostHarness h = await ServiceHostHarness.StartAsync();
        IpcClient client = await h.ConnectAsync(IpcCallerRole.User | IpcCallerRole.Administrator);
        _ = await CheckAsync(client);
        _ = await WaitForStateAsync(client, UpdateState.Ready);
        Assert.True((await client.InvokeAsync<StartSessionRequest, StartSessionResponse>(IpcMethods.SessionStart, ServiceHostHarness.Request(), Ct)).Success);

        Assert.Equal(IpcErrorCode.NotAllowedDuringSession, await CodeOfAsync(async () => await InstallAsync(client)));
        _ = await client.InvokeAsync<EmergencyPassResponse>(IpcMethods.SessionUseEmergencyPass, Ct);
        Assert.Equal(IpcErrorCode.NotAllowedDuringSession, await CodeOfAsync(async () => await InstallAsync(client)));
        Assert.Empty(h.UpdateLauncher.Started);
    }

    [Fact]
    public async Task Installing_without_a_ready_update_is_a_refusal_not_an_error()
    {
        await using ServiceHostHarness h = await ServiceHostHarness.StartAsync();
        IpcClient client = await h.ConnectAsync(User);

        OperationResponse response = await InstallAsync(client);

        Assert.False(response.Success);
        Assert.Empty(h.UpdateLauncher.Started);
    }

    [Fact]
    public async Task A_finished_upgrade_makes_the_new_service_start_the_agent_again_and_clears_the_marker()
    {
        await using ServiceHostHarness h = await ServiceHostHarness.StartAsync();
        string marker = h.Fs.Path.Combine(h.Paths.UpdatesDirectory, "upgrade-pending.txt");
        h.Fs.File.WriteAllText(marker, "1.5.5\n");

        await h.RestartAsync();

        Assert.Contains(h.Launcher.Launches, launch => launch.Path == h.Paths.UiExecutablePath && launch.Arguments == "--agent");
        Assert.False(h.Fs.File.Exists(marker));
    }

    [Fact]
    public async Task An_interrupted_upgrade_is_reported_as_failed_after_the_restart()
    {
        await using ServiceHostHarness h = await ServiceHostHarness.StartAsync();
        h.Fs.File.WriteAllText(h.Fs.Path.Combine(h.Paths.UpdatesDirectory, "upgrade-pending.txt"), "1.6.0\n");

        await h.RestartAsync();
        IpcClient client = await h.ConnectAsync(User);
        UpdateStatusDto status = await client.InvokeAsync<UpdateStatusDto>(IpcMethods.UpdatesGetStatus, Ct);

        Assert.Equal(UpdateState.Failed, status.State);
        Assert.Equal("1.6.0", status.Version);
        Assert.DoesNotContain(h.Launcher.Launches, launch => launch.Arguments == "--agent");
    }

    [Fact]
    public async Task The_automatic_check_setting_defaults_to_on_and_can_be_switched_off_outside_a_session()
    {
        await using ServiceHostHarness h = await ServiceHostHarness.StartAsync();
        IpcClient client = await h.ConnectAsync(IpcCallerRole.User | IpcCallerRole.Administrator);

        SettingsDto before = await client.InvokeAsync<SettingsDto>(IpcMethods.SettingsGet, Ct);
        OperationResponse saved = await client.InvokeAsync<SettingsDto, OperationResponse>(
            IpcMethods.SettingsSet,
            new SettingsDto(new Dictionary<string, string> { [ServiceSettingKeys.UpdatesAutoCheck] = "off" }),
            Ct);
        SettingsDto after = await client.InvokeAsync<SettingsDto>(IpcMethods.SettingsGet, Ct);

        Assert.Equal("on", before.Values[ServiceSettingKeys.UpdatesAutoCheck]);
        Assert.True(saved.Success);
        Assert.Equal("off", after.Values[ServiceSettingKeys.UpdatesAutoCheck]);
    }
}
