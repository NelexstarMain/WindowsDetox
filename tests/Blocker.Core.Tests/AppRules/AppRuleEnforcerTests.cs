using System.IO.Abstractions.TestingHelpers;
using Blocker.Contracts;
using Blocker.Core.AppRules;
using Blocker.Core.Policy;
using Blocker.Core.Ports;
using Blocker.Sdk.Events;
using Microsoft.Extensions.Logging;
using static Blocker.Core.Tests.AppRules.AppRuleEnforcerHarness;
using static Blocker.Core.Tests.AppRules.AppRuleTestData;

namespace Blocker.Core.Tests.AppRules;

public sealed class AppRuleEnforcerTests
{
    private static readonly TimeSpan Second = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan ReconcileInterval = AppRuleEnforcer.ReconcileInterval;

    private static ProcessInfo P(int pid, string path, int session = 1) => Orchestration.OrchestrationHarness.P(pid, path, session: session);

    // ---- blocking a process that starts ----

    [Fact]
    public async Task A_process_that_starts_inside_a_scheduled_block_is_terminated_and_replaced_by_the_block_screen()
    {
        await using var h = new AppRuleEnforcerHarness();
        await h.SetRulesAsync(AllWeekBlock());
        await h.Enforcer.StartAsync(Ct);

        await h.SpawnAsync(P(20, GamePath));

        Assert.Equal([(20, 20_000L)], h.Controller.Terminated);
        (string path, string arguments) = Assert.Single(h.Launcher.Launches);
        Assert.Equal(Orchestration.OrchestrationHarness.StubPath, path);
        Assert.Equal($"--blocked \"{GamePath}\" --reason AppScheduledBlock", arguments);
        ProcessBlocked blocked = Assert.Single(h.BlockedEvents);
        Assert.Equal(GamePath, blocked.Process.ExecutablePath);
        Assert.Equal(20, blocked.Process.ProcessId);
    }

