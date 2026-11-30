# BUG-1987: At its foremost the Ram's log stops about a meter short of the drawn wall of the Holy Camp it batters

| Field | Value |
| --- | --- |
| Severity | S4 |
| Status | open |
| Found | 2026-11-29-2217, task M6-V36 (developer) |
| System | unit views / building views (the Ram's reach against a building's drawn model) |
| Fixed by | |

## Repro
1. Windowed: `& $env:GODOT --path game res://tests/RamLogShots.tscn -- --shots <dir>`; open `m6v36-ram-hit-20m.png` (a Ram
   battering a Whirlwind Holy Camp, the frame of the hit).

## Expected
The log's iron head meets the building's wall on the tick the hit lands.

## Actual
At its foremost (0.28 m out) the head is still about a meter (roughly 60 px at zoom 20) from the Holy Camp's drawn wall. The Ram
stands at its range (0.5 m) from the building's footprint, and the drawn model sits inside its footprint (the fit margin and the
tent's own shape), so the gap is the footprint's margin plus the model's inset, not the log.

## Notes
- Not M6-V36's scope (the log's swing is the brief's; the Ram's stand-off and the building models are not). Options: a longer
  swing (one manifest number), drawing the Ram nearer by its drawn reach, or nothing (at 40 m it is a few pixels).
- Other building types and the Malazan Keep not measured.
