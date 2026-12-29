---
name: dotnet-build-and-diagnostics
description: >-
  MSBuild configuration (WindowsDetox.slnx, Directory.Build.props, CPM, ArtifactsPath),
  binary log failure triage, MTP test filtering, and dotnet-trace / dump diagnostics.
---

# Build, MSBuild & Diagnostics

## 1. Repository Build Layout (Do Not Break)
- **Solution & props:** `WindowsDetox.slnx`, `Directory.Build.props`, `Directory.Build.targets`, `Directory.Packages.props` (Central Package Management — **never** add inline `Version="..."` to `.csproj` `PackageReference` items).
- **Unified artifacts:** `ArtifactsPath` routes all `bin/`/`obj/` outputs to `$(MSBuildThisFileDirectory)artifacts/`. Never override `OutputPath` or `BaseIntermediateOutputPath` in individual `.csproj` files.
- **Cross-OS build:** `<EnableWindowsTargeting>true</EnableWindowsTargeting>` lets Linux CI compile `net10.0-windows` projects.
- **Installer packaging:** `eng/build-installer.sh Release` builds `out/WindowsDetox-Setup.exe` and zips `plugins/*/` containing `plugin.json` into `bundled-plugins/<id>.zip`, except `NOT_BUNDLED` in `eng/bundle-plugins/bundle_plugins.py` (Focus Forest).

## 2. Test Execution & MTP Filter Syntax
`global.json` configures **Microsoft.Testing.Platform (MTP)** (`"runner": "Microsoft.Testing.Platform"`), NOT legacy VSTest (`--filter` VSTest flags differ!).
```bash
dotnet build WindowsDetox.slnx -c Release
dotnet test --solution WindowsDetox.slnx -c Release --no-build --filter-not-trait "Category=WindowsOnly"
dotnet test --project tests/Blocker.Core.Tests -c Release --filter-class "*BundledPluginTests"
dotnet test --project tests/Blocker.Core.Tests -c Release --filter-method "*MyMethod*"
```
- Check vulnerable packages before release: `dotnet list WindowsDetox.slnx package --vulnerable --include-transitive`.

## 3. MSBuild & Runtime Diagnostics
- **Build failures (`binlog`):** When a build/MSB error is unclear, capture a binary log and inspect failing target/task/inputs:
  ```bash
  dotnet build WindowsDetox.slnx -c Release -bl:artifacts/build.binlog
  ```
- **Performance & deadlock triage:**
  - `dotnet-trace collect --process-id <pid>` for CPU/allocation/thread-pool starvation.
  - `dotnet-dump collect --process-id <pid>` + `dotnet-dump analyze` (`clrstack -all`, `dumpheap -stat`, `syncblk`) for hangs and leaks.
  - Remember `Blocker.Service` / `Blocker.Watchdog` run in Session 0 (`SYSTEM`), while `Blocker.PluginHost` runs under a restricted token and can be terminated if callbacks exceed `50 ms`.
