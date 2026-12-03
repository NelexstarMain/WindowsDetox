# Assembly names, plugin ids and plugin entry types are frozen

`Blocker.*` assembly and namespace names, plugin ids and plugin `entryType` values are never renamed, even where they are
inconsistent (`Calendar` folder vs `CalendarPlanner` namespace, `GoalsTasks` vs id `goals`). Installed plugins compile against
the SDK assembly names, `PublicAPI.Shipped.txt` freezes them, and the upgrade path of installed apps identifies plugins by id and
entry type. Cosmetic consistency is not worth breaking installed machines. Enforced by `.claude/rules/06-repo-structure.md`.
