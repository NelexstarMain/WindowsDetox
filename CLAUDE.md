# WindowsDetox — project instructions

Distraction blocker for Windows 10/11 (.NET 10, Avalonia UI, Windows service, plugin SDK). Architecture: `docs/ARCHITECTURE.md`.

## Language contract
- Reply to the user in **Polish**. Code, identifiers, comments, this file, `.claude/handoff.md` and commits in **English**.

## Rules and workflow (Claude Code Hygiene System, vendored from NelexstarMain/ClaudeCode)
- Follow every rule in `.claude/rules/` (discipline/YAGNI, pragmatic TDD, clean repo, autofix, testing, repo structure, agent workflow). How work flows (grill -> spec -> tickets -> implement -> review -> PR -> retro, smart zone, determinism): `.claude/rules/07-agent-workflow.md`. Where things live and how the repo may grow: `.claude/rules/06-repo-structure.md` (checked by `python3 -m unittest discover -s eng/layout -v`).
- Skills in `.claude/skills/`: `/workflow` (`kickoff`, `tdd-and-gates`, `memory-and-wrapup`), `/dotnet` (`csharp-clean-code`, `windows-security-and-interop`, `build-and-diagnostics`), `/windowsdetox-plugins` (`authoring`, `ui-and-widgets`, `icon`), `/ui-render`, `/csharp-ui-animations` (motion rules; timings from `Motion.cs`), `/pocock` (vendored Matt Pocock skills: `grilling`, `diagnosing-bugs`, `tdd`, `codebase-design`, `improve-codebase-architecture`, `triage`, `retro`; project rules win).
- Hooks in `.claude/settings.json`: Stop is a TDD gate — after editing production code, run a build or test before ending the turn.
- Domain language: `GLOSSARY.md`; hard-to-reverse decisions: `docs/adr/`; review standards: `docs/CODING_STANDARDS.md`.
- At ~150k tokens or >= 50% context (whichever first): finish the step, run `/workflow` (`memory-and-wrapup` -> `.claude/handoff.md`), then `/clear`.
- Hook self-tests: `python3 -m unittest discover -s .claude/tests -v`.

## Self-repair loop
- Weekly Claude Code scheduled task (Sat) runs `.claude/autofix/orchestrator.md`: whole user-report queue at once, worktree, subagents and PR
  per issue, `autofix-verifier` decides, approved fixes are merged and released. See `docs/AUTOFIX.md`.
- Rules: `.claude/rules/04-autofix-loop.md`, `05-testing.md`. Policy tests: `python3 -m unittest discover -s eng/autofix -v`.
- Owner decisions (binding, never undo): `.claude/autofix/DECISIONS.md`. Design guide incl. how to judge appearance requests: `docs/design/STYLE.md`.
- Human-style UI scenarios: `tests/human/*.json`, run by `tools/Blocker.HumanTest` in the CI installer job (artifact `human-test`).

## Subagent rules (project spec)
- Main thread (architecture, SDK contracts, Windows security decisions, integration, final audits): Opus.
- Subagents (isolated multi-file modules, tests, reading references, independent review): Sonnet (`model: sonnet`).
- Delegate only well-scoped multi-file or parallel work with exact paths, acceptance criteria and an output ceiling
  (<= 20 lines, `file:line` refs); no subagents for single-file fixes. Read-only unless an isolated write is assigned.
- Effort per task: medium by default (exploration, implementation, scaffolding); high/xhigh only for verifying the app works, debugging, performance, and ETW, WFP, DACL, Rollback Journal, Roslyn, security audits.
- End of each stage: verify with `dotnet slopwatch analyze -d . --fail-on warning`, `dotnet test` (`/workflow` `tdd-and-gates`), and `/dotnet` (`windows-security-and-interop`).

## Build and test
```bash
dotnet build WindowsDetox.slnx
dotnet test --solution WindowsDetox.slnx --filter-not-trait "Category=WindowsOnly"   # Linux container
dotnet slopwatch analyze -d . --fail-on warning
eng/build-installer.sh Release   # out/WindowsDetox-Setup.exe
```
- `eng/render.sh [--only a,b]` renders the real UI with fake data to `artifacts/renders/*.png` with Avalonia.Headless + Skia, natively on Linux (see `/ui-render`).
  Scenarios with `"animate": true` also write `anim/<name>-strip.png` (numbered filmstrip, review this) and `<name>.gif`.
  Review images downscaled (`convert x.png -resize 50% ...`) to save context.
- Shared views live in portable `src/Blocker.UI.Shell` (ADR 0007); `Blocker.UI` is the Windows head. Off-Windows heads
  (`src/Blocker.App.macOS` in the slnx; `Blocker.App.Android`, `Blocker.App.iOS` need workloads) are built by
  `.github/workflows/platforms.yml`, never released (ADR 0010). Enforcement off Windows: ADR 0008/0009.
- `tests/Blocker.UI.Tests` targets `net10.0-windows`: it builds here but runs only in CI, so it is not in the Linux test count.
- UI review loop: a critic agent renders and reviews (static + animated shots), a fixer agent in a worktree applies the
  findings; the main thread merges, verifies, renders and pushes. Remove merged, clean worktrees afterwards (disk is limited).

## Plugin UI contract
- Plugins draw declarative `UiNode` trees (`src/Blocker.UI.SDK`), validated by `UiTreeValidator` and drawn by
  `src/Blocker.UI.Controls/Rendering`. SDK API lives in `PublicAPI.Unshipped.txt`: additive changes only, then
  `eng/update-public-api.sh <proj>`. UiAction shapes are enforced in `src/Blocker.Core/PluginRuntime/UiContributionSupport.cs`.

## Release
- Bump `<Version>` in `src/Blocker.Setup/Blocker.Setup.csproj` and `src/Blocker.UI/Blocker.UI.csproj`, add
  `docs/releases/v<version>.md`, push: CI (windows-latest) builds and install-tests the installer, then creates release
  `v<version>` once. `latest-build` is refreshed on every push.
- `Blocker.Service` takes its version from `Blocker.Setup.csproj` (MSBuild property function): the update check compares it with the release tag, so never give it a version of its own.
- The remote branch gets "Update UI screenshots from CI" commits: `git fetch origin <branch> && git merge --no-edit FETCH_HEAD` before pushing.
- UI is Avalonia 12 (ADR 0006): `Blocker.UI.Controls` is portable `net10.0`, UI tests run headless on Linux (`HeadlessUnitTestSession`, not
  Avalonia.Headless.XUnit). Export `AVALONIA_TELEMETRY_OPTOUT=1` before building. Linux builds the `net10.0-windows` apps via `EnableWindowsTargeting`; Windows-only behavior (ETW/WFP/IFEO/DACL/UI) runs in CI `windows-latest` and in a VM (`docs/VM_TESTING.md`).

<!-- HYGIENE:AUTO -->
<!-- /HYGIENE:AUTO -->
