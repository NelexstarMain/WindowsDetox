using System.IO.Abstractions.TestingHelpers;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using Blocker.Contracts;
using Blocker.Core.Updates;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace Blocker.Core.Tests.Updates;

internal sealed class UpdateHarness
{
    private int _sessionChecks;
    private int _upgraded;

    public UpdateHarness()
    {
        Release = ReleaseJson.Release("v1.6.0", setupSize: Installer.Length);
        Http.Respond = Route;
        Service = Create(new ReleaseVersion(1, 5, 5));
    }

    public static CancellationToken Ct => TestContext.Current.CancellationToken;

    public MockFileSystem Fs { get; } = new();

    public StubHttpHandler Http { get; } = new();

    public FakeInstallerLauncher Launcher { get; } = new();

    public FakeTimeProvider Time { get; } = new(new DateTimeOffset(2026, 11, 29, 12, 0, 0, TimeSpan.Zero));

    public List<UpdateStatusDto> Published { get; } = [];

    public string Directory { get; } = MockUnixSupport.Path(@"C:\ProgramData\WindowsDetox\updates");

    public byte[] Installer { get; set; } = Encoding.ASCII.GetBytes(new string('i', 1024));

    public string? ChecksumLine { get; set; }

    public GitHubRelease? Release { get; set; }

    public HttpStatusCode? ApiStatus { get; set; }

    public bool SessionActive { get; set; }

    public bool AutoCheck { get; set; } = true;

    public Func<int, bool>? SessionByCall { get; set; }

    public int Upgraded => _upgraded;

    public UpdateService Service { get; private set; }

    public string InstallerPath => Fs.Path.Combine(Directory, "1.6.0", UpdateSource.SetupAssetName);

    public string MarkerPath => Fs.Path.Combine(Directory, UpgradeMarker.FileName);

    public static string Sha256(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    public UpdateService Create(ReleaseVersion current) => Service = new UpdateService(
        new UpdateServiceOptions
        {
            FileSystem = Fs,
            Client = new GitHubReleaseClient(new HttpClient(Http), current.ToString()),
            Launcher = Launcher,
            Time = Time,
            UpdatesDirectory = Directory,
            CurrentVersion = current,
            IsSessionActive = () => SessionByCall?.Invoke(Interlocked.Increment(ref _sessionChecks)) ?? SessionActive,
            AutoCheckEnabled = _ => ValueTask.FromResult(AutoCheck),
            Publish = (status, _) =>
            {
                lock (Published)
                {
                    Published.Add(status);
                }

                return ValueTask.CompletedTask;
            },
            OnUpgraded = () => Interlocked.Increment(ref _upgraded),
        },
        NullLogger<UpdateService>.Instance);

    public async Task<UpdateStatusDto> CheckUntilReadyAsync()
    {
        _ = await Service.CheckAsync(Ct);
        await Service.DownloadCompletion;
        return Service.Status;
    }

    public async Task AdvanceUntilAsync(Func<bool> condition)
    {
        for (int i = 0; i < 100_000 && !condition(); i++)
        {
            Time.Advance(TimeSpan.FromSeconds(30));
            await Task.Yield();
        }

        Assert.True(condition(), "The condition was not reached.");
    }

    public IReadOnlyList<UpdateState> States()
    {
        lock (Published)
        {
            return [.. Published.Select(static s => s.State)];
        }
    }

    private HttpResponseMessage Route(HttpRequestMessage request) =>
        request.RequestUri!.Host == "api.github.com" && ApiStatus is { } status
            ? StubHttpHandler.WithHeader(new HttpResponseMessage(status), "Retry-After", "7200")
            : ReleaseJson.Serve(request, Release!, Installer, ChecksumLine);
}

public sealed class UpdateServiceTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_newer_release_is_downloaded_verified_and_becomes_ready()
    {
        var h = new UpdateHarness { Release = ReleaseJson.Release("v1.6.0", body: "Calm banner.", setupSize: 1024) };

