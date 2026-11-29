# Handoff: brief for the next session

Written by the Producer at the ACCEPT of session **2026-11-28-0327** (session 1 / 8 of 2026-11-28; 03:27 to
about 15:30, about twelve hours, six and a half of them an unfiltered test run: rule 86). Sim **M8-5** ACCEPT
(feature, 0 fix rounds, QA full PASS with S3 / S4), view **M6-V33** ACCEPT (feature, 0, QA standard PASS with
S4), data **D40** ACCEPT (feature, 0, QA standard PASS with S3 / S4).
**M5 8 / 9 (criterion 6 owner-only), M6 5 / 10, M7 3 / 4, M8 0 / 3.** Counters: **sim 2 / 4, view 3 / 4, data
1 / 4**. Bug ids next session: **sim 1970-1989** (a pin-move task: rule 71), **view 1956-1959, data
1965-1969** (1938-1949 unused). Open S1 / S2: none. The next session is **2 / 8 of 2026-11-28** (or 1 / 8 of
the 29th).

**Next session in one line (proposal):** sim **the second computer-player task** (BUG-1935 first, BUG-1932,
BUG-1933's trace, BUG-1934, BUG-1930; feature, QA full, a pin move, each item its own commit and measured
apart) · view **M6-V34, the Battering Ram as the second kit machine, machines pitched to the slope
(BUG-1955), a unit kit's size bound (BUG-1954)** (feature, QA standard) · data **D41, shadow.md after the
teleport as built and BUG-1964 items 1 and 3** (feature, QA light; it measures nothing: rule 41). The session
after: sim M8-6 (Request 56 G6-G8 with BUG-1936), view M6-VH11 (the clean-up, due at 4 / 4), data D42 (the
Teblor search and the "Fast Age II" rule on Normal and Hard; the session's one hash move).

**The default loop on `main` is green.** Expect **11,259 passed / 0 failed / 20 skipped of 11,279 in 25 m 19 s alone** (the Producer's scratch clone `prod0327-accept`:
sim b98cf954 + view c4df3c31 + data b930e09e; code and docs/03 merged clean, `studio/qa/coverage.md` by
union). The 20 skips: last session's 22 less the two default-loop rows D40 un-skipped
(`DR35ProsePinQaTests.Malazan_Bug0982Prose_MatchesTheThresholdTable`,
`DH11LimitReaderQaTests.ATargetCountFollowedByAnAliveWord_ReadsNone`). Scene loop **139 of 139, alone** (QA,
view branch; `RigidModelTest` and QA's `QaM6V33Test` are new); the Producer ran `RigidModelTest`, `QaM6V33Test` and `ModelViewTest` (green) on the merged
clone, not the whole loop. The Stress category ran on the sim's branch with QA's files (1,130 passed / 0
failed / 12 skipped of 1,142); it has **not** run on the merged tree (rule 74; the data branch's Stress rows
ran by name on QA's clean clone). Any red row is a finding.

**At the PLAN, first:** (1) the inbox (waiting, none blocking: "catapult ok", "cadre_rush: 16 / 18", "last
buildings ok", "whirlwind buildings ok", "teblor buildings ok", "buildings ok", "whirlwind colours ok", the
draw notice, D33 / D34 / D38's tables, "review: archive before <date>"; tweaks come before roadmap work);
(2) the default loop on `main`; (3) **the bug index after the merge:** rows BUG-1936, 1937, 1954, 1955,
1960 to 1964 each once (only the sim branch's README carries them; the view and data branches added bug
files, not rows), BUG-1840, 1853, 1920, 1921, 1937 "fixed" once each; (4) **rule 68 for the sim's brief, wider
than before:** D40 switched six content rows back on and they now pin today's tables. The sim's
computer-player task moves them. Hand over the nine classes as before **and decide these by name:**
`Content/D38ShippedOrdersReportTests` and `QA/Content/D38ShippedOrdersQaStressTests` (teblor.md's D40 table),
`QA/Content/D40PagesQaTests` (default loop: the verdict table), `Content/AiOpeningPairsReportTests.Bug0982_*`
(three rows: the threshold table, the pairs table, the allowance `Bug1851RuleAgainstFile` (18, 16), which
goes red if the rule's pick moves), `QA/Content/DH6ThresholdQaTests.Bug0982_KeepEighteen_*`,
`QA/Content/DR35ProsePinQaTests.Malazan_Bug0982Prose_*` (default loop),
`QA/Content/D40CadreRushHardPairsQaStressTests` (a report, asserts only the openings). **Recommendation:** the
sim developer runs each, and a row that goes red is skipped in the repo's `Skip = "BUG-..."` form with
BUG-1960 / 1961 / 1962 (Teblor) or BUG-1851 (Malazan) and "re-measured by D42"; D42 is the next data session
that measures, so rule 57's clock holds. Do not ask the sim developer to re-print teblor.md's verdict table.
(5) **rule 85 for BUG-1932 and BUG-1933:** read the trace's own counters before writing the cure
(`Stress/PaleHillsStallTraceTests`; "fewer than 14 entries at sweep 200" is the hope); (6) **rule 80 for
M6-V34:** on a scratch clone add a `rigidModels` entry for `whirlwind_battering_ram` (copy the Catapult's
kit under the Ram's id and destination), import, run `ModelViewTest`, `RigidModelTest` and the scene loop's
Whirlwind scenes: does anything pin "the Ram is a capsule" or "one rigid type"? And check how a view reads
the ground height under four points (`TerrainHeight.At`) before writing the slope criterion; (7) **rule 86:**
write the default loop's exact command in every track's brief.

## Current session plan (2026-11-28-1607, session 2 / 8; written at the PLAN)

**Sim GO, view GO, data GO.** Base `3fcb8860`. Bug ids: **sim 1970-1989** (a pin move: rule 71), **view
1956-1959 then 1938-1943**, **data 1965-1969**. Decisions: docs/01, the 2026-11-28 (d) row. No track moves the
data hash or the save format. The Producer's list of test files that seat an AI (rules 74 / 83), 322 files, 61
under `Stress/`:
`C:\Users\Nick\AppData\Local\Temp\claude\162c01fae57881b0\0772b625-41b4-4d95-97c6-673e1664d027\scratchpad\prod1607-ai-match-grep.txt`
(remake it with `grep -rlE "MapMatch|AiDifficulty|AddAi|AiScenes|AiPlayer" sim/Rts.Sim.Tests --include=*.cs | sort`).

**The Producer's run at the PLAN** (scratch clone `prod1607-plan` of `3fcb8860`, left in this session's
scratchpad): build `--no-incremental` 0 errors / 0 warnings; default loop **11,259 passed / 0 failed / 20
skipped of 11,279 in 24 m 46 s** (beside one trace run); smoke **PASS** (the one warning: five model files
missing, the five capsule types). The bug index after the merge: every new row once, no duplicate; S1 / S2
none, S3 38, S4 36.

**Read at the PLAN (rule 85):** `Stress/PaleHillsStallTraceTests` on `3fcb8860` ends at 60,387 with no
re-target (seat 1 has no army from 48,000; seat 0's hunt 3 walks leg after leg). BUG-1932's loop is not on
`main`'s trace any more; its rule is still in the code. So item B is proven on a staged scene.
**Not rehearsed with Blender (rule 80, said plainly):** the Ram's import was not run on a scratch clone. Read
instead: no file under `game/tests`, `game/scripts` or `tools` names `whirlwind_battering_ram`;
`RigidModelTest` and `ModelViewTest` read the model lists from the manifest; `TerrainHeight.At(Heightmap, x, y)`
(`sim/Rts.Sim/ViewApi/TerrainHeight.cs`) is what `UnitViews` already uses for the ground under a unit.

The three briefs, in full (the same text the builders get):

### Sim track: M6-S16, cure three ways a computer player sits (BUG-1935, 1932, 1934) and trace BUG-1933 (feature, QA full, a pin move)

**Goal.** Three shapes are left in which a computer player holds a match open or plays badly at its end: a
seat with no drop-off that waits for ever for a unit it can never pay for (BUG-1935), a hunt that walks home
after every raid on its base (BUG-1932), and a last worker that stands with its load beside a hall site
nobody builds (BUG-1934). Cure the three, each exactly as decided in docs/01, the 2026-11-28 (d) row,
(2)-(4); trace a fourth (BUG-1933) without curing it; re-measure every pinned AI match once. This is what the
data track's search for the Teblor plans (M7 criterion 4) waits for.

**Scope, in this order, each of A-C its own commit, each measured apart from the others (rules 70 / 85):**

- **A. BUG-1935: income needs somewhere to deliver.** `AiPlayer.CanEverPay` / `Obtainable`
  (`sim/Rts.Sim/Ai/AiPlayer.cs`): a kind the seat is short of is obtainable only when the seat has a finished
  drop-off of its own or a drop-off site (`HasDropOff || HasDropOffSite()`, the test `SetReserve` already
  uses for `ReserveFillable`). The gate covers **both** terms of `Obtainable`: a known node it may gather
  **and** "an own worker is at it" (`Gathering(kind)`): in the bug's scene the Laborers are re-sent to the
  mine every think, so `Gathering` is true and gating the node walk alone cures nothing. Both readers of
  `CanEverPay` get it: `PickNeverPayable` (so `ProductionManager.SpendInstead` buys the payable unit) and
  `Starved` (one meaning of income). Think scratch only; nothing saved. Un-skip
  `QA/M6S15QaTests.C_NoDropOffAndNoneItCanPay_AKnownMine_AnotherMixUnitPayable_TrainsIt` and re-state its
  `_Measured` twin to what now happens (no row deleted).
- **B. BUG-1932: a hunt leaves the raid on its base to the defense.** `AiPlayer`'s census (the block that
  sets `Board.EnemyUnitPoint` / `EnemyUnitTick`, about line 631): **while the seat is hunting**
  (`Board.WaveActive && Board.Hunting`), an enemy unit that the same pass counts as an intruder (not a worker
  type, `HasHall`, within `ai.defendRadius` of the hall) is not a candidate for the sighting. Everything else
  is as today: enemy workers anywhere, enemy units outside the radius, a seat with no hall, a seat not
  hunting (so `BeginHunt`'s first target may still be a sighting recorded before the hunt began), the
  intruder count and worth, the counter memory, the enemy-army centroid. `DefenseManager` is not changed: it
  may pull hunt members and may recall the whole hunt (`MarkCut`, M6-S15 D) as today. Nothing saved. Also
  word in docs/03 QA's note on M6-S15 D (the cut mark is measured from the latest defense's end, so on a base
  raided often a later hunt keeps old marks longer than `ai.huntMemory` after the cut): documentation only.
  **Read at the PLAN (rule 85):** `Stress/PaleHillsStallTraceTests` on `3fcb8860` no longer shows the loop
  (seat 1 has no army from 48,000; the match ends at 60,387 with no re-target), so the proof is a staged
  scene, and the trace is not this item's measure.
- **C. BUG-1934: a seat with no finished drop-off never gives up on a drop-off site.** `EconomyManager.Sites`:
  the `MaxJoins` guard (`board.SiteJoins[slot] >= MaxJoins`) does not hold a site whose building type is a
  drop-off (`BuildingDef.DropOff`) while the seat has no finished drop-off (`!ai.HasDropOff`). The stalled
  count, one join a think and `PickBuilder` (it already takes a returning worker) are unchanged. First say,
  from the `MatchCriterionSweepQaStressTests` Pale Hills seed 2 row, what state the last Laborer and the Keep
  site are in from about 42,000 (the bug file says Returning with 10 wood, three joins spent); if the row
  shows another cause, cure the state the row shows only if it is this small, else stop the item and report
  (rule 84).
- **D. BUG-1933: trace only.** A new `Stress/` trace class (the model: `Stress/PaleHillsStallTraceTests`,
  hooks only read) of the Hard v Normal tally match Pale Hills seed 3, Hard in seat 0
  (`Stress/DrawStalledRowsReportTests.ATallyMatchWithoutAHardWin_Measured`, rows `pale_hills, 3, 0` and
  `pale_hills, 6, 0`: one match), run on C's tree: from the tick seat 0 loses its last unit-producing
  building, every think or every 600 ticks: bank, workers and their states, own buildings and sites,
  `BuildOrderExecutor.HallFirst`'s answer and why, the reserve (`HallReserved`, `ReserveStep`, gold / wood),
  the step the executor is on, what was sent. Write in docs/03 in plain words why a seat with nine workers
  and 538 gold never builds a producer, and a recommended cure with its size under "Questions for the
  Producer". **No cure in this task**, even a small one (if A-C already make the match end, say which item
  did and keep the trace).
- **E. The pin move, once, after C** (rules 43 / 45 / 71 / 74 / 83): criteria 8-10.

**Out of scope:** BUG-1930 and BUG-1931 (the re-scout's route, the far depot), BUG-1894 and the draw rule
(`World.Draw.cs` is not touched), BUG-1936 and Request 56, any save-format step (`SaveFormat.CurrentVersion`
stays 11; BUG-1490 and Request 60 wait), every byte under `game/data/**` (no new `ai` knob: use what the data
has or stop the item and report), movement and pathfinding, `DefenseManager`, `game/**` except the hand-over
in criterion 11, `docs/factions/shadow.md` (the data track edits it this session), the data track's files
except the hand-over below.

**Acceptance criteria.**
1. A: tests in `Ai/` (beside `SpendWhatItHasTests`), red on the base: the bug's scene
   (`SpendWhatItHasTests.Scene(mix, 40, 74, keepGold: true, noHall: true)`) sends the Train of the
   Crossbowman within two thinks; the same shape for a Whirlwind and a Teblor seat on shipped prices; a seat
   in that shape with `ai.starvedMinArmy` free army units is starved. Guards, green on the base (say so): the
   same seat with a finished drop-off waits as today; with a drop-off **site** standing it waits as today; a
   seat with 75 wood builds the small drop-off as M6-S15 A2 has it. QA's row is un-skipped and green.
2. B: tests in `Ai/` (beside `HuntTests`), red on the base: a staged hunting seat on a sweep leg, an enemy
   army unit standing within `ai.defendRadius` of its hall in sight of its buildings: after two thinks
   `HuntSweep` and `WaveTargetPoint` are the leg's, and the defense has answered (`Board.Defending`,
   defenders picked). Guards, green on the base: the same unit just outside the radius is followed; an enemy
   **worker** inside the radius is followed; a seat with no hall follows a sighting anywhere; a seat not
   hunting records the intruder as its sighting as today; a raid that outweighs the answer still recalls the
   hunt and M6-S15 D's resume holds (`Ai/HuntCutResumeTests`). `Ai/HuntTests`, `Ai/HuntResumeTests`,
   `Ai/HuntCutResumeTests` stay green unchanged, or a row that staged its sighting inside the defend radius is
   re-staged outside it and named in the report; no row is deleted.
3. C: a test in `Ai/` (beside `AiSiteResumeTests`), red on the base: a seat with no finished drop-off, a
   drop-off site with its three joins spent and one worker waiting loaded beside it gets a Build of that
   site at the next stalled think, the site is finished and the worker delivers. Guards, green on the base:
   with a finished drop-off elsewhere the cap holds as today (BUG-0650's row unchanged); a house site with
   its joins spent is still left alone. `MatchCriterionSweepQaStressTests`' Pale Hills seed 2 leaves `Known`
   if the row is green; if it is not, it stays with its id and the report says what the row now shows.
4. D: the trace class exists (Category Stress, by name), docs/03 says the cause in plain words and carries
   the recommended cure as a question. No pass / fail on the match ending.
5. A, B and C each have a determinism twin (two runs, same hash over 2,000 ticks of the staged scene) and a
   save between two thinks of the new behaviour that loads to the same hash and plays the same 1,000 ticks.
6. No new saved field: `SaveFormat.CurrentVersion` is 11, and a save made on `main` loads on the branch.
7. **Measure and report** (rule 48), a table in docs/03 "Implementation (M6-S16)" with a column for the base
   and one after each of A, B and C (each on a `git archive` of its own commit): Pale Hills four-seat FFA
   seeds 1-8 and the 0 / 1 / 0 / 1 rows (`Stress/M6S14FourSeatQaStressTests`, by name: Soak-tagged),
   `Stress/DrawStalledRowsReportTests`, Pale Hills, Raraku and Vathar Crossing two-seat seeds 1-8
   (`Stress/MatchRowsM6S10Report`), and `Stress/SittingSeatOracleQaStressTests` (104 matches: the count of
   sitting seats before and after is the measure of this task). End tick and result per row. A row that ended
   on the base and no longer ends is a finding with a bug id, and the item that caused it is named.
8. The pin list is the one in docs/03 "Implementation (M6-S15)" ("The pin move"), copied into
   "Implementation (M6-S16)" one class a line with "re-measured: yes / moved to ... / unchanged" beside each,
   Stress and Soak pin classes included, old values kept in "was" comments, and docs/03's M5-5 table
   re-printed. The Hard v Normal tally is re-printed (base: 32 / 5 / 0 / 5).
9. Every Stress class in the Producer's list file (path in the handoff's "Current session plan") is run on
   the final tree and the report names any not run. A pinned criterion row that stops ending moves to the
   nearest seed 1-8 that ends inside its bound, with a bug id; no bound is raised. If a map has no ending
   seed, revert the item that caused it (they are measured apart) and report.
10. Which rows can move, said in the report per item (rule 43). My expectation, to be checked: A moves only
    matches in which a seat has lost every drop-off; B only matches with a hunt whose base is raided
    (`HuntStressTests`, `AiDeterminismTests`' hunt row, Pale Hills rows); C only matches with a stalled
    drop-off site and no drop-off; the four two-seat criterion rows that end before 28,000 and every opening
    table should not move, and if one does the report says which item moved it.
11. The view's scene loop (`game/tests`, 139 scenes on the base) is run once on the final branch. A scene red
    only because a staged AI seat now does what this task makes it do is handed to you for a staging-only
    edit, named in the report, **unless** it is `ModelViewTest`, `RigidModelTest` or `QaM6V33Test` (the view
    track edits those this session: report the row instead). No other file under `game/**` changes.
12. No byte under `game/data/**` changes; the golden replay's body is unchanged (say so, or say why not).
13. `dotnet build RtsGame.sln --no-incremental` 0 errors / 0 warnings after the last edit; the default loop,
    run as exactly `dotnet test sim/Rts.Sim.Tests --filter "Category!=Perf&Category!=Stress&Category!=Soak"`
    (never a bare `dotnet test sim/Rts.Sim.Tests`: rule 86), green after the last edit, with the skip list
    given by name (base: 11,259 passed / 0 failed / 20 skipped; BUG-1935's row leaves it; the rows of the
    hand-over below may join it); `powershell -File tools/qa/smoke.ps1` prints PASS.

**Handed over from the data track (rules 40 / 68).**
(a) Cells only, as in M6-S15, because your pin move re-prints them: `Content/AiOpeningPairsReportTests`
(without its `Bug0982_*` rows), `Content/HolyWarFirstWaveReportTests`, `Content/AiSpendingReportTests`,
`Content/AiOpeningPairsVerdictTests`, `QA/Content/DR35ProsePinQaTests` (without its `Malazan_Bug0982Prose_*`
row), `QA/Content/TeblorOpeningQaTests`, `QA/Content/D21OpeningsQaTests`, `QA/Content/D20PinQaTests`,
`QA/Content/AiHouseRuleReportTests`, and the cells they read on `docs/factions/malazan.md`, `whirlwind.md`,
`teblor.md` (cells only, no prose).
(b) **Run each of these; do not re-print their tables.** A row that is red on your final tree is skipped in
the repo's `Skip = "BUG-...: re-measured by D42"` form, with the id beside it, and listed in the report:
`Content/D38ShippedOrdersReportTests` and `QA/Content/D38ShippedOrdersQaStressTests` (BUG-1960 / 1961 /
1962), `QA/Content/D40PagesQaTests` (default loop; the same ids), `Content/AiOpeningPairsReportTests.Bug0982_*`
(three rows), `QA/Content/DH6ThresholdQaTests.Bug0982_KeepEighteen_*` and
`QA/Content/DR35ProsePinQaTests.Malazan_Bug0982Prose_*` (default loop) (BUG-1851);
`QA/Content/D40CadreRushHardPairsQaStressTests` is a report that asserts only the openings: run it, say if
it is red. A row that stays green is left alone. The data track edits none of these classes this session.

**Design references.** docs/01 2026-11-28 (d) (1)-(5), 2026-11-28 (the ACCEPT row: Q1, Q3, Q4, BUG-1935),
2026-11-27 (4) / (5); docs/02 "AI opponent"; docs/03 "Implementation (M6-S15)" (A2, C, D, the pin move, the
questions), "Implementation (M6-S14)" (the hunt's resume), "Implementation (M5-4f)" (the proportional
defense), `EconomyManager`'s summary (the join cap, BUG-0650); BUG-1935, 1932, 1934, 1933 (files under
`studio/bugs/`); `game/data/common/rules.json` `ai` (`defendRadius` 48, `huntMemory` 120, `defendFor` 20).

**Tests required.** As the criteria name: unit tests per item that fail first, the guards, a determinism
twin and a save round trip per item, the trace class, the re-measured pins.

**Constraints.** The AI reads the world only through its own view and sends commands (no `World` read from
`Ai/`); no allocation in per-think code (report an AI think's allocation with the new rules: 0 bytes); no
Dictionary / HashSet order; no wall clock; no stat in C#; docs in the same commit as behaviour (docs/02 "AI
opponent" gains the three rules in plain words). Write your questions for the Producer, the per-item table
and the rule 71 list into docs/03 "Implementation (M6-S16)" (rules 67 / 80). Record the PID of every
`dotnet test` / Godot you start, end only those, and never change the priority or affinity of a process you
did not start (rules 52 / 69). Scratch folders are new and named `m6s16-...` (rule 63). Run the full default
loop after your last edit or say in the first lines that you did not (rule 62); a loop that runs past an
hour: check what it is running (rule 86). Bug ids 1970-1989. You cannot write `studio/**`: bug-file updates
come as a patch in your scratch folder.

**QA focus (full).** (1) **A from both sides:** a seat that A now calls "never payable" which in fact has
income (a drop-off site that is being built; a drop-off finished the tick before the think; an ally's
drop-off is not its own), and a seat that still waits for ever (no drop-off, a site whose joins are spent:
does C then save it; a bank that pays for nothing at all). A healthy seat must not change: a seat with a
drop-off plays tick for tick as on the base for 12,000 ticks on three seeds. (2) **B: can a match now fail to
end?** The last enemy units standing inside the hunter's defend radius: army units (the defense must kill
them), workers (the hunt must still go for them), a mix; a raider that steps in and out of the 48 m line
every think; a seat whose hall is razed mid-hunt; two hunters in a 2v2 with the raid on the ally's base
(`TeamAiSoakStressTests`' oracle); a hunt saved and loaded in another process between a raid and the next
leg. A match that ended on the base and no longer ends is S2. (3) **C:** the site that truly cannot be
reached (BUG-0650's shape) with no finished drop-off: how many Builds are sent in 6,000 ticks, and does the
seat do anything worse than before; the worker killed on its way; two sites. (4) **The sitting-seat oracle**
(`Stress/SittingSeatOracleQaStressTests`) before and after: every seat still sitting, with its bank and why.
(5) The rule 71 list against the grep file: a Stress class that seats an AI and was not run. (6) The handed
content rows: was each one run, is every skipped row red for the reason named, was any green row skipped.
(7) D's trace: does the written cause match the trace's own lines (rule 85). (8) AI think cost and
allocation. Suites: the default loop with Stress on the commit that holds your files, then Perf alone (rule
42); after a tests-only fix round the touched classes and the default loop only (rule 72); end with
`dotnet build RtsGame.sln --no-incremental` (rule 65).

### View track: M6-V34, draw the Battering Ram as the second studio-made machine and tilt machines to the slope (feature, QA standard)

**Goal.** The Whirlwind Battering Ram is still a grey capsule, and the Catapult stays level on a ramp, so
its downhill wheels sink a wheel deep (BUG-1955). Build the Ram from kit parts as the Catapult was built
(M6-V33), tilt every rigid model to the ground it stands on, and bound a unit kit part's size (BUG-1954).
Decisions: docs/01 2026-11-28 (d) (6) and (7), 2026-11-28 (c) (2).

**Scope.**
- **A. The Ram.** A `rigidModels` entry `whirlwind_battering_ram` in `tools/asset-manifest.json`, destination
  `game/assets/models/whirlwind/whirlwind_battering_ram/whirlwind_battering_ram.glb` (the unit's `model`
  field already names it), built by `tools/art/build_building.py --unit` through `tools/import-assets.ps1`.
  The look: a log with an iron head slung under a hide-covered timber frame on four wheels (the finished
  version of the log in the Ram Yard, docs/04's Ram Yard row; the unit's description: "A hide-covered ram
  that shrugs off arrows"), Whirlwind palette, the player's colour on cloth (the manifest's `team` role).
  The head points forward. No unit id in C#: if the game needs anything the Catapult did not, it is a
  general rule read from the model or the manifest.
- **B. BUG-1955: rigid models follow the slope.** In `UnitViews`, for a rigid model only: each frame a shown
  machine is pitched and rolled to the plane through the ground heights (`TerrainHeight.At`) under the four
  corners of its ground footprint (from the mesh's own bounds times the data `scale`, turned by its facing),
  at its drawn (interpolated) position. **A cliff never tips it:** a corner whose ground differs from the
  ground under the centre by more than a ramp can give over that distance is read at the centre's height
  (`TerrainHeight`'s disc sampler already tells a wall from a ramp, BUG-0223 / 0224: reuse its rule or its
  bound, from the map's own constants, not a new literal). Only the model is tilted: the
  health bar, marks and selection ring stay level and upright, the click-pick body is unchanged, figures and
  capsules are unchanged, and a slot reused by a figure is upright. View-only: nothing under `sim/` changes
  (`TerrainHeight.At` exists; a new read-only accessor under `sim/Rts.Sim/ViewApi/` is allowed only if the
  ramp bound cannot be read otherwise, with its test under the ViewApi tests). No allocation per frame.
- **C. BUG-1954: a unit kit part has a size bound.** `tools/art/build_building.py` `check_kit` on the unit
  path: a part any of whose extents reaches beyond 10 m from the origin (or is not finite) is refused with
  `FAIL <id>: kit part <n> ...`, a non-zero exit and no model written, like every other bad part.
  `tools/qa/unit-kit-errors-v33.ps1`'s `huge` row passes; the script still exits 1 on its two BUG-1952 rows
  (`rolelist`, `partstr`): those are the next clean-up's, leave them.

**Out of scope:** the Catapult's arm, turning wheels, a wreck (the next machine slice); BUG-1952, BUG-1953
and the import self-check (M6-VH11, next session); the mounted units and the War-dog; any byte under
`game/data/**`; any file under `sim/` except a ViewApi accessor as above; BUG-1951, BUG-1910.

**Acceptance criteria.**
1. `powershell -File tools/import-assets.ps1 -Only whirlwind_battering_ram` run twice writes the same bytes;
   a full import leaves every other committed model and `.import` file byte-identical (check `git status`
   and file hashes, not the script's PASS line: BUG-1831).
2. The Ram is a rigid model (no skeleton), at most its `maxTriangles` (3,000), 2.0 to 2.8 m long, at most
   1.8 m wide and 2.2 m tall at scale 1; `tools/art/test-unit-kit-errors.ps1` PASS.
3. `ModelViewTest` prints "17 models, 4 capsules", the counts and the capsule set read from the manifest
   (Wickan Lancer, Horse Raider, Destrier Rider, War-dog); `RigidModelTest` is green for both `rigidModels`
   entries with no id literal added.
4. The Ram's head points along its travel direction (0 degrees off at rest and while turning, as the
   Catapult's row measures it); bars sit over the mesh's top times the data scale; the selection ring keeps
   the sim radius; fog, death and slot reuse behave as the Catapult's rows.
5. All eight player colours are told apart on the Ram (the measure M6-V33 used; say the two faintest).
6. B, on the seed-1 map's first open ramp cell (`QaM6V33Test` row (G) is the model; that row is re-stated
   from "known bug" to a check, not deleted): for each rigid type, facing along the ramp, across it and at
   45 degrees, every wheel bottom (or footprint corner) is within 0.05 m of the ground under it.
7. B, unchanged cases: on flat ground a rigid model's transform is the base's (yaw only, compared exactly);
   at the plateau edge of row (G) it is level (the row's base figures, 0.00 m, hold); a skinned figure and a
   capsule on the ramp have the base's transform; with a machine tilted on a ramp its health bar and ring
   are level; a slot that held a tilted machine and is reused by a figure is upright.
8. B, measure and report (no pass / fail): the largest change of tilt between two frames while a machine
   drives onto and off a ramp at game speed 1, and a picture of it mid-way.
9. C: the `huge` row and a not-finite row are refused with the part's label and exit non-zero; every row
   that passed before passes.
10. Bench (rules 61 / 77), alone and after the other tracks' suites have ended when possible, ABBA against a
    base clone: 400 figures within 0.3 ms of the base; reported: 400 figures + 60 building models, 400
    capsules, 400 figures with 20 Catapults and 20 Rams on flat ground, 40 machines standing on ramps, 1,000
    figures (base 16.51 ms against the 16.7 line: say where it is now).
11. Pictures in a new scratch folder, looked at before reporting: `m6v34-whirlwind_battering_ram-colours-1-4-20m.png`,
    `...-colours-5-8-20m.png`, `...-40m.png` (beside a Catapult, soldiers and the Ram Yard),
    `m6v34-machines-ramp-20m.png` (both machines on a ramp), and the mid-ramp picture of criterion 8.
12. docs/04: the coverage row (17 of 21), the slice as built, the licensing row (studio-made, no third-party
    file), the slope rule in plain words, your questions for the Producer with recommendations (rule 67);
    BUG-1954 and BUG-1955 patches for the bug files in your scratch folder.
13. No file changes under `sim/` (except a ViewApi accessor as allowed) or `game/data/**`; new binaries are
    LFS types already in `.gitattributes`; say the art pass's binary size before and after.
14. `dotnet build RtsGame.sln --no-incremental` 0 errors / 0 warnings after the last edit; the default loop,
    run as exactly `dotnet test sim/Rts.Sim.Tests --filter "Category!=Perf&Category!=Stress&Category!=Soak"`
    (never a bare `dotnet test sim/Rts.Sim.Tests`: rule 86; expect 11,259 passed / 0 failed / 20 skipped,
    about 25 minutes alone), green; `powershell -File tools/qa/smoke.ps1` prints PASS; the scene loop (139
    scenes on the base plus yours) all green, the rows that flake under load re-run alone.

**Design references.** docs/04 "Unit models, as built (M6-V33)", the coverage plan's Battering Ram row, the
Ram Yard row, the Whirlwind palette, "Asset sources" / licensing log; docs/01 2026-11-28 (b) (1), (c) (2),
(d) (6) / (7); BUG-1954, BUG-1955; `game/data/factions/whirlwind/units.json` `whirlwind_battering_ram`
(radius 0.9, read, never copied into C#).

**Tests required.** `RigidModelTest` and `ModelViewTest` extended through the manifest; the slope rows as a
scene in the loop (in `RigidModelTest` or a new scene); `QaM6V33Test` (G) re-stated; the kit-error rows.

**Constraints.** Views hold no gameplay state and never write the sim; no unit id and no player-facing text
in C#; nothing allocated per frame; `tools/asset-manifest.json`, `tools/import-assets.ps1` and
`tools/art/**` are yours, the rest of `tools/**` is the sim's (the two kit-error scripts under `tools/qa/`
are yours to edit). The import needs Blender 5.2 and writes only inside your worktree; after an import
check `git status` and hashes. A Godot `--import` can hang under load: time it out and re-run alone. Record
the PID of every `dotnet test` / Godot / Blender you start and end only those (rules 52 / 69). Scratch
folders are new and named `m6v34-...` (rule 63). Bug ids 1956-1959, then 1938-1943. You cannot write
`studio/**`.

**QA focus (standard).** (1) The slope: a machine on the ramp's top and bottom lips, half on the ramp,
turning on it, standing at a plateau edge and at the foot of a cliff (no tip, no sinking into the wall), on
the map's border cells, at data scale 1.5 on a forged copy; does it ever flip, jitter between two tilts
while standing still, or tilt with a paused game; a machine dying, fogged and re-shown on a ramp; a slot
reused by a figure and by the other machine. (2) The bars, marks, ring, queued-order markers and click pick
of a tilted machine. (3) The Ram itself: outline against the Catapult at zoom 40, the colours, facing, a
40-Ram crowd, a rigid slot never has an `AnimationPlayer`. (4) The kit bound: values just inside and
outside it, negative, NaN, a part far away but small; buildings' kits unchanged. (5) Import twice on a
fresh clone: the committed hashes. (6) The bench last, alone (rule 77). Suites: the default loop (exact
command above), the scene loop, the kit-error scripts; end with `dotnet build RtsGame.sln --no-incremental`.

### Data track: D41, bring the Shadow page in step with the teleport rule as built (feature, QA light; measures nothing)

**Goal.** `docs/factions/shadow.md` still says Shadow-step cannot be loaded (gap G5). M8-5 built the rule on
test data last session. Re-read the page against it, as D35 and D39 did for G2-G4, so the Shadow roster can
be written from the page once G6-G8 land. No game data changes and nothing is measured (the sim changes the
computer player this session: rule 41).

**Scope.**
- `docs/factions/shadow.md`: "Abilities" (the Shadow-step paragraph: the fields as the loader takes them
  today, exactly docs/03 "For the data track (M8-5)": `kind` `targetGround`, `range` 12, `radius` 4,
  `castTime` 1.0, `cooldown` 40, `affects` `own_units`, `autocast` false, one effect
  `{ "kind": "teleport", "exceptSlots": ["siege"] }`), the rule as built in plain words (who goes: the
  caster always, own units within the radius except siege, workers and Wraiths included, never an ally's;
  formation and facing kept; a blocked spot snaps to free ground within 3 rings of cells (6 m each way), else that unit
  stays; the caster unplaceable: nobody moves, the cooldown is spent; orders kept; stand-still stealth is
  broken, forest stealth is not; it is an ability's only effect; the computer player never casts it until
  G12; **decided, not built: shots in flight miss, BUG-1936**), "Schema gaps" (the mechanic row and the G5
  row in the form of G1-G4: "Built (M8-5, 2026-11-28)", test data only; the header sentence's re-read
  list), "Owner review" (Shadow-step's `displayName` and `description` as docs/03 gives them; if the page's
  earlier proposed description differs, the table shows old and new).
- BUG-1964 **item 3 only**: the page's limit-reader paragraph says which two wordings the narrowed reader no
  longer reads ("No more than 7 Hounds are alive at once.", "At most 7 Hounds living at once."). No reader
  change.
- Pins for the above in the content test folders: the page's Shadow-step field list is read from the page
  and loaded through the real loader on a copy of the shipped data (it loads; before M8-5 it was refused),
  and the G5 row's "Built" state. Use or extend `Content/PagePinReadinessTests` and
  `QA/Content/DR38ShadowPageQaTests`, or add a class of your own.

**Out of scope:** every byte under `game/data/**`; `docs/factions/teblor.md`, `malazan.md`, `whirlwind.md`
(BUG-1964 item 1, the teblor.md sentence, moves to D42: the sim's hand-over reads teblor.md this session);
any measurement or report class; any C# outside `sim/Rts.Sim.Tests/Content/` and `QA/Content/`; the classes
handed to the sim this session, which you do not edit: `Content/AiOpeningPairsReportTests`,
`Content/HolyWarFirstWaveReportTests`, `Content/AiSpendingReportTests`, `Content/AiOpeningPairsVerdictTests`,
`Content/D38ShippedOrdersReportTests`, `QA/Content/DR35ProsePinQaTests`, `QA/Content/TeblorOpeningQaTests`,
`QA/Content/D21OpeningsQaTests`, `QA/Content/D20PinQaTests`, `QA/Content/AiHouseRuleReportTests`,
`QA/Content/D38ShippedOrdersQaStressTests`, `QA/Content/D40PagesQaTests`, `QA/Content/DH6ThresholdQaTests`,
`QA/Content/D40CadreRushHardPairsQaStressTests`; G6-G14 (unchanged); docs/03 (the sim's page).

**Acceptance criteria.**
1. The page's Shadow-step fields equal docs/03 "For the data track (M8-5)" field for field, and a test reads
   them from the page and loads them (red before your page edit: say how you showed it).
2. No sentence on the page still says `teleport` is refused, planned or "not supported yet"; the "Schema
   gaps" mechanic row names the field and "(M8-5; gap G5, built)"; the G5 row reads as G1-G4 do.
3. The rule's plain-words paragraph states each point listed in the scope and nothing the sim does not do;
   BUG-1936 is named as decided and not built.
4. The names and descriptions on the page for Shadow-step are quoted exactly as docs/03 gives them, and the
   existing text pins (`QA/Content/DH10TextPinQaTests` and kin) are green.
5. BUG-1964 item 3 is on the page; `Content/UnitLimitText` is not changed.
6. Only `docs/factions/shadow.md` and files under `sim/Rts.Sim.Tests/Content/` and `QA/Content/` change,
   none of them a handed-over class; no byte under `game/data/**`; the data hash is unchanged (read from
   the golden header, never a literal: rule 73).
7. `dotnet build RtsGame.sln --no-incremental` 0 errors / 0 warnings; the default loop, run as exactly
   `dotnet test sim/Rts.Sim.Tests --filter "Category!=Perf&Category!=Stress&Category!=Soak"` (never a bare
   `dotnet test sim/Rts.Sim.Tests`: rule 86; base 11,259 passed / 0 failed / 20 skipped), green with your
   rows added.
8. The owner's review table (what changed on the page, old to new, one line why; the quoted name and
   description) and your questions for the Producer are written to `d41-report.md` in your scratch folder
   and the questions also on the page (rules 67 / 80).

**Design references.** docs/03 "Implementation (M8-5)" and "For the data track (M8-5)"; docs/01 2026-11-28
(b) (2) and (c) (1); docs/02 "Abilities"; `docs/factions/shadow.md` "Abilities", "Schema gaps (D-R38)",
"Owner review"; BUG-1936, BUG-1964.

**Tests required.** The page pins named above; the default loop.

**Constraints.** Player-facing text lives in data and on the page, never in C#; no schema or loader change
(a field the page needs and the loader lacks goes to "Requests for the sim track" through your report). A
test that forges a teleport ability on a data copy tolerates the shipped data already carrying it (rule 58;
`Abilities/TeleportScenes` is the sim's model: call it, do not edit it). Record the PID of every
`dotnet test` you start and end only those. Scratch folders are new and named `d41-...`. Bug ids 1965-1969.
You cannot write `studio/**`: the BUG-1964 patch comes in your scratch folder.

**QA focus (light).** The page against the code, not against the brief: load the page's Shadow-step row
yourself on a scratch copy; check each plain-words claim against `Abilities/TeleportSystem` and docs/03
(who goes, the snap's reach, the caster-unplaceable case, stealth); look for a leftover "refused" or
"planned" anywhere on the page; the description's length and wording against the text pins; that no
handed-over class and no file outside the track changed. Suites: the task's filters and the default loop
(exact command above), never the full suite (rule 53); end with `dotnet build RtsGame.sln --no-incremental`.

## Where things stand

- **`main` after this session = sim b98cf954 + view c4df3c31 + data b930e09e** (plus this ACCEPT's studio and
  docs files). The Producer's runs: see the session log `studio/sessions/2026-11-28-0327.md`.
- **No data hash move, no save-format step, no golden change, no pin move this session.** Data hash
  3BB926FD74795B9E, save format 11: saves and recordings made since 2026-11-27 morning still load.
- **The sim after M8-5** (docs/03 "Implementation (M8-5)"): `AbilityEffectKind.Teleport` (= 4), JSON
  `{ "kind": "teleport", "exceptSlots": [...] }` on a `targetGround` ability with `affects` `own_units`, the
  ability's only effect. `Abilities/TeleportSystem.Teleport` at the resolve (phase 6) in place of the usual
  effect pass: the caster and its owner's live units within `radius` (not in an excepted slot) move in that
  tick; an exact landing on a passable cell, else a snap ring by ring out to `SearchRings` = 3 (nearest ring,
  then nearest cell centre, then lower cell index; a cell given to a snapped unit is not given twice); caster
  first, then ascending slot; nothing moves if the caster cannot be placed. `Position` = `PrevPosition`; reset:
  `StuckTicks`, `BestRemaining`, `Flank`, for a unit not Moving `GoalCell` and a pending walk-back, the chase
  marks (`CombatSystem.RestartChase`), a retaliating unit's anchor moves with it. Orders kept. The spatial
  hash is rebuilt once per teleport. `PlannedAbilityEffectKindIds` is empty. `Ai/AbilityManager` skips a
  teleport ability. `GameData.ContentHash` adds `ExceptSlots` only on a teleport effect. Test data:
  `Abilities/TeleportScenes` (`zz_test_teleport` and variants). **Decided, not built: a shot in flight at a
  carried unit keeps its course (BUG-1936, with M8-6); `QA/TeleportQaTests.Bug1936_*` pins today's behaviour
  and is flipped then.**
- **The view after M6-V33:** `tools/asset-manifest.json` has a third list, `rigidModels` (unit models made
  wholly of kit parts; `tools/art/build_building.py --unit <id>`; `tools/import-assets.ps1` builds them after
  the buildings). `UnitModels`: a model file with no `Skeleton3D` is rigid (`IsRigid`, `MeshTop`,
  `SkinnedTypes`); `UnitViews` gives it no `AnimationPlayer` and puts its overlays over the mesh's top times
  the data scale (`RigidOverlayLine`). No unit id in C#. **16 of 21 unit types are models; five capsules:**
  `malazan_wickan_lancer`, `teblor_destrier_rider`, `teblor_war_dog`, `whirlwind_battering_ram`,
  `whirlwind_horse_raider`. **139 scenes.** Binaries 42,015,505 bytes. `tools/qa/unit-kit-errors-v33.ps1`
  and `tools/qa/kit-errors-v32.ps1` exit 1 until BUG-1952 / 1954 are fixed; both are in no gate.
- **The data track after D40:** no game data changed. teblor.md "The unit mix, re-measured (BUG-1853, D40,
  2026-11-28)" is the table both D38 rows read (Easy 9 / 0 / 45 / 29 / 35 / 47 / 11, Normal 13 / 37 / 34 / 2 /
  27 / 33 / 15, Hard 9 / 25 / 17 / 33 / 36 / 42 / 20; 10 of the bar's 20 figures missed). malazan.md: the
  threshold table re-printed, the nine-seed pairs table at 14 / 16 / 18 (Normal), the recommendation (not
  adopted: docs/01 2026-11-28 (c) (3)). **No row is skipped for the data track.** The limit reader
  (`Content/UnitLimitText`) is narrower: another noun counts only when followed by "live".
- **Requests:** 56: G1-G5 built, G6-G8 open (with BUG-1936); 60 open (with the next save-format step, with
  BUG-1490).
- **STATE.md keeps its short form.** For your review is whole and grows (about 250 entries); the owner is
  asked for "review: archive before <date>".
- **Scratch folders left** (the owner's housekeeping list): in this session's scratchpad `prod0327-accept`,
  `prod0327-rigid`, `prod0327-plan`, `m85-*`, `m6v33-*`, `d40-*`. The stray empty
  `C:\Dev\rtsGameProject\ModelShots.cs` and the file named with a yellow-circle emoji are still untracked in
  the owner's main checkout.
- **Usage at the ACCEPT:** 8 % of the week (stop at 95 %).

## Standing rules (1-86)


Unchanged 1-51 (38: the Producer runs every suite on a scratch `git archive` / clone, never in a worktree; 39: generated map content
and QA's suites don't count toward a size budget; 40: a sim task that re-prints a pinned cell on a faction page may edit
`docs/factions/**` for those cells only; 41: when a sim task can move a measurement a data test allowance rests on, the sim brief
names the allowance and the data task that touches it re-measures on the sim's branch, or the two are not planned in the same
session; 42: a Perf failure counts only when the row fails alone in its own process after at least 30 s idle **and with no
non-studio load on the machine** (QA says what else was running); 43: every sim task that can change Normal AI behaviour names which
M5-5 rows it expects to move and re-measures the bound comments and docs/03's M5-5 table in the same commit, and a row that stops
ending is a finding, not a re-bound; 44: a session that dies after ACCEPT is re-verified on a scratch clone and integrated first, a new
task starts on a fresh branch; 45: a brief whose task changes Normal AI behaviour says what to do when a pinned criterion row stops
ending; 46: a branch held twice gets a terminal acceptance rule in its third brief, so no branch lives a fourth session; 47: QA's
re-check runs the default loop on the commit that includes QA's own suites, and a QA file that measures allocation declares
`[Collection(SerialCollection.Name)]`; 48: at PLAN the Producer checks every acceptance criterion against the brief's own out-of-scope
list; a figure the scope cannot move is "measure and report", never pass / fail; 49: no test pins the golden replay's header
`data-hash` as a literal (`GatherWedgeQaTests.SameGameDataHashes` is the model); 50: a sim task that changes a save or replay format
names the view scenes that pin those bytes and the view track re-checks them; 51: a data brief that re-pins sim-owned digests lists
the sim test folders and pin classes and says the `Stress` pin classes must be run; 52: a developer's report ends every test process
the developer started; a `testhost` or Godot left running in a worktree after the report is a finding; 53: the QA tier bounds the
suites QA runs: **light** = the task's filters + the default loop (`Category!=Perf&Category!=Stress&Category!=Soak`), never the full
suite; **standard** = the default loop + the Stress rows the task touches + the scene loop (view); **full** = the default loop with
Stress, then Perf alone under rule 42).
**54:** before a task adds a faction, a data type or a default that every test reads, the Producer applies it on a scratch clone
and runs the default loop and the scene loop at PLAN; "unblocked" is said only after that. **55:** that rehearsal uses a
copy that exercises every hook the new content will use (a passive, a scale, a pack, an aura, a new radius), or the content
branch itself when it exists; a Malazan copy alone missed 28 rows this session.
**56:** a "is drawn right" claim about new content is checked on a screenshot of that content in the shipped data,
not on a forged copy with other numbers (M7-V1's 1.5× looked right on a 0.4 m unit; the real giants are 0.75 m).
**57:** a QA regression scene or test that is red by an open S3 reaches `main` only by an explicit ruling at ACCEPT
(named in the session log and STATE's Tests row), with the fix as the first item of that track's next brief; until then
every loop's expected result names that one row. Two sessions red = the fix becomes the whole task.
**58:** a test helper that forges a data row must tolerate the shipped data already carrying it (look the id up,
then add or edit), and when docs/03 tells the data track which rows to write, the sim's QA applies them on a scratch
clone and runs the task's classes (BUG-1280).
**59:** a developer who writes a fix for "the data track's rows break our tests" runs its own new tests on a copy
carrying those rows before reporting (M7-6's fix broke on exactly the rows it was written for: BUG-1310 / 1311, one fix
round). A sim test about "every shipped row" reads the count from the shipped file, never a literal.
**60 (lifted 2026-11-13-2306):** BUG-1321 is closed for 400 figures (10.1 ms alone); model types may be imported again.
**61:** before more than ten unit types are models, a view task measures a 1,000-figure crowd of mixed types alone
(rule 42) and reports what 16.7 ms would take (merged surfaces, a shared skeleton or baked animation); every art brief
reports the 400- and 1,000-figure bench with the capsule figure from the same window and reads the "while 90%+ alive"
column. An LFS size criterion names "the art pass's binaries", never "total LFS".
**62:** a developer runs the full default loop after its last edit, or its report says in its first lines that
it did not (two sessions running a developer fixed one row and re-ran only the affected classes).
**63:** a scratch folder's name starts with its track and task (`m7v4-...`, `d31-...`), is created new, and no
agent writes into, cleans or resets a folder it did not create (2026-11-14-0616: the view developer reset another
agent's clone named `clone`; nothing committed was lost). A brief that asks for a scratch clone says so.
**64:** "build 0 / 0" in a report means `dotnet build RtsGame.sln --no-incremental` after the last edit (an
incremental build hid two warnings in a new test file: BUG-1380, one fix round).
**65 (new):** QA's re-check ends with `dotnet build RtsGame.sln --no-incremental` on the commit that holds QA's own
files, and its report says so (2026-11-14-1246: QA's new `QaM6V21Test` carried a CS8600 warning that the developer's
0 / 0 could not have seen: BUG-1412). A warning in a QA file with the developer's commit clean is S3, fixed first in
that track's next task; in the developer's own files it stays S2 (BUG-1380).
**61 (amended 2026-11-14-1246):** the measurement is done (M6-V21: 1,000 mixed figures 26.9 ms alone; merged surfaces
are worth about 4-5 ms, a shared skeleton or baked animation up to about 8 ms, both together about 14-15 ms). The owner
asked for the Teblor figures first (inbox 2026-11-14), so the checkpoint moves: **merged surfaces are the view task
right after the Teblor humanoids**, and every art brief still reports the 400- and 1,000-figure bench alone.
**Note (not a rule):** the conductor writes the implement commit's message, so a golden header regen's reason (BUG-0750) goes in
the `GatherWedgeQaTests` comment and in the ACCEPT's `COMMIT_SUMMARY`; the Producer checks the comment.
(`SameGameDataHashes` is the name of the rule in that class's comments, not a test method: do not write it as a
criterion's test name again.)
**66 (new, 2026-11-14-2156):** at PLAN every invariant criterion ("no worker ...", "every pair ...", "within N s") is
checked two ways before it is written as pass / fail: **does it hold today with the feature off** (if not, or if the
out-of-scope list forbids what would make it hold, it is written "measure and report, against off": rule 48), and
**can it hold together with every other criterion** (M6-S9: criterion 5's Stop clause against criterion 4, criterion
7's 60 s window against "off is identical"; both cost a fix round and an ACCEPT by ruling). A criterion QA shows to be
the brief's error is corrected in the session log by name, never passed silently.
**67 (new):** a developer's open questions for the Producer are written where QA can read them (a "Questions for the
Producer" section of the page or docs section the task owns, each with the recommendation); the Producer's answers
go to docs/01 and the next task writes them in (D-R38: Q1-Q11 lived only in the returned report).
**61 (amended again 2026-11-14-2156):** the order after the Teblor humanoids is the owner's Shift-queue request, the
view's hardening (4 / 4), then merged surfaces; 400 mixed figures of eleven types are at 11.1-11.4 ms alone (worst 1 % 15.4-15.7).
**68 (new, 2026-11-15-0506):** a brief never writes "the default loop green" beside rows it forbids the developer to
fix. When a task re-prints cells that another track's prose pins read, the brief hands those pins and sentences over
by name, or writes the criterion as "red only in these named rows, ruled at ACCEPT". At PLAN the rehearsal's red list
is sorted into "re-pin", "re-stage" and "another track's" before the criteria are written (M6-S10: criterion 14
against 10 and 12; five default-loop rows reached `main` red by ruling). A fix round with nothing to act on but a
Producer ruling may be skipped by the conductor; the session log says so.
**69 (new, 2026-11-15-1536):** a developer or QA agent ends only the processes it started itself, by the process ids it
recorded when it started them; never by matching command lines or names (M6-S11's developer force-stopped 34 processes
whose command line matched "Total tests" / "Passed!|Failed!", some possibly another track's; nothing was lost, by luck).
A brief that runs long suites says "record the PID of every `dotnet test` / Godot you start".
**70 (new, 2026-11-15-2136):** when a QA FAIL leaves nothing a developer can act on without a Producer ruling, the
conductor calls the Producer, who answers with rulings and a fix brief instead of a verdict; the last fix round applies
them (tests and docs only when possible, so no Stress re-run is needed). `main` takes no red default-loop row by ruling:
a row the ruling cannot make green is skipped with its bug id in the repo's `Skip = "BUG-..."` form, its cure first in
the next brief. An owner bug that changes gather or AI behaviour moves every AI pin through divergence (BUG-1520 did,
alone): plan it only where a pin move is planned, and tell the developer to measure its effect apart from the rest.

**68 (amended 2026-11-16-2036, BUG-1552):** the content classes handed to a sim developer whose task moves Normal AI
play while the data track is stopped are seven: `Content/AiOpeningPairsReportTests`,
`Content/HolyWarFirstWaveReportTests`, `Content/AiSpendingReportTests`, `QA/Content/DR35ProsePinQaTests`,
`QA/Content/TeblorOpeningQaTests`, `QA/Content/D21OpeningsQaTests`, `QA/Content/D20PinQaTests`, with the pages' cells
they read (Age II tables, "Houses at the cap", "Spending on the menu's map", the holy war's first wave, the Teblor
opponent sentence).
**71 (new, 2026-11-16-2036):** a pin-move brief lists the pin classes one a line, and the developer's report carries
the same list with "re-measured: yes / moved to ... / unchanged" beside each, Stress pin classes included (M6-S12:
the four-seat FFA pin was on the list and never run: BUG-1559, S2, one fix round). Such a task gets 20 bug ids
(M6-S12 used all ten). When rule 45 moves a row onto a seed another row already plays, the report says so.
**72 (new, 2026-11-17-0816):** after a fix round that changed tests or docs only, QA's re-check runs the touched
classes, the default loop and the `--no-incremental` build; it does not re-run Stress or Perf (M8-2's re-check spent
4 h 46 m on a full loop for three test files). Rule 70's "no Stress re-run" holds for every tests-only round.
**73 (new, 2026-11-17-0816):** no new test pins the shipped data hash, or the bytes / digest of a save made on
shipped data, as a literal (rule 49 widened: BUG-1580, S2, one fix round). The hash is read from the golden header;
"byte for byte what `main` writes" is proven in-session against the base and kept as a differential row
(`StillStealthSaveBytesTests` is the model). A brief never states the shipped hash as a pass / fail literal in a
session where another track moves it.


**74 (new, 2026-11-18-0926):** "the Stress category has no expected red row" is said only after the Stress
category ran on the merged tree. `FarExpandProbeQaStressTests` was not on rule 71's list and went red with D33
unseen for a session (BUG-1621). Rule 71's list gains `Stress: FarExpandProbeQaStressTests`, and at PLAN the list
is checked against a grep for every test class that plays a full AI match.
**75 (new):** a bar in a data brief ("ship only if ...") names every figure the bug is about on every
difficulty it is about. D34's bar guarded Easy's upgrade and Normal's / Hard's unit kinds, so the order that met it
cost Easy its Riders (36 -> 4) with the bar green. And when a developer reports "none meets the bar", QA tries
an order of its own before agreeing (it found one: BUG-1641).
**76 (new):** a pin-move list is cut to what can move. A change to one faction's `ai.json` lists the classes that
seat that faction plus the hash pins and the golden's header; the other classes are named as "cannot move: no
seat of this faction" and are not run (D34 ran nineteen classes that seat only factions 0 and 1).


**77 (new, 2026-11-24-1431):** an art or view brief's frame-time criterion is judged on a quiet window. When the
developer's and QA's bench both ran beside another track's test process (M6-VH9: capsules x1.45-2.0 slower than
the last session's, so every figure row was "within the window's factor"), the Producer runs the pinned rows alone
on the merged tree at the ACCEPT and the log carries that figure; a brief tells the view's QA to run the bench
after the other tracks' suites have ended when it can. And a criterion of the form "only these files change" is
checked at PLAN against every other criterion that asks for a new mark in a file (M6-VH9's 11 against 6: rule 66).


**78 (new, 2026-11-25-0924):** a brief that asks for a search ("find the order that meets the bar") names the levers to vary
(which steps carry a switch, each step's count, time and position) and the developer's report says which levers were not
varied; "none meets the bar" is read as "none of these" until then (D-H10: all eleven candidates kept the Shaman step's
count of 2; QA's one-Shaman orders halved the shortfall: BUG-1721). And a ruling about how existing code behaves is
checked against that code at PLAN when the brief forbids changing it (M7-H3 item 10: the `null` switches).

**79 (new, 2026-11-26-0207):** a ruling of the form "the same answer live, after a load and in playback" is checked
at PLAN against what a save actually keeps (M6-V29: the view latches its result live, a save keeps no order of "draw"
and "defeat", and the brief forbade the sim change that would: BUG-1790; rule 66's family). And rule 58 widened: a
helper that *replaces* a data field also removes every field that can override it (`buildOrder` and `buildOrders`:
BUG-1771), and sim QA's rehearsal of "what the data track will ship" uses the data track's real fixture when one
exists, whole (D37's Normal fixture carries `throughReserve`; the M7-9 rehearsal kept the shipped `buildOrder`).

**80 (new, 2026-11-26-0717):** a brief's rehearsal or "second shape" is loaded on a scratch clone at PLAN before
it is written into the QA focus (the sim's QA focus asked for a Teblor `standard` with entries for all three
difficulties, which the loader's ruling (a) refuses; QA chose a shape that loads, `buildOrder` = Easy's with
`normal` and `hard` entries: rule 78's family). And whatever a criterion asks for "in the report" (a rule 71
class list, the owner's review table) is also written where QA can read it: the page or docs section the task
owns, or a scratchpad file the brief names (D38's criteria 7 and 9 were "partly verified" and "unverifiable" by
QA because they lived only in the developer's returned text: rule 67's family).
**81 (new, 2026-11-26-0717):** the conductor refreshes `studio/.session.lock` at every phase change and at least
every two hours while a suite runs, and says so in its notes to the Producer (this session ran about ten hours
against the lock's three-hour window; three refreshes kept the hourly fallback from starting a second session).
A session that could not refresh its lock is logged as an incident.

**82 (new, 2026-11-26-1847):** a sim task that steps the save format hands over, by name, every test in another
track's folders that loads a stored save fixture (at PLAN: grep the content test folders for the fixture files and
`Simulation.Load`), as rule 68 does for pins; "the default loop green" is never written beside rows the format
step must turn red (M6-S14: three data-track rows, BUG-1859, S2, one fix round; the Producer's own miss). A
fixture row written since then relabels its bytes to `SaveFormat.CurrentVersion` before its data-hash proof.
**83 (new, 2026-11-26-1847):** the developer of a pin-move task runs every Stress class in the Producer's grep
file, not only the classes on the pin list, and the report names any it did not run (M6-S14:
`M5H5HuntAfterDefeatQaTests` was in the grep, not on the list and not run: BUG-1861, found by QA). And a
criterion of the form "equals the base" says at which commit it must hold when later items of the same task
move the thing compared (M6-S14 criterion 3: rule 66's family).


**84 (new, 2026-11-27-0817):** a Producer decision that leaves a case out "because it nearly never matters" is
checked at PLAN against the shipped data it rests on, and the brief's QA focus names the case (M6-SH3: "a bank that
buys a drop-off nearly always buys a unit" was false, every small drop-off costs 0 gold / 75 wood: BUG-1893, found
by QA). And a criterion that names the staged state of a regression test ("a staged Moving worker") adds "or the
state the trace finds", since the brief is written before the trace (M6-SH3 criterion 7: rule 78's family).

**85 (new, 2026-11-27-1857):** before a brief item is written to cure a traced loop, the Producer reads the trace's
own counters for the trigger the cure assumes, and the brief says which counter shows it (M6-S15 D was written for
"a hunt the defense recalls"; in the trace `HuntsStarted` stayed 2 and no recall happened, so D moved one other row
and not the traced match: BUG-1932). Rule 70's "each item measured apart" is what caught it; keep it for every
multi-item AI task. And a developer's bug-file patch is applied by the QA of that track or, failing that, by the
Producer at the ACCEPT; the session log says who did.

**86 (new, 2026-11-28-0327):** every brief, on every track, writes the default loop as its exact command
(`dotnet test sim/Rts.Sim.Tests --filter "Category!=Perf&Category!=Stress&Category!=Soak"`) and says "never a
bare `dotnet test sim/Rts.Sim.Tests`" (the view developer ran the bare command CLAUDE.md lists: the whole suite
with Stress and Soak, 6.5 hours, until the conductor noticed). A developer whose loop runs past an hour checks
what it is running; the conductor looks at a builder that has been silent for two hours. **Rule 69 widened:**
an agent never changes the priority, affinity or state of a process it did not start itself, by recorded PID
(the sim's QA lowered the view track's test process for 25 minutes, taking it for its own). **Rule 75
widened:** a brief that asks for a recommendation names every difficulty that plays the content in its scope
(D40 named Hard only in the QA focus: BUG-1963). **Rule 78's family:** a ruling's wording about what a unit
"may stand on" was checked against no code at the PLAN (M8-5's "standable for its size" means nothing in
today's rules; corrected at the ACCEPT, docs/01 2026-11-28 (c) (1)).


## Watch-outs (all tracks)
- **New this session (0327): six content rows pin today's AI tables again.** `D38ShippedOrders*` (two, Stress),
  `AiOpeningPairsReportTests.Bug0982_*`, `DH6ThresholdQaTests.Bug0982_KeepEighteen_*` (Stress),
  `DR35ProsePinQaTests.Malazan_Bug0982Prose_*` and `D40PagesQaTests` (default loop) read teblor.md's and
  malazan.md's D40 tables. Any sim task that moves Normal, Easy or Hard AI play turns them red: the brief hands
  them over by name or says which bug id they are skipped with (rule 68; "At the PLAN" item 4).
- **New this session: `teleport` is a supported effect kind.** A test that needs "a planned, refused effect
  kind" has none left (`DataLimits.PlannedAbilityEffectKindIds` is empty); `AbilityLoaderTests.UnknownKind_*`
  is the model. A test that forges a teleport ability uses `Abilities/TeleportScenes` (rule 58).
- **New this session: a unit model may be rigid.** A scene that reads a model slot's `AnimationPlayer` must
  tolerate none; the manifest has three lists (`models`, `buildings`, `rigidModels`). The scene loop is **139
  scenes**. `tools/qa/unit-kit-errors-v33.ps1` exits 1 on purpose until BUG-1952 and BUG-1954 are fixed.
- **Session length:** 0327 ran about twelve hours; 6.5 of them were the view developer's unfiltered test run
  (rule 86). The sim's QA full beside two other tracks: default loop 1 h 28 m, Stress 6 h 13 m.
- **New this session (1857): a hall-less AI seat builds its small drop-off, and a starved seat buys what it can.**
  A scene or test that stages an AI seat with a worker, no drop-off and 75 wood sees a Build at the next think;
  one that stages a seat whose pick can never be paid sees a Train of a cheaper unit or a worker. Stage under the
  drop-off's price, or expect it.
- **New this session: the draw rule's drop-off clause.** A seat with a worker, no finished drop-off and a bank
  that pays a drop-off of its faction is not spent when the rest of the bank plus carried and map resources pays
  a unit (Malazan: 75 wood and gold in the ground is enough). A test that stages "spent, worker alive" keeps the
  wood under 75 or empties the map.
- **New this session: every building type is a model.** A scene that needs a box uses a site, `BuildingViews.UseModels
  = false` or an empty model folder. The scene loop is **137 scenes**. `tools/qa/kit-errors-v32.ps1` exits 1 on
  purpose until BUG-1952 is fixed (in no gate).
- **New this session (0817): the draw rule asks for a finished drop-off.** A scene or test that stages a seat
  "able to train" through gold or wood on the map gives it a live worker **and** a finished drop-off of its own
  (`DrawViewTest.DropOffFor0` is the model; a Town Hall is one). Wood counts: a seat with gold for a unit and no
  wood for it is spent. A test that writes store arrays directly calls `World.RecountDraw()` (it rebuilds the
  new counters too). The next sim task loosens this once (BUG-1893: a bank that pays for a drop-off).
- **New this session: all ten Whirlwind buildings are models.** A scene that reads a Whirlwind building's box
  sets `BuildingViews.UseModels = false` or uses a type that is still a box (six left; none after M6-V32: use a
  site). Model counts are read from `tools/asset-manifest.json`, never a literal. The scene loop is **135 scenes**.
- **New this session: `tools/qa/kit-errors-extra.ps1` exits 1 on purpose until BUG-1911 is fixed**; it and
  `tools/art/test-kit-errors.ps1` are in no loop (Blender, about a minute each).
- **"Pinned matches" bullets below are stale:** the current list is under "Where things stand" and in docs/03
  "Implementation (M6-SH3)".
- **New this session (1847): the save format is 11 and `rules.json` carries `ai.minWorkers` 4.** A test that
  writes a format literal reads `SaveFormat.CurrentVersion`; a helper that forges an `ai` block tolerates the
  field (rule 58); "the data before M6-S14" is the shipped data with `ai.minWorkers` 1
  (`Draw/DrawScenes.BeforeWorkerFloor`), which hashes as the old data.
- **New this session: a seat below four workers trains workers before anything else it can afford.** A scene
  that stages an AI seat with fewer than four workers and counts its Trains, its bank or its queue sets
  `ai.minWorkers` 1 on a copy or expects the floor's Trains (three thinks, one each).
- **New this session: the AI's rally point is sticky.** It moves only when the nominal point is farther than
  `ai.rallyReach` from it or it stops being acceptable; a scene that expects the point to follow a new target
  at once moves the target farther than that.
- **New this session: a blind re-scout may take a gatherer**, at most `ai.scoutReplacements` lost in a match.
  Bounds on "scouts sent / lost" are `2 x scoutReplacements + 1` (the first, the replacements, the blind ones).
- **New this session: `M5H5HuntAfterDefeatQaTests` has a named allowance** (`HarmlessToAlliesWithAnEnemyInside`:
  a positional cast of an enemy-only ability with no friendly-fire damage and an enemy within its radius, onto an
  ally's building, is counted and printed, not red). It is private to that class; `TeamAiSoakStressTests` and
  `AiTeamTests` keep their own strict copies.
- **Five rows are skipped waiting for the data track's re-measure** (BUG-1851 x 3, BUG-1853 x 2). They stay
  skipped through the sim's hardening (it moves AI play again); the re-measure is the data task after it. Rule
  57's "two sessions" clock starts at the sim's hardening ACCEPT.
- **"Pinned matches" below is stale since this session:** the current list is under "Where things stand" and in
  docs/03 "Implementation (M6-S14)" F.
- **STATE.md's short form is deliberate** (see "Where things stand"); do not grow the Now table or the queues
  back into history.
- **New this session (0717): the Teblor `standard` ships `buildOrders` and `throughReserve`.** Its `buildOrder` is
  the Normal seat's list only; Easy and Hard play their entries. A test or report that means "what a seat plays"
  reads `AiPlayer.Steps` or `AiOpening.BuildOrderFor(difficulty)`; one that replaces a list calls
  `AiScenes.SetBuildOrder` (sim folders: enforced by `Ai/BuildOrderHelperSourceTests`) or removes `buildOrders`
  itself (content folders: BUG-1840 for what is left). A shipped opening with an entry for all three difficulties
  does not load (ruling (a)). The golden-header rows are four (`MaxAliveLoaderTests.TheHash_*` is new): a data
  brief that moves the hash regenerates the header and all four follow without an edit.
- **New this session: a unit type may carry `maxAlive`.** No shipped unit does. A test that forges it uses
  `Economy/UnitLimitTests.s_capped` / `s_pack` (they strip any shipped `maxAlive` first: rule 58). A test that
  writes store arrays directly calls `World.RecountDraw()` (it rebuilds the limit counts too). `TrainError` has a
  new last value, and `ui.json` `train` must hold a text for every value or the game does not boot.
- **New this session: eight Teblor building types are models.** A scene that reads a Teblor building's box sets
  `BuildingViews.UseModels = false` or uses a type that is still a box (Stables & Kennels, Breaker's Hall:
  `ViewHardenVh9Test` P2 uses the Stables). A model's drawn height is the fitted height x the data `scale`. The
  scene loop is **130 scenes**; under load `BenchTest`, `QaM27Test`, `QaH1Test` and `QaV3Test` fail on time and
  pass alone (`QaV3Test` took 899 s under load: run it with `-TimeoutSec 1200`).
- **`tools/import-assets.ps1`'s PASS line is not proof until BUG-1831 is fixed:** after an import check `git
  status` and the file hashes. A Godot `--import` hung 53 minutes under load in QA's run; alone it took 21 s.
- **New this session (0207): an opening may carry `buildOrders`** (no shipped opening does until D38). A test
  that sets an opening's `buildOrder` on a JSON copy must remove `buildOrders` (BUG-1771); a seat's list is
  `AiPlayer.Steps`, never `Opening.BuildOrder`. A scene that plays to a draw reads the notice through
  `SimRunner.Ticked` (`DrawViewTest` is the model); `QaM6V29Test` prints `KNOWN BUG-1790` on purpose.
- **New this session: a two-process row's limit is processor time.** `MapFileTests.RunChild(..., seconds)` ends its child when
  the child and its test host have used `seconds` of processor time (wall ceiling 3x). A child on several cores can
  use more than one second a second: read "used more than N s of processor time" on a small limit as that before
  calling it a hang. A queued-order notice is view-only: `World.DroppedOrders` is emptied every tick, so a scene
  must read it through `SimRunner.Ticked`, never once a frame.
- **New this session: a click is tested against what is drawn.** `SelectionController.BuildingOnRay` /
  `GhostOnRay` replace the box-only picks in `EnemyAt`, `ContextTarget`, `PickResource`, `PickBuilding`; a unit
  wholly behind a model is not click-picked (`HiddenByBuilding`). A scene that clicks beside a Keep or Barracks
  model must pick a pixel on open ground or select the unit directly (`M3PlayableTest`'s seed-6 builder,
  `ReplayPlaybackTest`). Older scenes that pinned the 3 m box were adapted: `BuildingScaleViewTest`, `QaM7V4Test`,
  `QaV3Test`.
- **New this session: `ai.json` steps may carry `throughReserve` / `noReserve`** (no shipped step does). A test
  that forges the Teblor `standard` (`Ai/TeblorSwitchOrders`, `Stress/ReserveSwitchReportTests`, QA's
  `M78ReserveSwitchQaStressTests`) reads the shipped file: when the data track ships switches there, those
  helpers must tolerate them (rule 58). `noReserve` on an expand step = never expands (BUG-1663, by ruling).
- **New this session: `World.DroppedOrders`** is output like `Deaths`: emptied each tick, not hashed, not saved;
  an entry's unit may be dead when read. `SaveRestoreQaTests` lists `_droppedOrders` as not saved.
- **Session length:** 1431 ran about 10 hours with no pin move (sim QA full: default loop 2 h 56 m, Stress
  3 h 35 m under load; the data's QA first ran the wrong filter and lost 2 h: say the filter in a light brief).
- **New this session: a unit type may carry `attack.fromStealthBonus` and a `nearbyOwn` passive.** No shipped
  unit does. A test that forges them uses `Vision/HitBonusScenes` (rule 58). With either anywhere in the data,
  `World.HitBonusInData` is true and every hit by a field type reads `HitFactor.Of` (one status scan; for a pack
  type one grid query into `World.ShoveNeighbors`, so never call it inside movement's phases 8-9).
  `PassiveLoaderTests` pins four triggers; `DataContentHashTests` pins `UnitPassive`'s nine properties.
- **New this session: two building types are models.** A scene that reads a finished Garrison Keep's or
  Barracks' box mesh, material or bar height sets `BuildingViews.UseModels = false` before binding or reads
  `ModelOf` / `BarY` (`BuildingScaleViewTest` and `QaM7V4Test` are the models). Picking follows the drawn shape since M6-VH9
  (BUG-1630). A building's model is found by its id under `game/assets/models/<faction>/<id>/`; the data has no
  `model` field for buildings. `QaM6V26Test` passes with its known-bug rows printed; `--strict` makes them fail.
- **New this session: the Teblor `standard` has the Carver and the Anointing at steps 19 / 20 (10:00).** In
  `ai.json`, research and build steps ignore the reserve while train steps obey it, and a step behind a waiting
  expand step spends only above the reserve (Request 55): **file order is behaviour**, and it changes with the
  sim's next task.
- **The data hash moved (A732F387C2BB7E4D, D34):** every save and recording fixture from before is refused. No
  hash move is planned next session (the sim's AI follow-up moves pins, not the hash, unless it adds an `ai`
  knob to `game/data/common/**`: then it is the session's one hash move and the data track ships no data).
- **Session length:** 0926 ran about 21 hours. The sim developer's last full loop took 6 h 34 m beside the other
  tracks; the view's and data's QA were done hours before the sim's. Perf was evidence this time (214 / 0 / 3
  alone).
- **New this session: a unit type may carry `stillStealth`.** No shipped unit does. A test that forges it uses
  `Vision/StillScenes` (rule 58). With the field anywhere in the data, every world allocates `UnitStore.Still`, the
  save gains a `STIL` part and a held unit's Stealthed entry shows `TicksRemaining` = timed part +
  `StatusSystem.Holders`: a test that reads a Stealthed entry's ticks on forest or stand-still data must subtract the
  holders.
- **New this session: the AI's openings changed (D33).** `cadre_rush` waves at 16 pop, `holy_war` at 14, the Teblor
  `standard` has 29 steps and trains a Breaker, a Rider and a War-dog pack before its expand step. In `ai.json` a
  step after a waiting expand step spends only above the expand's reserve (Request 55): **file order is behaviour**.
  The FFA criterion row is Vathar seed 1; the retrain twin is Raraku seed 5.
- **`ModelViewTest` pins the capsule types as an exact set of six** (the criterion's own list). A new unit type
  without a model (the Shadow roster, a test faction on shipped data) turns it red: the task that lands one hands the
  view that list (rules 54 / 55 rehearsal).
- **Session length:** 0816 ran about 26 hours (three default loops of 1-2.7 h, two Stress runs of 2.6 h and 4.8 h,
  the data's pin runs; QA started per track as builds finished). Rule 72 removes the second Stress run. Perf was
  evidence only in the first inspection (the re-check hit the PC's slow state; base failed the same rows).
- **Smoke can fail once on stale import state** (`Can't find file 'uid://...'` / `Unrecognized UID` lines in a
  worktree's `.godot` cache after another branch's assets were merged): the re-run passes. Two developers saw it this
  session; it is not a finding unless the second run fails.
- **Pinned matches after D33** are listed under "Where things stand"; the older "Pinned matches on `main` after
  M6-S12" bullet below is right except for those rows.
- **The default loop is green on `main`**; the Stress category has no expected red row since 1431 (the BUG-1621 row is skipped with its ids).
  `main` builds **0 errors / 0 warnings**.
- **New this session: the AI's rally point may differ from `hall + rallyDistance`.** A test that stages an AI seat
  and expects its army at the nominal point must keep one-cell lanes (between its own buildings too) more than
  `ai.rallyReach` away, or read `Board.Rally`. A rebalance now goes to the node nearest the worker's nearest finished
  drop-off; a blind seat (phase 2, short of a resource, no live node known, an idle worker) sends a scout on the
  first think of an `ai.scoutAfter` window: a staged seat that must sit still needs a known node of both kinds or no
  idle worker.
- **A construction site is not a drop-off** (M6-SH2). A test or scene that places a drop-off building and expects
  deliveries there must finish it first; a loaded worker with only a site standing waits in state `Returning`. The AI
  retrains a worker when it has none: a test that keeps a seat worker-less must also keep it without the gold
  (`HuntTests.TheRingLeg_*` is the model).
- **Unit models are one surface now.** A scene that pinned a surface count or a team surface index reads
  `UnitModels.AtlasOf` / the one `team` material (`ModelViewTest`, `TeblorModelTest`, `QaM7V5Test`,
  `OverlayLineTest` were updated). A new model type goes through `tools/art/build_unit.py` `build_atlas`; the role
  PNGs no longer exist. Team texels are lit Burley (1-4 levels brighter than before M6-V24): a pixel pin from
  before is stale.
- **Session length:** 2036 ran about 11 hours (Stress 4 h 17 m beside the default loop; the view's default loop
  2 h 43 m under that load). The Perf category was not evidence (the PC's slow state: `ASweepRetarget` 78 us).
- **Session length:** 2136 ran about 22 hours (the Stress category 3.8 h and 4.0 h beside the default loop; the
  default loop 43 m to 2.5 h under load). M6-S12 is QA full with a pin move again: see "At the PLAN" item 4.
- **New this session: a gather loop ends for a queue** (`EconomySystem.EndsForQueue`, only when `QueueCount > 0`). A
  test that parks a worker on a loop with a queued order must put it in reach of its node with a drop-off standing
  (`ViewApi/OrderPathTests.QueuesBehind_*` is the model), or the queue starts at once. The AI never queues.
- **`EndGameHardeningTests.PaleHillsSeed2_FourSeats_*_TwoProcesses_*` has a 1,200 s wall limit** and failed under a
  contended Stress run (3 m 11 s alone): a Stress red there counts only when it fails alone.
- **Scratch clones left behind (permission prompt denied):** `qa1536\m6vh8-qa-clone` and `m6s11-qa-clone` in session
  e9f70028's scratchpad; harmless, on the owner's housekeeping list.
- **`gatherOverlap` 0.5 is in the shipped `rules.json`.** A test that means "the rule off" removes the field from a
  copy (`GatherOverlapScenes` writes or removes it itself; rule 58); "the base's data" in a fixture means the field
  taken out (`D32PreFixtureTests`). Any value above 0 turns the gather floor on.
- **Session length:** 0506 ran about 9.5 hours (the sim's QA full: default loop 1 h 42 m and Stress 2 h 3 m beside
  the other tracks). Keep the data task light next session and tell the view's QA to run timing rows alone.
- **The view's scene loop is 122 scenes** (`ViewHardenVh9Test`, QA's `QaM6VH9Test` and `QaM6VH9FixTest` are new). `BenchTest` (7 s),
  `MinimapTest` (0.5 ms), `DebugOverlayTest`, `QaM25Test`, `QaM27Test` and `QaH1Test` flake under load and pass alone.
- **`ViewApi` source may not name `World` or `UnitStore`** (`TerrainMeshBuilderQaTests.ViewApiSource_HasNoSimMutatorsOrTickCalls`):
  `OrderPath` is built from the store's arrays, handed in by the view (`OrderPathView.NewReader`).
- **Fifteen unit types are models** (the eleven before plus Cadre Mage, Sapper, Priest, Zealot); six are capsules
  (`ModelViewTest` prints "15 models, 6 capsules" and names them: Wickan Lancer, Horse Raider, Catapult, Battering
  Ram, Destrier Rider, War-dog). A count of model types is read from `tools/asset-manifest.json`, never a literal. A
  model file holds the 1.84 m base figure; the data `scale` is applied by the view. Bars and marks sit over the figure
  as drawn (`UnitViews.OverlayLines`); robes, veils and satchels are rigid boxes on a bone (a leg shows through).
- **Session length:** 2026-11-14-2156 ran about 7 hours (builders and QA about 6; one sim fix round; the lock was
  refreshed four times). QA full on the sim beside a standard and a light pass still gave default loops of 1 h 4 m
  to 1 h 15 m against 22 m alone. Next session the sim is on QA full again with pin re-measures: keep the data task
  light and tell the view's QA to run its bench last.
- **The third faction's order of work now:** M6-S10 (the wedge + the gather value; every opening measurement is
  redone after it) -> data **D33** (BUG-1420) as the start of the balance pass -> the sim reads the Frenzy report
  again (Request 53 part two). The Teblor humanoids are done; the Rider and the dog wait on the owner's packs. M7
  criterion 4 is ticked after the balance pass; the end-of-M7 hardening follows it.
- **Three factions ship now.** A fixture that means "the two original factions" uses `TestSim.TwoFactionData`,
  `TestDataDir.CopyOfShippedTwoFactions()` / `CutToFirstFactions(2)` (sim) or `ThirdFactionForge` (view, cut to two).
  A pin about "every shipped unit" must be true for the Teblor too (a bite, a pack, a scale, a self-cast aura, radius
  0.75, regeneration).
- **Radius 0.75 is a fourth radius class** (+131,072 bytes on a 1024 map; the shipped-data memory row allows it by
  class count). A single-type 0.75 m crowd arrives about 40% less often than a 0.4 m one on the crowd sweep's maps
  (`Stress/WideCrowdStressTests`, a report with no bound): 500 to 4 points 172.6 v 288.1 mean arrivals, 128 to 64 goals
  58.4 v 112.1. If a sim task changes movement, re-run it and print both columns.
- **The scene loop is all green: 111 scenes** (`OverlayLineTest` and QA's `QaM6VH8Test` are new; `QaM6V21Shots` and `ModelShots` are windowed tools, not in the loop). `QaM6V20Test`
  samples after a forced collection (objects flat at 3,252); BUG-1350 is fixed by cause, so an ERROR line there is a
  finding. Rows that flake under load are listed below; any other red row is a finding.
- **Model animation is manual:** every model's `AnimationPlayer` is in manual mode and `UnitViews._Process` advances it
  through `CrowdAnimator` (48 nearest every frame, the rest 1 frame in 3). A scene that calls `Sync` directly and wants
  motion calls `AdvanceAnimations(delta, eye)` too. A model shows no worker tint (`ShownTint` still records the state).
  Since M6-V21 the figures follow the game speed (`UnitViews.AnimationRate`: the runner's speed, 0 while the tree is
  paused); a replay that has reached its end is not paused, so its figures keep moving in place (a small view item).
  Each model type has its own `AnimationLibrary` (state names -> the shared clips, from the clip map in the `.glb`'s
  glTF extras); a slot's type and model are set before the fog check.
- **Unit models are on by default** (`UnitViews.UseModels`; `--placeholder-art` forces capsules). Five scenes pin capsules
  and set it false: `EconomyViewTest`, `QaM6V3Test`, `QaM7V3cTest`, `ScaleViewTest`, `ShellTest`. A new scene that reads a
  slot node's own mesh or material must do the same or read `ModelMeshOf`. The model files are Git LFS: a clone needs
  `git lfs pull` then an import (a pointer file gives the capsule and one warning, never an `ERROR`).
- **`tools/import-assets.ps1` needs Blender 5.2 and `asset-sources/` (the main checkout's)**; its outputs are committed and
  a re-run is byte-identical (QA, fresh clone, 180 s). `tools/asset-manifest.json`, `tools/import-assets.ps1` and
  `tools/art/**` are the view track's from now on (the rest of `tools/**` stays the sim's): say so in each brief.
- **The Teblor rows are on `main`.** A Frenzy status id sorts after `stealthed`, and `teblor_frenzied` is the last row
  of `common/statuses.json`: a brief that adds a status says where it sorts (`StatusLoaderTests.Shipped_Regenerating_*`
  pins the sorted order on purpose). The two golden data-hash pins
  (`FactionOrderTests.TheShippedContentHash_IsTheGoldenHeaders`, `QA/PackQaTests.TheShippedDataHash_IsTheGoldenHeaders`)
  are sim-owned: a data brief that moves the hash is handed them by name (rule 51).
- **Two tracks must not both move the data hash in one session** (each regenerates the golden's header and checksum:
  a certain conflict). A sim task that ships a value in `game/data/common/**` and a data task that ships a faction
  file are planned in different sessions, or one of them lands test data only.
- **Every data change moves the golden header now** (the Teblor use `damageBonus`, `onEnd`, `statusDuration`, a
  building `scale`, `carry` and a per-opening share): batch data changes into one hash move a session, and say in the
  report that older saves and recordings stop loading.
- **`QaM7V3aTest` fails on purpose at six shipped factions** ("no room for three clones under 8"). `ThreeFactionTest` and
  `RegenCueTest` never show the real Teblor (the forge cuts them away): M7-V3c adds a scene that does.
- **`tools/qa/third-faction-copy.ps1`'s display name "<id> (Malazan copy)" trips BUG-1230** at 1152 x 648 with five
  factions (5 setup scenes red from name width): use short ids or expect them.
- **A QA scratch scene left a data copy** at `%APPDATA%\Godot\app_userdata\RtsGame\qa-teblor-shot\` (could not be
  deleted: permissions). Harmless. Scratch scenes should write under the scratchpad, not `user://`.
- **A dead session loses the developers' reports and bug patches** (they live in the conversation / scratchpad). When a session
  is resumed, QA writes the proof lines and the Producer applies them at ACCEPT.
- **Three test hosts at once** flake the wall-clock Perf and scene rows (rules 42 / 53). The default loop is ~25-30 min alone,
  ~45-90 min beside other suites. **BUG-1170 is closed as machine state:** a Perf run is evidence only when `ASweepRetarget`
  reads near 16 us (85 us = the PC's slow state; do not chase it).
- Scene rows that flake under load and pass alone: `DebugOverlayTest` and `QaM25Test` (1 ms rows), `MinimapTest` (0.5 ms),
  `BenchTest` (7 s), `QaH1Test` (600 s timeout).
- Merge conflicts to expect: `studio/bugs/README.md`, `studio/qa/coverage.md` (both sides kept), docs/03 when two tracks
  append an "Implementation" section (keep both, the sim's first).
- A developer must never kill another track's Godot or `testhost`; a developer ends its own (rule 52). **The developer cannot
  write `studio/**`:** bug-file updates come as a patch in the scratchpad; the Producer applies it.
- `tools/qa/third-faction-copy.ps1 -Repo <scratch clone> [-Id <id>]` makes a Malazan copy; a Whirlwind-shaped copy is made
  by hand (`Stress/M7H1KillCounterQaStressTests.AddWhirlwindCopy` is the recipe); a Teblor-shaped one is the `teblor`
  folder under another id (QA's `barghast`).

- **Pinned matches on `main` after M6-S12 (every one re-measured once, old values in "was" comments; docs/03
  "Implementation (M6-S12)" item 6 lists old -> new):** the Hard v Normal tally **34 / 7 / 1** (Raraku 13 / 1 / 0,
  Vathar 12 / 2 / 0, Pale Hills 9 / 4 / 1); `MatchCriterionTests` (Vathar **seed 1** 23,244 / Raraku seed 3 27,394 /
  Pale Hills seed 1 33,230 / generated **seed 1** 21,876 / FFA 38,690 / 2v2 61,686; `HalfWay` 11,622);
  `StandardPresetPinQaTests`, `NonHardMatchPinQaTests`, the eight `CounterCompositionTests.TheNonHardPins_*`,
  `ReserveTwinTests`, `SharedVisionFfaPinTests`, `OutcomePinM73bQaTests`, the premap AI replay, `save_ai_seed2`,
  `CliTests.Match_TheLiteralRow_*`; unchanged: `HardKnobsPinTests`, `seed21_playable.replay`, the golden. Stress:
  `AiDeterminismTests` (`HuntSeed` 2: ends 51,218, 2 hunts; its comments still carry M6-SH2's figures),
  `HuntStressTests` (`MidHuntSeed` 2; **the four-seat FFA oracle row seed 2**, 59,951, the same match as
  `FourAiSeats_OnPaleHills_Seed2_KnownStall`: drop that twin at the next pin move), `M6Sh2DeterminismStressTests`
  (the retrain twin on **Raraku seed 3**), `M6Sh2QaStressTests` (the save sweep on **Raraku seed 2**),
  `StarvedSaveTwoProcessQaStressTests` (Raraku seed 1), `ReservePairingsStressTests` (`KnownNoAgeTwo` (2, 0, 1, 1)),
  `MatchRowsM6S10Report` (seeds 1-8 on the three maps: all end). The next sim task that changes Normal AI behaviour
  or gather movement re-measures all of them (rules 43 / 45 / 71).
- **Known stalls / skips with ids on `main`:** the four-seat Pale Hills FFA seed 1 (BUG-1068 / 1116 / 1559: the
  map's gold is gone by 30,000), seeds 3 and 4 (BUG-1536, the owner's question), seeds 6 and 7 (no end by 144,000,
  measured in M6-S12's fix round, same shape); the five `KeepCornerCureQaStressTests` rows (BUG-1463);
  `EndGameHardeningTests.ALoneIdleWorker_*` (BUG-1116), `M5H5HuntAfterDefeatQaTests.A2v2_*` (BUG-1149),
  `SimHardeningM5H5QaTests` rows 5 / 6 (BUG-1150), `CounterMemoryQaTests.AHardSeat_ThatWatched20HorseRaiders_*`
  (BUG-1156), BUG-1161's three rows, `RegenQaTests` rows for BUG-1165 (2) / 1166 (2); the view's `QaM7V1Test`
  zoom-40 1.5 head row; `DebugOverlayTest` and `QaM25Test` 1 ms rows flake under load.
- **Criterion 6 of M5 (the owner wins on Easy, loses to Hard) is owner-only:** M5 is signed off the session the owner's note lands.

---

## Sim track

### Current session plan
See "Current session plan (2026-11-28-1607)" at the top of this file: this track's brief is there in full.

### Where we are
M8-5 accepted: the teleport effect on test data (Request 56 G5). Counter **2 / 4**. Open sim debt that changes
AI play or match ends: BUG-1935 (S3, cure decided), BUG-1932 (S3, direction decided), BUG-1933 (S3, trace
first), BUG-1934 (S3), BUG-1930 (S3), BUG-1931 (S4), BUG-1894 (S4); that does not: BUG-1936 (S3, latent,
decided), BUG-1490, Request 60, BUG-1149's strict row.

### Next task candidates
1. **The second computer-player task (proposal; QA full, a pin move, 20 bug ids):** **BUG-1935 first**
   (decided, docs/01: in `PickNeverPayable` / `CanEverPay` a known node counts as income only with a finished
   drop-off or a drop-off site, the test `ReserveFillable` already uses; un-skip QA's row), **BUG-1932**
   (decided in direction: a hunt does not take a sighting the base's defense is answering; make it exact at
   the PLAN against `MilitaryManager.Fresh` and the defend radius; measure on
   `Stress/PaleHillsStallTraceTests`), **BUG-1933, trace first** (why a seat with nine workers and 538 gold
   never builds a producer: is it `HallFirst` returning true every think while the hall keeps being razed?),
   BUG-1934 (a site whose joins are spent and a loaded last worker), BUG-1930 (the blind re-scout's route).
   Each its own commit, measured apart (rule 70). The content rows it turns red: "At the PLAN" item 4.
2. **M8-6:** Request 56 G6 (`"slot": "summoned"` with no `trainedAt`), G7 (ability `requires`), G8 (the AI
   casts a summon) on test data, with **BUG-1936** (decided: a carried victim's shots keep their course; a
   small change in `ProjectileSystem.Track`, its own test, QA's pinning row flipped). No AI-play change on
   shipped data except G8, which no shipped ability reaches: check at the PLAN (the Whirlwind and Teblor have
   no summon; if a shipped summon exists, G8 is a pin move).
3. The save riders (BUG-1490, Request 60): one format step, rules 50 / 82.
4. BUG-1894 with the "can produce" question (docs/01, the 2026-11-27-1857 ACCEPT row, Q4; check on shipped
   prices first: rule 84). "Press the attack while the draw clock runs" (needs a design).

### Watch-outs
- **A teleport ability on test data makes the AI's ground rule skip it** (`TeleportSystem.IsTeleport`); a
  test that wants an AI teleport cast must wait for G12.
- `World.Neighbors` and `FlowFieldCache.BuildScratch` are borrowed at a teleport's resolve (phase 6), as a
  summon borrows the second: a new phase-6 rule must not hold either across a resolve.
- The snap is ring by ring: a ring-2 cell can be nearer the wanted point than a ring-1 corner cell and still
  lose. Documented and ruled; do not "fix" it.
- Rule 85: before a brief item is written to cure a traced loop, read the trace's own counters for the
  trigger the cure assumes.
- `Stress/M6S14FourSeatQaStressTests`, `Stress/M6Sh3RarakuQaReportTests`, `TeamAiSoakStressTests` are
  Soak-tagged: by name only. `Stress/SittingSeatOracleQaStressTests` (104 matches, report only) is the oracle
  for "a seat that sits"; use it as the before / after measure of the AI task.

## View track

### Current session plan
See "Current session plan (2026-11-28-1607)" at the top of this file: this track's brief is there in full.

### Where we are
M6-V33 accepted: the Catapult is a studio-made rigid model; a model with no skeleton is drawn rigid. Counter
**3 / 4** (the task after next is the clean-up). 16 of 21 unit types are models. 139 scenes. Bench on a quiet
window (QA, 14:20-14:26, ABBA against the base): 400 figures 6.40 ms (base 6.35), 400 figures + 60 building
models 6.58 (6.47), 400 capsules 0.83, 400 figures with 40 Catapults 6.05, 1,000 figures 16.51.

### Next task candidates
1. **M6-V34 (proposal; QA standard): the second machine and the slope.** (a) `whirlwind_battering_ram` as a
   `rigidModels` entry (docs/04's coverage row; the look of the Ram Yard's slung log; Whirlwind palette), with
   the Catapult's criteria re-used (size from the mesh, facing, eight colours, bars, fog / death / reuse, the
   capsule set four, read from the manifest). (b) **BUG-1955:** a rigid model is pitched and rolled to the
   ground under it (the plane through the terrain heights under its wheelbase or its mesh's ground corners;
   view-only, read per shown machine per frame; a figure stays upright). Criterion: on a ramp every wheel
   bottom within a few centimetres of the ground; on flat ground and a plateau edge unchanged; the bench row
   "400 figures with 40 Catapults" within noise. (c) **BUG-1954:** a unit kit part beyond a generous box is
   refused with the part's label. Out: the arm, wheels, a wreck (candidate 3).
2. **M6-VH11, the clean-up (due at 4 / 4):** BUG-1952 (a string part or a list role fails with a bare Python
   error; then `tools/qa/kit-errors-v32.ps1` and `tools/qa/unit-kit-errors-v33.ps1` exit 0), BUG-1953
   (`TeblorBuildingsTest` on a box), the import script checks every `.import` it wrote for Godot's `[deps]`
   section before `IMPORT ASSETS PASS`, the (3) summary lines that count by file presence,
   `MalazanBuildingsTest`'s type list.
3. **The machines' motion (docs/01 2026-11-28 (c) (2)):** the Catapult's arm as a second node of the same
   file, swung by the view over the windup and back over the cooldown (timed from the sim's ticks, as the
   Sapper's one-shot throw); the stone leaves from the bucket; a wreck marker (the machine's own mesh,
   darkened and tipped) for the corpse's time. Wheels only if the owner asks.
4. Owner-asked only: BUG-1951, BUG-1910, "corral: add a hide tent", "cairn: lighter stone", "catapult: ...".
5. Mounted units and the War-dog once the owner's packs are on disk; the limit count on a button with the
   Shadow roster; BUG-1790's three-sided half after Request 60.

### Watch-outs
- **`ModelViewTest` reads the capsule set from the manifest now** (`models` plus `rigidModels`); a count of
  model types is never a literal. "The 1.8 m figure" rows apply to skinned types only (`SkinnedTypes`).
- A rigid slot has no `AnimationPlayer`: a scene that walks every model slot and reads its player must
  tolerate null.
- The click-pick body of a machine is still the capsule at the sim radius (the bucket end is outside it): by
  ruling, no change.
- The 1,000-figure row read 16.51 ms (16.67 last session): still at the line; report it with every art task.
- `BenchTest`, `QaV3Test`, `QaM6V28Test`, `QaM6VH9FixTest` fail on wall clock or the 600 s timeout under load
  and pass alone. A Godot `--import` can hang under load; time it out and re-run alone.

## Data track

### Current session plan
See "Current session plan (2026-11-28-1607)" at the top of this file: this track's brief is there in full.

### Where we are
D40 accepted: the re-measure, no data byte. Counter **1 / 4**. The three Teblor orders miss 10 of the bar's 20
figures on `bb17bf3b` (BUG-1960 / 1961 / 1962). BUG-1851 is open on one exact allowance (the rule picks 18,
the file ships 16); the re-statement is decided to read Normal and Hard together (BUG-1963). No row skipped.

### Next task candidates
1. **D41 (proposal; QA light; measures nothing, rule 41):** `docs/factions/shadow.md` after M8-5: G5 moves
   from "Schema gaps" to built, Shadow-step's ability row and description as docs/03 "For the data track
   (M8-5)" give them (kind, `affects`, `exceptSlots`, the "alone" rule, "never cast by the computer player
   yet"), the readiness check's rows for it if it has any; BUG-1964 item 1 (teblor.md "one to seven" -> "five
   to seven") and item 3 (shadow.md: say which wordings the narrowed reader reads; no reader change unless a
   shipped description needs one). Files: `docs/factions/shadow.md`, `docs/factions/teblor.md` (that one
   sentence only: the sim's task may re-print teblor.md cells in the same session, so name the sentence),
   `sim/Rts.Sim.Tests/QA/Content/**` for shadow.md's pins. If the sim's brief touches teblor.md at all, drop
   item 1 from D41 (never two tracks in one file).
2. **D42, the session after the sim's computer-player task (QA standard; the session's one hash move):** one
   search per difficulty for the Teblor orders against the bar on every figure (rule 75; levers named, rule
   78: D36 / D37's tables), Normal's Breaker first; the BUG-0982 rule re-stated on Normal **and** Hard over
   the nine pairing seeds, then either the rule's pick ships or the allowance closes; owner review table.
3. The Shadow roster once G6-G8 and BUG-1936 are on `main`.

### Watch-outs
- Owner review tweaks from the inbox come first, always ("cadre_rush: 16" or "cadre_rush: 18" may come: it
  settles BUG-1851 as the owner's decision; 18 is a data change and a hash move, 16 closes the allowance by
  re-stating the rule).
- **A brief that asks for a recommendation names every difficulty that plays the content in its scope, not
  only in the QA focus** (D40: Hard was measured by QA alone; BUG-1963).
- The hour-long Teblor report classes run by name; say the filter in the brief (a light or standard QA never
  runs the full suite: rule 53), and the default loop's exact command (rule 86).
- D40's tables carry the commit they were measured on (`bb17bf3b`); after the sim's next task they are
  history, and their pin rows are skipped with ids until D42 (if the PLAN takes the recommendation).
