# Autofix agent lessons

Process rules learned from verifier verdicts. Appended by `eng/autofix/autofix.py apply-lessons`; humans may edit or prune.

- Run the portable tests at the reproduce commit before writing the fix; a test that already passes reproduces nothing. (seed)
- For WindowsOnly WPF tests, load the app's merged resource dictionaries in the test Application before measuring layout, so the red run fails on the symptom and not on a missing resource. (#11)
- Before writing the reproduce test, confirm the code path it covers is the one that produces the reported symptom on the reported version; a test of code no caller reaches proves nothing about the report. (#26)
- When a fix replaces a mechanism, first add a test that runs the old mechanism and shows the reported failure; a compile-red test for a new API is no proof of the cause. (#27)
- Do not change a test workflow after the fix commit without also showing it red on the unfixed code. A red run on the old workflow shape can come from the runner, not the bug. (#27)
- When a Codex review finding is correct, add a reproduce commit for the exact scenario it describes before changing the fix. (#27)
- When a symptom from the report does not reproduce red at commit 1, do not change the related production code; ask the reporter for steps instead (autofix:needs-info). (#28)
- Split feature requests bundled into a bug report out of the fix PR; changing a pinned product limit needs an owner decision recorded in DECISIONS.md before the tests that pin it are rewritten. (#28)
- When a plugin's version is bumped for a fix, use the next patch number or explain in the commit message why one was skipped. (#28)
- Hand a branch to the verifier only after every check on the head commit has completed, and re-run any red job first. (#36)
- One FakeTimeProvider.Advance fires only the timers already due; a delay a continuation schedules starts from the advanced clock. Step through chained delays (1 s steps), or the reproduction passes on unfixed code. (#36)
- Seen flipping once on unchanged Core code (not fixed by weakening): PluginHostSupervisorTests.A_load_the_host_could_not_answer_is_retried_so_plugins_still_appear (30 s spin timeout, windows) and IpcServerClientTests.Run_reconnects_after_the_server_restarts (Expected 2, Actual 3, ubuntu). (#36)
- Before handing over a layout fix, cover the window's minimum width and the default width with assertions in the first reproduce commit, so a second reproduce-and-fix round is not needed. (#62)
- Headless Avalonia tests in Blocker.UI.Tests run on Linux too; run the reproduce test there at commit 1 and record the red output in the PR, because CI never runs the reproduce commit on its own. (#63)
- Seen flipping again on unchanged Core code: IpcServerClientTests.Run_reconnects_after_the_server_restarts (ubuntu, PR 74); one re-run passed. (#64)
- Compare the reported app version with the version on main before triage; a release built from an unmerged branch cannot be reproduced or fixed on main. (#62)
