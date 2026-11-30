# BUG-1977: D42's cadre-rush rule report goes red after M6-SH4 A: three Hard cells of malazan.md moved (skipped for the data track)

| Field | Value |
| --- | --- |
| Severity | S3 (a measured content table no longer matches its page; the row is skipped in the repo's "re-measured by the data track" form, as the brief's criterion 12 (b) asks) |
| Status | open (for the data track: re-print the cells, then take the skip out) |
| Found | 2026-11-29-0917, task M6-SH4 (the developer named the id in the skip; no bug file came with its patch, so QA filed it) |
| System | content report `Content/D42CadreRushRuleReportTests.ThresholdAndPairingTables_NormalAndHard_Report`; `docs/factions/malazan.md` D42 Hard pairing table and its "over the nine seeds" summary |
| Fixed by | |

## Repro
1. In a scratch copy of the M6-SH4 tree, change the row's `[Fact(Skip = "BUG-1977: ...")]` back to `[Fact]`.
2. `dotnet test sim/Rts.Sim.Tests -c Release --filter "FullyQualifiedName~D42CadreRushRuleReportTests"` (about 2 minutes).

## Expected
The Hard pairing table and its summary equal malazan.md's D42 cells, as on the base 47efdca2.

## Actual
QA's run (2026-11-29, scratch clone of ae49c409): red on the Hard pairing table. Moved cells (page -> measured):
- `18 / 1,332 | standard | 13`, Whirlwind defeated at: 19:45 -> **19:36**
- `14 / 1,036 | standard | 13`, Whirlwind defeated at: 14:05 -> **never**
- the Hard "over the nine seeds" summary, `14 / 1,036`, Whirlwind destroyed: 1 -> **0** (the report's own line: "Hard 14: ... Whirlwind
  destroyed 0"). The skip's text names the first two cells but not this one.

Not moved: every Malazan-destroyed cell (Hard 18: 2, 16: 3, 14: 3, as the page), so the "Fast Age II" pick stays at 16, and the
Normal tables match the page once M6-SH4's one Normal cell (14 / 1,036 holy_war 24, 19:06 -> 19:12) is re-printed.

## Notes
- Cause: M6-SH4 A (the forced reserve, BUG-1933's cure): a Whirlwind seat that has waved and lost its army buildings now saves
  for one and lives longer. Expected by the brief (criterion 12 (b)), handed to the data track.
- **Producer, 2026-11-29-2217 PLAN:** not re-measured this session. The sim's task (M6-S17) may change computer-player play in its second stage and would move these cells again (rule 41); the row stays skipped, the sim prints what its cells read on its final tree into docs/03, and the data track re-measures once in the task after.
