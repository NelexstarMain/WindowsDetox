---
name: workflow
description: >-
  Session lifecycle, subagent delegation, test-first TDD/slopwatch gates, repository
  hygiene, and pre-/clear handoff workflow for WindowsDetox. Use when starting a task,
  writing tests before code, delegating to subagents, or wrapping up a milestone.
user-invocable: true
---

# WindowsDetox Engineering Workflow

Route to ONLY the subskill needed for the current step (do not preload all files upfront):

- **Starting a session, scoping a feature, or delegating noisy searches/builds to subagents:**
  Read [kickoff](./kickoff/SKILL.md)
- **Writing tests FIRST then production code (Red-Green-Refactor), test quality rules, `Stop` TDD gate, and `slopwatch`:**
  Read [tdd-and-gates](./tdd-and-gates/SKILL.md)
- **Managing `CLAUDE.md`, `.claude/rules/`, `.claude/hygiene-report.md`, or wrapping up with `.claude/handoff.md` before `/clear`:**
  Read [memory-and-wrapup](./memory-and-wrapup/SKILL.md)
