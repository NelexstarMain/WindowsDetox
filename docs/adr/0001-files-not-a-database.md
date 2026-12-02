# Persistent state lives in files, not a database

All persistent state is small files under `ProgramData`: the service's own state (session, policy, rollback journal, app rules) is
sealed with DPAPI LocalMachine + HMAC-SHA256 and written atomically; each plugin has one `storage.json` with a quota. A database
(SQLite, LiteDB) would add a native dependency to a SYSTEM service and another store to protect, for data that is a few small
documents; tamper detection matters more than queries. Audit of these stores: `docs/audits/2026-11-data-storage-audit.md`.
