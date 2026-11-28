# BUG-1955: The Catapult stays level on a ramp: its downhill wheels sink 0.32 m (a whole wheel) and its uphill ones float 0.32 m

| Field | Value |
| --- | --- |
| Severity | S4 |
| Status | open |
| Found | 2026-11-28-0327, task M6-V33 |
| System | unit views (`UnitViews` rigid branch: the model is placed level at the ground under its centre) |
| Fixed by | |

## Repro
1. `& $env:GODOT --headless --path game res://tests/QaM6V33Test.tscn` and read the `(G)` lines; windowed with
   `-- --shots <dir>` it saves `m6v33-qa-malazan_catapult-ramp-20m.png`.
2. Row (G) drives a Catapult onto the first open ramp cell of the seed-1 map (cell 4177, facing east along the ramp) and
   reads the terrain height (`TerrainHeight.At`) under the bottoms of its four drawn wheels.

## Expected
docs/04 / the M6-V33 QA focus: the machine sits on the ground on a slope. A figure's feet span about 0.4 m, so a level
figure on a ramp is off the ground by a few centimetres; a 2.1 m machine is not.

## Actual
```
(G) malazan_catapult on a ramp at (162.7, 65.0) facing 0 deg: its wheels' bottoms are at most 0.32 m over the ground and 0.32 m under it
(G) malazan_catapult on a edge at (151.3, 75.0) facing 180 deg: its wheels' bottoms are at most 0.00 m over the ground and -0.00 m under it
```
The wheels are 0.6 m across, so on a ramp the front pair is half buried and the back pair hangs half a wheel in the air.
At zoom 40 in the picture it is hard to see; at zoom 20 the downhill wheels are cut by the ramp. On flat ground and at a
plateau edge (the sim keeps the centre back from the drop) it sits on the ground.

## Notes
Not an acceptance criterion of M6-V33 (one rigid shape, standing and moving). A fix belongs with the next machine slice:
pitch (and roll) the rigid model to the plane through the terrain heights under its wheelbase (two or four
`TerrainHeight.At` reads per shown machine per frame, view-only). Related small point found at the same time: the click
pick body is still the capsule's (`UnitPicker.PickRay` with the sim radius 0.9 m and `ExtraBodyHeight`: 2.8 m tall), so
the drawn bucket end (1.1 m behind the centre) is outside it and the 0.9 m above the drawn top (1.89 m) picks the machine;
both are within what a player would expect of a 0.9 m selection ring, so no change asked.
