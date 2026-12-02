---
name: field-notes
description: >-
  Hard-won lessons from earlier WindowsDetox sessions (autofix loop, CI on real Windows, GitHub via REST,
  merges, verifier rejections, platform traps) plus the protocol every session follows to extend them.
  Read at the start of any non-trivial task, before an autofix run, and before ending a session to add
  what you learned.
user-invocable: true
---

# WindowsDetox field notes

A living memory that each session reads and improves. Rules, `CLAUDE.md` and
`.claude/autofix/DECISIONS.md` always win over a note here; if a note contradicts them, fix the note.

## How to use
1. **Start:** skim the sections that match your task (titles are enough to choose), then work.
2. **During:** when something costs you a retry, a rejection or a surprise, write it down at once in your scratchpad.
3. **End (mandatory before the final report):** run the protocol in "Extending these notes".

## Autofix loop and the verifier
- Commit 1 holds only `tests/` (and own `autofix-test-*.yml`). The red run must fail **for the reported reason**:
  a compile error, a missing type or a timeout of the harness is rejected (#27 attempt 1).
- Find the root cause before fixing. "It works after my change" without a cause gets rejected; a real-Windows
  probe that shows the symptom is the strongest evidence (#27: DI cycle found only via `AgentHostTests`).
- A bug-fix PR must not change SDK behaviour or add features. Features go to the owner branch, or need an
  owner decision in `DECISIONS.md` first (#30, #31 rejected for this).
- Split mixed work: the narrow fix in the autofix PR, the rest on the owner's PR (#31 -> #34 + #29).
- A correct Codex/bot finding after approval: add a "Reproduce" commit for that exact scenario, push it alone,
  wait for the red CI job, then push the fix, reply on the thread and resolve it, then re-run the verifier (#35).
- Changing a test workflow after the fix commit weakens the red proof; show it red on unfixed code too.
- Security-sensitive areas (enforcement, registry policies, setup, service, IPC) are merged only by the owner,
  even when every check is green.
- Save every verdict to `autofix-context/<N>/verdict-<K>.json`; the release step feeds them to `apply-lessons`.

## CI and real Windows
- GitHub runners kill every process a step leaves behind. Start a background process (agent, test app)
  **in the same step** as the probe that needs it (#27, `autofix-test-usage-counting.yml`).
- `tests/Blocker.UI.Tests` (net10.0-windows) builds on Linux but runs only in CI: read the windows job log
  (`gh api repos/<o>/<r>/actions/jobs/<id>/logs | grep -A2 "Strings differ"`) for red/green proof.
- Opening a PR starts a second set of check runs on the same sha; wait for all of them before merging.
- `PluginHostSupervisorTests` failed once and passed once on the same sha (twice seen); treat as known flaky,
  never edit it to get green, mention it in the report.

## Git, GitHub and the container
- Only `gh api` (REST) works. Merge: `gh api -X PUT repos/<o>/<r>/pulls/<n>/merge -f merge_method=merge -f sha=<head>`.
  Review threads: `pulls/<n>/ccr/review_threads`, reply `pulls/<n>/comments/<id>/replies`, resolve
  `pulls/<n>/ccr/comments/<id>/resolve`.
- CI pushes "Update UI screenshots from CI" to both `main` and branches, so `docs/screenshots/` conflicts after
  almost every merge. Resolve them by taking one side wholesale (CI regenerates them); never hand-merge PNGs.
  Always `git fetch origin <branch> && git merge --no-edit FETCH_HEAD` before pushing. Fetch one ref per merge
  (two refs in FETCH_HEAD start an octopus merge that fails).
- The proxy refuses branch deletion (HTTP 403): list leftover branches in the report for the owner.
- Edits to `DECISIONS.md` may be refused by the permission classifier: do not retry, give the owner the text.
- No `sleep` chains: wait with a background `until ...; do sleep 20; done` command or rely on PR events.
- Rendering needs `apt-get install -y wine64 xvfb` once per container.
- Disk is limited: remove merged worktrees under `.autofix-wt/` at the end.

## Product traps
- Bundled plugins upgrade only when `plugin.json` `version` rises; any change to a bundled plugin needs a bump,
  and `BundledPluginTests` pins exact versions (#26).
- When a stored data shape can grow beyond what older builds accept, raise its `CurrentVersion` so older
  builds open it read-only instead of truncating it (Forest field growth).
- Hosted services that are also injected into the connection they initialise create a DI cycle that hangs the
  host silently; resolve such dependencies lazily from `IServiceProvider` (#27).
- Session allowlists: big sites load from companion hosts (gstatic, googleapis, ytimg, ...); allowing only the
  main domain breaks them in odd ways (typing/sending fails). See `SiteCompanions`.
- Displayed limits come from the configured rule, not from runtime counters (used + remaining drifts when a
  session overrides the pool). Round "time left" up (#27).
- `RegistryBrowserBlocklist` writes numbered `URLBlocklist` values and can overwrite admin entries: known risk.

## Gates that bite
- slopwatch SW004: no `Task.Delay` in tests (use `WaitAsync(deadline)` on the real task); SW003: no empty `catch`.
- Never claim green without the output after the last edit: build, portable tests, slopwatch, guard, risk.

## Extending these notes (every session, before the final report)
1. List what surprised you, cost a retry, or caused a rejection or review finding this session.
2. For each item: if a note already covers it, sharpen that note (add the new evidence); otherwise add a new
   bullet in the matching section (create a section only when none fits).
3. Each bullet: the rule in one imperative sentence, the reason, and evidence (`#issue`/PR, file, job).
4. Delete or rewrite notes proven wrong or obsolete; merge duplicates. Keep the file under ~200 lines.
5. Never write secrets, tokens, personal data or user e-mails. English only.
6. Add one line to the changelog below. Commit the change with the session's other work
   (it is a `.claude/` file: never inside an `autofix/*` branch, which the guard rejects).

## Changelog
- 2026-12-02: created from the autofix run for #26, #27, #28 and the owner work in PR #29.
