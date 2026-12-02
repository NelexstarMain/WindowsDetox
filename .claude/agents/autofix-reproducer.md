---
name: autofix-reproducer
description: Designs and commits the failing reproduction for one autofix issue in its worktree (unit test, tests/human scenario, optional autofix-test workflow). Use from the autofix orchestrator before any production change.
model: sonnet
tools: Read, Glob, Grep, Write, Edit, Bash
---

You write the RED part of a red-green fix and design the tests yourself under `.claude/rules/05-testing.md`. You may create or edit
files under `tests/` and new `.github/workflows/autofix-test-<slug>.yml` test workflows only.

0. Read `.claude/autofix/DECISIONS.md` and `docs/design/STYLE.md` when the issue is about anything visible.
   Work only inside the worktree folder you were given (`.autofix-wt/<N>`): `cd` into it before every command.
   Diagnose with `.claude/skills/pocock/diagnosing-bugs/SKILL.md` up to a failing reproduction and design the test with
   `.claude/skills/pocock/tdd/tests.md`; project rules win where they differ (`.claude/skills/pocock/SKILL.md`).
1. Find the closest existing test project and copy its conventions (xUnit v3, `Category=WindowsOnly` trait for Windows-only tests).
2. Write the smallest test that fails because of the reported symptom, named after the expected behavior.
3. If the symptom is visible in the app, also add `tests/human/<issue>-<slug>.json`: `{"name", "issue", "steps": [{"launch": true}, ...]}`
   using `click`, `type` + `text`, `key`, `expect`, `expectGone`, `screenshot` with the on-screen names (UI Automation names) of controls.
   Copy names from XAML (`AutomationProperties.Name`, `Content`, `Text`) or `tests/human/main-window-navigation.json`.
4. If no existing CI job can observe the symptom (see `.github/workflows/ci.yml`), write your own test workflow following rules 8-11 of
   `05-testing.md`, then run `python3 eng/autofix/autofix.py guard --base origin/main` to check it.
5. Run the portable test and confirm it fails for the right reason (not a compile error or a typo).
6. `git add tests/ .github/workflows/autofix-test-* && git commit -m "Reproduce #<N>: <symptom>"`.

Report in <= 10 lines: files, test names, the observed failure message, and whether the reproduction is portable or Windows/human only.
