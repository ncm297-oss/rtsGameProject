# Handoff: brief for the next session

Written by the Producer at the ACCEPT of session **2026-11-28-1607** (session 2 / 8 of 2026-11-28; 16:07 to
about 22:45). Sim **M6-S16** ACCEPT (feature, 0 fix rounds, QA full PASS with one S4), view **M6-V34** ACCEPT
(feature, 0, QA standard PASS with two S3), data **D41** ACCEPT (feature, 0, QA light PASS).
**M5 8 / 9 (criterion 6 owner-only), M6 5 / 10, M7 3 / 4, M8 0 / 3.** Counters: **sim 3 / 4, view 4 / 4 (its
clean-up is next), data 2 / 4**. Bug ids next session: **sim 1971-1979, view 1980-1989, data 1966-1969 then
1990-1994** (1938-1949 and 1959 unused). Open S1 / S2: none. The next session is **3 / 8 of 2026-11-28** (or
1 / 8 of the 29th).

**Next session in one line (proposal):** sim **M8-6** (Request 56 G6-G8 on test data with BUG-1936; feature,
QA full; no AI-play change on shipped data) · view **M6-VH11, the clean-up** (hardening, QA standard: the
bench alone, BUG-1956, BUG-1957, BUG-1952, BUG-1953, the import self-check) · data **D42** (the Teblor search
per difficulty, the "Fast Age II" rule on Normal and Hard, BUG-1964 item 1; feature, QA standard; the
session's one hash move). The session after: sim **M6-SH4** (its clean-up, due at 4 / 4: BUG-1933's cure as
decided in docs/01 2026-11-28 (e) (1), BUG-1970, BUG-1958, two test re-statements; a pin move, D42's tables
handed over as cells), view the Catapult's arm and the wreck, data shadow.md after M8-6.

**The default loop.** The Producer ran it on the **sim branch** (`b4c22500`): 11,293 passed / 0 failed / 19 skipped of 11,312 in 24 m 35 s (sim branch, the developer's 11,284 plus QA's 9). Expected on `main`
after the merge: the sim's rows plus the data track's 15 (12 + QA's 3), **11,308 passed / 0 failed / 19
skipped of 11,327** (the 19 skips: last session's 20 less QA's BUG-1935 row). **No merged clone was run this session**
(the three branches share no code file: the view changed no file under `sim/`, the data track one page and
two test files), so the first thing the PLAN does is the loop on `main`. Scene loop **141 of 141** (QA, view
branch; `RigidSlopeTest` and `QaM6V34Test` are new). Stress on the sim branch with QA's files: 1,137 / 0 / 8
of 1,145; Perf alone 217 / 0 / 3.

**At the PLAN, first:** (1) the inbox (waiting, none blocking: "ram ok", "catapult ok", "cadre_rush: 16 /
18", the building answers, "review: archive before <date>"; tweaks come before roadmap work); (2) the default
loop and smoke on `main`; (3) **the merge:** `studio/bugs/README.md` has rows BUG-1956, 1957 (view branch) and
1958, 1965, 1970 (sim branch) each once, BUG-1932, 1934, 1935, 1954, 1955 "fixed" once each, S3 37 / S4 37;
`studio/qa/coverage.md` by union; docs/03 carries both "Implementation (M6-S16)" and the view's M6-V34 lines;
(4) **M8-6 (rule 78):** read `ProjectileSystem.Track` and the summon's resolve before wording BUG-1936's and
G6's criteria; grep the shipped data for a summon ability (if one exists, G8 moves AI play and is a pin move:
then G8 leaves M8-6, because D42 measures this session: rule 41); **M8-6 ships no byte under `game/data/**`**
(D42 has the hash move); (5) **M6-VH11:** state BUG-1956 / 1957 as outcomes measured by QA's own rows
(`QaM6V34Test` (J): the largest tilt change over a 1 cm step; (S): the largest sink against the joined
ground), not as a method (rule 87); the bench is the task's first act, alone, ABBA against a base clone,
before the other tracks' suites start (rule 77), and its last act again; (6) **D42 (rules 51 / 68 / 75):**
a Teblor `ai.json` change moves the golden header and every sim-owned pin that seats a Teblor AI: hand the
sim's pin classes over by name (the list in docs/03 "Implementation (M6-S16)" E, the rows that seat a Teblor
side), name Easy, Normal and Hard in the scope, and write the default loop's exact command in every brief
(rule 86).

## Current session plan (2026-11-28-2357, session 3 / 8 of 2026-11-28; written at the PLAN)

**Sim GO, view GO, data GO.** Base `93e88b22`. Sim **M8-6** (feature, QA full; counter to 4 / 4, its
clean-up M6-SH4 is next), view **M6-VH11** (hardening, QA standard; counter back to 0), data **D42** (feature,
QA standard; counter to 3 / 4). Bug ids: **sim 1971-1979 then 1995-1999**, **view 1980-1989**, **data
1966-1969 then 1990-1994**. Decisions: docs/01, the 2026-11-28 (f) row; STATE "For your review", first entry.
**One hash move at most, the data track's** (only if a Teblor plan ships); the sim ships no byte under
`game/data/**` and no save-format step; the view changes no data. Inbox: no note under New. The Producer's
list of test files that seat an AI (rules 74 / 83), 328 files, 62 under `Stress/`:
`C:\Users\Nick\AppData\Local\Temp\claude\162c01fae57881b0\19308324-65dc-479a-93e1-b40171ed9e4e\scratchpad\prod2357-ai-match-grep.txt`
(remake it with `grep -rlE "MapMatch|AiDifficulty|AddAi|AiScenes|AiPlayer" sim/Rts.Sim.Tests --include=*.cs | sort`).

