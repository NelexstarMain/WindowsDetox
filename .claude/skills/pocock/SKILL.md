---
name: pocock
description: >-
  Matt Pocock's engineering skills, vendored and adapted to WindowsDetox: grilling (design-tree interview),
  diagnosing-bugs (root-cause loop), tdd (what makes a test worth keeping), codebase-design and
  improve-codebase-architecture (deep modules, seams), triage (issue state machine, agent briefs) and retro
  (improve the agent environment after a run). Use when grilling a plan, diagnosing a bug, designing tests,
  restructuring a module, triaging reports, or running a retrospective.
user-invocable: true
---

# Matt Pocock skills (vendored)

Source: `github.com/mattpocock/skills` at commit `fe3b143`, MIT (`LICENSE`). Upstream folders `agents/` were dropped.
Do not edit the vendored subskill files; put WindowsDetox adaptations here so a re-vendor is a plain copy.

**Precedence:** `.claude/rules/` and `.claude/autofix/DECISIONS.md` always win. Where a subskill disagrees
(commit layout, test levels, labels, files it wants to create), follow the project rule and use the subskill only as expertise.

Route to ONLY the subskill needed:

- **Interviewing the owner about a plan or decision, one round of numbered questions at a time:** [grilling](./grilling/SKILL.md)
- **Finding the root cause of a bug or regression before any fix:** [diagnosing-bugs](./diagnosing-bugs/SKILL.md)
- **Designing tests (good test, mocking, anti-patterns):** [tdd](./tdd/SKILL.md)
- **Designing or deepening a module, choosing a seam:** [codebase-design](./codebase-design/SKILL.md)
- **Scanning for structural improvements and grilling one:** [improve-codebase-architecture](./improve-codebase-architecture/SKILL.md)
- **Moving user reports through triage states and writing agent briefs:** [triage](./triage/SKILL.md)
- **Retrospective after a session or autofix run:** [retro](./retro/SKILL.md)

## WindowsDetox adaptations
- `GLOSSARY.md` / ADRs: use `docs/ARCHITECTURE.md` (domain terms), `.claude/autofix/DECISIONS.md` (binding decisions) and
  `.claude/rules/06-repo-structure.md` (where things live). Do not create `GLOSSARY.md`, `docs/adr/` or `.out-of-scope/`.
- `tdd`: test levels, red-first proof and commit split come from `.claude/rules/02-tdd.md`, `05-testing.md`, `04-autofix-loop.md`.
- `triage` label mapping: `needs-triage` = `user-report` without an `autofix:*` state, `needs-info` = `autofix:needs-info`,
  `ready-for-agent` = `autofix:in-progress`/`autofix:retry`, `ready-for-human` = `autofix:needs-human`/`autofix:needs-review`,
  `wontfix` = `NOT_A_BUG` outcome. Category `bug` = fix it; `enhancement` = `NOT_A_BUG` in autofix (rule 04 #6).
  The autofix run is unattended: where `triage` says "wait for the maintainer", decide by the rules instead.
- `grilling` in autofix: never interview the reporter in rounds; ask ONE concrete question per issue (orchestrator step 2).
  Sub-agents for facts follow the CLAUDE.md subagent rules.
- `retro`: `writing-for-agents` is not vendored; write short imperative English. Mechanical findings become a check in
  `eng/autofix` or `.claude/tests`; judgement findings become one line in `.claude/autofix/AGENT.md` or `STYLE.md`.
- `improve-codebase-architecture`: the HTML report goes to the scratchpad, never into the repository.

## Where the autofix loop uses them
| Step | Agent | Subskill |
|------|-------|----------|
| 2 triage | orchestrator | `triage` (states, redundancy check, agent brief as the reproducer prompt) |
| 2 reproduce | `autofix-reproducer` | `diagnosing-bugs` (phases up to a failing reproduction), `tdd` |
| 2 fix | `autofix-fixer` | `diagnosing-bugs` (hypothesis -> fix), `tdd`, `codebase-design` vocabulary |
| 4 verify | `autofix-verifier` | `tdd` (test quality), `codebase-design` (is the fix at the right seam) |
| 6 release | orchestrator | `retro` on the run's verdicts |
