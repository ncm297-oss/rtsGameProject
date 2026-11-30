# BUG-1966: teblor.md and an AI pin's summary still say the Teblor Normal expansion is due at 480 s (8:00) after D42 moved it to 8:45

| Field | Value |
| --- | --- |
| Severity | S3 |
| Status | fixed |
| Found | 2026-11-28-2357, task D42 (QA) |
| System | docs (teblor.md), content test comments |
| Fixed by | D-H12: the two teblor.md sentences say the shipped times; `Content/TeblorExpandTimeTests` holds them to `ai.json`; the F row's summary rewritten |

## Repro
1. On the D42 branch (`86e9bbc9`), read `docs/factions/teblor.md`:
   - "Difficulty", the paragraph above the table (line 482): "**expands after** is the earliest match time the AI expands
     (the order's `expand` step, due at Normal's 480 s, also waits for it)".
   - "AI build order (Normal)", "Why the expansion waited (D32 ...)", lines 443-444: "(since D33 the Breakers Hall is due
     at 9:00, and since D34 the Anointing at 10:00; nothing but the expansion is due at 8:00 still)".
2. Read `sim/Rts.Sim.Tests/Content/AiContentTests.cs` line 555 (the summary of the F row): "the expand step is at Normal's
   `expandAfter`, once".
3. Compare with the shipped `game/data/factions/teblor/ai.json`: Normal's `buildOrder` expand step is `time 525` (8:45),
   the Breakers Hall `time 570` (9:30); D42 changed the F row's code to "due when its 'Why' says, never before
   expandAfter".

## Expected
CLAUDE.md "Definition of done" 4 and the D42 brief's criterion 5: a page sentence about today's plan does not state a
figure the shipped file contradicts (dated older sections stay as records), and a test's summary says what it checks.

## Actual
The two teblor.md sentences are in current (undated) sections and describe the Normal list as due at 480 s / 8:00 with
the hall at 9:00; Normal's list is now 525 s / 9:30 (Easy's and Hard's expand steps are still at 480 s, so the first
sentence is true of them, not of "the order"). The AiContentTests summary describes the pin D42 replaced.

## Notes
Words only; no number in data or code is wrong. Not caught by any pin (the D42 pins read the step tables, the measured
tables and the section the developer wrote). Fix with the next data task that touches teblor.md: "the Normal list's
`expand` step, due at 8:45 since D42 (Easy's and Hard's at 480 s), also waits for it", the 443-444 parenthesis brought to
D42's times or marked as D32's, and the F row's summary matching its new check.

## Fix (D-H12, developer)
- teblor.md "Difficulty": "(each build order's `expand` step also waits for it: due at 525 s on Normal since D42, and at
  480 s on Easy and Hard)".
- teblor.md "Why the expansion waited": the parenthesis marked as D32's times, then "Since D42 Normal's expansion is due at
  8:45 and Normal's Breakers Hall at 9:30; Easy's and Hard's expansions are due at 8:00".
- `Content/AiContentTests` F's summary says what the row checks since D42 (one expand step a list, due when its "Why" says,
  never before Normal's `expandAfter`).
- New row `Content/TeblorExpandTimeTests`: reads each difficulty's expand time and Normal's Breakers Hall time from the
  loaded file (a difficulty's `buildOrders` entry, else `buildOrder`) and holds both sentences to them; red on the old
  sentences (7 problems, every difficulty "stated 0 times"), and on page copies / moved file times (11 probe rows).
