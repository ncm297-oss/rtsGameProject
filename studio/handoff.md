# Handoff: brief for the next session

**2026-11-29-0917 PLAN (session 1 / 8 of 2026-11-29): sim GO (M6-SH4, hardening, QA full), view GO (M6-V35, feature, QA standard), data GO (D43, feature, QA light).** The plan and the three briefs are under "Current session plan" below. One change against the proposal further down: BUG-1933's cure is narrowed to a seat that has already attacked (rehearsed; docs/01 2026-11-29 (b) (1)), and BUG-1966 moves out of D43 to the data track's next task. The rest of this file is the 2026-11-28-2357 ACCEPT's brief, unchanged.

Written by the Producer at the ACCEPT of session **2026-11-28-2357** (session 3 / 8 of 2026-11-28; 23:57 to
about 08:15 on the 29th). Sim **M8-6** ACCEPT (feature, 1 fix round, QA full FAIL then PASS), view
**M6-VH11** ACCEPT (hardening, 0 fix rounds, QA standard PASS with two S3 and one S4), data **D42** ACCEPT
(feature, 0 fix rounds, QA standard PASS with two S3). **M5 8 / 9 (criterion 6 owner-only), M6 5 / 10, M7 3 /
4 (left: the Rider and War-dog models, the owner's packs), M8 0 / 3.** Counters: **sim 4 / 4 (its clean-up is
next), view 0 / 4, data 3 / 4**. Bug ids next session: **sim 1974-1979 then 1995-2009** (a pin move: 20 ids),
**view 1983-1989 then 2010-2014**, **data 1968-1969 then 1990-1994**. Open S1 / S2: none. Open S3 34, S4 36.
The next session is **1 / 8 of 2026-11-29**.

**Next session in one line (proposal):** sim **M6-SH4, the clean-up** (hardening, QA full, a pin move:
BUG-1933's cure, BUG-1970, BUG-1958, two test re-statements, the two M8-5 "none ships" pins) · view **the
machines' motion** (feature, QA standard: the Catapult's arm, the stone from the bucket, a wreck; first
docs/04's sink sentence and `QaM6VH11Test`'s run time) · data **D43, the Shadow page after M8-6** (feature, QA
light, no data byte: G6-G8 as built, BUG-1965, BUG-1966, the content rows made ready for a summoned row). The
session after: data the Shadow roster (a hash move, a fourth faction: rules 54 / 55 at the PLAN), sim the save
riders, view what the roster needs on screen.

**The default loop.** The Producer ran it on a **merged scratch clone** (`prod2357-accept` in this session's
scratchpad: sim `8a04af2f` + view `c5a14777` + data `8c8fd784`; the only merge conflicts were the append-only
`studio/bugs/README.md` and `studio/qa/coverage.md`, resolved by union): build `--no-incremental` 0 errors /
0 warnings; default loop **11,431 passed / 0 failed / 19 skipped of 11,450 in 25 m 17 s (the second run; the first had one flaky allocation row red, BUG-1973, green on every rerun)**; smoke **PASS**. Per branch (QA): sim 11,408 / 0 / 19 of 11,427,
view 11,308 / 0 / 19 of 11,327 (no sim file), data 11,331 / 0 / 19 of 11,350. Stress on the sim branch 113 /
113 (the task's set), Perf alone 27 / 27. Scene loop: 141 of 142 under load (`BenchTest` on time, green
alone); `QaM6VH11Test` green alone (about 6 minutes).

**At the PLAN, first:** (1) the inbox (waiting, none blocking: "ram ok", "catapult ok", "cadre_rush: 16 /
18", "teblor bar: ...", the building answers, "review: archive before <date>"; tweaks come before roadmap
work); (2) the default loop and smoke on `main` (expect the merged figures above); (3) **the merge:**
`studio/bugs/README.md` has BUG-1971, 1972 (sim), 1980-1982 (view), 1966, 1967 (data) each once and the six
rows this ACCEPT set to fixed (BUG-1851, 1960-1964); `studio/qa/coverage.md` by union; docs/03 carries
"Implementation (M8-6)" and the view's M6-VH11 lines; (4) **M6-SH4 (rules 41 / 43 / 45 / 68 / 71 / 83 /
85):** a pin move; rehearse BUG-1933's cure on a scratch clone and sort the red rows before the criteria are
written; hand D42's content classes over by name (the list is under "Sim track"); read the trace's lines
first; rehearse item (f) on a copy that carries a teleport ability; (5) **the view's task:** state the arm's
motion as what the player sees (rule 87's family), name the first three small items, and give
`QaM6VH11Test` a run-time bound; (6) **D43:** page and tests only, no measurement (the sim moves AI play in
the same session: rule 41); name the files (`docs/factions/shadow.md`, `docs/factions/teblor.md`, the
content test folders).

## Current session plan (2026-11-29-0917, session 1 / 8; written at the PLAN)

**Sim GO, view GO, data GO.** Base `cafc08bc`. Bug ids: **sim 1974-1979 then 1995-2009** (a pin move: rule
71), **view 1983-1989 then 2010-2014**, **data 1968-1969 then 1990-1994**. Decisions: docs/01, the 2026-11-29
(b) row. No track moves the data hash or the save format. The Producer's list of test files that seat an AI
(rules 74 / 83), 344 files, 62 under `Stress/`:
`C:\Users\Nick\AppData\Local\Temp\claude\162c01fae57881b0\0ac78423-51ad-4246-958c-4eece94d8137\scratchpad\prod0917-ai-match-grep.txt`
(remake it with `grep -rlE "MapMatch|AiDifficulty|AddAi|AiScenes|AiPlayer" sim/Rts.Sim.Tests --include=*.cs | sort`).

**The Producer's run at the PLAN** (scratch clone `prod0917-plan` of `cafc08bc`, left in this session's
scratchpad): build `--no-incremental` 0 errors / 0 warnings; default loop **11,431 passed / 0 failed / 19
skipped of 11,450 in 25 m 4 s** (alone; BUG-1973's row green); smoke **PASS**. Verified claim: the shipped
`teblor/ai.json` Normal list carries D42's times (expand 525 s, Breakers Hall and Shamans' Circle 570 s, Carver
630 s) and the golden header's data hash is the one `GatherWedgeQaTests` names. The bug index: S1 / S2 none, S3
34, S4 36.

**Rehearsed at the PLAN (rules 68 / 85), on scratch clones `prod0917-cure` and `prod0917-cure2`** (a rough
35-line version of item A in `BuildOrderExecutor`, not for use: the patch is
`prod0917-patch.py` beside them):

- **The rule as decided on 2026-11-28 (e) (1), read literally (no gate; `prod0917-cure`):** it holds from the
  first think of every match (no seat has a Barracks yet). The traced match ended at 29,485 on another line of
  play (hash 723AB9EEE66940A3), and the default loop had 18 red rows in its first 12 minutes when I stopped it:
  `Content/AiOpeningPairsReportTests` (9), `SharedVisionFfaPinTests` (3), `Content/AiSpendingReportTests`,
  `Content/HolyWarFirstWaveReportTests`, `HardKnobsPinTests`, `ReplayFormatTests`,
  `QA/Content/D20PinQaTests`, `QA/Content/TeblorOpeningQaTests` (1 each). Rejected: a clean-up must not
  re-tune every opening (docs/01 2026-11-29 (b) (1)).
