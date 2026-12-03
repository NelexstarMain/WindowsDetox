---
name: pocock
description: >-
  Matt Pocock's engineering skills, vendored and adapted to WindowsDetox: the agent workflow (grill-with-docs, to-spec,
  to-tickets, implement-spec, code-review, pr, retro), domain memory (domain-modeling: GLOSSARY.md and ADRs), and expertise
  (grilling, diagnosing-bugs, tdd, codebase-design, improve-codebase-architecture, triage). Use when planning a feature,
  writing a spec or tickets, implementing a spec with parallel subagents, reviewing a branch, writing a PR body with merge
  danger, diagnosing a bug, designing tests or modules, triaging reports, or running a retrospective.
user-invocable: true
---

# Matt Pocock skills (vendored)

Source: `github.com/mattpocock/skills` at commit `fe3b143`, MIT (`LICENSE`). Upstream folders `agents/` were dropped.
Do not edit the vendored subskill files; put WindowsDetox adaptations here so a re-vendor is a plain copy.

**Precedence:** `.claude/rules/` and `.claude/autofix/DECISIONS.md` always win. Where a subskill disagrees, follow the project
rule and use the subskill only as expertise. The workflow itself is `.claude/rules/07-agent-workflow.md`.

Route to ONLY the subskill needed:

- **Interview to sharpen a plan, writing glossary terms and ADRs as decisions land:** [grill-with-docs](./grill-with-docs/SKILL.md) (= [grilling](./grilling/SKILL.md) + [domain-modeling](./domain-modeling/SKILL.md))
- **Turn the settled plan into a spec (GitHub issue):** [to-spec](./to-spec/SKILL.md)
- **Cut a spec into vertical tickets (sub-issues) that each fit one session:** [to-tickets](./to-tickets/SKILL.md)
- **Implement a spec's tickets with parallel subagents in worktrees on one integration branch:** [implement-spec](./implement-spec/SKILL.md)
- **Review a branch: spec axis + standards axis (+ security axis here):** [code-review](./code-review/SKILL.md)
- **PR body with evidence and merge danger (door + blast radius):** [pr](./pr/SKILL.md)
- **Retrospective that turns mistakes into checks and rules:** [retro](./retro/SKILL.md)
- **Root cause of a bug before any fix:** [diagnosing-bugs](./diagnosing-bugs/SKILL.md)
- **Designing tests (good test, mocking, anti-patterns):** [tdd](./tdd/SKILL.md)
- **Designing or deepening a module, choosing a seam:** [codebase-design](./codebase-design/SKILL.md)
- **Scanning for structural improvements:** [improve-codebase-architecture](./improve-codebase-architecture/SKILL.md)
- **Moving user reports through triage states:** [triage](./triage/SKILL.md)

## WindowsDetox setup (replaces `/setup-matt-pocock-skills`)
- **Issue tracker:** GitHub Issues of `NelexstarMain/WindowsDetox`, through `gh api` (REST only; GraphQL and `gh issue`/`gh pr` are refused).
  A spec is an issue labelled `spec`; its tickets are sub-issues (`POST repos/{owner}/{repo}/issues/{n}/sub_issues` with the child's
  numeric `id`), labelled `ticket`, "Blocked by #N" lines in the body. Work closes through PRs (`Fixes #N`).
- **Triage labels:** `needs-triage` = `user-report` without an `autofix:*` state, `needs-info` = `autofix:needs-info`,
  `ready-for-agent` = `autofix:in-progress`/`autofix:retry` or `ticket`, `ready-for-human` = `autofix:needs-human`/`autofix:needs-review`,
  `wontfix` = `NOT_A_BUG`. Category `bug` = fix; `enhancement` = `NOT_A_BUG` in autofix (rule 04 #6), a spec otherwise.
- **Domain memory:** `GLOSSARY.md` (repo root) and `docs/adr/NNNN-slug.md`. `docs/ARCHITECTURE.md` is the approved system design and the
  threat model; ADRs record later hard-to-reverse decisions. Binding product/design decisions of the owner stay in `.claude/autofix/DECISIONS.md`.
  Do not create `.out-of-scope/`: rejected requests are recorded as `NOT_A_BUG` comments.
- **Coding standards:** `docs/CODING_STANDARDS.md` (points at the rules and analyzers; mechanical rules live in analyzers, slopwatch, `eng/layout`).
- **Tests and commits:** test levels, red-first proof and commit split come from `.claude/rules/02-tdd.md`, `05-testing.md`, `04-autofix-loop.md`.
- **Subagents:** CLAUDE.md subagent rules (Sonnet, exact paths, output ceiling). Worktrees go under `.claude/worktrees/` or `.autofix-wt/`;
  remove them when merged (disk is limited). Exploration notes go to the scratchpad, never into the repository.

## Further adaptations
- `grilling` in autofix: never interview the reporter in rounds; ask ONE concrete question per issue (orchestrator step 2).
- `code-review` third axis **Security**: run it whenever `python3 eng/autofix/autofix.py risk --base origin/main` prints anything, using
  `/dotnet` `windows-security-and-interop`.
- `pr` merge danger maps to the loop's autonomy rule: two-way door + small blast radius = the agent may merge; one-way door (data loss,
  system changes the journal must undo, updates/setup, public SDK API, security-sensitive paths) = owner merges, with evidence.
- `retro`: `writing-for-agents` is not vendored; write short imperative English. Mechanical findings become a check (`eng/autofix`,
  `eng/layout`, `.claude/tests`, an analyzer); judgement findings become one line in `.claude/autofix/AGENT.md`, `STYLE.md` or
  `docs/CODING_STANDARDS.md`.
- `improve-codebase-architecture`: the HTML report goes to the scratchpad, never into the repository.

## Where the autofix loop uses them
| Step | Agent | Subskill |
|------|-------|----------|
| 2 triage | orchestrator | `triage` (states, redundancy check, agent brief as the reproducer prompt) |
| 2 reproduce | `autofix-reproducer` | `diagnosing-bugs` (phases up to a failing reproduction), `tdd` |
| 2 fix | `autofix-fixer` | `diagnosing-bugs` (hypothesis -> fix), `tdd`, `codebase-design` vocabulary |
| 3 pull request | orchestrator | `pr` (evidence, merge danger) |
| 4 verify | `autofix-verifier` | `code-review` axes (spec = the issue, standards, security), `tdd`, `codebase-design` |
| 6 release | orchestrator | `retro` on the run's verdicts |
