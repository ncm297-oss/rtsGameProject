# BUG-1856: Malazan `standard` against `raider_rush` on seed 2 is defeated before its first wave is due (after M6-S14)

| Field | Value |
| --- | --- |
| Severity | S4 (a balance finding; a named allowance) |
| Status | open (re-stated by D40 with the figures of `bb17bf3b`, the sim of M6-S15: still no wave, defeated 16:52; kept in `DefeatedBeforeDue`) |
| Found | 2026-11-26-1847, task M6-S14 (the pin move: `Content/AiOpeningPairsReportTests`, `Stress/ReservePairingsStressTests`) |
| System | data balance (Malazan `standard`'s wave, the menu map) |
| Fixed by | |

## Repro
1. `dotnet test sim/Rts.Sim.Tests --filter "FullyQualifiedName~NormalAiVersusAi_EveryOpeningPair_BothWave_NoDeadEndStep"`, row (0, 1).
2. `malazan: waves started 0 (first at never); Age II at never; defeated at 16:27; thinks defending 632`; peak army 14 pop.

## Expected / Actual
Both sides wave in every pairing on its smallest seed. Since M6-S14 this side never reaches its wave (pop and cost
together) while raided all match and falls at 16:27 (under M6-S12 / D33 it waved once and reached Age II at 13:07). Named in
`AiOpeningPairsReportTests.DefeatedBeforeDue` (reported, not failed) and counted in `ReservePairingsStressTests`'
no-wave sides (1 -> 2).

## D40 (2026-11-28): re-measured, re-stated
On `bb17bf3b` (the game and sim files of `6db9701e`) the row prints `malazan: waves started 0 (first at never); Age II at
never; defeated at 16:52; thinks defending 633` and "defeated at 16:52 before its first wave was due (reported, not
failed)"; the army reads at most 14 pop at the two-minute samples (6:00). The side still sends no wave, so the entry
stays. `AiOpeningPairsReportTests.DefeatedBeforeDue`'s comment and `AiOpeningPairsVerdictTests.DefeatedBeforeDue_HoldsOnlyTheMeasuredCase`
(its pin, unchanged: `{ (0, 1, 2UL, 0) }`) both carry the 16:52 figures; malazan.md's Age II paragraphs too (the cell
read 16:52 since M6-S15). Still a balance finding (S4) for a data session where the match pins move.
