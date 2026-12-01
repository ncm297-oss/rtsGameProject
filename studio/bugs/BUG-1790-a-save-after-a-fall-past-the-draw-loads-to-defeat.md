# BUG-1790: A side that falls after the draw reads Draw live but Defeat after loading a save taken after the fall

| Field | Value |
| --- | --- |
| Severity | S3 |
| Status | fixed (two-sided half M6-VH10; three or more sides M6-VH12, QA-verified 2026-12-01-0345) |
| Found | 2026-11-26-0207, task M6-V29 (QA) |
| System | HUD: match result (`Match.ResultFor`) |
| Fixed by | M6-VH10 (2026-11-26-1847, view track): two sides; M6-VH12 (2026-12-01-0345, view track): any number of sides |

## Repro
1. `& $env:GODOT --headless --path game res://tests/QaM6V29Test.tscn` (section "fall after draw"): a two-seat dev match on a
   data copy with `draw.afterSeconds` 20 and no starting gold draws at tick 401 (banner "Draw"); Continue watching; player 1
   razes player 0's hall, player 0 is out at about tick 555.
2. Live: `match.Outcome` stays Draw, one banner (correct). `Match.ResultFor(w, 0)` now returns Defeat.
3. Pause, Save, Quit to menu, Load that save: the banner reads **Defeat**. The scene prints
   `KNOWN BUG-1790: a save taken after the local player fell after the draw loads to Defeat ('Defeat'); live read Draw`.
4. The recording beside the same save, played back from the start, reads **Draw** (the latch fires on the draw tick, before
   the fall), so live and playback agree and only the load differs.

## Expected
The brief's ruling (M6-V29, docs/01 2026-11-26 (1)): a side standing at the draw gets Draw, "nobody is defeated by a draw",
"the same answer whether the result is latched live, read after loading a save, or reached in replay playback"; the QA focus
adds "the sim says a draw is final: the view must too".

## Actual
`ResultFor` computes `sideOut` from the current `IsDefeated` and returns Defeat for any drawn match where the side is out
now, without knowing whether it fell before or after the draw. A loaded match latches on its first tick after the load, so
a save taken after the fall reads Defeat.

## Notes
- Reachability: low. After the draw the AI seats stand down (`View.MatchOver`), so the local side has to lose its last unit
  and last production building afterwards (walking into a tower, a summon expiring, a human seat in a dev match), then save
  and load. The developer flagged it (docs/03 "Implementation (M6-V29)" Question 1).
- docs/03 Question 1 says "a recording watched past it reads Defeat"; measured, playback reads Draw (point 4). The doc
  sentence should be corrected whatever the Producer decides.
- A view-only fix covers the common case: with exactly two sides, a drawn match can only be drawn while both stand
  (`TwoSidesStand`), so a side that is out in a drawn two-sided match fell after the draw and should read Draw. Three or
  more sides need the sim's per-seat defeat tick (the developer's suggested request).
- The stats screen shows the fallen seat's "Defeated at" time (0:27 after a 0:20 draw); that is the sim's fact and names no
  winner, so it is not part of this bug.

## Fix (M6-VH10, the two-sided half)
`Match.ResultFor` reads a drawn match with exactly two sides (`Match.SidesThatBuilt`: the sides among the players that
ever built, as the sim counts them) as Draw for both, whoever is out now: the sim draws only while two sides stand, so with
two sides a side that is out fell after the draw. Read from the sim's state only, so live, a loaded save and playback agree.
`QaM6V29Test`'s two-seat row is now a check: live, after loading the save taken after the fall, and in playback played to
the recording's end (past the fall), `ResultFor` is Draw for both players (on the base the three fail: Defeat for player 0).

## Fix (M6-VH12, three or more sides)
`Match.ResultFor` reads `World.StoodAtDraw`. A side any of whose seats stood at the draw reads Draw, live, loaded and in
playback. Rows: `game/tests/QaM6V29Test.cs` three-seat lines, `game/tests/DrawViewTest.cs` three-seat match. Red on the base.

QA (2026-12-01-0345): `game/tests/QaM6VH12DrawTest.cs` (new, red on the base): three and four seats (free-for-all and teams
1 1 0 0), seats out before and after the draw, saves at the draw, before and after each fall, every loaded sim and a replay
twin compared with live on every tick (hash, `ResultFor`, `StoodAtDraw`), plus a race of 17 rows timing seat 0's fall from
8 ticks before to 8 after the draw's tick: a fall on the would-be draw tick (401) resets the clock and reads Defeat once
the others draw (tick 801); a fall on tick 402 reads Draw. `QaM6V29Test -- --strict` and `DrawViewTest` PASS.
With three or more sides the scene still prints `QA M6-V29 KNOWN BUG-1790` (the result now, and the loaded save, read
Defeat) and `-- --strict` fails it: that half needs the sim to record which seats stood at the draw (Request 60, the sim's
next save-format change). docs/03 "Implementation (M6-V29)" Question 1's sentence about playback is corrected (Draw).
