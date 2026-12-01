# BUG-2026: M8-7 fix round 1 wording: "every other name is today's" skips the new JSON fields; Question 3's parenthetical reads backwards

| Field | Value |
| --- | --- |
| Severity | S4 |
| Status | open |
| Found | 2026-12-01-0345, task M8-7 (re-check, fix round 1) |
| System | docs/03 (Design (M8-7): the Shadow computer player; Questions for the Producer (M8-7)) |
| Fixed by | |

## Repro
1. docs/03 line ~17920, "Names that are new with a rule": the sentence that ends the list says "Every other name cited is
   today's code or data." It lists only C# names. Run every camelCase name in backticks in lines 17911-18130 against
   `sim/Rts.Sim` and `game/data`. Nine names are found in neither: `armyPop`, `nearReach`, `abilityTargets`, `targetSlots`,
   `minCarried`, `forestReach`, `hideFor`, `fleeRadius`, `giveUpAfter`.
2. docs/03 Question 3 (~18100): "Counting hunts adds the long hunting gaps (M2 73,340-86,130, M3 63,940-86,200), where
   the waves-only condition never holds (M3's whole gap; most of M2's)."

## Expected
1. The sentence should say that the proposed `ai.json` fields are new too. Each of these fields is introduced as new
   (optional) in its rule's *Data:* item, so a reader is not misled about today's code. Only the summary sentence
   overclaims.
2. The parenthetical should qualify what the with-hunts condition covers. The probe's M2 rows show that the waves-only
   condition holds on none of 73,340-86,130 (no waves-only run between 72,790-73,330 and 92,380-93,780). The B reading
   above it says this correctly ("holds on no think").

## Actual
1. The sentence says all other names exist. Nine proposed JSON field names do not.
2. Read literally, "never holds (... most of M2's)" says the waves-only condition holds on part of M2's gap. It does not.
   What the parenthetical means is that the with-hunts condition covers all of M3's gap and 73,340-78,130 plus
   81,300-84,700 of M2's.

## Notes
These are wording issues only. All the numbers match the probe's printed rows (`HuntFindProbeTests.M2_` and `.M3_`,
Release, re-run 2026-12-01).