- **With the gate `Board.WavesStarted > 0` (`prod0917-cure2`):** the default loop is **11,431 passed / 0
  failed / 19 skipped of 11,450 in 25 m 15 s, no red row**. `Stress/TallyHardSeatStallTraceTests`: think
  54,910 `ReserveStep 3, reserve 0/150`; a Barracks site at 59,120; army 3 half-pop at 61,520, 8 at 63,920,
  14 at 68,720, 18 at 72,000; **no end by 72,000** (hash 5B85BC1294E985C0; the base's 3B985F7DE3274DA4).
  The rough version does not hold the economy's own house back (five Billets before the Barracks), which the
  brief asks for, so the real figures will differ.
- **Not rehearsed (said plainly):** the Stress and Soak pin classes (hours); the scene loop; items B-G. So
  the red list sorted for rule 68 is the default loop's only: none. Stress rows that move are the pin move's
  work (criteria 9-12).

**Not rehearsed with Blender (rule 80, said plainly):** the Catapult's two-node import was not run. Read
instead: the kit is a flat list of parts under `rigidModels` in `tools/asset-manifest.json` (the arm's parts
carry the roles `timber`, `bucket`, `stone`); `UnitViews` already times a one-shot gesture from the sim's
`WindupTicks` / `CooldownTicks` (the Sapper's throw); the Catapult's data is windup 0.4 s, cooldown 5.0 s; the
Ram's 0.3 s / 3.0 s.

The three briefs, in full (the same text the builders get):

### Sim track: M6-SH4, the sim's clean-up: a computer player that lost its soldier buildings saves for one (BUG-1933), six small debts, every test match re-measured once (hardening, QA full, a pin move)

**Goal.** Five Hard-against-Normal test matches never end because a side with workers, gold and no building
that trains soldiers spends its wood on houses and towers for ever (BUG-1933, traced in M6-S16 D). Build the
cure as decided in docs/01, the 2026-11-29 (b) row, (1) (it narrows 2026-11-28 (e) (1): read both), close six
small debts, and re-measure every pinned AI match once. This is the sim's hardening session: no new feature,
no data byte, no save-format step.

**Scope, in this order; A and B are each measured apart from the rest (rule 70: a `git archive` of the tree
after A, and after A + B; the conductor makes one implement commit, so separate commits are not asked for):**

- **A. BUG-1933: the forced reserve.** `BuildOrderExecutor.Run` (`sim/Rts.Sim/Ai/BuildOrderExecutor.cs`) plus
  a census answer in `AiPlayer`. Exactly docs/01 2026-11-29 (b) (1):
  - *When:* `Board.WavesStarted > 0` (the seat has sent at least one attack; a saved field that exists), at
    least one live worker, and no own building, finished or a site, of a type that trains a non-worker,
    non-summoned unit (`UnitDef.TrainedAtTypeId`, `IsWorker`, `IsSummonedSlot`; build the per-type answer once
    at construction, not per think).
  - *The named step:* the first step in list order that is due (its due tick plus the slack has passed), not
    done, with no pending order, a `build` of such a type, not `noReserve`, and that `Reservable` says only
    its cost holds back. It is named (`SetReserve`) **before any step is worked that think**, whatever
    `MayReserve` says, so a step written earlier in the list waits for it too.
  - *While it is named:* every other `build` step, the `expand` step and the economy's own house build
    (`EconomyManager`, `HousePending`) pay only above the reserve (`CanAffordAboveReserve`); train steps and
    production behave as under any reserve; a `throughReserve` step still spends from the whole bank;
    research steps are unchanged. **Not held back:** `HallFirst` (the hall is still rebuilt first, unchanged),
    the small drop-off of a seat with no finished drop-off (M6-S15 A2), the far expansion.
  - An ordinary reserve (named because `MayReserve` is true) behaves exactly as today: build steps pay from
    the whole bank under it. Only the forced one holds builds.
  - Nothing saved, no new knob in data, think scratch only, 0 bytes allocated in a think.
  - **Read at the PLAN (rule 85), the counters this cure rests on:** in `Stress/TallyHardSeatStallTraceTests`
    on `main` the lines read `may reserve False` and `ReserveStep -1` at every think after 51,919, the open
    steps list has `#3 Build malazan_barracks` due and unpaid, and the "sent since" lines show the Billet
    Builds. In the Producer's rough rehearsal the line at think 54,910 reads `ReserveStep 3, reserve 0/150`,
    a Barracks site stands at 59,120, the army is 3 half-pop at 61,520 and 18 at 72,000, **and the match is
    still open at 72,000** (hash 5B85BC1294E985C0); five Billets were still built before the Barracks through
    the economy's own house rule, which is why that path is in the list above.
  - **Why the `WavesStarted` gate (do not drop it):** without it the rule holds from the first think of every
    match. Rehearsed that way, the same traced match ended at 29,485 on another line of play and the default
    loop went red across the opening tables (the list is in "Rehearsed at the PLAN" above).
- **B. BUG-1970:** a drop-off site whose joins are spent with no rise in hit points (`Board.SiteJoins[slot] >=
  MaxJoins`) is not somewhere to deliver: `AiPlayer.Obtainable` and `SetReserve`'s `ReserveFillable` (one
  meaning of income, as M6-S16 A) do not count it. `EconomyManager.Sites` still joins it every
  `StalledThinks` thinks (M6-S16 C, unchanged). QA's `M6S16QaTests.A_AnUnreachableDropOffSite_*_Measured` is
  re-stated to what now happens (no row deleted).
- **C. `Stress/SittingSeatOracleQaStressTests` re-stated** (docs/01 2026-11-28 (e) (1) Q5): it skips a seat
  whose match is over or whose population is at its cap, and counts the seats of matches that do not end.
  **What it counts today, read at the PLAN's request (rule 87): say in docs/03, from its code, what it counted
  before and what it counts after**, with both figures on the base and on the final tree.
- **D. One new row** for what M6-S16's re-staging lost (Q4): a hunting seat **with** a base, interrupted by a
  sighting outside its defend radius, on a map large enough to have such a point in sight of its army; the
  hunt follows the sighting and comes back to its leg.
- **E. BUG-1958, words only:** docs/02 "Maps" (the two sentences near "slopes of 30° or less") say a ramp's
  mean slope is 30° or less and that its first and last cells are drawn a little steeper (31°). No terrain,
  loader or `TerrainHeight` change.
- **F. The two M8-5 "none ships" pins re-stated** so they stay green the day the Shadow roster ships a
  teleport and a stand-still stealth: `Data/TeleportLoaderTests.TheTestTeleports_Load_AndNoneShips` and the
  "no shipped unit" pin in `Vision/StealthTests` (BUG-1972's pattern: assert on `TestSim.TwoFactionData`, plus
  a shape check over all shipped data). **Proven on a copy** of the shipped data that carries a fourth
  faction with a teleport ability and a `stillStealth` unit (rules 58 / 59: run your re-stated rows on that
  copy before reporting, and say which helper made it).
- **G. BUG-1973** (`QA/M6S15QaTests.AnAiThink_OnTheNewPaths_AllocatesNothing("spend")` failed once with 3,928
  bytes): BUG-0914's cure: an unmeasured twin run of the same scene before the measured one, and the first
  allocating tick printed on failure. Then run that class 20 times in a row and the default loop twice;
  report every figure.
- **H. The pin move, once, on the final tree** (rules 43 / 45 / 71 / 74 / 83): criteria 9-12.

**Out of scope:** BUG-1930, BUG-1931, BUG-1894 and the draw rule (`World.Draw*.cs` is not touched), "press
the attack while the draw clock runs", any save-format step (`SaveFormat.CurrentVersion` stays 11; BUG-1490
and Request 60 wait), every byte under `game/data/**` (no new `ai` knob: use what the data has or stop the
item and report), `HallFirst`, `MayReserve`, `ReopenLost`, movement and pathfinding, `DefenseManager`,
`MilitaryManager`, `game/**` except the hand-over in criterion 13, `docs/factions/shadow.md` and every file
in the content test folders that the hand-over below does not name (the data track edits them this session).
**If the traced match still does not end after A, that is a measurement, not a reason for a second cure:**
report what the trace shows and stop there.

