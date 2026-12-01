# BUG-2020: the Shadow computer player reaches Age II late on Normal (planned 7:00, measured 8:54-13:59 or never)

| Field | Value |
| --- | --- |
| Severity | S3 (balance; for M8's balance pass; no rule or number is wrong against its page) |
| Status | open |
| Found | 2026-11-30-0427, task D44 (scope F, the first measurement of the Shadow computer player) |
| System | data (`game/data/factions/shadow/ai.json` `standard`), balance |
| Fixed by | |

## Repro
1. Run `Content/ShadowShippedAiReportTests.TheShadowComputerPlayer_FirstMeasurement` by name (a Stress report; about two
   minutes in Release): the Shadow's `standard` on seat 0 against each faction's `standard`, Normal against Normal, on
   Vathar Crossing, Pale Hills and Raraku, seeds 1 and 2, to 15:00.
2. Read the Age II column (the table is on `docs/factions/shadow.md`, "First measurement of the computer player (D44,
   2026-11-30)").

## Expected
The opening's step 18 researches Age II at 7:00 (`time 420`), and the opening's plan brings K'risnan Sorcerers, Hounds and
Wraith-binding after it (steps 21-24, 8:30-10:30).

## Actual
On Normal the seat finishes Age II at 8:54-13:59, and never on Raraku against the Malazan or the Whirlwind (4 of 24
matches). A K'risnan Sorcerer or a Hound is alive at 15:00 in 12 of 24 (never against the Malazan); Wraith-binding is in by
15:00 in 12 of 24. Gold is the bank that runs short: under 100 gold for 73-643 of the 720 seconds from 3:00 to 15:00. The
first wave holds (6:17-7:07, 18-20 army pop, every match). Of the three matches played to their end the Shadow lost two
(the Malazan on Vathar Crossing at 21:31, the Whirlwind on Pale Hills at 32:46) and won one (the Teblor on Raraku, 18:36).

## Notes
D44 shipped the page's plan as written (no balance pass in that task) and narrowed the opening's player-facing description
to what the measurement shows ("Warrior Lodge, Archer's Shade and Shadow Kennels first, then a wave at 18 army pop."; the
"then Age II brings K'risnan Sorcerers and Hounds" promise was taken out). Levers for the balance pass, none measured: the
Age I mix's gold weight (the Archer's 45 gold, the Stalker's 95), the wave at 18 pop and 1,516 gold + wood (it spends the
Age II money first), and the Thrall Camp's place (step 3, wood). Seeds 1 and 2 play the same match on each named map (every
seat has one opening), so a search wants more maps or the generated map.

**QA re-check (2026-11-30-2120):** confirmed. `Content/ShadowShippedAiReportTests.TheShadowComputerPlayer_FirstMeasurement`
re-run by name in Release on `f8d5105e` prints all 32 rows of shadow.md's table cell for cell (Age II, waves, units, Hounds,
Wraith-binding, casts, short / starved / idle, and the three results: lost 21:31, lost 32:46, won 18:36).
`QA/Content/D44ShadowAiQaStressTests` adds the Shadow on Hard to the end on Vathar Crossing seed 1: lost to the Malazan at
16:34, to the Whirlwind at 18:12 and to the Shadow at 24:28, beat the Teblor at 25:23; the longest stretch with no command
while it held 50 gold and a finished Edur Longhall was 569 ticks (no seat sat still).
