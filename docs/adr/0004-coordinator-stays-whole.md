# EnforcementCoordinator is not split further

The session coordinator keeps lifecycle, process pipeline and rollback in one class (partial files). The per-process decision
is already its own module (`runtime.Decision`, `EnforcementPolicy`), and the shared process plumbing moved to `ProcessAdmission`;
what remains in `DecideAsync` ties the process tree, the session phase and plugin interceptors together, so a further split would
move complexity across a seam without concentrating it, next to the journal's ordering invariants.
