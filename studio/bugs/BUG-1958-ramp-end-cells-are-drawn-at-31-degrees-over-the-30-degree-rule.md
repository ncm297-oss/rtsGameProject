# BUG-1958: A ramp's first and last cells are drawn at 31 degrees (slope 0.6), over docs/02's 30-degree rule

| Field | Value |
| --- | --- |
| Severity | S4 (the picture only: the rule checks a ramp's mean slope, and movement does not read the drawn slope) |
| Status | fixed (M6-SH4 E, 2026-11-29: words only, docs/01 2026-11-29 (b) (3)) |
| Found | 2026-11-28-1607, task M6-V34 (the developer's question 2; QA measured 30.96 degrees; filed by the Producer at the ACCEPT) |
| System | terrain surface (`sim/Rts.Sim/ViewApi/TerrainHeight`, the ramp's drawn cells) and the ramp-length rule (`MapConstants.MaxRampSlope` 0.57735, `DataLoader.Maps`, `MapGenParams`) |
| Fixed by | M6-SH4 E (sim, session 2026-11-29-0917): docs/02 "High ground" and its "Maps" table say a ramp's mean slope is 30 degrees or less and its first and last cells are drawn a little steeper (31 degrees). No terrain, loader or `TerrainHeight` change |

## Repro
1. `& $env:GODOT --headless --path game res://tests/QaM6V34Test.tscn` and read the (S) and (Z) lines: "steepest 30.96 deg"
   on the seed-1 map (14 ramps).

## Expected
docs/02 "Maps": ramps are slopes of 30 degrees or less (`MapConstants.MaxRampSlope` = tan 30).

## Actual
The loader and the generator check the ramp's mean slope (`LevelHeight / ((length + 1) * CellSize)`), which holds. The
drawn surface is not even along the ramp: its middle cells rise 0.4 per meter and its first and last cells 0.6 (31
degrees). Since M6-V34 a machine standing on an end cell leans that far.

## Notes
- Not checked by the Producer beyond the constant and the two call sites; QA's figure is the evidence.
- Either the drawn end cells are evened out (a view-visible change of the terrain mesh and of `TerrainHeight.At`: every
  scene that pins a ramp height moves) or docs/02 says "a mean slope of 30 degrees or less". With the sim's next clean-up;
  decide there which.
