---
name: dotnet-windows-security-and-interop
description: >-
  Windows interop (CsWin32, LibraryImport, SafeHandle) and security boundaries for
  WindowsDetox (SYSTEM Service/Watchdog, Named Pipe ACLs, ETW, WFP, IFEO/DACL,
  DPAPI Rollback Journal, and Roslyn plugin sandbox).
---

# Windows Interop & Security Hardening

## 1. P/Invoke & `CsWin32` (`src/Blocker.Platform.Windows`)
- **Prefer `CsWin32`:** `Microsoft.Windows.CsWin32` (`0.3.371`) is already wired; add Win32 APIs to `NativeMethods.txt` in the relevant subfolder instead of hand-rolling fragile Win32 structs.
- **Manual declarations:** When wrapping non-Win32 native APIs, prefer `[LibraryImport(..., SetLastError = true)]` (`partial`, `StringMarshalling.Utf16`) over `[DllImport]`.
- **Critical type & lifetime rules:**
  - `BOOL` (Win32) -> `int` or `[MarshalAs(UnmanagedType.Bool)] bool` (or `CsWin32`'s `BOOL`); C99 `bool` -> `[MarshalAs(UnmanagedType.U1)] bool`.
  - C `long` -> `CLong` (32-bit on Windows, 64-bit on Unix); `size_t` -> `nuint`.
  - Handles (`HANDLE`, `HWND`, tokens, service handles) -> `SafeHandle` subclasses (`InvalidHandle` checks both `-1` and `0` as documented per API). Never expose raw `IntPtr` beyond the P/Invoke boundary.
  - Check `SetLastError` immediately via `Marshal.GetLastPInvokeError()` / `Win32Exception` before any other call.
  - Validate string/buffer sizes and keep `GC.KeepAlive` / `fixed` lifetimes intact across async/native calls.

## 2. WindowsDetox Trust Boundaries & Security Checklist
Review against `docs/ARCHITECTURE.md` whenever touching IPC, enforcement, rollback, or plugins:
1. **Privilege separation:**
   - `Blocker.Service` & `Blocker.Watchdog` run as `SYSTEM` (Session 0); `Blocker.PluginHost` runs under a restricted token (low IL / AppContainer); `Blocker.UI` & `Blocker.Stub` run as standard user and **never** make enforcement decisions.
2. **Named Pipe IPC (`SecurePipeListenerFactory`, `WindowsCallerIdentityResolver`, `StreamJsonRpc`):**
   - Enforce explicit pipe DACLs and verify caller identity/elevation (e.g., plugin install requires Administrator and is blocked during active sessions; `agent.register` binds one agent connection; read foreground process from OS via PID + start time, never trust client-claimed names).
   - Bound message sizes, validate deserialized payloads, and never echo internal paths/secrets/stack traces across boundaries.
3. **Enforcement & Safety Invariants:**
   - Order: Session 0 -> critical Windows set -> bypass tools -> user allowlist (SHA-256 / path+hash / PFN) -> allowlisted parent inheritance (PID + start time) -> Microsoft-signed system baseline -> terminate + Stub.
   - Hash binaries defensively: never from share/device paths, never `> 512 MB`, `<= 2 s` timeout with failure cooldown.
   - Never block critical Windows binaries or Session 0; per-app rules exclude `%SystemRoot%` (except user-writable `Tasks`/`Temp`).
4. **Rollback Journal (`WindowsChangePlanner`, `DpapiSecretProtector`):**
   - Write-ahead invariant: record intent + original state (DPAPI `LocalMachine` + HMAC-SHA256) -> flush -> apply -> mark applied. Replay in reverse, idempotently.
   - Tag every owned artifact with `BlockerOwned=<installId>`; verify target ownership before any delete/overwrite/registry/ACL revert (reject symlinks/junction escapes).
   - Best-effort targets (IFEO, NTFS deny ACEs, service DACLs) roll back individually on failure; browser policies, process monitor, proxy, and WFP (`FWPM_SESSION_FLAG_DYNAMIC`) roll back the whole session.
5. **Privacy & Secrets:**
   - Never log break-glass codes, DPAPI keys, or window titles (even with `events.window.title`).
   - Store break-glass recovery codes only as salted hashes; verify time with `TickCount64` + NTP/HTTPS anchor (`TimeProvider` boundary).
