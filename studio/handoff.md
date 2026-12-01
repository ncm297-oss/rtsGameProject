# Handoff: brief for the next session

Written by the Producer at the ACCEPT of session **2026-11-30-2120** (the resume of the interrupted
2026-11-30-0427; 21:20 on 2026-11-30 to about 03:10 on 2026-12-01). Sim **M6-S18** ACCEPT (feature, 1 fix
round, QA full PASS; BUG-1996 found and fixed), view **M8-V1** ACCEPT (feature, 2 fix rounds, QA standard
PASS; BUG-2013 S3 open), data **D44 REJECT, the merge only** (feature, 0 fix rounds, QA standard PASS;
**held on `studio/2026-11-30-0427-data`: BUG-2023**, four Stress rows red with the roster merged).
**M5 8 / 9 (criterion 6 owner-only), M6 5 / 10, M7 3 / 4, M8 0 / 3** (criteria 1 and 2 are ticked when the
roster lands). Counters: **sim 2 / 4, view 3 / 4, data 1 / 4**. Bug ids next session: **sim 1997-2009 then
2015-2019**, **view 2030-2039**, **data 2024-2029, then 1969, 1991-1994**; beyond those, from 2040. Open
S1 none; **S2 none**; S3 37, S4 34 on `main` (the held branch adds BUG-2020, 2021 S3 and 2022 S4 and
closes BUG-1990). The next session is **1 / 8 of the day it starts on** (none has run on 2026-12-01 yet).

**The owner's limits in force:** sessions may start only until 07:00 on 2026-12-01 (the watcher enforces
it; all three gates are GO, so the next session starts whenever the owner resumes); the usage cap is 60 %
on any window until Thursday 2026-12-03 (46 % of the week at this ACCEPT), then 95 %.

**Next session in one line (proposal):** data **D44-L, land the Shadow roster** (BUG-2023's three call
sites first; owner tweaks from the inbox; then BUG-2021 if the budget allows; QA light plus the named
Stress runs and the merge check; the data hash moves) · sim **cure 1, "an attack in progress takes in
the soldiers waiting at home"** (feature, QA full, a pin move) · view **its clean-up, one session early**
(hardening, QA standard: BUG-2013 first, BUG-1790's three-sided half and BUG-1983 from the sim's new
saved values, then BUG-1982 / BUG-1980). The sessions after: sim cure 2; view the Shadow's ten building
models (the roster is on `main` by then), then its unit models; data the Shadow balance pass (BUG-2020,
with BUG-2022) once both cures are on `main`. **If the PLAN's rehearsal of "cure 1 + the roster" is not
clean** (rule 41: a pin class that moves with both), land the roster alone this session and give the sim
BUG-1930's design or Request 56 G12 on test data instead; the roster has waited once (rule 46: its second
hold needs a terminal rule in the third brief).

**The default loop.** The Producer ran it on two scratch clones in this session's scratchpad. **`prod2120-sv` = what is on `main` now** (sim `6ed63557` + view `778e88a0`): build `--no-incremental` 0 / 0; default loop **11,690 passed / 0 failed / 20 skipped of 11,710 in 24 m 22 s**; smoke PASS; 12 scenes alone PASS. **`prod2120-accept` = with the roster** (+ data `9b0cb670`; the only git conflicts were `studio/bugs/README.md` and `studio/qa/coverage.md`): build 0 / 0; default loop **11,951 passed / 0 failed / 19 skipped of 11,970 in 28 m 24 s**; smoke PASS; a Shadow-against-Shadow skirmish boots; six scenes alone PASS; **`D33TeblorRowQaStressTests` + `D34OrderQaStressTests` by name in Release: 4 failed / 4 passed of 8 (BUG-2023).** Per branch (QA): sim 11,687 / 0 / 20 of 11,707 (before QA's last three default rows); data alone 11,815 / 42 failed / 19 of 11,876 (the 42 are the sim-owned rows the sim branch re-states); view: no `sim/` file.

