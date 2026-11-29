# BUG-1964: D40 small gaps: a loose Hard sentence on teblor.md, docs/03's "stay skipped", and two limit phrasings the narrowed reader no longer reads

| Field | Value |
| --- | --- |
| Severity | S4 |
| Status | fixed (item 1: D42, 2026-11-29; item 2: not a bug, docs/01 2026-11-28 (c) (5); item 3: D41) |
| Found | 2026-11-28-0327, task D40 (QA) |
| System | docs (teblor.md, docs/03), test tooling (`Content/UnitLimitText`) |
| Fixed by | item 3: D41 (2026-11-28-1607, page only); item 2: not a bug (docs/01 2026-11-28 (c) (5)); item 1: D42 (teblor.md "What moved", Hard: "Five to seven seats fewer") |

## Repro
1. teblor.md "The unit mix, re-measured (BUG-1853, D40, 2026-11-28)", "What moved": "**Hard.** One to seven seats fewer
   on every unit figure and on the Anointing". The table: Shaman 23 -> 17 (6), Breaker 40 -> 33 (7), Rider 42 -> 36 (6),
   War-dog 47 -> 42 (5), Anointing 25 -> 20 (5). The range is five to seven, not one to seven.
2. docs/03 still says the D38 and BUG-1851 rows "stay skipped" (`Grep "stay skipped" docs/03-technical-design.md`: lines
   1027, 12895, 15827, 16132; the developer named three of them). D40 un-skipped all five. docs/03 is the sim track's page,
   so this is for the sim's next docs edit.
3. `UnitLimitText.Stated("No more than 7 Hounds are alive at once.")` and `Stated("At most 7 Hounds living at once.")`
   (a noun other than the unit's own name) read **no** limit since D40's BUG-1920 fix; before it both read 7. A unit
   without `maxAlive` whose description says either would now pass the limit pins silently. shadow.md's paragraph states
   the new rule ("another noun as the subject of the verb 'live'"), and no shipped description uses either phrasing
   (`game/data` has no "alive" / "living"), so nothing is wrong today.

## Expected
1. "Five to seven seats fewer".
2. docs/03 says the rows are on again since D40.
3. Either reading is defensible; the trade (target counts vs. stand-in limits) is now written once on shadow.md. Keep it in
   mind if a description is ever written with "are alive" after another noun.

## Actual
As in Repro.

## Notes
- Item 3 (D41): shadow.md "Owner review (D-R38, proposed)" now quotes both wordings as no longer read, says why ("are
  alive" / "living" after another noun reads as targets), that on the Hound itself both still read ("Hounds" is its own
  name), and that a limit is written one of the three ways. No reader change: `Content/UnitLimitText` is untouched. Pinned
  by `Content/ShadowStepPagePinTests.TheLimitParagraph_NamesAWordingTheReaderNoLongerReads` (the page quotes each wording,
  and the reader reads none with no unit name or on the War-dog, 7 on the Hound of Shadow).
- Also seen, pre-existing (not D40): `QA/Content/DH6ThresholdQaTests` prints a Whirlwind defeat as "defeated 0:00"
  (`Sec(IsDefeated ? 0 : -1)`), which reads as a time; a print-only quirk.

## Fix, item 1 (D42, 2026-11-29)
teblor.md "The unit mix, re-measured (BUG-1853, D40)", "What moved": the Hard bullet reads "Five to seven seats fewer on
every unit figure and on the Anointing", with a note that D42 corrected it.
