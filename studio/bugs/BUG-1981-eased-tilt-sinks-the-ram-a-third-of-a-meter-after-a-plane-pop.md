# BUG-1981: While the eased tilt lags after a pop of the rule's plane, the Ram sinks up to 0.33 m into the ramp

| Field | Value |
| --- | --- |
| Severity | S3 |
| Status | fixed |
| Found | 2026-11-28-2357, task M6-VH11 (QA) |
| System | unit views (rigid model slope tilt, `UnitViews.EaseTilt`) |
| Fixed by | M6-V35: `UnitViews.EaseTiltClear` lifts the eased drawing clear of its contact corners and overhang points while it lags; `QaM6VH11Test` (D) now draws with it |

## Repro
1. `& $env:GODOT --headless --path game res://tests/QaM6VH11Test.tscn`, rows (D): the drive sweep of `QaM6V34Test` (J)
   (every ramp of the seed-1 map, 24 facings x 5 offsets + 10 crossings, data speed) with the view's own `RulePlane` and
   `EaseTilt`, and every mesh vertex of the eased drawing measured against the ground joined to the centre on each frame
   where the shown tilt is not the rule's plane.

## Expected
The (S) sweep's bound for what the player sees: no vertex deeper than 0.20 m (criterion 5; the rule's own drawing meets
it on the (S) placements: Ram 0.092 m).

## Actual
60 fps, game speed 1:
```
(D) whirlwind_battering_ram 60 fps x speed 1: 917505 frames, 0 at 1.5 deg or more; frame-to-frame worst 1.200 deg ...;
shown up at most 18.29 deg off the rule's plane ..., longest over 2 deg 0.383 s of game time at (160.65, 65.65) facing 45;
11241 lagging frames: eased sink at most 0.325 m, at most 0.325 m deeper than the rule's own drawing at (162.74, 78.26)
facing 135 (eased 0.325, rule 0.000, lag 18.3 deg); 344 lagging frames sink over 0.20 m (the rule's drawing 1), the
longest run 0.183 s
(D) malazan_catapult 60 fps x speed 1: ... eased sink at most 0.199 m, at most 0.122 m deeper than the rule's own drawing
at (155.76, 78.15) facing 120 (eased 0.141, rule 0.019, lag 5.4 deg); 0 lagging frames sink over 0.20 m
```
At 144 fps the Ram reaches 0.329 m (803 frames over 0.20 m); at 30 fps 0.284 m. The drawn up stays more than 2 degrees
off the plane for up to 0.38 s of game time. The developer's report and docs/04 name the lag (up to 24 degrees, a third of
a second) but not what it does to the sinking; docs/04's "no part sinks more than 0.10 m" holds only for a machine at rest
or one whose tilt has caught up.

## Notes
- Not a criterion failure: criterion 2's bound (under 1.5 degrees a frame) holds, and criterion 5 is stated over the (S)
  sweep's still placements. It is what the easing trades: where the rule's plane jumps 18 degrees (a corner's line
  passing a wall cell's vertex, BUG-1956's cause, which still happens 2,843 times in the still picture), the drawing
  glides and the Ram's nose or tail goes through the ramp for up to 0.18 s.
- Ideas: ease the lift faster than the tilt (lift the eased plane clear of the contact corners each frame), or ease only
  the part of a change that the rule makes in one frame (a pop) and follow smooth changes at once.

## Fix (M6-V35, developer)
While the drawn tilt is still on its way to the rule's plane, its lift is raised (never lowered) so that no corner of the
contact rectangle and no overhang point is under the ground as reached from the centre (`UnitViews.ClearLift`); only the
lift changes, so the tilt's turn a frame is unchanged. `QaM6VH11Test` (D) now draws each frame with `EaseTiltClear` (what
`Sync` draws). 60 fps x speed 1, every ramp of the seed-1 map:
- Ram: the eased drawing at most **0.098 m deeper than the rule's own drawing** of the same frame (was 0.325); counted
  whole, at most 0.212 m, at frames where the rule's own plane already sinks up to 0.238 m (BUG-1982's, off the (S) grid);
  1 lagging frame over 0.20 m (the rule's drawing: 1), the longest run 0.017 s (was 344 frames, 0.183 s).
- Catapult: at most 0.047 m deeper than the rule's drawing (was 0.122), 0.199 m whole, 0 frames over 0.20 m.
- Frame-to-frame worst still 1.200 degrees (0 frames at 1.5 or more).
