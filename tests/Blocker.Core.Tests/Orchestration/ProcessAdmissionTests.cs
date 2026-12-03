using System.IO.Abstractions.TestingHelpers;
using Blocker.Core.Orchestration;
using Blocker.Core.Policy;
using Blocker.Core.Ports;
using Blocker.Sdk.Model;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace Blocker.Core.Tests.Orchestration;

public sealed class ProcessAdmissionTests
{
    private const string Stub = @"C:\Program Files\WindowsDetox\Blocker.Stub.exe";
    private static readonly string Game = MockUnixSupport.Path(@"C:\Games\game.exe");
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 3, 1, 12, 0, 0, TimeSpan.Zero));
    private readonly FakeProcessController _controller = new();
    private readonly FakeUserSessionLauncher _launcher = new();
    private readonly MockFileSystem _fs = new();
    private readonly BlockNoticeSwitch _notice = new();

    private ProcessAdmission Create() => new(_controller, _launcher, new FileHasher(_fs), _notice, _time, NullLogger.Instance);

    [Fact]
    public void Block_screen_is_shown_once_per_image_within_the_dedupe_window()
    {
        ProcessAdmission admission = Create();

        admission.ShowBlockScreen(Stub, Game, 10, VerdictReason.NotAllowlisted);
        admission.ShowBlockScreen(Stub, Game, 11, VerdictReason.NotAllowlisted);
        _time.Advance(ProcessAdmission.BlockScreenDedupeWindow);
        admission.ShowBlockScreen(Stub, Game, 12, VerdictReason.NotAllowlisted);

        Assert.Equal(2, _launcher.Launches.Count);
        Assert.Equal((Stub, $"--blocked \"{Game}\" --reason NotAllowlisted"), _launcher.Launches[0]);
    }

    [Fact]
    public void Block_screen_without_an_image_is_deduplicated_per_process()
    {
        ProcessAdmission admission = Create();

        admission.ShowBlockScreen(Stub, "", 10, VerdictReason.BypassTool);
        admission.ShowBlockScreen(Stub, "", 11, VerdictReason.BypassTool);

        Assert.Equal(2, _launcher.Launches.Count);
    }

    [Fact]
    public void Forgotten_block_screens_are_shown_again()
    {
        ProcessAdmission admission = Create();
        admission.ShowBlockScreen(Stub, Game, 10, VerdictReason.NotAllowlisted);

        admission.ForgetBlockScreens();
        admission.ShowBlockScreen(Stub, Game, 10, VerdictReason.NotAllowlisted);

        Assert.Equal(2, _launcher.Launches.Count);
    }

    [Fact]
    public void Disabled_block_notice_shows_nothing()
    {
        _notice.Enabled = false;

        Create().ShowBlockScreen(Stub, Game, 10, VerdictReason.NotAllowlisted);

        Assert.Empty(_launcher.Launches);
    }

    [Fact]
    public void Failing_launcher_does_not_throw()
    {
        _launcher.Fault = new InvalidOperationException("no session");

        Create().ShowBlockScreen(Stub, Game, 10, VerdictReason.NotAllowlisted);
    }

    [Fact]
    public void Describe_names_the_process_after_its_image_and_start_time()
    {
        var started = new DateTimeOffset(2026, 2, 1, 8, 0, 0, TimeSpan.Zero);
        var process = new ProcessInfo(10, 4, 1, Game, started.UtcDateTime.ToFileTimeUtc());

        ProcessDescriptor descriptor = Create().Describe(process, "abc", "pkg");

        Assert.Equal(new ProcessDescriptor(10, 4, "game.exe", Game, "abc", "pkg", started), descriptor);
    }

    [Fact]
    public void Describe_uses_now_when_the_start_time_is_unknown()
    {
        ProcessDescriptor descriptor = Create().Describe(new ProcessInfo(10, 4, 1, Game, 0), null, null);

        Assert.Equal(_time.GetUtcNow(), descriptor.StartedAt);
    }

    [Fact]
    public void Image_and_package_lookups_come_from_the_controller()
    {
        _controller.Images[10] = Game;
        _controller.Packages[10] = "Contoso.Game_8wekyb3d8bbwe";
        ProcessAdmission admission = Create();

        Assert.Equal(Game, admission.TryResolveImage(new ProcessInfo(10, 4, 1, "", 0)));
        Assert.Null(admission.TryResolveImage(new ProcessInfo(11, 4, 1, "", 0)));
        Assert.Equal("Contoso.Game_8wekyb3d8bbwe", admission.TryGetPackage(10));
    }

    [Fact]
    public async Task Unbounded_hash_reads_the_whole_image()
    {
        _fs.AddFile(Game, new MockFileData("abc"));

        string? hash = await Create().HashAsync(Game, TestContext.Current.CancellationToken);

        Assert.Equal("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", hash);
    }

    [Fact]
    public async Task Bounded_hash_skips_the_trusted_system_directory()
    {
        string windows = MockUnixSupport.Path(@"C:\Windows");
        string notepad = MockUnixSupport.Path(@"C:\Windows\notepad.exe");
        _fs.AddFile(notepad, new MockFileData("abc"));
        var critical = new CriticalProcesses(windows, MockUnixSupport.Path(@"C:\Program Files\WindowsDetox"));

        string? hash = await Create().HashWithinLimitsAsync(notepad, critical, TestContext.Current.CancellationToken);

        Assert.Null(hash);
    }
}
