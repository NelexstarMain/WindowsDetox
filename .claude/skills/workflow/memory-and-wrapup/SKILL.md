---
name: workflow-memory-and-wrapup
description: >-
  Three-tier memory hygiene (CLAUDE.md with HYGIENE:AUTO markers, .claude/rules/,
  .claude/hygiene-report.md) and pre-/clear handoff ritual (.claude/handoff.md).
  Use when cleaning stale docs/dead code, auditing hygiene findings, or wrapping up
  a milestone at >= 50% context.
---

# Memory Hygiene & Session Wrap-Up

## 1. Three-Tier Memory Discipline
- **Preferences (`.claude/preferences.md`):** Keep `<= 70` lines; consolidated automatically after cumulative work thresholds.
- **Project memory (`CLAUDE.md` & `.claude/rules/*.md`):** Write in **English**. Store only exact build/test commands, non-obvious invariants, and trust boundaries. Keep manual edits strictly **above** `<!-- HYGIENE:AUTO -->` (background hygiene updates only inside `<!-- HYGIENE:AUTO -->...<!-- /HYGIENE:AUTO -->` and rolls back any outside edits).
- **Session continuity (`.claude/handoff.md`):** Transient state before `/clear`. `SessionStart` injects `.claude/handoff.md` (if `< 24h` old) and archives it to `.claude/handoff.consumed.md`.

## 2. Cleanup & Hygiene Audit
1. Inspect `git status -sb` and `.claude/hygiene-report.md` for confirmed scratch files, dead code, or stale `CLAUDE.md` notes.
2. Ask the user in **Polish** for confirmation before deleting any tracked/untracked repository file.
3. Re-run the relevant test/slopwatch suite after cleanup.

## 3. Pre-`/clear` Wrap-Up Checklist (at `>= 50%` context or milestone end)
1. Run final verification (`dotnet test` / `slopwatch` / `unittest`) and record exact observed results.
2. Update `CLAUDE.md` above `<!-- HYGIENE:AUTO -->` only if durable invariants changed.
3. Write `.claude/handoff.md` in **English** with these 7 concise sections:
   - `1. Primary Goal & Scope`
   - `2. Completed in This Stage` (exact file paths)
   - `3. Architectural Decisions & Invariants`
   - `4. Key Contracts & Verification Commands` (exact signatures + last observed pass/fail output)
   - `5. Encountered Problems, Pitfalls & Open Risks`
   - `6. Modified Files`
   - `7. Exact Next Step` (first Red test or verification command after `/clear`)
4. Summarize status in **Polish** and confirm the user can safely run `/clear`.
