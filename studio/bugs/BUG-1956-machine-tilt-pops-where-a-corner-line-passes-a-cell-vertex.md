# BUG-1956: A machine's tilt pops 3-7 degrees in one 1 cm step where a footprint corner's line passes a cell's vertex

| Field | Value |
| --- | --- |
| Severity | S3 |
| Status | fixed |
| Found | 2026-11-28-1607, task M6-V34 (QA) |
| System | unit views (rigid model slope tilt, `UnitViews.ReachedHeight`) |
| Fixed by | M6-VH11 (view track) |

## Repro
1. `& $env:GODOT --headless --path game res://tests/QaM6V34Test.tscn`, row (J): every ramp of the seed-1 map, the machine
   moved 1 cm a step across and along it at four facings, and driven along its own facing every 15 degrees through each
   ramp at five offsets; the tilt (the plane's normal from `UnitViews.GroundPlane`) compared step to step.
2. Read the `(J)` lines (`KNOWN BUG-1956 (open)`).

Smallest case (Ram footprint, facing 45 degrees, seed 1):
`GroundPlane` at sim (166.300, 63.000) gives slopes (-0.099, -0.053), a 6.4 degree tilt; at (166.310, 63.000) it gives
exactly 0. The corner that changes is at (165.85, 64.48) in ramp cell (82, 32), whose ground is 0.289 m over the centre's:
from (166.300, 63.000) it reads 0.289 (joined), from (166.310, 63.000) it reads 0.000 (a wall).

## Expected
docs/03 "Implementation (M6-V34)" and docs/04 say the near-side rule "never jumps (the near side's height at the crossing is
where the corner was when it reached the wall)"; criterion 8 measures frame-to-frame change; the QA focus asks whether it
ever flips or jitters. A machine moving 1 cm should change its tilt by about 0.1 degree at most (a corner rising 6 mm on a
0.6 slope over a 2.7 m footprint).

## Actual
```
(J) malazan_catapult: ... the largest change of tilt 3.040 deg in 1 cm at (199.74, 139.00) facing 135 deg off up, across the ramp
(J) malazan_catapult driving along its facing over every ramp, every 15 deg, 1 cm a step: 3542789 steps, 1132 of them change the tilt by 1 deg or more; the largest 5.508 deg at (181.28, 96.01) driving at 210 deg (ramp up at -90)
(J) whirlwind_battering_ram: ... the largest change of tilt 6.400 deg in 1 cm at (166.30, 63.00) facing 45 deg off up, across the ramp
(J) whirlwind_battering_ram driving along its facing over every ramp, every 15 deg, 1 cm a step: 3542789 steps, 2230 of them change the tilt by 1 deg or more; the largest 7.057 deg at (155.22, 77.51) driving at 60 deg (ramp up at 0)
```
A Ram drives 4 cm a frame at game speed 1, so each of these is a visible one-frame twitch of up to 7 degrees near a ramp's
foot or top corners. No flip (never past the steepest ramp, never upside down) and turning on the spot is smooth (at most
0.3 degrees a 1-degree turn). The developer's drive (straight up a ramp's middle) never crossed such a point (0.60 deg).

## Notes
- Cause: `ReachedHeight` walks the cells on the straight line from the centre to the corner and stops at the first edge
  whose two cells don't meet. When the line passes close to a cell vertex the walk takes either the x edge first (through
  one side cell) or the y edge first (through the other); if one of those cells is a wall cell (a ramp's flank, or the
  plateau beside the ramp's top) and the other is joined, a 1 cm move flips the corner's reading between the far ground
  (0.289 m here) and the wall's near side (0). `TerrainHeight.MaxUnder`'s `Joined` walk has the same order dependence, but
  there it only picks a disc's highest rim sample.
- Fix ideas: near a vertex (the x and y crossings within some small distance) try both orders and take the joined one (or
  the lower reading); or count the corner as joined when either L-shaped path to it is joined.
- docs/03 and docs/04's "never jumps" lines need correcting with the fix.
- `QaM6V34Test` (J) prints `KNOWN BUG-1956 (open)` and fails only at 10 degrees (a flip); when fixed, the 1-degree line
  becomes the check.

## Fix (M6-VH11)
The drawn tilt is eased toward the rule's plane (`UnitViews.EaseTilt`: its up turns at most 72 degrees, its lift 2 m, a second of game time; exact on a unit's first shown frame and once it stands still). The rule itself still pops at a wall cell's vertex (measured, docs/03 "Implementation (M6-VH11)"). `QaM6V34Test` (J): the shown tilt at most 1.200 degrees a 1 / 60 s frame at game speed 1 over every ramp, every 15 degrees at five offsets and across each; the four worst points driven through by the real view 1.20 / 0.00 / 1.20 / 0.00 (base 7.37 / 6.40 / 8.43 / 3.04). The two "never jumps" sentences in docs/03 and docs/04 corrected.
