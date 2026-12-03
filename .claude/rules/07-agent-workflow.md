# Agent Workflow: Strategy, Context, Determinism

Agents are strong at tactics (code, tests, fixes now) and weak at strategy (consequences in nine months). The code is the agent's
own working environment: slop degrades every later task. These rules keep both healthy. Skills: `/pocock` (router).

## Context: stay in the smart zone
1. **~150k tokens is the working limit** of one session, whatever the window size: above it attention drops and decisions get worse.
   A task that will not fit is cut into tickets first (rule 6). At ~150k (or 50% of the window, whichever comes first) finish the
   step, write `.claude/handoff.md` (`/workflow` `memory-and-wrapup`) and continue in a fresh session.
2. **One ticket = one session (or one subagent).** Exploration goes to a subagent with a fresh context; it returns pointers
   (`file:line`), not dumps.
3. **Effort:** default `medium` for exploration, implementation and scaffolding. Use `high`/`xhigh` only for verifying that the app
   works, debugging, performance work and security-sensitive code (ETW, WFP, DACL, IFEO, journal, IPC auth, updates). High effort
   while exploring only burns tokens.

## Shared language and decision memory
4. **Glossary:** names in code, IPC contracts, UI text and prompts follow `GLOSSARY.md`. A new domain concept gets a glossary entry in
   the same change; a term listed under `_Avoid_` is not introduced.
5. **ADRs:** a decision that is hard to reverse, surprising without context and the result of a real trade-off gets
   `docs/adr/NNNN-slug.md` (format: `.claude/skills/pocock/domain-modeling/ADR-FORMAT.md`). Read the ADRs of an area before
   changing it; never silently contradict one: write a new ADR that replaces it.

## Feature workflow
6. **Grill -> spec -> tickets -> implement -> review -> PR -> retro:** `grill-with-docs` until the design tree is settled; `to-spec`
   (GitHub issue, explicit out of scope); `to-tickets` (vertical slices, each fits one session, sub-issues with blockers);
   `implement-spec` (parallel subagents in worktrees, one integration branch, one PR); `code-review`; `pr`; `retro`.
   A one-file fix skips straight to TDD; a bug goes through `diagnosing-bugs`.
7. **Review axes:** (1) spec: does the change do exactly what the spec/issue asks, nothing more; (2) standards:
   `docs/CODING_STANDARDS.md`; (3) security, whenever `eng/autofix/autofix.py risk` flags the diff.
8. **Merge danger** (`pr` skill) decides who merges. Two-way door + small blast radius: the agent may merge on green CI and an
   approving verifier, and every fifth such merge is labelled `autofix:sample` for an owner spot check. One-way door or large blast
   radius (user data, system changes, updates/setup, service, public SDK API, security-sensitive paths): the owner merges, and the
   PR carries evidence (failing then passing test output, screenshots, logs).

## Determinism over memory
9. **Prefer a deterministic check to a prompt rule.** If a mistake can be caught by the compiler, an analyzer, slopwatch,
   `eng/layout`, `eng/autofix guard` or a fast test, add that check instead of a sentence; a prose rule is the last resort for
   judgement calls. Deployment and releases happen only through CI, never by hand.

## Agent-friendly architecture
10. **Deep modules with locality:** prefer a few cohesive modules with small interfaces over many shallow files
    (`/pocock` `codebase-design`). Tests exercise a module through its interface, so its inside can be rewritten without breaking them.