**Acceptance criteria.**
1. A: tests in `Ai/` (beside `OpeningReserveShareTests` / `SpendWhatItHasTests`), red on the base: a staged
   seat with `WavesStarted` 1, nine workers, a Keep, a Depot, no army building, its Barracks step due and
   wood arriving a load at a time holds the wood (no Billet, Armory or Watchtower Build is sent while the
   bank is under the Barracks' price plus that build's), sends the Barracks' Build at the first think that
   can pay it, and then spends as before; the same for a Whirlwind and a Teblor seat on shipped prices; a
   step written **earlier** in the list than the army building's waits too; the economy's own house waits.
   Guards, green on the base (say so): the same seat with `WavesStarted` 0 plays tick for tick as the base;
   a seat with an army-building **site** is not forced; a seat with no worker is not forced; a `noReserve`
   army-building step is never named and the next one is; a `throughReserve` step spends through it; with
   no hall `HallFirst` still comes first; a seat with no finished drop-off still builds its small drop-off
   (M6-S15 A2) under a forced reserve; an ordinary reserve still lets build steps pay from the whole bank.
2. A, on real matches: **three shipped two-seat matches (Vathar Crossing seed 1, Raraku seed 3, Pale Hills
   seed 1, the criterion rows) are hash-equal to the base up to the first tick at which a seat meets A's
   "when"** (print that tick per match, or "never"); if a match never meets it, its end tick and hash are
   the base's.
3. A, **measure and report** (rule 48; no pass / fail on a match ending): `Stress/TallyHardSeatStallTraceTests`
   on the tree after A, run to 144,000 (raise its horizon in the trace class only): the tick the Barracks is
   named, placed and finished, the army at 72,000, the end tick and result or "open at 144,000" with seat
   0's last lines; and `Stress/DrawStalledRowsReportTests` whole, base against after-A.
4. B: tests in `Ai/` (beside `IncomeNeedsDropOffTests`), red on the base: BUG-1970's scene trains the
   payable unit within two thinks and is starved; guards, green on the base: a site with joins left, and a
   site whose hit points rose since the last join, still count as somewhere to deliver.
5. A and B each have a determinism twin (two runs, same hash over 2,000 ticks of the staged scene) and a
   save between two thinks of the new behaviour that loads to the same hash, saves to the same bytes and
   plays the same 1,000 ticks. `SaveFormat.CurrentVersion` is 11 and a save made on `main` loads on the
   branch.
6. An AI think allocates 0 bytes over 2,000 ticks on A's path (the forced reserve named every think) and on
   B's path, in `SerialCollection` (rule 47).
7. C, D, E, F and G as their scope lines say; F's rows are green on the shipped data **and** on the copy.
   G: the 20 class runs and two default loops are reported; if the row fails again the printed tick and
   cause are the finding (BUG-1973 stays open with them), not a reason to loosen the 0.
8. **Measure and report**, a table in docs/03 "Implementation (M6-SH4)" with a column for the base, after A,
   and after A + B: Pale Hills four-seat FFA seeds 1-8 and the 0 / 1 / 0 / 1 rows
   (`Stress/M6S14FourSeatQaStressTests`, by name: Soak-tagged), `Stress/DrawStalledRowsReportTests`, the
   three maps' two-seat seeds 1-8 (`Stress/MatchRowsM6S10Report`), the re-stated sitting-seat oracle, and
   the Hard v Normal tally (base 32 / 5 / 0 / 5). End tick and result per row. A row that ended on the base
   and no longer ends is a finding with a bug id, and the item that caused it is named.
9. The pin list is the one in docs/03 "Implementation (M6-S16)" E, copied into "Implementation (M6-SH4)"
   one class a line with "re-measured: yes / moved to ... / unchanged" beside each, Stress and Soak pin
   classes included, old values kept in "was" comments, docs/03's M5-5 table re-printed.
10. Every Stress class in the Producer's list file (path in the handoff's "Current session plan") is run on
    the final tree, and the report names any not run (rule 83). A pinned criterion row that stops ending
    moves to the nearest seed 1-8 that ends inside its bound, with a bug id; no bound is raised. If a map
    has no ending seed, revert the item that caused it and report (rule 45).
