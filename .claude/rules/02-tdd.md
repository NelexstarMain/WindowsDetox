# Pragmatic TDD & Verification

1. **Tests first, then code (Red-first):** Always write a reproducing failing test first for new logic, algorithms, state machines, and bug fixes before implementing production code.
2. **Match repo tooling:** Detect the existing test stack (e.g., `xUnit`, `bUnit`, `pytest`, `vitest`, `cargo/go test`, engine tests) before creating tests; default new .NET libraries to `xUnit`.
3. **Verify after final edit:** Run the relevant test or build command (`dotnet test`, `pytest`, `npm test`, `cargo test`, etc.) after modifying production code.
4. **Test through the interface:** assert what a caller of the module observes, never its private helpers or call order, so the inside can be rewritten without touching the tests.
5. **Zero fabricated results:** Never claim tests or builds pass without observing their actual output after the last code edit.
