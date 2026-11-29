# BUG-1960: On the computer player of M6-S15 the Teblor Easy order (K9KC10S) misses two figures of the bar: defeated 9 (bar <= 2), Anointing 11 (bar >= 20)

| Field | Value |
| --- | --- |
| Severity | S3 (a balance bar from docs/01 2026-11-24 ACCEPT (3)(c) is not met; no rule is broken) |
| Status | fixed (D42, 2026-11-29: Easy ships EH12, which meets every Easy figure on the full row) |
| Found | 2026-11-28-0327, task D40 (BUG-1853's re-measure) |
| System | data balance: Teblor `standard` opening, `buildOrders.easy` (K9KC10S); the computer player (sim M6-S14 / M6-S15) |
| Fixed by | D42: `game/data/factions/teblor/ai.json` `buildOrders.easy` = EH12 (K9KC10S with the second Hut at 12 pop); `Content/D42TeblorPlanSearchReportTests`, `Content/D42TeblorFixtureTests`, teblor.md "The unit mix, third search (D42)" |

## Repro
1. `dotnet test sim/Rts.Sim.Tests --filter "FullyQualifiedName~D38ShippedOrdersReportTests"` (Stress, about 5 minutes on
   six threads; `D38_DIFFS=Easy` narrows it). Measured on `bb17bf3b` (the game and sim files of `6db9701e`).
2. teblor.md "The unit mix, re-measured (BUG-1853, D40, 2026-11-28)": Easy 9 / 0 / 45 / 29 / 35 / 47 / 11 (defeated /
   2nd Longhouse / Shaman / Breaker / Rider / War-dog / Anointing, of 64).

## Expected
The bar: Easy defeated <= 2, Anointing >= 20 (with Shaman >= 25, Breaker >= 20, Rider >= 20, War-dog >= 40, all met).
D38 measured 1 / 0 / 38 / 28 / 34 / 42 / 22 on `7b05cd6`.

## Actual
Defeated 9 (7 above the bar) and Anointing 11 (9 under): 16 seats short. Per map (16 seats): eight of the nine defeats
are on Raraku (D38: none); the Anointing is gone on Vathar Crossing (was 8) and halved on the Generated map (6 to 3).
QA's row on the M6-S14 tree (BUG-1853's repro) gave the same Easy figures, so M6-S14 moved them; M6-S15 did not.

## Notes
Not traced think by think. The levers the next search can vary are D36's and D37's ("The levers" tables in teblor.md).

## Fix (D42, 2026-11-29)
Searched on `93e88b22` (the computer player of the sim's M6-S16; the base gave D40's table cell for cell). EH12, K9KC10S
with the second Hut step (6) at 12 pop instead of 11, gives Easy 0 / 0 / 35 / 30 / 33 / 47 / 28 on the full 64 seats
(defeated / 2nd Longhouse / Shaman / Breaker / Rider / War-dog / Anointing): every figure of the bar met. The Raraku
seat against the Whirlwind, destroyed in all 8 matches with K9KC10S, stands in all 8; the Anointing rises from 11 to 28.
Shipped as `buildOrders.easy` (`Fixtures/teblor_standard_d42_easy.json`); `Content/D38ShippedOrdersReportTests` and QA's
twin read the new dated table. Not covered by the bar and reported: Easy's army worth at 15:00 falls from 34,710 to
19,210 summed over the 64 seats (at 10:00 it rises from 52,740 to 62,280).