        UpdateStatusDto status = await h.CheckUntilReadyAsync();

        Assert.Equal(UpdateState.Ready, status.State);
        Assert.Equal("1.6.0", status.Version);
        Assert.Equal("1.5.5", status.CurrentVersion);
        Assert.Equal("Calm banner.", status.Notes);
        Assert.Null(status.Error);
        Assert.Equal(h.Time.GetUtcNow(), status.LastCheckedUtc);
        Assert.Equal(h.Installer, h.Fs.File.ReadAllBytes(h.InstallerPath));
        Assert.Equal([UpdateState.UpdateAvailable, UpdateState.Downloading, UpdateState.Ready], h.States());
    }

    [Fact]
    public async Task A_release_that_is_not_newer_leaves_the_state_idle_and_notes_the_check_time()
    {
        var h = new UpdateHarness { Release = ReleaseJson.Release("v1.5.5") };

        UpdateStatusDto status = await h.Service.CheckAsync(Ct);

        Assert.Equal(UpdateState.Idle, status.State);
        Assert.Null(status.Version);
        Assert.Null(status.Error);
        Assert.Equal(h.Time.GetUtcNow(), status.LastCheckedUtc);
        Assert.DoesNotContain(h.Published, static s => s.State != UpdateState.Idle);
        Assert.Equal(1, h.Http.Count("api.github.com"));
        Assert.Equal(0, h.Http.Count("github.com"));
    }

    [Theory]
    [InlineData("latest-build", false, false)]
    [InlineData("v1.6.0", true, false)]
    [InlineData("v1.6.0", false, true)]
    public async Task The_build_channel_drafts_and_prereleases_are_never_downloaded(string tag, bool draft, bool prerelease)
    {
        var h = new UpdateHarness { Release = ReleaseJson.Release(tag, draft, prerelease) };

        UpdateStatusDto status = await h.CheckUntilReadyAsync();

        Assert.Equal(UpdateState.Idle, status.State);
        Assert.Equal(0, h.Http.Count("github.com"));
    }

    [Fact]
    public async Task A_second_check_sends_the_etag_and_a_304_changes_nothing()
    {
        var h = new UpdateHarness();
        _ = await h.CheckUntilReadyAsync();
        int downloads = h.Http.Count("github.com");

        UpdateStatusDto status = await h.Service.CheckAsync(Ct);

        Assert.Equal(UpdateState.Ready, status.State);
        Assert.Equal("\"e1\"", h.Http.Requests.Last(r => r.RequestUri!.Host == "api.github.com").Headers.IfNoneMatch.Single().Tag);
        Assert.Equal(downloads, h.Http.Count("github.com"));
    }

