# BUG-2014: M8-V1's fix round left a stray formatting change in `UnitViews.Bind` (`_tints =new`)

| Field | Value |
| --- | --- |
| Severity | S4 (readability; the fix commit changed a line it did not need to) |
| Status | fixed |
| Found | 2026-11-30-2120, task M8-V1 (QA re-check, fix round 1) |
| System | view: `game/scripts/UnitViews.cs` |
| Fixed by | M8-V1 fix round 2 (`5cbafa4d`), QA-checked 2026-11-30-2120 |

## Repro
`git diff 9d10b5b7 9e936ef6 -- game/scripts/UnitViews.cs`: the BUG-2010 hunk in `Bind` also turns
`_tints = new StandardMaterial3D?[...]` into `_tints =new StandardMaterial3D?[...]` (line 390).

## Expected
A fix commit changes only the lines its fix needs, in the file's own style (a space after `=`).

## Actual
One line lost its space. Nothing else changes and the build is clean.

## Notes
Restore the space next time the file is touched.

## Fix (M8-V1 fix round 2)
`game/scripts/UnitViews.cs` line 390 reads `_tints = new StandardMaterial3D?[(int)UnitState.Building + 1];` again, the same
as the diff base `891f6426` (the line no longer appears in `git diff 891f6426 -- game/scripts/UnitViews.cs`).

## QA re-check (fix round 2, session 2026-11-30-2120)
VERIFIED. `git show 5cbafa4d -- game/scripts/UnitViews.cs` restores `_tints = new StandardMaterial3D?[...]`;
`git diff 891f6426 HEAD -- game/scripts/UnitViews.cs` no longer touches that line.
