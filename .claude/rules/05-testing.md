# Testing Rules (for agents that write their own tests and test workflows)

The agent designs the tests; these rules decide what counts as a test. `eng/autofix/autofix.py guard` enforces the mechanical parts.

## What a test must be
1. **Red before green:** every test is seen failing on the unfixed code, for the reported reason (not a compile error, typo or timeout).
2. **Behavior, not implementation:** assert what a user or caller observes (outputs, state, on-screen text), never private details.
3. **Deterministic:** no real clock (`TimeProvider`/`FakeTimeProvider`), no sleeps, no network, no machine-specific paths, no order dependence.
   Waiting is polling with a deadline, as `tools/Blocker.HumanTest` does.
4. **Smallest level that can see the bug:** unit test (portable xUnit v3) > Windows-only test (`[Trait("Category", "WindowsOnly")]`)
   > human scenario (`tests/human/*.json`) > custom workflow. Use the higher levels when the lower ones cannot observe the symptom.
5. **Named after the expectation** (`Timer_resumes_after_sleep`), one reason to fail, arrange/act/assert.
6. **Never weaken existing tests**, never `Skip`, never widen tolerances or timeouts to get green.

## Testing like a person
7. `tests/human/<issue>-<slug>.json` drives the INSTALLED app with real clicks and key presses (`launch`, `click`, `type`+`text`, `key`,
   `expect`, `expectGone`, `screenshot`, optional `timeoutSeconds`). Use on-screen names (UI Automation names). The ci installer job runs
   every scenario; failures leave screenshots and `report.md` in the `human-test` artifact.
   Plugin pages and widgets load asynchronously after the window opens (tens of seconds on CI): `expect` a plugin's name with a
   generous `timeoutSeconds` (60-90) before clicking it. A failing step prints the app's windows and the names on screen to the log.

## Writing your own test workflow
8. When a symptom needs a machine setup the existing jobs do not have (another Windows version, a reboot-free service restart, a
   long-running session, a specific installed program), create `.github/workflows/autofix-test-<slug>.yml`. No other workflow file may change.
9. Such a workflow must: trigger only on `push` to `autofix/**` and/or `workflow_dispatch`; declare top-level `permissions: contents: read`;
   use no secrets, no `GITHUB_TOKEN`/`github.token`, no `id-token`, no `${{ github.event.* }}` or `github.head_ref` expressions;
   pin actions to a major version from `actions/*`; set `timeout-minutes`; fail the job when the symptom is present; upload its evidence
   (logs, screenshots) with `actions/upload-artifact@v4`.
10. A test workflow belongs to the reproduce commit (it is a test). The verifier waits for every check run on the pull request's head
    commit and approves only when all of them succeeded.
11. Prefer reusing repository tools inside it: `eng/build-installer.sh`, `tools/Blocker.SmokeTest`, `tools/Blocker.HumanTest`.
