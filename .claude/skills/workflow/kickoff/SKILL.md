---
name: workflow-kickoff
description: >-
  Session kickoff, repository reconnaissance, Polish scoping interview, and subagent
  delegation rules for WindowsDetox. Use at the start of a feature or when deciding
  whether to spawn a read-only or isolated subagent.
---

# Kickoff & Subagent Delegation

Communicate with the user in **Polish**; write all code, comments, `CLAUDE.md`, `.claude/handoff.md`, and commits in **English**.

## 1. Reconnaissance Before Asking
- For unfamiliar subsystems, spawn the `repo-recon` agent (Haiku, read-only) or a read-only `Explore` subagent to map exact file paths and test setups in `<= 25` lines.
- Do NOT spawn a subagent when reading 1–2 known files or running a targeted `Grep`.

## 2. Adaptive Interview (Polish)
When requirements or trade-offs are unclear, ask **one** concise numbered batch in Polish and wait before editing:
- **Small task (3–5 questions):** goal, non-goals, invariants/edge cases, definition of done.
- **Major feature (6–8 questions):** process/trust boundary impact (`Service` / `Watchdog` / `PluginHost` / `UI`), rollback journal needs, `PublicAPI.Unshipped.txt` contract impact, Windows-only vs portable test coverage, explicit non-goals.

## 3. Subagent Delegation Policy
- **Main thread:** architecture, SDK/IPC contracts, Windows security decisions (ETW/WFP/IFEO/DACL/Journal), integration, final audits.
- **Subagents (`model: sonnet` for implementation/tests, `haiku` for read-only recon):** isolated multi-file modules, test suites, parallel boundary checks, or verbose `dotnet build`/`dotnet test` output triage (`> 50` lines).
- **Mandatory subagent prompt contract:**
  1. Exact scope, file paths, and acceptance criteria.
  2. Read-only unless an isolated write or worktree is explicitly assigned (remove merged, clean worktrees afterwards — disk is limited).
  3. Output ceiling: `<= 20` lines with verified `file_path:line_number` references and explicit gaps.
