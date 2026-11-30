# BUG-1968: D43's load-and-compare row does not read the Wraith's "row as it will be written" paragraph

| Field | Value |
| --- | --- |
| Severity | S3 (a test gap; the page is right today, no data or rule is wrong) |
| Status | fixed |
| Found | 2026-11-29-0917, task D43 (QA focus 3: change each number on a page copy once) |
| System | content tests (`Content/ShadowSummonPage`, `Content/ShadowSummonPagePinTests`), `docs/factions/shadow.md` "Summoned unit" |
| Fixed by | D-H12: `ShadowSummonPagePinTests.Problems` reads the paragraph and the family; QA's five probes un-skipped |

## Repro
1. Remove the `Skip` from `QA/Content/D43QaTests.ANumberChangedInTheRowAsItWillBeWritten_IsNamed`.
2. `dotnet test sim/Rts.Sim.Tests --filter "FullyQualifiedName~ANumberChangedInTheRowAsItWillBeWritten"`
3. Each row edits one number of the paragraph "The row as it will be written (docs/03 ...)" under "### Summoned unit"
   (`hp` 40 -> 45, `"value": 8` -> 9, `speed` 4.5 -> 5.0, `sight` 12 -> 14, `"cooldown": 1.5` -> 2.0) and asks
   `ShadowSummonPagePinTests.Problems` for a problem.

## Expected
D43's QA focus (3): "change each number on a page copy once; a number the row does not notice is a finding." The paragraph is
the Wraith's `units.json` row written out field by field, the text the roster task will copy, so a number changed there
should be named as the same number changed in the table is.

## Actual
All five rows fail: `Problems` returns no problem for any of them (5 / 5 red with the Skip removed, run 2026-11-29).
`ShadowSummonPage.WraithRow` builds the row from the "Summoned unit" table and docs/03's block only; the paragraph is never
read, so it can drift from the table and from docs/03 with every content test green.

Smaller, same family (numbers the page writes that no row reads):
- The Wraith table's `Targets` cell: the copy is written from it and compared with what it loaded (always equal), and the
  docs/03 comparison leaves `targets` out; "all" -> "ground" goes unnoticed.
- "Free and brief: ... gone after 20 s" and the Schema gaps row "Summon Wraiths: 3 units beside the caster for 20 s, 1.0 s
  cast, 50 s cooldown".
- The Owner review description's "3" and "20 seconds" (the developer's page Question 2: the description check reads no
  spawn effect).

## Notes
Cheapest fix: parse the paragraph's field pairs (the same `FieldPair` regex `SummonFields` uses, plus the inline `attack`
JSON) and compare each with the table row, or drop the numbers from the paragraph and point at the table. Not a blocker:
every number listed in the brief is pinned in the table, the Abilities row and the bullet.

## Fix (D-H12, developer)
- `Content/ShadowSummonPage`: `RowAsWrittenText` / `RowAsWrittenFields` read the "The row as it will be written" paragraph's
  field pairs and its inline `attack` block as JSON.
- `Content/ShadowSummonPagePinTests.Problems`: each field of the paragraph (`id`, `slot`, `hp`, `armor`, `armorClass`,
  `attack.value` / `type` / `cooldown` / `range` / `windup` / `targets`, `speed`, `sight`, `radius`, and any other pair it
  writes) is held to the table row (`WraithRow`, whose `windup` and `radius` are docs/03's); its "melee is 0.5 m edge to edge"
  to the data format's melee and its "The 20 s lifetime" to the table's Lifetime. The Targets cell is held to docs/03 (no
  `targets` = "all"). Against the loaded definitions: "gone after 20 s", the bullet's "20 s is the spawn's `lifetime`", the
  Schema gaps row's count, lifetime, cast and cooldown, and both Owner review descriptions (a number before "Wraiths" is the
  spawn's count, before "seconds" its lifetime, any other number is named as unread).
- Regression rows: `QA/Content/D43QaTests.ANumberChangedInTheRowAsItWillBeWritten_IsNamed` (5, un-skipped);
  `Content/ShadowSummonPagePinTests.ANumberWrittenAgainOnThePage_IsNamed` (26) and two new
  `ANumberChangedOnThePage_IsNamed` rows (Targets "ground", the bullet's spawn lifetime). Red before the fix: 32 of 50 failed
  in the filtered run (every new row and QA's five), then green.
