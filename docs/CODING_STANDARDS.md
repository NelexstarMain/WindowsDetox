# Coding standards

Read at review time (the `code-review` standards axis and `autofix-verifier`). Mechanical rules are enforced by tools, so a review
only flags what no tool can see.

## Enforced by tools (a red build is the review)
- Compiler and analyzers: warnings as errors, nullable, `AnalysisLevel=latest`, code style in build (`Directory.Build.props`, `.editorconfig`).
- Public API tracking: `PublicAPI.*.txt` (additive changes only, `eng/update-public-api.sh`).
- slopwatch (`.slopwatch/`): skipped/disabled tests, swallowed errors, suppressed warnings, placeholder code.
- Repository layout: `eng/layout` (`.claude/rules/06-repo-structure.md`). Autofix commit shape and protected paths: `eng/autofix guard`.

## Judgement calls (what the reviewer checks)
1. **Self-documenting code, no narrating comments** (`.claude/rules/01-discipline.md`, `/dotnet` `csharp-clean-code`).
2. **YAGNI:** no interface, factory or layer for a single implementation outside I/O, clock, OS or IPC boundaries.
3. **Deep modules, locality:** behavior sits behind a small interface; no copy of logic that already lives in a module
   (`/pocock` `codebase-design`). Two copies of one decision are a defect even when both are correct today.
4. **Tests through the interface:** tests assert what a caller observes, not private details; no test edited to fit an implementation
   (`.claude/rules/02-tdd.md`, `05-testing.md`).
5. **Names from `GLOSSARY.md`;** no term listed under `_Avoid_`. A new domain concept adds its glossary entry.
6. **Decisions:** the change does not contradict an ADR (`docs/adr/`) or an owner decision (`.claude/autofix/DECISIONS.md`); visible
   changes follow `docs/design/STYLE.md`.
7. **Scope:** exactly what the issue or spec asks; no drive-by refactors or renames.
8. **Security-sensitive code** (enforcement, journal, DACL/IFEO/WFP/ETW, IPC auth, updates, setup, service, watchdog): fails closed,
   guards every port call, and is reviewed with `/dotnet` `windows-security-and-interop`.

A judgement call that keeps recurring in reviews is turned into a tool check (`.claude/rules/07-agent-workflow.md` rule 9).
