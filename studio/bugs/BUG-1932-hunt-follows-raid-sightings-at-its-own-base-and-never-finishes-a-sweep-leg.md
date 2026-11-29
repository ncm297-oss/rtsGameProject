# BUG-1932: A hunt follows raid sightings at its own base, so a side raided every few minutes never finishes a sweep leg

| Field | Value |
| --- | --- |
| Severity | S3 (the original BUG-1855 loop; the traced match now ends through M6-S15 C) |
| Status | fixed (M6-S16 B, a6c343d8) |
| Found | 2026-11-27-1857, task M6-S15 (D's measurement; filed from the developer's patch, confirmed by QA) |
| System | AI hunt (`MilitaryManager.Hunt`, `Fresh`) |
| Fixed by | M6-S16 B (a6c343d8): while hunting, an enemy soldier within ai.defendRadius of the hall is no candidate for the hunt's sighting |

## Repro
`Stress/PaleHillsStallTraceTests` on d26338d3 or on d26338d3 + D: seat 0's hunt (hunts 2, never recalled) re-targets
each raid's sighting at its own base and, when that is forgotten, restarts the leg to sweep point 200 (about 240 m
east) from home: 14 times between 49,701 and 70,341.

## Expected
The defense answers the raid; the hunt keeps its leg (or resumes it) instead of walking home after every raid.

## Notes
- M6-S15 D's rule (a hunt the defense recalls is resumed) does not touch this match: the hunt is never recalled.
- QA's note on D: the cut mark is measured from the latest defense's end, so on a base raided often a later hunt can
  keep the old marks longer than `ai.huntMemory` after the cut; harmless (marks only grow), to be worded or tightened
  with this bug.
- docs/03 "Implementation (M6-S15)" D and question 1.
- **2026-11-28-1607 PLAN (Producer, rule 85):** the trace run on today's `main` (3fcb8860) no longer shows the loop: seat 1
  has no army from 48,000 (2 workers, 33 / 61), seat 0's hunt 3 walks its sweep legs without a single re-target, and the
  match ends at 60,387. The repro above holds only on d26338d3 (+ D). The rule is still in the code
  (`AiPlayer` census: any enemy unit seen is the hunt's sighting; `MilitaryManager.Hunt`: a fresh sighting replaces the
  leg), so the cure (docs/01 2026-11-28 (d) (3): while hunting, an enemy army unit within `ai.defendRadius` of the hall is
  not the hunt's sighting) is proven on a staged scene in task M6-S16, not on this trace.
- **M6-S16 B (fixed):** the census skips as the sighting, while `Board.WaveActive && Board.Hunting`, an enemy unit it counts as an intruder (not a worker type, `HasHall`, within `ai.defendRadius`); proven on a staged scene (`Ai/HuntLeavesTheRaidTests`), measured on the test-match tables (docs/03 "Implementation (M6-S16)"). QA's note on M6-S15 D (the cut mark measured from the latest defense's end) is worded in docs/03, no code change.
