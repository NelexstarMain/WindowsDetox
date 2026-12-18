# Autofix style lessons

Code-level rules learned from verifier verdicts. Appended by `eng/autofix/autofix.py apply-lessons`; humans may edit or prune.
The base rules stay in `.claude/rules/` and `/dotnet` (`csharp-clean-code`).

- Keep fixes inside the layer that owns the bug; do not patch symptoms in the UI when the cause is in Blocker.Core. (seed)
- When bundled plugin pages or manifests change, bump the plugin.json version in the same commit, because existing installs upgrade only on a higher version. (#26)
- Do not make a public SDK parameter or property silently ignored; enforce design decisions in the bundled plugins that use it instead. (#26)
- Any commit that changes a bundled plugin's pages, widgets or manifest must bump that plugin's plugin.json version, because the service upgrades bundled plugins only to a strictly higher version. (#26)
- Remember state as 'already reported' only after the receiver has accepted it, otherwise one dropped message silently stops all later reports. (#27)
- Services that depend on a hosted connection must not be injected back into that connection's constructor. Resolve them lazily from IServiceProvider. (#27)
- Derive displayed limits from the configured rule, not from runtime counters such as used+remaining, which drift when a state override applies. (#27)
- When a limit is removed, remove or rename its constant instead of keeping a 'Max' name whose doc says it is no limit. (#28)
- Do not add doc comments on private members or // comments in tests. Put the explanation in a descriptive name such as BundledPluginUpgradePollInterval. (#36)
- When a toolbar row becomes a WrapPanel, set a line spacing that is a step of the 4 px grid, so wrapped controls do not sit edge to edge with the row above. (#62)
- A Path with Stretch=Uniform inside a fixed-size box needs Center alignment, or a non-square glyph renders against the top-left corner. (#64)
- Before adding a new page-local StreamGeometry for a common glyph such as dismiss, reuse the existing one so icons stay consistent across pages. (#66)
- When a change removes the last caller of a helper or constant, delete that member in the same commit (and its test) instead of leaving it for tests only. (#67)
- A private helper extracted during a fix gets a descriptive name and no doc comment; doc comments are only for public or SDK-visible members. (#67)
- Domain engines should return refusal reasons and let the IPC handler pick the error code, so the UI can show why a change was refused instead of a generic lock message. (#69)
- Put resource construction inside the try that classifies and disposes failures, so an attempt helper reports failure instead of faulting and breaking the cleanup of other attempts. (#70)
- Apply one placement bound to every entry point of a layout model (move, load, add), so saved layouts and user gestures follow the same rules. (#95)
