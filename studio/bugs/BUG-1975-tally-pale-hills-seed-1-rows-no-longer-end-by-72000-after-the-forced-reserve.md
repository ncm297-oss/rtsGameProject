# BUG-1975: The Hard v Normal tally's Pale Hills seed 1 rows (both Hard seats) no longer end by 72,000 after M6-SH4 A

| Field | Value |
| --- | --- |
| Severity | S3 (Producer triage at the 2026-11-29-0917 ACCEPT, docs/01 2026-11-29 (c) (1); filed as S2 by the brief's QA-focus sentence). Measure-and-report rows, not pinned; each match still ends (105,094 and 90,357), the winner unchanged |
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
- **Developer, fix round 1 (2026-11-29-0917):** not cured. The beaten seat meets the decided "when" and rebuilds, which is what
  docs/01 2026-11-29 (b) (1) asks; the match ends later with the same winner because the winner (100 / 100) does not raze it.
  An in-scope change to A that ended these rows would have to stop A naming for such a seat (a decision change); pressing the
  attack is out of M6-SH4's scope. Left for the Producer (docs/03 question 2).
- **QA re-check, fix round 1 (2026-11-29-0917, HEAD 4b916308):** no code changed, so QA's first-run confirmation carries over
  (31 / 4 / 0 / 7, both rows end later with the same winner). The developer's reading matches the evidence in this file.
  Still S2 by the brief's rubric; the Producer decides whether to accept it as a measurement. Status left open.
- **Producer, 2026-11-29-0917 ACCEPT: S3, a measurement; M6-SH4 is accepted with it open.** The reasons are BUG-1974's
  (its last note). Here the beaten Whirlwind seat rebuilds a soldier building and holds on with a few units while the winner
  stands at 100 / 100 population and does not raze it: the rule doing what was decided, and the winner not finishing. The tally
  reads 31 / 4 / 0 / 7 (was 32 / 5 / 0 / 5). These two rows and BUG-1974's are the measure for the sim task "a winner finishes a
  beaten side".
- **Developer, M6-S17 (2026-11-29-2217, trace only; `Stress/WinnerFinishTraceTests.M2_*` / `M3_*`, Soak, Release; docs/03
  "Implementation (M6-S17)"):** both matches end as before (105,094, hash 64256DA2A8241836; 90,357, hash 4FF2B59C634CF8F7).
  T0 = 56,760 / 41,890. The winner hunts for 74.8 % / 77.8 % of its thinks after T0. The beaten Whirlwind seat, down to a
  Supply Cache at (116, 382) and its workers, rebuilds on the cell its last Holy Camp stood on, (328, 404), about 60 m from
  its start (M3 from about 54,000, M2 from about 66,000), up to 15 buildings; the hunt swept that ground at the start of its
  pass and comes back only on the next pass (gaps between razes of 23,340 and 19,201 ticks). About half the winner's army
  (28.0 of 54.5, 34.4 of 61.2) stays home outside the hunt. M2's last 11,310 ticks are a lone-worker hunt (no building from
  94,000). The gate failed on g1 (M1's cause is a different one, BUG-1974's note), so no cure was built; candidate 2 of
  docs/03's questions (a hunt looks again where the last buildings stood) is the one that would move these two. Status left
  open.