**The Producer's run at the PLAN** (scratch clone `prod2357-plan` of `93e88b22`, the first run of the merged
tree; left in this session's scratchpad): build `--no-incremental` 0 errors / 0 warnings; default loop
**11,308 passed / 0 failed / 19 skipped of 11,327 in 30 m 46 s (beside the D42 rehearsal's loop)**; smoke **PASS (after `git lfs pull` in the clone; the one known warning: four model files missing, the four capsule types)**. The bug index after the merge: BUG-1956, 1957, 1958, 1965, 1970 once
each, BUG-1932, 1934, 1935, 1954, 1955 "fixed" once each. Verified against the code: M6-S16's (A) and (C)
(`AiPlayer.cs` 448 / 868, `EconomyManager.cs` 118 / 124), the manifest's two `rigidModels`, the Ram's files.

**Read at the PLAN for M8-6 (rules 78 / 85).** No shipped ability is a summon, a teleport or has a
requirement (the shipped kinds: `targetGround` x 3, `selfAura` x 1; effects `applyStatus`, `damage`,
`createZone`), so G8 moves no shipped play and stays in M8-6. `AbilityManager.Target` counts enemies within
the ability's radius for a summon; the loader gives a spawn-only summon no radius, so it is never cast today.
`ProjectileSystem.Track` re-leads on the victim's `Velocity` alone; `Strike` returns before the splash for a
dead victim (the rule BUG-1936's cure copies). The slot tables are seven wide and saved
(`Blackboard.SlotCount`, `CTRM`). **Autocast does not exist** (the loader refuses `autocast: true`): the
brief names none. `AbilitySystem.CanUse` is the one cast door (a bool; no error value, so no `ui.json` text).

**D42 rehearsal (rules 54 / 68; scratch clone `prod2357-d42`: `93e88b22` with the Breaker step 30 s sooner in
all three Teblor lists):** default loop **181 red of 11,327**, sorted (rule 68): *sim-owned, handed to the data track by name (4):* the four
golden-header rows (`FactionOrderTests.TheShippedContentHash_IsTheGoldenHeaders`,
`QA/PackQaTests.TheShippedDataHash_IsTheGoldenHeaders`, `StillStealthLoaderTests.TheHash_*`,
`MaxAliveLoaderTests.TheHash_*`); *the data track's own (177):* `QA/Content/D38QaTests` 153,
`Content/D38ShippedOrdersTests` 11, `Content/TeblorRosterPinTests` 6, `Content/D37TeblorFixtureTests` 4,
`Content/TeblorOpeningFixtureTests` 1, `QA/Content/D33QaTests` 1, `Content/AiContentTests` 1; *other:* none.
Stress on the same copy, nine sim-owned classes that seat a Teblor AI (named in the data brief): **82 passed
/ 0 failed / 1 skipped in 23 m 14 s**; the four Frenzy report classes were not run. No sim pin class that
seats only the Malazan and the Whirlwind can move (rule 76). M8-6's new hash rows must read the golden's
header (its criterion 8), so they follow D42's regenerated header at the merge.

**Not rehearsed (said plainly, rule 80):** the view's bounds (1.5 degrees a frame, 0.20 m of sink) are aims
from QA's M6-V34 figures and a hand calculation (a crest's error scales with the distance between the points
the plane is fitted to: 0.41 m at the outline's 1.37 m half length, about 0.24 m at a 0.8 m half wheelbase,
half of that when shared); the view brief carries a fallback for the sink bound. The sim-owned Stress classes
that name the Teblor were run only as listed under the rehearsal.

The three briefs, in full (the same text the builders get):

### Sim track: M8-6, finish the Shadow's rules on test data: the summoned slot, ability requirements, the computer player's summon, and shots that miss a teleported unit (feature, QA full, no pin move)

**Goal.** Three schema gaps (Request 56 G6-G8, `docs/factions/shadow.md` "Schema gaps") and one latent bug
(BUG-1936) stand between the Shadow page and a roster in `game/data/`. Build all four as generic rules, proven
on test data only, so the data track can write the Wraith and Summon Wraiths next. Nothing in the shipped
game may change: no shipped ability is a summon, a teleport or names a requirement (checked at the PLAN: the
shipped ability kinds are `targetGround` x 3 and `selfAura` x 1, their effects `applyStatus`, `damage`,
`createZone`). Decisions: docs/01 2026-11-28 (f) (1) and (2), 2026-11-28 (c) (1) Q4.

**Scope.**
- **A. G6, `"slot": "summoned"` in `units.json`.** A unit row may carry it. Such a row is outside the
  one-per-slot rule (a faction holds exactly one unit in each of the seven template slots as today, plus any
  number of summoned rows). On it `trainedAt`, `cost`, `pop`, `trainTime`, `requires` and `maxAlive` are each
  a load error naming the field; every other unit field is read as for any unit. A summoned row no `spawn`
  effect of its own faction names is a load error (a dead row). A summoned type named by an `ai.json` train
  step or a composition's `units` is a load error. `"summoned"` in `exceptSlots` (`forestStealth`, a
  `teleport` effect) is a load error: those lists keep the seven template names. A `spawn` effect may still
  name a template-slot unit, exactly as today. In play: the Train command refuses the type (say which
  existing `TrainError`; add no value), `UnitDef.IsWorker` is false, the tech `siege` filter reads it as not
  siege, a tech's `units` list may name it (a summon gets its owner's techs today). The seven-wide slot
  tables stay seven wide (`Blackboard.SlotCount`, the saved counter memory, `ai.counters`,
  `AiPlayer.CounterShare`): an enemy unit of a summoned-slot type is not counted in the counter memory.
  Everything a summoned unit is today (no cost, no population, expiry, never stealthed, its part in the
  defeat and draw rules) stays keyed on `UnitStore.IsSummoned`, not on the slot.
- **B. G7, `requires` on an ability.** `abilities.json` `requires`: a list of ids resolved exactly as a
  unit's `requires` (techs, and buildings of the ability's own faction; the same errors for an unknown id or
  another faction's building), read through `Requirements.Met` for the caster's owner. Absent or empty is
  today. While unmet: `AbilitySystem.CanUse` is false, so a `UseAbility` command and a queued cast are
  refused as any refused cast is today, the computer player does not send it (read
  through `PlayerView`: its own techs and buildings, no fog question), and no cooldown or resource is
  touched. It is a start rule only: a cast under way when a required building dies finishes. Give the view a
  public read ("is this ability unlocked for this player") outside `sim/Rts.Sim/ViewApi/` and name it in
  docs/03 "For the view track (M8-6)"; do not edit ViewApi.
- **C. G8, the computer player casts a spawn-only summon.** In `AbilityManager.Target`: a summon with no
  radius (the loader gives it none when all its effects are `spawn`) is cast at the caster when at least
  `ai.castMinTargets` enemy units the seat sees stand within the caster type's data `sight` of it. A summon
  with a radius, a self aura and every ground ability keep today's rule to the byte; B's requirement and the
  M8-5 teleport guard come first. No new data field, no saved field, no allocation in a think.
- **D. BUG-1936.** From the tick a teleport moves a unit (the caster, a carried unit, a snapped unit), every
  aimed shot in flight whose victim it is behaves as a shot whose target died in flight behaves today: its
  aim point never changes again, it lands on its landing tick at that point, strikes nothing (no direct hit,
  no splash) and its impact is recorded as a miss. It is never re-led on a later tick, whether the unit then
  stands, walks slowly or is carried back. A unit the teleport left where it stood keeps its incoming shots
  as before; lobs, shots at buildings and queued melee hits are untouched; a tower's shot follows the same
  rule. **No new saved field and no save-format step:** a save taken between the carry and the landing loads
  and lands the same. `QA/TeleportQaTests.Bug1936_AnAimedBoltInFlight_FollowsACarriedVictim_AndHits` is
  flipped and renamed for what holds now, not deleted.
- **E. Docs.** docs/02 (the abilities section: the summoned slot, ability requirements, shots in flight and
  the teleport; "AI opponent": the summon cast rule). docs/03 "Implementation (M8-6)" with **"For the data
  track (M8-6)"** (the exact JSON of a summoned unit row and of an ability with `requires`, every load error
  the loader gives, written as "For the data track (M8-5)" is), **"For the view track (M8-6)"** (the
  unlocked read; `game/scripts/SelectionController.cs` and `BenchRunner.cs` read a unit's slot: say what a
  summoned-slot unit does there, from reading, without editing them) and **"Questions for the Producer
  (M8-6)"** with a recommendation each (rule 67).

