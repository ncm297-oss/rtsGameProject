# Handoff: brief for the next session

Written by the Producer at the ACCEPT of session **2026-11-29-2217** (session 2 / 8 of 2026-11-29; 22:17 to
about 03:30 on the 30th). Sim **M6-S17** ACCEPT (feature, 0 fix rounds, QA full PASS with one S4; stage 1
only: the gate failed on g1, no cure, nothing under `sim/Rts.Sim/` changed), view **M6-V36** ACCEPT
(feature, 0 fix rounds, QA standard PASS with one S3 and one S4), data **D-H12** ACCEPT (hardening, 0 fix
rounds, QA light PASS with one S3). **M5 8 / 9 (criterion 6 owner-only), M6 5 / 10, M7 3 / 4, M8 0 / 3.**
Counters: **sim 1 / 4, view 2 / 4, data 0 / 4**. Bug ids next session: **sim 1996-2009 then 2015-2019**,
**view 1989 then 2010-2014**, **data 1969 then 1991-1994**; beyond those, from 2020. Open S1 none; **S2
none**; S3 36, S4 36. The next session is **1 / 8 of 2026-11-30**.

**PLAN of session 2026-11-30-0427 (1 / 8 of 2026-11-30; written 05:40): GO on all three tracks.** Sim **M6-S18**
(the save-file riders, format 11 -> 12, and the sim's tests made roster-ready; feature, QA full) · view
**M8-V1** (BUG-1988, BUG-1971, hidden units look hidden, the limit count, the greyed spell; feature, QA
standard) · data **D44** (the Shadow roster as game data, BUG-1990 first; the one hash move; feature, QA
standard). The briefs are under each track's "Current session plan". **Checks at the PLAN:** `main` =
`c79eda1f`; build 0 / 0; default loop 11,604 passed / 0 failed / 20 skipped of 11,624 (1 h 3 m beside two
rehearsal loops); smoke PASS; the bug index has no doubled row and the eight rows read "fixed"; the stray
`game/tests/MachineWreckTest.cs` is still in the owner's checkout (BUG-1986 stays open). **The roster's
rehearsal (rules 54 / 55 / 58 / 80)** is `studio/qa/rehearsal-0427-shadow/` (the copy, the README with the red
lists): the data loads, the scene loop is 150 of 150 with a fourth faction, the default loop is red in 313
content rows (the data task's landing work) and 46 sim-owned rows (the sim's item E), no AI match pin moves;
Stress, Soak and Perf were **not** rehearsed (the sim's QA runs Stress on the roster tree). **The riders'
rehearsal (rules 50 / 82):** a bare format bump turns 15 sim-owned rows red, no content row and no view scene.
**The view's check:** the building scenes fail a manifest model with no data row (`LastBuildingsTest`,
`TeblorBuildingsTest`, `WhirlwindBuildingsTest`, `BuildingModelTest`), so Shadow models wait for the roster;
and the view has no stealth look at all yet (docs/03 "For the view (M4-V8)" was never built), which became
the view's main item. **Decisions:** docs/01 2026-11-30 (b). **At the ACCEPT:** merge the three branches as
they are on a scratch clone (rule 90), run the default loop and the scene loop there; if the merged tree is
red in rows the roster causes, hold the data branch one session (the D43 precedent) and accept the other two
on their own; take the owner's four pictures on the merged tree with the real roster (rule 56); tick M8's
criteria only for what the shipped data proves. One track regenerates the golden's header: **the data
track**; the sim does not touch the file.

**Next session in one line (proposal, docs/01 2026-11-30 (a) (4)):** data **the Shadow roster as game
data** (feature; a hash move; BUG-1990 first; rules 54 / 55 rehearsal at the PLAN) · sim **the save-file
riders** (feature; one format step: BUG-1490, Request 60, Request 61's bit; rules 50 / 82) · view
**BUG-1988 first, then Shadow building models ahead of the roster** (feature, QA standard) if the PLAN's
check allows it. The sessions after: sim cure 1, then cure 2 ("a winner finishes a beaten side"), one a
session, each a pin move. **If the roster's rehearsal is not clean at the PLAN, swap:** sim cure 1 now
(QA full, a pin move), data BUG-1990 alone (light), and the roster with the riders the session after.

**The default loop.** The Producer ran it on a **merged scratch clone** (`prod2217-accept` in this
session's scratchpad: sim `a9b27421` + view `8acb6add` + data `085f492f`, merged as they are; the only git
conflicts were `studio/bugs/README.md` and `studio/qa/coverage.md`). Build `--no-incremental` 0 errors / 0
warnings; default loop **11,604 passed / 0 failed / 20 skipped of 11,624 in 47 m 56 s (the Godot checks ran beside it)**; smoke **PASS**; scenes alone 16 of 16 PASS (`RamLogTest`, `NoShotArmTest`, `QaM6V30Test` to `QaM6V36Test`, `QaM6V3Test`, the three `Machine*Test`, `RigidModelTest`, `ModelViewTest`, `ProjectileViewTest`). Per branch (QA):
sim 11,485 / 0 / 19 of 11,504, data 11,570 / 0 / 19 of 11,589 (the sim's 3 new rows and the data's 88 are
disjoint; the merged figure also counts QA's `DH12QaTests`: `main` should read 11,604 passed / 20 skipped), view: no `sim/` file, scene loop 150 of 150.

**At the PLAN, first:** (1) the inbox (waiting, none blocking: "finish: ok / both at once / leave it /
first", "ram log ok", "ram: bigger swing", "ram: reach the wall", "ram wreck: no log", and last session's
list; tweaks come before roadmap work, and "finish: first" swaps the order above); (2) the default loop
and smoke on `main` (expect 11,604 passed / 20 skipped; the scene loop is 150 scenes); (3) **the
merge:** `studio/bugs/README.md` has each of BUG-1965-1995 once (the Producer wrote the merged index into
the sim branch; if a row is doubled, the conductor did not take the sim side: fix it by hand) and
BUG-1979, 1976, 1984, 1985, 1966, 1968, 1965, 1995 read "fixed"; (4) whether the owner's checkout still
holds the stray `game/tests/MachineWreckTest.cs` (BUG-1986: close it when gone; never touch that folder);
(5) **the roster's rehearsal (rules 54 / 55 / 58 / 80):** lay a Shadow roster with every hook (a summoned
slot-7 row, an ability `requires`, a teleport, stand-still stealth, a unit limit, a pack) on a scratch
clone and run the default loop and the scene loop before saying "unblocked"; sort the red list into "the
data task's landing work", "the sim's", "the view's" (`ModelViewTest` pins the capsule types as a set:
hand it over by name); (6) **the riders (rules 50 / 82):** grep the content and view test folders for
stored save fixtures and `Simulation.Load`; name every row the format step turns red; one track
regenerates the golden header (the hash moves with the roster and the format with the riders: say which
track writes the file, and the other does not touch it); (7) **the view's item:** BUG-1988's fix is
`!ShotEnds.Of(p, k).AttackerIsBuilding` in `UnitViews.FiredThisTick` (and the same blind spot in
`NoShotArmTest`'s helpers); check on a scratch clone whether a building model whose id has no data row
breaks `BuildingModelTest`-family scenes before planning Shadow building models ahead of the roster.

## Where things stand

- **`main` after this session = the plan check `0f28b291` + sim `a9b27421` + view `8acb6add` + data
  `085f492f`** (plus this ACCEPT's studio and docs files).
- **Data hash 4A5DDEA4C39B9623 and save format 11: unchanged.** The golden replay's body and header are
  unchanged. Saves and recordings keep loading. No AI play changed: every pin stands as after M6-SH4.
- **The sim after M6-S17** (docs/03 "Implementation (M6-S17)"): nothing under `sim/Rts.Sim/`. New:
  `Stress/WinnerFinishTraceTests` (Soak; by name, Release; M1 Vathar 2v2 seed 1, M2 / M3 Pale Hills seed 1
  with Hard in seat 0 / 1; T0 57,820 / 56,760 / 41,890; ends 82,398 / 105,094 / 90,357),
  `QA/M6S17QaTests` (Soak; the same three with no AI hook, end hashes asserted),
  `CriterionMatch.OnItsDefeatTick` and `Ai/CriterionDefeatTickTests` (BUG-1976). Vathar Crossing 2v2 seed
  2 with every check on ends at 44,452 (team 1); the criterion row stays on seed 3.
- **The trace's reading:** M1: one wave out from 56,000 to the end, about 8 members, 26 buildings razed a
  median 927 ticks apart, 9.4 of 17.7 army units not members (only a wave start makes a member; the wave
  never ends, so BUG-0598's idle rule never fires). M2 / M3: hunting 74.8 % / 77.8 % of the winner's
  thinks; the beaten Whirlwind seat rebuilds on the cell its last Holy Camp stood on, (328, 404); the
  sweep returns there only on its next pass (gaps 19,201 / 23,340 ticks); the winner at 100 / 100 with
  half its army at home. The gate failed on g1.
- **The view after M6-V36** (docs/04 "Unit models", the M6-V36 slice): `movingParts` motion `hang` (pivot,
  axis, `swingDegrees`, `ropeLength`; a `log_ropes` node drawn with a shear) built by
  `tools/art/build_building.py --unit`; `UnitModels.Parts.HangPose` / `RopesPose` / `WithHangAtRest` (the
  wreck); `UnitViews.SwingNote` (None / GivenUp / NoShot / Fired, per slot with the unit's generation),
  `NoteSwing`, `FiredThisTick` (reads `ViewApi/ShotEnds`), `NoShotShare` (`NoShotReturnSeconds` 0.4),
  `PoseParts`; `OneShotClipTime(..., shotGone)` for the Sapper. New scenes `NoShotArmTest`, `RamLogTest`,
  `QaM6V36Test` (in the loop: **150 scenes**), `RamLogShots` (pictures), `ModelShots --bench-ram`. The
  Ram's `.glb` was re-imported (35,464 bytes, 498 triangles); the Catapult's is byte-identical.
- **The data track after D-H12:** shadow.md as after M8-6 with its checks (`Content/ShadowRosterCopy`,
  `ShadowSummonPage`, `ShadowSummonPagePinTests`, `SummonedRowReadinessTests`, `TeblorExpandTimeTests`,
  `QA/Content/D43QaTests`, `DH12QaTests`). No byte under `game/data/**`.
- **Requests:** 56: G1-G8 built; G9-G13 and G14 open. 60 and 61 (new: one saved bit, "this swing released
  a shot") with the next save-format step, with BUG-1490.
- **Producer rulings at this ACCEPT:** docs/01 2026-11-30 (a). BUG-1988 stays S3 (first in the view's next
  brief). BUG-1995 fixed by the Producer (one sentence of docs/03).
- **Not verified by the Producer (said plainly):** the Stress, Soak and Perf categories (QA's and the
  developer's runs agree; Perf's four timing rows were red under load and green alone), the whole scene
  loop (QA: 150 of 150, quiet window), the frame-time bench (QA's quiet window, ABBA), the import re-run,
  the red-before runs.
- **Scratch folders left** (the owner's housekeeping list): in this session's scratchpad `prod2217-plan`,
  `prod2217-d43`, `prod2217-accept`, `m6s17-*`, `qa2217s`, `m6v36-*`, `dh12-*`. In the data worktree:
  `sim\Rts.Sim.Tests\bin\dh12-qa\` (gitignored; QA could not delete it). In the owner's main checkout
  (never touched by the studio): the empty `game/tests/MachineWreckTest.cs` (BUG-1986), `ModelShots.cs`,
  the file named with a yellow-circle emoji.
- **Usage at the start of the session:** 30 % of the week (stop at 95 %).

## Standing rules (1-92)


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

**87 (new, 2026-11-28-1607):** a builder or QA writes files only inside its own worktree or its own scratch
folder, by absolute path, and never changes directory into the owner's main checkout (the view developer
created and deleted an empty `game\tests\RigidModelTest.cs` there through a relative path; the conductor
checked the checkout afterwards). **Rule 85 widened to the Producer's measures:** a brief that names a class
as "the measure of this task" says what that class counts, read from its code at the PLAN (M6-S16's
sitting-seat oracle counted winners at the population cap, 13 before and 13 after, and the brief gave its
row count wrong). **Rule 78's family:** a brief states a geometric or visual rule as the outcome to measure
("a cliff never tips it; no jump over N degrees in one frame"), not as a method, unless the method was
rehearsed (M6-V34's "read the centre's height beyond a bound" flipped a machine 18 degrees; the developer's
rule replaced it). **Rule 85's patch line:** each QA brief says "apply your track's developer's bug-file
patch"; a patch is made with paths relative to the repo root (`git diff` in the worktree), never against a
scratch copy.

**88 (new, 2026-11-28-2357):** a criterion stated over a fixed sweep ("every ramp, 0.25 m a step, four
facings") is paired with a seeded random-placement row of the same bound, and a bound on something eased or
blended is measured while it is on its way, not only at rest (M6-VH11: the (S) grid passed at 0.092 m while
400,000 random placements found 0.28 m, BUG-1982; the eased tilt met its frame-to-frame bound while the Ram
dipped 0.33 m during the lag, BUG-1981).
**89 (new, 2026-11-28-2357):** a rule written into docs/01 for a builder to apply names, clause by clause,
the table, seeds and difficulty each clause reads, and the PLAN checks that the rule's own fallback value
passes the rule on today's figures (D42: "the threshold table" could be read on Hard, where no value
passes, 18 included; ruled at the ACCEPT). A bar a search must meet ("ship only if ...") says which off-bar
figures are reported beside it (army worth, wins), so a plan that meets the bar by giving something else up
is seen before it ships (BUG-1967). **Dropped:** "each item its own commit" in a brief (the conductor makes
one implement commit a task); ask for "measured apart" instead (rule 70).
**90 (new, 2026-11-29-0917):** when two tracks may each add a helper type to the same test assembly in one
session (a "copy of the shipped data that carries ..." is the usual case), each brief names its helper's
type and file, and they differ. Git merges two files with one type name in two namespaces without a
conflict and the nearer namespace wins silently (BUG-1979: D43's QA file bound to the sim's
`ShadowShapedCopy`). The Producer's merged build at the ACCEPT (rule 38) is the only gate that sees it:
never skip it, and build the branches merged **as they are** before any scratch fix.
**91 (new, 2026-11-29-0917):** a severity rubric in a QA focus is written in the criteria's own terms and
names its bound: "a match that does not end by 144,000 with a seat this task holds back is S2; a match that
ends later than before is a finding to report (S3)". "No longer ends" was read as "no longer ends inside
its 72,000 row bound" and turned two measurements into S2 (BUG-1974 / 1975; ruled at the ACCEPT). A task
that makes a beaten AI seat stronger makes matches longer: say so in the brief and say which rows may move
past their bound and what happens to them.

**92 (new, 2026-11-29-2217):** when more than one track's QA edits rows of `studio/bugs/README.md` in
place (a status moved to "fixed"), a union merge keeps both the old and the new row. At the ACCEPT the
Producer merges the branches on the scratch clone, writes the de-duplicated index and `studio/qa/coverage.md`
into the sim worktree, and tells the conductor to take the sim side for those two files. And a QA focus
that names a case by name ("a tower's shot on the same tick: the attacker must be matched") says what a
failure of that case is: "found broken with a fix of a few lines = FAIL, for one fix round", so the fix
lands in the session instead of as the next brief's first item (M6-V36: BUG-1988 was exactly the named
case, filed S3 with PASS_WITH_ISSUES, so no fix round ran).


## Watch-outs (all tracks)
- **New this session (2217): no AI play, no data byte and no saved byte changed.** Every pin stands as
  after M6-SH4; the data hash is 4A5DDEA4C39B9623, the save format 11.
- **New this session: the scene loop is 150 scenes** (`NoShotArmTest`, `RamLogTest`, `QaM6V36Test` new;
  `RamLogShots` makes pictures and is not a pass / fail scene). `QaM6V36Test -- --strict` fails on row (T)
  until BUG-1988 is fixed; `QaM6V35Test -- --strict` fails only on BUG-1983's row.
- **New this session: D43 is on `main`** (through D-H12). The old branch `studio/2026-11-29-0917-data` is
  dead; do not resume it.
- **New this session: the next session is planned as the one hash move and the one format step together**
  (the Shadow roster and the save riders): saves and recordings stop loading once. One track regenerates
  the golden header; the PLAN says which.
- **Session length:** 2217 ran about five hours with no fix round and no pin move (default loops 49 to 55
  minutes beside the other tracks; the view's scene loop 46 minutes in a quiet window).
- **New this session (0917): D43 is not on `main`.** Its branch `studio/2026-11-29-0917-data` (`76cf2f00`)
  does not compile once merged with `main` (BUG-1979). The data track's next brief starts from that branch.
- **New this session: the computer player's forced reserve.** A seat that has sent a wave, has a worker and
  has no army building holds every other build. A staged AI scene with `WavesStarted` > 0 and no army
  building now plays differently; `AiPlayer.ForcedReserveOffForTests` gives the old play.
- **New this session: the scene loop is 147 scenes**; `BenchTest` and `QaV3Test` failed on time under this
  session's load on the base and the head alike. A Godot agent wrote an empty file into the owner's main
  checkout (BUG-1986): every brief repeats rule 87 with the worktree's absolute path.
- **New this session (2357): the data hash is 4A5DDEA4C39B9623.** A save or recording fixture made before
  D42 is refused (`DataMismatch`); the view's save scenes make their saves at run time, so none pins the
  old hash (checked by grep at the ACCEPT: no `3BB926FD` outside comments and dated records).
- **New this session: `UnitDef.Slot` may be 7 (summoned)** and a projectile's victim handle may carry
  generation 0 (lost to a teleport). See "Sim track" watch-outs.
- **New this session: a machine's drawn tilt is eased.** See "View track" watch-outs. The scene loop is
  **143 scenes** (`TiltEaseTest`, `QaM6VH11Test` new; the second takes about 6 minutes).
- **Session length:** 2357 ran about eight hours (the sim's QA full with a fix round and a rehearsal loop;
  default loops 31 to 42 m beside the other tracks).
- **New this session (1607): the computer player changed in three places** (see "Where things stand"): a seat
  with nowhere to deliver spends and waves; a hunting seat leaves soldiers inside its 48 m defend radius to
  the defense; a seat with no finished drop-off rejoins its drop-off site for good. A staged AI scene that
  relied on the old waiting, the old walk home or the three-join cap is re-staged, never deleted.
- **New this session: machines are tilted on slopes** (view only). A scene or picture test with a Catapult or
  a Ram on a ramp sees a tilted model child under an upright slot node. The scene loop is **141 scenes**.
- **New this session: no quiet-window bench.** The view's frame-time figures of this session were taken under
  the sim's Stress run; only the base-against-head difference means anything. The clean-up measures alone.
- **Session length:** 1607 ran about six and a half hours with a sim pin move and QA full (default loop 27
  to 32 m, Stress 1 h 44 m to 2 h 3 m, the view's scene loop 43 m, all beside the other tracks).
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
**Session 2026-11-30-0427. M6-S18: the save-file riders (one save-format step, 11 -> 12) and the sim's own tests
made ready for the Shadow roster. Feature, QA full. Bug ids 1996-2009 (then 2015-2019).**

Goal: three small things have each waited for a save-format step: a Shift-queued Gather that makes exactly one
trip (BUG-1490), which seats stood at a draw (Request 60, for BUG-1790), and how a unit's last swing ended
(Request 61, for BUG-1983). Build all three in one step, so saves stop loading once. The data track lands the
Shadow roster in this same session; a rehearsal at the PLAN showed 46 sim-owned test rows, most of which say "the
shipped data has no stealth source, limit, teleport or summoned row": make them true both before and after the
roster (rule 58), because your save work edits the same files and the data builder may not touch them.

Scope:
- **A. BUG-1490, the rule (docs/01 2026-11-15 (c) item 2; 2026-11-30 (b) (2)).** A Gather that starts from the
  order queue with at least one order behind it makes **exactly one trip** wherever the worker stands when it
  starts (walk to the node, fill up, walk back, deliver), then the queue goes on. One saved per-unit bit ("this
  gather was started from the queue"). Edges, decided: the node runs out before the load is full: deliver what
  it carries, then go on; the node is gone on arrival with nothing carried: go on at once; no finished drop-off:
  wait with the load as any worker does (M6-SH2), the queue waits with it; any order that replaces the queue
  (not Shift), a Stop, or the worker's death clears the bit; a Gather that is last in the queue loops as today;
  the M6-S11 rule for a worker already on a loop when an order is queued behind it (finish the current trip,
  then the queue) stays. **The state hash:** the bit rides in the unit's state word as the other optional bits
  do (`Simulation.StateHash`: "a unit without it hashes exactly as before"), so no pinned hash moves.
- **B. Request 60, which seats stood at the draw.** On the tick a match is drawn, record for every seat whether
  it stood (had built and was not defeated on that tick). Saved with the `DRAW` part. A public read accessor on
  `World` (name it in docs/03; for example `StoodAtDraw(int player)`; false for every seat while the match is not
  drawn, and for a seat that first builds after the draw). **Saved, not hashed** (it changes no rule; docs/01
  2026-11-30 (b) (2)). The view uses it next session: no file under `game/**` or `sim/Rts.Sim/ViewApi/**` changes.
- **C. Request 61, how a unit's last swing ended.** Per unit, one small value: none yet / **given up** (the
  windup ended before its release tick: target lost, Stop, a new order) / **released nothing** (the release tick
  came and no shot or hit left: the target inside the minimum range, past range and grace, dead on that tick) /
  **released** (a projectile left or a melee hit landed). Written by the combat code where each case already
  happens (find the three places; no new scan, nothing per tick allocates), overwritten by the next swing, reset
  when the slot is reused. Units only (a building's attack keeps none). **Saved, not hashed.** A public read
  accessor on the unit store or `World` (name it in docs/03 "For the view track (M6-S18)" with the exact tick
  each value is written on, so the view can replace its own live note next session).
- **D. The format step.** `SaveFormat.CurrentVersion` 12; a format 11 save is refused as
  `FormatVersionMismatch`; the three new fields are read defensively (a value outside the enum, a seat bit at or
  beyond the player count, a queue bit on a unit that is not on a gather loop: refused, never trusted, as the
  `AForgedSave_*` rows do for other parts). The replay format does not change.
- **E. Roster-ready (the list is `studio/qa/rehearsal-0427-shadow/README.md`, "Sim-owned rows").** Each named row
  is re-stated so it is green on today's data **and** on data that carries the Shadow roster. A row that says
  "the shipped data has none" says it of the data before the roster: one new helper,
  **`Rts.Sim.Tests.PreRosterData`** in `sim/Rts.Sim.Tests/Data/PreRosterData.cs` (rule 90: this name and file;
  the data track's new helpers start `ShadowShipped`): the shipped data cut to the factions that carry none of
  M8's hooks, which is the shipped data itself until the roster lands (`TestDataDir.CutToFirstFactions` is the
  existing tool; appended factions move no id). A differential row ("without the field the hash / the save is
  what `main` writes") compares against that helper. A row that counts "the one teleport / the one stand-still
  stealth / four factions" on a QA copy counts what its own copy adds. No row deleted, none weakened to "any".
  One row on the list is a memory bound (the 1024 map on shipped data, 78 KB over with the stealth stores):
  re-state it by what the data carries, with the measured figure and the reason; not a blanket raise.
  Also: docs/03's "Content tests" row of "Implementation (M8-6)" drops `Content/PagePinReadinessTests` (docs/01
  2026-11-29 (c) (4)).

Out of scope: any change to computer-player play (the AI never queues; **a pinned match hash or end tick that
moves is a finding: stop and report, do not re-pin**); every file under `game/data/**` (the data track edits
`game/data/common/factions.json` and adds `game/data/factions/shadow/**` this session); the golden replay file
`sim/Rts.Sim.Tests/Replays/cross_map_seed1.replay` (the data track regenerates its header this session: do not
touch it; your work must leave its `k` lines true); `sim/Rts.Sim.Tests/Content/**` and `QA/Content/**`;
`game/**` and `sim/Rts.Sim/ViewApi/**`; cure 1 and cure 2 (next sessions); BUG-1978 item 3.

Acceptance criteria:
1. BUG-1490: a worker with "Gather node B, then Move" queued makes exactly one trip to B and then moves, in each
   of the three starts the bug file names (popped while walking out empty and out of reach; popped in reach of
   B; popped empty within `EconomyConstants.Reach` of B's footprint). Each row red on the base. The developer's
   `GatherQueueTests.APoppedGather_WithOrdersBehindIt_*` and QA's
   `QA/GatherQueueQaTests.Bug1490_APoppedGatherWithOrdersBehind_RunsATripOnlyWhenItPopsInReach` are re-stated to
   the new rule (QA's file is handed to you by name for that one row).
2. The edges of A, one row each: node runs out mid-fill; node gone on arrival; no finished drop-off (the queue
   waits; it goes on the tick after the delivery once one is finished); a plain order, a Stop and a death clear
   the bit; a last-in-queue Gather still loops; two queued Gathers in a row make one trip each.
3. A save at every tick of such a trip, loaded and continued, equals the uninterrupted run (state hash at every
   later tick, and the trip count).
4. No pinned hash moves: `git diff` shows no edit to a pin literal, a `was` comment or the golden file; the
   golden replay test is green unedited; a differential row shows the hash of a world changes when the bit is
   set and is the base's when it is not.
5. Request 60: in a three-seat and a four-seat match (teams too) drawn while some seats are already out, the
   accessor names exactly the seats that stood on the draw tick; a seat that falls after the draw still reads
   "stood"; the same answer live, after loading a save taken after that fall, and at the end of playing the
   recording back. Say in docs/03 what a seat that falls on the draw tick itself reads, and pin it.
6. Request 61: the four values, each on a ranged unit, a melee unit, a Catapult (minimum range) and a Battering
   Ram, at the tick docs/03 names; the same value live, after a save taken inside the cooldown and loaded, and
   in playback; a reused slot starts at "none". An allocation row: 2,000 units fighting for 200 ticks, 0 bytes.
7. Neither B's nor C's field is in the state hash: a row sets each directly and shows the hash unchanged, and
   says so in a comment that names docs/01 2026-11-30 (b) (2).
8. The format: `CurrentVersion` is 12 for every save; a format 11 save (made by relabelling, never a stored
   digest: rule 73) is refused as `FormatVersionMismatch`; each forged value of D is refused; a save, loaded and
   saved again, is byte-identical. No test pins the shipped data hash or a save digest as a literal.
9. The rows the format step turns red are yours and are re-stated, none deleted. The PLAN's bare bump to 12
   turned these red (all in the sim's folders): `Save/SaveFormatTests.CurrentVersion_Is11_*`,
   `Save/Format11SaveBytesTests.ASaveWithNoAiSeat_*`, `Save/SaveRefusalTests.AnotherFormatVersion_*(12)`,
   `TeleportSaveBytesTests.TheSaveFormat_IsStill11`, `GatherOverlapShippedTests.TheFormatNumbers_AreUnchanged`,
   `HitBonusMatchTests` (2 rows), `ForcedReserveSeamTests.ASaveBetweenTwoThinks_*`,
   `SpentDropOffSiteTests.ASaveBetweenTwoThinks_*`, `HardKnobsMatchTests.ASaveMidWave_*`,
   `ReserveSwitchDeterminismTests.SwitchedOrder_*` (2), `OpeningReserveShareTests.AMidMatchSave_*`,
   `QA/OpeningReserveShareQaTests.SavedInTheMiddleOfAReserve_*`, `WorkerCarryTests.AMidMatchSave_*`. The four
   content classes that load a stored save (`Content/D32PreFixtureTests`, `QA/Content/D31LandingQaTests`,
   `QA/Content/D34HashMoveQaTests`, `QA/Content/D42QaTests`) stayed green in that rehearsal: if one is red on
   your branch, do not edit it; name it in the report (rule 82).
10. View scenes that read a save (rule 50): none pins the format as a literal (they read
    `SaveFormat.CurrentVersion`). After your last edit run, alone, `SaveLoadTest`, `DrawViewTest`,
    `QaM6V18Test`, `QaM6V18bTest`, `QaM6V16Test`, `QaM6V29Test`, `StartingResourcesTest`, `TeamFilesTest`
    (`powershell -File tools/qa/scene-loop.ps1 -Filter <name>`): all pass, with only the known-bug lines they
    print today.
11. Roster-ready: every row under "Sim-owned rows" in the README is green (a) on your branch as it is and (b) on
    a scratch clone of your branch with `studio/qa/rehearsal-0427-shadow/common` and `.../factions` copied over
    `game/data/` and the golden's header regenerated there (`RTS_REGEN_GOLDEN=1` on
    `ReplayGoldenTests.CrossMapSeed1_ReproducesEveryCheckpoint`, then without). On (b) the default loop is red
    only under `Content/` and `QA/Content/` (the copy carries Malazan numbers under Shadow names, so the page
    pins are red by construction: not yours, do not edit). Report the count of red rows on (b) by folder.
12. docs/03 "Implementation (M6-S18)" (the three fields, when each is written, what is saved and what is hashed,
    "For the view track (M6-S18)", "Questions for the Producer": rule 67); docs/02 "Queued orders (Shift)" says
    the new rule; `SaveError`'s summary names format 12. A bug-file patch for BUG-1490 (fixed) and a line for
    Requests 60 / 61 (paths relative to the repo root).
13. `dotnet build RtsGame.sln --no-incremental` 0 errors / 0 warnings after the last edit; the default loop,
    exactly `dotnet test sim/Rts.Sim.Tests --filter "Category!=Perf&Category!=Stress&Category!=Soak"` (never a
    bare `dotnet test sim/Rts.Sim.Tests`), 0 failed after the last edit (rule 62); `powershell -File
    tools/qa/smoke.ps1` PASS. In Release, by name: the Stress classes that queue gathers or sweep saves
    (`GatherQueue*`, `GatherOverlap*`, `M6Sh2QaStressTests`, `StarvedSaveTwoProcessQaStressTests`,
    `EndGameHardeningTests`): green, or red only as they are on the base (say which).

Design references: BUG-1490 (the ruling), BUG-1790, BUG-1983 (their notes say what the view needs); docs/02
"Queued orders (Shift)", "Game flow" 4 (the draw); docs/03 "Implementation (M6-S11)" (the gather loop and the
queue), "Implementation (M6-S13)" (the draw, the `DRAW` part), "Implementation (M6-S14)" (the last format step:
the model for D), "Implementation (M8-1)" / "(M8-2)" (the optional hash bits and save parts); docs/04 "Unit
models", the M6-V36 slice (the view's own swing note: its four values are C's); docs/01 2026-11-30 (b).

Tests required: unit rows for A (criteria 1-3), B (5), C (6), D (8); the hash rows (4, 7); the allocation row;
the roster-ready rows (11). Determinism: the save-chain rows of criterion 3 and a two-run twin of a queued-gather
match.

Constraints: no Godot type in `Rts.Sim`; no stat or timing literal in C#; nothing per tick allocates; no
wall clock; the three fields live in the struct-of-arrays store, not in a class per unit. Work only inside
`C:\Dev\rtsGameProject\.claude\worktrees\studio` and your own scratch folders, by absolute path, and never
change directory into `C:\Dev\rtsGameProject` itself (rule 87); scratch folders start `m6s18-` (rule 63) and the
clone of criterion 11 is one of them; record the PID of every `dotnet test` and Godot you start and end only
those (rules 52 / 69). You cannot write `studio/**`: bug-file updates come as a patch.

QA focus (full): (1) **The queued Gather:** the Gather at every place in a queue of 8, started at every tick of
a trip, for every faction's worker (the Teblor carry more), with `gatherOverlap` on and off, two workers on one
node, a node that another worker empties mid-trip; a save at every tick. (2) **No pin moved:** read the diff for
any edited pin; run the default loop and, in Release, the Stress category. A pinned hash or end tick that moved
is S2 = FAIL. (3) **The save:** each new field forged (every out-of-range value, one bit flipped at a time over
the new bytes); a format 11 save; a save written by `main`'s build (base) is refused, not misread; save, load,
save again is byte-identical in a fight, in a drawn match and mid-trip. (4) **The swing value** against the
view's live note: in `NoShotArmTest`'s and `QaM6V36Test`'s scenes' situations (re-made as sim rows: a tower's
shot on the same tick, a target that dies on the release tick, a Stop on the release tick) the sim's value is
what docs/04's M6-V36 slice says the view notes. A case named here found broken with a fix of a few lines =
FAIL, for one fix round (rule 92). (5) **The draw seats:** a seat that falls on the draw tick, a seat that never
built, teams, four seats. (6) **The roster tree:** on a scratch clone of the sim branch, lay the data branch's
roster if the data developer has reported (`studio/2026-11-30-0427-data`: its `game/data/**` and its golden
file), else the rehearsal copy as in criterion 11; run the default loop, then the Stress category in Release,
once, on that tree. A row in the sim's folders red there and green on the sim branch alone: if it is on the
README's list, FAIL for one fix round; if it is not (a Stress class that seats every faction, a sweep with a
bound), file it with the tree it was found on (S3 unless it is a crash, a hang or a determinism break: S2) and
say whether the rehearsal copy or the real roster made it. Rows under `Content/` red on the rehearsal copy are
not findings. (7) Perf alone last (rule 42). Apply the sim developer's bug-file patch. After a tests-only fix
round, rule 72.

### Where we are
M6-S17 accepted (0 fix rounds): the trace of "a winner finishes a beaten side", stage 1 only; BUG-1976
fixed; BUG-1978 items 4 and 5 done. No rule changed. Counter **1 / 4**. Open sim debt that changes AI play
or match ends: BUG-1974, BUG-1975 (S3, the measure of the two cures), BUG-1978 item 3 (S4, one line),
BUG-1930 (S3, needs a design), BUG-1931 (S4), BUG-1894 (S4); that does not: BUG-1490, Requests 60 and 61,
BUG-1149's strict row.

### Next task candidates
1. **The save-file riders (feature; one format step, 11 -> 12; in the Shadow roster's session).**
   BUG-1490; Request 60 (which seats stood at the draw, saved with the `DRAW` part, a public read
   accessor); Request 61 (per unit, whether its last swing was given up, released nothing or released a
   shot; a read accessor under `ViewApi/` is the view's to add once the field exists, or the sim adds the
   store field and the view the accessor: say which in the brief). Rules 50 / 82: name the view scenes
   and the content rows that pin saved bytes; rule 73: no hash or save-digest literal. Changes no AI
   play, so no pin move; QA full (save / replay).
2. **Cure 1, "an attack in progress takes in the soldiers waiting at home" (feature, QA full, a pin move;
   about 50-80 lines in `MilitaryManager.Wave`).** Condition, in the seat's own view: a wave is out, no
   enemy army unit seen for `ai.huntMemory` (`Board.EnemyArmyTick`, saved), free army units that are not
   members exist. They become members owed an `AttackMove`, as at a wave start, and the start's half-pop
   rises by theirs so the retreat rule keeps its meaning. Behind `AiPlayer.<Name>OffForTests`. The bar
   (docs/01 2026-11-29 (d) (1), read for this cure): M1 ends earlier than 82,398 and inside 72,000 if it
   can; M2 / M3 measured and reported (expected: little); no match of docs/03 "Implementation (M6-SH4)"'s
   per-item table that ended stops ending by 144,000; the tally at least 31 Hard wins and at most 7
   "none"; the sitting-seat count 0. Read the trace's counter first (rule 85): "army units not members
   while a wave is out", 9.4 of 17.7 in M1. Criteria 6-12 of M6-S17's brief are the model (unit rows red
   with the switch off, the lockstep twin until the first think on the new path, rules 43 / 45 / 71 / 74
   / 83, the content classes handed over by name). With BUG-1978 item 3, measured apart (rule 70).
3. **Cure 2, "a hunt looks again where it last found buildings" (the session after cure 1; about 60
   lines in `MilitaryManager.Hunt`).** While hunting with no fresh sighting, once `ai.huntMemory` has
   passed since `HuntFindTick`, the next target is `HuntFindPoint` and the stamp moves to now. **Verify
   first** that the find point in M2 / M3 is within sight of (328, 404) (the trace says "likely, not
   verified") and what `BeginHunt`'s resume reads from `HuntFindTick`; if the two meanings cannot share
   the field, it is a new saved field and waits for a format step. Measure: M2 (105,094), M3 (90,357).
4. Request 56 G9-G13 (the Shadow computer player) once the roster is on `main`. BUG-1930 / 1931 (a short
   design first). BUG-1894 with the "can produce" question (rule 84).

### Watch-outs
- **A cure that makes a winner finish sooner shortens matches wherever a side's army is spent before the
  end**: every pin of such a match moves. The brief says which rows may move and that a moved cell in an
  opening table (to 15:00) is a finding to explain (M6-S17's criterion 9).
- A Hard seat thinks every 10 ticks, a Normal seat every 20 (BUG-1995): a trace's "think tick" is per seat.
- The trace and probe classes are `Soak`: by name only, Release; each match in its own process takes 1 to
  2 minutes. `CriterionMatch` allows `<kind>:PlayerDefeated` only on the seat's own defeat tick.
- **The forced reserve stays named while its step waits out a failed site search** (`StepNoSiteUntil`;
  BUG-1978 item 3): the other builds wait with it.
- `Data/ShadowShapedCopy` (namespace `Rts.Sim.Tests`) is the sim's copy with a teleport and a stand-still
  stealth; the data track's is `Content/ShadowRosterCopy` (rule 90).
- `UnitDef.Slot` can be 7 (`UnitDef.SummonedSlot`); a shot's victim handle with generation 0 is "lost to a
  teleport" (M8-6). A summoned-slot unit is worth 0 to the AI and is not in `AiPlayer.TrainsArmy`.
- A Debug run of default + Stress together does not finish: Stress in Release on a clone.

## View track

### Current session plan
**Session 2026-11-30-0427. M8-V1: what the screen needs the day the Shadow lands: hidden units look hidden, a
limited unit shows its count, a locked spell is greyed; BUG-1988 and BUG-1971 first. Feature, QA standard. Bug
ids 1989, 2010-2014.**

Goal: the data track lands the Shadow roster this session. Its units hide (beside trees, or by standing still),
its Hounds have a limit of 7, one of its spells is locked until a research, and its other spell teleports. The
rules are built; the screen shows none of it yet: an own hidden unit looks like any other, the Hound's button
shows no count, the locked spell's button looks ready. Build those on test data (the schema is on `main`), so
they work the moment the roster merges. First two small bugs: BUG-1988 (a tower's shot taken for the
Catapult's) and BUG-1971 (a shot that loses a teleported unit jumps in height; live once Shadow-step ships).
This is the view half of M8's first criterion ("stealth visuals for owner and enemies").

Scope:
- **A. BUG-1988, first.** `UnitViews.FiredThisTick` does not take a building's shot for a unit's (unit and
  building handles are separate stores that both start at generation 1: `ShotEnds.AttackerIsBuilding`); the
  same blind spot in `NoShotArmTest`'s helpers `NewShots` / `ShotsInAir`.
- **B. BUG-1971.** A shot whose victim was carried off by a teleport keeps its drawn end height and its landing
  flash's height (as a shot whose target died in flight does). The bug file names the lines.
- **C. Hidden units look hidden (docs/03 "For the view (M4-V8)"; docs/02 "Stealth and detection"; shadow.md
  "Art notes").** What the player sees: a unit of the local player or an ally that is Stealthed
  (`World.IsStealthed(slot)`) is drawn as a dark, see-through figure, plainly different from a normal one at
  the default zoom and in every team colour; the change eases in and out over about a quarter second of game
  time (no pop); its health bar, selection ring, order lines and status marks are drawn as before. An enemy's
  Stealthed unit the local player does not detect is not drawn at all (already so, through the fog rule: keep
  it and pin it). An enemy's Stealthed unit the local player detects (`World.IsDetectedBy`) is drawn with the
  same see-through look, so "this one is hiding and you have found it" reads at a glance; a Revealed unit
  (struck, so no longer hidden) is drawn as normal. Both capsules and models (figures, rigid machines); after a
  load and in playback the same as live (read from the sim's state every sync, no view-side memory). How see-
  through and how dark are view constants beside the other look constants (not gameplay numbers); name them in
  docs/04 so the owner can ask for another value.
- **D. The count beside a limited unit's button.** A train button whose unit type has a limit
  (`World.UnitLimit(player, type, out count, out limit)` is true) shows "count / limit" (digits and a slash: no
  word, so no new text), counted as the rule counts (alive plus queued), updated the tick it changes, also
  while the button is greyed with "Limit reached". A type without a limit shows nothing new.
- **E. A locked spell is greyed.** An ability whose `requires` is not met for the local player
  (`World.IsAbilityUnlocked(player, abilityId)` false) shows its button greyed, not hidden; a click or its
  hotkey starts no targeting and sends no command; it is lit on the first frame after the tick the requirement
  is met. No new text: if you find a text is needed (a tooltip reason), write it as a Request for the sim track
  (`ui.json` is the sim's file) and ship without it.
- **F. The rehearsal (the roster lands beside you).** The PLAN laid a Shadow-shaped fourth faction on a scratch
  clone of `main` and ran the whole scene loop: the result is in `studio/qa/rehearsal-0427-shadow/README.md`.
  After your last edit do the same on a scratch clone of your branch (copy that folder's `common` and
  `factions` over `game/data/`, build, import, `tools/qa/scene-loop.ps1`) and report the rows; take four
  pictures there for the owner: the skirmish setup with four factions in the list, a Shadow base (boxes and
  capsules, which is right until the models), a group of hidden own Archers at a forest edge beside a visible
  unit, the Hound's button with its count and the Sorcerer's two spell buttons before Wraith-binding.

Out of scope: Shadow models (units and buildings: next session, after the roster is on `main`; the building
scenes ask that every manifest model has a data row); `game/data/**`; `sim/**` except new read-only accessors
under `sim/Rts.Sim/ViewApi/`; BUG-1983 and BUG-1790's three-sided half (the sim builds their saved fields this
session; the view reads them next session); detector rings; an arrival effect for Shadow-step; the ramp and kit
debts (BUG-1982, BUG-1980); sounds. `tools/asset-manifest.json`, `tools/import-assets.ps1` and `tools/art/**`
are the view's but nothing in this task needs them.

Acceptance criteria:
1. BUG-1988: `QaM6V36Test -- --strict` passes row (T) (its known-bug rows for BUG-1983, if any, are the only
   ones left); `NoShotArmTest` gains a row with a tower and a Catapult whose handles alias, red on the base.
2. BUG-1971: a new row (in `ProjectileViewTest` or a scene of its own) with a victim of data `scale` 1.5 carried
   off by a forged teleport: the drawn end height of the shot in flight and its flash's height do not change in
   the frame of the carry (red on the base: 0.6 m); a shot whose victim dies in flight is unchanged.
3. Hidden own units: a new scene `game/tests/StealthViewTest` on forged data (a faction with `forestStealth`, a
   unit type with `stillStealth`; the sim's test helpers `Vision/StillScenes` and the forest ones show the
   fields, and the rehearsal folder has a whole faction): an own unit that becomes Stealthed is drawn with the
   hidden look within 0.3 s of game time and without it within 0.3 s of losing it; an ally's the same; a
   capsule type, a figure type and a rigid machine each; every one of the eight player colours still tells own
   from enemy (the developer looks at the picture).
4. Enemy units: a Stealthed enemy the local player does not detect is not drawn, has no bar, ring or mark and
   cannot be click-picked or box-selected; detected (a detector unit in reach, a detector tower, within the
   proximity distance), it is drawn with the hidden look and can be clicked; Revealed, it is drawn as normal.
   The same three in a team match from an ally's detector (shared vision).
5. The look is a function of the sim's state alone: the same at the same tick live, after a save and load, and
   in playback; paused, it does not animate; at game speeds 1 / 2 / 4 the ease takes the same game time.
6. Measured on its way (rule 88): between two frames at 60 frames a second and game speed 1 the drawn
   see-through value changes by no more than a quarter of its full range; a seeded random row (units hiding
   and being struck at random ticks, 2,000 frames, frame times 4 to 40 ms) where no unit is ever drawn fully
   normal while Stealthed for longer than the ease, or hidden-looking while not.
7. The bench (rule 77), base against head in the same window, say what else ran: 400 figures none hidden (the
   head no slower than the base by more than 0.3 ms), 400 figures with 200 hidden, 1,000 figures with 500
   hidden (measure and report; say what the hidden look costs a figure). Nothing per frame allocates (a row).
8. The count: on forged data with a limit of 7 (`Economy/UnitLimitTests`' data is the model) the button reads
   "0 / 7", "5 / 7" with 3 alive and 2 queued, "7 / 7" greyed with the existing "Limit reached" text, and falls
   the tick a unit dies or a queued item is cancelled; a type without a limit shows no count; at 1152 x 648 the
   count does not overlap the cost, the hotkey or the queue number (a picture).
9. The locked spell: on forged data (an ability with `requires` a tech) the button is greyed before the
   research, a click and the hotkey send no command and start no targeting (count the commands), a Shift-click
   queues nothing; lit on the first frame after the research completes; with several casters selected of which
   some belong to another player's faction, nothing breaks. An ability without `requires` is as today.
10. The rehearsal of F: the scene loop on the rehearsal tree passes every scene that passes on your branch
    alone (name any that differ and why); the four pictures are named in the report and under docs/04.
11. docs/04 gains the M8-V1 slice (the hidden look and its constants, the count, the greyed spell, with
    "Questions for the Producer": rule 67); docs/03 "For the view (M4-V8)" gets one line saying it is built.
    A bug-file patch for BUG-1988 and BUG-1971 (paths relative to the repo root).
12. `dotnet build RtsGame.sln --no-incremental` 0 / 0 after the last edit; `powershell -File tools/qa/smoke.ps1`
    PASS; `tools/qa/scene-loop.ps1` green (150 scenes plus the new ones; `BenchTest`, `QaV3Test`,
    `QaM6V28Test`, `QaM6VH9FixTest`, `QaH1Test` may fail on time under load and pass alone); the default loop,
    exactly `dotnet test sim/Rts.Sim.Tests --filter "Category!=Perf&Category!=Stress&Category!=Soak"` (never a
    bare `dotnet test sim/Rts.Sim.Tests`), 0 failed, only if a file under `sim/` changed.
13. `git diff --stat origin/main -- sim game/data` shows nothing but files under `sim/Rts.Sim/ViewApi/` (if
    any).

Design references: docs/02 "Stealth and detection"; docs/03 "For the view (M4-V8)" (the three reads),
"Implementation (M8-1)", "(M8-2)" (the two stealth sources), "(M8-4)" (`World.UnitLimit`, "Limit reached"),
"(M8-6)" (`World.IsAbilityUnlocked`; "For the view track (M8-6)"; Known limits (4) for BUG-1971);
`docs/factions/shadow.md` "Art notes" ("a dark, semi-transparent shimmer for their owner") and "Abilities";
docs/04 "Unit models" (the one-surface atlas material every model shares: a per-unit look must not break the
shared material or the crowd's draw cost); BUG-1988, BUG-1971.

Tests required: `StealthViewTest` (new, in the scene loop); the BUG-1988 and BUG-1971 rows; rows for the count
and the locked spell (in a scene of their own or in the command-card scenes).

Constraints: views hold no gameplay state (the ease's current value per slot is the limit, and it must follow
from the sim's state after a load); no gameplay number in C#; no player-facing text in C#; nothing per frame
allocates. Work only inside `C:\Dev\rtsGameProject\.claude\worktrees\studio-view` and your own scratch folders,
by absolute path, and never change directory into `C:\Dev\rtsGameProject` itself (rule 87; BUG-1986); scratch
folders start `m8v1-` (rule 63) and the clone of F is one of them; record the PID of every Godot and `dotnet
test` you start and end only those (rules 52 / 69). Bug-file updates come as a patch.

QA focus (standard): (1) **The hidden look where it matters:** 60 own Archers hiding and being struck in
waves; a hidden unit selected, in a control group, under a health bar, carrying a status mark; a hidden unit
that dies (its corpse and death marker); a hidden machine; a unit hidden in the frame it is reused from the
pool by another type; zoomed fully out; `--placeholder-art`; every team colour on dark and light ground. An
own hidden unit that cannot be told from a normal one at the default zoom in the developer's own picture =
FAIL, for one fix round (rule 92). (2) **Enemy units:** nothing of an undetected hidden enemy leaks (bar,
ring, mark, minimap dot, order line, hover, click, box-select, attack-move target cursor, a death marker when
it dies unseen); detection gained and lost every few ticks does not flicker longer than the ease. A leak found
with a fix of a few lines = FAIL, for one fix round. (3) **Load and playback:** save with half a group hidden,
load, compare frame one. (4) **The count and the locked spell:** two producers of the limited type selected at
once; the count while the population cap also blocks; a limit reached through a summon (the count may pass
the limit: what is shown); the spell researched while its button is hovered; the hotkey held down. (5) BUG-1988
with the handles aliasing at slots other than 1; BUG-1971 with the victim carried back by a second teleport.
(6) Run the bench after the other tracks' suites have ended if you can (rule 77). Run the rehearsal of F
yourself on the data branch's roster if the data developer has reported (its `game/data/**`), else on the
rehearsal folder. Apply the view developer's bug-file patch.

### Where we are
M6-V36 accepted (0 fix rounds): the Ram's log (`hang`), BUG-1984 and the Sapper's twin cured, BUG-1985
fixed. Counter **2 / 4**. 17 of 21 unit types are models; both machines move. **150 scenes** in the loop.
Open: **BUG-1988 (S3, first next)**, BUG-1987 (S4, the owner's to ask), BUG-1983 (S4, waits for Request
61's bit), BUG-1982, BUG-1980, BUG-1971, BUG-1986.

### Next task candidates
1. **BUG-1988 first (a few lines):** `UnitViews.FiredThisTick` skips a shot whose attacker is a building
   (`ShotEnds.AttackerIsBuilding`); `NoShotArmTest`'s helpers `NewShots` / `ShotsInAir` get the same
   check; `QaM6V36Test -- --strict` passes row (T) (only its known-bug rows for BUG-1983, if any, stay).
2. **Shadow building models ahead of the roster (feature, QA standard),** the kit builder as for the
   Teblor (M6-V30) and the Whirlwind (M6-V31): the building list and looks from `docs/factions/shadow.md`.
   Only if the PLAN's scratch check shows the building scenes and the manifest checks tolerate a model
   whose id has no data row yet; if they do not, plan it for the session after the roster lands and take
   item 3 instead.
3. Small looks while waiting: BUG-1982 and BUG-1980 (the ramp's foot; the clean-up's at 4 / 4, may come
   early), BUG-1971 (latent). Owner-asked only: BUG-1987 ("ram: reach the wall": a longer swing, or the
   Ram drawn nearer by its drawn reach), "ram: bigger swing" (`swingDegrees` in the manifest, room to
   about 60), "wrecks: ...", BUG-1951, BUG-1910, "corral: add a hide tent".
4. With the roster on `main`: the limit count on a button, the greyed ability button, Shadow unit models.
   After the save-format step: BUG-1983 through Request 61's accessor, BUG-1790's three-sided half.
   Mounted units and the War-dog once the owner's packs are on disk.

### Watch-outs
- **A moving part's pose is a function of `WindupTicks` / `CooldownTicks` alone**, plus one view-side note
  per slot (`SwingNote`, kept with the unit's generation; lost with the view, which is BUG-1983). The note
  is taken on `SimRunner.Ticked` and at each sync: **a test that ticks the sim itself calls
  `UnitViews.NoteGivenUpSwings` after every tick**, and a command enqueued from a `Ticked` hook applies on
  the tick after next.
- **Unit and building handles are separate stores that both start at generation 1**: `(i, g)` of one
  equals `(i, g)` of the other. Any view code that matches an attacker or a victim by handle checks which
  store it is (`ShotEnds.AttackerIsBuilding`; BUG-1988).
- The log follows the counters: a Ram ordered away just after a hit swings its log back as it drives
  (by ruling). A Stop that applies on the release tick is noted NoShot (eased), not GivenUp (snapped).
- A model entry may carry a swing and a hang (one share drives both); two of one kind are refused.
- A wreck is a pooled instance (64 per machine type), not a unit view; the Ram's carries its log at rest.
- `import-assets.ps1 -NoGodot` rewrites the `.import` stubs (restore them); a Godot `--import` can hang
  under load.
- `BenchTest`, `QaV3Test`, `QaM6V28Test`, `QaM6VH9FixTest` fail on wall clock or the 600 s timeout under
  load and pass alone. The loop took 46 minutes in a quiet window.
- **A builder writes only inside its own worktree, by absolute path (rule 87).**

## Data track

### Current session plan
**Session 2026-11-30-0427. D44: the Shadow roster as game data (a fourth faction; the session's one data-hash
move), with BUG-1990 first. Feature, QA standard. Bug ids 1969, 1991-1994, then 2020-2029.**

Goal: `docs/factions/shadow.md` has been pin-ready since D-R38 and every rule it needs is built (Request 56
G1-G8). Write the faction into `game/data/` exactly as the page gives it, so the Shadow can be picked in a
skirmish by the player and by the computer player, and prove each of its mechanics on the shipped files. This
is M8's first two criteria on the data side. First, two stale cells on the Teblor page (BUG-1990).

Scope:
- **A. BUG-1990, first.** teblor.md's Easy table, steps 19 and 21: "Normal's 10:30" and "Normal's 9:30"; un-skip
  `QA/Content/DH12QaTests.TheEasyTablesQuoteOfNormalsTime_IsTheShippedNormalTime` (QA's file is handed to you
  for that one attribute).
- **B. The files** (new): `game/data/factions/shadow/faction.json`, `units.json`, `buildings.json`,
  `techs.json`, `abilities.json`, `ai.json`; and **one line** of `game/data/common/factions.json` (`"shadow"`
  appended to `order`; the sim's file, handed to you by name for that line, as for the Teblor: no other track
  touches it this session). Every number, id, name and description is shadow.md's: "Faction bonus" (the
  `forestStealth` block as written), "Units" and "Unit notes" (the seven template units; the Archer's
  `stillStealth` `{ "status": "stealthed", "delay": 3 }` and `attack.fromStealthBonus` 0.5; the Hound's
  `passives` `nearbyOwn` row and `maxAlive` 7 and `requires` `["age_ii"]`; the Ram's `attack.targets`
  `buildings`; the Sorcerer's splash 1.5 and `detector` 10), "Summoned unit" (the Wraith's row as written, with
  `tags` `["infantry"]`, `model` `shadow/shadow_wraith`, `windup` 0.3, `radius` 0.4: docs/01 2026-11-29 (c)
  (4)), "Abilities" (both, as the two bullets give them), "Buildings", "Techs" (Wraith-binding with an empty
  `effects` list), "AI build order (Normal)" with "Opening 1" (one opening, `standard`, its 24 steps, the two
  compositions, the wave at 18 army pop and 1,516 gold + wood, the retreat) and "Difficulty" (the three rows),
  "Owner review (D-R38, proposed)" (every `displayName` and `description`, to the letter). What the page leaves
  to you, decide and list in the owner's table: each unit's `model` (`shadow/<id>`: no file exists yet, so it
  is drawn as a capsule; right for now), `radius`, `windup`, `tags`, the Archer's and the Spire's projectile
  (one of the ids in `common/projectiles.json`: you may not add one), `bonusVs` as "Unit notes" gives it, and
  the faction's `palette` (three colours from "Art notes": ash grey, slate, dusk violet, dark teal). Where the
  schema refuses something the page asks for, stop that item, keep the page's wish on the page and write it as a
  Request for the sim track (rule: you change no C# outside your two test folders).
- **C. The checks learn the two things D43 found** (docs/01 2026-11-29 (c) (4); shadow.md "Questions for the
  Producer (D43)" 1 and 2): `Content/TechContentTests` B and C read "<unit> gains <ability>" for every ability
  whose `requires` names the tech (the unit being the one whose `abilities` carries it), both ways;
  `AbilityContentTests.DescriptionProblems` reads a `spawn` effect's `lifetime` as a duration and its `count` as
  a plain number. Each with rows of its own (a wrong unit, a wrong ability, a grant with no sentence, a wrong
  count, a wrong lifetime).
- **D. The page and its pins follow the files.** `ContentFactions.PagesAhead` no longer lists `shadow`; the
  Shadow's pins read the shipped files as the other factions' do; `Content/ShadowRosterCopy`,
  `ShadowSummonPage`, `ShadowSummonPagePinTests`, `ShadowStepPagePinTests`, `SummonedRowReadinessTests` and
  `D43QaTests` / `DH12QaTests` tolerate the shipped data already carrying the faction (rule 58) or are
  re-stated on the shipped files; no row is deleted without its twin. shadow.md's "written ahead of the roster",
  "will hold", "when the roster lands", "no shipped unit carries it" sentences are brought to "shipped (D44)";
  "Schema gaps" keeps G9-G14 as open. A new helper type, if you need one, starts **`ShadowShipped`** (rule 90:
  the sim track's new helper this session is `Rts.Sim.Tests.PreRosterData`).
- **E. Each mechanic proven on the shipped files** (a new class, `Content/ShadowShippedPlayTests`, default
  loop): a Thrall, a Warrior and a Stalker at a forest edge are Stealthed after 3 s without attacking or losing
  hit points, the Ram never, a Wraith never; a Thrall stays hidden while it chops; an Archer in the open is
  Stealthed after standing still 3 s and loses it by moving; its first shot from hiding does 1.5 times its
  normal damage and its second does not; a Hound with 0 / 1 / 3 / 5 other Hounds within 8 m hits for x1.0 / 1.1
  / 1.3 / 1.3; the eighth Hound (alive plus queued) is refused with `LimitReached` and nothing paid; Shadow-step
  moves the Sorcerer and own units within 4 m to a point 12 m away with their formation and leaves a Ram
  behind; Summon Wraiths is refused before Wraith-binding with nothing spent and, after it, makes 3 Wraiths that
  cost nothing, take no population, cannot be trained and are gone after 20 s; a Wraith summoned after the two
  Armor upgrades has armor 2; the Spire detects a hidden unit at 16 m. Numbers read from the loaded data and the
  page, never typed twice.
- **F. The first measurement of the computer player** (measure and report; no bar except criterion 9). Shadow
  `standard` against each other faction's `standard` and against itself, on Vathar Crossing, Pale Hills and
  Raraku, seeds 1 and 2, on Normal to 15:00; one Easy and one Hard match per opponent faction (rule 75). Per
  match: Age II time, the first wave's time and size, units alive by type at 10:00 and 15:00 (Hounds never over
  7), Wraith-binding's time, Summon Wraiths casts, and whether gold or wood ran short. Three of the Normal
  matches played to their end or to 72,000 ticks: who wins and when. The table goes on shadow.md ("AI build
  order", a dated "First measurement (D44)" block) and the "Not measured" sentences there are replaced by what
  was measured. **The opening's description** ("... a wave at 18 army pop, then Age II brings K'risnan Sorcerers
  and Hounds") is re-read against the table: if a promise does not hold on Normal, change the words to what is
  true (and its Owner review row), keep the plan as the page gives it, and file the gap for the balance pass.
- **G. The golden replay's header** (`sim/Rts.Sim.Tests/Replays/cross_map_seed1.replay`; the sim's file, handed
  to you by name; the sim track does not touch it this session): regenerate with `RTS_REGEN_GOLDEN=1` on
  `ReplayGoldenTests.CrossMapSeed1_ReproducesEveryCheckpoint`, then run without. Its diff is the `data-hash`
  line and the `checksum` line only; every `k` line is unchanged (the golden plays no Shadow unit). Put the
  reason where `GatherWedgeQaTests`' comment keeps them.
- **H. The owner's review table** (rule 80: on the page, where QA can read it): shadow.md "Owner review" becomes
  "Owner review (D44, shipped)": every unit, building, tech and ability with its shipped numbers, each name and
  description quoted, and one line each for what you decided under B.

Out of scope: every C# file outside `sim/Rts.Sim.Tests/Content/` and `sim/Rts.Sim.Tests/QA/Content/`; every
other file under `game/data/common/**` (no new projectile, status, tech, rule or `ui.json` text); the other
three factions' files (no number of theirs changes); a per-difficulty Shadow plan, the raid, the ambush posts
and the Shadow-step cast (G9-G13, after this); a Shadow-only counter list (G14); a balance pass (M8's third
criterion: this task ships the page's numbers as they are and reports); models and anything under `game/`
outside `game/data/`; BUG-1977 (after the sim's cures).

Acceptance criteria:
1. BUG-1990: the two cells; the QA row un-skipped and green.
2. The data loads (`DataValidationTests` green) and every file equals the page: the unit, building, tech,
   ability and AI page pins that run for the other three factions run for the Shadow on the shipped files and
   are green (`UnitContentTests`, `BuildingContentTests`, `TechContentTests`, `AbilityContentTests`,
   `AiContentTests` and their QA twins); `PagePinReadinessTests` green; every `displayName` and `description`
   equals its Owner review cell to the letter.
3. C's two readings, each with its rows; the Techs table's Effects cell and Summon Wraiths' description pass
   unchanged.
4. D: no Shadow pin still reads a forged copy where the shipped file now holds the row, or the report says
   which do and why; a grep for "when the roster lands" / "written ahead" on shadow.md finds only dated history.
5. E: `Content/ShadowShippedPlayTests`, every row green, and for each mechanic one mutant on a copy of the data
   that turns its row red (the delay 4, the bonus 0.4, the limit 6, `exceptSlots` empty, the `requires`
   removed, the spawn's count 2).
6. Determinism on the shipped faction (default loop): a Shadow computer player against a Malazan one on Vathar
   Crossing seed 1, run twice to 12,000 ticks: the same state hash every 1,000 ticks; a save at 6,000 loaded
   and continued equals the uninterrupted run. No hash or save digest written as a literal (rule 73).
7. F's table on the page, with the three finished matches; Hounds never over 7 in any sample.
8. The opening's description says only what F shows on Normal.
9. In every match of F: no exception, no invariant failure, and the match is still running or properly ended
   at its last tick (a Shadow seat that stops issuing commands with gold and workers in hand for more than
   3,000 ticks is a finding to file, S3; it does not fail the task).
10. G: the golden's diff is the two lines; `ReplayGoldenTests` green; the old and the new data hash are in the
    report and on the page's D44 block ("older saves and recordings stop loading").
11. **The default loop on your branch** (exactly `dotnet test sim/Rts.Sim.Tests --filter
    "Category!=Perf&Category!=Stress&Category!=Soak"`, never a bare `dotnet test sim/Rts.Sim.Tests`): 0 failed
    under `Content/` and `QA/Content/`. Outside those folders it is **red only in sim-owned rows that say "the
    shipped data has no stealth source, limit, teleport or summoned row"**: the PLAN's rehearsal lists them in
    `studio/qa/rehearsal-0427-shadow/README.md` ("Sim-owned rows"); the sim track re-states them in this same
    session (M6-S18 item E) and you do not edit them (rule 68). Your report lists every red row outside your
    folders, one a line, marked "on the README's list" or "**not on the list**" (the second kind is a finding
    for the Producer: say what it asserts). The four golden-header rows follow your regenerated header.
12. Pins that cannot move (rule 76), said in the report: no pinned computer-player match seats the Shadow, so
    no AI pin class is re-measured; the PLAN's rehearsal found every default-loop pin class green with a
    Shadow-shaped faction in the data. In Release, by name, run the Stress and Soak classes under `Content/`
    and `QA/Content/` that read every shipped faction (grep for them; list each with "run: green / red" or
    "cannot move: seats no Shadow").
13. H: the review table on the page.
14. `dotnet build RtsGame.sln --no-incremental` 0 errors / 0 warnings after the last edit;
    `powershell -File tools/qa/smoke.ps1` PASS (the game boots with four factions).
15. `git diff --stat origin/main` shows only: `game/data/factions/shadow/**`, `game/data/common/factions.json`
    (one line), the golden file (two lines), `docs/factions/shadow.md`, `docs/factions/teblor.md`, files under
    your two test folders, and (small, append-only) `docs/02-game-design.md` if a sentence there says how many
    factions can be played.

Design references: `docs/factions/shadow.md`, whole page (the numbers must match it cell for cell);
`docs/02-game-design.md` "Faction template", "Template baseline stats", "Buildings", "Forge upgrades", "Stealth
and detection", "AI opponent"; docs/03 "For the data track (M8-1)", "(M8-2)", "(M8-3)", "(M8-4)", "(M8-5)",
"(M8-6)" (each field's exact shape) and "For the data track (M5-1)" / "Implementation (M5-8a)" / "(M7-9)" (the
`ai.json` shape); docs/01 2026-11-29 (c) (4) and 2026-11-30 (b); `docs/factions/teblor.md` (BUG-1990's two
cells). The Teblor landing (D28 / D28-L, `Content/TeblorLandingPinTests`) is the model for a new faction's pins.

Tests required: `Content/ShadowShippedPlayTests` (E, with mutants); the determinism rows of criterion 6; C's
rows; the page pins on the shipped files.

Constraints: player-facing text only in data; no stat in C#; ids `snake_case`; seconds in data. Work only
inside `C:\Dev\rtsGameProject\.claude\worktrees\studio-data` and your own scratch folders, by absolute path,
and never change directory into `C:\Dev\rtsGameProject` itself (rule 87); scratch folders start `d44-` (rule
63); record the PID of every `dotnet test` and Godot you start and end only those (rules 52 / 69). A loop that
runs past an hour: check what it is running (rule 86). Bug-file updates come as a patch with paths relative to
the repo root. If the page and a loader disagree, the loader wins for this task and the page gets a dated note
and a question (rule 67).

QA focus (standard): (1) **The files against the page, by your own reading**, not only through the pins: take
ten cells at random from each table and compare by hand; then change 30 numbers one at a time on a copy of the
files and check each is named by a pin. (2) **Each mechanic at its edges on the shipped data:** a unit one cell
from a tree and two cells from it; the delay at 59 and 60 ticks; an Archer that turns without moving; a first
shot at a building; a Hound exactly 8 m away; the eighth Hound from two Kennels on the same tick; Shadow-step
onto a cliff, onto water's edge, with a Wraith and a Thrall in the group; Summon Wraiths queued with Shift
before the research; a Wraith at second 20; the computer player's cast on Easy. A mechanic that does not do
what the page says with the fix a number or a field in the Shadow's files = FAIL, for one fix round (rule 92);
one that needs a rule change is a Request, filed S3. (3) **The computer player:** re-run three of F's matches
and compare the table; play Shadow against each faction on Hard once to the end or 72,000 (rule 75) and look
for a seat that sits still; a Shadow seat on a map with no forest (Raraku). (4) **The words:** every
description under 144 characters, names only Shadow things, no number the data contradicts; the opening's
description against F. (5) **The merge:** read the developer's list of red rows outside its folders against the
README's list; anything not on the list is reported up front in your first lines. (6) Tier standard: the task's
classes, the default loop (the exact command), the content Stress classes of criterion 12 by name in Release;
not the whole Stress category (the sim's QA runs it on the roster tree). Apply the data developer's bug-file
patch.

### Where we are
D-H12 accepted (the clean-up; 0 fix rounds): D43's work is on `main` with `Content/ShadowRosterCopy`;
BUG-1979, BUG-1968, BUG-1966, BUG-1965 fixed. Counter **0 / 4**. Open: **BUG-1990 (S3, words, first
next)**, BUG-1977 (S3, a skipped report row and three cells; after the sim's cures), BUG-1967 (S3, no
cure planned), BUG-1856 (S4, kept).

### Next task candidates
1. **The Shadow roster as game data** (`game/data/factions/shadow/**`; a hash move; rules 54 / 55: the
   PLAN rehearses a copy with every hook and sorts the red list). With D43's answers: the tech and
   description checks read a `requires` grant and a spawn's count and lifetime (questions 1, 2); the
   Wraith ships `tags` `["infantry"]`, `model` `shadow/shadow_wraith`, `windup` 0.3, `radius` 0.4
   (question 3); it takes the Armor upgrades (question 4). A simple `ai.json` (G9-G13 later). The owner's
   review table: every unit, building, tech and ability with its numbers and each new name and
   description quoted. Rule 51: the brief lists the sim pin classes and says who regenerates the golden
   header (one track only, the same session as the sim's format step). **BUG-1990 first:** teblor.md's
   Easy table, steps 19 and 21 ("Normal's 10:30", "Normal's 9:30"), and un-skip
   `QA/Content/DH12QaTests.TheEasyTablesQuoteOfNormalsTime_IsTheShippedNormalTime`.
2. BUG-1977 after the sim's second cure (rule 41): un-skip
   `Content/D42CadreRushRuleReportTests.ThresholdAndPairingTables_NormalAndHard_Report`, re-print the
   Hard cells of malazan.md as they then read, check the rule still picks 16. By name, Release (rule 53).
3. If the roster's rehearsal is not clean: BUG-1990 alone (light), and the roster a session later.

### Watch-outs
- Owner review tweaks from the inbox come first, always ("cadre_rush: 16 / 18", "teblor bar: add an army
  floor", "wraith: no armor upgrades", a step by name).
- **Two helpers, two names:** the sim's `Rts.Sim.Tests.ShadowShapedCopy` (`Data/`) and the data track's
  `Rts.Sim.Tests.Content.ShadowRosterCopy`. A new helper gets a name the brief gives (rule 90).
- `Content/ShadowSummonPagePinTests` now reads every number of shadow.md's "Summoned unit" section, the
  Schema gaps row and the two Owner review descriptions: a page edit there that changes a number without
  the data (or the other way round) is named by a row. When the roster lands, the helper must tolerate
  the shipped data already carrying the rows (rule 58).
- `Content/TeblorExpandTimeTests` holds teblor.md's two expansion sentences to the shipped `ai.json`: a
  Teblor plan change re-words them in the same task.
- The hour-long report classes run by name (rule 53); every brief writes the default loop's exact command
  (rule 86).
