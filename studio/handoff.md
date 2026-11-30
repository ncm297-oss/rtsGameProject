# Handoff: brief for the next session

Written by the Producer at the ACCEPT of session **2026-11-29-0917** (session 1 / 8 of 2026-11-29; 09:17 to
about 21:30). Sim **M6-SH4** ACCEPT (hardening, 1 fix round, QA full FAIL twice: accepted on the Producer's
severity ruling, docs/01 2026-11-29 (c) (1)), view **M6-V35** ACCEPT (feature, 0 fix rounds, QA standard
PASS with two S3 and two S4), data **D43** REJECT (sound alone, QA light PASS with one S3; merged after the
sim it does not compile: BUG-1979; the branch `studio/2026-11-29-0917-data`, head `76cf2f00`, is pushed
and is the start of the data track's next task). **M5 8 / 9 (criterion 6 owner-only), M6 5 / 10, M7 3 / 4,
M8 0 / 3.** Counters: **sim 0 / 4, view 1 / 4, data 3 / 4**. Bug ids next session: **sim 1995-2009**,
**view 1987-1989 then 2010-2014**, **data 1969 then 1990-1994** (BUG-1968 exists only on the data branch;
BUG-1979 is the Producer's). Open S1 none; **S2 one (BUG-1979)**; S3 37, S4 37. The next session is
**2 / 8 of 2026-11-29** (or 1 / 8 of the 30th).

**Next session in one line (proposal):** data **D43 re-landed** (feature, QA light: the rename that cures
BUG-1979 first, then BUG-1968, BUG-1966, and BUG-1977's three cells if the sim's task changes no AI play) ·
view **M6-V36, the Ram's log and BUG-1984** (feature, QA standard) · sim **M6-S17, "a winner finishes a
beaten side"** (feature, QA full; a trace first, a cure only if it is small). The session after: the Shadow
roster as data together with the sim's save riders (one session in which saves stop loading).

**The default loop.** The Producer ran it on a **merged scratch clone** (`prod0917-accept` in the 0917
session's scratchpad: sim `b19d14af` + view `93518738` + data `76cf2f00`; the only git conflicts were the
append-only `studio/bugs/README.md` and `studio/qa/coverage.md`, resolved by union). **As merged it does not
build: 9 errors in `sim/Rts.Sim.Tests/QA/Content/D43QaTests.cs` (BUG-1979).** With one scratch-only alias
line in that file: build `--no-incremental` 0 errors / 0 warnings; default loop **11,525 passed / 0 failed / 20 skipped of 11,545 in 52 m 15 s (alone, but slow: the usual run is 25 to 30 minutes)**; smoke
**PASS**. Scenes run alone by the Producer on that clone: `MachineArmTest`, `MachineShotTest`, `MachineWreckTest`, `QaM6V35Test`, `RigidModelTest`, `ProjectileViewTest`, `TeblorViewTest`, and the two rows red under load in QA's loop, `BenchTest` (16.2 s) and `QaV3Test`: 9 of 9 PASS; the whole scene loop was not rerun. So `main` after this session (sim + view, no data branch) should read about 44
rows fewer than that figure (D43 adds 43 passing rows and one skipped): **measure it at the PLAN, it was
not run as such.** Per branch (QA): sim 11,482 / 0 / 19 of 11,501, view 11,431 / 0 / 19 of 11,450 (no sim
file), data 11,474 / 0 / 20 of 11,494.

**At the PLAN, first:** (1) the inbox (waiting, none blocking: "ai rebuild: ok / undo", "machines move ok",
"wrecks: ...", "machines ok", "ram ok", "catapult ok", "cadre_rush: 16 / 18", "teblor bar: ...", the
building answers, "review: archive before <date>"; tweaks come before roadmap work); (2) the default loop
and smoke on `main` (sim + view merged; expect about 11,482 passed / 19 skipped); (3) **the merge:**
`studio/bugs/README.md` has BUG-1974-1979 (sim, Producer) and BUG-1983-1986 (view) each once, BUG-1974 /
1975 as S3; `studio/qa/coverage.md` by union; **nothing of D43 is on `main`** (no `Content/ShadowShapedCopy.cs`,
shadow.md as before, BUG-1965 still open, no BUG-1968 file); (4) **whether the owner's checkout still holds
the stray `game/tests/MachineWreckTest.cs`** (BUG-1986: close it when gone; never touch that folder); (5)
**D43's re-landing (rule 90):** the brief names the new type and file name, starts from the pushed branch
merged with `main`, and asks for the merged build before anything else; (6) **the sim's task (rules 68 /
85 / 91):** read BUG-1974's notes and run QA's `Stress/M6SH4ForcedReserveQaStressTests.Bug1974_*` trace
before writing a criterion; decide at the PLAN whether the task may change AI play (then it is a pin move
and BUG-1977 stays with the sim by name, rule 41) or is a trace and a design only (then the data track may
re-measure BUG-1977); (7) **the view's task:** state BUG-1984's cure as what the player sees ("on a windup
that ends with no shot the arm is at rest within N frames and the stone is never hidden"), and say how the
view can know no shot was fired without a `sim/` change (a shot event or the projectile store; if it
cannot, stop that item and write a Request).

## Where things stand

- **`main` after this session = the plan check `47efdca2` + sim `b19d14af` + view `93518738`** (plus this
  ACCEPT's studio and docs files). The data branch is not merged.
- **Data hash 4A5DDEA4C39B9623 and save format 11: unchanged.** The golden replay's body and header are
  unchanged. Saves and recordings keep loading.
- **The sim after M6-SH4** (docs/03 "Implementation (M6-SH4)"): the **forced reserve**
  (`AiPlayer.ForcedReserveDue`: `Board.WavesStarted > 0`, a live worker, no own building or site of a
  `TrainsArmy` type; `BuildOrderExecutor.NameForcedReserve` after `HallFirst`, before the step loop; named
  even when affordable; other build steps, the expand step and `EconomyManager.House` pay only above it;
  released once its Build is sent; think scratch only; `AiPlayer.ForcedReserveOffForTests` plays as before).
  `AiPlayer.HasDropOffSite` skips a spent site (`SiteSpent`). The sitting-seat oracle re-stated (hard-cap
  reading). **Pins moved:** `MatchCriterionTests` 2v2 on Vathar Crossing **seed 3** (37,334; was seed 1),
  Pale Hills seed 1 at 40,044 (was 26,594), three `NonHardMatchPinQaTests` rows (one no longer ends inside
  its 36,000 horizon), one `CounterCompositionTests` row, three cells of one figure on malazan.md (19:12).
  **Skipped:** `Content/D42CadreRushRuleReportTests.ThresholdAndPairingTables_NormalAndHard_Report`
  (BUG-1977). Tally 31 / 4 / 0 / 7. New helper `Data/ShadowShapedCopy.cs` (namespace `Rts.Sim.Tests`).
- **The measured cost of the forced reserve** (docs/03's per-item table): longer: Pale Hills two-seat seed
  1, FFA seed 6, 1v1v2 seeds 4 and 5, Vathar FFA seeds 4 and 8, the Vathar 2v2 seed 1 (82,398, the other
  team), the tally's Pale Hills seed 1 rows (105,094; 90,357); shorter: Pale Hills two-seat seed 2, 1v1v2
  seed 8, Vathar FFA seed 7; a win became a draw on 1v1v2 seed 2; the traced match ends (77,707). B moved
  no match.
- **The view after M6-V35** (docs/04 "Unit models", M6-V35): `tools/asset-manifest.json` `movingParts`
  (a swing with a pivot, a shot part) built by `tools/art/build_building.py --unit` as extra nodes of the
  one file; `UnitModels.Parts`; `UnitViews.SwingShare` / `PoseSwing` / `NoteGivenUpSwings` (on
  `SimRunner.Ticked`) / `ShotStart`; `ProjectileViews` start gap blended over the first half of the flight;
  `CombatViews` wreck pools (64 per machine type, 200 ticks, 17 degrees, shade 0.85, `wreck.gdshader`);
  `UnitViews.EaseTiltClear` (BUG-1981's lift). `QaM6VH11Test` 160 s; `-- --full-sweep` for the long rows
  (608 s under load). **147 scenes** in the loop (`MachineArmTest`, `MachineShotTest`, `MachineWreckTest`,
  `QaM6V35Test` new; `QaM6V35Test -- --strict` fails on the open-bug rows). The Catapult's `.glb` was
  re-imported (36,920 bytes); the Ram's is byte-identical.
- **The data track:** unchanged on `main` since D42. On the branch: shadow.md after M8-6,
  `Content/ShadowShapedCopy`, `ShadowSummonPage`, `ShadowSummonPagePinTests`, `SummonedRowReadinessTests`,
  `QA/Content/D43QaTests`, BUG-1965 fixed, BUG-1968 filed, five questions (answered: docs/01 2026-11-29 (c)
  (4)).
- **Requests:** 56: G1-G8 built; G9-G13 and G14 open. 60 open (with the next save-format step, with
  BUG-1490; BUG-1983's bit may ride with it).
- **Producer rulings at this ACCEPT:** docs/01 2026-11-29 (c). BUG-1974 / 1975 are S3 measurements. View
  criterion 9 is read as the dip the easing adds.
- **Not verified by the Producer (said plainly):** the Stress and Perf categories and the 144,000-tick
  trace (QA's and the developer's runs agree); the frame-time bench (not a quiet window; the 1,000-figure
  row not rerun by QA); the import re-run; D43's red-before runs.
- **The conductor's deviation:** one fix round of two ran on the sim; the second was not spawned because
  developer and QA agreed the open call was the Producer's.
- **Scratch folders left** (the owner's housekeeping list): in the 0917 session's scratchpad
  `prod0917-plan`, `prod0917-cure`, `prod0917-cure2`, `prod0917-accept`, `m6sh4-*`, `qa-m6sh4-*`, `m6v35-*`,
  `d43-*`, `qa0917-d43*`. In the owner's main checkout (never touched by the studio): the empty
  `game/tests/MachineWreckTest.cs` (BUG-1986), `ModelShots.cs`, the file named with a yellow-circle emoji.
- **Usage at the ACCEPT:** 28 % of the week (stop at 95 %).

## Standing rules (1-91)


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


## Watch-outs (all tracks)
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
None yet: written at the next PLAN.

### Where we are
M6-SH4 accepted (the clean-up; 1 fix round, docs only): the forced reserve (BUG-1933 fixed), BUG-1970,
BUG-1958, BUG-1973 fixed; the oracle re-stated; F's pins ready for the roster; every pin re-measured.
Counter **0 / 4**. Open sim debt that changes AI play or match ends: BUG-1974, BUG-1975 (S3, the winner
does not finish), BUG-1978 item 3 (S4, docs/03 question 6: one line), BUG-1930 (S3, needs a design),
BUG-1931 (S4), BUG-1894 (S4); that does not: BUG-1976 (S3, harness), BUG-1978 items 4 and 5 (docs/03
wording), BUG-1490, Request 60, BUG-1149's strict row, docs/03's "Content tests" line (drop
`PagePinReadinessTests`: D43 question 5).

### Next task candidates
1. **M6-S17, "a winner finishes a beaten side" (feature, QA full; uncertain: about 800 lines, the first
   part only).** The measure: Vathar Crossing 2v2 seed 1 (ends 82,398; from about 64,000 seat 0 with 24
   units takes 18,000 ticks to raze seat 3's last 16 buildings) and the tally's Pale Hills seed 1 rows
   (105,094 and 90,357; the winner stands at 100 / 100 while the beaten seat holds on with a few units).
   First a trace class per match (what the winner's army is ordered to do each think from the moment the
   loser has no army: `MilitaryManager`'s wave, hunt and rally state, the targets it knows). Then, only if
   the trace shows one small cause, the cure, measured apart, with a pin move (rules 43 / 45 / 71 / 74 /
   83) and BUG-1977's class handed back by name. If the cause is not small: stop at the trace and a design
   note with the developer's recommendation. Fold in: BUG-1976 (list `PlayerDefeated` at the seat's own
   defeat tick in `CriterionMatch.Documented`), BUG-1978 item 3 (the one-line skip in `NameForcedReserve`,
   with QA's staged row) if the task is a pin move anyway, items 4 and 5, D43 question 5's docs/03 line.
   "Press the attack while the draw clock runs" is this family: read it together.
2. The save riders (BUG-1490, Request 60; BUG-1983's "which swing released" bit if the view asks): one
   format step, rules 50 / 82, **in the Shadow roster's session**.
3. BUG-1930 / 1931 (a short design first). BUG-1894 with the "can produce" question (rule 84). Then
   Request 56 G9-G13 (the Shadow computer player) once the roster is on `main`.

### Watch-outs
- **The forced reserve stays named while its step waits out a failed site search** (`StepNoSiteUntil`;
  BUG-1978 item 3): the other builds wait with it. QA's longest forced run on 48 seats: 33 thinks.
- **A longer match is the expected result of a stronger loser** (rule 91): a brief that touches AI play
  says which rows may pass their bound.
- `Data/ShadowShapedCopy` (namespace `Rts.Sim.Tests`) is the sim's copy with a teleport and a stand-still
  stealth. The data track's helper of the same name gets another name (BUG-1979, rule 90).
- `UnitDef.Slot` can be 7 (`UnitDef.SummonedSlot`); a shot's victim handle with generation 0 is "lost to a
  teleport" (M8-6). A summoned-slot unit is worth 0 to the AI and is not in `AiPlayer.TrainsArmy`.
- `Stress/TallyHardSeatStallTraceTests` runs to 144,000 now. The Soak-tagged and trace classes run by
  name only. A Debug run of default + Stress together does not finish: Stress in Release on a clone.
- Vathar 2v2 seed 2 stops on check (e) at 27,261 (BUG-1976) until the harness lists the kind.

## View track

### Current session plan
None yet: written at the next PLAN.

### Where we are
M6-V35 accepted (0 fix rounds): the Catapult's arm, the stone from the bucket, the wrecks, BUG-1981's lift,
`QaM6VH11Test` under 3 minutes. Counter **1 / 4**. 17 of 21 unit types are models. **147 scenes** in the
loop. Item D (the Ram's log) was not done. Frame time was measured under load only (base against head
+0.05 ms on 400 figures; the firing row 13.9 ms against capsules 1.86 ms in the same loaded window).

### Next task candidates
1. **M6-V36, the Ram's log and BUG-1984 (feature, QA standard).** (a) **BUG-1984 first:** on a windup that
   ends with no shot (target inside the minimum range, or past range and grace on the release tick) the
   arm goes back to rest and the stone is never hidden; `QaM6V35Test` row (N) passes with `--strict`. The
   PLAN checks how the view can tell (a shot spawned by that unit on that tick is in the projectile store;
   no `sim/` change expected, else a Request). (b) The Ram's log: a third motion `hang` in `movingParts`
   (the part moves along the arc of its ropes without turning), the arm's timing (windup 0.3 s, cooldown
   3.0 s), the wreck without a swinging log or with it at rest (say which). (c) BUG-1985: the kit builder
   refuses two swings, two shots, or an entry with no body left (`tools/qa/qa-m6v35-kit-moving.ps1` green).
   (d) A quiet-window bench (rule 77): 400, 1,000 and the firing row, if no other track's suite runs.
2. Owner-asked only: "wrecks: ...", "stone: start small", BUG-1951, BUG-1910, "corral: add a hide tent",
   "cairn: lighter stone", "catapult: ...", "ram: ...", "machines: ...".
3. Mounted units and the War-dog once the owner's packs are on disk; the limit count on a button and the
   greyed ability button with the Shadow roster; BUG-1971; BUG-1790's three-sided half and BUG-1983 after
   the save-format step; BUG-1982 and BUG-1980 at the clean-up (4 / 4).

### Watch-outs
- **The arm's pose is a function of `WindupTicks` / `CooldownTicks` alone**, plus one view-side note (a
  swing given up before its release, kept per slot with the unit's generation; lost with the view, which is
  BUG-1983). A Frenzied machine's return would start part-way (no machine can be frenzied today).
- A wreck is a pooled instance (64 per machine type), not a unit view: a scene that counts unit nodes or
  corpse discs after a machine dies reads one disc fewer and one wreck more. A save keeps no markers.
- A rigid model's drawn tilt is eased and now lifted clear of its contacts while it lags
  (`EaseTiltClear`); read `UnitViews.RulePlane` for the rule's plane.
- `import-assets.ps1 -NoGodot` rewrites the `.import` stubs (restore them); a Godot `--import` can hang
  under load.
- `BenchTest`, `QaV3Test`, `QaM6V28Test`, `QaM6VH9FixTest` fail on wall clock or the 600 s timeout under
  load and pass alone. `QaM6VH11Test -- --full-sweep` takes about 10 minutes under load.
- **A builder writes only inside its own worktree, by absolute path (rule 87). It was broken once this
  session (BUG-1986).**

## Data track

### Current session plan
None yet: written at the next PLAN.

### Where we are
D43 **rejected for the merge only** (QA PASS_WITH_ISSUES, all 7 criteria verified on the branch): BUG-1979.
`main` is as after D42. Counter **3 / 4** (D43's re-landing is the fourth feature session, then the
clean-up D-H12). Open: **BUG-1979 (S2)**, BUG-1968 (S3, on the branch), BUG-1966 (S3, words), BUG-1977 (S3,
a skipped report row and three cells), BUG-1967 (S3, no cure planned), BUG-1965 (S4, fixed on the branch),
BUG-1856 (S4, kept).

### Next task candidates
1. **D43 re-landed (feature, QA light; no byte under `game/data/**`).** Start: a branch from `main` with
   `studio/2026-11-29-0917-data` merged in. (a) **BUG-1979:** rename the data track's helper, type and file
   (`Content/ShadowShapedCopy` -> a name the brief gives, for example `ShadowRosterCopy`), in `Content/` and
   `QA/Content/`; the merged tree builds 0 / 0 and D43's classes are green as on the branch. (b) BUG-1968:
   the load-and-compare row reads the "row as it will be written" paragraph (QA's five skipped probes go
   green), and the family the bug names (the `Targets` cell, "gone after 20 s", the Schema gaps summary
   row). (c) BUG-1966 (teblor.md's two sentences and the `AiContentTests` F summary). (d) BUG-1977 only if
   the sim's task that session changes no AI play (rule 41): un-skip
   `Content/D42CadreRushRuleReportTests.ThresholdAndPairingTables_NormalAndHard_Report`, re-print the three
   Hard cells of malazan.md (`18 / 1,332 | standard | 13` 19:36; `14 / 1,036 | standard | 13` never; the
   Hard 14 "Whirlwind destroyed" 1 -> 0), and check the rule still picks 16 (it did on the sim's scratch
   run). The classes of (d) run by name, Release (rule 53).
2. **The Shadow roster as data** (`game/data/factions/shadow/**`; a hash move; rules 54 / 55: the PLAN
   rehearses a copy with every hook). With D43's answers: the tech and description checks read a `requires`
   grant and a spawn's count and lifetime (questions 1, 2); the Wraith ships `tags` `["infantry"]`, `model`
   `shadow/shadow_wraith`, `windup` 0.3, `radius` 0.4 (question 3); it takes the Armor upgrades (question
   4). A simple `ai.json` (G9-G13 later).
3. D-H12, the data's clean-up, at 4 / 4.

### Watch-outs
- Owner review tweaks from the inbox come first, always ("cadre_rush: 16 / 18", "teblor bar: add an army
  floor", "wraith: no armor upgrades", a step by name).
- **The sim's helper `Rts.Sim.Tests.ShadowShapedCopy` is on `main`.** A file in `Rts.Sim.Tests.QA.Content`
  that says `ShadowShapedCopy` gets the sim's, whatever its `using` lines say.
- The sim moved three cells of one figure on malazan.md (19:12) and skipped one D42 report row (BUG-1977).
  The Teblor Normal row's second Longhouse still stands at 19 against 18; the rule's pick is still 16.
- The hour-long report classes run by name (rule 53); every brief writes the default loop's exact command
  (rule 86).
