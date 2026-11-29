# BUG-1963: BUG-1851's "keep 16" recommendation is measured on Normal only; on Hard the same nine pairings lose one more Malazan side at 16 than at 18

| Field | Value |
| --- | --- |
| Severity | S3 (the recommendation the owner is asked to decide on rests on one of the two difficulties that play `cadre_rush`; no rule or criterion is broken) |
| Status | fixed (D42, 2026-11-29: both tables measured on Hard; the rule re-stated on Normal and Hard together picks 16) |
| Found | 2026-11-28-0327, task D40 (QA, rule 75) |
| System | data balance: Malazan `cadre_rush` `attack.minArmyPop`; malazan.md "What 16 and 18 cost on the `cadre_rush` pairings" |
| Fixed by | D42: malazan.md "The Fast Age II wave size on Normal and Hard (BUG-1851, BUG-1963, D42, 2026-11-29)"; `Content/D42CadreRushRuleReportTests` |

## Repro
1. `dotnet test sim/Rts.Sim.Tests --filter "FullyQualifiedName~D40CadreRushHardPairsQaStressTests"` (Stress, about 50 s
   on six threads). It plays D40's nine-run pairs table (`cadre_rush` against each Whirlwind opening, each pairing's three
   smallest seeds in 1-500, menu map, 20 minutes) at **Hard v Hard**, at 18 / 1,332 (a copy) and the shipped 16 / 1,184.
2. The seeds are the same as at Normal (13, 16, 17 / 7, 8, 14 / 20, 24, 27).

## Expected
malazan.md's recommendation ("keep 16 and re-state the rule": "On all nine `cadre_rush` pairing seeds, 16 loses as many
Malazan sides as 18 does ... It also sends every first wave sooner and destroys the Whirlwind twice where 18 never does")
holds on both difficulties that play `cadre_rush` (Easy plays `standard` only; the page says "Hard was not measured").

## Actual
On Hard (head a1aa8ae9, the game and sim files of `6db9701e`):

| wave | Malazan sides that wave | Malazan waves | Malazan destroyed | Whirlwind destroyed |
| --- | --- | --- | --- | --- |
| 18 / 1,332 | 7 of 9 | 11 | 2: `raider_rush` 8 (13:38), `holy_war` 24 (19:27) | 1: `standard` 13 (19:45) |
| 16 / 1,184 | 7 of 9 | 14 | 3: `raider_rush` 8 (13:38), `holy_war` 24 (19:27), **`holy_war` 27 (18:06)** | 1: `standard` 13 (14:28) |

- `holy_war` seed 27 is clearly worse at 16 on Hard: 3 waves from 9:18 and destroyed at 18:06, against 1 wave from 10:35
  and standing at 20:00 at 18.
- The proposed re-statement ("no more Malazan sides destroyed over the nine pairing seeds than at 18") would **not** pick
  16 on Hard (3 against 2).
- The first wave is not sooner on every seed: `raider_rush` seed 7 waves at 12:34 at both values.
- The Whirlwind-defeat argument does not carry over: one defeat at each value (sooner at 16).

## Notes
- Normal's table on the page is right (QA re-ran it cell for cell on a clean clone); the gap is the second difficulty.
- The re-stated rule would need to say which difficulty (or both) it reads before the owner adopts it.
- Full Hard rows are in the QA report `studio/qa/2026-11-28-0327-D40.md`.

## Fix (D42, 2026-11-29)
D42 measured the threshold table and the nine pairing seeds at Hard v Hard on `93e88b22` (pinned on malazan.md). At
Hard, 16 loses one more Malazan side than 18 (`holy_war` seed 27, 18:06), as QA found; read together with Normal (5
against 4 over 18 matches) that is the one side in eighteen the re-stated rule allows, so 16 stays.