**At the PLAN, first:** (1) the inbox (waiting, none blocking: "shadow ok" or Shadow tweaks, which land
with the roster; "hidden look ok" / "hidden units: lighter"; "finish: ok / leave it / first"; "ram log
ok" and the older list); (2) the default loop and smoke on `main` (expect the sim + view figure above;
the scene loop is 156 scenes); (3) **the merge of this session:** `studio/bugs/README.md` has each of
BUG-1989, 1996, 2010-2014, 2023 once (the Producer wrote the merged index into the sim branch, rule 92)
and BUG-1490, 1971, 1988, 1989, 1996, 2010, 2011, 2012, 2014 read "fixed"; `studio/review/2026-11-30-2120/`
holds eight pictures; (4) whether the owner's checkout still holds the stray
`game/tests/MachineWreckTest.cs` (BUG-1986: close it when gone; never touch that folder); (5) **the
roster's landing (rules 44 / 54 / 55):** on a scratch clone of `main`, merge
`origin/studio/2026-11-30-0427-data` (expected conflicts: `studio/bugs/README.md`, `studio/qa/coverage.md`
only; the three-way merge at this ACCEPT had no other), build, run the default loop (this ACCEPT's
three-way figure is above) and, in Release by name, `D33TeblorRowQaStressTests` and
`D34OrderQaStressTests` (expect 4 red of 8 until BUG-2023's fix); the data brief starts from a fresh
branch that merges the held one; (6) **cure 1's rehearsal (rules 43 / 45 / 91):** name the rows that may
move; with the roster landing beside it, grep `Content/` and `QA/Content/` for classes that seat a
computer player on the shipped data and say for each who re-measures it; (7) **the view's item:** the
clean-up needs no roster; `QaM6V29Test`'s two known-bug lines (BUG-1790) and `QaM6V35Test -- --strict`
row (B) / `NoShotArmTest` (L) (BUG-1983) become plain checks.

## Where things stand

- **`main` after this session = the plan check `891f6426` + sim `6ed63557` + view `778e88a0`** (plus this
  ACCEPT's studio and docs files). **The data branch `studio/2026-11-30-0427-data` (`9b0cb670`) is pushed,
  not merged.**
- **Save format 12 (was 11): saves from before stop loading. Data hash 4A5DDEA4C39B9623: unchanged** until
  the roster lands (then 10627DEC81E3A374; the golden's header is regenerated on the data branch, its `k`
  lines unchanged). **No AI play changed:** every pin stands as after M6-SH4.
- **The sim after M6-S18** (docs/03 "Implementation (M6-S18)"): `UnitStore.QueuedGather` (hashed, bit 24;
  set in `OrderSystem.Execute`, cleared in both `EndLoop`s, `ConstructionSystem.Assign`, `ClearQueue`,
  `ClearGather`; `EconomySystem.OneTripNodeGone`); `World.StoodAtDraw(player)` (saved in `DRAW`, not
  hashed); `UnitStore.LastSwing` (`Combat.SwingEnd`; written in `CombatSystem` at the release and in
  `DropSwing(u, i, counted)`; saved in `RIDR`, not hashed); `SaveFormat.CurrentVersion` 12. Test helper
  `Rts.Sim.Tests.PreRosterData` (`Data/PreRosterData.cs`): the shipped data cut to the factions with no
  M8 hook (the shipped data itself until the roster lands). New test classes:
  `Economy/GatherQueueTripTests`, `Draw/StoodAtDrawTests`, `Combat/SwingEndTests`,
  `SwingEndAllocationTests`, `Save/Format12SaveBytesTests`, QA's `GatherQueueTripQaTests`,
  `Format12ForgeryQaTests`, `StoodAtDrawQaTests`, `SwingEndQaTests`, `SwingEndRecheckQaTests`.
- **The view after M8-V1** (docs/04 "Ninth slice (M8-V1)"): `UnitViews.HiddenOpacity` 0.3,
  `HiddenDarkness` 0.7, `HiddenEaseSeconds` 0.25; `NoteHiddenLooks` on the runner's tick hook,
  `HiddenLook`, `DrawHidden` (a model: `GeometryInstance3D.Transparency` plus the team shader's
  per-instance `hidden_dark`; a capsule: one of 16 shared dark overlays); `HidAtLastLook` and
  `CombatViews.KeptDeaths` / `UnseenDeaths` (BUG-2010); `Match.Wire` syncs the unit views once before
  the first tick (BUG-2012); `CommandCard.ShowLimit`, `LimitText`, `LockedAbility`;
  `SelectionController` refuses a locked ability at three places; `UnitViews.IsUnitsShot` (BUG-1988);
  `ProjectileViews` keeps a lost shot's heights (BUG-1971). New scenes: `StealthViewTest`,
  `CardLimitLockTest`, `LostShotViewTest`, `HiddenLookBenchTest`, `ShadowShots` (pictures), QA's
  `QaM8V1Test`, `QaM8V1CardTest`, `QaM8V1ShotTest`; helper `game/tests/M8TestData.cs`. All on forged
  data: nothing shipped hides yet. The loop is 156 scenes (QA's count).
- **The data track's held branch (D44):** `game/data/factions/shadow/` (`faction.json`, `units.json`,
  `buildings.json`, `techs.json`, `abilities.json`, `ai.json`); `common/factions.json` order ends
  `"shadow"`; the golden's header; shadow.md "First measurement of the computer player (D44)" and "Owner
  review (D44, shipped)"; teblor.md's two cells (BUG-1990); `Content/ShadowShippedPlayTests`,
  `ShadowShippedRosterPinTests`, `ShadowShippedDeterminismTests`, `ShadowShippedAiReportTests` (Stress),
  helper `ShadowShippedOff`; QA's `QA/Content/D44ShadowEdgesQaTests` (15 rows), `D44ShadowAiQaStressTests`
  (Stress); bug files BUG-2020, 2021, 2022; QA's report `studio/qa/2026-11-30-2120-D44.md`. **What is
  missing (BUG-2023):** `QA/Content/D33TeblorRowQaStressTests.cs` line 93 and `D34OrderQaStressTests.cs`
  line 164 still call `Draw.DrawScenes.TeblorOpeningBeforeDraw`; they must call
  `ShadowShippedOff.TeblorOpeningBeforeDraw`.
- **Requests:** 60 and 61 built (the view reads them next). 56: G1-G8 built; G9-G13 and G14 open.
- **Producer rulings at this ACCEPT:** docs/01 2026-12-01 (a). BUG-2013 stays S3, first in the view's
  next brief. BUG-2012 was S2 by the leak rule and is fixed. BUG-2023 is S3 and holds D44.
- **Not verified by the Producer (said plainly):** the Stress category beyond the two named classes
  (QA: 1,174 / 0 / 9 on the sim branch; on the sim branch with the roster's data, 7 red, the two classes
  above: on the three-way tree 4 of those stay red, the Producer's own run), Soak and Perf (QA: Perf 219 /
  0 / 3), the whole scene loop on a merged tree (QA: 155 of 156 on the view branch and on the view branch
  with the roster's data, `QaV3Test` timing out under load on the base too), the frame-time bench, the
  red-before runs.
- **Scratch folders left** (the owner's housekeeping list): in this session's scratchpad
  `prod2120-accept` (three-way), `prod2120-sv` (sim + view), `landed-drafts`, `qa2120s-*`, `qa2120v-*`;
  in `C:\Users\Nick\AppData\Local\Temp` `qa2120d-*`. In the owner's main checkout (never touched by the
  studio): the empty `game/tests/MachineWreckTest.cs` (BUG-1986), `ModelShots.cs`, the file named with a
  yellow-circle emoji.
- **Usage at this ACCEPT:** 46 % of the week (the owner's cap: 60 % until 2026-12-03).

## Standing rules (1-93)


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

**93 (new, 2026-11-30-2120):** a red row that one track's QA hands to another track ("the data branch should
cure it") is a claim: before the ACCEPT the Producer runs those rows by name on the merged scratch clone, in
the configuration they were red in (D44: 7 Stress rows handed over, 3 cured, 4 still red: BUG-2023). A brief
that asks for "cannot move: seats no X" also asks for a grep of `ContentHash()` asserts: a class that pins a
hash of the shipped data moves with every data change whether or not it seats the new faction. A report
that wants N samples varies what changes the match (map, opponent, opening, difficulty), not the seed, when
every seat has one opening. And when a session is resumed after an interruption the developer reports are
gone: whatever a criterion asks for "in the report" is also written in the task's docs section (rule 67's
place), so QA can verify it.


## Watch-outs (all tracks)
- **New this session (2120): save format 12 on `main`; the data hash is unchanged (4A5DDEA4C39B9623) until
  the Shadow roster lands.** No AI play changed; every pin stands as after M6-SH4. `SaveFormat.CurrentVersion`
  is read by name everywhere (no scene or test pins 12 as a literal).
- **New this session: the Shadow roster is held on `studio/2026-11-30-0427-data`** (BUG-2023). Until it
  lands, nothing shipped hides, teleports, is limited or summoned: the view's M8-V1 scenes run on forged
  data (`game/tests/M8TestData.cs`), the sim's rows on `PreRosterData`.
- **New this session: the scene loop is 156 scenes** (QA's count); a fresh clone's first Godot `--import`
  can exit with an access violation (-1073741819) and pass on the second run (seen by the Producer on
  `prod2120-sv`; smoke PASS on the re-run).
- **New this session: three suites at once cost about 3 h for one Stress pass** and made the view's bench
  unreadable until a quiet window; plan the Stress pass early and the bench last.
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
**Session 2026-12-01-0345, sim: M8-7 (feature, QA light). Design the Shadow computer player's ambush rules
(Request 56 G9-G13) and check the premises of the two "a winner finishes" cures; no game rule changes.**
Cure 1 (QA full, every AI pin re-measured) is put off one session on purpose: usage is 48 % against the
owner's 60 % cap, and the Shadow roster lands alone this session (rule 41).

Goal: the next three sim tasks (cure 1, cure 2, the Shadow computer player) each start from a checked
premise and a written design, so none of them spends a fix round on a wrong assumption (rule 85). This task
writes docs and by-name probes only.

Scope:
- **A. Cure 2's premise (probe).** A new Soak class `Stress/HuntFindProbeTests` (by name, Release; reuse
  `Stress/WinnerFinishTraceTests`' match set-ups M2 "Pale Hills seed 1, Hard seat 0" and M3 "Pale Hills
  seed 1, Hard seat 1"). For each think of the winning seat while it hunts: `Board.HuntFindTick`,
  `Board.HuntFindPoint`, the distance from the find point to each enemy building still standing, and
  whether a unit standing on the find point would see one (the sight radius from the data). Answer in
  docs/03: is the find point within sight of the leftover buildings (the trace says "likely" near
  (328, 404)); what `MilitaryManager.BeginHunt`'s resume and `WasCut` / `CutPoint` read from the same two
  fields (`MilitaryManager.cs` about lines 317-361 and 817); can "once `ai.huntMemory` has passed since
  `HuntFindTick`, go to `HuntFindPoint` and move the stamp to now" share the field with those readers, or
  does it need a new saved field (a format step to 13) or can the value be derived. Recommend one.
- **B. Cure 1's trigger (probe, same class or the trace's own counters).** In M1 (Vathar Crossing 2v2
  seed 1): on how many thinks, and from which tick, would the condition "a wave is out, no enemy army
  unit seen for `ai.huntMemory` (`Board.EnemyArmyTick`), free army units that are not wave members exist"
  have been true, and how many units it would have taken in. A table in docs/03.
- **C. The design of G9-G13**, a new docs/03 section "Design (M8-7): the Shadow computer player". For
  each of G9 (raid), G10 (ambush posts / rally near a forest), G11 (expand beside a forest at an army
  size), G12 (the Shadow-step cast), G13 (retreat into a forest): the data shape (field names, in the
  opening in `ai.json` or in `rules.json`, defaults), the loader's validation, the rule as the seat reads
  it through its own fog-filtered view, the state it keeps (saved? hashed? a format step?), why a seat
  whose data lacks the field plays exactly as today, rough size, the tests it needs, and which pinned
  rows could move. Then an order of building, and the smallest set that makes M8's third criterion
  ("Shadow AI with ambush behavior") honest. Read the page's wishes from `docs/factions/shadow.md` ("AI
  build order (Normal)", "Schema gaps (D-R38)") and the roster's plan with
  `git show origin/studio/2026-11-30-0427-data:game/data/factions/shadow/ai.json`.
- A section "Questions for the Producer (M8-7)" in docs/03, each with a recommendation (rule 67).
- OUT of scope: any change under `sim/Rts.Sim/**` (no rule, no loader, no field), `game/**`, `tools/**`,
  `docs/factions/**` (the data track's), any pin, the golden replay, any default-loop test.

Acceptance criteria:
1. `git diff --stat` against the base shows only `docs/03-technical-design.md` and new files under
   `sim/Rts.Sim.Tests/Stress/`.
2. `HuntFindProbeTests` is `[Trait("Category", "Soak")]`, passes by name in Release, asserts nothing about
   play, and its printed tables are in docs/03 as printed.
3. docs/03 answers A with numbers for M2 and M3, "the premise holds / does not hold", the field question
   with the code lines it rests on, and one recommendation with the alternative.
4. docs/03 carries B's table for M1.
5. docs/03 carries C: all eight points for each of G9-G13, the order, the smallest set.
6. The Questions section exists.
7. `dotnet build RtsGame.sln --no-incremental` 0 errors / 0 warnings; the default loop,
   `dotnet test sim/Rts.Sim.Tests --filter "Category!=Perf&Category!=Stress&Category!=Soak"` (never a
   bare `dotnet test sim/Rts.Sim.Tests`), 0 failed with the same counts as `main` (11,690 / 20 skipped).

Design references: docs/03 "Implementation (M6-S17)" (the two candidates), "Implementation (M6-SH4)" (the
per-item table), "Implementation (M8-5)" and "(M8-6)" (the teleport guard, the summon cast);
docs/01 2026-11-29 (d) (1) (the cures' bar); `docs/factions/shadow.md` as above; CLAUDE.md rules 3, 4, 6.

Tests required: the one Soak probe class. No unit test (nothing changes).

Constraints: the AI reads the world only through its fog-filtered view (a design that needs the true
position of an enemy is wrong); every number in data, generic fields any faction could use; no
wall clock, no unordered iteration in what you propose. Write only inside
`C:\Dev\rtsGameProject\.claude\worktrees\studio` by absolute path (rule 87). Record the PID of every
`dotnet test` you start and end only those (rule 69). Each trace match takes 1-2 minutes in its own
process.

QA focus (light): re-run the probe by name; check three of its printed figures against the code and the
data by hand; check every claim in A about `BeginHunt`, `WasCut` and the save against the source lines;
attack the design where it could break a rule: a rule that needs unfogged knowledge, a field that changes
play for a faction without it, state that is hashed or saved without a format step being named, a number
left in C#. A wrong factual claim about today's code = FAIL for one fix round. Suites: the probe, the
default loop, the `--no-incremental` build; no Stress, no Perf.

### Where we are
M6-S18 accepted (1 fix round): the save-file riders (BUG-1490's one trip, `World.StoodAtDraw`,
`UnitStore.LastSwing`), save format 12, the sim's rows roster-ready on `PreRosterData`; BUG-1996 found by
QA and fixed. No AI play changed. Counter **2 / 4**. Open sim debt that changes AI play or match ends:
BUG-1974, BUG-1975 (S3, the measure of the two cures), BUG-1978 item 3 (S4, one line), BUG-1930 (S3, needs
a design), BUG-1931 (S4), BUG-1894 (S4); that does not: BUG-1149's strict row.

### Next task candidates
1. **Cure 1, "an attack in progress takes in the soldiers waiting at home" (feature, QA full, a pin move;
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
   **The Shadow roster lands beside it (D44-L):** the criterion and tally matches seat no Shadow, but
   `Content/ShadowShippedDeterminismTests` (default loop; twin runs, no literal) and the Stress report
   `Content/ShadowShippedAiReportTests` play its computer player: the first must be green on the merged
   tree, the second asserts no cell and its table on shadow.md is re-printed by the data track's balance
   pass (say so in both briefs; rule 41). The sim's rows already hold with and without the roster
   (`PreRosterData`); a new sim row that says "the shipped data has no ..." uses that helper.
2. **Cure 2, "a hunt looks again where it last found buildings" (the session after cure 1; about 60
   lines in `MilitaryManager.Hunt`).** While hunting with no fresh sighting, once `ai.huntMemory` has
   passed since `HuntFindTick`, the next target is `HuntFindPoint` and the stamp moves to now. **Verify
   first** that the find point in M2 / M3 is within sight of (328, 404) (the trace says "likely, not
   verified") and what `BeginHunt`'s resume reads from `HuntFindTick`; if the two meanings cannot share
   the field, it is a new saved field and needs a format step (13: the owner's saves break again; weigh
   it against deriving the value). Measure: M2 (105,094), M3 (90,357).
3. Request 56 G9-G13 (the Shadow computer player: M8's third criterion, the sim's part): a short design
   first (which of raid / ambush posts / forest expansion / Shadow-step cast / forest retreat the balance
   pass needs; G12, the teleport cast, is the smallest and the most visible). BUG-1930 / 1931 (a short
   design first). BUG-1894 with the "can produce" question (rule 84).

### Watch-outs
- **`UnitStore.LastSwing` and `World.StoodAtDraw` are saved and not hashed** (docs/01 2026-11-30 (b)
  (2)): a test that compares two worlds by `StateHash` alone does not see them; `SaveTestRun.AssertSameState`
  compares both. A new writer of `WindupTicks` goes through `CombatSystem.DropSwing` (pass `counted: true`
  only after the tick's phase 10: BUG-1996).
- **`UnitStore.QueuedGather` is hashed (bit 24) and saved**, and is only ever set on a unit on a gather
  loop with a non-empty queue: a new place that ends a loop or replaces a queue clears it, or a save of
  that state is refused on load.
- **`PreRosterData`** is "the shipped data without the factions that carry an M8 hook": a row that says
  "the shipped data has no ..." says it of this helper; a differential row compares against it.
- **A cure that makes a winner finish sooner shortens matches wherever a side's army is spent before the
  end**: every pin of such a match moves. The brief says which rows may move and that a moved cell in an
  opening table (to 15:00) is a finding to explain (M6-S17's criterion 9).
- A Hard seat thinks every 10 ticks, a Normal seat every 20 (BUG-1995): a trace's "think tick" is per seat.
- The trace and probe classes are `Soak`: by name only, Release; each match in its own process takes 1 to
  2 minutes. `CriterionMatch` allows `<kind>:PlayerDefeated` only on the seat's own defeat tick.
- **The forced reserve stays named while its step waits out a failed site search** (`StepNoSiteUntil`;
  BUG-1978 item 3): the other builds wait with it.
- `Data/ShadowShapedCopy` (namespace `Rts.Sim.Tests`) is the sim's copy with a teleport and a stand-still
  stealth, laid on `PreRosterData`; the data track's are `Content/ShadowRosterCopy` and `ShadowShippedOff`.
- `UnitDef.Slot` can be 7 (`UnitDef.SummonedSlot`); a shot's victim handle with generation 0 is "lost to a
  teleport" (M8-6). A summoned-slot unit is worth 0 to the AI and is not in `AiPlayer.TrainsArmy`.
- A Debug run of default + Stress together does not finish: Stress in Release on a clone (3 h with
  another suite beside it).

## View track

### Current session plan
**Session 2026-12-01-0345, view: M6-VH12 (hardening, one session early; QA standard). A hidden figure
keeps its team colour (BUG-2013), and the result screen and the machines' arms read the sim's two new
saved values (BUG-1790's three-sided half, BUG-1983).**

Goal: among hidden figures the player can tell their own from a found enemy's at the default zoom, and
two view answers that were wrong after a load (who drew in a match of three or more sides; a machine's
arm after a given-up swing) come from the saved sim values instead of the view's own live notes.

Scope:
- **1. BUG-2013 first.** A model: `team_colour.gdshader`'s `hidden_dark` darkens the team-coloured part
  about half as much as the rest (per instance; the shared material untouched). A capsule: the dark
  overlay goes toward a darkened team colour, not black (shared materials made in `Bind`, or the
  capsule's own albedo: pick one and say why in docs/04). `UnitViews.HiddenOpacity` / `HiddenDarkness`
  stay the named values for the owner. Pictures at zoom 40, on sand and on dark ground, all eight player
  colours, an own hidden row beside a found enemy's hidden row, and one picture taken halfway through
  the 0.25 s ease.
- **2. BUG-1790, three or more sides.** `Match.ResultFor` reads `World.StoodAtDraw(player)`; live, after
  a load and in playback give the same result. `QaM6V29Test`'s two `KNOWN BUG-1790` lines become checks.
- **3. BUG-1983.** `UnitViews`' swing note comes from `World.Units.LastSwing[slot]` (read with the unit's
  generation; docs/03 "For the view track (M6-S18)" says on which tick each value is written), so a
  save loaded in a given-up swing's cooldown shows no extra swing. `QaM6V35Test -- --strict` row (B) and
  `NoShotArmTest` (L) become plain checks.
- A read-only accessor under `sim/Rts.Sim/ViewApi/` is allowed if you want one (both fields are public).
- OUT of scope: BUG-1982, BUG-1980, BUG-1987, any model or asset, `game/data/**`, any `sim/` file
  outside `ViewApi/`, the look's two constants (the owner's to change), new features.

Acceptance criteria:
1. In the zoom-40 pictures an own hidden figure and a found enemy's of another colour can be told apart
   at real size, in every one of the eight colours on both grounds, and a hidden figure is still plainly
   different from a seen one (BUG-2011's pictures retaken beside them). The scene also prints the mean
   on-figure colour of each hidden colour: measured and reported, not a pass / fail figure. Bone on sand
   is the known hard case: report it by name.
2. `StealthViewTest`'s colours row checks, per colour, that a hidden figure's team-coloured part is
   darkened less than the rest of the figure (a model: the shader's two factors; a capsule: the overlay's
   colour is not grey). Red on the base, where both are darkened alike.
3. The hidden look's frame cost: `HiddenLookBenchTest` head against base in the same window, within
   0.3 ms, 0 bytes allocated a frame; no material is copied per unit.
4. A three-sided match that ends in a draw with one seat out: the result reads Draw for every seat that
   stood, live, after save and load at a tick past the draw, and in playback (`QaM6V29Test` strict, plus
   a row of your own that is red on the base).
5. A machine saved in the cooldown of a given-up swing and loaded draws no swing and no stone or log
   (`QaM6V35Test -- --strict` and `NoShotArmTest` wholly green; a row red on the base).
6. docs/04 gains a "Clean-up (M6-VH12)" section; the three bug files get a developer patch (paths
   relative to the repo root).
7. `dotnet build RtsGame.sln --no-incremental` 0 / 0; `powershell -File tools/qa/smoke.ps1` PASS; the
   scene loop green (156 scenes; `QaV3Test` with `-TimeoutSec 1200`; a wall-clock row that fails under
   load is re-run alone). If a `ViewApi` file was added: the default loop,
   `dotnet test sim/Rts.Sim.Tests --filter "Category!=Perf&Category!=Stress&Category!=Soak"`, 0 failed
   (never a bare `dotnet test sim/Rts.Sim.Tests`).
8. Nothing changed under `game/data/` or under `sim/` outside `ViewApi/`.

Design references: docs/01 2026-12-01 (a) (2) (BUG-2013's ruling); docs/04 "Ninth slice (M8-V1)";
docs/03 "For the view track (M6-S18)"; the three bug files; CLAUDE.md rule 7 (views hold no gameplay
state: after this task the swing note is the sim's).

Tests required: the scene rows named above, each red on the base where the criterion says so.

Constraints: no player-facing text in C#; no per-unit material copies; nothing under `sim/` but a
read-only `ViewApi` accessor that never changes state, the tick or the hash. Write only inside
`C:\Dev\rtsGameProject\.claude\worktrees\studio-view` by absolute path, never in the owner's checkout
(rule 87). Record the PID of every Godot and `dotnet test` you start and end only those (rule 69). Look
at your own pictures before you report.

QA focus (standard): look at the pictures at real size: "an own hidden figure and a found enemy's cannot
be told apart in some colour or on some ground" = FAIL for one fix round (rule 92); so is "a hidden
figure no longer reads as hidden" (BUG-2011 back). Try the halfway-eased frame, a hidden model beside a
hidden capsule, the Catapult, and the eight colours on dark ground. The roster is not on this branch: on
a scratch clone that merges `origin/studio/2026-11-30-0427-data`, take one picture of hidden Shadow
Archers and Edur Warriors in two colours (rule 56). For item 2: three and four sides, a seat that falls
before, on and after the draw tick, save / load on each side of it, playback. For item 3: every
`SwingEnd` value across a save at each tick of windup and cooldown, a Catapult and a Ram, a freed slot
reused by another unit. Run the bench after the other tracks' suites have ended if you can (the data
track runs a long Stress pass this session); say what else was running (rule 77).

### Where we are
M8-V1 accepted (2 fix rounds, the maximum): the hidden look, the limit count, the greyed spell, BUG-1988
and BUG-1971 fixed; BUG-1989, 2010, 2011, 2012, 2014 found and fixed inside the session. Counter **3 / 4**
(proposal: the next session is the view's clean-up, one early, because everything unblocked is debt). 17 of 21 unit types of the
first three factions are models; the Shadow's 8 unit types and 10 buildings will be capsules and boxes when the roster lands. **156
scenes** in the loop (QA's count). Open: **BUG-2013 (S3, first next)**, BUG-1790's three-sided half (S3)
and BUG-1983 (S4) (both now unblocked: the sim's values exist), BUG-1987 (S4, the owner's to ask),
BUG-1982, BUG-1980, BUG-1986.

### Next task candidates
1. **BUG-2013 first (ruled, docs/01 2026-12-01 (a) (2)):** the hidden look keeps the team colour readable.
   A model: `team_colour.gdshader`'s `hidden_dark` darkens the team-coloured part about half as much as
   the rest (one more factor in the `mix`, still per instance, the shared material untouched). A capsule:
   the dark overlay steps go toward a darkened team colour instead of black (16 steps a player colour is
   8 x 16 shared materials, made in `Bind`; or tint through the capsule's own albedo: the developer picks
   and says why). Criterion: at zoom 40 on sand and on dark ground, in all eight colours, an own hidden
   figure and a detected enemy's are told apart in the developer's picture (QA looks at it: "cannot be
   told apart = FAIL for one fix round", rule 92), and a hidden figure is still plainly different from a
   seen one (BUG-2011 must not come back: keep its zoom-40 pictures as the other half of the check).
   `HiddenOpacity` and `HiddenDarkness` stay named in docs/04 for the owner.
2. **The two saved values (small):** `Match.ResultFor` reads `World.StoodAtDraw` for three or more sides
   (BUG-1790's other half; `QaM6V29Test`'s two known-bug lines become checks); `UnitViews`' swing note
   reads `World.Units.LastSwing` (docs/03 "For the view track (M6-S18)": the tick each value is written
   on) in place of, or as the source after a load for, the live `SwingNote` (BUG-1983; `QaM6V35Test --
   --strict` row (B) and `NoShotArmTest` (L) become plain checks). The view may add a read-only accessor
   under `sim/Rts.Sim/ViewApi/` if it wants one; both fields are public already.
   Then, in the same clean-up if the budget allows: BUG-1982 and BUG-1980 (a machine at a ramp's foot).
3. **The session after, with the roster on `main`: the Shadow's ten building models (the kit builder, as
   M6-V30 / M6-V31; the building scenes ask that every manifest model has a data row):** looks from
   `docs/factions/shadow.md` "Art notes" and "Buildings" (blackwood, turf roofs, ash grey and dusk
   violet; the palette shipped is `#8A8C8E` / `#46505A` / `#5A4A7A`). The licensing log in docs/04 for
   anything third-party (the kit is studio-made).
4. Shadow unit models: the Edur (Thrall, Warrior, Archer, Sorcerer) from the adventurers pack recoloured
   grey and the Wraith from the skeletons with a see-through material, if those packs are on disk (check
   `asset-sources/` and docs/04's log at the PLAN); the Ram from the kit as the Battering Ram; the Hound
   and the Aptorian Stalker need the owner's dog pack or "AI models ok" (Waiting on you).
5. Owner-asked only: "hidden units: lighter / darker", BUG-1987, "ram: bigger swing", "wrecks: ...",
   BUG-1951, BUG-1910, "corral: add a hide tent".

### Watch-outs
- **The hidden look is drawn from the sim every sync** (`World.IsStealthed`, the fog's `ShowsUnit`); the
  only view-side memory is the ease's start per slot and `HidAtLastLook` (the generation of a unit the
  fog hid at the last sync, kept past its death for the corpse rule). `Match.Wire` syncs the unit views
  once before the first tick: a new view that keeps a "last look" record needs the same.
- **A model's hidden look must not copy its material:** see-through is the instance's own
  `Transparency`, the darkening a per-instance shader value. A capsule uses shared overlay materials.
- **A test that ticks the sim itself calls `UnitViews.NoteHiddenLooks` and `NoteGivenUpSwings` after
  every tick**; a command enqueued from a `Ticked` hook applies on the tick after next.
- **Unit and building handles are separate stores that both start at generation 1** (BUG-1988):
  `UnitViews.IsUnitsShot` is the check; a QA oracle needs it too.
- **A moving part's pose is a function of `WindupTicks` / `CooldownTicks` alone**, plus the swing note;
  from next session the note comes from `UnitStore.LastSwing`.
- A Stop that applies on the release tick is noted NoShot (eased), not GivenUp (snapped); the sim's
  `ReleasedNothing` is the same case.
- A `.tscn` written with a byte-order mark breaks smoke (QA's recovered `QaM8V1CardTest.tscn` did).
- A wreck is a pooled instance (64 per machine type), not a unit view; the Ram's carries its log at rest.
- `import-assets.ps1 -NoGodot` rewrites the `.import` stubs (restore them); a Godot `--import` can hang
  under load.
- `BenchTest`, `QaV3Test`, `QaM6V28Test`, `QaM6VH9FixTest` fail on wall clock or the timeout under load
  and pass alone (`QaV3Test` was killed at 1,500 s on head and base alike with two other suites running).
  **The frame-time bench is judged only in a quiet window** (rule 77): under load the same scene read
  20 ms a frame against 1.1 ms quiet.
- **A builder writes only inside its own worktree, by absolute path (rule 87).**

## Data track

### Current session plan
**Session 2026-12-01-0345, data: D44-L (feature, QA light plus the named runs). Land the Shadow roster:
fix BUG-2023 on the held branch, then merge.**

**How the branch proceeds (for the conductor):** not a plain resume. Keep the data worktree on
`studio/2026-11-30-0427-data`. (1) Merge `origin/main` (`2fcda68a`) into it first; the only conflicts are
`studio/bugs/README.md` and `studio/qa/coverage.md`: take `origin/main`'s side of both (the Producer
re-writes them at the ACCEPT). (2) A game-dev step with the brief below. (3) QA. Diff base for QA and the
ACCEPT: `origin/main` (`2fcda68a`). **Rehearsed by the Producer at this PLAN** (scratch clone
`prod0345-land`: `2fcda68a` + the branch, those two conflicts only, build `--no-incremental` 0 / 0, the
three call sites changed, the two classes by name in Release: **8 passed / 0 failed** in 4 m 11 s).

Goal: the Shadow becomes playable on `main`. D44's content was inspected and passed last session; the
only thing between it and `main` is four of the data track's own Stress rows that still build "the game
as it was at D33 / D34" without taking the Shadow out first (BUG-2023).

Scope:
- If the conductor has not merged `origin/main` yet, do it first as above.
- **BUG-2023:** in `sim/Rts.Sim.Tests/QA/Content/D33TeblorRowQaStressTests.cs` (line 93) and
  `sim/Rts.Sim.Tests/QA/Content/D34OrderQaStressTests.cs` (line 164, two calls), replace
  `Draw.DrawScenes.TeblorOpeningBeforeDraw(` with `ShadowShippedOff.TeblorOpeningBeforeDraw(`
  (`Rts.Sim.Tests.Content.ShadowShippedOff`).
- **The list D44's criterion 12 lacked:** grep `sim/Rts.Sim.Tests/Content/` and `QA/Content/` for every
  Stress or Soak class that asserts on a `ContentHash()` or on `D33Hash` / `D34Hash` / `MainHash`, or
  builds data through `Draw.DrawScenes.*`. Write the list into `docs/factions/shadow.md`, a short
  section "Landing (D44-L)", one class a line: "asserts a hash: run by name in Release, green" or "prints
  a hash only / seats no Shadow and pins none: cannot move". Run by name only those that assert.
- OUT of scope: any byte under `game/data/**` (the inbox holds no tweak), any C# outside the two content
  test folders, `studio/**`, the sim's tests, BUG-2020, BUG-2021, BUG-2022, the balance.

Acceptance criteria:
1. The branch contains `origin/main` `2fcda68a`; `git diff 9b0cb670 HEAD -- game/data` is empty.
2. `grep -rn "DrawScenes.TeblorOpeningBeforeDraw" sim/Rts.Sim.Tests/Content sim/Rts.Sim.Tests/QA/Content`
   finds only the comment in `ShadowShippedOff.cs`.
3. `dotnet test sim/Rts.Sim.Tests -c Release --filter "FullyQualifiedName~D33TeblorRowQaStressTests|FullyQualifiedName~D34OrderQaStressTests"`:
   8 passed, 0 failed.
4. shadow.md "Landing (D44-L)" carries the list, and every class marked "asserts a hash" is green by
   name in Release.
5. `dotnet build RtsGame.sln --no-incremental` 0 errors / 0 warnings; the default loop,
   `dotnet test sim/Rts.Sim.Tests --filter "Category!=Perf&Category!=Stress&Category!=Soak"` (never a
   bare `dotnet test sim/Rts.Sim.Tests`), 0 failed (the merged tree gave 11,951 passed / 19 skipped of
   11,970 last session); `powershell -File tools/qa/smoke.ps1` PASS.
6. Since the merge, your own diff is the two test files and shadow.md's section, nothing else.

Design references: `docs/factions/shadow.md` (every number stays the page's; "Owner review (D44,
shipped)"); `studio/bugs/BUG-2023-*.md`; handoff "Data track" watch-outs.

Tests required: none new; the rows above.

Constraints: no data byte and no C# outside your two test folders. Write only inside
`C:\Dev\rtsGameProject\.claude\worktrees\studio-data` by absolute path (rule 87). Record the PID of
every `dotnet test` you start and end only those (rule 69). Run the full default loop after your last
edit (rule 62).

QA focus (light, plus): D44's content is not re-inspected. Start first, because it is long: **the whole
Stress category once, in Release, on the branch after the fix**
(`dotnet test sim/Rts.Sim.Tests -c Release --filter "Category=Stress"`; expected 0 failed, the skipped
rows as on `main`); then the two classes by name, the developer's list checked by your own grep (a class
that asserts a hash and is marked "cannot move" = FAIL), the default loop, the `--no-incremental` build,
smoke, and a headless Shadow-against-Shadow skirmish starting. Apply the developer's bug-file patch and
set BUG-2023 fixed if it is. No Perf, no Soak.

**Terminal rule (rule 46, ruled now so the roster is not held a second time):** a content Stress row
that is still red after the fix round only because it guards a hash of pre-Shadow data is given
`Skip = "BUG-2023"` in that round and the roster lands; a red row that shows something wrong with the
roster's data or with play is a real finding and holds it.

### Where we are
**D44 is finished, QA-passed and held on `studio/2026-11-30-0427-data` (`9b0cb670`), not merged:** on the
three-way merged tree four Stress rows of the data track's own are red (BUG-2023). Everything else of D44
was verified (QA: criteria 1-11, 13-15; the files equal the page cell for cell; 38 mutations, 36 caught).
Counter **1 / 4**. `main`'s data hash is still 4A5DDEA4C39B9623. Open on `main`: **BUG-2023 (S3, first
next)**, BUG-1990 (S3, fixed on the held branch), BUG-1977 (S3, after the sim's cures), BUG-1967 (S3, no
cure planned), BUG-1856 (S4, kept). On the held branch: BUG-2020, BUG-2021 (S3), BUG-2022 (S4).

### Next task candidates
1. **D44-L: land the Shadow roster (feature; QA light plus the named runs below; the data hash moves to
   10627DEC81E3A374, or elsewhere if a tweak changes a byte).** On a fresh branch from `main`, merge
   `origin/studio/2026-11-30-0427-data` (rule 44; conflicts expected only in `studio/bugs/README.md` and
   `studio/qa/coverage.md`: the builder cannot write `studio/**`, so the brief tells it to take `main`'s
   side of both and the Producer re-writes them at the ACCEPT). Then:
   - **BUG-2023 first:** `QA/Content/D33TeblorRowQaStressTests.cs` line 93 and
     `QA/Content/D34OrderQaStressTests.cs` line 164 (two calls) use
     `ShadowShippedOff.TeblorOpeningBeforeDraw(...)`; in Release by name both classes: 8 of 8.
   - **Criterion 12 again, properly:** grep `Content/` and `QA/Content/` for every Stress or Soak class
     that asserts a `ContentHash()` or builds data through `Draw.DrawScenes.*`; run each by name in
     Release on the merged branch and list "run: green"; "cannot move" only for a class that neither
     seats the Shadow nor pins a hash.
   - Owner tweaks from the inbox, if any (each in the review table: field, old -> new, why; the golden's
     header regenerated once more in that case, the reason in `GatherWedgeQaTests`' comment).
   - The default loop (the exact command) 0 failed on the merged branch; smoke PASS; the sim's QA or the
     Producer runs the whole Stress category in Release on the merged tree once (3 h beside another
     suite: plan it early in the session).
   - Terminal rule (rule 46, should it be held again): the third brief lands it or cuts the two Stress
     classes' "shipped" rows to a Skip with BUG-2023's id.
2. **BUG-2021 (tests only; may ride with item 1 if the budget allows):** a content pin that reads each
   faction page's Watch Tower row (attack value, type, cooldown, range, targets, sight, detector radius)
   and holds the shipped `buildings.json` to it, for all four factions; mutants on a copy (range, value,
   detector), each red.
3. **The Shadow balance pass (after the sim's cure 2 is on `main`; QA standard; one hash move):**
   BUG-2020 first: Age II by 7:00-9:00 on Normal on Vathar Crossing, Pale Hills and Raraku against each
   faction (gold is the short bank: the plan's worker and expansion steps, not unit stats, are the first
   lever); the page's early-stealth warning measured (a Shadow wave against a side with no detector
   before Age II); BUG-2022's three descriptions in the same move. **Vary what changes a match** (map,
   opponent, difficulty): seeds 1 and 2 play the same match when every seat has one opening.
4. BUG-1977 after the sim's second cure (rule 41). The Shadow computer player's build orders per
   difficulty once G9-G13 are built.

### Watch-outs
- Owner review tweaks from the inbox come first, always (a Shadow number, name or description; "cadre_rush:
  16 / 18"; "teblor bar: add an army floor"; a step by name). **Once the roster is on `main`, a Shadow
  tweak moves the data hash** (the owner's saves stop loading): batch tweaks into one task a session.
- **Every test record of older data strips the Shadow first:** `Content/ShadowShippedOff` (`Remove(dir)`,
  `TeblorOpeningBeforeDraw(...)`) is the helper; a class that pins a hash of pre-Shadow data
  (`D33QaTests.D33Hash`, `D34QaTests.D34Hash`, `D33QaTests.MainHash`) builds its data through it. **This
  is what BUG-2023 missed in two Stress classes.**
- **A content Stress class is "cannot move" only if it neither seats the new faction nor pins a hash of
  the shipped data** (rule 93): grep for `ContentHash()` asserts before saying so.
- **Three helpers, three names:** the sim's `Rts.Sim.Tests.ShadowShapedCopy` and `PreRosterData`
  (`Data/`), the data track's `Content.ShadowRosterCopy` (a forged fourth faction for the page pins that
  still want one) and `Content.ShadowShippedOff`. A new helper gets a name the brief gives (rule 90).
- `Content/ShadowShippedPlayTests` proves each mechanic on the shipped files with a mutant each: a number
  changed in `game/data/factions/shadow/` re-reads its row there and on shadow.md's "Owner review (D44,
  shipped)" tables in the same task.
- `Content/TeblorExpandTimeTests` holds teblor.md's two expansion sentences to the shipped `ai.json`: a
  Teblor plan change re-words them in the same task.
- The hour-long report classes run by name (rule 53); every brief writes the default loop's exact command
  (rule 86).
