# BUG-1984: The Catapult's arm throws and its stone vanishes on a windup that fires no shot

| Field | Value |
| --- | --- |
| Severity | S3 |
| Status | open |
| Found | 2026-11-29-0917, task M6-V35 (QA) |
| System | unit views (the machines' swing, `UnitViews.SwingShare` / `PoseSwing` / `NoteGivenUp`) |
| Fixed by | |

## Repro
1. `powershell -File tools/qa/scene-loop.ps1 -Filter QaM6V35Test` (or
   `& $env:GODOT --headless --path game res://tests/QaM6V35Test.tscn -- --strict`), rows (N).
2. A Catapult attacks a held enemy 12 m away. On the windup's last tick the target is moved inside the Catapult's minimum
   range (3 m; data `minRange` 6) or past its range and grace (28 m; `range` 24, `CombatConstants.WindupGrace` 0.5).

```
(N) target inside the minimum range on the release tick (tick 27): shots in the air 0; over the next ~58 ticks the
stone in the bucket hidden on 49 frames, the arm away from rest on 49 frames (up to 56.8 deg)
(N) target past range and grace on the release tick (tick 89): shots in the air 0; over the next ~58 ticks the stone
in the bucket hidden on 51 frames, the arm away from rest on 51 frames (up to 56.8 deg)
```

## Expected
No shot, no throw: the brief (M6-V35 B) hides the stone "from the release until the arm is back at rest", and a windup
that ends with no shot is not a release. The arm should go back to rest (as it does for a swing given up before the
release: criterion 6) and the stone should stay in the bucket.

## Actual
`CombatSystem.Attack` counts the windup down to 0 and then strikes only if the target is still in reach and not too near
(`gap <= range + WindupGrace && !tooNear`); otherwise the unit stands down with its cooldown running, exactly as after a
real release. `NoteGivenUp` only catches a windup cut short (less of the cooldown gone than a windup), so the view takes
this one as a release: the arm swings to the beam, the stone in the bucket disappears, nothing flies, and the arm is
winched back over about 4 s.

## Notes
- Common in play, not a corner case: a melee unit charging a Catapult crosses the 6 m minimum range during the 0.4 s
  windup (3 m/s covers 1.2 m), and a unit walking away at the edge of its 24 m range leaves range and grace.
- A view-only cure is possible: the view already reads each tick's new shots (`ProjectileViews.CollectTick`); a windup
  that reached 0 on a tick with no new projectile from that attacker is a given-up swing (hold the arm at rest, keep the
  stone). No sim or save change needed. The Sapper's throw gesture may share the family (not checked).
- Not a criterion failure as written (criterion 5's second half and criterion 6's list hold); the row prints
  `QA M6-V35 TEST KNOWN BUG-1984 (open)` and fails only with `-- --strict`.
