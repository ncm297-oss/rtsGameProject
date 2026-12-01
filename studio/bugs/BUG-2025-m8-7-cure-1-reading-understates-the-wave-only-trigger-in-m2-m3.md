# BUG-2025: M8-7's reading says cure 1 (waves only) barely touches M2 / M3; its own rows show 40-53 units taken in

| Field | Value |
| --- | --- |
| Severity | S3 |
| Status | fixed |
| Found | 2026-12-01-0345, task M8-7 |
| System | docs/03 "Implementation (M8-7)" B reading; "Questions for the Producer (M8-7)" item 3 |
| Fixed by | M8-7 fix round 1 (0da3bd2d): the docs/03 B reading gains the M2/M3 waves-only / with-hunts table as printed; the reading and Question 3 (with its recommendation) are rewritten. QA re-check 2026-12-01-0345: every run, count and most in the table matches a fresh Release run of HuntFindProbeTests.M2_ / .M3_ (end 105,094 64256DA2A8241836 / 90,357 4FF2B59C634CF8F7); a wording nit is left in BUG-2026 (S4) |

## Repro
1. `dotnet build sim/Rts.Sim.Tests -c Release`, then
   `dotnet test sim/Rts.Sim.Tests -c Release --no-build --filter "FullyQualifiedName~HuntFindProbeTests.M2_" --logger "console;verbosity=detailed"`
   (and `.M3_`).
2. Read `B: SEAT 0 (wins)`, the "a wave out (not a hunt)" block.

## Expected
The docs' reading of the waves-only trigger in M2 / M3 follows from the printed rows.

## Actual
docs/03 (B reading): "waves only, 203 / 118 thinks from T0 (the winners mostly hunt); with hunts, 3,095 / 2,003 thinks
with up to 42 / 53 army units at home, so cure 1 moves M2 / M3 only if it reinforces hunts too." Question 3: "As
written (waves only) it touches M2 / M3 little".

The waves-only rows, as printed:
- M2: first from T0 at **64,350 with 41 free non-members** (53 pop) beside 12 members; runs 64,570, 72,790-73,330
  (55 thinks, 41-42 units); "most 42". 64,350 is before the 67,000 divergence the A section names.
- M3: first from T0 at **47,380 with 9**, then 63,580-63,920 (18 thinks, 40-41 units), 86,220 (41), 89,240-90,180
  (48 thinks, 52-53); "most 53". 47,380 is before the 53,120 divergence the A section names.

So the waves-only trigger already fires in both matches before their first divergence, and would take in about as
many units ("most 42 / 53") as the with-hunts count. "Up to 42 / 53" is attributed to hunts only, and "moves M2 / M3
only if it reinforces hunts too" does not follow. Few thinks is not few units: one think that fires sends the whole
free army.

## Notes
Not a claim about today's code; a misreading of the probe's own table that feeds Question 3's recommendation and the
bar cure 1's task will be measured against. Fix: restate the M2 / M3 waves-only figures (first tick, units at it,
most) and reword Question 3.
