---
name: dotnet-csharp-clean-code
description: >-
  How to write clean, idiomatic C# 14 / .NET 10 code: self-documenting without
  comments, test-first, strict YAGNI, records, pattern matching, error handling,
  async/Span performance, Avalonia/MVVM, and PublicAPI tracking.
---

# Writing Good C# Code (.NET 10)

**Baseline:** `net10.0` / `net10.0-windows`, `Nullable=enable`, `ImplicitUsings=enable`, `TreatWarningsAsErrors=true`, `EnforceCodeStyleInBuild=true`, `AnalysisLevel=latest`. ReadyToRun self-contained publish (NativeAOT forbidden).

## 1. Zero Comments — Self-Documenting Code
- **Do NOT write inline or block comments** explaining what code does, dividing sections (`// --- Helpers ---`), or narrating steps. If code needs a comment to be understood, extract a well-named helper method or rename the variable.
- Keep functions small, single-purpose, with shallow nesting and **early returns**.
- Exception: only XML doc comments (`/// <summary>`) where required on `public` SDK/contract APIs (`GenerateDocumentationFile`), or a rare 1-line comment for an unavoidable non-obvious platform quirk. Never leave commented-out code.

## 2. Test-First & Design Principles
- **Tests first, then code:** Always start with a failing xUnit test before writing production C# logic (see `workflow/tdd-and-gates`).
- **Strict YAGNI:** Keep pure domain/policy logic in `Blocker.Core` / `Blocker.Contracts`. Do not invent interfaces, factories, repositories, or wrapper layers for a single implementation — create interfaces only at real I/O, IPC, `TimeProvider`, or OS (`Blocker.Platform.Windows`) boundaries.
- **No duplication:** When two blocks share logic, extract one parameterized helper or map variants through data/tables instead of copy-pasted `if`/`else if` branches.
- **Immutability & value objects:** Prefer `sealed record` / `readonly record struct` for data and domain primitives (`PluginId`, validated patterns, snapshots) instead of passing raw `string`/`int` everywhere. Use `init` properties and primary constructors (`public sealed class Foo(IBar bar)`).
- **Avoid static mutable state & reflection:** Inject dependencies (`TimeProvider`, `IFileSystem`, IPC); avoid `dynamic`, runtime reflection, or static global singletons.

## 3. Idiomatic Modern C# (.NET 10)
- **Pattern matching & switch expressions:** Prefer `switch` expressions, property/relational patterns, and list patterns over nested `if`/`else` chains.
- **Collection expressions:** Use `[.. items]`, `[]`, and `IReadOnlyList<T>` / `IReadOnlyDictionary<TKey, TValue>` on boundaries; avoid exposing mutable `List<T>` or `Dictionary<K, V>`.
- **Error handling:**
  - Validate inputs at system/public boundaries immediately (`ArgumentNullException.ThrowIfNull`, `ArgumentException.ThrowIfNullOrWhiteSpace`).
  - Return typed outcomes/discriminated results (`sealed record` outcomes or `TryParse`-style methods) for expected domain failures (validation, parsing, denied policy); reserve exceptions for truly unexpected failures.
  - **Never** write empty `catch { }` or swallow `Exception` silently (Slopwatch flags this). Catch specific exception types and never catch `OperationCanceledException` unless rethrowing or returning cleanly on cancellation.
- **Formatting & `CultureInfo`:** Always pass `CultureInfo.InvariantCulture` for persisted/protocol/numeric parsing and formatting; use `StringComparison.Ordinal` / `OrdinalIgnoreCase` explicitly.

## 4. Async, Cancellation & Performance
- Never use `async void` (except UI framework event handlers).
- Propagate `CancellationToken` on every async method; never block synchronously (`Task.Result`, `.Wait()`, `.GetAwaiter().GetResult()`).
- Use `ConfigureAwait(false)` in library code (`Blocker.Core`, `Blocker.Platform.Windows`, `Blocker.SDK`).
- On hot paths (ETW, proxy, UI tree rendering): use `ReadOnlySpan<char>`, `ArrayPool<byte>.Shared`, `[GeneratedRegex]`, and `[LoggerMessage]` source generators; never perform storage/file I/O inside render callbacks.

## 5. Avalonia (`12.2.1`, ADR 0006) & Public API Contracts
- **MVVM (`CommunityToolkit.Mvvm` 8.4+):** Use `[ObservableProperty]`, `[RelayCommand]`, `IUiDispatcher` (`AvaloniaUiDispatcher`), and `Host.CreateApplicationBuilder` in `AppHost.cs`. `Blocker.UI` never decides enforcement; keep IPC calls off the UI thread and preserve `AutomationProperties.Name` for `eng/screenshots.ps1`.
- **Avalonia perf:** `VirtualizingStackPanel` for long lists, immutable brushes (`ImmutableSolidColorBrush`) and cached `StreamGeometry` for code-drawn visuals, compiled bindings (`x:DataType`) everywhere, and verify layout changes with `/ui-render`.
- **SDK Public API:** Keep changes in `PublicAPI.Unshipped.txt` additive, then run `eng/update-public-api.sh <project-dir>`.
