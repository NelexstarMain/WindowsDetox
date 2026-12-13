---
name: dotnet
description: >-
  Writing clean modern C# (.NET 10) code without comments, Avalonia desktop architecture,
  Windows P/Invoke & security hardening, and MSBuild/diagnostics for WindowsDetox.
  Load only the subskill matching the active task.
---

# WindowsDetox .NET 10 & C# Engineering

Pair with [tdd-and-gates](../workflow/tdd-and-gates/SKILL.md): **always write tests first, then implement the C# code** (no comments in code; self-documenting names and small functions).

Route to ONLY the relevant subskill:

- **How to write good, clean C# (.NET 10) code (no comments, records, pattern matching, YAGNI, error handling, async/Span perf, Avalonia/MVVM, PublicAPI):**
  Read [csharp-clean-code](./csharp-clean-code/SKILL.md)
- **Windows platform interop (`CsWin32` / `LibraryImport`, `SafeHandle`), Named Pipe ACLs, ETW/WFP/IFEO/DACL, DPAPI Rollback Journal, or Roslyn sandbox security:**
  Read [windows-security-and-interop](./windows-security-and-interop/SKILL.md)
- **Solution structure (`WindowsDetox.slnx`, CPM, `ArtifactsPath`), MSBuild `binlog` triage, crash dumps, tracing, or xUnit v3 / MTP filters:**
  Read [build-and-diagnostics](./build-and-diagnostics/SKILL.md)
