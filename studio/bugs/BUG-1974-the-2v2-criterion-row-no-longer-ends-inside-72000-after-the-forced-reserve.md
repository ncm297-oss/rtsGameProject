# BUG-1974: The 2v2 criterion row (Vathar Crossing seed 1, teams 1 / 2 / 1 / 2) no longer ends inside 72,000 after M6-SH4 A

| Field | Value |
| --- | --- |
| Severity | S3 (Producer triage at the 2026-11-29-0917 ACCEPT, docs/01 2026-11-29 (c) (1); filed as S2 by the brief's QA-focus sentence) |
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
- **Developer, fix round 1 (2026-11-29-0917):** re-traced with `ForcedReserveOffForTests` on every seat (plays as the base) against
  A, Vathar 2v2 seed 1, Release. Both lines: seat 0 loses its last army building at 22,440. Base: Barracks site at 31,400, seat 1
  out 31,695, seat 2 out 40,633, seat 0 out 49,535 (team 2 wins). A: forced at 24,940, Barracks site 26,020, seat 1 out 31,621,
  seat 0 rebuilds Armory 37,340 and Range 39,860, then stands with its army buildings and 7 workers while seat 3 lasts to 82,398
  (team 1 wins). So A turned the base's loser into the winner by rebuilding 5,380 ticks sooner (the cure working as decided);
  the long tail is the winner not razing seat 3. No in-scope change found: inside A only naming less than docs/01 2026-11-29
  (b) (1) says would move it (a decision change); finishing the last seat is `MilitaryManager` (out of scope). Left open for the
  Producer; docs/03 "Implementation (M6-SH4)" (per-item list and question 2) re-worded to this trace.
- **QA re-check, fix round 1 (2026-11-29-0917, HEAD 4b916308):** the base-versus-A figures reproduce exactly (QA scratch probe,
  Release, rule off on every seat vs on; deleted after use). Base: seat 0 loses its last army building 22,440, army Build sent
  31,381 (site 31,400), seat 1 out 31,695, seat 2 out 40,633, seat 0 out 49,535, end hash 70177C8ED6C94C7B. A: forced first
  named 24,940 (seat 0 only, never another seat), army Builds 26,001 / 37,321 / 39,841, seat 1 out 31,621, seat 3 out 82,398,
  end hash 23FCC5DBE1AB0A89. **One correction to the reading:** from 40,000 the match is not "the winner standing idle":
  seat 3 has 51 units and 20 buildings against seat 0's 24 (seat 2, its ally, falls to 0 units by 48,000 with 19 buildings);
  seat 0 grinds seat 3 down (38 units at 44,000, 22 at 56,000, 5 at 64,000; 16 buildings) and then takes 64,000-82,398 to raze
  the last 16 buildings. The finishing tail is ~18,000 ticks, the rest a real fight. Not a starved seat (no seat forced after
  26,001's Build), so the conclusion stands. Still S2 by the brief's rubric (a row that ended on the base no longer ends);
  the Producer decides whether to accept it as a measurement (the brief's "measurement, not a second cure" clause names only
  the traced match). Status left open.
- **Producer, 2026-11-29-0917 ACCEPT: S3, a measurement for the next computer-player task; M6-SH4 is accepted with it open.**
  Why not S2: (1) docs/07's S2 is "acceptance criterion not met, wrong game rule, perf budget blown". All 14 criteria are met
  (criterion 10 names this very case and says what to do: move the row to the nearest ending seed, give it a bug id, raise no
  bound; done), and the rule plays as decided (QA's invariant: 0 violations on 48 seats and on this match to 100,000). (2) The
  QA-focus sentence ("a match that ended on the base and no longer ends is S2") sits under "can A hold a match open or starve
  a seat?". This match ends (82,398, team 1), no seat is starved or under the forced reserve after 26,001, and what is long is
  the winner's last 18,000 ticks against 16 buildings. That is the known "the winner does not finish" family, which the brief
  put out of scope. My sentence should have said "does not end by 144,000 with a seat A holds"; rule 91 in the handoff.
  (3) Rejecting A would bring back BUG-1933's sitting seats (the oracle: 2 on the base, 0 with A) for the sake of a bound on
  one seed. **What it is now:** the measure for the sim task "a winner finishes a beaten side" (handoff, sim candidates):
  that task is done when Vathar Crossing 2v2 seed 1 and BUG-1975's two rows end inside 72,000 again, or says why not.
- **Developer, M6-S17 (2026-11-29-2217, trace only; `Stress/WinnerFinishTraceTests.M1_*`, Soak, Release; docs/03
  "Implementation (M6-S17)"):** the match ends at 82,398 as before (hash 23FCC5DBE1AB0A89). T0 (the losing side's army worth
  never again above a third of the winner's) = 57,820. From T0 seat 0 has one wave out (started 56,000 with 16 members) to
  the end: 98.2 % of its 1,229 thinks in bucket (2a), a member engaged with a building; it never hunts, never defends. It
  razes seat 3's 26 buildings at a median 927 ticks apart (most 3,116) with about 8 members, while 9.4 of its 17.7 army
  units (mean) stand at the rally point: units trained after the wave left never join it (only a wave start makes a member,
  and the wave never ends: its members are always busy). One unit lost after T0. Seat 2 (its ally) has no army at all. The
  cause differs from BUG-1975's (a hunt), so the M6-S17 gate failed on g1 and no cure was built; candidate 1 of docs/03's
  questions (reinforce a wave in progress once the enemy army is spent) is the one that would move this match. Status left
  open.
