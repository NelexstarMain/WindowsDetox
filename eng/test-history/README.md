# Test history and flakiness report

CI (`build-test`, both OS) writes TRX results (`dotnet test ... --report-xunit-trx --results-directory test-results`) and uploads them as
`test-results-Linux` / `test-results-Windows`. The `test-history` job (pushes to `main` and `autofix/**`) turns them into JSON lines with
`collect.py` and appends them to `history.jsonl` on the orphan branch `test-history` (newest 50000 lines kept).

Record: `{"date","sha","ref","os","test","outcome","duration_ms"}`, outcome is `passed`, `failed` or `skipped`.

Flaky means: the same test on the same OS both failed and passed on one sha, or alternated pass/fail (at least two changes) over the last N runs of a ref.
A failure that stays failed, or one pass-after-fail fix, is a real failure, not flakiness.

```bash
git fetch origin test-history && git show origin/test-history:history.jsonl > /tmp/h.jsonl && python3 eng/test-history/flaky.py /tmp/h.jsonl [--last N]
```

Tests: `python3 -m unittest discover -s eng/test-history -v`.
