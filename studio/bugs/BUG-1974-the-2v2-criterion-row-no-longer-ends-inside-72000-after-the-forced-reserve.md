# BUG-1974: The 2v2 criterion row (Vathar Crossing seed 1, teams 1 / 2 / 1 / 2) no longer ends inside 72,000 after M6-SH4 A

| Field | Value |
| --- | --- |
| Severity | S2 (a pinned criterion row stopped ending inside its bound; moved by rule 45, no bound raised) |
| Status | open |
| Found | 2026-11-29-0917, task M6-SH4 (criteria 8 / 10, the per-item table; the item: A, the forced reserve) |
| System | AI build order (`BuildOrderExecutor.NameForcedReserve`, BUG-1933's cure) |
| Fixed by | |

## Repro
`dotnet test sim/Rts.Sim.Tests --filter "FullyQualifiedName~MatchRowsM6S10Report"` (its "vathar_crossing seed 1, 4 seats 2v2" line;
Release, every check on), or a scratch probe of `CriterionMatch.Build("vathar_crossing", 1, 4, new[] { 1, 2, 1, 2 })` to 144,000.

## Expected
The 2v2 criterion row ends inside `MatchCriterionTests.FourSeatBound` (72,000), as on the base 47efdca2 (team 2 at 49,535).

## Actual
On the tree after A (and after A + B, the final tree) no end by 72,000. At 72,000 seat 1 is out (31,621); team 1's seat 2 has
six buildings, no unit, no worker and a bank (22 / 295) that trains nothing; seat 3 one unit and one worker; seat 0 25 units.
The match ends at 82,398. By rule 45 the criterion row moved to the nearest seed that ends inside the bound with every check
clean: seed 3 (37,334, team 1); seed 2 stops on a check (BUG-1976). 2v2 seeds 1-8 on the final tree: none / check at 27,261 /
37,334 / 61,540 / 35,035 / 42,167 / 61,495 / 32,410.

## Notes
- A lets a seat that has attacked and lost its soldier buildings save for one, so a beaten seat lives longer and the end
  comes later. Measured, not cured (the brief: no second cure in the same task).
- **QA, 2026-11-29-0917 (`Stress/M6SH4ForcedReserveQaStressTests.Bug1974_TheTwoVersusTwoSeed1_WhatHoldsItOpen`, QA's invariant
  on every seat):** the developer's note above does not fit this match. The only seat the forced reserve ever named is the
  **winner**, seat 0 (first at 24,940, 53 thinks, one army Build under it); seats 1, 2 and 3 were never forced. At 72,000 no
  seat is under the forced reserve: seat 0 has 25 units (7 workers), seat 3 one worker and 12 buildings, seat 2 19 buildings,
  no unit and no worker. So A does not keep a beaten seat alive here: it parts seat 0's line of play at 24,940, and on the
  new line the winner does not raze seat 3's last 12 buildings until 82,398 ("press the attack", out of M6-SH4's scope).
  No invariant broke (no Build paid from under a named forced reserve; the reserve only named while its "when" held).
