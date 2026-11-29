# BUG-1961: On the computer player of M6-S15 the Teblor Normal order (M1RS) misses four figures of the bar: Breaker 2 (bar >= 12), War-dog 33 (>= 37), Anointing 15 (>= 17), defeated 13 (<= 10)

| Field | Value |
| --- | --- |
| Severity | S3 (a balance bar from docs/01 2026-11-24 ACCEPT (3)(c) is not met; no rule is broken) |
| Status | fixed (D42, 2026-11-29: Normal ships Nc, which meets every Normal figure on the full row) |
| Found | 2026-11-28-0327, task D40 (BUG-1853's re-measure) |
| System | data balance: Teblor `standard` opening, `buildOrder` (M1RS, Normal's list); the computer player (sim M6-S14 / M6-S15) |
| Fixed by | D42: `game/data/factions/teblor/ai.json` `buildOrder` = Nc (M1RS with the expand step at 8:45, the Breakers Hall and the Shamans' Circle at 9:30, the Bloodwood Carver at 10:30); `Content/D42TeblorPlanSearchReportTests`, `Content/D42TeblorFixtureTests`, teblor.md "The unit mix, third search (D42)" |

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

## Fix (D42, 2026-11-29)
Searched on `93e88b22` (the computer player of the sim's M6-S16). With the expansion due at 8:00, M1RS paid it in 37 of
64 matches and the Breakers Hall, due at 9:00 beside the cheaper Shamans' Circle, lost the bank (Breakers 2). Nc moves
the expand step to 8:45, the Breakers Hall and the Circle to 9:30 and the Carver to 10:30 (no step moved in the file, no
switch changed): Normal 7 / 19 / 22 / 19 / 37 / 42 / 19 on the full 64 seats, every figure met (the 2nd Longhouse one
seat above its bar of 18). Five other candidates also met the bar (Na, Nb, Nh, Nch, Nc615); Nc has every figure but the
2nd Longhouse at least two seats inside the bar. Shipped as `buildOrder` (`Fixtures/teblor_standard_d42_normal.json`).
