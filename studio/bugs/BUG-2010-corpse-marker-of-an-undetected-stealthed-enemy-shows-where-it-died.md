# BUG-2010: An undetected Stealthed enemy killed in a seen cell leaves a corpse marker the player never saw it make

| Field | Value |
| --- | --- |
| Severity | S2 (M8-V1 QA focus (2): "nothing of an undetected hidden enemy leaks (... a death marker when it dies unseen)"; the Producer ruled a leak with a few-line fix a FAIL) |
| Status | fixed (M8-V1 fix round 1, QA-checked 2026-11-30-2120) |
| Found | 2026-11-30-0427, task M8-V1 (QA) |
| System | view: `game/scripts/CombatViews.cs` `CollectDeaths` / `ShowMarker` (death markers), with the fog's hide rule |
| Fixed by | M8-V1 fix round 1 (`9e936ef6`) |

## Repro
`game/tests/QaM8V1Test.tscn` row (D) (prints `KNOWN BUG-2010`; fails with `-- --strict`):
1. Stealth test data (`M8TestData.Stealth`), a 3-player team match with fog. An enemy Heavy Infantry stands still in a
   cell the local player sees (its Laborer 7 m off: no detector, past the proximity distance) until it is Stealthed and
   undetected: `IsStealthed` true, `IsDetectedBy(0)` false, not drawn.
2. Its HP is held at 1; an own Catapult attacks a seen enemy Laborer 1 m from it. The splash kills the hidden Heavy.
3. `& $env:GODOT --headless --path game res://tests/QaM8V1Test.tscn -- --strict`

## Expected
Nothing of an undetected Stealthed enemy is shown, and that includes its death: the player never saw the unit, so a
corpse disc in the enemy's colour, the size of its type, should not appear where it stood (or the Producer rules that a
corpse is fair to show; then this is wontfix and the row's `--strict` check is dropped).

## Actual
```
(D) KNOWN BUG-2010 an undetected Stealthed enemy killed by splash on tick 1036 in a seen cell (drawn before it died: False): its corpse marker shown 1, held back 0
QA M8V1 TEST FAIL: (D) BUG-2010: the corpse marker of an undetected Stealthed enemy shows (1)
```
The unit was never drawn (`drawn before it died: False`), yet its marker is active and not held back the frame after.

## Notes
The marker rule (M4-V4) holds back a death whose point the local player does not see, and shows it once the point is in
sight; it never asks whether the dead unit itself was shown. A Stealthed enemy dies in a seen cell, so its marker shows
at once. A fix of a few lines: in `CombatViews.CollectDeaths` (it runs on the runner's tick hook, before the views' next
sync), drop the marker of a unit death whose point is in sight but whose unit was not drawn at the last sync
(`UnitViews.IsShown(victim.Index)` is still the last frame's answer then; mind the fog's own `UnitShown` mask, which may
already be refreshed for the new tick by another tick hook). Deaths in the fog keep M4-V4's hold-back. A Catapult's wreck
is a death marker too and takes the same rule. (Check the vision-blocking zones too: a unit the zone rule hides may also die in a seen cell.)

## Re-confirmed (2026-11-30-2120, resumed QA)
At `0955f94a`, `QaM8V1Test -- --strict` (headless, Godot 4.7.2 console, PID 19144): row (D) checks before the kill
that the enemy is Stealthed, `!IsDetectedBy(0)` and `!UnitViews.IsShown`, then:
```
(D) KNOWN BUG-2010 an undetected Stealthed enemy killed by splash on tick 912 in a seen cell (drawn before it died: False): its corpse marker shown 1, held back 0
QA M8V1 TEST FAIL: (D) BUG-2010: the corpse marker of an undetected Stealthed enemy shows (1)
```
Producer ruling for the fix round (not "fair", wontfix rejected): nothing of an undetected hidden enemy is shown,
including its death. No corpse marker and no wreck for a unit that was not drawn when it died in a seen cell. Deaths in
the fog keep M4-V4's hold-back. Units hidden by vision-blocking zones take the same rule. `QaM8V1Test -- --strict` row
(D) must be green. The re-check will also confirm that a unit the player did see keeps its marker: a detected hidden
enemy, a Revealed one, and an own hidden unit.

## Fix (M8-V1 fix round 1)
`UnitViews` keeps, per slot, the generation of the live unit the fog's hide rule hid at its last sync (cleared when the
unit is drawn, kept after it dies until the slot holds another unit): `UnitViews.HidAtLastLook(handle)`. Before the marker
pool takes a tick's deaths, `CombatViews.CollectDeaths` drops a unit death whose unit that answer says was hidden and
whose point the local player sees (`KeptDeaths`; counted in `CombatViews.UnseenDeaths`): no corpse, no wreck. The answer
is by generation, so it does not depend on whether the views synced before or after the death was read. A death in the
fog is kept and held back as M4-V4 has it; a unit that was drawn (detected, Revealed, own or allied hidden) keeps its
marker. Units hidden by a vision-blocking zone take the same rule (the zone rule is in the fog's hide rule).
Regression: `QaM8V1Test -- --strict` row (D) now `corpse marker shown 0, held back 0`, QA M8V1 TEST PASS (it printed
KNOWN BUG-2010 and failed before). `StealthViewTest` row (K): an undetected Stealthed Heavy, an undetected Stealthed
Catapult (no wreck) and an enemy Laborer a Sandstorm hides (centre inside the storm, cell outside) killed in seen cells
leave nothing (`unseen deaths +1` each); a detected Stealthed Heavy, a Revealed Crossbowman and an own hidden Catapult
leave their corpse / wreck (`+0`).

## QA re-check (2026-11-30-2120, fix round 1): verified, one hole filed as BUG-2012
At `9e936ef6` (plus QA's new rows), `QaM8V1Test -- --strict` headless (PIDs 70180, 76772):
```
(D)  an undetected Stealthed enemy killed by splash on tick 912 in a seen cell (drawn before it died: False): its corpse marker shown 0, held back 0
(A) ally-detected: before the kill Stealthed True, detected True, drawn True; died on tick 971 (drawn the frame before True): corpse shown 1, held back 0, unseen deaths +0
(R) detected, then hidden again: before the kill Stealthed True, detected False, drawn False; died on tick 1026 (drawn the frame before False): corpse shown 0, held back 0, unseen deaths +1
```
`StealthViewTest` (K), run by QA (windowed, PID 74032): Undetected, UndetectedMachine and InStorm `shown 0, held back 0,
new wrecks 0, unseen deaths +1`. Detected and Revealed `shown 1`. OwnHidden `shown 1, wreck 1`. So a unit the player
did see (detected, by an ally too, Revealed, own hidden) keeps its marker. QA's row (D) is now checked always, not only
under `--strict`. Not covered: the first frame after a load. `QaM8V1Test` (G) shows a corpse when the death falls on a tick
the runner runs before the unit views' first sync. Filed as BUG-2012. Status: fixed for this repro; BUG-2012 tracks the hole.
