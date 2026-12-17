---
name: workflow-tdd-and-gates
description: >-
  Test-first TDD workflow (always write tests before production code), xUnit v3 on
  Microsoft.Testing.Platform, assertion quality, Stop TDD gate, and Slopwatch checks.
  Load before writing tests, fixing bugs, or verifying code changes.
---

# Test-First TDD, Assertion Quality & Slopwatch

WindowsDetox uses **.NET 10 SDK** (`global.json`), **xUnit v3** (`xunit.v3` 4.0.3) on **Microsoft.Testing.Platform (MTP)**, and **Slopwatch** (`.config/dotnet-tools.json`, baseline in `.slopwatch/`).

## 1. Strict Order: Tests First, Then Code (Red -> Green -> Refactor)
1. **Red (Tests FIRST):** Before writing or editing production code for any new behavior, state machine, parser, policy rule, IPC handler, or bug fix, write a minimal failing test (`[Fact]` or `[Theory]` + `[InlineData]`) that reproduces the requirement or bug, and run it to confirm it fails for the right reason.
2. **Green (Minimal Code):** Write clean, comment-free C# (see `dotnet/csharp-clean-code`) just sufficient to make the test pass.
3. **Refactor:** Remove duplication, shrink nesting, tighten types, and re-run tests + `slopwatch`.
- Only pure XAML styling or thin wiring may be verified via `dotnet build` / `/ui-render` when unit logic is already covered.

## 2. Writing High-Signal Tests (No Anti-Patterns)
- **Arrange-Act-Assert** clearly without noisy `// Arrange` / `// Act` / `// Assert` comments; name tests `Behavior_Condition_ExpectedOutcome`.
- **Exact assertions:** Assert exact values, fields, collections, and error types/messages (`Assert.Equal`, `Assert.Throws<T>`) — never weak checks like `Assert.NotNull(result)` alone or tautologies.
- **Test behavior, not mocks:** Prefer real domain objects, `FakeTimeProvider` (`Microsoft.Extensions.TimeProvider.Testing`), and `MockFileSystem` (`System.IO.Abstractions.TestingHelpers`) over heavy mocking.
- **Determinism:** Never use `Thread.Sleep`, `Task.Delay`, `DateTime.Now`, or test-order dependencies.
- **No slop:** Never use `Skip`, `Explicit`, empty `catch`, `#pragma warning disable`, or inflated delays to hide flakiness.
- **Platform trait:** Tag Windows-only tests (`ETW`/`WFP`/`IFEO`/`DACL`/Win32 UI interop) with `[Trait("Category", "WindowsOnly")]`.

## 3. Verification Commands (from repo root)
```bash
dotnet build WindowsDetox.slnx -c Release
dotnet test --solution WindowsDetox.slnx -c Release --no-build --filter-not-trait "Category=WindowsOnly"   # Linux
dotnet test --solution WindowsDetox.slnx -c Release --no-build                                            # Windows
dotnet tool restore && dotnet slopwatch analyze -d . --fail-on warning
python3 -m unittest discover -s .claude/tests -v                                                          # hook self-tests
```

## 4. Working With the `Stop` TDD Gate
- Editing non-ignored files sets `code_dirty = true` (`.claude/hygiene.json` ignores `site/**`, `docs/**`, `eng/*.py`, `**/PublicAPI.*.txt`, `*.md`, `*.png`, `*.svg`).
- Running `dotnet test`, `dotnet build`, `eng/build-installer.sh`, or `python3 -m unittest` *after* your last edit clears `code_dirty` (`TESTS:OK`) or allows conscious TDD Red (`TESTS:RED`).
- Report only actually observed counts and results after the final edit.
