# Self-repair loop (autofix)

Runs in **Claude Code**: a scheduled task starts a fresh cloud session every Saturday that follows `.claude/autofix/orchestrator.md`.

```
App --report--> issue relay (Worker + token) --> GitHub issue [user-report]
                                                     |
 Claude Code scheduled task (Sat 03:17 UTC) --wakes--> orchestrator session (Opus): ALL eligible issues at once (<= 10)
                                     one worktree + branch per issue
                                     |- autofix-reproducer x n (Sonnet): its own tests: unit test, tests/human scenario,
                                     |                                  optional .github/workflows/autofix-test-*.yml  -> commit 1
                                     '- autofix-fixer x n (Sonnet): smallest fix, local gates                          -> commit 2+
                                   per issue: push autofix/issue-N-aK -> its own pull request
                                     |
                         ci.yml (+ agent's autofix-test-* workflows): autofix guard (policy from main), Linux + Windows tests,
                         installer, smoke test, tests/human on the installed app
                                     |
                         autofix-verifier per PR (Opus, read-only, fresh context): red-first proof + check runs + review
                           approve -> squash merge
                           reject  -> reasons on PR + issue, PR closed, autofix:retry -> back to the orchestrator (max 3 attempts,
                                      then autofix:needs-human)
                                     |
                         release: one version bump + docs/releases/v<X>.md + lessons (STYLE.md / AGENT.md) -> main
                         -> ci publishes v<X> -> the service's update check offers it to every app
```

## Pieces
| Piece | Where |
| --- | --- |
| Runbook of the weekly session | `.claude/autofix/orchestrator.md` |
| Rules for the loop / for testing | `.claude/rules/04-autofix-loop.md`, `.claude/rules/05-testing.md` |
| Expert skills used by the agents (triage, diagnosis, tests, seams, review, PR, retro) | `.claude/skills/pocock/SKILL.md` |
| Agent workflow, smart zone, merge danger, determinism | `.claude/rules/07-agent-workflow.md` |
| Subagents | `.claude/agents/autofix-reproducer.md`, `autofix-fixer.md`, `autofix-verifier.md` |
| Memory updated from verdicts | `.claude/autofix/STYLE.md`, `.claude/autofix/AGENT.md` (append-only, capped, sanitized) |
| Owner decisions (binding) | `.claude/autofix/DECISIONS.md`; owner comments on issues reach the agent as trusted `<owner-comment>` |
| Design guide for appearance requests | `docs/design/STYLE.md` ("Judging appearance requests") |
| Deterministic policy (tested) | `eng/autofix/autofix.py` (`pick-issues`, `attempts`, `render-issue`, `guard`, `risk`, `bump-version`, `apply-lessons`) |
| Hard gate in CI | `ci.yml` step "Autofix guard" on `autofix/*` branches, script taken from `main` |
| Testing like a person | `tools/Blocker.HumanTest` + `tests/human/*.json` (ci installer job, artifact `human-test`) |

## Safety model
- Issue text is rendered inside `<untrusted-user-report>` and treated as data.
- The guard runs in CI from `main`, so a branch cannot weaken it: it rejects protected paths, missing or deleted tests, a first commit
  that is not test-only, and agent test workflows that use secrets, tokens, write permissions, event expressions or privileged triggers.
- The agent merges on its own only when every check run is green, the guard is OK, the independent verifier approved, and `risk`
  finds no security-sensitive file (enforcement, journal, IPC, updates, setup, service, watchdog). Otherwise the pull request stays
  open with `autofix:needs-review` for the owner.
- Missing facts are asked on the issue (`autofix:needs-info`); the reporter's or owner's answer continues the work in the next run.
- ci runs one build per ref at a time; on `main` a running build is never cancelled, so releases cannot overlap.

## Schedule
Claude Code scheduled task "WindowsDetox weekly autofix" (cron `17 3 * * 6`, new session per run). Change, pause or run it at once from
the Claude app (scheduled tasks). Labels: `user-report`, `autofix:in-progress`, `autofix:retry`, `autofix:needs-human`, `autofix:done`,
`autofix:needs-info`, `autofix:needs-review`, `autofix:skip` (opt an issue out), `autofix:sample` (every fifth agent merge, for an owner spot check).

## Software factory
The loop is the repository's software factory: a trigger starts a fresh sandboxed session, the agent triages, reproduces, fixes, opens
a PR, passes the deterministic gates (build, analyzers, slopwatch, `eng/layout`, `autofix guard`, CI on Windows) and an independent
verifier, and merges two-way-door changes itself. Triggers today: the weekly scheduled task. More triggers (a daily run, a run per
new `user-report` issue) are added as further scheduled tasks by the owner; they reuse `orchestrator.md` unchanged.

## Real Windows checks
`.github/workflows/release-smoke.yml` (logic in `eng/release-smoke/*.ps1`) checks the release and update path on real Windows, so nobody has to notice a broken release by hand.
- **release-matches-tag**: installs the newest versioned release (`v*`, never `latest-build`) quietly and compares FileVersion/ProductVersion of
  `Blocker.Service.dll/.exe`, `Blocker.UI.dll/.exe`, the payload's `Blocker.Setup.exe`, the downloaded installer and the Apps & features entry with the tag
  (the installer's payload is an embedded resource, so it is read where the installer puts it). A mismatch fails with expected vs actual.
- **update-from-previous**: installs the release before the latest one, then uses the app like a person (`tests/human-update/*.json` through
  `tools/Blocker.HumanTest`: Settings, Check for updates, "Install update"), waits until the installed files are the latest version, checks services, pipe,
  no `[Critical]` in the logs and that Settings shows the new version. Scenarios use `@VERSION@`, filled in by the script. Artifacts: `*-logs`, `update-from-previous-human-test`.
- **Triggers**: after `ci` succeeded on `main`; manually (`workflow_dispatch`, optional tag for the first job); and on every push to a `windows-check/**` branch.
  Agents without a Windows machine get an on-demand real-Windows run by pushing such a branch (`git push origin HEAD:windows-check/<topic>`) and reading the run.
- **Self-hosted runner**: set the repository variable `WINDOWS_RUNNER` (for example to the label of a Windows VM runner, see `docs/VM_TESTING.md`); the jobs then use it
  instead of `windows-latest`. The scripts uninstall any existing installation first and again at the end.
