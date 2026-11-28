# BUG-1937: docs/03's `abilities.json` format row still calls the `summon` kind "not supported yet"

| Field | Value |
| --- | --- |
| Severity | S4 |
| Status | fixed (the Producer at the 2026-11-28-0327 ACCEPT, docs fix) |
| Found | 2026-11-28-0327, task M8-5 (QA) |
| System | docs: `docs/03-technical-design.md` "Data format", the `abilities.json` row |
| Fixed by | the Producer, 2026-11-28-0327 ACCEPT: docs/03 `abilities.json` row now reads "`targetGround`, (M4-4b-3a) `selfAura` or (M4-4b-3b) `summon` (`targetUnit`: "not supported yet")" |

## Repro
Read the `abilities.json` row of docs/03's data-format table (M8-5 edited this row to add the teleport shape).

## Expected
The row matches the loader: `kind` is `targetGround`, `selfAura` or `summon` (M4-4b-3b); only `targetUnit` is refused as
"not supported yet" (`DataLimits.PlannedAbilityKindIds` = `targetUnit` alone).

## Actual
The row opens with "`kind` `targetGround` or (M4-4b-3a) `selfAura` (`targetUnit`, `summon`: "not supported yet")", and
the same row later describes "M4-4b-3b: `{kind: spawn, unit, count, lifetime}` on a `summon` ability". The row contradicts
itself. The stale text is older than M8-5, but M8-5 edited the row and left it.

## Notes
A one-word docs fix: drop `summon` from the parenthesis and add "(M4-4b-3b) `summon`" to the supported kinds.
