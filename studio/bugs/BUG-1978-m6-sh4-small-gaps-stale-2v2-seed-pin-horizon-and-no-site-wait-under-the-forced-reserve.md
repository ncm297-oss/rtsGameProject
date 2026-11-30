# BUG-1978: M6-SH4 small gaps: docs/05 still names the 2v2 criterion row as seed 1, a pin row that stopped ending is not called one, and the forced step's no-site wait holds the other builds

| Field | Value |
| --- | --- |
| Severity | S4 (words and a code-reading risk; nothing seen to break in play) |
| Status | open |
| Found | 2026-11-29-0917, task M6-SH4 (QA, tier full) |
| System | docs (docs/05 "pins as they stand", docs/03 "Implementation (M6-SH4)" pin list); AI build order (`BuildOrderExecutor.NameForcedReserve`) |
| Fixed by | |

## Repro
1. `grep -n "2v2" docs/05-roadmap.md` on ae49c409: the "pins as they stand" text still names Vathar Crossing seed 1 for the 2v2
   criterion row; `Ai/MatchCriterionTests` now plays seed 3 (BUG-1974, rule 45). The developer left it (the Producer's file).
2. docs/03 "Implementation (M6-SH4)", the pin list: `QA/NonHardMatchPinQaTests` Pale Hills seed 1 Normal moved from
   `BA76E12A86E87FD6 26594 2342` (the match ended at 26,594) to `59F880F0B0558BA8 36000 4758` (open at the row's 36,000
   horizon). It is the same match as the Pale Hills criterion row (ends at 40,044, inside 72,000), but the pin row itself
   stopped ending inside its horizon and the list calls it only "moved by A".
3. Code reading, `BuildOrderExecutor.NameForcedReserve`: it skips done, pending, non-army, `noReserve` and not-yet-due steps,
   but not a step inside its `StepNoSiteUntil` wait. The step loop does skip that step (`if (ai.Now < board.StepNoSiteUntil[i])
   continue;`), so for `NoSiteRetryThinks` thinks after a failed site search the forced reserve stays named on a step that
   is not tried, and every other build step and the economy's house pay only above its price. If the army building never
   finds a site near the hall (while `CanPlaceAnywhere` still says yes, so `Reservable` passes), the seat carries the price
   as a standing tax for good. Not a lock (other builds still go once the bank is above the reserve plus their price), and
   not seen: QA's invariant watch on the three maps' two-seat seeds 1-8 found no forced run longer than 33 thinks.

## Expected
1. docs/05 names seed 3 (or points at `MatchCriterionTests`).
2. The pin list says plainly that the row no longer ends inside its horizon (with the criterion row's figure beside it).
3. Either the forced step is not named while it waits out a failed site search, or docs/03 says the hold applies then too.

## Actual
As in Repro.

## Notes
- Items 1 and 2 are words; item 3 is a candidate for the next AI hardening, with a staged row (a base crowded so no army
  building fits within the search ring of the hall while one fits elsewhere on the map).
- **Developer, fix round 1 (2026-11-29-0917):** item 2 done in docs/03 (the `NonHardMatchPinQaTests` pin line says the Pale Hills
  seed 1 Normal row no longer ends inside its 36,000 horizon, with the criterion row's 40,044 beside it). Item 3 done the docs
  way: docs/03 A says the hold applies during the forced step's no-site wait too, and question 6 recommends the one-line skip
  for the next AI hardening (a behaviour change to A needs the full pin re-measure). Item 1 is the Producer's file (docs/05), left.
- **QA re-check, fix round 1 (2026-11-29-0917, HEAD 4b916308):** item 2 verified in docs/03 (pin line names the 36,000 horizon
  and the criterion row's 40,044). Item 3 verified as documented, not coded: `BuildOrderExecutor.NameForcedReserve` indeed
  does not read `StepNoSiteUntil` (the loop skips at line 106); the docs' "no forced run longer than 33 thinks" is QA's figure.
  Item 1 still open (Producer, docs/05). Two new wording nits in docs/03 "Implementation (M6-SH4)" from the fix round:
  (4) the BUG-1974 per-item text says "From about 41,000 seat 0 stands with 25 units and its army buildings, yet seat 3's last
  12 buildings stand until 82,398": at 40,000 seat 3 has 51 units and 20 buildings (seat 0 24); it falls to 5 units / 16
  buildings only by 64,000 (QA probe, see BUG-1974), so the "winner not finishing" tail is ~64,000-82,398, not from 41,000;
  (5) the new question is numbered 6 but placed between questions 2 and 3.
