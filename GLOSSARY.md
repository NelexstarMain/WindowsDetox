# WindowsDetox

A distraction blocker for Windows: a SYSTEM service enforces focus **Sessions** and all-day **App rules**, an Avalonia app configures them,
and **Plugins** extend both. System design and threat model: `docs/ARCHITECTURE.md`; later decisions: `docs/adr/`.

## Focus sessions

**Session**:
A timed period in which only the **Allowlist** may run and only allowed domains may load; started by the user, enforced by the **Service**.
_Avoid_: lockdown, focus mode, block period

**Allowlist**:
The apps (by hash, install path or package family name) and domains a **Session** permits; everything else is blocked.
_Avoid_: whitelist, safe list

**All websites**:
A choice on the **Allowlist** of a **Session**: the web filter lets every site through (the domain list is kept but not applied) while app blocking is unchanged.
_Avoid_: web filter off, unrestricted browsing

**Emergency pass**:
A limited, daily-reset pause inside a **Session** during which nothing is blocked; enforcement resumes when it ends.
_Avoid_: pass, break, pause (alone)

**Break-glass code**:
A one-time recovery code shown once at **Session** start that ends the session with full **Rollback**.
_Avoid_: master password, unlock code

**Verified time**:
Elapsed time from monotonic checkpoints anchored by network time consensus; the only time decisions use.
_Avoid_: system time, clock (for decisions)

## Rules outside sessions

**App rule**:
A per-app rule outside **Sessions**: a **Scheduled block** and/or a **Time pool**, ordered by its **Precedence**.
_Avoid_: app limit (in code), restriction

**Scheduled block**:
Weekly time ranges during which an **App rule**'s app (or a **Website rule**'s domain) is blocked.
_Avoid_: schedule (alone), blackout

**Time pool**:
The foreground usage time an **App rule** allows per day, per weekday or per week; used up means blocked.
_Avoid_: budget (in UI text), quota

**Precedence**:
The order of an **App rule**'s three kinds (session, scheduled block, time pool); the first kind that applies decides.
_Avoid_: priority

**Website rule**:
A **Scheduled block** for one domain outside **Sessions**, enforced through browser policies.
_Avoid_: site limit, URL rule

## Enforcement

**Block screen**:
The stub window shown in the user's session when a process is blocked; a compact corner card that expands on click.
_Avoid_: stub (in UI text), overlay, popup

**Block notice**:
The setting that turns the **Block screen** on or off; blocking itself is unchanged.

**Critical set**:
Processes that are never terminated (Session 0, Windows essentials, UAC, Blocker's own).
_Avoid_: protected processes, system processes (loosely)

**Process admission**:
What both enforcers do to judge a started process: resolve its image, package and hash, describe it, show the **Block screen**.

**Reconcile pass**:
A periodic sweep over running processes that blocks what the process events missed.

**Rollback journal**:
Write-ahead record of every system change a **Session** makes (IFEO, DACLs, ACLs, browser policies), replayed in reverse to undo them.
_Avoid_: undo log, history

**Rollback**:
Undoing a **Session**'s system changes through the **Rollback journal** (and the ownership-marker sweep when it is damaged).

## Processes

**Service**:
`Blocker.Service`, the SYSTEM process that alone decides and enforces.
_Avoid_: daemon, backend, server

**Watchdog**:
`Blocker.Watchdog`, the SYSTEM service that restarts the **Service** and is restarted by it (mutual supervision).

**Agent**:
`Blocker.UI --agent` in the user's session: reports the foreground app and idle state, shows toasts; never decides.
_Avoid_: client, tray app

**Plugin host**:
`Blocker.PluginHost`, the restricted (low integrity) process that compiles, tests and runs **Plugins**.

**Platform head**:
The project that runs the shared UI shell (`Blocker.UI.Shell`) on one OS: `Blocker.UI` on Windows, `Blocker.App.macOS`, `Blocker.App.Android`, `Blocker.App.iOS`; it picks the lifetime and the engine connection, nothing else.
_Avoid_: port (for a project), client app, flavour

**Protection degraded**:
The state in which a platform cannot enforce part of a rule (permission revoked, extension unsigned); the engine still decides and the shell says what is missing.
_Avoid_: partial mode, fallback

## Plugins

**Plugin**:
A ZIP of C# sources and `plugin.json`, compiled by the **Plugin host** against the SDK; may only tighten, never allow.
_Avoid_: extension, add-on, module (for plugins)

**Bundled plugin**:
A **Plugin** shipped with the app (`plugins/`): Calendar, Forest, Insights, Goals.

**Capability**:
A permission a **Plugin** declares in `plugin.json`; the API-policy analysis refuses code that needs more.

**UiNode tree**:
The declarative, serializable UI a **Plugin** returns; validated and drawn by the host, never by plugin code.
_Avoid_: view, XAML (for plugins)

**Widget**:
A small **UiNode tree** a **Plugin** contributes to the session dashboard.
_Avoid_: tile, card (for the contribution)

**Forest keeper**:
The character who lives in the Forest **Bundled plugin**'s scene from the first start and works, rests and sleeps by local time.
_Avoid_: player, avatar, NPC

**Creature**:
The **Forest keeper** or an animal of the Forest scene: simulated in memory, never stored, standing only on free tiles.
_Avoid_: entity, mob, sprite

**Plugin storage**:
A **Plugin**'s private key/value store with a quota; `VersionedJsonDocument` keeps one versioned JSON document in it.
