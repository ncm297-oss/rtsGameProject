# BUG-1967: D42's Easy and Hard Teblor plans meet the bar with a smaller army (Easy's army at 15:00 under half on 20 of 64 seats; Hard destroys no opponent where it destroyed 4)

| Field | Value |
| --- | --- |
| Severity | S3 |
| Status | open |
| Found | 2026-11-28-2357, task D42 (QA focus 3: "a plan that meets the bar by starving something else is a finding") |
| System | data (Teblor `standard` opening, `buildOrders.easy` EH12 and `buildOrders.hard` HST9H) |
| Fixed by | |

## Repro
1. `dotnet test sim/Rts.Sim.Tests --filter "FullyQualifiedName~D42OffBarQaStressTests"` (Stress, about 7.5 min in Release
   on six threads; `D42QA_DIFFS=Easy,Hard` narrows it). It plays D38's 64-seat row per difficulty twice, on the shipped
   lists and on the diff base's lists (the D37 fixtures put back; the copy hashes to the base's 3BB926FD74795B9E), on the
   same seats, and prints the figures the bar does not count.

## Expected
The D42 brief's QA focus (3): the plan that ships does not buy the bar's figures by giving up the army, the first wave
or the workers on the same seats. (The bar itself, docs/01 2026-11-24 ACCEPT (3)(c), counts no army figure.)

## Actual
Summed over the 64 seats (base -> shipped; QA's loop, equal to the developer's sums cell for cell):

| difficulty | army worth 10:00 | army worth 15:00 | units killed by 15:00 | units lost | opponents destroyed | Gatherers 15:00 |
| --- | --- | --- | --- | --- | --- | --- |
| Easy | 52,740 -> 62,280 | 34,710 -> 19,210 | 2,114 -> 1,981 | 1,049 -> 1,156 | 0 -> 0 | 923 -> 953 |
| Normal | 27,810 -> 33,240 | 11,400 -> 16,730 | 1,224 -> 1,447 | 1,378 -> 1,333 | 0 -> 0 | 628 -> 752 |
| Hard | 63,090 -> 57,750 | 40,520 -> 36,310 | 1,801 -> 1,647 | 1,644 -> 1,648 | 4 -> 0 | 701 -> 889 |

Seat for seat: Easy's army at 15:00 is lower on 28 seats (under half on 20) and higher on 11; Pale Hills alone goes
21,680 -> 8,480 with kills 824 -> 512. Hard's army at 15:00 is lower on 24 seats (under half on 20) and higher on 28;
Raraku goes 11,620 -> 4,560 (army at 10:00 15,480 -> 9,660). Hard's Teblor destroyed its opponent in 4 of 64 matches
before and in none after; one Hard seat fewer sends a wave by 15:00. Normal improves on every one of these figures.

## Notes
Not an acceptance criterion: every figure of the bar is met (QA re-counted all 21 through its own loop) and the
developer reported these sums in teblor.md and asked the Producer about them (teblor.md D42 Question 1, recommendation
"accept"). Filed so the owner sees it as a finding: the Easy and Hard plans trade fighting strength at 15:00 (and on
Hard, its few wins) for the bar's unit kinds, the Anointing and fewer defeats. If an army floor matters, it belongs in the
bar before the next search (the developer's recommendation); otherwise wontfix by ruling.
