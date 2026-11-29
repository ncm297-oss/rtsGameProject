# BUG-1957: A tilted machine sinks up to 0.39 m into a ramp's crest (and floats 0.15 m at its foot)

| Field | Value |
| --- | --- |
| Severity | S3 |
| Status | fixed |
| Found | 2026-11-28-1607, task M6-V34 (QA) |
| System | unit views (rigid model slope tilt, `UnitViews.GroundPlane` / `Tilt`) |
| Fixed by | M6-VH11 (view track) |

## Repro
1. `& $env:GODOT --headless --path game res://tests/QaM6V34Test.tscn` (row (S): every ramp of the seed-1 map swept 0.25 m a
   step from 3 m below to 3 m above it, five offsets across, four facings; each mesh vertex against the ground joined to the
   centre, tilted and with the level base transform).
2. Read the `(S)` lines and the `KNOWN BUG-1957` lines.

## Expected
BUG-1955's goal: a machine on a slope lies on the ground, its wheels neither sunk nor floating; the QA focus asked for the
ramp's top and bottom lips and "half on the ramp" with no sinking. At least: never deeper into the ground than the level
base drew it.

## Actual
```
(S) malazan_catapult: ... deepest vertex sink tilted 0.243 m ... 3.75 m along a ramp of half length 4.0; base (level) 0.562 m;
    worst growth over the base 0.240 m at (171.80, 89.50) 4.50 m along, facing 0 deg off up (tilted 0.240, base 0.000);
    floats at most 0.137 m over the joined ground at -3.75 m along ... (base 0.000)
(S) whirlwind_battering_ram: ... deepest vertex sink tilted 0.393 m at (163.75, 83.40) 3.75 m along a ramp of half length
    4.0, facing 0 deg off up; base (level) 0.667 m; ... worst growth over the base 0.388 m at (164.25, 79.80) 4.25 m along,
    facing 180 deg off up (tilted 0.388, base 0.000); floats at most 0.152 m ... at -3.50 m along (base 0.000)
```
Over the top lip (the machine on the plateau with its rear over the ramp's last cell, or straddling the crest) the plane
through the four footprint corners passes under the crest, so the middle of the machine (its wheels and log) sinks up to
0.39 m (Ram) / 0.24 m (Catapult) into the ground where the level base stood on it. At the foot (concave) it floats up to
0.15 m. `RigidModelTest` (B)'s own forged scale-1.5 Ram shows it too: "feet -0.3142 m (the ground plane's height there
-0.3143)" (its centre 0.31 m under the ground). Mid-ramp (all on one ramp, centre line) the worst sink is still 0.128 m
(Ram), because a ramp's end cells (0.6) are steeper than its middle (0.4) and the four corners straddle the bend.

The overall worst sink is better than the base (0.39 vs 0.67 m), and criterion 6 (corners on the ground mid-ramp) holds:
this is the rule's limit at a bend (a plane through the footprint's corners, which reach 0.8 m past the Ram's wheels to its
head), not a slip in the code.

## Notes
- Measured, not gated: `QaM6V34Test` (S) prints `KNOWN BUG-1957 (open)` and fails only over 0.5 m.
- Possible fixes for the Producer to choose: fit the plane to the wheel contact points (the mesh's lowest parts, read from
  the model) instead of the footprint's corners; or lift the plane to the highest ground under the footprint's centre line
  (no sinking, a little float at a crest); or blend the tilt over a few frames at a bend.

## Fix (M6-VH11)
The plane is fitted to the contact points (`UnitModels.Contacts`: the vertices within 2 cm of the mesh's lowest, the wheels' bottoms), raised by half the ground's rise over it between them (a crest) and clear of the overhang's lowest points (a ramp's foot). `QaM6V34Test` (S): deepest sink 0.048 m Catapult, 0.092 m Ram (bound 0.20), no placement more than 0.025 m deeper than M6-V34 drew it, floats at most 0.098 / 0.114 m; mid-ramp contact points within 0.018 m. `RigidModelTest` (B)'s forged scale-1.5 Ram: feet 0.0000 m (was -0.3142).
