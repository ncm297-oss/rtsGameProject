# BUG-1988: A tower's shot is read as the Catapult's on its empty release tick (the stone vanishes and the arm throws)

| Field | Value |
| --- | --- |
| Severity | S3 |
| Status | fixed (M8-V1) |
| Found | 2026-11-29-2217, task M6-V36 (QA) |
| System | unit views (BUG-1984's cure: `UnitViews.FiredThisTick`) |
| Fixed by | M8-V1 (`UnitViews.FiredThisTick` through `UnitViews.IsUnitsShot`; view only) |

## Repro
1. `dotnet build RtsGame.sln`, then `& $env:GODOT --headless --path game res://tests/QaM6V36Test.tscn`.
2. Row (T): the second player's Lookout Tower is in building slot 1 (generation 1) and a Catapult is in unit slot 1
   (generation 1). The tower shoots a bait on the tick where the Catapult's windup runs out with its target moved inside its
   minimum range (so the Catapult fires nothing).

## Expected
The brief's QA focus for M6-V36 and BUG-1984's rule: a tower's shot on the same tick as a Catapult's empty windup is not
the Catapult's ("the attacker must be matched, not 'any shot'"). The Catapult is noted `NoShot`, its stone is never hidden,
and its arm is back at rest within 10 ticks.

## Actual
```
(T) tower whirlwind_lookout_tower in building slot 1 gen 1; the Catapult in unit slot 1 gen 1: handles alias True
(T) try 0: Catapult release tick 220 (predicted 220), tower shot on 220; on the release tick the Catapult's own new shots 0,
    the tower's with the Catapult's handle 1; noted Fired, stone hidden on 246 frames, arm last away 81 ticks after the release
QA M6-V36 FAIL: (T) a tower's shot on the Catapult's empty release tick (handles alias True, aliasing shots 1): noted Fired,
    stone hidden on 246 frames, arm last away 81 ticks after the release (want NoShot, 0, < 10)
```
The Catapult throws a stone that never leaves: BUG-1984 itself, in this case.

## Notes
- Cause: `UnitViews.FiredThisTick` compares `ShotEnds.Of(p, k).Attacker == self` and never checks
  `ShotEnds.AttackerIsBuilding`. Unit and building handles are separate stores that both start at generation 1, so a
  building `(i, g)` equals a unit `(i, g)`. The developer's `NoShotArmTest` helpers (`NewShots`, `ShotsInAir`) have the
  same blind spot, so its row (A) cannot see this.
- Likely fix (one condition): `!ShotEnds.Of(p, k).AttackerIsBuilding && ...`. The regression test is already in
  `QaM6V36Test` (T).
- How common it is: it takes a tower whose building slot index and generation equal the Catapult's unit slot and
  generation, firing on that tick. That is easy early in a match (both generations at 1, low slot indices) and rarer later.
  The cost is BUG-1984's look, not state.
- S3, not S2: the criteria name `QaM6V35Test` rows (N), which pass; this is a case the QA focus named, outside them.
  BUG-1984 itself was S3. The fix is one condition, so it is cheap to take in a fix round.

## Fix (M8-V1)
- `UnitViews.FiredThisTick` counts a shot as the unit's only when its attacker is not a building: `UnitViews.IsUnitsShot(ends,
  unit)` is `ends.Live && !ends.AttackerIsBuilding && ends.Attacker == unit`. `NoShotArmTest`'s `NewShots` / `ShotsInAir` use
  the same rule.
- `QaM6V36Test -- --strict` passes: row (T) prints "QA M6-V36 KNOWN BUG-1988 row now passes" (noted NoShot, stone hidden on 0
  frames, arm last away 7 ticks after the release).
- `NoShotArmTest` (K), new: in a match of its own the tower in building slot 1 and the Catapult in unit slot 1, both generation 1
  (handles alias), the tower's shot on the Catapult's empty release tick: noted NoShot, stone hidden on 0 frames, arm at rest 7
  ticks after. Red on the base (noted Fired, stone hidden on 246 frames, arm last away 81 ticks).
