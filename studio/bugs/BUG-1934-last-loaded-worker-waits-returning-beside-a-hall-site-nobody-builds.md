# BUG-1934: A seat's last loaded worker waits Returning for good beside a hall site nobody builds

| Field | Value |
| --- | --- |
| Severity | S3 (a losing seat sends nothing for 7,819 ticks; QA's silent-seat oracle) |
| Status | fixed (M6-S16 C, 5d8fa247) |
| Found | 2026-11-27-1857, task M6-S15 (the pin move: `Stress/MatchCriterionSweepQaStressTests` Pale Hills seed 2; filed from the developer's patch, confirmed by QA) |
| System | AI economy (`EconomyManager.Sites`: the join rule's MaxJoins), worker delivery |
| Fixed by | M6-S16 C (5d8fa247): the MaxJoins guard does not hold a drop-off site while the seat has no finished drop-off |

## Repro
`dotnet test sim/Rts.Sim.Tests --filter "FullyQualifiedName~MatchCriterionSweepQaStressTests"` (Stress): the row
`pale_hills, 2` (now in `Known`).

## Expected
A seat with a worker and a drop-off site builds the site (or its worker drops the load and builds it).

## Actual
p0 loses its Depot about 40,000; its only drop-off is a Keep site whose three joins are spent; its last Laborer stands
Returning with 10 wood from about 42,000 to its defeat at 48,914 (bank 1,935 gold / 45 wood). Green on the base (the
match there ended at 59,700, p0): the match path moved with M6-S15 C.

## Notes
- **M6-S16 C (fixed):** the row's state confirmed first on 4f479090 (a probe every 500 ticks: the Keep site's three joins spent by 38,500 on Laborers killed on the way, the Depot razed by 40,000, the last Laborer Returning with 10 wood from 41,000, nothing sent to it until 48,361). `MatchCriterionSweepQaStressTests` Pale Hills seed 2 is green on C's tree (ends 55,278, p1, every oracle clean) and leaves `Known`. Tests: `Ai/DropOffSiteJoinTests`. For QA: a drop-off site no worker can ever reach is now joined every `StalledThinks` thinks for as long as the seat has no finished drop-off (99 Builds in 6,000 ticks in `Ai/M6S16ThinkCostTests`).
