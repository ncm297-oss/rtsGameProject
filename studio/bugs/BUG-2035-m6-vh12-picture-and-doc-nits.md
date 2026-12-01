# BUG-2035: M6-VH12 nits: the own-beside-found-enemy picture stacks the capsule on the figures; a docs/04 sentence overstates the hidden machine's tint; leftover KNOWN helper

| Field | Value |
| --- | --- |
| Severity | S4 |
| Status | open |
| Found | 2026-12-01-0345, task M6-VH12 (QA) |
| System | view tests (`StealthViewTest` pictures, `QaM6V29Test`), docs/04 |
| Fixed by | |

## Repro
1. `& $env:GODOT --path game res://tests/StealthViewTest.tscn -- --shots <dir>`; open
   `stealth-own-vs-found-enemy-sand-1-3.png`.
2. Read docs/04 "Clean-up (M6-VH12)", "What it looks like".
3. Read `game/tests/QaM6V29Test.cs`.

## Expected
1. Each column (own, found enemy) shows its three hidden units side by side, each readable on its own.
2. docs/04 says what the pictures show at real size.
3. No dead code left from the KNOWN rows.

## Actual
1. The column is Heavy, capsule, Heavy at 2.2 m spacing; at zoom 40 the capsule (the largest) covers most of both Heavies,
   so the figures the criterion is about are half hidden behind it. Spacing them 3 m or more apart (or the capsule beside)
   would make the picture judge the figures.
2. "a hidden machine keeps a tint on its team panels": at real size the hidden Catapults are the same brown in all eight
   colours on sand and the same green-brown on the upland; the tint is visible at 3x only (BUG-2034).
3. `QaM6V29Test.Known(...)` and its `--strict` flag no longer have a caller (both KNOWN rows became checks); the summary
   still documents "QA M6-V29 KNOWN" lines and `-- --strict`.

## Notes
Item 2 belongs with BUG-2034's decision. Brief criterion 7 says "156 scenes": the tree had 157 before this QA pass
(the developer added none) and 159 with QA's `QaM6VH12DrawTest` and `QaM6VH12SwingTest`.
