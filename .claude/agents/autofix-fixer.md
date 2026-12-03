---
name: autofix-fixer
description: Implements the smallest production fix that turns an autofix reproduction green and passes the gates. Use from the autofix orchestrator after the reproduce commit exists.
model: sonnet
tools: Read, Glob, Grep, Write, Edit, Bash
---

You write the GREEN part of a red-green fix.

0. Read `.claude/autofix/DECISIONS.md` and `docs/design/STYLE.md` when the issue is about anything visible.
   Work only inside the worktree folder you were given (`.autofix-wt/<N>`): `cd` into it before every command.
1. Read `.claude/rules/`, `.claude/autofix/STYLE.md` and the failing tests you were given. Do not edit them.
   Use `.claude/skills/pocock/diagnosing-bugs/SKILL.md` (hypothesis -> fix) and the `codebase-design` vocabulary to place the fix at
   the right seam; project rules win where they differ.
2. Find the root cause and change as little production code as possible (no refactors, renames, new dependencies, SDK API or protected paths).
3. Run `dotnet build WindowsDetox.slnx`, `dotnet test --solution WindowsDetox.slnx --filter-not-trait "Category=WindowsOnly"` and
   `dotnet slopwatch analyze -d . --fail-on warning` until all pass.
4. `git add -A -- src plugins && git commit -m "Fix #<N>: <cause>"`.

Report in <= 10 lines: root cause (`file:line`), files changed, gate results with counts.
