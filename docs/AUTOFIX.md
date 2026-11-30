# Self-repair loop (autofix)

```
App --report--> issue relay (Worker + token) --> GitHub issue [user-report]
                                                     |
 schedule (Mon 03:17 UTC, weekly) --wakes--> autofix-orchestrator.yml: ALL eligible issues at once (batch <= 10),
                                   one worktree + branch per issue, ONE orchestrator agent (Opus) with subagents 1..n per issue
                                     |- autofix-reproducer (Sonnet): its own tests: unit test, tests/human scenario,
                                     |                               optional .github/workflows/autofix-test-*.yml   -> commit 1
                                     '- autofix-fixer (Sonnet): smallest fix, local gates                            -> commit 2+
                                   per issue: guard -> push autofix/issue-N-aK -> its own pull request (judged separately)
                                     |
                         ci.yml (+ agent's autofix-test-* workflows) on the branch: Linux + Windows tests, installer,
                         smoke test, tests/human on the installed app
                                     |
                         autofix-verify.yml: guard + red-first proof + all run results + human report -> verify agent (Opus)
                           approve -> squash merge -> bump version + release notes + lessons -> main -> ci publishes v<X>
                                      -> the service's update check offers it to every app
                           reject  -> comments, closes the PR, issue gets autofix:retry, lessons -> orchestrator again
                                      (after 3 attempts: autofix:needs-human)
                         if eligible issues remain (over the limit, or sent back), the orchestrator starts another batch run
```

## Pieces
| Piece | Where |
| --- | --- |
| Rules for the loop / for testing | `.claude/rules/04-autofix-loop.md`, `.claude/rules/05-testing.md` |
| Agent prompts | `.claude/autofix/orchestrator.md`, `.claude/autofix/verifier.md`, `.claude/agents/autofix-*.md` |
| Memory updated by the verifier | `.claude/autofix/STYLE.md`, `.claude/autofix/AGENT.md` (append-only, capped, sanitized) |
| Deterministic policy (tested) | `eng/autofix/autofix.py` (`pick-issues`, `attempts`, `render-issue`, `guard`, `bump-version`, `apply-lessons`) |
| Testing like a person | `tools/Blocker.HumanTest` + `tests/human/*.json` |

## Safety model
- The agents never hold a GitHub token or push: the workflows do every GitHub write after deterministic checks.
- Issue text is rendered inside `<untrusted-user-report>` and treated as data.
- `guard` (taken from `main`, never from the branch) rejects protected paths, missing or deleted tests, a first commit that is not
  test-only, and agent test workflows that use secrets, tokens, write permissions, event expressions or privileged triggers.
- Merge needs: every workflow run on the head commit green, guard OK, verify agent approve, and `AUTOFIX_AUTOMERGE=true`.

## Setup (repository Settings -> Secrets and variables -> Actions)
| Name | Kind | Purpose |
| --- | --- | --- |
| `CLAUDE_CODE_OAUTH_TOKEN` or `ANTHROPIC_API_KEY` | secret | Claude Code CLI auth (`claude setup-token` gives the OAuth token) |
| `AUTOFIX_GH_TOKEN` | secret | Fine-grained PAT for this repo: Contents, Pull requests, Issues, Actions, **Workflows** = read/write. Pushes with it start ci (GITHUB_TOKEN pushes do not), it may push agent test workflows, and it pushes the release commit to `main` (allow it to bypass branch protection if `main` is protected). |
| `AUTOFIX_ENABLED` | variable | `true` turns both workflows on |
| `AUTOFIX_AUTOMERGE` | variable | `true` merges and releases approved fixes; otherwise they are labelled `autofix:verified` for a human |
| `AUTOFIX_MODEL`, `AUTOFIX_VERIFY_MODEL` | variable | optional model overrides (default `opus`) |

Run once by hand: Actions -> autofix-orchestrator -> Run workflow (optionally with an issue number). Labels used: `user-report`,
`autofix:in-progress`, `autofix:retry`, `autofix:needs-human`, `autofix:verified`, `autofix:done`, `autofix:skip` (opt an issue out).
