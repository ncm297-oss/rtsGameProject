# BUG-1975: The Hard v Normal tally's Pale Hills seed 1 rows (both Hard seats) no longer end by 72,000 after M6-SH4 A

| Field | Value |
| --- | --- |
| Severity | S2 by the brief's QA focus ("a match that ended on the base and no longer ends"); measure-and-report rows, not pinned criterion rows, and each match still ends (later), the winner unchanged |
| Status | open |
| Found | 2026-11-29-0917, task M6-SH4 (criterion 8, the per-item table; the item: A, the forced reserve) |
| System | AI build order (`BuildOrderExecutor.NameForcedReserve`, BUG-1933's cure) |
| Fixed by | |

## Repro
`dotnet test sim/Rts.Sim.Tests --filter "FullyQualifiedName~HardVersusNormalTallyQaStressTests"` (Release): the Pale Hills seed 1 rows.

## Expected
As on the base 47efdca2: with the Hard seat 0, seat 0 wins at 57,810; with the Hard seat 1, the Normal seat 0 wins at 49,603.

## Actual
Both "none at 72,000" on the trees after A and after A + B. Run on (a scratch probe): with the Hard seat 0 the match ends at
105,094, seat 0 the winner; with the Hard seat 1 at 90,357, seat 0 the winner. In both the losing seat 1 (Whirlwind) meets
the rule's "when" (first at 32,280 and 47,840), rebuilds a soldier building and holds on with a few units while seat 0 stands
at 100 / 100. The tally reads 31 / 4 / 0 / 7 (was 32 / 5 / 0 / 5).

## Notes
- Measured, not cured (the brief: no second cure in the same task). The same family as BUG-1974.
- **QA, 2026-11-29-0917:** confirmed on a fresh clone of ae49c409 (Release): `HardVersusNormalTallyQaStressTests` prints
  "TALLY shipped pale_hills seed 1 hard seat 0: none at 72000" and sums to 31 / 4 / 0 / 7 (Pale Hills Hard seat 0
  1 / 0 / 0 / 6, Hard seat 1 4 / 2 / 0 / 1; Raraku and Vathar Crossing as the developer's table). QA's invariant watch on the
  two-seat Pale Hills seed 1 (Normal v Normal) shows the forced reserve named for one run of 33 thinks from 24,240 on seat 0,
  one army Build under it, no Build paid from under it: the rule changes the line of play, it does not starve a seat.
