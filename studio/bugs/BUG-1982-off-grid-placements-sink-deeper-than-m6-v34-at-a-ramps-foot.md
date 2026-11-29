# BUG-1982: Between the (S) sweep's placements the contact-point plane sinks up to 0.27 m deeper than M6-V34 at a ramp's foot

| Field | Value |
| --- | --- |
| Severity | S3 |
| Status | open |
| Found | 2026-11-28-2357, task M6-VH11 (QA) |
| System | unit views (rigid model slope plane, `UnitViews.GroundPlane` with contact points and overhang) |
| Fixed by | |

## Repro
1. `& $env:GODOT --headless --path game res://tests/QaM6VH11Test.tscn -- --only-y` (row (Y) at 40,000 seeded random
   placements a type near every ramp, uniform facings; the probe rows print the worst placements of a 400,000 run).
2. The probe row: the Ram at (31.66, 168.36) facing 161.9 degrees.

## Expected
Criterion 5's intent, here off the (S) grid (0.25 m steps, five offsets, four facings): no placement more than 0.05 m
deeper than M6-V34 drew it, the deepest sink at most 0.20 m, a float of at most 0.30 m.

## Actual
400,000 placements a type:
```
(Y) malazan_catapult: ... the new one at most 0.129 m deeper than M6-V34 at (165.95, 64.11) facing 306.5 (now 0.129,
M6-V34 0.000), 74 more than 0.05 m deeper; floats at most 0.361 m
(Y) whirlwind_battering_ram: ... the new one at most 0.271 m deeper than M6-V34 at (31.66, 168.36) facing 161.9 (now
0.280, M6-V34 0.009), 137 more than 0.05 m deeper; floats at most 0.412 m
(Y) probe whirlwind_battering_ram at (31.66, 168.36) facing 161.9: ground 0.000, cell (15, 84) ramp False ... ramp
distance 1; plane now (0, 0, 0), M6-V34 (0.15574312, 0.083291195, 0.11369248); deepest vertex (0.56, 0.047, 1.19)
(model) at (32.62, 0.047, 167.46) sinks 0.278 into cell (16, 83) ramp True level 0 ground 0.325
```
The Ram stands on flat ground at a ramp's foot, its front wheel's rim over the ramp's first cell; the new rule draws it
level (its contact rectangle and overhang points all read 0 there), so the rim goes 0.28 m into the ramp, where M6-V34's
outline tilted it. Over the (S) sweep the same rule meets every bound (Ram 0.092 m, 0.025 m deeper at most), so the
sweep's grid misses these. The deepest sinks overall (0.38 m) are placements both rules draw level and sink the same
(not a regression); M6-V34 had 6,019 / 16,291 placements over 0.20 m, the new rule 15 / 45.

## Notes
- Rare (0.02-0.03 % of placements near ramps) and much better than M6-V34 overall; filed because the no-deeper clause is
  broken off the grid and the float reaches 0.41 m.
- Likely cause: the overhang points are one per region (the lowest vertex, copied to the rectangle's two edges and
  middle), so a wheel rim between them over a ramp's foot corner is not read; and a point is dropped when it is higher
  than `OverhangSlope` times its distance out.
- A finer (S) grid (0.05 m, facings every 15 degrees) would make the criterion's sweep catch it.
