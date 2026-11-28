# BUG-1962: On the computer player of M6-S15 the Teblor Hard order (QRD1) misses four figures of the bar: Shaman 17 (bar >= 22), Breaker 33 (>= 35), Destrier Rider 36 (>= 40), War-dog 42 (>= 46)

| Field | Value |
| --- | --- |
| Severity | S3 (a balance bar from docs/01 2026-11-24 ACCEPT (3)(c) is not met; no rule is broken) |
| Status | open (for a data session where the match pins move; D40 shipped no data, docs/01 2026-11-28 (b) (3)) |
| Found | 2026-11-28-0327, task D40 (BUG-1853's re-measure) |
| System | data balance: Teblor `standard` opening, `buildOrders.hard` (QRD1); the computer player (sim M6-S14 / M6-S15) |
| Fixed by | |

## Repro
1. `dotnet test sim/Rts.Sim.Tests --filter "FullyQualifiedName~D38ShippedOrdersReportTests"` (Stress; `D38_DIFFS=Hard`
   narrows it). Measured on `bb17bf3b` (the game and sim files of `6db9701e`).
2. teblor.md "The unit mix, re-measured (BUG-1853, D40, 2026-11-28)": Hard 9 / 25 / 17 / 33 / 36 / 42 / 20.

## Expected
The bar: Hard defeated <= 12, 2nd Longhouse >= 18, Shaman >= 22, Breaker >= 35, Rider >= 40, War-dog >= 46,
Anointing >= 20. D38 measured 11 / 23 / 23 / 40 / 42 / 47 / 25 on `7b05cd6`.

## Actual
Four misses, 15 seats short: Shaman 17 (5 under), Breaker 33 (2 under), Rider 36 (4 under), War-dog 42 (4 under). The
defeats (9) and the Anointing (20, exactly the bar) are met. QA's row on the M6-S14 tree (BUG-1853's repro) read
9 / 26 / 18 / 34 / 37 / 43 / 21: M6-S14 moved Hard first, and M6-S15 moved six of its figures by one seat more.

## Notes
Not traced. The Anointing sits on the bar with no seat to spare.
