# BUG-1990: teblor.md's Easy build-order table still quotes Normal's pre-D42 Carver and Shamans' Circle times

| Field | Value |
| --- | --- |
| Severity | S3 (words only, the same class as BUG-1966; no data or code number is wrong) |
| Status | fixed (D44, 2026-11-30) |
| Found | 2026-11-29-2217, task D-H12 (QA focus 3: any other undated sentence on teblor.md that the shipped `ai.json` contradicts) |
| System | docs (`docs/factions/teblor.md` "AI build order (Normal)" > "Easy's build order" table) |
| Fixed by | D44: the two cells now read "(Normal's 10:30)" and "(Normal's 9:30)"; `QA/Content/DH12QaTests.TheEasyTablesQuoteOfNormalsTime_IsTheShippedNormalTime` un-skipped, green |

## Repro
1. Read `docs/factions/teblor.md`, the Easy table under "**Easy's build order (`buildOrders.easy` ...)**" (undated
   section; lines 341 and 343 at D-H12's head `8d5d7cf4`):
   - step 19: "The Forge at 9:00 (**Normal's 10:00**): the Anointing's lever on Easy (D36)"
   - step 21: "Shamans, at 10:00 (**Normal's 9:00**), ahead of the Rider in the file"
2. Read the shipped `game/data/factions/teblor/ai.json`, `standard`'s `buildOrder` (Normal, D42's Nc):
   `teblor_bloodwood_carver` `time 630` (10:30), `teblor_shamans_circle` `time 570` (9:30). The Normal table on the
   same page says so too (steps 19 and 26: "at 10:30 (D42; was 10:00)", "at 9:30 (D42; was 9:00)").
3. Or un-skip `QA/Content/DH12QaTests.TheEasyTablesQuoteOfNormalsTime_IsTheShippedNormalTime` (reads Normal's times
   from the loaded file): both rows red, "Expected 10:30, Actual 10:00" and "Expected 9:30, Actual 9:00".

## Expected
An undated sentence about today's plans does not state a time the shipped file contradicts (BUG-1966's rule): the two
cells say "(Normal's 10:30)" and "(Normal's 9:30)", or mark the comparison as D38's.

## Actual
The two cells give D38's Normal times; D42 moved both. No pin reads a cross-difficulty quote in a "Why" cell
(`AiContentTests` F reads each row's own time; `Content/TeblorExpandTimeTests` reads the two expansion sentences only).

## Notes
Found while checking D-H12's BUG-1966 fix, which was scoped to two sentences; every other undated time on teblor.md
(the Normal, Easy and Hard tables' own times, the opening paragraph, "Difficulty") agrees with the shipped file. Fix
with the next data task that touches teblor.md; un-skip QA's row as the regression test.