    [Fact]
    public async Task A_process_that_starts_with_an_exhausted_pool_is_blocked_for_that_reason()
    {
        await using var h = new AppRuleEnforcerHarness();
        await h.SetRulesAsync(Rule(Daily(0)));
        await h.Enforcer.StartAsync(Ct);

        await h.SpawnAsync(P(20, GamePath));

        Assert.Single(h.Controller.Terminated);
        Assert.EndsWith("--reason AppBudgetExhausted", Assert.Single(h.Launcher.Launches).Arguments, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Allowed_apps_and_apps_without_a_rule_are_left_alone()
    {
        await using var h = new AppRuleEnforcerHarness();
        await h.SetRulesAsync(Rule(Daily(60), Range(0, 11 * 60, 12 * 60)), RuleFor(new AllowlistEntryDto("Chat", ChatPath, null, null), Daily(0)));
        await h.Enforcer.StartAsync(Ct);

        await h.SpawnAsync(P(20, GamePath)); // 10:00: no block, pool unused
        await h.SpawnAsync(P(21, @"C:\Apps\unrelated.exe"));
        await h.TickAfterAsync(ReconcileInterval);
        Assert.Empty(h.Controller.Terminated);

        await h.SpawnAsync(P(22, ChatPath)); // the app with the empty pool is the only one that dies

        Assert.Equal([(22, 22_000L)], h.Controller.Terminated);
    }

    [Fact]
    public async Task A_rule_set_without_anything_that_can_block_never_starts_the_monitor()
    {
        await using var h = new AppRuleEnforcerHarness();
        await h.SetRulesAsync(Rule());
        await h.Enforcer.StartAsync(Ct);
        await h.TickAfterAsync(ReconcileInterval);

        Assert.Equal(0, h.Monitor.StartCalls);
        Assert.Equal(0, h.Monitor.Handlers);
    }

    [Fact]
    public async Task The_monitor_starts_lazily_when_the_first_rule_that_can_block_is_saved()
    {
        await using var h = new AppRuleEnforcerHarness();
        await h.Enforcer.StartAsync(Ct);
        Assert.Equal(0, h.Monitor.StartCalls);

        await h.SetRulesAsync(AllWeekBlock());
        await h.TickAfterAsync(Second);
        await h.SpawnAsync(P(20, GamePath));

        Assert.Equal(1, h.Monitor.StartCalls);
        Assert.Single(h.Controller.Terminated);
    }

    [Fact]
    public async Task A_hash_rule_catches_the_binary_wherever_it_lives_and_ignores_unreadable_or_different_files()
    {
        await using var h = new AppRuleEnforcerHarness();
        string hash = Orchestration.OrchestrationHarness.Sha(HashedBytes);
        h.Fs.AddFile(Hashed, new MockFileData(HashedBytes));
        h.Fs.AddFile(@"C:\Other\different.exe", new MockFileData("other"u8.ToArray()));
        await h.SetRulesAsync(RuleFor(new AllowlistEntryDto("Hashed", null, hash, null), Daily(0)));
        await h.Enforcer.StartAsync(Ct);

        await h.SpawnAsync(P(20, Hashed));
        await h.SpawnAsync(P(21, @"C:\Other\different.exe"));
        await h.SpawnAsync(P(22, @"C:\Other\missing.exe"));

        Assert.Equal([(20, 20_000L)], h.Controller.Terminated);
    }

    [Fact]
    public async Task A_process_that_the_path_already_matches_is_not_hashed_even_when_a_hash_rule_exists()
    {
        await using var h = new AppRuleEnforcerHarness();
        h.Fs.AddFile(Hashed, new MockFileData(HashedBytes));
        await h.SetRulesAsync(AllWeekBlock(), RuleFor(new AllowlistEntryDto("Hashed", null, Orchestration.OrchestrationHarness.Sha(HashedBytes), null), Daily(0)));
        await h.Enforcer.StartAsync(Ct);

        await h.SpawnAsync(P(20, GamePath));
        await h.SpawnAsync(P(21, Hashed)); // nothing matches this by path: the hash is what decides

        Assert.Equal([(20, 20_000L), (21, 21_000L)], h.Controller.Terminated);
        Assert.Equal([Hashed], h.Hasher.Calls.Select(static c => c.Path));
    }

    [Theory]
    [InlineData(@"\\evil-host\share\game.exe")]
    [InlineData(@"\\?\UNC\evil-host\share\game.exe")]
    [InlineData(@"\\.\pipe\game")]
    [InlineData(@"\\?\GLOBALROOT\Device\HarddiskVolume1\game.exe")]
    [InlineData("//evil-host/share/game.exe")]
    public async Task Images_on_a_share_or_a_device_path_are_never_opened_to_be_hashed(string image)
    {
        await using var h = new AppRuleEnforcerHarness();
        await h.SetRulesAsync(RuleFor(new AllowlistEntryDto("Hashed", null, Orchestration.OrchestrationHarness.Sha(HashedBytes), null), Daily(0), Range(0, 0, 1440)));
        await h.Enforcer.StartAsync(Ct);

        await h.SpawnAsync(P(20, image));
        h.Monitor.SpawnUnreported(P(21, image));
        await h.TickAfterAsync(ReconcileInterval);
        await h.Enforcer.OnForegroundAsync(image, null, Ct);

        Assert.Empty(h.Hasher.Calls);
        Assert.Empty(h.Controller.Terminated);
    }

    [Fact]
    public async Task A_hash_rule_hashes_a_local_image_with_the_size_cap()
    {
        await using var h = new AppRuleEnforcerHarness();
        h.Fs.AddFile(Hashed, new MockFileData(HashedBytes));
        await h.SetRulesAsync(RuleFor(new AllowlistEntryDto("Hashed", null, Orchestration.OrchestrationHarness.Sha(HashedBytes), null), Daily(0)));
        await h.Enforcer.StartAsync(Ct);

        await h.SpawnAsync(P(20, Hashed));

        Assert.Equal([(Hashed, AppRuleEnforcer.MaxHashBytes)], h.Hasher.Calls);
        Assert.Single(h.Controller.Terminated);
    }

    [Fact]
    public async Task Hashing_that_stalls_is_given_up_after_a_timeout_and_not_attempted_again_within_a_minute()
    {
        await using var h = new AppRuleEnforcerHarness();
        h.Fs.AddFile(Hashed, new MockFileData(HashedBytes));
        await h.SetRulesAsync(RuleFor(new AllowlistEntryDto("Hashed", null, Orchestration.OrchestrationHarness.Sha(HashedBytes), null), Daily(0)));
        await h.Enforcer.StartAsync(Ct);
        h.Hasher.Hang = true;

        Task spawn = h.SpawnAsync(P(20, Hashed));
        await h.Hasher.HangStarted.Task.WaitAsync(TimeSpan.FromSeconds(30), Ct);
        Assert.False(spawn.IsCompleted);
        h.Time.Advance(AppRuleEnforcer.HashTimeout + Second);
        await spawn.WaitAsync(TimeSpan.FromSeconds(30), Ct);

        Assert.Empty(h.Controller.Terminated); // fails open: an image that cannot be hashed in time is not recognized
        h.Hasher.Hang = false;
        await h.TickAfterAsync(ReconcileInterval);
        Assert.Single(h.Hasher.Calls); // not asked again yet
        Assert.Empty(h.Controller.Terminated);

        await h.TickAfterAsync(TimeSpan.FromMinutes(1));

        Assert.Equal(2, h.Hasher.Calls.Count);
        Assert.Equal([(20, 20_000L)], h.Controller.Terminated);
    }

    [Fact]
    public async Task A_package_rule_catches_every_process_of_the_package()
    {
        await using var h = new AppRuleEnforcerHarness();
        await h.SetRulesAsync(RuleFor(new AllowlistEntryDto("Store app", null, null, "Pkg.Family_abc"), Daily(0)));
        h.Controller.Packages[20] = "pkg.family_ABC";
        await h.Enforcer.StartAsync(Ct);

        await h.SpawnAsync(P(20, @"C:\Program Files\WindowsApps\Pkg\app.exe"));
        await h.SpawnAsync(P(21, @"C:\Program Files\WindowsApps\Other\app.exe"));

        Assert.Equal([(20, 20_000L)], h.Controller.Terminated);
    }

    [Fact]
    public async Task A_process_the_monitor_could_not_name_is_resolved_by_pid_and_skipped_when_it_stays_unnamed()
    {
        await using var h = new AppRuleEnforcerHarness();
        await h.SetRulesAsync(AllWeekBlock());
        h.Controller.Images[20] = GamePath;
        await h.Enforcer.StartAsync(Ct);

        await h.SpawnAsync(P(20, string.Empty));
        await h.SpawnAsync(P(21, string.Empty));

        Assert.Equal([(20, 20_000L)], h.Controller.Terminated);
    }

    [Fact]
    public async Task One_process_is_terminated_once_even_while_it_lingers_in_the_snapshot_and_the_block_screen_is_not_repeated_within_its_window()
    {
        await using var h = new AppRuleEnforcerHarness();
        await h.SetRulesAsync(AllWeekBlock());
        await h.Enforcer.StartAsync(Ct);

        await h.SpawnAsync(P(20, GamePath)); // stays in the fake's snapshot after the kill
        await h.TickAfterAsync(ReconcileInterval);
        await h.TickAfterAsync(ReconcileInterval);
        await h.SpawnAsync(P(21, GamePath)); // still within the 2-minute dedupe window
        h.Time.Advance(TimeSpan.FromMinutes(2));
        await h.SpawnAsync(P(22, GamePath)); // outside the 2-minute dedupe window: its screen is due again
        await h.SpawnAsync(P(23, GamePath));

        Assert.Equal([(20, 20_000L), (21, 21_000L), (22, 22_000L), (23, 23_000L)], h.Controller.Terminated);
        Assert.Equal(2, h.Launcher.Launches.Count);
    }

    [Fact]
    public async Task With_the_block_notice_turned_off_a_blocked_app_is_terminated_without_a_block_screen()
    {
        await using var h = new AppRuleEnforcerHarness();
        h.BlockNotice.Enabled = false;
        await h.SetRulesAsync(AllWeekBlock());
        await h.Enforcer.StartAsync(Ct);

        await h.SpawnAsync(P(20, GamePath));

        Assert.Equal([(20, 20_000L)], h.Controller.Terminated);
        Assert.Empty(h.Launcher.Launches);
    }

    // ---- reconcile ----

    [Fact]
    public async Task A_running_instance_is_terminated_within_one_interval_when_its_scheduled_block_begins()
    {
        await using var h = new AppRuleEnforcerHarness();
        await h.SetRulesAsync(Rule(null, Range(0, 11 * 60, 12 * 60)));
        h.Monitor.Running.Add(P(20, GamePath));
        await h.Enforcer.StartAsync(Ct);

        await h.TickAfterAsync(TimeSpan.FromMinutes(59) + TimeSpan.FromSeconds(57));
        Assert.Empty(h.Controller.Terminated); // 10:59:57

        await h.TickAfterAsync(ReconcileInterval); // 11:00:02

        Assert.Equal([(20, 20_000L)], h.Controller.Terminated);
        Assert.EndsWith("AppScheduledBlock", Assert.Single(h.Launcher.Launches).Arguments, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_running_instance_is_terminated_the_moment_the_foreground_time_uses_up_the_pool()
    {
        await using var h = new AppRuleEnforcerHarness();
        await h.SetRulesAsync(Rule(Daily(1)));
        h.Monitor.Running.Add(P(20, GamePath));
        await h.Enforcer.StartAsync(Ct);
        await h.Enforcer.OnForegroundAsync(GamePath, null, Ct);

        for (int i = 0; i < 59; i++)
        {
            await h.TickAfterAsync(Second);
        }

        Assert.Empty(h.Controller.Terminated);
        Assert.Equal(59, h.UsedSeconds());

        await h.TickAfterAsync(Second);

        Assert.Equal(60, h.UsedSeconds());
        Assert.Equal([(20, 20_000L)], h.Controller.Terminated); // no waiting for the next reconcile
        Assert.EndsWith("AppBudgetExhausted", Assert.Single(h.Launcher.Launches).Arguments, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_process_the_monitor_never_reported_is_found_by_the_reconcile_pass()
    {
        await using var h = new AppRuleEnforcerHarness();
        await h.SetRulesAsync(AllWeekBlock());
        await h.Enforcer.StartAsync(Ct);

        h.Monitor.SpawnUnreported(P(20, GamePath));
        await h.TickAfterAsync(Second);
        Assert.Empty(h.Controller.Terminated); // the interval has not elapsed

        await h.TickAfterAsync(ReconcileInterval);

        Assert.Equal([(20, 20_000L)], h.Controller.Terminated);
    }

    [Fact]
    public async Task A_monitor_that_stopped_is_restarted_and_what_it_missed_is_enforced()
    {
        await using var h = new AppRuleEnforcerHarness();
        await h.SetRulesAsync(AllWeekBlock());
        await h.Enforcer.StartAsync(Ct);
        Assert.Equal(1, h.Monitor.StartCalls);

        h.Monitor.Stop(new InvalidOperationException("session lost"));
        h.Monitor.SpawnUnreported(P(20, GamePath));
        await h.TickAfterAsync(ReconcileInterval);

        Assert.Equal(2, h.Monitor.StartCalls);
        Assert.Single(h.Controller.Terminated);
    }

    [Fact]
    public async Task A_monitor_that_cannot_start_does_not_stop_the_polling()
    {
        await using var h = new AppRuleEnforcerHarness();
        await h.SetRulesAsync(AllWeekBlock());
        h.Monitor.StartFault = new InvalidOperationException("no ETW");
        await h.Enforcer.StartAsync(Ct);

        h.Monitor.SpawnUnreported(P(20, GamePath));
        await h.TickAfterAsync(ReconcileInterval);

        Assert.Single(h.Controller.Terminated);
    }

    [Fact]
    public async Task A_failing_snapshot_is_survived()
    {
        await using var h = new AppRuleEnforcerHarness();
        await h.SetRulesAsync(AllWeekBlock());
        await h.Enforcer.StartAsync(Ct);
        h.Monitor.EnumerateFault = new InvalidOperationException("snapshot failed");

        await h.TickAfterAsync(ReconcileInterval);
        h.Monitor.EnumerateFault = null;
        h.Monitor.SpawnUnreported(P(20, GamePath));
        await h.TickAfterAsync(ReconcileInterval);

        Assert.Single(h.Controller.Terminated);
    }

    // ---- sessions ----

    [Fact]
    public async Task Nothing_is_enforced_while_a_session_runs_and_enforcement_resumes_when_it_ends()
    {
        await using var h = new AppRuleEnforcerHarness();
        await h.SetRulesAsync(AllWeekBlock());
        await h.Enforcer.StartAsync(Ct);
        h.SessionRunning = true;

        await h.SpawnAsync(P(20, GamePath));
        h.Monitor.SpawnUnreported(P(21, GamePath));
        await h.TickAfterAsync(ReconcileInterval);
        Assert.Empty(h.Controller.Terminated);
        Assert.Empty(h.Launcher.Launches);

        h.SessionRunning = false;
        await h.TickAfterAsync(ReconcileInterval);

        Assert.Equal([(20, 20_000L), (21, 21_000L)], h.Controller.Terminated.Order());
    }

    [Fact]
    public async Task Usage_counts_during_a_session_but_never_blocks_during_it()
    {
        await using var h = new AppRuleEnforcerHarness();
        await h.SetRulesAsync(Rule(Daily(1)));
        h.Monitor.Running.Add(P(20, GamePath));
        await h.Enforcer.StartAsync(Ct);
        await h.Enforcer.OnForegroundAsync(GamePath, null, Ct);
        h.SessionRunning = true;

        for (int i = 0; i < 70; i++)
        {
            await h.TickAfterAsync(Second);
        }

        Assert.Equal(70, h.UsedSeconds());
        Assert.Empty(h.Controller.Terminated);
        h.SessionRunning = false;
        await h.TickAfterAsync(ReconcileInterval);
        Assert.Single(h.Controller.Terminated); // the pool ran out meanwhile
    }

    // ---- guards ----

    [Fact]
    public async Task Critical_blocker_and_session_0_processes_are_never_terminated_even_with_a_rule()
    {
        await using var h = new AppRuleEnforcerHarness();
        h.Fs.AddFile(Orchestration.OrchestrationHarness.Explorer, new MockFileData(HashedBytes));
        var explorer = new AllowlistEntryDto("Explorer", null, Orchestration.OrchestrationHarness.Sha(HashedBytes), null); // a path rule for it is refused: it runs from the Windows directory
        var ownUi = new AllowlistEntryDto("Blocker UI", @"C:\Program Files\Blocker\Blocker.UI.exe", null, null);
        await h.SetRulesAsync(AllWeekBlock(explorer), AllWeekBlock(ownUi), AllWeekBlock());
        await h.Enforcer.StartAsync(Ct);

        await h.SpawnAsync(P(10, Orchestration.OrchestrationHarness.Explorer));
        await h.SpawnAsync(P(11, @"C:\Program Files\Blocker\Blocker.UI.exe"));
        await h.SpawnAsync(P(12, GamePath, session: 0));
        h.Monitor.SpawnUnreported(P(13, Orchestration.OrchestrationHarness.Explorer));
        h.Monitor.SpawnUnreported(P(14, @"C:\Program Files\Blocker\Blocker.Service.exe"));
        await h.TickAfterAsync(ReconcileInterval);

        Assert.Empty(h.Controller.Terminated);
        Assert.Empty(h.Launcher.Launches);
    }

    [Fact]
    public async Task A_copy_of_a_critical_name_outside_the_system_directory_is_not_protected_by_its_name()
    {
        await using var h = new AppRuleEnforcerHarness();
        var copy = new AllowlistEntryDto("Fake explorer", @"C:\Users\me\Downloads\explorer.exe", null, null);
        await h.SetRulesAsync(AllWeekBlock(copy));
        await h.Enforcer.StartAsync(Ct);

        await h.SpawnAsync(P(10, @"C:\Users\me\Downloads\explorer.exe"));

        Assert.Single(h.Controller.Terminated);
    }

    [Fact]
    public async Task Programs_in_the_windows_directory_are_never_terminated_or_hashed_even_when_a_hash_rule_matches()
    {
        await using var h = new AppRuleEnforcerHarness();
        const string notepad = @"C:\Windows\System32\notepad.exe";
        h.Fs.AddFile(notepad, new MockFileData(HashedBytes));
        await h.SetRulesAsync(RuleFor(new AllowlistEntryDto("Hashed", null, Orchestration.OrchestrationHarness.Sha(HashedBytes), null), Daily(0)));
        await h.Enforcer.StartAsync(Ct);

        await h.SpawnAsync(P(20, notepad));
        h.Monitor.SpawnUnreported(P(21, notepad));
        await h.TickAfterAsync(ReconcileInterval);

        Assert.Empty(h.Controller.Terminated);
        Assert.Empty(h.Hasher.Calls);
    }

    [Fact]
    public async Task A_copy_in_a_subtree_of_the_windows_directory_that_users_can_write_to_is_still_enforced()
    {
        await using var h = new AppRuleEnforcerHarness();
        const string copy = @"C:\Windows\Tasks\renamed.exe";
        h.Fs.AddFile(copy, new MockFileData(HashedBytes));
        await h.SetRulesAsync(RuleFor(new AllowlistEntryDto("Hashed", null, Orchestration.OrchestrationHarness.Sha(HashedBytes), null), Daily(0)));
        await h.Enforcer.StartAsync(Ct);

        await h.SpawnAsync(P(20, copy));

        Assert.Equal([(20, 20_000L)], h.Controller.Terminated);
    }

    [Fact]
    public async Task A_failing_terminate_does_not_stop_the_pipeline()
    {
        await using var h = new AppRuleEnforcerHarness();
        await h.SetRulesAsync(AllWeekBlock());
        await h.Enforcer.StartAsync(Ct);
        h.Controller.TerminateFault = new InvalidOperationException("denied");

        await h.SpawnAsync(P(20, GamePath));
        h.Controller.TerminateFault = null;
        await h.SpawnAsync(P(21, GamePath));

        Assert.Equal([(21, 21_000L)], h.Controller.Terminated);
    }

    [Fact]
    public async Task A_terminate_that_fails_is_retried_by_the_next_pass_and_only_then_replaced_by_the_block_screen()
    {
        await using var h = new AppRuleEnforcerHarness();
        await h.SetRulesAsync(AllWeekBlock());
        await h.Enforcer.StartAsync(Ct);
        h.Controller.TerminateFault = new InvalidOperationException("sharing violation");

        await h.SpawnAsync(P(20, GamePath));

        Assert.Equal(1, h.Controller.TerminateAttempts);
        Assert.Empty(h.Launcher.Launches); // the process is still there: no block screen over a running app
        Assert.Empty(h.BlockedEvents);

        h.Controller.TerminateFault = null;
        await h.TickAfterAsync(ReconcileInterval);

        Assert.Equal([(20, 20_000L)], h.Controller.Terminated);
        Assert.Single(h.Launcher.Launches);
        Assert.Single(h.BlockedEvents);

        await h.TickAfterAsync(ReconcileInterval);
        Assert.Equal(2, h.Controller.TerminateAttempts); // a terminated process is not attacked again
    }

    [Fact]
    public async Task A_process_that_cannot_be_terminated_is_given_up_after_three_attempts()
    {
        await using var h = new AppRuleEnforcerHarness();
        await h.SetRulesAsync(AllWeekBlock());
        await h.Enforcer.StartAsync(Ct);
        h.Controller.TerminateFault = new InvalidOperationException("access denied");

        await h.SpawnAsync(P(20, GamePath)); // attempt 1
        await h.TickAfterAsync(ReconcileInterval); // attempt 2
        Assert.Empty(h.Launcher.Launches);
        await h.TickAfterAsync(ReconcileInterval); // attempt 3: out of attempts, so the block screen is shown after all
        Assert.Single(h.Launcher.Launches);
        await h.TickAfterAsync(ReconcileInterval);
        await h.TickAfterAsync(ReconcileInterval);

        Assert.Equal(3, h.Controller.TerminateAttempts);
        Assert.Single(h.BlockedEvents);
    }

    [Fact]
    public async Task The_warning_about_a_full_queue_is_logged_at_most_once_a_minute()
    {
        await using var h = new AppRuleEnforcerHarness();
        await h.SetRulesAsync(AllWeekBlock());
        await h.Enforcer.StartAsync(Ct);
        using var gate = new ManualResetEventSlim(false);
        h.Controller.TerminateGate = gate;
        try
        {
            h.Monitor.Spawn(P(1, GamePath)); // the consumer takes it and stays inside TryTerminate while the queue is filled
            Assert.True(h.Controller.TerminateEntered.Wait(TimeSpan.FromSeconds(30), Ct));
            for (int i = 0; i < 4096; i++)
            {
                h.Monitor.Spawn(P(1000 + i, @"C:\Apps\unrelated.exe"));
            }

            Assert.Empty(QueueFullWarnings(h));
            for (int i = 0; i < 10; i++)
            {
                h.Monitor.Spawn(P(9000 + i, @"C:\Apps\unrelated.exe")); // none of these fits
            }

            Assert.Single(QueueFullWarnings(h));
            h.Time.Advance(TimeSpan.FromSeconds(61));
            h.Monitor.Spawn(P(9100, @"C:\Apps\unrelated.exe"));
            h.Monitor.Spawn(P(9101, @"C:\Apps\unrelated.exe"));

            Assert.Equal(2, QueueFullWarnings(h).Count);
        }
        finally
        {
            gate.Set(); // the consumer must be free again, or disposing the enforcer would wait for it forever
        }

        await h.Enforcer.DrainAsync().WaitAsync(TimeSpan.FromSeconds(60), Ct);
    }

    private static List<(LogLevel Level, string Message, Exception? Exception)> QueueFullWarnings(AppRuleEnforcerHarness h) =>
        [.. h.Log.Entries.Where(static e => e.Level == LogLevel.Warning && e.Message.Contains("queue is full", StringComparison.Ordinal))];

    // ---- metering ----

    [Fact]
    public async Task Foreground_time_is_counted_per_second_for_the_app_in_front()
    {
        await using var h = new AppRuleEnforcerHarness();
        await h.SetRulesAsync(Rule(Daily(60)), RuleFor(new AllowlistEntryDto("Chat", ChatPath, null, null), Daily(60)));
        await h.Enforcer.StartAsync(Ct);
        await h.Enforcer.OnForegroundAsync(GamePath, null, Ct);

        for (int i = 0; i < 10; i++)
        {
            await h.TickAfterAsync(Second);
        }

        await h.Enforcer.OnForegroundAsync(ChatPath, null, Ct);
        for (int i = 0; i < 4; i++)
        {
            await h.TickAfterAsync(Second);
        }

        await h.Enforcer.OnForegroundAsync(@"C:\Apps\unrelated.exe", null, Ct);
        await h.TickAfterAsync(Second);

        Assert.Equal((10L, 4L), (h.UsedSeconds(0), h.UsedSeconds(1)));
    }

    [Fact]
    public async Task Foreground_time_of_an_updated_app_still_counts_for_the_rule_picked_before_the_update()
    {
        await using var h = new AppRuleEnforcerHarness();
        h.Fs.AddFile(Hashed, new MockFileData("the-app-after-its-update"u8.ToArray()));
        var picked = new AllowlistEntryDto("Hashed", Hashed, Orchestration.OrchestrationHarness.Sha(HashedBytes), null);
        await h.SetRulesAsync(RuleFor(picked, Daily(60)));
        await h.Enforcer.StartAsync(Ct);
        await h.Enforcer.OnForegroundAsync(Hashed, null, Ct);

        for (int i = 0; i < 10; i++)
        {
            await h.TickAfterAsync(Second);
        }

        Assert.Equal(10, h.UsedSeconds());
    }

    [Fact]
    public async Task Metering_pauses_while_the_user_is_idle_and_resumes_afterwards()
    {
        await using var h = new AppRuleEnforcerHarness();
        await h.SetRulesAsync(Rule(Daily(60)));
        await h.Enforcer.StartAsync(Ct);
        await h.Enforcer.OnForegroundAsync(GamePath, null, Ct);
        await h.TickAfterAsync(Second);
        await h.TickAfterAsync(Second);

        h.Enforcer.SetIdle(true);
        await h.TickAfterAsync(Second);
        await h.TickAfterAsync(Second);
        await h.TickAfterAsync(Second);
        Assert.Equal(2, h.UsedSeconds());

        h.Enforcer.SetIdle(false);
        await h.TickAfterAsync(Second);

        Assert.Equal(3, h.UsedSeconds());
    }

    [Fact]
    public async Task A_foreground_change_ends_an_idle_state_nobody_confirmed_again()
    {
        await using var h = new AppRuleEnforcerHarness();
        await h.SetRulesAsync(Rule(Daily(60)));
        await h.Enforcer.StartAsync(Ct);
        h.Enforcer.SetIdle(true); // a stale or forged report: the agent sends no heartbeat that would ever end it
        await h.Enforcer.OnForegroundAsync(GamePath, null, Ct);

        await h.TickAfterAsync(Second);
        await h.TickAfterAsync(Second);

        Assert.Equal(2, h.UsedSeconds());
    }

    [Fact]
    public async Task Metering_pauses_without_an_agent_and_needs_a_fresh_foreground_report_after_it_returns()
    {
        await using var h = new AppRuleEnforcerHarness();
        await h.SetRulesAsync(Rule(Daily(60)));
        await h.Enforcer.StartAsync(Ct);
        await h.Enforcer.OnForegroundAsync(GamePath, null, Ct);
        await h.TickAfterAsync(Second);

        h.AgentConnected = false;
        await h.TickAfterAsync(Second);
        await h.TickAfterAsync(Second);
        h.AgentConnected = true;
        await h.TickAfterAsync(Second);
        await h.TickAfterAsync(Second);
        Assert.Equal(1, h.UsedSeconds()); // nobody said what is in front after the agent came back

        await h.Enforcer.OnForegroundAsync(GamePath, null, Ct);
        await h.TickAfterAsync(Second);

        Assert.Equal(2, h.UsedSeconds());
    }

    [Fact]
    public async Task One_stretch_of_metering_never_counts_more_than_five_seconds()
    {
        await using var h = new AppRuleEnforcerHarness();
        await h.SetRulesAsync(Rule(Daily(600)));
        await h.Enforcer.StartAsync(Ct);
        await h.Enforcer.OnForegroundAsync(GamePath, null, Ct);

        await h.TickAfterAsync(TimeSpan.FromMinutes(30)); // the process was suspended, the clock jumped

        Assert.Equal(5, h.UsedSeconds());
    }

    [Fact]
    public async Task A_foreground_report_is_matched_by_hash_and_package_like_a_process_is()
    {
        await using var h = new AppRuleEnforcerHarness();
        string hash = Orchestration.OrchestrationHarness.Sha(HashedBytes);
        h.Fs.AddFile(Hashed, new MockFileData(HashedBytes));
        await h.SetRulesAsync(
            RuleFor(new AllowlistEntryDto("Hashed", null, hash, null), Daily(60)),
            RuleFor(new AllowlistEntryDto("Store app", null, null, "Pkg.Family_abc"), Daily(60)));
        await h.Enforcer.StartAsync(Ct);

        await h.Enforcer.OnForegroundAsync(Hashed, null, Ct);
        await h.TickAfterAsync(Second);
        await h.Enforcer.OnForegroundAsync(@"C:\Program Files\WindowsApps\Pkg\app.exe", "PKG.family_abc", Ct);
        await h.TickAfterAsync(Second);
        await h.TickAfterAsync(Second);

        Assert.Equal((1L, 2L), (h.UsedSeconds(0), h.UsedSeconds(1)));
    }

    [Fact]
    public async Task Rules_saved_while_an_app_is_in_front_apply_to_it_without_a_new_foreground_report()
    {
        await using var h = new AppRuleEnforcerHarness();
        await h.Enforcer.StartAsync(Ct);
        await h.Enforcer.OnForegroundAsync(GamePath, null, Ct);
        await h.TickAfterAsync(Second);

        await h.SetRulesAsync(Rule(Daily(60)));
        await h.TickAfterAsync(Second);
        await h.TickAfterAsync(Second);

        Assert.Equal(2, h.UsedSeconds());
    }

    [Fact]
    public async Task Usage_is_written_every_thirty_seconds_and_when_the_enforcer_is_disposed()
    {
        var h = new AppRuleEnforcerHarness();
        await h.SetRulesAsync(Rule(Daily(60)));
        await h.Enforcer.StartAsync(Ct);
        await h.Enforcer.OnForegroundAsync(GamePath, null, Ct);
        for (int i = 0; i < 29; i++)
        {
            await h.TickAfterAsync(Second);
        }

        Assert.False(h.Fs.File.Exists(h.UsagePath));

        await h.TickAfterAsync(Second);
        Assert.True(h.Fs.File.Exists(h.UsagePath));

        await h.TickAfterAsync(Second);
        await h.TickAfterAsync(Second);
        await h.Enforcer.DisposeAsync();

        AppUsageState saved = await h.LoadUsageAsync();
        Assert.Equal(32, new AppUsageLedger(saved).DaySeconds(AppRuleIdentity.LedgerKey(Game), h.Time.GetUtcNow().UtcDateTime));
    }

    [Fact]
    public async Task A_block_that_outranks_the_session_is_enforced_while_a_session_runs()
    {
        await using var h = new AppRuleEnforcerHarness();
        await h.SetRulesAsync(AllWeekBlock() with { Precedence = [AppRuleKind.ScheduledBlock, AppRuleKind.Session, AppRuleKind.TimePool] });
        await h.Enforcer.StartAsync(Ct);
        h.SessionRunning = true;

        await h.SpawnAsync(P(20, GamePath));
        h.Monitor.SpawnUnreported(P(21, GamePath));
        await h.TickAfterAsync(ReconcileInterval);

        Assert.Equal([(20, 20_000L), (21, 21_000L)], h.Controller.Terminated.Order());
        Assert.NotEmpty(h.Launcher.Launches);
    }

    [Fact]
    public async Task An_empty_pool_that_outranks_the_session_is_enforced_while_a_session_runs()
    {
        await using var h = new AppRuleEnforcerHarness();
        await h.SetRulesAsync(Rule(Daily(1)) with { Precedence = [AppRuleKind.TimePool, AppRuleKind.Session, AppRuleKind.ScheduledBlock] });
        h.Monitor.Running.Add(P(20, GamePath));
        await h.Enforcer.StartAsync(Ct);
        await h.Enforcer.OnForegroundAsync(GamePath, null, Ct);
        h.SessionRunning = true;

        for (int i = 0; i < 70; i++)
        {
            await h.TickAfterAsync(Second);
        }

        await h.TickAfterAsync(ReconcileInterval);
        Assert.Single(h.Controller.Terminated);
    }

    [Fact]
    public async Task A_block_that_ranks_below_the_session_is_not_enforced_while_a_session_runs()
    {
        await using var h = new AppRuleEnforcerHarness();
        await h.SetRulesAsync(AllWeekBlock() with { Precedence = [AppRuleKind.Session, AppRuleKind.TimePool, AppRuleKind.ScheduledBlock] });
        await h.Enforcer.StartAsync(Ct);
        h.SessionRunning = true;

        await h.SpawnAsync(P(20, GamePath));
        await h.TickAfterAsync(ReconcileInterval);

        Assert.Empty(h.Controller.Terminated);
    }
}
