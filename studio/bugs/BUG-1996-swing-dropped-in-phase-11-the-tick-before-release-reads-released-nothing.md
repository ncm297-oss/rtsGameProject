# BUG-1996: A windup dropped in phase 11 the tick before its release reads ReleasedNothing, not GivenUp

| Field | Value |
| --- | --- |
| Severity | S2 |
| Status | fixed |
| Found | 2026-11-30-0427, task M6-S18 |
| System | combat (`CombatSystem.DropSwing`, `UnitStore.LastSwing`, Request 61) |
| Fixed by | M6-S18 fix round 1 (`0d9a03c6`): `CombatSystem.DropSwing(u, i, counted)`, `DropDeadReferences` passes `counted: true`. `SwingEndTests.GivenUp_WhenAShotLandingInPhase11_KillsTheTarget_TheTickBeforeTheRelease`, `GivenUp_WhenADefeatCollapsesTheTargetBuilding_TheTickBeforeTheRelease`, `QA/SwingEndQaTests` (2 rows), `QA/SwingEndRecheckQaTests` (4 rows; 3 red with the fix off). Producer, 2026-11-30-2120 ACCEPT |

## Repro
1. `dotnet test sim/Rts.Sim.Tests --filter "FullyQualifiedName~QA.SwingEndQaTests"`
2. `ATargetKilledInPhase11_TheTickBeforeTheRelease_ReadsGivenUp`: a Crossbowman (windup 9 ticks) mid-windup with 2 ticks
   left between ticks; on the next tick phase 10 counts it down to 1, and another player-0 unit's blow kills its target in
   phase 11 of that tick. `DropDeadReferences` -> `Disengage` -> `DropSwing` sees `WindupTicks == 1` and writes
   `ReleasedNothing`.
3. `InABrawl_TheSimsSwingEnd_IsWhatTheViewNotes_EveryTick`: the developer's brawl shape with no Stops, 700 ticks, every tick
   compared to the view's own rule (`UnitViews.NoteSwing`): 2 of 13 given-up swings read `ReleasedNothing` (tick 235 slot
   1, tick 271 slot 7, both "windup dropped 8 of 9 ticks in"). All 452 release ticks agree.

## Expected
The brief (item C): "given up (the windup ended before its release tick: target lost ...)". docs/03 "For the view track
(M6-S18)": "`GivenUp` on the tick the windup is dropped (... 10 for a target gone), when that tick is before `T + W`; a drop
on tick `T + W` itself reads `ReleasedNothing`". Here the drop is on tick `T + W - 1`, so `GivenUp`. The view's live note
(docs/04 M6-V36; `UnitViews.NoteSwing`: a windup at 0 with less than a windup of the cooldown gone) also says given up, so
the view track replacing its note with `LastSwing` next session would draw a no-shot (stone kept, arm eased back from the
beam) where today it puts the arm back at rest at once.

## Actual
```
after the kill tick: windup 0, cooldown 36 of 44 (gone 8 < windup 9), LastSwing ReleasedNothing
```