**Out of scope.** Any byte under `game/data/**` (the data track moves the hash this session; your new rules
ship in no file). `sim/Rts.Sim/ViewApi/**`, `game/**`, `docs/factions/**`, `sim/Rts.Sim.Tests/Content/` and
`QA/Content/`. G9-G14, the Shadow roster, a teleport cast rule for the computer player. BUG-1933, BUG-1970,
BUG-1958 (the sim's clean-up, next session). Any save-format, golden or pin change. Any change to how a
shipped match plays.

**Acceptance criteria.**
1. A: a data copy with a summoned row named by a spawn effect loads; each refusal of scope A is one row that
   fails with an error naming the file, the unit and the field (the six refused fields, the unnamed row, the
   train step, the composition, each `exceptSlots` list; a second unit in a template slot is still refused).
2. A: a summon of a summoned-slot type on test data: the units appear, fight, take the owner's techs, expire
   at their lifetime, cost nothing, take no population; the Train command for the type is refused; an AI
   seat that sees 20 of them has an unchanged counter memory (and the same seat seeing 20 of a template-slot
   type does count them, as today).
3. B: with the requirement unmet a `UseAbility` command and a Shift-queued cast do nothing and
   the ability's ready tick does not move; once the tech is researched (or the building finished) the same
   command casts; a cast started before a required building died finishes. The loader rows: an unknown id,
   another faction's building, an empty list.
4. C: an AI caster with a spawn-only summon casts it with `ai.castMinTargets` seen enemy units inside its
   sight and does not with one fewer, with the enemies just beyond its sight, with enemies it cannot see
   (fog), or with B's requirement unmet; rows on Easy, Normal and Hard. A summon with a radius and the self
   aura keep their rows green with no edit.
5. D: the flipped QA row plus: a bolt with 2 and with 10 ticks left; the unit carried 10 m, snapped a cell,
   and carried there and back; a splash shot; a tower's shot; a unit the teleport left behind is still hit;
   a save / load twin between the carry and the landing ends in the same state hash.
6. Determinism: a twin run and a save-and-load run (hash equal at every tick sampled) for a match on test
   data that uses A, B, C and D together; the golden replay's file is byte for byte the base's.
7. **No shipped match moves and no pin is edited.** The default loop and the Stress classes below are green
   with no expected value changed; a pin that moves is a finding to report, never a re-pin (rule 45).
   `git diff 93e88b22...HEAD -- game sim/Rts.Sim/ViewApi sim/Rts.Sim/Save docs/factions` is empty.
8. The shipped data hash is unchanged (the golden-header rows green with no edit); a row in the model of
   `MaxAliveLoaderTests.TheHash_*` shows the hash unchanged without the new fields and moved by each of them
   (ability `requires`, a summoned row). No test pins the shipped hash as a literal (rules 49 / 73): the data
   track moves it this session and your rows must follow the golden's header without an edit.
9. No allocation on any new per-tick or per-think path (the existing allocation rows' pattern); a think-cost
   row for C and a per-tick cost row for D with 500 shots in flight, tagged Perf.
10. Every helper that forges the new data tolerates shipped data that already carries it (look the id up,
    then add or edit: rule 58), so the Shadow roster does not break these tests when it lands.
11. Docs as scope E, in the same commits as the behaviour.
12. `dotnet build RtsGame.sln --no-incremental` 0 errors / 0 warnings after the last edit (rule 64). The
    default loop, run as exactly
    `dotnet test sim/Rts.Sim.Tests --filter "Category!=Perf&Category!=Stress&Category!=Soak"` (never a bare
    `dotnet test sim/Rts.Sim.Tests`: rule 86; the base gives 11,308 passed / 0 failed / 19 skipped of 11,327, about 25 minutes alone), green after the last edit (rule 62).
    By name, after the last edit: `Stress/AbilityManagerFuzzStressTests`, `Stress/SummonFuzzStressTests`,
    `Stress/SummonQaFuzzStressTests`, `Stress/SummonScaleQaTests`, `Stress/TeleportFuzzQaStressTests`,
    `Stress/ProjectileScaleQaTests`, `AiDeterminismTests`, `HuntStressTests`.
    `powershell -File tools/qa/smoke.ps1` prints PASS.

**Design references.** `docs/factions/shadow.md` "Summoned unit", "Abilities", "Schema gaps (D-R38)" rows
G6-G8 (read only); docs/03 "Implementation (M4-4b-3b)" (summons), "Implementation (M8-5)" and its Questions
for the Producer 4; docs/02 "Faction template", the abilities and "AI opponent" sections; docs/01 2026-11-28
(f); BUG-1936. In code: `Data/DataLoader.cs` (`CheckSlots`, `ResolveTrainedAt`), `DataLoader.Abilities.cs`,
`Economy/Requirements.cs`, `Abilities/AbilitySystem.cs` (`CanUse`), `Abilities/SummonSystem.cs`,
`Abilities/TeleportSystem.cs`, `Ai/AbilityManager.cs` (`Target`: today's summon rule counts enemies within
the ability's radius, which is 0 for a spawn-only summon), `Combat/ProjectileSystem.cs` (`Track`, `Strike`: a
dead victim returns before the splash).

**Tests required.** Loader tests for A and B; `Abilities/` rows for A, B and D (`Abilities/TeleportScenes`
and the summon tests' helpers are the models); `Ai/` rows for C; the determinism and save rows of criteria 5
and 6; the hash row; an invariant fuzz that mixes summons of a summoned-slot type, teleports and shots at a
full unit store (no exception, counts and the spatial hash consistent); the Perf rows of criterion 9.

**Constraints.** No Godot type in `Rts.Sim`; no stat or id in C#; no wall clock, no unseeded randomness, no
`Dictionary` / `HashSet` iteration that orders results; nothing allocated per tick or per think.
`World.Neighbors` and `FlowFieldCache.BuildScratch` are borrowed at a summon's and a teleport's resolve
(phase 6): a new phase-6 rule must not hold either across a resolve. Each of A, B, C, D is its own commit.
Record the PID of every `dotnet test` / Godot you start and end only those (rules 52 / 69); if a loop runs
past an hour, check what it is running. Scratch folders are new and named `m86-...` (rule 63); write only
inside your worktree or your scratch folder, by absolute path (rule 87). Bug ids **1971-1979**, then
1995-1999. You cannot write `studio/**`: bug-file changes (BUG-1936's "Fixed by") come as a patch made with
`git diff` paths relative to the repo root, left in your scratch folder.

**QA focus (full).** (1) The loader: every refused field on a summoned row one at a time and together; a
summoned row in a second faction; a spawn effect naming another faction's summoned unit; a summoned unit
that itself carries a summon ability; a faction with three summoned rows; the same id as a template unit.
(2) `requires`: a queued cast behind a march when the tech finishes mid-walk; two casters of two players,
one unlocked; a required building destroyed and rebuilt; a save between the research finishing and the
cast; an ability on a summoned unit that needs a tech. (3) The computer player: the reach exactly at sight
(inside, on, outside), enemies seen by an ally only, 50 casters at once at a full unit store, the tries
rule (a refused summon is not re-sent every think for good), a hash-equal run of three shipped matches to
tick 12,000 against the base (no shipped match may move). (4) BUG-1936 hardest: a shot fired on the very
tick of the teleport, one with 1 tick left, 500 shots at one carried unit, a unit carried twice in two
ticks, the victim dying after the carry, slot reuse of the victim's index before the shot lands, a replay
and a two-process save between carry and landing; splash shots and tower shots; the view's projectile
drawing needs nothing new (read `game/scripts` for uses of a projectile's victim). (5) Allocation and cost
on the new paths. Suites: the default loop (exact command above) with Stress, then Perf alone (rule 42:
after 30 s idle, say what else ran); the scene loop once (no `game/**` file changes, so a red scene is a
finding); end with `dotnet build RtsGame.sln --no-incremental` on the commit that holds your files (rule
65). Apply your track's developer's bug-file patch (rule 87).

### View track: M6-VH11, the view's clean-up: the frame time on a quiet PC, the two tilt rough edges, and the small tooling debt (hardening, QA standard)

**Goal.** The view's fourth session since its last clean-up. Work its debt, most valuable first: a frame
time measured alone (none since M6-V33), a machine's tilt that pops beside a ramp's side wall (BUG-1956) and
sinks at a ramp's crest (BUG-1957), two false "never jumps" sentences in the docs, and the kit builder's and
the building scenes' small gaps (BUG-1952, BUG-1953, the import self-check). No new feature. Decisions:
docs/01 2026-11-28 (f) (3), 2026-11-28 (e) (2).

**Scope, in this order.**
- **A. The bench, alone, as the task's first act (rule 77), before any edit and before the other tracks'
  suites start.** `ModelShots --bench 30 --vsync off` at 1600 x 900, the rows of M6-V34's criterion 10: 400
  figures; 400 figures + 60 building models; 400 capsules; 400 figures with 20 Catapults and 20 Rams on flat
  ground; 40 machines standing on ramps; **40 machines on flat ground (new, the pair of the ramp row)**;
  1,000 figures against the 16.7 ms line (the last quiet figure: 16.51, M6-V33). Say what else ran on the PC
  (rule 42) and the capsule figure from the same window. These are the base's figures. Repeat the same rows
  as the task's last act, ABBA against a base clone (`93e88b22`).
- **B. BUG-1956, the tilt pops.** Stated as what the player sees; the method is yours (a sampling fix in
  `UnitViews.ReachedHeight`, a tilt eased over a few frames, or both; an eased tilt is view state per slot,
  allowed, cleared when the slot is reused). The outcome:
  - a machine driven at its type's data speed, game speed 1, a fixed 1 / 60 s frame, along its own facing
    every 15 degrees through every ramp of the seed-1 map at five offsets, and across each ramp: the shown
    tilt (`UnitViews.ShownTilt`) changes by **less than 1.5 degrees from one frame to the next**, for both
    rigid types (the straight drive up a ramp's middle gives 0.5 to 0.6 today; QA's pops are 3 to 7);
  - standing still, the shown tilt is the rule's own plane within 0.5 s and then never changes; with the
    tree paused it does not change;
  - the first frame a machine is shown (spawned, out of fog, a reused slot, after a load) is the rule's
    plane at once, never eased up from level;
  - on flat ground the model's transform is exactly the base's (compared exactly, also 1 s after it drove
    off a ramp); plateau edges and cliff feet stay exactly level; never a flip.
- **C. BUG-1957, the crest.** Decided: a machine sits on its **contact points**, the lowest parts of its
  mesh (its wheels), found from the model by a general rule and cached per type, never an id or a per-type
  number in C#; the plane is fitted to the ground under those points instead of the footprint's corners, and
  what error is left over a bend is shared between sinking and floating. The outcome, over QA's (S) sweep
  (every ramp of the seed-1 map, 0.25 m a step from 3 m below to 3 m above, five offsets, four facings,
  every mesh vertex against the joined ground): **the deepest sink is at most 0.20 m for both types** (today
  0.393 m Ram, 0.243 m Catapult), no placement sinks more than 0.05 m deeper than it does today, and the
  largest float is reported and at most 0.30 m (today 0.152 / 0.137). Mid-ramp, the contact points are
  within 0.05 m of the ground (M6-V34's criterion 6, re-stated to the contact points).
  **If the 0.20 m or the no-deeper clause cannot be reached,** the report says which of the three methods were tried with their
  figures (the contact-point fit, a lift, a blend: rule 78) and the criterion becomes: strictly less sink
  than today on both types with a float of at most 0.30 m; I rule on it at the ACCEPT.
- **D. The docs.** docs/03 "Implementation (M6-V34)" and docs/04 "Unit models": the two "never jumps"
  sentences replaced by what is measured now; the slope rule in plain words as built.
- **E. The small debt.** BUG-1952 (a part that is not an object, or a role that is a list, fails with a line
  naming the entry and the part; a `colours` that is a list says so; then `tools/qa/kit-errors-v32.ps1` and
  `tools/qa/unit-kit-errors-v33.ps1` exit 0). BUG-1953 (`TeblorBuildingsTest` fails a boxed type's own rows
  by name and runs on, as BUG-1912 did for the Whirlwind scene; the same guard before `ModelPixels(slot)` in
  `QaM6VH9Test` and `MalazanBuildingsTest`). `tools/import-assets.ps1` checks every `.import` it wrote
  before it prints PASS (a missing or stub file is a FAIL line naming it and a non-zero exit). **Only if A
  to D are done and green:** the building scenes' (3) summary lines count models as drawn, not by file
  presence; `MalazanBuildingsTest` reads its type list from the manifest.

**Out of scope.** The Catapult's arm, wheels, a wreck (the next view task). The mounted units and the
War-dog. BUG-1951, BUG-1910 (the owner's to ask). BUG-1958 (the sim's). Any file under `sim/` (a read-only
accessor under `sim/Rts.Sim/ViewApi/` only if C cannot read the ground otherwise, with its test under the
ViewApi tests). Any byte under `game/data/**`. The click-pick body, bars, marks and ring of a machine (they
stay level and upright as today). Loosening any existing check to make B or C pass.

**Acceptance criteria.**
1. A: the seven rows at the start (before any edit) and at the end (ABBA against the base clone), each with
   the time of day, what else was running and the capsule row of the same window. Pass / fail: at the end,
   400 figures within 0.3 ms of the base and 40 machines on ramps within 0.5 ms of the base. Reported, not
   judged: the 1,000-figure row against 16.7 ms (say plainly on which side it is, alone).
2. B: `QaM6V34Test` (J) moves from `KNOWN BUG-1956` to a check of the frame-to-frame bound above (both
   types, the drives and the crossings), and it names the four worst points of BUG-1956 as rows: Ram (155.22,
   77.51) driving at 60 degrees and (166.30, 63.00) facing 45; Catapult (181.28, 96.01) driving at 210 and
   (199.74, 139.00) facing 135. Red on the base, green on your branch.
3. B: rows for standing still (settled within 0.5 s, then constant for 5 s), a paused tree, the first shown
   frame in the four cases, flat ground exact (also after a ramp), plateau edge and cliff foot exact, no
   flip (the existing 10-degree and turn checks stay).
4. B, measure and report (no pass / fail: rule 48): the still-picture figure of BUG-1956 (the plane against
   position, 1 cm a step: how many of the 3.5 M steps still change it by 1 degree or more, and the largest),
   and the frame-to-frame figure at the game's fastest speed setting.
5. C: `QaM6V34Test` (S) moves from `KNOWN BUG-1957` to a check of the sink bound (or of the fallback, said
   in the report's first lines); `RigidSlopeTest` (R) and `QaM6V33Test` (G) are re-stated to the contact
   points, not deleted; `RigidModelTest` (B)'s forged scale-1.5 Ram no longer has its centre 0.31 m under
   the ground (say the new figure).
6. C: the contact points come from the mesh (a forged third rigid model with other wheels in a scene gets
   its own, with no code change); nothing is allocated per frame (the existing per-frame allocation row's
   pattern, with 40 machines on ramps).
7. Pictures in a new scratch folder, looked at before reporting: `m6vh11-crest-ram-20m.png` and
   `m6vh11-crest-catapult-20m.png` (each machine across a ramp's top lip, before and after side by side),
   `m6vh11-foot-20m.png` (both at a ramp's foot), `m6vh11-sidewall-20m.png` (the Ram at (155.22, 77.51)).
8. D: no sentence in docs/03 or docs/04 says the tilt never jumps; both say the measured bound.
9. E: the two kit scripts exit 0; `tools/art/test-kit-errors.ps1` and `test-unit-kit-errors.ps1` PASS;
   `TeblorBuildingsTest`, `QaM6VH9Test` and `MalazanBuildingsTest` on a clone with one model replaced by its
   LFS pointer text print FAIL lines naming the type and run every later row (no exception); the import
   script fails by name on a deleted and on a stub `.import` and passes untouched (`git status` clean and
   the committed hashes after a full import: BUG-1831's lesson). Say which of E's last two items were done.
10. No file changes under `sim/` (except a ViewApi accessor as allowed) or `game/data/**`; no model binary
    changes (the art pass's binaries stay 42,050,075 bytes).
11. `dotnet build RtsGame.sln --no-incremental` 0 errors / 0 warnings after the last edit; the default loop,
    run as exactly `dotnet test sim/Rts.Sim.Tests --filter "Category!=Perf&Category!=Stress&Category!=Soak"`
    (never a bare `dotnet test sim/Rts.Sim.Tests`: rule 86; the base gives 11,308 passed / 0 failed / 19 skipped of 11,327, about 25 minutes alone), green;
    `powershell -File tools/qa/smoke.ps1` prints PASS; the scene loop (141 scenes on the base plus yours)
    all green, the rows that flake under load re-run alone.
12. Your questions for the Producer with a recommendation each in docs/04 (rule 67); patches for BUG-1952,
    BUG-1953, BUG-1956 and BUG-1957's bug files, made with `git diff` paths relative to the repo root, in
    your scratch folder.

**Design references.** BUG-1956 and BUG-1957 (their Notes hold QA's measurements and fix ideas), BUG-1952,
BUG-1953; docs/03 "Implementation (M6-V34)"; docs/04 "Unit models" (M6-V33, M6-V34) and its bench
paragraphs; docs/01 2026-11-28 (e) (2), (f) (3); `game/tests/QaM6V34Test.cs` rows (J) and (S),
`RigidSlopeTest`, `QaM6V33Test` (G); `game/scripts/UnitViews` (`Tilt`, `GroundPlane`, `ReachedHeight`,
`TiltBasis`, `ShownTilt`), `UnitModels.MeshBounds`; `sim/Rts.Sim/ViewApi/TerrainHeight.cs`.

**Tests required.** The re-stated (J) and (S) rows; the new B rows of criterion 3; the forged third rigid
model of criterion 6; the pointer-text rows of criterion 9 as a script or scene rows; all in the scene loop
except the Blender scripts.

**Constraints.** Views hold no gameplay state and never write the sim (an eased tilt is drawing state
only: it may not be read by picking, bars or anything the sim sees); no unit id and no player-facing text
in C#; nothing allocated per frame. `tools/asset-manifest.json`, `tools/import-assets.ps1`, `tools/art/**`
and the kit-error scripts under `tools/qa/` are yours; the rest of `tools/**` is the sim's. An import needs
Blender 5.2 and writes only inside your worktree; a Godot `--import` can hang under load: time it out and
re-run alone. Record the PID of every `dotnet test` / Godot / Blender you start and end only those (rules
52 / 69). Write only inside your worktree or your scratch folder, by absolute path; never change directory
into the owner's main checkout (rule 87). Scratch folders are new and named `m6vh11-...` (rule 63). Bug ids
**1980-1989**. You cannot write `studio/**`.

**QA focus (standard).** (1) The pops: your own drive sweep at a 1 / 60 s frame over every ramp, plus 30
and 144 frames a second and game speeds 2 and 4; a machine pushed sideways by a crowd beside a ramp's side
wall; one that stops exactly on a worst point; one turning on a crest; does an eased tilt lag visibly
behind a machine that drives off a ramp (measure the largest gap between the shown tilt and the rule's
plane, and for how long); pause, fog and re-show, death, slot reuse by a figure and by the other machine,
a load. (2) The crest: the (S) sweep re-run from your own code, the top lip, the foot, straddling the bend
between a ramp's end and middle cells, across the ramp, at data scale 1.5 on a forged copy; does any vertex
now go through a cliff or a plateau edge that it did not before; a forged model with three wheels, with
none (a sled), with one very low part. (3) Bars, marks, ring, queued-order markers and click pick of a
tilted machine are where they were. (4) BUG-1952's two inputs and five neighbours of your own; the building
scenes with two models as pointer text at once; the import self-check on a file truncated to half.
(5) The bench last, alone, after the other tracks' suites have ended when you can (rule 77); say what else
ran. Suites: the default loop (exact command above), the scene loop, the kit-error scripts; end with
`dotnet build RtsGame.sln --no-incremental` on the commit that holds your files. Apply your track's
developer's bug-file patch (rule 87).

### Data track: D42, search the three Teblor computer-player plans once per difficulty and re-state the "Fast Age II" wave-size rule on Normal and Hard (feature, QA standard; the session's one hash move, if a plan ships)

**Goal.** On today's computer player the three shipped Teblor plans miss 10 of the bar's 20 figures (Easy
2, Normal 4, Hard 4: BUG-1960, BUG-1961, BUG-1962; teblor.md "The unit mix, re-measured (D40)"), and the
Malazan `cadre_rush` wave-size rule picks 18 where the file ships 16, a recommendation measured on Normal
only (BUG-1851, BUG-1963). Search one plan per difficulty against the whole bar, re-state and apply the
rule on Normal and Hard together, and ship what meets the bar. The sim does not touch the computer player
this session, so you measure on `main` (`93e88b22`). Decisions: docs/01 2026-11-28 (f) (4), (c) (3) and (4).

**Scope.**
- **A. Baseline.** Run `Content/D38ShippedOrdersReportTests` by name on `93e88b22` once (Stress; 192 matches,
  about 5 minutes on six threads): it must give teblor.md's D40 table cell for cell (it was green on
  M6-S16's final tree). If a cell differs, stop and say so before searching.
- **B. The search, one per difficulty, Normal's Breaker first** (2 of 64, bar 12: the largest shortfall).
  The bar is docs/01 2026-11-24 ACCEPT (3)(c), every figure, on the full row of 64 seats (the D38 row: four
  maps, seeds 1-8, the Teblor against the Malazan on seat 0 and the Whirlwind on seat 1, the same
  difficulty on both seats, to 15:00): **Easy** defeated <= 2, Shaman >= 25, Breaker >= 20, Rider >= 20,
  War-dog >= 40, Anointing >= 20; **Normal** defeated <= 10, 2nd Longhouse >= 18, Shaman >= 20, Breaker >=
  12, Rider >= 22, War-dog >= 37, Anointing >= 17; **Hard** defeated <= 12, 2nd Longhouse >= 18, Shaman >=
  22, Breaker >= 35, Rider >= 40, War-dog >= 46, Anointing >= 20.
  **The levers (rule 78), each varied or named as not varied in the report:** per list: the Breaker step's
  time, position and `throughReserve`; the expand step's position against the Age II train steps (Normal's
  second Longhouse rose from 23 to 37 seats while its Breaker fell from 18 to 2); the Shaman step's count,
  position and switch; the Rider's and the War-dog's switch; the Shamans' Circle's, the Carver's and the
  Anointing's time and position; `noReserve` on `armor_1`; the Hut steps' pop marks (Easy's eight Raraku
  defeats). Shared by all three difficulties, to be touched only when no list alone meets a difficulty's
  bar, and then all three rows are measured again with it: the opening's `attack` block and the Age II
  composition's weights. **Not levers:** the `difficulties` block, any unit, building or tech number, any
  file but `teblor/ai.json`. Reduced rows (seeds 1-2) choose candidates and are labelled reduced; only full
  rows are evidence.
  **What ships:** a difficulty's new list ships only if its full row meets every figure of its bar. A
  difficulty with no such list keeps its shipped list; its bug stays open with the nearest list's row and
  seats short. `game/data/factions/teblor/ai.json` changes only in the `standard` opening's `buildOrder`
  (Normal's list) and `buildOrders` (`easy`, `hard`), plus the shared levers if used; if the opening's
  description no longer says what the plan does, its sentence changes too (quoted in the review table).
- **C. The "Fast Age II" rule (BUG-1851 / BUG-1963).** Measure thresholds 14, 16 and 18 (with their
  `minArmyCost` at 74 a pop, on copies) on the threshold table's seeds and on the nine pairing seeds (13,
  16, 17 / 7, 8, 14 / 20, 24, 27) at Normal v Normal **and** Hard v Hard, on `main`. Write the re-stated
  rule into malazan.md "The rule" in the words of docs/01 2026-11-28 (f) (4): a threshold passes when seed
  8 waves at it, Age II comes on every seed of the threshold table no more than 60 s later than at 18, and
  over the nine pairing seeds on Normal and on Hard (18 matches) at most one more Malazan side is destroyed
  than at 18; the shipped threshold stays while it passes; when it fails, the lowest threshold of 16 or
  less that passes; else 18. **If the rule keeps 16:** the three BUG-1851 rows
  (`Content/AiOpeningPairsReportTests.Bug0982_*` with `Bug1851RuleAgainstFile`, QA's
  `QA/Content/DH6ThresholdQaTests.Bug0982_KeepEighteen_*`, `QA/Content/DR35ProsePinQaTests.Malazan_Bug0982Prose_*`)
  assert "the rule's pick is the shipped value" and the named allowance is removed; BUG-1851 and BUG-1963
  close with no data byte. **If it picks another value:** no Malazan byte ships in D42 (that change moves
  every test match that seats a `cadre_rush` side and gets a task of its own); the allowance stays, named,
  with the new tables, and the report's first lines say so.
- **D. BUG-1964 item 1:** teblor.md's "One to seven seats fewer" for Hard reads "five to seven".
- **E. The pages.** teblor.md: a new dated section "The unit mix, third search (D42)" with the levers table
  (lever, values tried, full rows, what the rows show), every full row with "!" on a miss, the verdict per
  difficulty; "AI build order (Normal)" and the Easy / Hard notes equal the shipped file after the task;
  the page's other Teblor figures quote the new table. malazan.md: the rule, both difficulties' tables,
  the verdict. Your questions for the Producer with a recommendation each (rule 67).
- **F. The owner's review table** (written into your scratch file `d42-report.md` and returned in your
  report: rule 80): per difficulty, the plan before and after in plain words, the seven figures before and
  after against the bar, one line of why; any changed description sentence quoted; "older saves and
  recordings stop loading once" if the hash moves, "your saves still load" if it does not.

**Out of scope.** Any C# outside `sim/Rts.Sim.Tests/Content/` and `sim/Rts.Sim.Tests/QA/Content/` except
the sim-owned rows handed over by name below. Any file under `game/data/` but
`game/data/factions/teblor/ai.json`. `docs/factions/shadow.md` (the next data task, after the sim's M8-6).
The Malazan and Whirlwind data. Changing the bar. A new rule for the computer player (a need goes to the
page's questions as a Request for the sim track).

**If a byte of `teblor/ai.json` changes: the hash move (rules 51 / 68 / 76).** Regenerate the golden
replay's header and say why in the `GatherWedgeQaTests` comment (BUG-0750). Rows you own or are handed, from
the Producer's rehearsal at the PLAN (a copy of `93e88b22` with the Breaker step 30 s sooner in all three
lists; the default loop's red rows, sorted):
- *Sim-owned, handed to you by name (4; they read the golden's header and turn green with it, no edit of
  an expected value):* `FactionOrderTests.TheShippedContentHash_IsTheGoldenHeaders`,
  `QA/PackQaTests.TheShippedDataHash_IsTheGoldenHeaders`,
  `StillStealthLoaderTests.TheHash_IsUnchangedWithoutTheField_MovesWithIt_AndWithEachField`,
  `MaxAliveLoaderTests.TheHash_IsUnchangedWithoutTheField_MovesWithIt_AndWithItsValue`.
- *Yours, in the content folders (177):* `QA/Content/D38QaTests` (153: the step and table-row theories and
  `TheShippedHash_IsWrittenOnlyInTheGoldenAndItsComment`), `Content/D38ShippedOrdersTests` (11),
  `Content/TeblorRosterPinTests` (6), `Content/D37TeblorFixtureTests` (4),
  `Content/TeblorOpeningFixtureTests` (1), `QA/Content/D33QaTests.TeblorStepTable_IsTheFile_BothWays`,
  `Content/AiContentTests.A_EachPage_IsItsAiFile_BothWays`. Re-point them at what ships (a row that pins an
  older dated fixture keeps pinning that fixture; it is the "shipped opening is this fixture" rows that
  move), never delete one.
- *Other:* none. 181 red of 11,327 in all; every other default-loop row stayed green.
Sim-owned Stress classes that seat a Teblor computer player on shipped data, run by name after your last
data edit. Nine were green on the rehearsal copy (82 passed / 0 failed / 1 skipped, the skip older, 23 m 14 s),
so a red row there after your change is reported, not edited: `Stress/M78ShippedDigestQaStressTests`,
`Stress/ShippedDigestReportTests`, `Stress/ReserveSwitchReportTests`, `Stress/M78ReserveSwitchQaStressTests`,
`QA/M79PerDifficultyAiQaTests`, `QA/M79OffIdenticalProbeTests`, `Stress/FarExpandProbeQaStressTests`,
`Stress/WorkerCarryQaStressTests`, `QA/FactionOrderQaTests`. Four were not run at the PLAN:
`Stress/FrenzyCastReportTests`, `Stress/FrenzyCastReportQaStressTests`, `Stress/M7H2FrenzyReportQaStressTests`,
`Stress/FrenzyAftermathFuzzStressTests`; a row of these that pins shipped Teblor play and moves is re-pinned
with the old value in a "was" comment and named in the report, any other red row is reported and not
edited. Your own `Content/` and `QA/Content/` Stress classes that read the Teblor opening are yours to
re-measure. **Cannot move, not run:**
every pin class that seats only the Malazan and the Whirlwind (`Ai/MatchCriterionTests`, the Hard v Normal
tally, the four-seat Pale Hills rows, `HuntStressTests`, `AiDeterminismTests`, the `Draw/` classes): no seat
of this faction (rule 76). The sim adds test rows this session that read the golden's header; they follow
your regenerated header without an edit.

**Acceptance criteria.**
1. A: the baseline equals the D40 table, or the report's first lines say which cells differ.
2. B: for each difficulty the report and the page name every lever with the values tried and the levers not
   varied; at least the nearest candidate's full row per difficulty is in the page; reduced rows are
   labelled reduced.
3. B: each difficulty either ships a list whose full row meets every figure of its bar, or keeps its
   shipped list with its bug open and the nearest row; nothing else ships. The shipped file is what was
   measured: a test loads the shipped `teblor/ai.json` and compares each difficulty's list with the
   measured candidate step for step (the D38 rows are the model), and the D38 / D40 table rows are
   re-pointed at the new dated table, not deleted.
4. C: both difficulties' tables for 14, 16 and 18 are in malazan.md; the rule's text there is docs/01 (f)
   (4)'s; the rule's pick is computed by a test from the tables (not typed in); the three BUG-1851 rows
   state the outcome as scope C says; `git diff 93e88b22...HEAD -- game/data/factions/malazan` is empty.
5. D and E: `Content/AiContentTests.A_EachPage_IsItsAiFile_BothWays` and the page pins green; no sentence
   on either page states a figure the new tables contradict (the dated older sections stay as records).
6. If the hash moved: the golden's header regenerated with its reason, the golden-header rows green with no
   literal (rules 49 / 73), every handed row green, the named Stress classes run with a line each
   ("unchanged" / "re-pinned: was ... now ..." / "red, reported"); the report says older saves and
   recordings stop loading. If it did not: `git diff 93e88b22...HEAD -- game` is empty and the report says
   so.
7. F: the review table is in `d42-report.md` and in the report.
8. No C# changes outside the two content test folders and the handed rows; no file under `game/data/`
   changes but `teblor/ai.json`.
9. `dotnet build RtsGame.sln --no-incremental` 0 errors / 0 warnings after the last edit; the default
   loop, run as exactly `dotnet test sim/Rts.Sim.Tests --filter "Category!=Perf&Category!=Stress&Category!=Soak"`
   (never a bare `dotnet test sim/Rts.Sim.Tests`: rule 86; the base gives 11,308 passed / 0 failed / 19 skipped of 11,327, about 25 minutes alone), green after the last
   edit; `powershell -File tools/qa/smoke.ps1` prints PASS if a data byte changed.

**Design references.** `docs/factions/teblor.md` "AI build order (Normal)", "Opening 1: `standard`", "The
unit mix" sections of D-H10, D36 ("The levers"), D37, D38 and D40, "Difficulty"; `docs/factions/malazan.md`
"Fast Age II against the raider rush", "The rule", "What 16 and 18 cost on the `cadre_rush` pairings",
D40's recommendation; docs/02 "AI opponent"; docs/03 "For the data track (M7-9)" (`buildOrders`), "(M7-8)"
(`throughReserve`, `noReserve`: file order is behaviour; a step behind a waiting expand step spends only
above the reserve); docs/01 2026-11-24 ACCEPT (3)(c), 2026-11-28 (c) (3) / (4), (f) (4); BUG-1960, 1961,
1962, 1851, 1963, 1964; `studio/qa/2026-11-28-0327-D40.md` (QA's Hard rows).

**Tests required.** The search as report classes in `Content/` (Stress, by name; `D36TeblorOrderSearchReportTests`
and `D37TeblorNormalOrderReportTests` are the models; an environment switch narrows a run as `D38_DIFFS`
does); the shipped-is-measured rows; the rule's pick from the tables on both difficulties; fixtures for any
shipped list under `Content/Fixtures/`.

**Constraints.** Numbers live in data, text in data; you change no schema (a need is a Request for the sim
track). A list with an entry for all three difficulties in `buildOrders` does not load (the loader's ruling
(a)): `buildOrder` is Normal's, `buildOrders` holds `easy` and `hard`. A test that replaces a list removes
`buildOrders` or reads `AiOpening.BuildOrderFor(difficulty)` (BUG-1771 / BUG-1840). The hour-long Teblor
report classes run by name only. Record the PID of every `dotnet test` you start and end only those (rules
52 / 69); if a run goes past an hour, check what it is running. Scratch folders are new and named
`d42-...` (rule 63); write only inside your worktree or your scratch folder, by absolute path (rule 87).
Bug ids **1966-1969**, then 1990-1994. You cannot write `studio/**`: bug-file patches (BUG-1960 to 1964,
1851, 1963) are made with `git diff` paths relative to the repo root and left in your scratch folder.

**QA focus (standard).** (1) Re-play every full row the page calls evidence through your own loop
(`QA/Content/D38ShippedOrdersQaStressTests` is the model) and compare cell for cell; re-count the bar's
verdict per figure yourself. (2) If the developer reports "none meets the bar" for a difficulty, try an
order of your own from the levers it did not vary before agreeing (rule 75; BUG-1641 and BUG-1721 were
found this way). (3) What the bar does not cover: for every list that ships, the first wave's time, the
seat's army value at 10:00 and 15:00 and its worker count against the shipped list on the same seats; a
plan that meets the bar by starving something else is a finding. (4) The rule: re-run both difficulties'
tables; is the pick the same when the nine seeds are replaced by the next three smallest seeds of each
pairing (reported, not judged); does the rule's test really compute the pick. (5) The shipped file against
the fixtures, step for step; every page sentence that names a figure against the tables; the review table
against the diff. (6) If the hash moved: the golden-header rows, a save from `main` refused cleanly by the
branch, and the named Stress classes' lines re-run for three of them. Suites: the task's classes by name,
the Stress rows the task touches, and the default loop (exact command above; never the full suite: rule
53); end with `dotnet build RtsGame.sln --no-incremental` on the commit that holds your files. Apply your
track's developer's bug-file patch (rule 87).

## Where things stand

- **`main` after this session = sim b4c22500 + view 2efb085d + data b3c7ef7c** (plus this ACCEPT's studio and
  docs files).
- **No data hash move, no save-format step, no golden change.** Data hash 3BB926FD74795B9E, save format 11.
  **A pin move on the sim** (docs/03 "Implementation (M6-S16)" E is the current pin list, one class a line).
- **The sim after M6-S16:** (A) `AiPlayer.Obtainable` needs `HasDropOff || HasDropOffSite()` for both of its
  terms, so `PickNeverPayable` and `Starved` call a seat with no drop-off and none being built "never
  payable" / starved; (B) in the census, while `Board.WaveActive && Board.Hunting`, an enemy non-worker unit
  within `ai.defendRadius` of the hall (`HasHall`) is no candidate for `Board.EnemyUnitPoint`; the intruder
  count, the defense and `MarkCut` are unchanged; (C) `EconomyManager.Sites`: the `MaxJoins` guard does not
  hold a drop-off site while `!ai.HasDropOff`; `SiteJoins` saturates at 255. Pins that moved: the 2v2
  criterion row 49,535 (was 42,301), `MatchCriterionSweepQaStressTests` Pale Hills seed 2 out of `Known`
  (ends 55,278), malazan.md one cell (`crossbow_push` v `holy_war` seed 71 "defeated 17:30"). Tally **32 / 5 /
  0 / 5**, unchanged; the five that do not end are the Pale Hills Hard-seat-0 rows (BUG-1933's family).
  `Stress/TallyHardSeatStallTraceTests` is the trace (Stress, by name). **No content row was skipped:** the
  D38 / D40 / Bug0982 rows all stayed green.
- **The view after M6-V34:** `rigidModels` has two entries (`malazan_catapult`, `whirlwind_battering_ram`).
  `UnitModels.MeshBounds(type)`; `UnitViews.Tilt` / `GroundPlane` / `ReachedHeight` / `TiltBasis` /
  `ShownTilt`: each frame a shown rigid model's child node is laid on the least-squares plane through the
  ground under its footprint's four corners, a corner beyond a wall reading the wall's near side; the slot
  node stays an upright yaw. `build_building.py` `UNIT_REACH` 10 m on the unit path. **17 of 21 unit types
  are models; four capsules:** `malazan_wickan_lancer`, `teblor_destrier_rider`, `teblor_war_dog`,
  `whirlwind_horse_raider`. **141 scenes.** Binaries 42,050,075 bytes. `tools/qa/unit-kit-errors-v33.ps1` and
  `tools/qa/kit-errors-v32.ps1` still exit 1 on BUG-1952's two rows; `tools/qa/unit-kit-errors-v34.ps1` (QA,
  11 rows, needs Blender) passes. **docs/03 and docs/04 say the tilt "never jumps": false (BUG-1956).**
- **The data track after D41:** only `docs/factions/shadow.md` (Shadow-step's fields as docs/03 "For the data
  track (M8-5)", "Shadow-step as built", G5 "Built", BUG-1964 item 3, three questions, answered in docs/01
  2026-11-28 (e) (3)) and two test classes (`Content/ShadowStepPagePinTests`, QA's
  `QA/Content/D41ShadowStepPageQaTests`).
- **Requests:** 56: G1-G5 built, G6-G8 open (M8-6, with BUG-1936); 60 open (with the next save-format step,
  with BUG-1490).
- **Bug patches this session:** no track's QA applied its developer's patch (rule 85's default failed three
  times); the Producer applied all at the ACCEPT (the view's two patches carried absolute scratch paths and
  did not apply: the patched files were copied instead). Say in each QA brief: "apply the developer's
  bug-file patch".
- **Scratch folders left** (the owner's housekeeping list): in this session's scratchpad `prod1607-plan`,
  `prod1607-accept`, `m6s16-*`, `m6v34-*`, `d41-*`, `qa1607s`, `qa-m6v34`, `tr-trace`. The stray empty
  `C:\Dev\rtsGameProject\ModelShots.cs` and the file named with a yellow-circle emoji are still untracked in
  the owner's main checkout (verified at the ACCEPT: nothing else is).
- **Usage at the ACCEPT:** 13 % of the week (stop at 95 %).

## Standing rules (1-87)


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


## Watch-outs (all tracks)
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
See "Current session plan (2026-11-28-2357)" at the top of this file.

### Where we are
M6-S16 accepted: three AI cures (BUG-1935, 1932, 1934), BUG-1933 traced, one pin move. Counter **3 / 4**
(one more feature session, then the clean-up M6-SH4). Open sim debt that changes AI play or match ends:
BUG-1933 (S3, cure decided), BUG-1970 (S4), BUG-1930 (S3, needs a design), BUG-1931 (S4), BUG-1894 (S4);
that does not: BUG-1936 (S3, latent, decided, with M8-6), BUG-1958 (S4, the drawn ramp ends), BUG-1490,
Request 60, BUG-1149's strict row.

### Next task candidates
1. **M8-6 (proposal; feature, QA full; test data only, no byte under `game/data/**`):** Request 56 G6
   (`"slot": "summoned"` with no `trainedAt`: the Wraith), G7 (ability `requires` a tech), G8 (the AI casts a
   summon), with **BUG-1936** (decided: a carried victim's shots keep their course; a small change in
   `ProjectileSystem.Track`, its own test, `QA/TeleportQaTests.Bug1936_*` flipped). Check at the PLAN that no
   shipped ability is a summon (then G8 moves no shipped AI play); if one is, G8 waits (D42 measures in the
   same session). Write "For the data track (M8-6)" in docs/03 as M8-5 did: the next Shadow page task reads
   it.
2. **M6-SH4, the clean-up (due after candidate 1; hardening, QA full, a pin move, 20 bug ids):** (a)
   **BUG-1933's cure** as decided (docs/01 2026-11-28 (e) (1); about 15 lines in `BuildOrderExecutor.Run`
   plus a census count; no saved field); measure on `Stress/TallyHardSeatStallTraceTests` and the tally (the
   hope: the five Pale Hills Hard-seat-0 rows end; rule 85: read the trace's `may reserve` and Build lines
   first, they are in docs/03 "Implementation (M6-S16)" D); (b) BUG-1970 (a drop-off site whose joins are
   past `MaxJoins` with no hit-point rise is not somewhere to deliver, in `Obtainable` and `ReserveFillable`);
   (c) `SittingSeatOracleQaStressTests` re-stated (skip a seat whose match is over or whose population is at
   its cap; count the seats of matches that do not end); (d) one row for a hunting seat with a base
   interrupted by sightings outside its radius, on a map with such a point; (e) BUG-1958: decide between
   evening the drawn ramp cells and re-wording docs/02 (the second is the default: every ramp-height pin
   moves otherwise). Each item its own commit, measured apart (rule 70). D42's tables are handed over as
   cells (rule 68).
3. The save riders (BUG-1490, Request 60): one format step, rules 50 / 82.
4. BUG-1930 / 1931 (a short design first). BUG-1894 with the "can produce" question (check on shipped prices
   first: rule 84). "Press the attack while the draw clock runs" (needs a design).

### Watch-outs
- **A hunting AI seat ignores an enemy soldier within `ai.defendRadius` (48 m) of its hall as a sighting.** A
  test on a 128 m flat map has almost no point near the middle outside that radius: stage the sighting more
  than 48 m from the hall, give the seat no building, or use a worker (three rows were re-staged this
  session).
- **A seat with no finished drop-off and no drop-off site is "never payable" / starved:** it trains the best
  unit its bank pays at once and waves after `ai.starvedWaveAfter`. A staged seat that must wait needs a
  drop-off or a drop-off site. A drop-off site with no finished drop-off gets a Build every `StalledThinks`
  thinks for good.
- `Stress/SittingSeatOracleQaStressTests` has 98 rows and counts winners at the population cap: not a
  measure of "a seat that sits" until re-stated.
- `Stress/M6S14FourSeatQaStressTests`, `Stress/M6Sh3RarakuQaReportTests`, `TeamAiSoakStressTests` are
  Soak-tagged: by name only. The trace classes (`PaleHillsStallTraceTests`, `GoldLeftTraceTests`,
  `VatharStallTraceTests`, `TallyHardSeatStallTraceTests`) assert only that they ran.
- A teleport ability on test data makes the AI's ground rule skip it; `World.Neighbors` and
  `FlowFieldCache.BuildScratch` are borrowed at a teleport's resolve (phase 6), as a summon borrows the
  second: a new phase-6 rule (G6 / G8) must not hold either across a resolve.

## View track

### Current session plan
See "Current session plan (2026-11-28-2357)" at the top of this file.

### Where we are
M6-V34 accepted: the Ram as the second kit machine, rigid models tilted to the ground, the unit kit's reach
bound. Counter **4 / 4: the next view session is the clean-up.** 17 of 21 unit types are models. 141 scenes.
**No quiet-window bench this session:** under load (ABBA, the sim's Stress host running) 400 figures 13.04
base / 13.09 head, with 60 building models 13.41 / 13.37, 400 capsules 1.78, 400 figures with 20 Catapults
and 20 Rams 12.30, 40 machines on ramps 13.71, 1,000 figures 32.54 / 32.58. Last quiet figures (M6-V33):
400 figures 6.40 ms, 1,000 figures 16.51.

### Next task candidates
1. **M6-VH11, the clean-up (proposal; hardening, QA standard):** (a) the bench alone, first and last (rule
   77): the 1,000-figure row against 16.7 ms and "40 machines on ramps" against "40 on flat ground"; (b)
   **BUG-1956:** the largest tilt change over a 1 cm step on the seed-1 map is under a bound the brief
   names (QA measured 7.06 degrees; a figure near 1 degree is the aim) with no machine ever flipped and
   plateau edges and cliff feet still exactly level; the method is the developer's (a tilt eased over a few
   frames is view state, allowed; or a sampling fix); `QaM6V34Test` (J) moves from KNOWN to a check; (c)
   **BUG-1957:** the largest sink of a tilted machine against the joined ground under a named bound (QA:
   0.39 m at the crest; mid-ramp 0.128 m), (S) from KNOWN to a check; (d) docs/03 and docs/04's "never
   jumps" sentences say what is measured; (e) BUG-1952 (then `tools/qa/kit-errors-v32.ps1` and
   `tools/qa/unit-kit-errors-v33.ps1` exit 0), BUG-1953, the import script's `.import` self-check, the (3)
   summary lines that count by file presence, `MalazanBuildingsTest`'s type list. If (b) and (c) do not fit
   beside (e), (e)'s last three items wait.
2. **The machines' motion (docs/01 2026-11-28 (c) (2)):** the Catapult's arm as a second node of the same
   file, swung by the view over the windup and back over the cooldown; the stone leaves from the bucket; a
   wreck marker for the corpse's time. The Ram's log may swing the same way. Wheels only if the owner asks.
3. Owner-asked only: BUG-1951, BUG-1910, "corral: add a hide tent", "cairn: lighter stone", "catapult: ...",
   "ram: ...".
4. Mounted units and the War-dog once the owner's packs are on disk; the limit count on a button with the
   Shadow roster; BUG-1790's three-sided half after Request 60.

### Watch-outs
- **A rigid model's child node may be tilted; the slot node never is.** A scene that reads a machine's model
  transform on sloped ground reads `UnitViews.ShownTilt` or expects the tilt; on flat ground the transform
  is exactly the base's. `QaM6V34Test` prints `KNOWN BUG-1956` / `KNOWN BUG-1957` on purpose; its (J) row
  takes about 3 minutes under load.
- **A builder writes only inside its own worktree, by absolute path** (rule 87: this session the developer
  created and deleted an empty `game\tests\RigidModelTest.cs` in the owner's main checkout through a relative
  path).
- `ModelViewTest` reads the capsule set from the manifest (`models` plus `rigidModels`); a count of model
  types is never a literal. "The 1.8 m figure" rows apply to skinned types only.
- A rigid slot has no `AnimationPlayer`. The click-pick body of a machine is still the capsule at the sim
  radius (the Ram's head and the Catapult's bucket are outside it): by ruling, no change.
- `BenchTest`, `QaV3Test`, `QaM6V28Test`, `QaM6VH9FixTest` fail on wall clock or the 600 s timeout under load
  and pass alone. A Godot `--import` can hang under load; time it out and re-run alone.

## Data track

### Current session plan
See "Current session plan (2026-11-28-2357)" at the top of this file.

### Where we are
D41 accepted: shadow.md after the teleport as built; no data byte. Counter **2 / 4**. The three Teblor
orders miss 10 of the bar's 20 figures (BUG-1960 / 1961 / 1962, measured on `bb17bf3b`; M6-S16 moved no
content row but one malazan.md cell, so those tables are probably still today's: D42's first run says).
BUG-1851 is open on one exact allowance (the rule picks 18, the file ships 16); the re-statement reads
Normal and Hard together (BUG-1963). No row skipped.

### Next task candidates
1. **D42 (proposal; QA standard; the session's one hash move):** first re-run the D40 tables on `main`
   (they pin; say what M6-S16 moved, if anything); one search per difficulty for the Teblor orders against
   the bar on every figure (rule 75; levers named, rule 78: D36 / D37's tables), Normal's Breaker first; the
   BUG-0982 rule re-stated on Normal **and** Hard over the nine pairing seeds, then either the rule's pick
   ships or the allowance closes; BUG-1964 item 1 (teblor.md "one to seven" -> "five to seven"); owner
   review table. Files: `game/data/factions/teblor/ai.json` (and `malazan/ai.json` only if the rule's pick
   ships), `docs/factions/teblor.md`, `malazan.md`, the content test folders. The sim's pin classes that
   seat a Teblor AI are handed over by name (rule 51).
2. **shadow.md after M8-6:** G6 / G7 re-read, the Summon Wraiths row rewritten ("Spawn: 3 Wraiths beside
   the caster for 20 s, own units; needs Wraith-binding. No effect on buildings") with a load-and-compare
   pin as `Content/ShadowStepPagePinTests` has, the G12 row and AI section ("skips a teleport ability
   (M8-5's guard)"), BUG-1965.
3. The Shadow roster once G6-G8 and BUG-1936 are on `main`.

### Watch-outs
- Owner review tweaks from the inbox come first, always ("cadre_rush: 16" or "cadre_rush: 18" may come: it
  settles BUG-1851 as the owner's decision; 18 is a data change and a hash move, 16 closes the allowance by
  re-stating the rule).
- A brief that asks for a recommendation names every difficulty that plays the content in its scope
  (BUG-1963).
- The hour-long Teblor report classes run by name; say the filter in the brief (a light or standard QA never
  runs the full suite: rule 53), and the default loop's exact command (rule 86).
- **A test host crashed once in D41's QA** ("Test host process crashed" after 9,575 passed / 0 failed,
  three tracks running; clean on the rerun with `--blame-crash`). Not reproduced, no bug. If it happens
  again, keep the blame dump and file it.
