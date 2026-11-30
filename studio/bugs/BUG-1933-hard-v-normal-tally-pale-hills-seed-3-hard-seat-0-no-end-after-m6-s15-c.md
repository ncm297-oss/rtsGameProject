# BUG-1933: The Hard v Normal tally's Pale Hills seed 3 / 6 (Hard seat 0) no longer ends by 72,000 after M6-S15 C

| Field | Value |
| --- | --- |
| Severity | S3 (a measure-and-report row that ended on the base no longer ends; not a pinned criterion row) |
| Status | fixed (M6-SH4 A, 2026-11-29: the forced reserve, docs/01 2026-11-29 (b) (1); the traced match now ends) |
| Found | 2026-11-27-1857, task M6-S15 (criterion 9, the per-item table; the item: C; filed from the developer's patch, confirmed by QA) |
| System | AI production (C) and the draw rule's "can produce" (BUG-1894's family) |
| Fixed by | M6-SH4 A (sim, session 2026-11-29-0917): `BuildOrderExecutor.NameForcedReserve`, `AiPlayer.ForcedReserveDue` / `TrainsArmy`, `EconomyManager.House`; tests `Ai/ForcedReserveTests` (four cure rows red on the base 47efdca2), `Ai/ForcedReserveSeamTests`, `Ai/M6SH4ThinkCostTests`, `Stress/ForcedReserveMatchTwinStressTests`; docs/03 "Implementation (M6-SH4)" |

## Repro
`dotnet test sim/Rts.Sim.Tests --filter "FullyQualifiedName~DrawStalledRowsReportTests.ATallyMatchWithoutAHardWin_Measured"`
(Category Stress): the rows `pale_hills, 3, 0` and `pale_hills, 6, 0` (one match).

## Expected
The match ends (the base: the Normal seat 1 wins at 55,532).

## Actual
No end by 72,000 on C's tree (773cecec) and after: seat 0 (Hard) 9 workers, no unit-producing building, 538 gold;
seat 1 (Normal) 4 units, no worker, nothing that produces, 43 gold. Never spent: the draw rule counts seat 0's workers
as producers and its bank pays a unit, though no building of its can train one. QA's probe: seat 0 keeps rebuilding a
Keep and Billets that seat 1's last 4 units raze, never a producer (538 / 50 at 72,000).

## Notes
- The Hard v Normal tally reads 32 / 5 / 0 / 5 with this row (was 32 / 4 / 0 / 6).
- docs/03 "Implementation (M6-S15)" question 4.
- **M6-S16 D (traced, not cured):** A, B and C do not make the match end (no end by 72,000 on C's tree, hash 3B985F7DE3274DA4). Seat 0 loses its last unit building at 51,919; its wood, the only kind a Barracks needs (0 / 150), goes first to the hall (`HallFirst` banks the Keep's 275 / 275 while the hall is down: 51,919-54,900 and from about 69,490) and then, a load at a time, to every cheaper build step (12 Billets at population 9 between 54,920 and 64,520, the Armory, two Watchtowers). No step is ever the reserved step (`MayReserve` false: a seat with no army is under `ai.reserveArmyShare` of its wave), and a reserve does not hold `build` steps (`TryBuild` asks the whole bank). Its gold (538) is idle because nothing it builds needs much gold. Recommended cure (question 1): with a worker and no building that trains a non-worker unit, the first due `build` step of such a building is the reserved step whatever `MayReserve` says, and other build steps pay only above it (about 15 lines, a pin move).
- **2026-11-29-0917 PLAN (rehearsed on a scratch clone):** the cure as worded above holds from the first think of every match (no seat has an army building yet): the traced match ended at 29,485 on another line of play and the opening tables went red. Narrowed in docs/01 2026-11-29 (b) (1): only for a seat with `Board.WavesStarted > 0`, and the economy's own house is held back too. With that gate the default loop is green with no edit and the trace shows `ReserveStep 3` at 54,910, a Barracks site at 59,120 and 18 half-pop of army at 72,000, the match still open. Built in M6-SH4 (this session).
- **M6-SH4 A (fixed):** `Stress/TallyHardSeatStallTraceTests` on the tree after A, to 144,000: seat 0 loses its last army building at 51,919; the forced reserve names the Barracks at think 54,380 (the Keep rebuilt first); its Build applies at 55,931, it stands at 57,486; 20 pop of army at 72,000; **the match ends at 77,707, seat 0 (Hard) the winner** (hash 82BEA601109D05B6). The tally (72,000) still reads "none" for it (77,707 is past its bound). The re-stated sitting-seat oracle (M6-SH4 C) counts this seat on the base (twice: seeds 3 and 6) and none on the final tree. A lengthens other matches: BUG-1974, BUG-1975.