    [Fact]
    public async Task A_checksum_mismatch_fails_the_update_and_deletes_the_file()
    {
        var h = new UpdateHarness { ChecksumLine = new string('0', 64) + "  WindowsDetox-Setup.exe" };

        UpdateStatusDto status = await h.CheckUntilReadyAsync();

        Assert.Equal(UpdateState.Failed, status.State);
        Assert.Equal("1.6.0", status.Version);
        Assert.Contains("checksum", status.Error, StringComparison.Ordinal);
        Assert.False(h.Fs.File.Exists(h.InstallerPath));
        Assert.Empty(h.Fs.Directory.GetFiles(h.Directory, "*", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task An_unreadable_checksum_file_fails_the_update_before_the_installer_is_downloaded()
    {
        var h = new UpdateHarness { ChecksumLine = "not a checksum" };

        UpdateStatusDto status = await h.CheckUntilReadyAsync();

        Assert.Equal(UpdateState.Failed, status.State);
        Assert.Contains(h.Http.Requests, r => r.RequestUri!.AbsolutePath.EndsWith(".sha256", StringComparison.Ordinal));
        Assert.DoesNotContain(h.Http.Requests, r => r.RequestUri!.AbsolutePath.EndsWith(".exe", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_download_shorter_than_the_published_size_fails_the_update()
    {
        var h = new UpdateHarness { Release = ReleaseJson.Release("v1.6.0", setupSize: 4096) };

        UpdateStatusDto status = await h.CheckUntilReadyAsync();

        Assert.Equal(UpdateState.Failed, status.State);
        Assert.False(h.Fs.File.Exists(h.InstallerPath));
    }

    [Fact]
    public async Task A_redirect_to_an_untrusted_host_fails_the_update()
    {
        var h = new UpdateHarness();
        Func<HttpRequestMessage, HttpResponseMessage> inner = h.Http.Respond;
        h.Http.Respond = request => request.RequestUri!.AbsolutePath.EndsWith(".exe", StringComparison.Ordinal)
            ? StubHttpHandler.Redirect("https://evil.example/payload.exe")
            : inner(request);

        UpdateStatusDto status = await h.CheckUntilReadyAsync();

        Assert.Equal(UpdateState.Failed, status.State);
        Assert.Equal(0, h.Http.Count("evil.example"));
    }

    [Fact]
    public async Task A_manual_check_after_a_failed_download_tries_the_download_again()
    {
        var h = new UpdateHarness { ChecksumLine = new string('0', 64) };
        _ = await h.CheckUntilReadyAsync();
        h.ChecksumLine = null;

        UpdateStatusDto status = await h.CheckUntilReadyAsync();

        Assert.Equal(UpdateState.Ready, status.State);
    }

    [Fact]
    public async Task A_failed_check_leaves_the_state_idle_and_reports_why()
    {
        var h = new UpdateHarness { ApiStatus = HttpStatusCode.BadGateway };

        UpdateStatusDto status = await h.Service.CheckAsync(Ct);

        Assert.Equal(UpdateState.Idle, status.State);
        Assert.Contains("502", status.Error, StringComparison.Ordinal);
        Assert.Null(status.LastCheckedUtc);
    }

    [Fact]
    public async Task A_rate_limit_stops_all_requests_until_it_ends()
    {
        var h = new UpdateHarness { ApiStatus = (HttpStatusCode)429 };
        UpdateStatusDto limited = await h.Service.CheckAsync(Ct);
        h.ApiStatus = null;

        UpdateStatusDto stillLimited = await h.Service.CheckAsync(Ct);
        h.Time.Advance(TimeSpan.FromHours(2) + TimeSpan.FromSeconds(1));
        UpdateStatusDto afterwards = await h.Service.CheckAsync(Ct);

        Assert.Contains("limiting", limited.Error, StringComparison.Ordinal);
        Assert.Contains("limiting", stillLimited.Error, StringComparison.Ordinal);
        Assert.Equal(2, h.Http.Count("api.github.com"));
        Assert.Null(afterwards.Error);
    }

    [Fact]
    public async Task Installing_is_refused_while_a_session_is_running_and_the_update_stays_ready()
    {
        var h = new UpdateHarness();
        _ = await h.CheckUntilReadyAsync();
        h.SessionActive = true;

        OperationResponse response = await h.Service.InstallAsync(Ct);

        Assert.False(response.Success);
        Assert.Contains("session", Assert.Single(response.Errors), StringComparison.OrdinalIgnoreCase);
        Assert.Empty(h.Launcher.Started);
        Assert.Equal(UpdateState.Ready, h.Service.Status.State);
    }

    [Fact]
    public async Task A_session_that_starts_just_before_the_launch_still_stops_the_install()
    {
        var h = new UpdateHarness { SessionByCall = call => call >= 2 };
        _ = await h.CheckUntilReadyAsync();

        OperationResponse response = await h.Service.InstallAsync(Ct);

        Assert.False(response.Success);
        Assert.Empty(h.Launcher.Started);
        Assert.Equal(UpdateState.Ready, h.Service.Status.State);
    }

    [Theory]
    [InlineData(UpdateState.Idle)]
    [InlineData(UpdateState.Failed)]
    public async Task Installing_without_a_ready_update_is_refused(UpdateState state)
    {
        var h = new UpdateHarness();
        if (state == UpdateState.Failed)
        {
            h.ChecksumLine = new string('0', 64);
            _ = await h.CheckUntilReadyAsync();
        }

        OperationResponse response = await h.Service.InstallAsync(Ct);

        Assert.False(response.Success);
        Assert.Empty(h.Launcher.Started);
        Assert.Equal(state, h.Service.Status.State);
    }

    [Fact]
    public async Task Installing_hashes_the_file_again_and_launches_exactly_that_file_in_upgrade_mode()
    {
        var h = new UpdateHarness();
        _ = await h.CheckUntilReadyAsync();
        string? hashAtLaunch = null;
        h.Launcher.OnStart = path => hashAtLaunch = UpdateHarness.Sha256(h.Fs.File.ReadAllBytes(path));

        OperationResponse response = await h.Service.InstallAsync(Ct);

        Assert.True(response.Success);
        (string path, string arguments) = Assert.Single(h.Launcher.Started);
        Assert.Equal(h.InstallerPath, path);
        Assert.Equal("--upgrade --quiet", arguments);
        Assert.Equal(UpdateHarness.Sha256(h.Installer), hashAtLaunch);
        Assert.Equal(UpdateState.Installing, h.Service.Status.State);
    }

    [Fact]
    public async Task A_file_replaced_after_the_download_is_discarded_instead_of_launched()
    {
        var h = new UpdateHarness();
        _ = await h.CheckUntilReadyAsync();
        h.Fs.File.WriteAllBytes(h.InstallerPath, Encoding.ASCII.GetBytes("a different program"));

        OperationResponse response = await h.Service.InstallAsync(Ct);

        Assert.False(response.Success);
        Assert.Empty(h.Launcher.Started);
        Assert.False(h.Fs.File.Exists(h.InstallerPath));
        Assert.Equal(UpdateState.Failed, h.Service.Status.State);
        Assert.Contains("changed", h.Service.Status.Error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_launcher_that_cannot_start_the_installer_fails_the_update()
    {
        var h = new UpdateHarness();
        _ = await h.CheckUntilReadyAsync();
        h.Launcher.Failure = new InvalidOperationException("denied");

        OperationResponse response = await h.Service.InstallAsync(Ct);

        Assert.False(response.Success);
        Assert.Equal(UpdateState.Failed, h.Service.Status.State);
    }

    [Fact]
    public async Task An_installer_that_exits_with_an_error_marks_the_update_failed()
    {
        var h = new UpdateHarness();
        _ = await h.CheckUntilReadyAsync();
        _ = await h.Service.InstallAsync(Ct);

        h.Launcher.Exit(1);
        await h.Service.InstallerWatch;

        Assert.Equal(UpdateState.Failed, h.Service.Status.State);
        Assert.Contains("code 1", h.Service.Status.Error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_installer_that_found_a_session_returns_the_update_to_ready()
    {
        var h = new UpdateHarness();
        _ = await h.CheckUntilReadyAsync();
        _ = await h.Service.InstallAsync(Ct);

        h.Launcher.Exit(UpdateSource.InstallerSessionActiveExitCode);
        await h.Service.InstallerWatch;

        Assert.Equal(UpdateState.Ready, h.Service.Status.State);
    }

    [Fact]
    public async Task Checking_while_the_installer_runs_changes_nothing()
    {
        var h = new UpdateHarness();
        _ = await h.CheckUntilReadyAsync();
        _ = await h.Service.InstallAsync(Ct);
        int requests = h.Http.Requests.Count;

        UpdateStatusDto status = await h.Service.CheckAsync(Ct);

        Assert.Equal(UpdateState.Installing, status.State);
        Assert.Equal(requests, h.Http.Requests.Count);
    }

    [Fact]
    public async Task After_a_successful_upgrade_the_marker_and_leftovers_go_and_the_agent_is_relaunched()
    {
        var h = new UpdateHarness();
        h.Fs.AddFile(h.MarkerPath, new MockFileData("1.6.0\n"));
        h.Fs.AddFile(h.InstallerPath, new MockFileData("old installer"));
        UpdateService service = h.Create(new ReleaseVersion(1, 6, 0));

        await service.StartAsync(Ct);

        Assert.Equal(UpdateState.Idle, service.Status.State);
        Assert.Equal(1, h.Upgraded);
        Assert.False(h.Fs.File.Exists(h.MarkerPath));
        Assert.False(h.Fs.File.Exists(h.InstallerPath));
    }

    [Fact]
    public async Task An_upgrade_that_left_the_old_version_running_is_reported_as_failed()
    {
        var h = new UpdateHarness();
        h.Fs.AddFile(h.MarkerPath, new MockFileData("1.6.0\n"));

        await h.Service.StartAsync(Ct);

        Assert.Equal(UpdateState.Failed, h.Service.Status.State);
        Assert.Equal("1.6.0", h.Service.Status.Version);
        Assert.Contains("did not finish", h.Service.Status.Error, StringComparison.Ordinal);
        Assert.Equal(0, h.Upgraded);
        Assert.False(h.Fs.File.Exists(h.MarkerPath));
    }

    [Fact]
    public async Task An_unreadable_marker_is_removed_without_reporting_anything()
    {
        var h = new UpdateHarness();
        h.Fs.AddFile(h.MarkerPath, new MockFileData("garbage"));

        await h.Service.StartAsync(Ct);

        Assert.Equal(UpdateState.Idle, h.Service.Status.State);
        Assert.False(h.Fs.File.Exists(h.MarkerPath));
    }

    [Fact]
    public async Task The_background_loop_checks_after_the_startup_delay_and_then_every_interval()
    {
        var h = new UpdateHarness { Release = ReleaseJson.Release("v1.5.5") };
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(UpdateHarness.Ct);
        Task loop = h.Service.RunAsync(cts.Token);

        await Task.Yield();
        Assert.Equal(0, h.Http.Count("api.github.com"));
        h.Time.Advance(UpdateService.StartupDelay);
        await h.AdvanceUntilAsync(() => h.Http.Count("api.github.com") >= 1);
        int afterFirst = h.Http.Count("api.github.com");
        h.Time.Advance(UpdateService.CheckInterval);
        await h.AdvanceUntilAsync(() => h.Http.Count("api.github.com") > afterFirst);

        await cts.CancelAsync();
        await loop;
    }

    [Fact]
    public async Task The_background_loop_does_nothing_while_automatic_checks_are_off()
    {
        var h = new UpdateHarness { AutoCheck = false };
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(UpdateHarness.Ct);
        Task loop = h.Service.RunAsync(cts.Token);

        for (int i = 0; i < 5; i++)
        {
            h.Time.Advance(UpdateService.CheckInterval);
            await Task.Yield();
        }

        Assert.Empty(h.Http.Requests);
        await cts.CancelAsync();
        await loop;
    }

    [Fact]
    public async Task A_manual_check_works_while_automatic_checks_are_off()
    {
        var h = new UpdateHarness { AutoCheck = false };

        UpdateStatusDto status = await h.CheckUntilReadyAsync();

        Assert.Equal(UpdateState.Ready, status.State);
    }

    [Fact]
    public async Task A_withdrawn_release_clears_an_update_that_was_waiting()
    {
        var h = new UpdateHarness();
        _ = await h.CheckUntilReadyAsync();
        h.Release = ReleaseJson.Release("v1.5.5");
        h.Http.Respond = request => request.RequestUri!.Host == "api.github.com"
            ? StubHttpHandler.Json(ReleaseJson.Serialize(h.Release), "\"e2\"")
            : StubHttpHandler.Bytes(h.Installer);

        UpdateStatusDto status = await h.Service.CheckAsync(Ct);

        Assert.Equal(UpdateState.Idle, status.State);
        Assert.Null(status.Version);
        Assert.False(h.Fs.File.Exists(h.InstallerPath));
    }
}
