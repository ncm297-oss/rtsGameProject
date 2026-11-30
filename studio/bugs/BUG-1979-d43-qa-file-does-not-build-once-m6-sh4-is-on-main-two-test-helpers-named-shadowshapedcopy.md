# BUG-1979: Merged after M6-SH4, D43's QA file does not build: two test helpers are named `ShadowShapedCopy`

| Field | Value |
| --- | --- |
| Severity | S2 (a red build on `main` if the data branch were merged as it is; blocks D43's merge only) |
| Status | fixed |
| Found | 2026-11-29-0917, the Producer's merged build at the ACCEPT (sim `b19d14af` + view `93518738` + data `76cf2f00`) |
| System | test helpers (`sim/Rts.Sim.Tests/Data/ShadowShapedCopy.cs`, `sim/Rts.Sim.Tests/Content/ShadowShapedCopy.cs`) |
| Fixed by | D-H12: the data track's helper renamed to `ShadowRosterCopy` (`sim/Rts.Sim.Tests/Content/ShadowRosterCopy.cs`, namespace `Rts.Sim.Tests.Content`) in every file of `Content/` and `QA/Content/` and in shadow.md; the sim's `Data/ShadowShapedCopy.cs` untouched |

## Repro
1. A clone of `studio/2026-11-29-0917-sim`; merge `origin/studio/2026-11-29-0917-view`, then
   `origin/studio/2026-11-29-0917-data` (only `studio/bugs/README.md` and `studio/qa/coverage.md` conflict: union).
2. `dotnet build RtsGame.sln --no-incremental`.

## Expected
0 errors, as on each branch alone.

## Actual
9 errors, all in `sim/Rts.Sim.Tests/QA/Content/D43QaTests.cs` (lines 44, 58, 72, 74, 77, 83, 85, 90, 108):
`error CS0117: 'ShadowShapedCopy' does not contain a definition for 'Load'` (and `Sorcerer`, `Faction`, `Scope`, `AddTo`).

## Notes
- Cause: M6-SH4 F added `Rts.Sim.Tests.ShadowShapedCopy` (`Data/ShadowShapedCopy.cs`, the sim's copy with a teleport and a
  stand-still stealth); D43 added `Rts.Sim.Tests.Content.ShadowShapedCopy` (`Content/ShadowShapedCopy.cs`, the copy with the
  Wraith's row). Files in namespace `Rts.Sim.Tests.Content` find their own. `D43QaTests.cs` is in `Rts.Sim.Tests.QA.Content`
  and reaches the data's helper through `using Rts.Sim.Tests.Content;` at the top of the file; C# looks in the enclosing
  namespace `Rts.Sim.Tests` before a file-level using, so it binds to the sim's helper. Git sees no conflict (two paths).
- Neither builder's fault: the PLAN gave both tracks a "Shadow-shaped copy" helper in one test assembly and named neither
  type (rule 90 in the handoff).
- **The cure (the data track's, its next task's first item):** on a branch that holds `main` after M6-SH4, rename the data
  track's helper (type and file, for example `ShadowRosterCopy`) in `Content/` and `QA/Content/`, so no file depends on
  which namespace is nearer. Rehearsed by the Producer on scratch clone `prod0917-accept` with the smallest change that
  builds (one alias line after the namespace line of `D43QaTests.cs`,
  `using ShadowShapedCopy = Rts.Sim.Tests.Content.ShadowShapedCopy;`): build 0 errors / 0 warnings; the default loop's
  figures are in the session log. The rename is asked for rather than the alias because the next file to use either
  helper would trip the same way.
- **Producer, 2026-11-29-2217 PLAN:** re-checked on a scratch clone of `main` (`c4cb1cc3`) with D43's twelve non-studio files laid over it (`git restore --source=76cf2f00`; none of the twelve changed on `main` since the branch was cut): the same 9 errors. With the helper's type and file renamed `ShadowRosterCopy` in the seven files under `Content/` and `QA/Content/` that name it: `dotnet build RtsGame.sln --no-incremental` 0 errors / 0 warnings. The cure is item B of D-H12 (this session, a fresh branch from `main`; the old branch is kept, not resumed).
