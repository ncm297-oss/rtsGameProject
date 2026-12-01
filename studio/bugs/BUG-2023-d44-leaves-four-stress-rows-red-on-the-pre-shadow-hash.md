# BUG-2023: With the Shadow roster in the data, four content Stress rows fail their pre-Shadow hash guard

| Field | Value |
| --- | --- |
| Severity | S3 (tests only: no game rule, data byte or default-loop row is wrong; but it leaves `main`'s Stress category red, so it holds D44's landing) |
| Status | fixed |
| Found | 2026-11-30-2120, task D44 (the Producer at the ACCEPT, on the three-way merged scratch clone `prod2120-accept`: sim `6ed63557` + view `778e88a0` + data `9b0cb670`) |
| System | content tests (`sim/Rts.Sim.Tests/QA/Content/`, the data track's folder) |
| Fixed by | D44-L `94fb1c61` (data track): the three call sites now `ShadowShippedOff.TeblorOpeningBeforeDraw`; the repro command itself is the regression (verified by QA 2026-12-01-0345, see below) |

## Repro
On a tree with the data branch `studio/2026-11-30-0427-data` merged (alone or with the sim and view branches):

`dotnet test sim/Rts.Sim.Tests -c Release --filter "FullyQualifiedName~D33TeblorRowQaStressTests|FullyQualifiedName~D34OrderQaStressTests"`

## Expected
8 rows green (as on `main` at `891f6426`). D44's criterion 12: every Stress class under `Content/` and
`QA/Content/` that reads the shipped data is run by name in Release and is green, or cannot move.

## Actual
`Failed: 4, Passed: 4, Total: 8` (1 m 21 s). Red:

- `D34OrderQaStressTests.QaOrders_Row_Report`
- `D33TeblorRowQaStressTests.TeblorRow_Report(which: "shipped", difficulty: "Normal" / "Hard" / "Easy")`

each on the guard `Assert.Equal(D33QaTests.D33Hash / D34QaTests.D34Hash, data.ContentHash())`:
`Expected: 3570945771094502405, Actual: 3258544659728985986`. The three `which: "main"` rows are green
(D44 added `ShadowShippedOff.Remove(dir)` to `D33QaTests`' data).

## Notes
- Cause: D44 moved every default-loop caller of `Draw.DrawScenes.TeblorOpeningBeforeDraw(...)` to
  `ShadowShippedOff.TeblorOpeningBeforeDraw(...)` (`Content/D34HashMoveTests`, `QA/Content/D33QaTests`,
  `D34QaTests`), so the record of pre-Shadow data strips the Shadow first. Three call sites in two Stress
  classes were missed: `D33TeblorRowQaStressTests.cs` line 93 and `D34OrderQaStressTests.cs` line 164 (two
  calls on that line: the `"S"` and the `"M"` variants).
- Why nobody saw it: the data QA listed both classes as "cannot move: seats no Shadow" (true, but they pin
  a hash of the shipped data) and did not run them; the sim QA saw 7 red on the sim branch with only the
  roster's data laid over and handed them to the data track; the data branch's own edits cure 3 of the 7.
- Fix (the data track, tests only): the three call sites; then the command above green, and a grep of
  `Content/` and `QA/Content/` for any other `DrawScenes.TeblorOpeningBeforeDraw` or `ContentHash()` guard
  in a Stress or Soak class, each run by name in Release.
- Producer ruling (2026-11-30-2120 ACCEPT): D44 is not accepted with this open; the roster stays on its
  branch until the fix (the D43 precedent). Nothing else was found wrong with D44.

## Fix verified (QA 2026-12-01-0345, D44-L, head 94fb1c61)
- The repro command in Release: `Failed: 0, Passed: 8, Total: 8` (4 m 28 s). `Content/TeblorLandedShareReportTests` by name: 2 / 2.
- The whole Stress category in Release on the branch: 1,182 passed / 0 failed / 9 skipped of 1,191 (2 h 13 m, beside the default loop).
- `grep -rn "DrawScenes.TeblorOpeningBeforeDraw" sim/Rts.Sim.Tests/Content sim/Rts.Sim.Tests/QA/Content`: only the `<see cref>` comment in `Content/ShadowShippedOff.cs`.
- QA's own grep of Stress/Soak classes in both folders for `ContentHash()` / `D33Hash` / `D34Hash` / `MainHash` / `DrawScenes.`: the same 13 classes as shadow.md "Landing (D44-L)"; the three that assert are the three marked so.