11. Which rows can move, said in the report per item (rule 43). My expectation, to be checked: A moves only
    matches in which a seat that has attacked loses every army building while it keeps a worker (the long
    Pale Hills rows, the tally's undecided rows, the four-seat rows); B moves no match (staged only); the
    four two-seat criterion rows that end before 28,000, the golden replay and every opening table do not
    move, and if one does the report says which item moved it and at which tick the two lines of play part.
12. **The data track's rows (rules 40 / 41 / 68), handed over by name.**
    (a) Cells only, as in M6-S16, because your pin move re-prints them: `Content/AiOpeningPairsReportTests`,
    `Content/HolyWarFirstWaveReportTests`, `Content/AiSpendingReportTests`,
    `Content/AiOpeningPairsVerdictTests`, `QA/Content/DR35ProsePinQaTests`, `QA/Content/TeblorOpeningQaTests`,
    `QA/Content/D21OpeningsQaTests`, `QA/Content/D20PinQaTests`, `QA/Content/AiHouseRuleReportTests`, and the
    cells they read on `docs/factions/malazan.md`, `whirlwind.md`, `teblor.md` (cells only, no prose).
    (b) **Run each of these on the final tree; do not re-print their tables:**
    `Content/D38ShippedOrdersReportTests`, `QA/Content/D38ShippedOrdersQaStressTests`,
    `QA/Content/D42OffBarQaStressTests`, `Content/D42CadreRushRuleReportTests`,
    `QA/Content/D42RuleNextSeedsQaStressTests`, `QA/Content/D40PagesQaTests`, `QA/Content/D42QaTests`,
    `QA/Content/DH6ThresholdQaTests`. A row that is red on your final tree is skipped in the repo's `Skip =
    "BUG-...: re-measured by the data track"` form with a new id and listed in the report with its old and
    new figures; a green row is left alone. **Two results are findings by themselves:** the Teblor Normal
    row's second Longhouse under its bar (it stands at 19 against 18), and the "Fast Age II" rule's pick
    moving off 16.
    With the gate, my rehearsal's default loop had **no red row** (11,431 / 0 / 19; the Stress rows of (b) were not rehearsed); so "the default loop green" in criterion
    14 is asked with these rows handled as (a) / (b) say, and any other red row is yours to explain.
13. The view's scene loop (`powershell -File tools/qa/scene-loop.ps1`, 143 scenes on the base) is run once on
    the final branch. A scene red only because a staged AI seat now does what this task makes it do is
    yours for a staging-only edit, named in the report, **unless** it shows a Catapult or a Ram or is one of
    `RigidModelTest`, `TiltEaseTest`, `QaM6V33Test`, `QaM6V34Test`, `QaM6VH11Test`, `ModelViewTest` (the view
    track edits those this session: report the row instead). No other file under `game/**` changes. Scenes
    that fail on time under load and pass alone are listed in the handoff's watch-outs.
14. No byte under `game/data/**` changes; the golden replay's body and header are unchanged (say so, or say
    why not). `dotnet build RtsGame.sln --no-incremental` 0 errors / 0 warnings after the last edit; the
    default loop, run as exactly `dotnet test sim/Rts.Sim.Tests --filter
    "Category!=Perf&Category!=Stress&Category!=Soak"` (never a bare `dotnet test sim/Rts.Sim.Tests`: rule
    86), green after the last edit with the skip list given by name (base: 11,431 passed / 0 failed / 19
    skipped of 11,450); `powershell -File tools/qa/smoke.ps1` prints PASS.

**Design references.** docs/01 2026-11-29 (b) (1)-(3), 2026-11-28 (e) (1) (Q1, Q2, Q4, Q5), 2026-11-29 (a)
(1), (3); docs/02 "AI opponent", "Maps"; docs/03 "Implementation (M6-S16)" (A, C, D, E and the questions),
"Implementation (M5-4g)" (the reserve), "Implementation (M7-8)" (`noReserve` / `throughReserve`),
"Implementation (M8-5)" / "(M8-6)" (the pins of F); BUG-1933, 1970, 1958, 1973, 1972 (files under
`studio/bugs/`).

**Tests required.** As the criteria name: unit tests per item that fail first, the guards, a determinism
twin and a save round trip for A and B, the 0-byte rows, the re-stated oracle and pins, the re-measured pins.

**Constraints.** The AI reads the world only through its own view and sends commands (no `World` read from
`Ai/`); no allocation in per-think code; no Dictionary / HashSet order; no wall clock; no stat in C#; docs
in the same commit as behaviour (docs/02 "AI opponent" gains A's rule in plain words; docs/03 gains
"Implementation (M6-SH4)" with your questions for the Producer, the per-item table and the rule 71 list:
rules 67 / 80). Record the PID of every `dotnet test` / Godot you start, end only those, and never change
the priority or affinity of a process you did not start (rules 52 / 69). Write only inside your worktree or
your own scratch folders, new and named `m6sh4-...`, by absolute path (rules 63 / 87). Run the full default
loop after your last edit or say in the first lines that you did not (rule 62); a loop that runs past an
hour: check what it is running (rule 86). Bug ids 1974-1979 then 1995-2009. You cannot write `studio/**`:
bug-file updates come as a patch made with `git diff` paths relative to the repo root, in your scratch
folder.

**QA focus (full).** (1) **Does A ever fire where it should not?** A healthy seat: three shipped matches
tick for tick against the base until the first tick a seat meets A's "when" (criterion 2), and a seat whose
`WavesStarted` is 0 and whose Barracks is razed by an early rush (plays as the base: the known gap, measure
how often it happens on seeds 1-8 of the three maps). (2) **Can A hold a match open or starve a seat?** The
named step can never be paid (no wood node known: the no-node guard; no site anywhere: `PlaceableButForCost`;
its `requires` unmet); the seat at its population cap with the house held back; the hall razed while the
reserve stands (who wins: the hall, as decided); two army-building steps due; the named step pending and
refused; a seat with one worker that dies; a Teblor seat whose list carries `throughReserve` /
`buildOrders` per difficulty (Easy, Normal and Hard each); a save in another process between naming and
paying. A match that ended on the base and no longer ends is S2. (3) **The economy's house and the far
expansion under the forced reserve:** which Builds are still sent, in a trace of your own. (4) **B from both
sides:** a site that is slow, not stuck (hit points rising between joins); a site that becomes reachable
again; the reserve's `ReserveFillable` on the same shapes. (5) The re-stated oracle (C): does it now count
the seats BUG-1933 is about, on the base (it must find them) and on the final tree. (6) The rule 71 list
against the grep file: a Stress class that seats an AI and was not run. (7) The handed content rows: was
each run, is every skipped row red for the reason named, was any green row skipped, were the two "findings
by themselves" looked at. (8) F on a copy that carries a Shadow-shaped faction made by your own hand, not the
developer's helper. (9) G: run the class 50 times; AI think cost and allocation. (10) Apply your track's
developer's bug-file patch (rule 85). Suites: the default loop with Stress on the commit that holds your
files, then Perf alone (rule 42); after a tests-only fix round the touched classes and the default loop only
(rule 72); end with `dotnet build RtsGame.sln --no-incremental` (rule 65).

### View track: M6-V35, the machines move: the Catapult's arm throws, the stone leaves the bucket, a dead machine leaves a wreck (feature, QA standard)

**Goal.** The two siege machines are models that stand frozen: the Catapult's stone appears in the air beside
a still arm, and a destroyed machine leaves the same coloured disc a soldier does. Make the Catapult's arm
swing with each shot, start the stone at the bucket, and leave a wreck where a machine dies (docs/01
2026-11-28 (c) (2) and 2026-11-29 (b) (4)). View only: the rules, the data and the sim are not touched.

**Scope, in this order.**
- **First, three small items from M6-VH11:**
  (a) docs/04 "Unit models" (M6-VH11): "no part sinks more than 0.10 m" becomes what was measured: at rest,
  on the (S) grid; off the grid up to 0.27 m at a ramp's foot (BUG-1982) and up to 0.33 m for up to 0.18 s
  while the eased tilt catches up (BUG-1981).
  (b) `game/tests/QaM6VH11Test` runs about 6 minutes against the scene loop's 600 s limit: it runs under 3
  minutes alone with its long sweeps behind a command-line flag (name the flag in docs/04 and in the scene's
  header); no row is deleted, and the full sweep still passes with the flag.
  (c) BUG-1981 **only if** its cure stays a few lines (QA's idea: lift the eased plane clear of the contact
  corners each frame) and criterion 9's rows hold; else leave it and say so.
- **A. The arm.** The Catapult's throwing arm, with its bucket and the stone lying in it, becomes a second
  node of the same model file (`tools/asset-manifest.json` `rigidModels`, `tools/art/build_building.py
  --unit`: a way to mark kit parts as a named moving part with its pivot; still one material, one atlas, one
  file). The view swings it: forward to the stop beam over the attack's windup, back to rest over the
  cooldown, timed from the sim's own ticks as the Sapper's throw is (`UnitViews`, `WindupTicks` /
  `CooldownTicks`), so it follows the game speed, stands still while paused and shows the same pose for the
  same tick live, after a load and in a replay.
- **B. The stone.** The drawn shot starts at the bucket's drawn place at the tick of release, on flat ground
  and on a tilted machine, at any facing. The stone lying in the bucket is hidden from the release until the
  arm is back at rest.
- **C. The wreck.** A machine (a type drawn from `rigidModels`) that dies leaves, instead of the corpse disc
  and for the same time, its own model: darkened, tipped 15 to 20 degrees, its arm hidden, resting on the
  ground it died on, in its owner's colour, under the fog exactly as a corpse marker is (not drawn on
  unexplored ground; remembered as markers are). With `--placeholder-art` (capsules) the disc stays.
- **D. Optional, only if A-C are done and green:** the Ram's log swings forward on its ropes over its windup
  and back over its cooldown, by the same mechanism. If not done, say so; it is the next machine item.

**Out of scope:** turning wheels; the figures (skinned models) and their clips; BUG-1982, BUG-1980,
BUG-1971, BUG-1951, BUG-1910; the mounted units and the War-dog; any file under `sim/**` (if you need a
value the view cannot read today, write it under "Questions for the Producer" in docs/04 and stop that
item: no `ViewApi` change is expected); any file under `game/data/**`; the machines' shape, size and colours
at rest; the contact points and the tilt rule (`UnitModels.Contacts`, `GroundPlane`, `EaseTilt`) except
item (c).

**Acceptance criteria.**
1. (a), (b), (c) as their lines say. `QaM6VH11Test` alone: under 180 s without the flag (print the time).
2. At rest the Catapult is drawn as on the base: same triangle count within 2 %, same bounds within 1 cm,
   `UnitModels.Contacts` and `Overhang` for both machines equal to the base's values (print them), and a
   20 m screenshot of an idle Catapult differs from the base's in fewer than 0.5 % of the machine's pixels.
   A re-run of `tools/import-assets.ps1` is byte-identical and `-CheckOnly` passes.
3. A scene (`game/tests/`, new) drives a Catapult through three shots at speed 1, 2 and 0.5 and reads the
   arm's angle every frame: at rest before the windup; at the stop beam (within 3 degrees) at the release
   tick; back at rest (within 1 degree) before the next windup begins; never beyond either end; no jump of
   more than 25 degrees between two frames at 60 fps and speed 1 (the 0.4 s windup is a fast swing: say the
   figure you measure). While the tree is paused the angle does not change.
4. The pose is a function of the sim's state: the same scene saved in mid-windup and in mid-return and
   loaded shows the arm within 2 degrees of where it was at the same tick, and a replay of the scene shows
   the same angle at the same tick as the live run (rule 79: both are in a save today, `WindupTicks` and
   `CooldownTicks`; say so if you find otherwise and stop the item).
5. The shot's first drawn point is within 0.15 m of the bucket's drawn centre at the release, measured on
   flat ground, on every ramp of the seed-1 map at four facings, **and on 2,000 seeded random placements and
   facings on and beside ramps, read while the tilt is still easing after a move as well as at rest** (rule
   88); the stone in the bucket is not visible in any frame in which a shot from that machine is in the air
   within 1 m of the bucket.
6. A Catapult that has never attacked, one whose target died mid-windup, one given Stop mid-windup, one that
   dies mid-swing and one that leaves and re-enters sight mid-swing: the arm never sticks away from rest for
   longer than one cooldown, and a unit slot reused by another machine starts at rest (no pose carried
   over).
7. The wreck: a dying Catapult and a dying Ram each leave one for the corpse marker's time and it is gone
   after; tipped 15 to 20 degrees; no arm on the Catapult's; darker than the live model by the marker shade;
   the owner's colour visible; not drawn on unexplored ground and remembered as a corpse marker is under
   the fog; on a ramp it rests on the slope (no part more than 0.15 m under the ground at rest on the (S)
   grid, and on 2,000 seeded random placements: report the worst); 40 machines dying in one tick all leave
   wrecks or, if the pool is smaller, the count shown equals the pool and none is drawn twice; a soldier's
   corpse disc is unchanged (pixel-equal scene row); with `--placeholder-art` a machine leaves the disc.
8. No allocation per frame in the steady state with 40 Catapults firing (the view's existing per-frame
   allocation check, extended; name the row), and none per death beyond the pool.
9. If (c) was done: BUG-1981's row (the Ram's dip while the tilt eases) is under 0.15 m on QA's driven
   frames, the 1.2 degrees a frame bound still holds, and frame time is unchanged.
10. **Frame time, on a quiet window (rules 61 / 77):** the 400- and 1,000-figure benches and a new row, 40
    Catapults firing beside 400 figures, base against head, ABBA, alone: head within 0.3 ms of the base on
    400 figures and within 0.5 ms on 1,000; the firing row is reported with the capsule figure from the same
    window. If another track's suite is running, say so and report base-against-head only.
11. Pictures (definition of done 3), looked at before you report, at zoom 20 m and at the normal zoom, in
    two team colours: the arm at rest, mid-swing, at release with the stone just out of the bucket, on a
    ramp, the Catapult's wreck and the Ram's wreck, a wreck under fog. Put them in a scratch folder
    `m6v35-shots` and name it in the report (the Producer copies them for the owner).
12. docs/04 "Unit models" gains the as-built section (the manifest's new field, how the arm is timed, the
    wreck, your questions for the Producer with a recommendation each: rule 67), and the licensing log needs
    no row (studio-made).
13. The scene loop (`powershell -File tools/qa/scene-loop.ps1`; 143 scenes on the base plus yours) is green,
    the rows that fail on time under load named and rerun alone; `dotnet build RtsGame.sln
    --no-incremental` 0 errors / 0 warnings; the default loop, run as exactly `dotnet test sim/Rts.Sim.Tests
    --filter "Category!=Perf&Category!=Stress&Category!=Soak"` (never a bare `dotnet test
    sim/Rts.Sim.Tests`: rule 86), green (base: 11,431 passed / 0 failed / 19 skipped of 11,450; if the one
    red row is `M6S15QaTests.AnAiThink_OnTheNewPaths_AllocatesNothing("spend")`, rerun it alone: BUG-1973,
    the sim's this session); `powershell -File tools/qa/smoke.ps1` prints PASS.

**Design references.** docs/01 2026-11-28 (c) (2), 2026-11-29 (a) (2), 2026-11-29 (b) (4); docs/04 "Unit
models" (M6-V33: the Catapult's parts and its three questions; M6-V34; M6-VH11), "Import process";
`game/data/factions/malazan/units.json` `malazan_catapult` (windup 0.4 s, cooldown 5.0 s, projectile
`catapult_stone`), `whirlwind/units.json` `whirlwind_battering_ram` (0.3 s / 3.0 s); `game/scripts/UnitViews.cs`
(the one-shot gesture's timing), `ProjectileViews.cs`, `CombatViews.cs` (the marker pool); BUG-1981.

**Tests required.** New scenes for the arm (criteria 3, 4, 6), the stone (5) and the wreck (7); the
allocation row (8); the bench row (10). Existing scenes stay green; a scene that pinned the Catapult's node
tree or a machine's corpse disc is adapted and named in the report, never deleted.

**Constraints.** Views hold no gameplay state: the arm's pose and the wreck are read from sim snapshots and
events, nothing the sim reads back. No physics body. No player-facing text. Your files: `game/**` except
`game/data/**`, `tools/asset-manifest.json`, `tools/import-assets.ps1`, `tools/art/**`, `tools/qa/` scripts
of your own, docs/04; nothing under `sim/**`. The import needs Blender 5.2 (on this PC); the machines need no
file from `asset-sources/`. A new binary type needs `.gitattributes` first (none is expected). Write only
inside your worktree or your own scratch folders, new and named `m6v35-...`, by absolute path; never change
directory into the owner's main checkout (rule 87). Record the PID of every Godot, Blender and `dotnet test`
you start and end only those (rules 52 / 69). Run the scene loop and the default loop after your last edit
or say in the first lines that you did not (rule 62). The sim track runs Stress for hours this session: a
Godot `--import` can hang under load (rerun it), and timing rows count only alone. Bug ids 1983-1989 then
2010-2014. You cannot write `studio/**`: bug-file updates come as a patch made with `git diff` paths relative
to the repo root, in your scratch folder.

**QA focus (standard).** (1) **The arm out of step with the rules:** speed changes mid-swing (0.5, 1, 2, 4),
pause and step, a save and load at every tick of one shot cycle, a replay scrubbed past a shot, a Catapult
retargeting mid-windup, attacked units dying, a machine carried by a teleport on test data mid-swing, 40
machines with staggered cooldowns; does the release frame always have the arm at the beam. (2) **The stone's
start** on your own seeded random placements (not the developer's seed), while the tilt eases, at the
camera's lowest and highest zoom: the largest gap between bucket and shot. (3) **The wreck:** under fog from
the enemy's side (does a wreck reveal a machine the player never saw), on ramps and beside cliffs, many at
once past the pool, a wreck and a live machine of a reused slot, the wreck's time against the disc's, a
match saved with wrecks on the ground and loaded (what a save keeps of markers today is the measure, not
more). (4) At-rest sameness: the base's and the head's screenshots of both machines, and the import run
twice. (5) Frame time and allocation, **run after the other tracks' suites have ended if you can** (rule
77); say what else was running. (6) `QaM6VH11Test` with and without the flag. (7) Apply your track's
developer's bug-file patch (rule 85). Suites: the default loop, the scene loop, the build `--no-incremental`
on the commit that holds your files (rule 65); no Stress run unless you touch a Stress row.

### Data track: D43, bring the Shadow page and the content checks in step with the last Shadow rules as built (feature, QA light; measures nothing, no game data changes)

**Goal.** The sim finished the Shadow's rules on test data last session (M8-6: the summoned kind of unit,
spells that need research, the computer player's summon, shots that miss a teleported unit). The Shadow page
still describes three of them as gaps and one as "decided, not built", and several content checks would go
red the day a roster with a Wraith lands. Make the page say what was built and make the checks ready, so the
next data task can write `game/data/factions/shadow/**` against a page and checks that are already right.

**Scope.**
- **A. `docs/factions/shadow.md`:**
  - "Summoned unit": the Wraith's row as it will be written (docs/03 "For the data track (M8-6)":
    `"slot": "summoned"`, no `trainedAt`, `cost`, `pop`, `trainTime`, `requires` or `maxAlive`), and what
    the rules give it (worth 0 to the computer player, never trained, left out of the draw rule's "can
    still train", not counted in the counter memory).
  - "Abilities": the Summon Wraiths row's Effect cell rewritten so `AbilityContentTests` passes it ("Spawn:
    ...", "own units", "No effect on buildings": docs/01 2026-11-28 (e) (3)), its notes with `requires`
    `["shadow_wraith_binding"]` as built (a start rule: a cast under way finishes), and "Faction upgrade" /
    "Techs" in step.
  - "Schema gaps": G6, G7, G8 marked built with one line each of what was built (G8: the computer player
    casts a spawn-only summon when `ai.castMinTargets` enemies it sees stand within the caster type's data
    sight, on Easy, Normal and Hard); G12's row and the AI section say "skips a teleport ability (M8-5's
    guard)" until G12's rule exists; the count sentence ("G1-G5 exist ...") brought up to date; G9-G13
    and G14 stay open, unchanged.
  - "Shadow-step as built": "Decided, not built: shots in flight miss" becomes built (M8-6 D: an aimed shot
    in flight at a carried unit keeps its course and misses; a unit left behind is still hit), and BUG-1965's
    three wording gaps (the others aim at the cast point plus their offset when the caster snaps; the map's
    border cells and closed pockets among the blocked spots; item 3 is the G12 line above).
  - The older "Questions for the Producer" sections stay as dated records; add a new one for this task
    (rule 67), each question with a recommendation.
- **B. Pins:** `Content/ShadowStepPagePinTests.TheRuleAsBuilt_*` re-pinned to the new wording; a new
  load-and-compare row: a data copy that carries the Wraith's row and Summon Wraiths with `requires`, written
  from the page's numbers, loads, and every number in the page's Wraith row and Summon Wraiths row equals the
  loaded definition (hp 40, armor 0, light, attack 8 magic, cooldown 1.5, melee, speed 4.5, sight 12,
  lifetime 20 s, count 3, cast 1.0 s, cooldown 50 s).
- **C. The content rows made ready for a summoned row** (docs/03 "Implementation (M8-6)", the "Content
  tests" line): `Content/UnitContentTests.A_*` (seven template units plus any summoned rows),
  `Content/PagePinReadinessTests`, `Content/BuildingContentTests.E_*`,
  `QA/Content/UnitRosterQaTests.EveryUnit_TrainsAt*` leave a summoned-slot unit out
  (`UnitDef.IsSummonedSlot`) where the check is about training, and `QA/Content/DR38ShadowPageQaTests.SummonWraithsRow_*`
  look the ability up before they forge one (rule 58). **Proven on a forged copy:** each named class is
  green on the shipped data and on a copy that carries a fourth, Shadow-shaped faction with the Wraith's row,
  Summon Wraiths with `requires` and the Wraith-binding tech (rule 55: the copy uses the summoned row, the
  spawn that names it and `requires`); say which helper builds the copy (a new one under `Content/` or
  `Content/Fixtures/`; you may read, not edit, the sim's `Abilities/SummonedSlotScenes`).

**Out of scope:** every byte under `game/data/**` (the roster is the next data task; the data hash does not
move); `docs/factions/teblor.md`, `malazan.md`, `whirlwind.md` and every content class that reads them (the
sim track re-prints cells there this session: BUG-1966 moves to the data track's next task, docs/01
2026-11-29 (b) (5)); these classes, which the sim track is handed this session: `Content/AiOpeningPairsReportTests`,
`HolyWarFirstWaveReportTests`, `AiSpendingReportTests`, `AiOpeningPairsVerdictTests`,
`D38ShippedOrdersReportTests`, `D42CadreRushRuleReportTests`, `QA/Content/DR35ProsePinQaTests`,
`TeblorOpeningQaTests`, `D21OpeningsQaTests`, `D20PinQaTests`, `AiHouseRuleReportTests`,
`D38ShippedOrdersQaStressTests`, `D42OffBarQaStressTests`, `D42RuleNextSeedsQaStressTests`, `D40PagesQaTests`,
`D42QaTests`, `DH6ThresholdQaTests`; any measurement of a match (no report class that plays AI matches is
run or edited: rule 41); C# outside `sim/Rts.Sim.Tests/Content/` and `sim/Rts.Sim.Tests/QA/Content/`;
docs/03; the Shadow's `ai.json` design (G9-G13); new names or numbers for any Shadow unit (the page's
"Owner review" table is the owner's to answer).

**Acceptance criteria.**
1. A: every sentence of shadow.md about G6, G7, G8, G12 and the shots agrees with docs/03 "Implementation
   (M8-6)" and "(M8-5)" and with the code it names; no current (undated) sentence on the page still says a
   built rule is missing ("has no row yet", "never cast", "Decided, not built", "know no teleport"): a grep
   row in a content test pins that these four phrases are gone from the undated sections.
2. B: `ShadowStepPagePinTests` green; the load-and-compare row exists, is red when any one of the listed
   numbers is changed on the page copy (show it for three of them) and green on the page as written.
3. C: each named class green on the shipped data and on the forged copy; on the copy, at least one row of
   each class is shown to have been red before your edit (run the base's class on the copy and list the red
   rows: they should be BUG-1972's content-side twins).
4. The page's Summon Wraiths row passes `AbilityContentTests`' wording rules on a copy that carries the
   ability (the row QA's `DR38ShadowPageQaTests.SummonWraithsRow_PassesTheAbilityPin_*` runs), with no
   allowance added to the check.
5. No byte under `game/data/**` changes (`git diff --stat` on that path is empty) and the golden replay is
   untouched; no test pins the data hash or a save's bytes as a literal (rules 49 / 73).
6. If any player-facing name or description on the page changes (the Wraith's or Summon Wraiths'
   `displayName` / `description` in "Owner review"), the old and new text are quoted in a table at the end
   of the page's new section **and** in a scratch file `d43-owner-table.md` named in the report (rule 80);
   if none changes, the report says "no player-facing text changed".
7. `dotnet build RtsGame.sln --no-incremental` 0 errors / 0 warnings; the default loop, run as exactly
   `dotnet test sim/Rts.Sim.Tests --filter "Category!=Perf&Category!=Stress&Category!=Soak"` (never a bare
   `dotnet test sim/Rts.Sim.Tests`: rule 86), green (base: 11,431 passed / 0 failed / 19 skipped of 11,450;
   if the one red row is `M6S15QaTests.AnAiThink_OnTheNewPaths_AllocatesNothing("spend")`, rerun it alone:
   BUG-1973, the sim's this session). `game/` is not changed, so no smoke run is needed.

**Design references.** `docs/factions/shadow.md` (whole; "Summoned unit", "Abilities", "Schema gaps (D-R38)",
"Shadow-step as built", "Questions for the Producer (D41)"); docs/02 "Factions" template and "Abilities";
docs/03 "Implementation (M8-6)" with "For the data track (M8-6)", "Implementation (M8-5)" with "For the data
track (M8-5)"; docs/01 2026-11-28 (c) (1) Q4, 2026-11-28 (e) (3), 2026-11-28 (f) (1), 2026-11-29 (a) (1);
BUG-1965, BUG-1972 (the sim-side pattern for C). The Wraith's numbers must match shadow.md's "Summoned unit"
table and docs/03's row exactly.

**Tests required.** The re-pinned page pins, the load-and-compare row, the four-phrase row, the forged-copy
runs of C's classes.

**Constraints.** Player-facing text lives in data, and none is added here. No C# outside the two content
test folders. Write only inside your worktree or your own scratch folders, new and named `d43-...`, by
absolute path (rules 63 / 87). Record the PID of every `dotnet test` you start and end only those (rules 52
/ 69). Run the full default loop after your last edit or say in the first lines that you did not (rule 62).
Bug ids 1968-1969 then 1990-1994. You cannot write `studio/**`: bug-file updates (BUG-1965 to fixed) come as
a patch made with `git diff` paths relative to the repo root, in your scratch folder.

**QA focus (light).** (1) Read the page against the code, not against docs/03: `AbilitySystem.CanUse` /
`IsUnlocked` for `requires`, `AbilityManager.Target` for the summon's count and reach,
`ProjectileSystem.LoseMovedVictims` for the shots, `DataLoader` for the six refused fields; one wrong
sentence is S3. (2) The forged copy by your own hand (a second summoned row, a Wraith with one forbidden
field, a faction with no summoned row): do C's classes say the right thing on each. (3) The load-and-compare
row: change each number on a page copy once; a number the row does not notice is a finding. (4) Did any
handed-away class or page change (`git diff --stat` against the out-of-scope list). (5) Apply your track's
developer's bug-file patch (rule 85). Suites (rule 53): the task's classes by filter and the default loop
by its exact command, never the full suite; end with `dotnet build RtsGame.sln --no-incremental` (rule 65).

## Where things stand

- **`main` after this session = sim 8a04af2f + view c5a14777 + data 8c8fd784** (plus this ACCEPT's studio and
  docs files).
- **The data hash moved once: 3BB926FD74795B9E -> 4A5DDEA4C39B9623** (D42, `teblor/ai.json`; the golden
  header regenerated, reason in the `GatherWedgeQaTests` comment). Save format **11**, unchanged. Older saves
  and recordings stop loading once. No sim pin moved; the data track re-pinned
  `QA/Content/TeblorOpeningQaTests` (defeat 21129 -> 22769, with a "was").
- **The sim after M8-6** (docs/03 "Implementation (M8-6)"): `"slot": "summoned"` (`UnitDef.SummonedSlot` = 7,
  outside the enum; six training fields refused; must be named by an own-faction `spawn`; never in an AI
  train step, a composition or an `exceptSlots` list; Train refuses it as `NotTrainedHere`; not counted in
  the counter memory; left out of the draw rule's "can still train"); ability `requires`
  (`AbilitySystem.CanUse` / `IsUnlocked`, public `World.IsAbilityUnlocked(player, abilityId)`,
  `PlayerView.IsAbilityUnlocked`; a start rule only; hashed only when present); `AbilityManager.Target`: a
  radius-0 summon counts seen enemies within the caster type's data sight; `ProjectileSystem.LoseMovedVictims`
  (a moved victim's handle gets generation 0; no saved field). No shipped data uses any of it.
- **The view after M6-VH11** (docs/04 "Unit models", M6-VH11): `UnitModels.Contacts` / `Overhang` (from the
  mesh, per type), `UnitViews.GroundPlane` with `CrestShare` 0.5 and the overhang clearance, capped at
  `SteepestGround`, level at once beyond `RampDistance`; `EaseTilt` (72 degrees and 2 m a second of game
  time; snaps on a unit's first shown frame); `tools/import-assets.ps1 -CheckOnly`;
  `tools/art/test-import-check.ps1`. Measured: 1.200 degrees a frame at most (60 fps, speed 1); (S) sink
  0.048 m Catapult / 0.092 m Ram; float 0.098 / 0.114 m. Open: BUG-1981, BUG-1982 (S3), BUG-1980 (S4).
- **The data track after D42:** `teblor/ai.json` Normal = Nc (expand 525 s, Breakers Hall and Shamans'
  Circle 570 s, Carver 630 s), Easy = EH12 (second Hut at 12 pop), Hard = HST9H (Stables 540 s, second Hut at
  12 pop). Full rows (defeated / 2nd Longhouse / Shaman / Breaker / Rider / War-dog / Anointing): Easy 0 / 0 /
  35 / 30 / 33 / 47 / 28; Normal 7 / 19 / 22 / 19 / 37 / 42 / 19; Hard 5 / 21 / 27 / 39 / 44 / 49 / 33.
  `Content/CadreRushRule` computes the wave-size rule's pick from malazan.md's tables (16).
- **Requests:** 56: G1-G8 built; G9-G13 (the Shadow computer player) and G14 open. 60 open (with the next
  save-format step, with BUG-1490).
- **Producer rulings at this ACCEPT:** docs/01 2026-11-29 (a). The brief's "each of A, B, C, D is its own
  commit" was not met and cannot be (the conductor makes one implement commit a task): not asked again.
- **Not verified by the Producer (said plainly):** the frame-time bench was not run a third time (the
  developer's quiet ABBA and QA's loaded ABBA agree inside the bounds); the scene loop was not rerun on the
  merged tree; D42's 129-candidate search was not replayed (QA replayed the shipped and base rows through
  its own loops).
- **Scratch folders left** (the owner's housekeeping list): in this session's scratchpad `prod2357-plan`,
  `prod2357-d42`, `prod2357-accept`, `m86-*`, `m6vh11-*`, `d42-*`, `d42qa-*`. The stray empty
  `C:\Dev\rtsGameProject\ModelShots.cs` and the file named with a yellow-circle emoji are still untracked in
  the owner's main checkout, whose local `main` is far behind `origin/main` (a `git pull` there is the
  owner's).
- **Usage at the ACCEPT:** 19 % of the week (stop at 95 %).

## Standing rules (1-89)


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


## Watch-outs (all tracks)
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
See "Current session plan (2026-11-29-0917)" near the top of this file: the brief is there in full.

### Where we are
M8-6 accepted (1 fix round, tests and docs only): Request 56 G6-G8 and BUG-1936 on test data; no shipped
match, pin, hash, save format or golden moved. Counter **4 / 4: the next sim session is the clean-up
(M6-SH4).** Open sim debt that changes AI play or match ends: BUG-1933 (S3, cure decided), BUG-1970 (S4),
BUG-1930 (S3, needs a design), BUG-1931 (S4), BUG-1894 (S4); that does not: BUG-1958 (S4), BUG-1490, Request
60, BUG-1149's strict row, the two M8-5 "none ships" pins.

### Next task candidates
1. **M6-SH4, the clean-up (due; hardening, QA full, a pin move, 20 bug ids):** (a) **BUG-1933's cure** as
   decided (docs/01 2026-11-28 (e) (1); about 15 lines in `BuildOrderExecutor.Run` plus a census count; no
   saved field); measure on `Stress/TallyHardSeatStallTraceTests` and the tally (rule 85: read the trace's
   `may reserve` and Build lines first, docs/03 "Implementation (M6-S16)" D); (b) BUG-1970; (c)
   `SittingSeatOracleQaStressTests` re-stated; (d) one row for a hunting seat with a base interrupted by
   sightings outside its radius; (e) BUG-1958 (default: re-word docs/02 as a mean slope); (f) **the two M8-5
   pins re-stated to tolerate a shipped teleport / still-stealth** (`Data/TeleportLoaderTests.TheTestTeleports_Load_AndNoneShips`,
   the pin in `Vision/StealthTests`; BUG-1972's pattern: read `TestSim.TwoFactionData`, plus a shape check
   over all shipped data), rehearsed on a copy that carries a teleport ability (rule 58); (g) **BUG-1973** (the flaky 0-byte "spend" row: an unmeasured twin run first, the first allocating tick printed, as BUG-0914). Measured apart
   (rule 70); the conductor makes one implement commit, so "each item its own commit" is not asked again.
   **The content rows this task can move (rules 41 / 68), handed over by name:** D42's tables
   (`Content/D38ShippedOrdersReportTests`, `QA/Content/D38ShippedOrdersQaStressTests`, `QA/Content/D42OffBarQaStressTests`,
   Stress, by name: the Teblor Normal row's second Longhouse stands 1 seat over its bar),
   `Content/D42CadreRushRuleReportTests` and `QA/Content/D42RuleNextSeedsQaStressTests` (the rule's tables:
   if the pick moves off 16 that is a finding, BUG-1851 reopens), plus rule 68's seven classes. The data
   track does page work only in that session (no measurement beside a pin move: rule 41).
2. The save riders (BUG-1490, Request 60): one format step, rules 50 / 82.
3. BUG-1930 / 1931 (a short design first). BUG-1894 with the "can produce" question (rule 84). "Press the
   attack while the draw clock runs" (needs a design). Then Request 56 G9-G13 (the Shadow computer player)
   once the roster is on `main`.

### Watch-outs
- **`UnitDef.Slot` can be 7 (`UnitDef.SummonedSlot`), outside the `UnitSlot` enum.** Every table indexed by
  slot is seven wide: guard an index (`(uint)slot < Blackboard.SlotCount`) or rely on a loader refusal (a
  composition may not name a summoned type, so `ProductionManager`'s `CounterShare[(int)def.Slot]` is safe).
  A new reader of a slot as an index or a bit must do the same.
- **A shot's victim handle with generation 0 (`ProjectileSystem.LostVictimGeneration`) is "lost to a
  teleport":** never alive, saved and hashed as any handle.
- A summoned-slot unit has cost 0, pop 0, `TrainedAtTypeId` -1 and is worth 0 in the AI's worth sums; the
  draw rule's "can still train" list leaves it out; `SimConfig.ProjectileSlots` counts a ranged one as the
  smallest pop.
- A hunting AI seat ignores an enemy soldier within `ai.defendRadius` (48 m) of its hall as a sighting; a
  seat with no finished drop-off and no drop-off site is "never payable" / starved (M6-S16).
- `Stress/SittingSeatOracleQaStressTests` counts winners at the population cap until re-stated. The
  Soak-tagged and trace classes run by name only.
- `World.Neighbors` and `FlowFieldCache.BuildScratch` are borrowed at a summon's and a teleport's resolve
  (phase 6); the teleport now also walks the shots in flight there.

## View track

### Current session plan
See "Current session plan (2026-11-29-0917)" near the top of this file: the brief is there in full.

### Where we are
M6-VH11 accepted (the clean-up, 0 fix rounds): the eased tilt, contact points from the mesh, the crest's
share, the overhang clearance, BUG-1952 / 1953, the import self-check. Counter **0 / 4**. 17 of 21 unit types
are models. **142 scenes** (141 + `TiltEaseTest`) plus QA's `QaM6VH11Test` = 143 in the loop. Quiet bench
(developer, ABBA, base / head ms): 400 figures 6.47 / 6.40, 40 on ramps 6.46 / 6.40, 40 on flat 6.49 / 6.42,
1,000 figures 16.46 / 16.46. E's two optional items were not done (the building scenes' (3) summary lines
count by file presence; `MalazanBuildingsTest` reads four literal type ids).

### Next task candidates
1. **The machines' motion (feature, QA standard; docs/01 2026-11-28 (c) (2)):** the Catapult's arm as a
   second node of the same file, swung by the view over the windup and back over the cooldown; the stone
   leaves from the bucket; a wreck marker for the corpse's time. The Ram's log may swing the same way.
   **First, small, in the same task:** (a) docs/04's "no part sinks more than 0.10 m" re-worded to what is
   measured (at rest on the (S) grid; BUG-1981 / 1982 named); (b) `QaM6VH11Test` takes about 6 minutes
   against the scene loop's 600 s timeout: split it or cut its sample so it runs under 3 minutes alone, with
   the long sweeps behind a flag; (c) BUG-1981 only if its cure stays a few lines (QA's idea: lift the eased
   plane clear of the contact corners each frame), else it waits for the clean-up with BUG-1982 and
   BUG-1980.
2. Owner-asked only: BUG-1951, BUG-1910, "corral: add a hide tent", "cairn: lighter stone", "catapult: ...",
   "ram: ...", "machines: ...".
3. Mounted units and the War-dog once the owner's packs are on disk; the limit count on a button and the
   greyed ability button (`World.IsAbilityUnlocked`) with the Shadow roster; BUG-1971 when a scaled Shadow
   unit makes it visible; BUG-1790's three-sided half after Request 60.

### Watch-outs
- **A rigid model's drawn tilt is eased** (`UnitViews.EaseTilt`, 72 degrees and 2 m a second of game time):
  a scene that reads `ShownTilt` right after a move reads a tilt on its way; call `Sync` with delta 0 (no
  frame time) or wait until it settles to read the rule's plane (`UnitViews.RulePlane`). It snaps on the
  first shown frame of a unit generation. The footprint is the contact rectangle (`UnitModels.Contacts`),
  not the mesh bounds.
- The rule's plane pops more often than before (2,419 / 2,843 of 3.5 M 1 cm steps); only the drawn tilt is
  bounded (1.2 degrees a frame at 60 fps and speed 1; 2.4 at 30 fps or speed 2).
- `tools/qa/kit-errors-vh11.ps1` exits 1 on 2 of 13 cases (BUG-1980), in no gate.
- `BenchTest`, `QaV3Test`, `QaM6V28Test`, `QaM6VH9FixTest` and now `QaM6VH11Test` fail on wall clock or the
  600 s timeout under load and pass alone. A Godot `--import` can hang under load.
- A builder writes only inside its own worktree, by absolute path (rule 87).

## Data track

### Current session plan
See "Current session plan (2026-11-29-0917)" near the top of this file: the brief is there in full.

### Where we are
D42 accepted (0 fix rounds): the three Teblor plans ship (Normal Nc, Easy EH12, Hard HST9H), each full row
meets its bar; **data hash 4A5DDEA4C39B9623** (was 3BB926FD74795B9E), golden header regenerated. The "Fast
Age II" rule keeps 16 ("the threshold table" is Normal's: docs/01 2026-11-29 (a) (3)); BUG-1851, 1963,
1960-1962, 1964 closed. Counter **3 / 4** (one more feature session, then the clean-up D-H12). Open: BUG-1966
(S3, words), BUG-1967 (S3, the smaller Easy / Hard armies; no cure planned unless the owner adds an army
floor to the bar), BUG-1965 (S4), BUG-1856 (S4, kept).

### Next task candidates
1. **D43, the Shadow page after M8-6 (feature, QA light; no byte under `game/data/**`):** shadow.md G6 / G7 /
   G8 as built (docs/03 "For the data track (M8-6)": the Wraith's row with no training fields, Summon
   Wraiths with `requires`), the Summon Wraiths row rewritten and pinned by a load-and-compare row, the G12
   wording, "Decided, not built" for BUG-1936 becomes built (`Content/ShadowStepPagePinTests.TheRuleAsBuilt_*`
   re-pinned), BUG-1965; **BUG-1966** (teblor.md lines 443-444 and 482, the `AiContentTests` F summary); and
   **the content rows made ready for a summoned row** (docs/03's "Content tests" row: `UnitContentTests.A_*`,
   `PagePinReadinessTests`, `BuildingContentTests.E_*`, `QA/Content/UnitRosterQaTests.EveryUnit_TrainsAt*`
   filter `UnitDef.IsSummonedSlot`; `QA/Content/DR38ShadowPageQaTests.SummonWraithsRow_*` look the id up
   first), proven on a forged copy.
2. **The Shadow roster as data** (`game/data/factions/shadow/**`; a hash move; rules 54 / 55: the PLAN
   rehearses a copy with every hook: both stealth kinds, the first shot, the pack bonus, the limit, the
   teleport, the summoned row, `requires`). After the sim's M6-SH4 (the two M8-5 pins) and D43. The roster
   needs a simple `ai.json` (G9-G13, the ambush AI, come later).
3. D-H12, the data's clean-up, at 4 / 4.

### Watch-outs
- Owner review tweaks from the inbox come first, always ("cadre_rush: 16 / 18", "teblor bar: add an army
  floor", a step by name).
- **The next sim session changes how the computer player plays (BUG-1933's cure):** D42's rows are handed to
  the sim by name; no data measurement in that session (rule 41). If the Teblor Normal row falls under its
  bar there (2nd Longhouse 19 against 18), a bug reopens and the data track's task after is one lever.
- The hour-long Teblor report classes run by name (rule 53); every brief writes the default loop's exact
  command (rule 86).
- A test host crashed once in D41's QA (not reproduced). If it happens again, keep the blame dump and file it.
