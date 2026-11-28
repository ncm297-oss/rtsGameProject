# BUG-1961: On the computer player of M6-S15 the Teblor Normal order (M1RS) misses four figures of the bar: Breaker 2 (bar >= 12), War-dog 33 (>= 37), Anointing 15 (>= 17), defeated 13 (<= 10)

| Field | Value |
| --- | --- |
| Severity | S3 (a balance bar from docs/01 2026-11-24 ACCEPT (3)(c) is not met; no rule is broken) |
| Status | open (for a data session where the match pins move; D40 shipped no data, docs/01 2026-11-28 (b) (3)) |
| Found | 2026-11-28-0327, task D40 (BUG-1853's re-measure) |
| System | data balance: Teblor `standard` opening, `buildOrder` (M1RS, Normal's list); the computer player (sim M6-S14 / M6-S15) |
| Fixed by | |

## Repro
1. `dotnet test sim/Rts.Sim.Tests --filter "FullyQualifiedName~D38ShippedOrdersReportTests"` (Stress; `D38_DIFFS=Normal`
   narrows it). Measured on `bb17bf3b` (the game and sim files of `6db9701e`).
2. teblor.md "The unit mix, re-measured (BUG-1853, D40, 2026-11-28)": Normal 13 / 37 / 34 / 2 / 27 / 33 / 15.

## Expected
The bar: Normal defeated <= 10, 2nd Longhouse >= 18, Shaman >= 20, Breaker >= 12, Rider >= 22, War-dog >= 37,
Anointing >= 17. D38 measured 9 / 23 / 23 / 18 / 30 / 40 / 18 on `7b05cd6` (D37's M1RS row).

## Actual
Four misses, 19 seats short: Breaker 2 (10 under; both on Vathar Crossing, D38 had 2 / 6 / 5 / 5 of 16 on Generated /
Raraku / Pale Hills / Vathar Crossing), War-dog 33 (4 under), Anointing 15 (2 under), defeated 13 (3 over). The second
Longhouse now comes in 37 seats (was 23) and Shamans in 34 (was 23). QA's row on the M6-S14 tree (BUG-1853's repro) gave
the same Normal figures, so M6-S14 moved them; M6-S15 did not.

## Notes
Not traced. teblor.md "Questions for the Producer (D40)" 1 recommends searching once after the sim's next computer-player
task, Normal's Breaker first (the largest shortfall).
