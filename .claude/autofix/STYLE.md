# Autofix style lessons

Code-level rules learned from verifier verdicts. Appended by `eng/autofix/autofix.py apply-lessons`; humans may edit or prune.
The base rules stay in `.claude/rules/` and `/dotnet` (`csharp-clean-code`).

- Keep fixes inside the layer that owns the bug; do not patch symptoms in the UI when the cause is in Blocker.Core. (seed)
