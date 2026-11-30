# BUG-1995: M6-S17 docs/03 says every seat thinks every 20 ticks; a Hard seat thinks every 10, so M3's T0 is a think of the losing seat

| Field | Value |
| --- | --- |
| Severity | S4 (docs wording; no count moves) |
| Status | fixed |
| Found | 2026-11-29-2217, task M6-S17 (QA, tier full) |
| System | docs/03 "Implementation (M6-S17)", T0's definition; `Stress/WinnerFinishTraceTests` (T0 sampling) |
| Fixed by | The Producer at the 2026-11-29-2217 ACCEPT: the sentence in docs/03 "Implementation (M6-S17)" now says Normal thinks every 20 ticks and Hard every 10 (words only; `QA/M6S17QaTests.M3_Probe` holds the figures) |

## Repro
1. docs/03 "Implementation (M6-S17)", the T0 paragraph: "sampled at every think tick (all seats think every 20 ticks)".
2. `Stress/WinnerFinishTraceTests` prints each seat's header: M2's seat 0 (Hard) and M3's seat 1 (Hard) "think every 10
   ticks"; the Normal seats every 20.
3. M3's T0 is printed as 41,890, which is a think tick of the losing Hard seat 1 only. The winning seat 0 (Normal) first
   thinks at 41,900. QA's own probe (`QA/M6S17QaTests.M3_Probe`: the army worth summed every tick, a think found by
   `AiPlayer.Thinks` rising) gives the last tick above a third at 41,884 and the winner's first think after it at 41,900.

## Expected
The sentence says that a Hard seat thinks every 10 ticks, so T0 can fall on a think of any seat (in M3, the loser's), and
that the winning seat's first counted think in M3 is 41,900. The bucket counts are not affected: 2,423 thinks either way,
and QA's probe gives the same counts.

## Actual
The parenthesis is wrong for M2 and M3. A reader who checks M3's T0 against the winner's think ticks finds 41,890 is not one.

## Notes
- **QA, 2026-11-29-2217:** found while re-deriving the buckets. Nothing else in the T0 figures differs: M1 57,820 and M2 56,760
  agree with QA's probe.
