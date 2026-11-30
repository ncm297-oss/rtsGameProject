# BUG-1965: shadow.md's "Shadow-step as built" has three small wording gaps (D41)

| Field | Value |
| --- | --- |
| Severity | S4 (page wording; no data, no test is wrong) |
| Status | fixed |
| Found | 2026-11-28-1607, task D41 (QA's notes, not filed by QA; filed by the Producer at the ACCEPT so they are not lost) |
| System | docs (`docs/factions/shadow.md` "Abilities", "Schema gaps" G12, the AI section) |
| Fixed by | D43 (shadow.md re-read after M8-6, QA PASS on its branch), landed on `main` by D-H12 |

## Repro
Read `docs/factions/shadow.md` "Shadow-step as built" against docs/03 "Implementation (M8-5)" and
`sim/Rts.Sim/Abilities/TeleportSystem.cs`.

## Expected
The page says what the sim does.

## Actual
1. "Where": the others land "at their old offset from the caster". When the caster itself snaps to free ground, the others
   aim at the **cast point** plus their offset, not at the snapped caster (docs/03 "Implementation (M8-5)", known limit 2;
   docs/01 2026-11-28 (c) (1)).
2. The list of blocked spots ("a cliff, a building, a tree or other resource, off the map") leaves out the map's border
   cells and closed pockets.
3. The G12 row and the AI section still say "the AI's cast rules know no teleport"; since M8-5 the computer player skips a
   teleport ability on purpose (`AbilityManager`'s guard). The developer's question 2 on the page.
4. (The developer's question 1, not yet wrong: the Summon Wraiths row's Effect cell would fail `AbilityContentTests` when
   the roster lands: no "own units", no "No effect on buildings", no "Spawn".)

## Notes
All four go with the data task that re-reads G6 / G7 on the page (after the sim's M8-6), which also adds the Wraith row's
load-and-compare pin. docs/01 2026-11-28 (e) (3).
