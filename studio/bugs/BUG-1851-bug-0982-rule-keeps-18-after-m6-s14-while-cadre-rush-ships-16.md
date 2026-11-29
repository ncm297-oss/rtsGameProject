# BUG-1851: After M6-S14 the BUG-0982 rule keeps 18 pop while `cadre_rush` ships 16 (seed 8 now falls at 16 pop)

| Field | Value |
| --- | --- |
| Severity | S3 (a balance claim on malazan.md and two pins no longer hold; no rule is broken) |
| Status | fixed (D42, 2026-11-29: the rule re-stated to read Normal and Hard together, docs/01 2026-11-28 (f) (4), picks 16, the shipped value; no data change) |
| Found | 2026-11-26-1847, task M6-S14 (the pin move) |
| System | data balance: Malazan `cadre_rush` `attack.minArmyPop`; tests `Content/AiOpeningPairsReportTests.Bug0982_*`, `QA/Content/DR35ProsePinQaTests.Malazan_Bug0982Prose_*`, `QA/Content/DH6ThresholdQaTests.Bug0982_KeepEighteen_*` |
| Fixed by | D42: `Content/CadreRushRule` (the re-stated rule), `Content/D42CadreRushRuleReportTests` (both difficulties' tables), `Content/D42CadreRushRuleTests`; the three rows `Content/AiOpeningPairsReportTests.Bug0982_*`, `QA/Content/DH6ThresholdQaTests.Bug0982_KeepEighteen_*`, `QA/Content/DR35ProsePinQaTests.Malazan_Bug0982Prose_*` assert that the rule's pick is the shipped value; the allowance `Bug1851RuleAgainstFile` is gone |

## Repro
1. `dotnet test sim/Rts.Sim.Tests --filter "FullyQualifiedName~Bug0982"` (the two skipped rows: remove the Skip first).
2. The report (malazan.md "Fast Age II against the raider rush", re-printed by M6-S14): at 16 pop seed 8 sends one wave (7:02)
   and is destroyed at 17:49; at 14 pop seed 8 is destroyed at 16:21; at 18 pop seeds 7 and 8 stand. The rule picks 18.

## Expected
The re-stated rule (D33, BUG-1524) picks the shipped value, or the data track re-measures and decides.

## Actual
"BUG-0982's rule now picks 18 pop but cadre_rush ships 16". M6-S14 skipped the report's pick row and the page prose row with
this id (both handed to it, rule 68) and re-printed the table; `QA/Content/DH6ThresholdQaTests.Bug0982_KeepEighteen_HoldsOnTwoMoreSeeds`
(not handed) is red in the Stress category ("Expected 36, Actual 32").

## Notes
- The sim's M6-S14 changed AI play (the worker floor, the hunt's resume, the rally point's memory); no number was tuned.

## D40 (2026-11-28): re-measured, re-stated, rows switched back on
- Measured on `bb17bf3b` (the game and sim files of `6db9701e`, the sim of M6-S15). Levers varied (rule 78):
  `attack.minArmyPop` 14 / 16 / 18 with its `minArmyCost` (the Age I mix's cost at that pop, rounded down) only.
- The threshold table (seeds 7, 8, 14) is M6-S14's but for seed 7's peaks (56 / 48 / 66, were 57 / 49 / 65). The rule
  picks 18 (16 and 14 lose seed 8: 17:49, 16:21). QA's five seeds (18 and 23 added): seed 18 no wave, no Age II,
  destroyed 11:58 (peak 7), seed 23 no wave, Age II 8:22, destroyed 13:16 (peak 9), at every threshold; the rule over
  five seeds picks 18 too.
- The allowance: `Content/AiOpeningPairsReportTests.Bug1851RuleAgainstFile = (RulePicks 18, Ships 16)`, asserted
  exactly by `AiOpeningPairsReportTests.Bug0982_CadreRushVersusRaiderRush_WaveThresholdTable`,
  `QA/Content/DH6ThresholdQaTests.Bug0982_KeepEighteen_HoldsOnTwoMoreSeeds` and
  `QA/Content/DR35ProsePinQaTests.Malazan_Bug0982Prose_MatchesTheThresholdTable` (the last computes the pick from the
  page's table). On a JSON copy with `cadre_rush` forged to 18 / 1,332 (description "18") all three go red on it.
- The cost table on the nine `cadre_rush` pairing seeds at 18 / 16 / 14 (new Stress row
  `AiOpeningPairsReportTests.Bug0982_CadreRushPairs_SixteenAgainstEighteen_Table`, pinned to malazan.md): Malazan sides
  destroyed 2 / 2 / 3, Whirlwind sides destroyed 0 / 2 / 1, Malazan waves 25 / 24 / 31; at 16 every first wave comes 5-94 s
  sooner than at 18. `raider_rush` seed 8 is better at 18, `holy_war` seed 24 at 16.
- Recommendation (malazan.md, under the threshold table): keep 16 and re-state the rule's "no seed lost" test over the
  nine pairing seeds ("no more Malazan sides destroyed than at 18"), which picks 16 on today's tables (14 loses three).
  The alternative ships 18 / 1,332 and the description's "18" in a pin-move session.

## Fix (D42, 2026-11-29)
Measured on `93e88b22` at 18, 16 and 14 pop, Normal v Normal and Hard v Hard: Normal's two tables equal D40's; at Hard
the pairings fall on the same seeds. The re-stated rule (malazan.md "The rule"): 16 passes (seed 8 waves at 7:02, Age II
no later than at 18 on the three seeds, 5 Malazan sides destroyed over the 18 pairing matches against 4 at 18), so the
shipped 16 stays; 14 fails (6 against 4). No Malazan byte changed (`git diff 93e88b22 -- game/data/factions/malazan` is
empty). One reading question is left to the Producer (malazan.md D42 section, Question 1): read with Hard's threshold
table too, seed 8 waves at no threshold at Hard (18 included), and the rule falls to "else 18".