## Notes
`DropSwing` decides by `WindupTicks == 1`, which means "this is the release tick" only before phase 10 has counted the tick
(phases 1 and 7, and phase 10's own `Disengage` / `Blind` paths). `DropDeadReferences` runs in phase 11 (and after a
defeated seat's collapse in phase 11b), after phase 10's decrement, where 1 means one tick still to run. A few-line fix:
let the caller say whether this tick's phase 10 has already run for the unit (or compare against the tick count), e.g. a
`DropSwing(u, i, afterPhase10)` used by `DropDeadReferences`. docs/03 Question 4's wording ("a target killed in the tick
before and seen gone in phase 7 or 10 of the release tick") assumes the drop waits for the next tick, which it does not for
a unit killed by a blow or a shot in phase 11. QA focus (4) names this case ("a target that dies on the release tick").

## Re-confirmed (2026-11-30-2120, resumed QA of M6-S18)
Reproduced on the branch head 6818ce8a (`dotnet build RtsGame.sln --no-incremental` 0/0, then the two rows above by name):
both red with the output quoted above, unchanged (brawl: checked 268, given-up notes 13, release ticks 452, wrong 2). The test
rows were read against the code and docs/03 and are right: the direct row's crossbow is at windup 2 between ticks, so the
kill tick is `T + W - 1`. Every phase-11 death goes through the same path, so the case covers three routes:
`CombatSystem.Resolve`'s melee hits and its projectiles that land (CombatSystem.cs:288, `DropDeadReferences`), and a defeated
seat's collapse in phase 11b (World.Defeat.cs:89). Deaths in phases 1-10 are dropped in phase 7 (CombatSystem.cs:53) or at the
top of phase 10 (CombatSystem.cs:197) before the decrement, and read correctly. The Producer's ruling (S2, one fix round)
stands: `DropSwing` must know whether this tick's phase 10 has already counted the unit, and docs/03 Question 4 is corrected
in the same round. The fix should keep both rows in `sim/Rts.Sim.Tests/QA/SwingEndQaTests.cs` unedited and turn them green.

## Fix (fix round 1, M6-S18)
`CombatSystem.DropSwing(u, i, counted)` / `Disengage(u, i, counted)`: `counted` says this tick's phase 10 has already counted
the windup down; then the drop is always `GivenUp` (one tick left after phase 10 means the release is next tick). Only
`DropDeadReferences` passes `counted: true`, and both its callers (phase 11 after `Resolve`'s hits and landings, phase 11b
after a collapse) run after phase 10; every other drop (phases 1, 7, 10) keeps the old rule. A windup still running in phase
11 was necessarily counted by phase 10 (phase 10 decrements every windup it does not drop). No new state, nothing saved or
hashed; `LastSwing` is saved, not hashed, so no golden hash or end tick moved.
- Rows: QA's two `SwingEndQaTests` rows green unedited (brawl: checked 268, given-up 13, release ticks 452, wrong 0); added
  `SwingEndTests.GivenUp_WhenAShotLandingInPhase11_KillsTheTarget_TheTickBeforeTheRelease` (the landing route) and
  `GivenUp_WhenADefeatCollapsesTheTargetBuilding_TheTickBeforeTheRelease` (the 11b collapse route), both red with the fix
  switched off (LastSwing `ReleasedNothing`), green with it.
- `SwingEndTests.ARecordedBrawl_...` then never saw `ReleasedNothing` (its only ones were this bug's), so it now also sends
  a Stop to a unit two ticks from its release (applies on the release tick); its Stops go to the loaded twin too (the new
  Stops after tick 300 exposed that the twin never got them). All four values seen; assertions unchanged.
- docs/03 "Implementation (M6-S18)" C, "For the view track (M6-S18)" and Question 4 corrected.

## QA re-check (2026-11-30-2120, fix round 1, head 0d9a03c6)
Verified fixed. QA's two `SwingEndQaTests` rows are green and unedited (brawl: checked 268, given-up 13, release ticks 452,
wrong 0), as are the developer's two new rows. Read against the code: every write of `WindupTicks` goes through `DropSwing`,
phase 10's start and countdown, or `Free`. Every `Disengage` / `ClearForOrder` / `Engage` / `StartAttack` caller runs in
phases 1-10, before the countdown (orders 1, production 3, economy 4, abilities and teleport 6, acquire 7, attack 10). Phase
10 visits every live unit with a target and either drops or counts its windup, so a windup alive in phase 11 or 11b
releases on a later tick, whether it started this tick or earlier. New rows in `sim/Rts.Sim.Tests/QA/SwingEndRecheckQaTests.cs`:
a windup started and dropped in one tick; a phase-11 drop and a phase-11b drop in one tick; five seeded brawls with Stops
and re-orders against the view's note (11 phase-11 drops, 0 wrong); a save at every tick round two phase-11 drops (71 twins,
`Stress`). With `counted` forced off, 3 of the 4 are red; the "started this tick" row stays green by construction, because
no shipped windup is under 6 ticks. The developer's brawl-row change is honest: `Enqueue` stamps `TickNumber + 1`, so the
Stop sent at `WindupTicks == 2` applies in phase 1 of the release tick, a documented `ReleasedNothing` route. Routing the
post-save Stops to the twin makes the row stronger.
