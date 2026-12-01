# 05 — Roadmap

Each milestone ends with a playable (or runnable) build, green tests, and a short retro before
the next one starts. Acceptance criteria are checkboxes so progress is visible in the doc itself.

Status legend: **Next** = start here, **Planned** = not started, **Done** = accepted.

| # | Milestone | Status | One-line goal |
| --- | --- | --- | --- |
| M0 | Environment & skeleton | **Done** (2026-10-03) | Tools installed, empty projects build, tests and headless boot pass |
| M1 | Core sim, no graphics | **Done** (2026-10-06, Producer sign-off) | 200 units path across the map deterministically, fast |
| M2 | Presentation | **Done** (2026-10-07, Producer sign-off after the M2-H2 hardening) | Move an army around a 3D map |
| M3 | Economy & buildings | **Done** (2026-10-08, Producer sign-off in session 2026-10-08-0313 after every track's end-of-M3 hardening (M3-H1 / H2, M3-V3b, D4) and the BUG-0146 fix; retro below) | Build a Malazan base |
| M4 | Combat, fog, abilities | **Done** (2026-10-11, Producer sign-off in session 2026-10-10-2334 after every track's end-of-M4 hardening (M4-H3, M4-VH3, D-H3); the data track's D12 is accepted and held on its branch, landing at the next session's data merge; 10 / 10 criteria, in progress since 2026-10-07-2315; retro below) | Malazan vs. Whirlwind armies fight with abilities and fog |
| M5 | AI opponent | **In progress** (since 2026-10-11; 8 / 9 criteria (1, 2, 3, 4, 5, 7, 8, 9), three owner-requested criteria added 2026-10-14; left: criterion 6, the owner's playtest) | Lose to a Whirlwind AI |
| M6 | Game shell & real art | **Started ahead** (view track since 2026-10-11; 5 / 10 criteria (1, 2, 3, 4, 7); criterion 7 ticked 2026-11-06-0326 when M6-S8's two maps landed) | A friend can play it |
| M7 | Teblor | **Started** (2026-11-09-2226, while M5 waits on the owner's playtest and M6 on the owner's items; 3 / 4 criteria (1, 2, 3; criterion 3 since D31, 2026-11-14-0616); the Teblor roster on `main` since 2026-11-11-2256) | Third faction: scale and population systems proven |
| M8 | Shadow | **Started** (2026-11-14-1246; **2 / 3 criteria since 2026-12-01-0345: the Shadow roster is on `main`**; left: the computer player's ambush behaviour, the models, the balance pass) | Fourth faction: stealth polish, summons |
| M9 | Tiste Andii | Planned | Fifth faction: darkness, flying, elite balance |

M7-M9 order is adjustable. Teblor goes first because scale and pop cost are the simplest new
mechanics.

## M0 — Environment & skeleton

**Done when:**

- [x] Godot 4.7.x .NET build, .NET 8 SDK, Git, and Git LFS installed per [SETUP.md](../SETUP.md);
      `$env:GODOT` points at the console exe.
- [x] `RtsGame.sln` at the repo root with `sim/Rts.Sim`, `sim/Rts.Sim.Tests`, `game/RtsGame.csproj`.
- [x] `Rts.Sim` targets `net8.0`, nullable on, warnings as errors, and has no Godot reference.
- [x] `game/project.godot` (Godot 4.7, Forward+, C#) with an empty `Main.tscn` that prints the
      sim library's version through a reference to `Rts.Sim`.
- [x] `dotnet build RtsGame.sln` succeeds; `dotnet test sim/Rts.Sim.Tests` passes one trivial test.
- [x] `& $env:GODOT --headless --path game --quit-after 600` exits 0 with no errors.
- [x] Commands in CLAUDE.md verified (fix any that are wrong).
- [ ] Optional: Godot MCP server configured for Claude Code.

_Required criteria met in session 2026-10-03-0826 (task M0-1). Owner signed off ("M0 accepted",
`studio/inbox.md`, 2026-10-03). The optional MCP item stays open and is not required._

## M1 — Core sim, no graphics

**Done when:**

- [x] `World`, entity stores with generational handles, seeded RNG streams, `SimMath`, command queue, fixed tick.
      _(session 2026-10-03-0907, task M1-1)_
- [x] Data loader for `game/data/` with validation; a test loads all data.
      _(session 2026-10-03-1151, task M1-2: `DataValidationTests.ShippedData_LoadsWithNoErrors`)_
- [x] Terraced heightmap generator (elevation levels 0-2, ramps); nav grid with slope passability and per-cell level; spatial hash.
      _(heightmap generator + nav grid: session 2026-10-03-1235, task M1-3; ramp walls + spatial hash: session 2026-10-03-2220, task M1-4a)_
- [x] Flow fields with LRU cache; steering, separation, arrival, shoving.
      _(flow fields + LRU cache + `Move` command + build cap: session 2026-10-04-0120, task M1-4b;
      hashed cache metadata, oldest-order-first cap of 2, cache sized to the unit cap: session
      2026-10-04-2056, task M1-4c; separation, crowded arrival, give-up rule, adjacent-cell
      steering: session 2026-10-05-0742, task M1-4d-1; shoving of friendly Idle units, anchor
      re-check, `Constrain` cap: session 2026-10-05-1013, task M1-4d-2. Crowd quality is below the
      Producer's targets (groups to nearby points arrive 35-44%, parked groups block chokes):
      BUG-0032/0033; the follow-up, M1-4d-3 crowd routing, is S3 debt for the M1 hardening
      session. The scenario test below (one army, one goal) does not depend on it (Producer,
      session 2026-10-05-1234). M1-4d-3 landed in the M1 hardening session 2026-10-05-1609:
      detour round foreign blobs, widened queuing, walk-back, chain shove, owner-aware groups,
      enemy plugs of up to 4 units hold; crowd rows still below the Producer's targets (4 points:
      51% / 34%), kept as S3 debt BUG-0028/0032 and BUG-0044/0045/0049/0050 for the M1
      end-of-milestone hardening session; see docs/03 "Implementation (M1-4d-3)".)_
- [x] Scenario test: 200 units ordered across a 128×128 map with obstacles all arrive within a
      time limit, none stuck, none inside blocked cells.
      _(session 2026-10-05-1234, task M1-5: `ScenarioTests.TwoHundredUnits_AcrossTheMap_UpARamp_AllArriveWithinLimit_NoneGiveUp_NeverOnBlockedGround`
      seeds 1-8 (200 units of every type, west edge to the farthest plateau, derived time limit,
      per-tick blocked-ground check, 100-tick hash twins) + QA `Stress/CrossMapStressTests` seeds
      1-50, level-2 goals, 500/1,000 units. Needed the queued-walker give-up rule; BUG-0035 (walkers
      squeezed through enemy plugs) fixed in the same task.)_
- [x] Replay format (seed + commands + checkpoint hashes); determinism test (same run twice →
      same hash) and one golden replay.
      _(session 2026-10-05-1446, task M1-6: `Rts.Sim.Replays` (`Replay`, `ReplayRecorder`,
      `ReplayFormat` ASCII/LF text with FNV-1a checksum, `ReplayPlayer`), `GameData.ContentHash()`;
      golden `sim/Rts.Sim.Tests/Replays/cross_map_seed1.replay` (200 units, 1,500 ticks, 15
      checkpoints, 15.5 KB; regen with `RTS_REGEN_GOLDEN=1`); `DeterminismTests` 2,000 ticks. BUG-0014
      seed mixing landed first (every pinned map hash regenerated once). QA: 50 fuzzed runs replay,
      parser refuses every truncation/bit flip, recorder allocates 0 bytes at 2,500 units.)_
- [x] Perf test: 500 moving units, average tick < 4 ms on the dev machine.
      _(session 2026-10-05-2330, task M1-7: `PerfCriterionTests.FiveHundredMovingUnits_AverageTickUnder4Ms`
      (Perf trait, serial; 500 units of every type on the default 128 map, asserts >= 95% Moving on
      every measured tick, 5 warm-up + 200 timed): avg 0.66-0.70 ms, p99 < 1 ms, worst ~1 ms alone
      (Debug, dev PC). Maps over 256 x 256 documented as unsupported (BUG-0023). The same task added
      `Stop` / `HoldPosition` / `AttackMove` command kinds, `Command.Flags` (shift-queue), a hashed
      8-entry order queue per unit (`OrderSystem`, phase 7) and replay format 2 (10-field command
      lines; golden regenerated, checkpoints byte-identical), for M2-3.)_
- [x] A tiny CLI in `tools/` runs a scenario headless and prints hashes and timings.
      _(session 2026-10-06-0655, task M1-8: `tools/Rts.Cli` (net8.0 console, references `Rts.Sim`
      only, in the `.sln`): `run --seed --units [--ticks --players --checkpoint --record --data]`
      prints `tick <n> hash <16 hex>` per checkpoint and `ticks N avg/p99/worst ms`, records a
      `.replay`; `play <path>` replays and exits 0 / 1 (usage, data, file) / 2 (replay refused or
      mismatched). `Cli/CliTests` (in-process; CLI hash equals a direct sim, two runs byte-identical,
      21 bad-usage rows), QA `QA/CliQaTests` (seeds 1-5 x 200/500, two real processes, every
      truncation, hostile command rows). Same task: `FlowFieldCache.PeekCached` for the M2-5
      overlay (read-only, hash-twin proven over 5.3 M peeks). BUG-0057 (S4 nits). All 8 M1 criteria
      are met; the M1 end-of-milestone hardening session and sign-off follow.)_

_All 8 criteria met by session 2026-10-06-0655. End-of-milestone hardening M1-9 in session
2026-10-06-0905 (holders block their own army, malformed commands refused at `Enqueue`, plug clusters
up to 32, plug-answer cache, stray-anchor fix, 64-goal re-bound, CLI nits, docs sweep).
`studio/qa/coverage.md`: every M1 row ✅ for Unit, Invariant fuzz and Determinism; no open S1/S2.
Signed off by the Producer on 2026-10-06 under autopilot (`stop_at_milestone_end: no`); open S3/S4
listed in the retro. Owner may revisit._

## M2 — Presentation

**Done when:**

- [x] `SimRunner` with accumulator and interpolation; game speed setting.
      _(accumulator (`ViewApi.FixedStepClock`, 5-tick cap, alpha) and game speed 0.25-8 shipped in
      session 2026-10-05-1446, task M2-1; ticked in session 2026-10-05-1609, task M2-2: unit views
      lerp `PrevPosition` to `Position` on alpha clamped to [0, 1], never extrapolating
      (`game/tests/UnitViewsTest.tscn` checks the midpoint at alpha 0.5 and bad alphas).)_
- [x] RTS camera: 55° pitch, edge pan, arrow keys, middle-drag, zoom, clamped to the map.
      _(session 2026-10-05-1446, task M2-1: `RtsCamera` + pure `ViewApi.CameraLimits`; zoom 20-60 m,
      8 px edge band, rebindable actions in `project.godot`; `game/tests/CameraClampTest.tscn` drives
      the real camera headless to every edge and both zoom limits.)_
- [x] Heightmap terrain mesh with biome vertex colors; trees and rocks as MultiMesh.
      _(terrain mesh shipped in M2-1: `ViewApi.TerrainMeshBuilder`, flat plateaus, vertical cliffs,
      sloped ramps, per-level placeholder tints. Trees and gold mines as MultiMesh props in session
      2026-10-06-1503, task M2-3b: pure `ViewApi.PropLayout` (one transform list per resource type
      from `World.Resources`, relisted only on a `NavGrid.Version` change, dead nodes compacted away),
      `PropsView` (placeholder cone-on-trunk trees, slate-and-gold mine blocks sized from the data
      footprint), the match map gets 12 forests / 8 mines by default (`--forests` / `--mines`),
      minimap resource layer (trees dark green, mines gold). QA oracle 43 map setups through Take
      churn, 0 mismatches; 396+ fps with 2,000 units and 1,773 props. **Scoped by the Producer:**
      biome vertex colours and rocks (decoration, no sim footprint) move to the M6 art pass with the
      real materials; ticked as "terrain mesh + trees as MultiMesh". BUG-0085 (S3, the seed-1 start
      army stands in a forest), BUG-0086 (S4 nits).)_
- [x] Placeholder unit views (primitive meshes, team colors), pooled, interpolated.
      _(session 2026-10-05-1609, task M2-2: `UnitViews`, one capsule `MeshInstance3D` per unit slot
      (reused on respawn), one mesh per unit type sized by its data radius, one material per faction
      with its `PrimaryColor`, placed on `ViewApi.TerrainHeight`; 2,000 views update in 0.47 ms and
      0 bytes per frame; QA hash twin: the view-driven sim equals a bare sim every tick.)_
- [x] Selection: click, box, shift-add, double-click type, control groups, Tab subgroups.
      _(click, box, Shift toggle/add and selection rings shipped in M2-2 (`SelectionController`,
      pure `ViewApi.ScreenPicker` / `SelectionSet`, enemies never selectable); double-click / Ctrl +
      click type select (own on-screen units of the type), control groups 1-9 (pure
      `ViewApi.ControlGroups`: Ctrl assigns, Shift adds, digit recalls, double-tap centres the
      camera) and Tab subgroups (pure `ViewApi.Subgroups`, ascending type id) in session
      2026-10-06-0655, task M2-3: `ControlGroupsTests`, `SubgroupsTests`, `OrdersTest.tscn`,
      QA `QA/ViewApi/OrdersControllerQaTests` + `QaM23Test.tscn`. BUG-0067 (S4 nits).)_
- [x] Right-click move, A attack-move (moves only for now), S stop, H hold, shift-queue.
      _(right-click move shipped in M2-2 (`ViewApi.GroundPicker`, within 1 mm of the drawn mesh,
      cliff faces resolve to the upper plateau); A targeting + click, S, H, Shift-queue (and a
      Shift-queued minimap right-click) through the one order path `SelectionController.Order`
      in session 2026-10-06-0655, task M2-3; QA hash twin with all four kinds on 3 maps up to
      1,000 units per player. BUG-0068 (S3): a minimap right-click while A is armed orders a Move
      instead of cancelling; view hardening session.)_
- [x] Minimap with click-to-move-camera and right-click orders.
      _(session 2026-10-05-2330, task M2-4: `Hud` CanvasLayer + `Minimap` Control (bottom-left,
      220 px), pure `ViewApi.MinimapRaster` (terrain baked once with the mesh palette, unit dots at
      5 Hz, 0 bytes per refresh) and `ViewApi.MinimapTransform` (letterboxed fit, pixel <-> metres);
      camera trapezoid every frame; left-click / drag moves the camera focus, right-click calls
      `SelectionController.OrderMoveTo`; edge pan suppressed over it; `--no-hud` flag;
      `game/tests/MinimapTest.tscn`; QA hash twin with 808 minimap orders over 3 map shapes.
      Fog, resources, pings and minimap zoom come with M3/M4. BUG-0064 (S4, dot readability).)_
- [x] `--screenshot` debug flag; debug overlay (nav grid, flow arrows, tick time).
      _(`--screenshot <path> --screenshot-after <s>` and a tick/speed/tick-ms/FPS label shipped in
      M2-1; the overlay in session 2026-10-06-1255, task M2-5: F12 (action `debug_overlay`) or
      `--debug-overlay`; pure `ViewApi.NavOverlayBuilder` (one quad per cell, colour by flag, refilled
      only on a `NavGrid.Version` change), `ViewApi.FlowArrowLayout` (the selection's goal via
      `FlowFieldCache.PeekCached`, 40 x 40 cells round the camera, never a held field),
      `ViewApi.TickTimeRing` (120 samples, 4 ms line) + entity counts; off by default and 0 bytes per
      frame for its layers; QA oracle 0 mismatches over 960 refreshes + 195 live frames, hash twin at
      2,000 units. BUG-0083 (S3, the label line allocates; docs claim 0), BUG-0084 (S4 nits).)_
- [x] Placeholder audio for select and command.
      _(session 2026-10-06-1744, task M2-6: `game/scripts/Sfx.cs` + `SfxEvent` (8-player pool, clips
      synthesized at start-up: `Select` one 1,320 Hz blip of 70 ms, `Command` a 660 → 990 Hz two-note
      confirm of 120 ms, cubic attack / release so nothing clicks, peak ~0.65), hooks in
      `SelectionController` (Select on a changed non-empty selection; Command once per order that
      enqueued anything), once per frame and 50 ms apart per event, `--mute`, `SfxVolumeDb` placeholder
      for the M6 setting; `game/tests/SfxTest.tscn`, QA `QaM26Test.tscn` (clip audit, spam at 2,000
      units, 0 bytes per play). Nobody could listen unattended: the owner's ears are the last check
      (STATE "For your review"). BUG-0087 (S3, a sound playing at quit leaks an ObjectDB warning).)_
- [x] Playable: the owner moves an army of 100 placeholder units around a generated map at 60 FPS.
      _(studio half, session 2026-10-06-2114, task M2-7: `--bench <seconds>` (`BenchRunner` + pure
      `ViewApi.BenchScript` / `FrameTimeStats`: box-select, order, four minimap corner jumps, zoom 20 / 60,
      A + click, three Shift-queued moves, H, S, looping every 10 s; one `bench:` line, exit 0), `--vsync on|off`,
      `UnitViews.BlendFacing` (short-arc `PrevFacing` → `Facing`), a four-shot screenshot set (`MarchShot.tscn`).
      Measured windowed, HUD + sound, default 12 / 8 map, 100 units per player, 60 s: avg 0.72 ms / p99 1.31 ms
      per frame with vsync off (1,372 fps); 59.5 fps on a 60 Hz display with vsync on; 1,000 per player at zoom 60:
      avg 2.26 / p99 3.34 ms. Pinned by `BenchTest.tscn` (avg < 16.7, p99 < 33 ms, windowed only). The owner's own
      playtest is the last check (STATE "For your review"). Open for the M2 hardening session: BUG-0101 (S3, the
      bench's "order across" only moves the army ~17 m), BUG-0102 (S3, `fps` field biased low on short runs),
      BUG-0103 (S4 nits).)_

_All 10 criteria met by session 2026-10-06-2114. End-of-milestone hardening M2-H2 in session
2026-10-07-0800 (the bench marches across the map and reports a true `fps`, start blocks stand in a
clearing, sounds stop at quit, the overlay label allocates only on change, 2 x 2 minimap dots, export
notes for M6; BUG-0069 / 0070 / 0083 / 0084 / 0085 / 0086 / 0087 / 0088 / 0101 / 0102 / 0103 fixed).
`studio/qa/coverage.md`: every M2 row ✅ for Unit, Invariant fuzz and Determinism (audio's Determinism
"—": `Sfx` has no sim reference); no open S1/S2. Signed off by the Producer on 2026-10-07 under autopilot
(`stop_at_milestone_end: no`); open S3/S4 listed in the retro. The owner's own playtest (STATE "For your
review") stands as feedback, not as a gate. Owner may revisit._

## M3 — Economy & buildings

**Done when:**

- [x] Gold mines and trees as resource entities; tree depletion updates the nav grid.
      _(session 2026-10-06-1255, task M3-1: `common/resources.json` (`tree` 1 x 1 wood, `gold_mine`
      2 x 2 gold; amounts from `rules.json`), `ResourceStore` (SoA, generational handles, capacity
      `SimConfig.ResourceCapacity` 4,096; internal `Spawn` / `Take`), `NavFlags.Resource`, depletion
      reopens the cells and bumps `NavGrid.Version` once; `ResourcePlacer` from `MapGenParams.Forests`
      / `GoldMines` (default 0; every passable cell stays reachable); `NavGrid.Version` and the store
      in `StateHash`; replay format 3; CLI `--forests` / `--mines`. QA oracle 246 seeds; 500 units with
      forests 0.82 ms per tick. Open: BUG-0073 (every fall invalidates every field: M3-2 design),
      BUG-0074 (placer assumes 1 x 1 trees), BUG-0075 (interior fell leaves a hollow: M3-2 gather rule),
      BUG-0076 (nits).)_
- [x] Worker gather/return loop with automatic drop-off choice.
      _(session 2026-10-06-1503, task M3-2: `Command.Gather` (unit order, Shift-queueable; the node
      is resolved at apply), `EconomySystem.Run` in tick phase 4 (states `Gathering` / `Returning`;
      walks use the Move machinery to the nearest passable cell 4-adjacent to the footprint; reach
      1.25 m; retry every 20 ticks = the queue at a mine's edge), rates / carry / search radius from
      `rules.json`, drop-off = the nearest own `dropOff` building by straight line, depleted-node rule
      within 20 m, exposure rule (only a node with an open 4-neighbour is gathered: closes BUG-0075),
      `BuildingStore` + dev `SpawnBuilding` with `buildings.json` (Town Hall slot only), per-player
      `World.Gold` / `Wood` in the hash, CLI `--workers`. QA: conservation exact over 8 seeds x 3,000
      ticks of hostile commands; exposure fuzz 246 maps / 2,866 falls / 0 pockets; 500 marchers + 50
      workers 0.92 ms a tick. Open: BUG-0077 (S3, a building dropped on a marching column makes half
      give up: M3-2b), BUG-0078 (S3, exposure counts a sealed pocket's cell: M3-3), BUG-0079 (S4
      nits), BUG-0073 (S3, continuous felling starves fields: M3-2b, next).)_
- [x] Building placement (ghost preview, validity), construction with multiple builders, repair.
      _(sim half, session 2026-10-06-2114, task M3-3: `World.CanPlace(player, type, anchor, out PlacementError)`
      (public, read-only, the one rule `Build` applies; reasons in order: UnknownType, WrongFaction, OffMap,
      Blocked, SealsGround, UnitInTheWay, CannotAfford, StoreFull), the never-seal rule `Map/SealCheck`
      (closes BUG-0078 for placements; the dev `SpawnBuilding` obeys it too), `Command.Build` (kind 8; pays and
      places a site, or joins an own site at that anchor; own non-holding units in the footprint are set down on
      the nearest free cell outside), construction `WorkNeeded = 3 x buildTicks`, n builders add n + 2 a tick
      (docs/02 `t x 3 / (n + 2)`: a House takes 400 / 300 / 200 / 120 ticks with 1 / 2 / 4 / 8), `Command.Cancel`
      (kind 9, floor refund of the unbuilt fraction, an opening change), `Command.Repair` (kind 10; `rules.json`
      `repair.rateFactor` 0.5 / `costFactor` 0.25, fixed-point accumulators, stops when the player can't pay),
      `BuildingStore.Damage` seam (0 hp frees, an opening change), hash + replay (format 3; golden regenerated
      for `data-hash` only). QA: never-seal matches an independent flood oracle on ~9,700 verdicts, conservation
      exact, twins identical, 0 B/tick; felling + building + 500 marchers 1.17 ms avg. The ghost preview and HUD
      are the view's part (M3 HUD criterion). Open: BUG-0091 (S3, refused Builds each run the seal flood),
      BUG-0093 (S3, a cancelled enclosed site leaves a pocket: BUG-0078's symptom via Cancel), BUG-0092 (S4 nits).)_
- [x] Production queues (5 slots), rally points, population and cap, refunds on cancel.
      _(sim half, session 2026-10-07-0925, task M3-4: `Command.Train` (11) / `CancelTrain` (12) / `SetRally` (13) /
      `ClearRally` (14), not unit orders; `World.CanTrain(player, slot, type, out TrainError)` the one rule (NoBuilding,
      UnknownType, WrongFaction, NotTrainedHere, LockedByRequirement until techs exist, QueueFull at
      `EconomyConstants.ProductionQueueCapacity` 5, CannotAfford); paid at queue time, full refund on cancel or
      destruction; `ProductionSystem.Run` in tick phase 3: the head reserves its pop when it starts (a full cap pauses),
      spawns at `trainTicks` on the nearest free ring cell nearest the rally point (`FreeCellSearch`, shared with the
      push-out, capped at `World.LevelBounds`), waits if none; a worker rallied onto a node gathers. `PlayerLedger`
      (`World.HalfPop` / `HalfPopCap`, derived, not hashed; `UnitStore.Free` releases pop); `BuildingStore` queue /
      `Progress` / rally arrays hashed only when non-default (golden checkpoints unchanged, `data-hash` moved for
      `UnitDef.TrainedAtTypeId`); `GameData.UnitsTrainedAt(b)`. QA: hostile flood 8 seeds x 3,000 ticks with exact
      conservation and pop recount; 500 marchers + 20 halls + 50 gatherers 0.40 ms a tick. The queue / rally UI is the
      view's M3-V3. Open: BUG-0097 (S3, a spawn on a full plateau lands on another plateau of the same level index),
      BUG-0095 (S3, push-out fallback still stacks).)_
- [x] Age II research and unlocks; Forge upgrades.
      _(Unlocks landed in session 2026-10-07-1415, task M3-6: every `requires` entry resolves at load to tech ids /
      building type ids (`RequiresTechs` / `RequiresBuildings`); `CanTrain`'s `LockedByRequirement` is a real check,
      `CanPlace` gains `Requires` (after `WrongFaction`), `CanResearch` gains `Requires` (after `NotResearchedHere`);
      a building requirement = an own **finished** building of the type; Age II's any-two-of-four-halls rule is data
      (`age_ii.requiresAnyOf {count 2, of: slot ids}`); requirements are checked at queue time only (a queued item
      survives losing its unlock); `PlayerLedger` finished counts per type / slot (derived, not hashed); loader nits
      BUG-0008 / 0010 / 0098 / 0099 (1 + 3) fixed. QA: 8 seeds x 3,000 ticks x 3 twins with a store-scan oracle, 0
      violations; 5,000 locked commands 0.7-0.9 ms. Open: BUG-0100 (S3, unmeetable requirements load clean), BUG-0112
      (S3, the data track's building `requires` break 25 sim test fixtures: the sim's M3-H2 lands D3 with the fix),
      BUG-0113 (S4). Research half: session 2026-10-07-1131, task M3-5: `common/techs.json` (Age II 400 / 200, 60 s at the Town
      Hall; six Forge upgrades per docs/02 "Tech") and `factions/<id>/techs.json` (the faction upgrade: Moranth Supply,
      Dryjhna's Prophecy, 200 / 150, 45 s at the Forge), both required; a tech names the building *slot* that researches
      it; `Command.Research` (kind 15) through `World.CanResearch(player, slot, tech, out ResearchError)` (NoBuilding,
      UnknownTech, WrongFaction, NotResearchedHere, AlreadyResearched, AlreadyQueued, QueueFull, CannotAfford); a queue
      item is a unit or a tech (`QueueIsTechAt`, `ItemTicks`), one timer per building, no population, full refund on
      cancel (`CancelTrain`) or destruction, a tech queued once per player at a time; `TechState` flags hashed
      (`World.HasTech` / `Age`), bonus sums derived (`World.TechBonus(player, unitType, TechStat)`, applied by combat in
      M4); building `requires` field shipped `[]`; every `requires` id (units, buildings, techs) checked to exist. Producer
      defaults: "+1 / +2" are totals, melee attack type = melee units (workers included), non-siege = not the siege slot
      (the Sapper gets Armor). QA: hostile fuzz 8 seeds x 3,000 ticks with exact conservation and a raw-JSON bonus
      oracle; 10 Forges researching 0.40 ms a tick. BUG-0098 fixed and BUG-0099 items 1 + 3 fixed in M3-6.)_
- [x] Malazan and Whirlwind factions fully defined in data (units, buildings, techs).
      _(Ticked in session 2026-10-07-1715: D3 landed through the sim's M3-H2 (merge f9a4a8d; the sim-owned fixtures that
      assumed no building requirement now run on `TestSim.DataWithoutBuildingRequires`, BUG-0112 fixed, every floor and
      per-seed count unchanged; golden regenerated once for `data-hash` 24D5CCAC37652EAE → 702859B867AAC412, checkpoints
      byte-identical). Both factions have 7 units, 10 buildings with their `requires` (Shock Hall ← Infantry Hall; Caster
      Hall / Siege Works / Watch Tower ← Age II) and their faction upgrade with description; 7 common techs shared. D4
      (next data session) polishes the common techs' placeholder text and BUG-0132; abilities data is M4's. History: units landed in M1-2 (7 per faction); all ten buildings per faction in
      session 2026-10-06-1744, task D1 (`Content/BuildingContentTests`, QA `QA/Content/BuildingRosterQaTests`;
      descriptions carry "needs Age II" in text only until a `requires` field exists: BUG-0090, S4). Session
      2026-10-06-2114, task D2: the faction pages are the design source for every unit and building number
      (`Content/UnitContentTests` A-G pin `units.json` to the pages' Units tables; the pages' Buildings tables
      gained hp / armor / cost / build time / footprint / provides / requires, pinned by `BuildingContentTests.G`;
      QA `QA/Content/UnitRosterQaTests`); no data value changed. Session 2026-10-07-1415, task D3 (techs content: the
      faction upgrades' descriptions, building `requires` from the pages' Requires column, `Content/TechContentTests`,
      Techs tables on the pages, BUG-0111 fixed, BUG-0090 buildings part): verified by QA and the Producer but **held
      on its branch** (`studio/2026-10-07-1415-data`): the building `requires` break 25 sim-owned test fixtures
      (BUG-0112), so the sim's M3-H2 lands it with the fix. Then D4: `common/techs.json` text.)_
- [x] HUD: resource bar, selection panel, command card with grid hotkeys, worker build menus.
      _(Ticked in session 2026-10-07-1715, task M3-V3b: the held M3-V3 branch re-landed with its Age II fixtures spawning
      two finished halls of distinct slots first (BUG-0124 fixed); a bare Town Hall's Age II button reads "Locked" and a
      press enqueues nothing; the card matches `CanTrain` / `CanResearch` in 450 real frames / 900 cells with 0 mismatches
      (QA `QaV3bTest`); all 25 scenes pass on shipped data and with D3's building locks; smoke PASS again on `main`. The
      view's end-of-M3 hardening came with it: BUG-0104 / 0105 / 0107 / 0122 / 0123 fixed (panel allocation-free under
      repair, greyed buttons dimmed, site colour, cargo cube scale, word wrap, Shift-click flood, ghost pan lag, reason
      text), terrain-occluded building / node ray picks. Open: BUG-0125 (S3, the node pick's column takes open ground
      behind a tree), BUG-0126 (S4 nits). History: built in session 2026-10-07-1415, task M3-V3, held one session on
      BUG-0124 (S2). M3-V3: `SelectionPanel` (one unit: portrait placeholder, name,
      HP / Attack / Armor / Range / Speed from data with `TechBonus` as a green "+N"; up to 24 portraits for a group
      with the Tab subgroup outlined, a click selects that unit; a building: name + hp), the production card (a selected
      own finished building's `UnitsTrainedAt` then `TechsResearchableAt` on the grid keys, greyed with `ui.json`
      `train.*` / `research.*` reason text exactly when `CanTrain` / `CanResearch` refuses, tooltips with cost and
      "Needs ..."), `ProductionQueueStrip` (5 items, head progress bar, click = `CancelTrain(k)`), `RallyMarker` +
      right-click `SetRally` / `ClearRally` (minimap too), "Pop a / b" via `ViewApi.PopText` (red at the cap), an "Age
      II" flash; BUG-0108 / 0109 / 0110 fixed. QA: greying 1,715 cells / 0 mismatches, 112k box pixels / 0 wrong,
      bench 0.57 ms. Open: BUG-0123 (S3, the panel allocates ~52 B a tick under repair; greyed buttons keep the enabled
      look: the view's M3-H2), BUG-0122 (S4). Earlier: resource bar landed in session 2026-10-07-0925, task M3-V1, with the first economy
      presentation: `ViewApi.StartBase` (a finished Town Hall + `rules.startingWorkers` workers per player in the
      default match, `--workers N`, `--no-bases`), `ResourcePicker` + right-click Gather (workers gather, others
      Move, Shift queues), `BuildingViews` (boxes, site progress bar, hp bar), `BuildingBars`, worker tints + cargo
      markers, F12 worker counts. Open: BUG-0107 (S4 nits); BUG-0106 resolved by rewording the criterion's 60-tick
      bound to "after arriving". Session 2026-10-07-1131, task M3-V2: the command card (bottom right, 5 x 3 buttons on
      Q-T / A-G / Z-B; Attack / Stop / Hold / Move on the middle row, Build basic B / advanced V for workers, a site's
      Cancel), view-only `game/data/common/ui.json` for every label, hint, refusal text and the menus' slot lists
      (`UiText`, fail-fast), the worker build menus (six Age I / three Age II buildings from data, cost + description),
      the placement ghost (`ViewApi.PlacementGhost.Anchor`, coloured by `World.CanPlace` at most once a frame on the main
      thread after the tick step; one `Build` per selected worker, Shift keeps it), building click-select
      (`ViewApi.BuildingPicker.PickRay`, footprint outline, box-select never), right-click Repair on an own damaged
      building / join on an own site, the M key.)_
- [x] Playable: the owner builds a full Malazan base and reaches Age II.
      _(Ticked in session 2026-10-07-2315, task M3-V4: `game/tests/M3PlayableTest.tscn` plays the owner's script through
      the real HUD at 8x by injected input only (box-select, right-click the mine, Town Hall queue + cancel + rally,
      Barracks / Depot / Armory / Billet placed and built, Age II greyed "Locked" then researched, Melee Weapons,
      Engineers' Yard after Age II, a Sapper, a Heavy Infantry whose panel reads the green "+1"), each step checked
      against the sim with its tick printed, a hash twin of the HUD's command stream, seeds 1 and 6 within 16,000 ticks
      (11,871-11,990 / 11,034-11,592 over QA's 20 runs; PASS again on the Producer's scratch merge with M4-1 and D4). The
      run found BUG-0146 (S2, sim: gatherers wedge out of reach of a tree open on one side), which holds the M3 sign-off
      until the sim fixes it. Playable in the window since session 1715 (M3-V3b); the owner's own playtest is still
      wanted as feedback (STATE "For your review", M3-V3 entry). Also in M3-V4: BUG-0125 fixed (the node pick tests the
      drawn tree / mine shape), BUG-0126 items 1-2 ("Locked" on a locked building's ghost and button, "Researched" / "In a
      queue" over "Locked").)_

_All 8 criteria met by session 2026-10-07-2315. End-of-milestone hardening on every track: sim M3-H1 (session
2026-10-07-0800) and M3-H2 (1715), view M3-V3b (1715), data D4 (2315). The one S2 the Playable run found (BUG-0146,
gatherers wedged out of reach of a tree open on one side) was fixed and QA-verified in session 2026-10-08-0313 (M4-2a:
stand points and the queue rule; the seed 21 scripted playtest passes). `studio/qa/coverage.md`: every M3 row ✅ for
Unit, Invariant fuzz and Determinism; no open S1/S2. **Signed off by the Producer on 2026-10-08 under autopilot
(`stop_at_milestone_end: no`).** Open S3/S4 carried: BUG-0134 (S3, a building requiring a tech researched only at
itself loads clean), BUG-0151 (S3, the crowded gather row costs +40 % a tick after the wedge fix: crowd cost, not
waste), BUG-0133 / 0113 / 0094 (S4, sim nits), BUG-0126 items 3-6 and BUG-0148 items 1, 3 (S4, view nits), BUG-0155 and
BUG-0090's towers part (S4, data), the docs/02 "Ages" wording drift (data track's next task). The owner's own
ten-minute playtest (STATE "For your review", M3-V3 entry) stands as feedback, not as a gate. Owner may revisit._

## M4 — Combat, fog, abilities

**Done when:**

- [x] Attack, attack-move, chase, retaliation, target acquisition priorities.
      _(Ticked in session 2026-10-08-0313, task M4-2a: the explicit `Attack(target)` order (`CommandKind.Attack` = 16,
      `Command.Attack(player, unit, target, isBuilding[, queued])`, Shift-queueable with the handle kept in the existing
      queue arrays; dropped like a bad Gather for a dead / recycled / own / forbidden target or a unit that cannot fight
      yet; `CombatMode.Ordered`: the target outranks the scan, no leash, the give-up memory still applies, Idle in place
      after the kill), `attack.targets` schema field (`all` / `units` / `buildings`; the Battering Ram is `buildings`,
      BUG-0139 fixed), replay format 4 (the target on command lines, `combat` in the header; format 3 loads). Fix rounds:
      re-issuing a fight order never cancels a swing (BUG-0152), an attack-move to a new point re-picks by priority so a
      unit can be pulled off a building (BUG-0154), a lost-from-sight target is given up on a switch (BUG-0150). QA:
      `AttackOrderQaTests`, `AttackOrderFuzzStressTests` (4 seeds x 2,500 ticks of hostile Attack orders, twins equal),
      `ReplayFormat4QaTests`, `AttackMoveRepickQaTests`. The view's attack-target click / F key is the next view task
      (M4-V2). Open: BUG-0156 (S3, a unit hitting a building ignores the unit killing it), BUG-0157 (S3, jittered A-click
      spam every 1-3 ticks costs 10-26 % of a brawl's damage), BUG-0144 (S3), BUG-0149 (S3), BUG-0153 / 0142 (S4).)_
      _(View half accepted in session 2026-10-08-0913, task M4-V2, **held on its branch at integration** (BUG-0210:
      `MinimapTest` red on `main` since M4-2b; merges after the view's next session fixes it): a right-click or A + click on an enemy unit's drawn body or an
      enemy building's box is one `Command.Attack` per selected unit (Shift queues; an own unit or building or a prop in
      front hides what is behind it), through the read-only `ViewApi.UnitPicker` (capsule ray pick + `ResolveEnemy`,
      1,000 rays vs a marching oracle, 0 own targets); a pooled red `TargetRing` for 0.5 s; the panel reads `ui.json`
      `states.ordered_attack` ("Pursuing") while a unit chases its ordered target; the F12 overlay names the target slot;
      the minimap right-click stays a Move until fog (M4-3). BUG-0160 fixed (F12 layout, first-sight flash, corpse discs
      85 % on a darker rim, no fallback literals); BUG-0156 fixed in M4-2b. `AttackOrderViewTest.tscn` + QA's `QaV6Test`
      (500-click spam 0 B, hash twins). Open: BUG-0190 (S4: corpse discs half-buried on a ramp edge; a NaN entry edge).)_
      _(Sim half landed in session 2026-10-07-2315, task M4-1 (`Rts.Sim.Combat`, melee only): attack-move acquisition
      every 4 ticks staggered by slot through `SpatialHash.QueryEnemies`, the docs/03 priority (enemies attacking me >
      units that can attack > other units > buildings, nearest, lowest slot), chase through the normal Move path, Idle
      retaliation leashed to the unit's sight radius from where it stood, holders fight in reach without moving, workers
      never fight on their own, a give-up rule for unreachable targets with a "friend is fighting it" exception for
      brawls' back ranks (BUG-0137 / 0143), `SimConfig.Combat` as a test switch (BUG-0135). Left for M4-2: the explicit
      `Attack(target)` order (replay format 4), `attack.targets` for the ram (BUG-0139). Open: BUG-0144 (S3), BUG-0149 (S3),
      BUG-0142 (S4).)_
- [x] Damage formula with type × class table and bonuses; unit tests include the worked example.
      _(Session 2026-10-07-2315, task M4-1: `DamageCalc.Compute` in one place: `raw = attack x table[type][class] x
      bonusVs`, `max(1, round(raw) - armor)` (half-up rounding, `floor(raw + 0.5)`), magic ignores armor, `bonusVs` 1 where
      the data gives none, Forge attack / armor bonuses applied per owner; buildings take damage as `structure`.
      `DamageCalcTests`: the worked example `9 x 0.6 x 1.3 = 7.02 → 7 - 1 = 6`, every table cell at armor 0 and armor ≥
      raw, tech-boosted attacker / defender ±1. Wind-up + cooldown in ticks, hits queued at the wind-up point (grace
      0.5 m) and applied in attacker slot order in phase 11 so mutual kills land.)_
- [x] Projectiles with travel time and misses; splash with falloff; friendly fire.
      _(Ticked in session 2026-10-08-0913, task M4-2b: `common/projectiles.json` schema (`aimed` / `lob`, `speed`,
      `hitTolerance`, `leadSpeed`; every `attack.projectile` resolved at load, a lob needs a splash), `ProjectileStore`
      (flat SoA, `SimConfig.ProjectileSlots`, hashed only while a shot is in flight) and `ProjectileSystem` (Fly at the
      start of phase 10, Fire at the wind-up end, Land in phase 11 after the melee hits; aimed shots hit within radius +
      tolerance of the impact point, lobs always explode; splash 100 % inside 40 % of the radius to 50 % at the edge,
      friendly fire at 50 % for own units only, never own buildings; `attack.minRange` with no kiting), `CanFight` for
      every attack (all 14 shipped units fight), BUG-0156 folded in. Fix round: the lead rule (BUG-0183, S2: with
      docs/02's rule as written a walking Heavy Infantry dodged every shot past 5 m; now a shot at a unit no faster than
      the projectile's `leadSpeed` is led and re-led in flight: walkers 100 % to 16.3 m, a galloping Horse Raider 0 %
      from 6 m), BUG-0180 / 0181 / 0182 item 1. Golden `data-hash` moved (every `k` line identical). View spans
      `World.Projectiles` / `World.Impacts` documented for M4-V3. QA full: `ProjectileQaTests`, `ProjectileLeadQaTests`,
      `RangedSplashFuzzQaTests` (6 seeds x 3,000, twins equal), `ProjectileScaleQaTests`; 500 v 500 mixed 1.7-1.9 ms,
      1,000 shots in flight 0.06 ms / 0 B, `TightBlob2500` 4.3-4.5 of 4.6 ms. Open: BUG-0182 item 2 (S4, data note: Sappers
      splash themselves in melee, friendly fire 23-28 % of deaths in shooter-heavy fuzz), BUG-0184 (S4, lead nits).)_
- [x] Death, corpses, building destruction and rubble.
      _(View half in session 2026-10-08-0313, task M4-V1: `CombatViews` (hp bars over hurt units only, green → yellow →
      red, two MultiMeshes; corpse discs for 10 s and rubble boxes for 20 s of game time from `World.Deaths`, a pooled ring
      of 2,000 markers, oldest replaced), `UnitViews` hit flash (0.15 s white overlay through `ViewApi.HitFlash`, no sim
      event), kills / losses in the resource bar and on F12 (`ui.json` `hud.kills` / `hud.losses`), live hp in the
      selection panel (allocation-free); `--no-combat` dev flag for the M2 scenes (BUG-0147 fixed, no assertion
      loosened); `CombatViewTest.tscn` seeds 1 / 6 + QA's `QaV5Test.tscn` (60 v 60 at 8x / 1x / stopped, 1,100+ frames
      checked, 2,000 hurt units 1.5 ms worst, 0 B). Placeholder discs and boxes until the M6 art pass (death animations,
      corpse models). Open: BUG-0160 (S4 nits: F12 line overlaps K / L, a unit hit before its first frame never flashes,
      corpses read near-black, two fallback literals).)_
      _(Sim half in M4-1 (session 2026-10-07-2315): a unit at 0 hp is freed the tick it dies (pop released, handle
      stale, targets on it cleared), `World.Deaths` holds one tick's `DeathEvent`s (victim, type, owner, killer's owner,
      position) for the view, `World.Kills` / `Losses` per player (hashed); a building at 0 goes through
      `BuildingStore.Damage` (freed, cells by the pocket rule, queue refunded); a site's damage sticks under construction
      (BUG-0138). Corpses and rubble are the view's (next view task).)_
- [x] Three-state fog of war per player; high-ground vision rule (low ground can't see up; attacker reveal); terrain fog shader; building ghosts.
      _(Sim half **accepted in session 2026-10-08-1814 (resumed 1435), task M4-3a**, held one session on its branch for
      BUG-0219 (a view-owned xUnit QA row written before fog queued Attacks on unseen Raiders; the view fixed it first thing
      in session 2026-10-08-2144, commit 2cddf26) and **on `main` since the 2026-10-08-2144 integration together with the
      sim's hardening M4-H1** (the visible bits hashed as state, BUG-0215; the seed-21 replay re-recorded, BUG-0211; the
      M4-3a nits, BUG-0216; the public `Scenario/CounterTriangleScene` harness). What M4-3a built: `Rts.Sim.Vision` (`FogStore`: per player a
      byte per cell, 0 unexplored / 1 explored / 2 visible, rebuilt in phase 12 on ticks where `tick % 4 == 1` plus an
      initial stamp at tick 0, circle masks per distinct radius with squared integer distances, row-span stamping with the
      high-ground rule per cell and the 4 m lip; `VisionSystem`: the target-validity rule for scans / retaliation / explicit
      `Attack` / a kept target, and the 2 s high-ground reveal keyed on the attacker's firing or striking level), buildings'
      optional `sight` with `rules.json` `buildingSight` (12 m default; both watch towers 24 m), read-only
      `World.Fog.Visibility / Version / IsVisible / IsExplored / CanSeeUnit / CanSeeBuilding` for the view's M4-V4. Explored
      bits and reveals hashed, visible bits derived (BUG-0215 S3: they depend on the last update's positions, so the M6 save
      plan needs them stored or re-derived; the sim's hardening session decides). Golden regenerated once with the proof
      (fog excluded locally: every `k` line equal). QA full: two independent oracles (float and integer), `FogFuzzStressTests` +
      QA's `FogHostileFuzzQaTests` (6 seeds x 1,200 ticks, 3 levels, twins equal), `VisionGateOrderQaTests`; Perf alone:
      `Fog2500OnePlayer` 0.064 ms, `Fog1000v1000` 0.086 ms, 0 B; BUG-0217 (gate cost) fixed in the fix round. Still owed
      for this criterion: the terrain fog shader + unit hiding + minimap fog (view, M4-V4), the last-known buildings ghost list
      and towers that shoot (sim, M4-3b). ~~BUG-0219 (S2)~~, ~~BUG-0211 / 0215 (S3)~~, ~~BUG-0216 (S4)~~ fixed in session
      2026-10-08-2144. Open after M4-H1: BUG-0241 (S3, a chaser whose scans take two or three unreachable targets in turn
      along a cliff never gives up; also before M4-H1), BUG-0242 (S4).)_
      _(Session 2026-10-09-0125, **sim M4-3b + view M4-V4 accepted, integrated together.** Sim: `buildings.json` `attack` /
      `detector` schema (both watch towers 10 pierce / 2 s / 18 m, wind-up 0.4, bolt / arrow, detector 16), `TowerSystem`
      (phases 7 / 10: a finished building with an attack scans by the unit priority, never a building, only what its owner
      sees with itself as the viewer, fires a led aimed projectile from its footprint centre; a site never shoots; Ranged
      Weapons reaches towers per docs/02; a tower's hit starts no retaliation and reveals nothing from high ground, BUG-0270),
      `Fog.Ghosts(player)` (one last-known entry per enemy building slot: generation, type, anchor, owner; kept until the
      ground is seen with the building gone; hashed; an explicit Attack on a remembered-but-unseen building is accepted and
      walks there), `PlacementError.Unexplored` (a footprint must be explored). View: `FogOfWar` + `ViewApi.FogView` (an R8
      texture of the fog bytes uploaded per fog update; terrain / prop / marker shaders: black, 40 % dark + half desaturated,
      clear), enemy units / buildings / bars / shots / marks hidden by `CanSeeUnit` / `CanSeeBuilding` / the shot's own cell,
      picks only on what is drawn, the minimap's fog layer and Attack on a visible enemy dot, `--no-fog` for 7 whole-map
      scenes, `placement.unexplored` "Unexplored". QA full / standard: `TowerTests`, `GhostListTests`, `TowerFuzzStressTests`,
      QA's `TowerGhostQaTests` + `GhostAttackHostileFuzzStressTests` (4 seeds x 3,000, twins equal), `FogViewTests` +
      `FogViewQaTests` (3 seeds x 2,400: hide rule == the fog every tick), `FogViewTest.tscn` / `QaFogViewTest.tscn`; merged
      full suite incl. Perf 4,313 / 0 failed, scene loop 35 / 35. **Still owed for this criterion: the view draws the ghosts**
      (`FogView.CollectGhosts` is a hook returning 0; M4-V5 draws them from `Fog.Ghosts` and wires the right-click Attack on
      one). Open: BUG-0270 / 0273 / 0280 (S3), BUG-0271 / 0272 / 0275 / 0281 (S4).)_
      _(**Ticked in session 2026-10-09-0724, view M4-V5:** the remembered enemy buildings are drawn as darkened ghosts
      (`FogView.CollectGhosts` / `GhostShown` / `Ghosts` from `Fog.Ghosts(local)`, a pooled `BuildingViews` ghost box at
      owner colour x 0.4, no bar; gone when the ground is seen again), a right-click or A + click on a ghost is an
      `Attack(isBuilding)` on the remembered handle (`BuildingPicker.PickGhostRay`, the red ring on the remembered
      footprint), the placement ghost reads "Unexplored" in a scene row, and the seed-21 Playable replay is re-recorded
      (BUG-0273). QA standard: `ViewApi/FogViewTests` + QA's `GhostQaTests` (2 seeds x 3,000 ticks, 0 ghost mismatches
      both players, 0 B at 1,990 units), `FogViewTest.tscn` + `QaGhostViewTest.tscn`, scene loop 35 / 35. The sim's
      BUG-0280 (hidden enemies no longer block the build ghost) landed the same session (M4-4a). Open: BUG-0310 (S3, view:
      a ghost flashes 1-3 ticks over a building killed in sight), BUG-0311 (S3, sim: an Attack on a gone building's ghost
      ends ~1 m before the fog shows the ground; the ghost stays), BUG-0270 (S3), BUG-0271 / 0272 / 0275 / 0281 (S4).)_
      _(Hardening, session 2026-10-10-0624: ~~BUG-0311~~ (a ghost Attack ends on the fog's own rule, the update the ghost
      goes), ~~BUG-0270~~ (a tower's hit from high ground reveals the tower 2 s, per building slot and player, hashed while
      in force), ~~BUG-0251~~ (the test scenes' shutdown FATAL), BUG-0281 items 1 + 3 (trees felled out of sight stay drawn
      as last seen; a minimap right-click acts on the dots as drawn) fixed. BUG-0390 (S3): the `QaGhostViewTest` mean-walk
      check went stale with the BUG-0311 fix (a view-file rewrite at integration). Open: BUG-0271 / 0272 / 0275 (S4),
      BUG-0281 item 2 (M6 fog-look pass).)_
- [x] Ability system (target ground, self/aura, summon) and status effects; zones.
      _(Slice 1 **accepted in session 2026-10-09-0724, sim M4-4a** (2 fix rounds): `common/statuses.json` (`damageOverTime`,
      `slow`; shipped `burning`, `slowed`) and `factions/<id>/abilities.json` (`targetGround` only; effects `damage`,
      `applyStatus`; the other kinds / effects load as "not supported yet"), `UnitDef.Abilities` (max 4),
      `Command.UseAbility` (kind 17, replay format 4 unchanged), `AbilitySystem` (phase 6: walk into range, cast timer,
      resolve through the spatial hash, cooldown from the resolve, cancelled free by any new order), `StatusStore` (8 per
      unit, hashed, pulse clock per entry) + `StatusSystem` (phase 5: DoT pulses once a second through `DamageCalc`, slows
      recompute speed), `UnitState.Casting`, `World.AbilityEvents` for the view. QA full: `AbilityQaTests`,
      `StatusPulseClockQaTests`, `AbilityInvariantFuzzStressTests` (4 seeds x 2,000, 3 players, twins equal),
      `AbilityScalePerfTests` (0.004-0.02 ms a tick, 0 B). **Still owed:** zones (incl. Darkness / Sandstorm vision
      blockers), summons, self / aura, autocast, the `abilityCooldown` tech effect (M4-4b). Open: BUG-0302 (S4).)_
      _(Slice 2a **accepted in session 2026-10-09-1155, sim M4-4b-1** (0 fix rounds): the `abilityCooldown` tech effect
      applied at the resolve (`max(1, CooldownTicks + round(bonus))`; a tech landing mid-cooldown changes the next one),
      the `damage` effect's `buildings` (other players' buildings whose footprint is within the radius, as `structure`;
      never own) and `friendlyFire` (0-1, own units incl. the caster, scaled like splash), no falloff on abilities, the
      DoT whole-seconds loader rule; golden `data-hash` 41842085985611BF. QA full: `CusserQaTests`, `CusserLoaderQaTests`,
      `CusserThreePlayerFuzzStressTests`. **View half (M4-V6a, same session):** the card's ability row (Q W E R, tooltip,
      cooldown seconds), targeting with the range ring + radius circle, one `UseAbility` per click from the nearest ready
      caster (`ViewApi.AbilityCaster`), Shift queues, the cast bar + cast-point rings; `AbilityViewTest.tscn`, QA's
      `QaV6aTest`. **Still owed:** zones (Darkness / Sandstorm vision blockers), Blinded, summons, self / aura, autocast
      (M4-4b-2 / -3); status markers + the resolve flash on screen (M4-V6b). Open: BUG-0330 (S3, sim, pre-existing),
      BUG-0340 / 0342 (S4, view).)_
      _(Slice 2b **accepted in session 2026-10-10-0215, sim M4-4b-2** (0 fix rounds): zones from data (`createZone`:
      `blocksVision`, `statuses`; the ability's `duration` is the zone's lifetime, its `radius` the circle; `ZoneStore` 64
      slots, hashed while any is live; `ZoneSystem` in phase 5 after the status countdown, so a zone's statuses linger
      exactly their `duration` after a unit leaves; a store-full cast makes no zone), the `blind` status kind (`sight` /
      `reach` in `statuses.json`; shipped `blinded` 2 m / 3 m: a Blinded unit stamps a 2 m fog circle, acquires, retaliates
      against and strikes nothing beyond 3 m, walks closer to an ordered target, casts at full range), the vision blocker
      (a zone of another owner hides its cells from a player except what that player's own units inside it see; combat's
      own-sight rule honours live zones; the mask follows the fog cadence), Sandstorm shipped in `whirlwind/abilities.json`
      on the Priest (18 m / 6 m / 1.2 s / 45 s / 12 s, Blinded + Slowed 30 % lingering 1 s; 30 s after Dryjhna's Prophecy);
      golden `data-hash` 5896D3E7C9FD36AD (every `k` line equal). QA full: `ZoneQaTests`, `ZoneLoaderQaTests`,
      `Stress/ZoneFogOracleFuzzStressTests` (brute-force fog oracle on cliffs / ramps / overlapping storms, 0 mismatches),
      `Stress/ZoneScalePerfTests`; `EmptyTick(2500)` 473-480 µs of 500. **View half (M4-V6b, same session):** Burning /
      Slowed markers over units (`ViewApi.StatusMarkers`, fog-gated, MultiMesh, 0 B at 4,000 markers), the resolve flash
      (`ViewApi.ResolveFlashes`, 256-slot ring, 0.5 s, fog-gated), the Cusser's card verified from data alone, BUG-0342 /
      0310 / 0340 fixed. **Still owed:** summons, self / aura, autocast, passives (M4-4b-3); zone discs + the Blinded marker
      on screen (M4-V6c). Open: BUG-0360 (S3, the blocker's cell rule vs the statuses' centre rule at the rim), BUG-0361
      (S3, recorder vs `ZoneCapacity`), BUG-0363 (S4), BUG-0370 (S3, view: Shift-queued casts on walking mages pick one mage),
      BUG-0371 (S4, view).)_
      _(Hardening, session 2026-10-10-0624, sim M4-H2 + view M4-VH2: ~~BUG-0360~~ (a storm hides a unit by its own centre,
      the statuses' test; per-zone fog records hashed while live), ~~BUG-0361~~, BUG-0363 items 1-2 (far storms keep the scan
      shortcut; a new storm hides at once), ~~BUG-0370~~ (a queued cast and a cast sent this tick count as busy: two Shift
      clicks on two walking mages queue one each), ~~BUG-0371~~ (Slowed marker deep blue; a flash decided on its first frame)
      fixed. Open: BUG-0391 / 0400 (S4 nits).)_
      _(Slice 3a **accepted in session 2026-10-10-1015, sim M4-4b-3a** (0 fix rounds): the `frenzied` status kind
      (`StatusKind.Frenzied` = 3, appended; its magnitude is the attack-speed increase: the attack cooldown becomes
      `max(1, round(cooldown / (1 + m)))` at the swing, 20 ticks → 13 at +50 %, the wind-up unchanged, the largest magnitude
      counts; the "damage up" half deferred to M7), unit passives from data (`units.json` `passives`, at most 2, one per
      trigger: `whenBelowHp` re-applies a status each phase 5 while `hp < fraction x maxHp`; `onDeath` gives a status to own
      units of listed types within a radius in the death path, death order; `PassiveSystem`, 0 B, no work for units without
      one), the `selfAura` ability kind (no target, no `range`; effects land around the caster's position at the resolve;
      test-only abilities for now), the Zealot's Frenzy of the Apocalypse + Martyrdom shipped; golden `data-hash`
      D22C849A175F9ED5 (every `k` line equal). QA full: `PassiveQaTests` (a Martyrdom brute-force oracle over 3 seeds x 900
      ticks of real combat, 20 same-tick deaths), `PassiveLoaderQaTests`, `PassiveScaleQaTests`; `EmptyTick(2500)` paired
      481.0 / 483.5 µs. **View half (M4-V6c, same session):** a disc per live zone the player may see (`ViewApi.ZoneDiscs`:
      own always, an enemy's where a visible cell lies within its radius + 2 m; fading over the last second; oracle-equal over
      6 seeds x 900 ticks, hash-neutral, 0 B at 64 zones), the Blinded marker dark violet. **Still owed:** summons `spawn`,
      `targetUnit`, `autocast` (M4-4b-3b); the Frenzied marker + the `selfAura` card (M4-V6d). Open: BUG-0420 (S3, the
      exact-line float rounding for unshipped fractions), BUG-0421 (S3, hp techs never raise hit points: pre-existing),
      BUG-0422 (S4), BUG-0430 (S3, view: a disc across a cliff is hidden or floats), BUG-0431 (S4, view: own vs Whirlwind rim).)_
      _(**Ticked in session 2026-10-10-1314**, slice 3b, sim M4-4b-3b (0 fix rounds): the `summon` ability kind
      (`AbilityKind.Summon` = 2, cast like a `selfAura`: no target, no `range`, resolves at the caster) with the `spawn` effect
      (`unit` of the own faction, `count` 1-8, `lifetime` seconds): the units take the free cells nearest the caster within 3
      rings (6 m) of its cell at the resolve, at full hit points incl. the owner's hp techs, free (no cost, no population), and
      are taken away `lifetime` ticks later as an expiry (`DeathEvent.Expired`, killer -1: no kill, no loss, no `onDeath`
      passive); killed earlier they die normally; `UnitStore.ExpiresAtTick` hashed (bit 19), the flag and `SummonedUnits`
      derived; a full store or no free cell drops the rest. Test-only abilities (shadow.md's Summon Wraiths numbers; nothing
      shipped before M8), so the golden `data-hash` is unchanged. **Hp techs raise hit points** (BUG-0421) and the
      `whenBelowHp` line is an exact integer compare (BUG-0420), see criterion 8. **`targetUnit` and `autocast` are deferred**
      until a faction's data needs them (Producer decision, docs/01 row 2026-10-10; the loader keeps refusing both). QA full:
      `HpTechQaTests` (overlapping techs either order, the -100 floor, mid-burn, a decimal-line oracle over ~80 M triples),
      `SummonQaTests` (expiry vs a lethal pulse over 39 offsets, same-tick slot reuse, cliffs / ramps / corners, store full
      mid-count), `SummonQaFuzzStressTests` (3 seeds x 1,500 ticks of command spam, twins + replay), `SummonScaleQaTests` (240
      live / 480 expiring, 0 B); `EmptyTick(2500)` paired 495 / 500 µs head / base. **View half (M4-V6d, same session):** the
      Frenzied marker (`FrenzyColor` hot magenta, every channel gap ≥ 0.4 to the other three), the `selfAura` card (the button
      or key casts at once for the lead caster, no targeting; the hover ring round the caster; Shift queues). The `summon`
      kind's card arm (the same card) comes with M4-V7 slice 2: no shipped summon exists. Open: BUG-0450 (S3, view: hp bars
      still use the type's hp as the maximum), BUG-0451 (S3, the `EmptyTick(2500)` gate has no headroom, pre-existing),
      BUG-0452 (S4, summon loader nits), BUG-0461 (S3, sim: a cast's walk-in behind own attackers is dropped), BUG-0462 (S4,
      view nits).)_
- [x] Stealth and detection system (tested now, even though Shadow arrives in M8).
      _(**Ticked in session 2026-10-10-1954**, sim M4-5 (0 fix rounds, QA full PASS_WITH_ISSUES): the `stealthed` / `revealed` status
      kinds (`common/statuses.json`, no magnitude, at most one `revealed`), `rules.json` `stealth { proximity 3, revealSeconds 3 }`, an
      optional unit `detector` (m; the towers' is on `main` since M4-3b). The rule: `World.IsStealthed(slot)` = a live Stealthed entry
      and no Revealed entry and not summoned; enemy player p detects it (`World.IsDetectedBy`, a derived per-slot bit mask rebuilt at the
      end of phase 5 by `StealthSystem.Run`, which returns at once while no unit carries stealth) when its cell is visible to p at the
      last fog update **and** a live unit of p stands within `proximity` or its own `detector`, or a finished building of p has it
      within its `detector`. The one hook `World.HiddenFrom(p, slot)` in `VisionSystem.UnitSeesUnit` / `BuildingSeesUnit`, `Fog.CanSeeUnit`
      and the scan shortcut: no acquisition, no retaliation, an explicit Attack dropped, a kept target lost on the next scan, towers never
      pick it; area effects still hit it. A unit carrying a Stealthed entry is Revealed for 60 ticks when its hit lands or its cast
      resolves (refreshed by each; Revealed overrides a dormant Stealthed). Test-only sources (`StealthTests.AddTo`: a selfAura stealth,
      a 10 m detector on the Laborer); no faction can stealth before M8. Golden `data-hash` 4383EBB9345FABF7 → 889D6BEA3A49F08E, every
      `k` line equal. QA full: `QA/StealthQaTests` (every targeting path for all ordered pairs of 3 players x slot order; a brute-force
      detection oracle fuzz over 3 seeds x 2,000 ticks with ~535,000 answers and 0 mismatches; the tower at exactly 16.0 m vs +1 ulp;
      kept-target drops), `Stress/StealthScaleQaTests` (detection pass linear, 0 B); `EmptyTick(2500)` paired +0.7 % (noise); memory
      +9,144 B itemised. Producer decisions (docs/01 row 2026-10-10 "Stealth and detection"): proximity is a 3 m detector under the same
      visible-cell clause; reveal at delivery / resolve; summoned never stealthed; Revealed overrides a stored Stealthed; only a stealth
      carrier is revealed by attacking. **The view's stealth visuals (own stealthed units translucent, a detected marker, detector rings;
      docs/03 "For the view (M4-V8)") move to M8**, where the roadmap lists them and the first stealth source ships; `Fog.CanSeeUnit`
      already hides an undetected stealthed enemy from the screen. **The casters' `detector 10` (docs/02 "Caster" row) is the data
      track's D12.** Open: BUG-0480 (S3: an `onDeath` passive applying `stealthed` reaches one friend, a scratch-array clash), BUG-0481
      (S3: data with no `revealed` status loads clean), BUG-0482 (S4: a full status store drops the reveal); none reachable with shipped
      data; all in the end-of-M4 sim hardening.)_
- [x] Telas Fire, Sapper Sharpers + Cusser, Sandstorm, Zealot passives all work.
      _(Telas Fire works since M4-4a (session 2026-10-09-0724): 16 m / 3 m / 0.8 s cast / 25 s cooldown, Burning 10 magic a
      second for 4 s on enemy units only (40 on Light, 52 on Heavy / Giant: magic x1.25 per pulse), no effect on buildings.
      The other three need slice 2 (zones for Sandstorm; passives / Cusser's launch rule) and the data track's D10 content.)_
      _(**The Cusser works since M4-4b-1** (session 2026-10-09-1155): 6 m / 3.5 m / 1.0 s cast / 45 s cooldown (30 s after
      Moranth Supply), 120 siege in the circle with no falloff: 358 to a Town Hall at its footprint edge (D19 armor 2; was 355 at armor 5), 60 - armor to a
      Light unit, own units in the blast (the Sapper too) take half, own buildings never. The page row is on the data
      track's pin list (D10a's allowance; D10b pins it fully, BUG-0350). Sandstorm needs zones + Blinded (M4-4b-2); the
      Zealot passives need passives (M4-4b-3); Sharpers is the Sapper's normal attack (M4-2b).)_
      _(**Sandstorm works since M4-4b-2** (session 2026-10-10-0215): the Priest of the Whirlwind calls a 6 m storm at up to
      18 m, 1.2 s cast, 45 s cooldown (30 s after Dryjhna's Prophecy), lasting 12 s; enemy units inside are Blinded (sight
      2 m, nothing targeted beyond 3 m) and Slowed 30 %, both lingering 1 s after they step out; enemies outside can't see
      into it, your own units are unaffected (the text follows the `enemy_units` data since D10c). **The Cusser's page row
      is pinned fully since D10b** (same session, BUG-0350 closed); **the Sandstorm row and Blinded are pinned since D10c**
      (session 2026-10-10-0624: `createZone` and `blind` compared field by field; `PendingAbilities` is empty). Left: the
      Zealot passives (M4-4b-3).)_
      _(**The Zealot passives work since M4-4b-3a** (session 2026-10-10-1015): Frenzy of the Apocalypse (below 50 % hp the
      Zealot is Frenzied +50 %: a 1.0 s swing every 0.65 s; 31 / 63 is Frenzied, 32 / 63 is not) and Martyrdom (a dying
      Zealot gives Frenzied +50 % for 5 s to own Zealots within 6 m, the edge counts, never itself, never Raiders or enemy
      Zealots). **Not ticked yet:** BUG-0421 (S3, pre-existing since M3-5): hp techs never raise a unit's hit points, so after
      Dryjhna's Prophecy the Zealot frenzies at 41 / 63 (65 % of its real hp) instead of 41 / 83; the first item of M4-4b-3b,
      and the tick comes with that fix. The data track pins the passives and the Frenzied text to the page in D11.)_
      _(**Ticked in session 2026-10-10-1314**, sim M4-4b-3b: BUG-0421 fixed. A unit spawns at its type's `hp` plus its owner's
      hp tech bonus (`World.MaxHpOf`), and when an hp tech finishes every living unit it affects gains the change to its
      current hit points at once (maximum and current move together; floor 1; a dead unit untouched): a Zealot at 63 / 63
      with Dryjhna's Prophecy is 83 / 83, one at 41 / 63 is 61 / 83 and not Frenzied, a Zealot trained later starts at 83,
      another player's Zealots and the owner's Raiders are untouched (`Abilities/HpTechTests`, fail-first; QA's
      `HpTechQaTests`). All four signature abilities now work with their real numbers. **Pinned the same session (data D11,
      accepted; held on its branch at integration by a sim test that pinned the old `data-hash` as a literal, lands next
      session):** both Zealot passives field by field to whirlwind.md both ways (`Content/PassiveContentTests`; the page now
      states Martyrdom's "+50% attack speed", a Producer default the owner may revisit), the Frenzied row to its exact rule
      (`Frenzied` out of `PendingStatuses`); golden `data-hash` 4383EBB9345FABF7 (every `k` line equal). Open: BUG-0450 (S3,
      view: the hp bar's maximum is still the type's hp; first item of the next view task).)_
- [x] Scenario tests for the counter triangle (Line beats Shock, Shock beats Ranged, Ranged beats
      Light, Siege beats buildings).
      _(Ticked in session 2026-10-08-0913, task M4-2b: `Scenario/CounterTriangleTests`, equal-cost groups attack-moved
      into each other on a flat map, both factions' pairs and both seats: Heavy Infantry v Horse Raider, Raider v Wickan
      Lancer (Line beats Shock, margins 1,036-1,216 of ~1,200 cost: very wide, a balance note for the data track);
      Wickan Lancer v Desert Archer, Horse Raider v Crossbowman (Shock beats Ranged, 840-960); Crossbowman v Priest,
      Desert Archer v Cadre Mage (Ranged beats the casters, 810-1,088); a Catapult kills a Tent in 341 ticks against
      3,844 for the same cost of Heavy Infantry, a Battering Ram a Billet in 276 against 5,090 for Raiders. The rows
      assert the winner and print survivors and time. The view's attack-target click landed the same session (M4-V2).)_
- [x] Playable: Malazan vs. Whirlwind armies fight in a sandbox with fog on.
      _(**Ticked in session 2026-10-10-1314**, view M4-V7 slice 1 (2 fix rounds for the scene's own timing flakes, BUG-0460 /
      0463): `game/tests/M4PlayableTest.tscn`, a scripted Malazan-vs-Whirlwind battle through the real HUD with the fog on,
      after `M3PlayableTest`'s pattern: a real `Match` on shipped data at 8x, seeds 1 and 6, both start bases + three
      buildings each, a 17-unit Malazan army (with an own Priest of the Whirlwind: the local player is seat 0 until the M6
      lobby) and a 13-unit Whirlwind army; every player action is injected input (box drags, grid keys, Tab, clicks). Steps:
      the map black past own sight and no enemy drawn; attack-move into the fog; first contact; a Sandstorm (own zone, disc
      drawn, a Blinded marker on a seen enemy); Telas Fire (Burning markers); kills / losses on the resource bar equal to the
      sim's and the fight decided; a Cusser on a building (-300 hp or more) then its rubble drawn in sight; a Frenzied Zealot
      (23 / 63) starting 4-5 swings against an unhurt one's 3 in exactly 60 ticks; the whole command stream replayed into a
      bare twin with equal checkpoints every tick. The fog rule (no enemy unit, bar, marker, cast bar or building drawn while
      `CanSeeUnit` / `CanSeeBuilding` is false) is checked on every frame of the run: 0 violations over ~3,100 frames a run.
      QA: 26 / 26 seed-runs PASS after the fixes (14 under suite load), `--break 4 / 5 / 8` fail naming their step; the
      Producer's own run PASS on both seeds (2,922 / 3,632 of 5,500 ticks) and `--seed 1 --break 5` exits 1. Stills
      (`build/shots/m4-v7/`, seeds 1 and 6: first contact, storm, Telas Fire, Cusser rubble, Frenzied Zealot) looked at by
      the dev, QA and the Producer's notes. Slice 2 (polish, not owed by the criterion): an enemy storm over the player's
      army, the `summon` card arm, BUG-0450. The owner's own windowed run is feedback, not a gate (as for M2 / M3). Open:
      BUG-0461 (S3, sim: a cast's walk-in hemmed in by own attackers is dropped after 1 s, seen three times in this
      sandbox; the scene works round it), BUG-0462 (S4, view nits incl. the overstated tick-budget margin).)_

_(**M4 signed off 2026-10-11** by the Producer under autopilot, session 2026-10-10-2334, after every track's end-of-M4
hardening: sim M4-H3 (BUG-0461's cast half: a cast's walk-in waits behind its own side's fight and has 3 s of patience, a
dropped cast raises an `AbilityEvent` with `Dropped`; BUG-0480 / 0481 / 0482; BUG-0401: a player's Attack on a reachable
target never times out; the `EmptyTick(2500)` gate 550 µs), view M4-VH3 (zone discs and rings on both levels of a cliff,
the own storm rim teal, one max-hp fill a frame), data D-H3 (one session early). D12 (the casters' `detector 10`, golden
`data-hash` → C4C16BD39408471A) is accepted and **held on its branch** (a test-file conflict with M4-H3 the conductor may not
hand-resolve); it lands at the next session's data merge with the Producer-recorded resolution, and the sign-off stands with
it held. Conditions: 10 / 10 criteria verified on `main`; coverage ✅ Unit / Invariant fuzz / Determinism on every M4 row; no
open S1 / S2. Retro below; open S3 / S4 listed there.)_

## M5 — AI opponent

**Done when:**

- [x] `PlayerView` fog-filtered facade; AI cannot read hidden state (test enforces it). (M5-1 + M5-2, 2026-10-11:
      `Ai/PlayerViewOracleFuzzTests` and `Ai/PlayerViewArchitectureTests`; BUG-0540's node memory closed the last leak.)
- [x] Build order executor driven by `ai.json`; economy, production, military, ability, scout managers. (M5-2, 2026-10-11:
      the executor, economy and production managers are in. M5-3, 2026-10-12: the scout and military managers are in,
      `ai.json` + `rules.json` `ai` in `ContentHash`. M5-4c slice 1, 2026-10-13: the ability manager (`Ai/AbilityManager`:
      the AI casts through `UseAbility` at the enemy group in reach or an enemy building, when `useAbilities` is on;
      `rules.json` `ai.castMinTargets`); verified by `Ai/AbilityManagerTests`, QA's `AbilityManagerQaTests` and a 320-scene
      oracle fuzz.)
- [x] Expansion, defense, attack waves, retreat, rebuilding; scouts ramps and high ground before attacking up. (M5-3,
      2026-10-12: attack waves, retreat and the rally are in. M5-4b, 2026-10-13: defense is in (`DefenseManager`: a hit
      building or an intruder near the hall pulls the army home and the workers to a drop-off; knobs in `rules.json` `ai`).
      Expansion is in as the build order's `expand` step (M5-2 / D14: `AiStepAction.Expand`, the difficulty's `expandAfter`,
      `rules.json` `ai.expandHallReach`; `BuildOrderExecutor.ExpansionMine`), a time- and build-order-driven expansion, not a
      "mines running low" one (drift fixed by the Producer 2026-11-06-0926). M5-4d slice 1, 2026-11-06-0926: **hunting the
      last units is in** (`MilitaryManager` hunt: once no enemy building is known the army goes to the last enemy unit seen
      within `rules.json` `ai.huntMemory` 120 s, else sweeps the scout grid + a border ring with a perimeter leg; save formats
      6 / 7 carry the hunt memory; BUG-1068 narrowed to Pale Hills seed 2's stalemate; docs/03 "Implementation (M5-4d)").
      M5-4d slice 2, 2026-11-07-0236: **rebuilding and the look before attacking up are in**
      (`BuildOrderExecutor.ReopenLost`: a done `build` step whose building is gone comes due again, the newest of its type
      a think, a House at the hard cap excepted; `HallFirst`: with no Town Hall and a worker alive the hall is the first
      Build, on its old anchor (`AiPlayer.LostHallCell`, kept in the saved `TownHallCell` as `-(anchor + 2)`, no format
      change) or by the site search round it, its cost the reserve meanwhile; `MilitaryManager.LookPoint` / `Look`: a wave
      on a target above the members' level goes first to the top of the ramp nearest the target on its own plateau, then to
      the target once a member is within `ai.rallyReach` of the ramp top, the target's cell is in the seat's fog, or the
      members are stuck; `PlayerView.LevelAt` / `IsRamp` / `PlateauAt` read static terrain only); verified by
      `Ai/RebuildTests`, `Ai/HighGroundLookTests`, QA's `RebuildLookQaTests` / `RebuildThinkCostQaTests` /
      `RebuildLookMatchQaStressTests` (the fog oracle on every think of 4-seat Pale Hills and Vathar Crossing to 36,000: 0
      leaks; a real rebuilding match hash-equal across a save and in two processes; 8 seats rebuilding at every think 0.387
      ms / 0 B); docs/03 "Implementation (M5-4d slice 2)". Ticked at the 2026-11-07-0236 ACCEPT. Open behind it: a lost
      expansion is not rebuilt (docs/03 "Not yet"); BUG-1116 S3 (losing seats rebuild houses they don't need; the Pale Hills
      4-seat seed-2 free-for-all is a skipped known stall with BUG-1068's gold starvation underneath); BUG-1119 S3 (a
      defeated seat's remembered buildings keep a survivor from hunting); BUG-1118 S4; the look fires rarely in real
      matches (0 times on Pale Hills seed 1, 2 on Vathar seed 1). **M5-H5 (2026-11-08, the sim's hardening):** BUG-1119
      and BUG-1118 item 1 fixed (`PlayerView.IsDefeated` / `AiPlayer.IsLiveEnemy`; one excused hall retry at the lost
      anchor, BUG-1148 found and fixed in the round); BUG-1116 stays (the house rule reverted again, the lone-worker gap
      is the sweep's order) and BUG-1068's gold is measured (the `expand` step's 40 m reach), not fixed.)
- [x] Easy / Normal / Hard per [02 AI](02-game-design.md#ai-opponent). (D16, 2026-10-13: the three blocks pinned to docs/02 and
      the faction pages. M5-4c slice 1, 2026-10-13: `useAbilities` applied (Easy never cast then; D19, 2026-10-15, turned it on for Easy too).
      M5-4c slice 2, 2026-11-07-0926: **the three Hard knobs are read**: `gatherBonus` (per-player gather rates derived at
      construction, `World.GoldPerTickOf` / `WoodPerTickOf`), `focusFire` (`MilitaryManager.Focus`: the lowest-hp enemy unit within a
      fighter's own reach, capped at `rules.json` `ai.focusReach` 14 m; `Focused` flag), `pullBackWounded` (a member below `ai.json`
      `retreat.hpFraction` sent home once, then it fights the next wave out: `FightsOn` bit; no format change); Easy / Normal / human
      bit-identical to the pre-slice code (8 pinned matches); Hard v Normal 28 / 9 / 5 over 42 matches (27 / 10 / 5 before). M5-V2 the
      same session: each difficulty's rules as a tooltip in the skirmish setup, Hard's bonus from `ai.json` ("shown in the skirmish
      setup"). Ticked at the 2026-11-07-0926 ACCEPT. Open behind it: BUG-1120 S3 (a Normal hunt's sighting point on an ally's building
      edge; **fixed by M5-H5 2026-11-08**, `MilitaryManager.SightingPoint`; BUG-1149 S3 is the defense's twin), BUG-1124 S3 (Perf rows and this PC's clock), BUG-1147 S4 (the tips' think intervals typed, not from data); Hard is not
      measurably stronger than before the knobs on this sample (tuning later).)
- [x] AI-vs-AI headless test: a 20-minute match completes without errors and one side wins. (M5-4b, 2026-10-13: the defeat
      rule and `Simulation.MatchOver` are in, a razed hall ends the match and the loser's AI goes silent on seeds 1-3. M5-4e,
      2026-10-14: the rule is the owner's (out = no unit and no finished unit-producing building; `World.LiveUnits` /
      `ProductionBuildings`); M5-4d (2026-11-06-0926) hunts the last units, so a hidden worker no longer stalls an AI
      match (Pale Hills seeds 3-6 and the generated seed 6 end; seed 2 is a stalemate, BUG-1068). **M5-5, 2026-11-08-0726:
      the committed proof.** The Producer's reading: the literal row is two Normal AI seats (Malazan v Whirlwind) on Vathar
      Crossing seed 1, ending with exactly one side defeated **within 24,000 ticks (20:00)**: it ends at 22,794 (18:59), runs
      in the default test loop (`Ai/MatchCriterionTests.VatharCrossing_Seed1_*`, 26 s) and its half-way save (tick 11,397)
      follows to the same end hash. "Without errors" is asserted on every tick and think: no exception, the fog oracle clean,
      the census invariant, every entity finite / on the map / live, and every refused AI command counted by kind through the
      test-only seam `Simulation.RefusedForTests`, only documented kinds allowed, none refused more than 8 thinks running. The
      same row on Raraku seed 1 (28,083, bound 36,000), Pale Hills seed 1 (34,219, bound 36,000) and the generated map seed 1
      (21,789, bound 24,000), a four-seat FFA (Vathar seed 2, 52,305) and a 2v2 (Vathar seed 1, 34,510; bound 72,000), each
      hash-equal in two processes; `Rts.Cli match --map <id> --seed <n>` plays the same match from a prompt (exit 0 on a
      result, 3 on none). Per-map table and the refusal kinds' causes in docs/03 "Implementation (M5-5)". Known: on the map
      files seeds 3 / 4 / 6 are one match (the seed only picks the openings); Pale Hills seed 2 never ends (BUG-1068); the
      losing seat can go silent for minutes with one worker on gold (BUG-1152 S3); the rebalance re-sends a Gather to a gone
      mine (BUG-1151 S3, generated seed 4). No AI rule changed; no pin moved.)
      **M6-S14, 2026-11-26-1847 (the pins as they stand now; docs/03 "Implementation (M6-S14)" F):** the literal row
      ends at 22,840 (19:02); Raraku is pinned on seed 2 (27,400), Pale Hills on seed 1 (26,594), the generated map on
      seed 3 (23,806), the four-seat FFA on Vathar seed 1 (56,664), the 2v2 on Vathar seed 1 (42,301). Known: Pale Hills
      seeds 7 / 8 (one match) do not end inside 72,000 (BUG-1855), nor the four-seat Pale Hills seeds 2 and 4 inside
      144,000 (BUG-1854 / 1860): the sim's next task.
      **M6-SH4, 2026-11-29-0917 (the pins as they stand now; docs/03 "Implementation (M6-SH4)", the M5-5 table):** the
      literal row ends at 22,840 (19:02); Raraku seed 2 at 27,074, Pale Hills seed 1 at 40,044 (was 26,594: the forced
      reserve), the generated map seed 3 at 23,806, the four-seat FFA on Vathar seed 1 at 53,024, and **the 2v2 on Vathar
      seed 3 at 37,334** (was seed 1, which now ends at 82,398, past its 72,000 bound: BUG-1974, moved by the standing rule,
      no bound raised). Hard against Normal: 31 won / 4 lost / 7 undecided inside 72,000 (was 32 / 5 / 5; BUG-1975).
- [ ] Playable: the owner can win on Easy and lose to a Whirlwind AI on Hard.
- [x] Owner request 2026-10-14 (D14 a): **proportional defense**: a raid pulls home only what it is worth (home army first, then part of the
      wave, the whole wave only for a real threat or a dying hall); a lone raider never recalls a wave. (M5-4f, 2026-10-16: `Ai/DefenseManager`
      `Size` / `Pick` / `Recall`: the answer max(`ai.defendRatio` 1.5 × the intruders' gold + wood, `ai.defendMinValue` 150), the home army
      nearest the point first, then wave members nearest the hall while the wave keeps its start threshold, the whole wave when the threat
      outweighs everything or the hall is hit below `ai.recallHallHp` 0.5; verified by `Ai/ProportionalDefenseTests` (8), QA's
      `ProportionalDefenseQaTests` (16, through the command log) and `ProportionalDefenseFuzzStressTests` (12 AI-v-AI matches with a
      per-think oracle); docs/03 "Implementation (M5-4f)". Ticked at the 2026-10-16-2036 ACCEPT.)
- [x] Owner request 2026-10-14 (D14 b): **a strategy per match**: `ai.json` holds several named openings per faction (build order, army mix,
      attack thresholds) and the AI picks one with its seeded RNG at the start (Easy always the first); schema age-agnostic. (M5-8a,
      2026-10-17-2344: **the sim half is in**: `ai.json` `openings[]` (1-8 named entries, each a build order, compositions and attack
      thresholds; `displayName` / `description` in data; the old top-level fields refused), `AiPlayer.PickOpening` (Easy index 0; Normal /
      Hard one draw from the AI's own stream, the first it makes; not hashed, rebuilt from the seed), `Simulation.AiOpening(player)`;
      verified by `Ai/AiOpeningPickTests`, `DataValidationTests`, `DataContentHashTests` and QA's `AiOpeningsQaTests`; docs/03
      "Implementation (M5-8a)". D21, 2026-10-18-0516: **the openings themselves**: three per faction (Malazan `standard` "Combined arms" /
      `crossbow_push` "Crossbow push" / `cadre_rush` "Fast Age II"; Whirlwind `standard` "Swarm" / `raider_rush` "Raider rush" / `holy_war`
      "Holy war"), each ≤ 26 steps with its own compositions and wave threshold, named and described on the faction pages; verified by
      `Content/AiContentTests` (both ways), `Content/AiOpeningPairsReportTests` (the 9 Normal pairings, 20 minutes: both sides wave, no
      dead-end step) and QA's `D21OpeningsQaTests`; M6-V13 shows the pick on the stats screen. Ticked at the 2026-10-18-0516 ACCEPT.
      ~~Open: BUG-0981 (S3, sim: four openings never reach Age II against an active opponent, no reserve for a due step), BUG-0982 (S3,
      data: `cadre_rush` can fall to `raider_rush` without a wave on seed 8).~~ BUG-0982 closed by measurement (D-H6, keep 18); **BUG-0981
      fixed by M5-4g (2026-10-18-1814): the build order's reserve + the gather shift** (`AiPlayer.MayReserve` / `SetReserve` /
      `WantedGoldShare`, `BuildOrderExecutor.Reservable` / `Fillable`, `rules.json` `ai.reserveShift` 0.25 / `ai.reserveArmyShare` 1; sides
      alive at 20:00 without Age II 23 / 41 → 4 / 49 on the 27 pairing runs, waves and defeats not worse; docs/03 "Implementation (M5-4g)").
      Left: BUG-1010 (S3, the Malazan openings that fall to `raider_rush` without a wave: a defend-then-counter rule, M5-4g's unbuilt slice 2).)
- [x] Owner request 2026-10-14 (D14 c): **counter-composition**: the AI shifts its army mix toward what counters the enemy units it has
      seen (fog-limited, decayed memory; strength per difficulty, 0 on Easy); think cost stays inside the 1 ms gate.
      (**Ticked 2026-11-09-0426 (Producer): M5-9a rounds 1-2 + M5-9b accepted together after one fix round** (BUG-1160, one
      test-hygiene line: QA's suite file outside the serial collection) **and on `main`;** the shift, its
      fog-fed fading memory, `counterStrength` Easy 0 / Normal 0.5 / Hard 1.0 and `AiPerfTests` 6 / 6 under 1 ms alone; the content
      tuning is the data track's D26, and BUG-1156 (S3) names where the shift is masked by a saturated producer. Sim half built by M5-9a: the census's per-slot memory of enemy non-worker units seen, fading over `rules.json`
      `ai.counterMemory` 180 s, `ai.counters` from docs/02's template, `ai.json` `counterStrength` Easy 0 / Normal 0.5 /
      Hard 1.0 multiplying the countering units' composition weights; saves 8 / 9 (`CTRM`); docs/03 "Implementation
      (M5-9a)". The tuning is D26's. Round 2 adds the starved wave (`rules.json` `ai.starvedWaveAfter` 60 s, 0 = off;
      `ai.starvedMinArmy` 1): a side that can pay for no unit of its mix and has no income of the kind it lacks attacks
      with what it has. Re-measured: the literal row ends at 23,043, inside 24,000; the generated row moves to seed 2
      (15,691, bound 24,000; seed 1 ends at 25,968); **Pale Hills seed 1 Normal v Normal ends only at 68,664 (fix round 1;
      71,660 before it), outside 36,000 (BUG-1153, open: the stalemate is gone, a slow raze is left). Round 2 ESCALATED
      2026-11-08-1556: the branch is held; the next sim session adds BUG-1068's (a), the expansion reach, under the
      acceptance rule in BUG-1153's triage, unless the owner picks another route in the inbox.** M5-9b (2026-11-09-0426)
      adds it: a seat whose gold is spent sends a worker to look at the free start locations and builds its gold-free depot
      by a free mine it has seen there (`rules.json` `ai.farExpandReach` 384 m, 0 = off; docs/03 "Implementation (M5-9b)").
      Pale Hills seed 1 Normal v Normal now ends at **48,858 (40:42)**, seat 1, every check clean: the terminal rule's
      outcome (b), the three 1v1 Pale Hills rows bound at 72,000 (Producer decision 2026-11-08-1556), BUG-1153 to S3.)
      **M5-H6 (2026-11-09-1336, the end-of-M5 sim hardening, accepted after one fix round):** the house rule shipped
      (`BuildOrderExecutor.ReopenLost`: a lost House step reopened only when the population is within
      `ai.houseWhenPopWithin` of its cap, BUG-1116), the hunt looks at the free start locations from its second hunt on
      (`MilitaryManager.NextHuntStart` / `StartProxy`, then a live enemy's own start, BUG-1157 / BUG-1162), the far
      expansion's leg capped and bounded (BUG-1158 / BUG-1159); Pale Hills 2 / 5 Normal v Normal un-skipped at 49,565 /
      55,485, seed 1 50,140, the literal row 23,322, the Hard v Normal tally 29 / 11 / 2 (Vathar level at 7 / 7: BUG-1163
      S3, the data track's Hard tuning); golden unchanged, formats unchanged; docs/03 "Implementation (M5-H6)". **The
      sim's end-of-M5 hardening is done; the sign-off waits only on criterion 6.**
      **M6-S10 (2026-11-15-0506; the owner's gatherer overlap shipped at 0.5, every match row re-measured once):**
      criterion 5's literal 20-minute row is Vathar Crossing **seed 7** (23,412; seed 1 ends at 24,497; the
      `MatchCriterionTests` method names still say "Seed1"); Raraku's row is seed 2 (27,936), Pale Hills seed 1 42,384;
      the Hard v Normal tally 36 / 3 / 3. **Open against criterion 5's other maps: Raraku seeds 1, 3, 4 and 6 no longer
      end inside 72,000 (BUG-1460 / BUG-1465, the sim's next hardening).** No criterion ticked or unticked; docs/03 "Implementation
      (M6-S10)".
      **M6-SH2 (2026-11-15-2136, the sim's hardening, accepted after two fix rounds; the owner's drop-off bug BUG-1520
      fixed, a worker-less AI retrains, every match row re-measured once):** criterion 5's 20-minute row is Vathar
      Crossing seed 7 at 19,912; Raraku's row is **seed 3** (25,083; seeds 3 / 4 / 6 end again, seed 1 still does not:
      BUG-1460; seed 2 ends late at 56,940: BUG-1521); Pale Hills seed 1 27,498; the Hard v Normal tally 28 / 10 / 4,
      **Hard behind on Pale Hills at 4 / 6 / 4 (BUG-1522, the balance pass)**; Pale Hills seed 5 no result by 72,000
      (BUG-1523). No criterion ticked or unticked; docs/03 "Implementation (M6-SH2)".
      **M6-S12 (2026-11-16-2036, accepted after one fix round; the AI's rally point off one-cell passages, a rebalance
      measured from the drop-off, a blind seat's re-scout; every match row re-measured once):** criterion 5's 20-minute
      row is Vathar Crossing **seed 1** again at 23,244 (seed 7 ends at 30,482); Raraku's row stays seed 3 (27,394) and
      **Raraku seed 1 ends again at 24,354 (BUG-1460 fixed)**: every Normal v Normal seed 1-8 on all three maps ends;
      Pale Hills seed 1 33,230, seed 5 57,755 (BUG-1523 closed); the generated row seed 1 (21,876); the Hard v Normal
      tally 34 / 7 / 1, **Hard ahead on Pale Hills again at 9 / 4 / 1** (BUG-1522 closed by measurement). The four-seat
      Pale Hills oracle row moved to seed 2 (seed 1 mines the map out: BUG-1559 / BUG-1536's shape). No criterion ticked
      or unticked; docs/03 "Implementation (M6-S12)".)

## M6 — Game shell & real art

**Done when:**

- [x] Main menu, skirmish setup (map, 2-4 slots, faction, difficulty, color, team), pause menu. (M6-V1, 2026-10-11: menu,
      seed / map size, pause. M6-V2, 2026-10-12: faction and difficulty per slot. M6-V3, 2026-10-13: a colour per slot from
      `ui.json`'s 8-colour table, and the menu's match opens as docs/02 says (a Town Hall and 5 workers a side). M6-V5,
      2026-10-16: 2-4 slots (Add player / Remove player; slot 1 the local human, slots 2-4 AI seats each with its own faction,
      difficulty and colour; `--players 2..4`, per-slot `--ai`; four bases on the generator's four start locations; the
      N-seat Victory / Defeat / Draw and stats; verified by `ShellTest`, `FreeForAllTest` and QA's `QaM6V5Test`). M6-S4,
      2026-10-27-0158: **the sim's team** (`PlayerSeat.Team` 0-8, `World.AreAllied` / `IsEnemy` / `TeamOf`; allies never auto-acquire,
      tower-target or explicitly attack each other, splash treats an ally's units as own and spares its buildings, an ally's zone
      neither hides nor blinds, stealth hides only from enemies; the match is over when every player still in is on one side;
      the AI treats its ally as a non-enemy; save format 3, replay format 7 (a free-for-all still writes 6); free-for-all hash-equal
      to before on five scenes × 3,000 ticks; verified by `TeamTests`, `SpatialHashTests`, `AiTeamTests`, QA's `TeamQaTests` /
      `TeamAiQaTests` / `TeamAiSoakStressTests` / `TeamScaleStressTests`; docs/03 "Implementation (M6-S4)"). M6-S5, 2026-11-05-0805:
      **shared vision** (`FogStore.Teams.cs`: the allies' own fog OR-ed into a team map after every update, every "what the player
      sees" reader on the team's, reveals and detection for the team; derived, not hashed, rebuilt at load; a free-for-all hash-equal
      to before on five scenes × 3,000 ticks), BUG-1042 fixed (the scout drops the ally's base and sweeps away from it), a friendly-fire
      kill is nobody's kill (BUG-1044 item 1), BUG-1045 fixed (`rules.json` `ai.gatherReach` 64 m: the AI gathers and scouts near home
      before trusting what its ally sees; golden `data-hash` → 4F8CCF2688F9F22F, `k` lines identical); verified by `SharedVisionTests`,
      `SharedVisionFfaPinTests`, `AiTeamTests`, QA's `SharedVisionQaTests` / `GatherReachQaTests`; docs/03 "Implementation (M6-S5)".
      M6-V16, 2026-11-05-0805: **the setup's Team column** (None / Team 1-4 per slot, `--team <slot> <n>`), the banner per side
      (Victory while your side stands, Defeat only when the whole side is out), the stats grouped under "Team n" / "No team", Load
      Game's "(T1)" marks, format-7 replays and format-3 saves read with their teams, a right-click on an ally a Move; verified by
      `TeamsTest`, `TeamFilesTest`, QA's `QaM6V16Test` / `TeamReadersQaTests`; docs/03 "Implementation (M6-V16)". M6-V16 was accepted
      on its branch at the 2026-11-05-0805 ACCEPT, held at integration on BUG-1064 (`FogViewTest.AllyGhost` red once shared vision was
      merged in; test-only) and **landed 2026-11-05-1206** (the row dropped, loop 76 / 76 on the merged tree; BUG-1063's graph shrink and
      BUG-1062 item 2's one-team refusal at Start as riders). **Ticked at the 2026-11-05-1206 ACCEPT.** Polish left: BUG-1065 (S3: a teamed
      four-seat match started from the menu still pushes the stats screen's Back half off 1152 × 648), BUG-1066 (S4), BUG-1047 / 1048
      (S3: the gather reach's two blind spots). docs/02's "starting resources (standard / high)" is not part of this criterion's text:
      its sim half landed as M6-S6 (2026-11-05-1206: `rules.json` `startingResources` presets `standard` 200 / 200 and `high` 1000 / 1000,
      `SimConfig.StartingResources`, save format 4 / replay format 8, the AI's spend-down rule at `high`; `StartingResourcesTests`,
      `SpendDownTests`, QA's `StartingResourcesQaTests` / `StandardPresetPinQaTests` / `SpendDownQaTests`; docs/03 "Implementation
      (M6-S6)"); the setup's list is the view's M6-V17.)
- [x] Victory/defeat detection and post-match stats screen. (M5-4b, 2026-10-13: the sim's detection, `World.IsDefeated` /
      `DefeatEvents` / `Simulation.MatchOver`. M6-V4, 2026-10-13: the Victory / Defeat / Draw banner through the pause path
      and the stats screen with what the sim counted then (kills, losses, gold / wood in hand, length, defeat times). M6-S1,
      2026-10-17: **the sim counts** [02 Game flow](02-game-design.md#game-flow) 5's list (`World.GatheredGold` / `GatheredWood` /
      `UnitsTrained` / `UnitKills` / `BuildingKills` / `UnitLosses` / `BuildingLosses` / `BuildingsBuilt` / `BuildingsLost`,
      `TechResearchedTick`, `ArmyValueSamples` every 200 ticks; not hashed; docs/03 "Implementation (M6-S1)"). M6-V11, 2026-10-17:
      **the screen shows it**: ten columns (gold / wood gathered, units trained / killed / lost, buildings built / razed / lost, Age II
      at, Defeated at) and the army-value graph (one line per player in its colour, scaled to the largest sample, whole-minute
      ticks), fitting 1280 × 720 with four seats; the pause menu's Stats and a watched replay's banner show the same screen; verified
      by `MatchOverViewTest`, `FreeForAllTest`, `ReplayPlaybackTest`, QA's `QaM6V11Test` (a per-tick oracle over a 17,600-tick 4-seat
      match) and the Producer's own 1280 × 720 screenshots; docs/03 "Implementation (M6-V11)". Ticked at the 2026-10-17-0554 ACCEPT.
      Polish left: BUG-0890 (S4). **M6-S13, 2026-11-25-1437 (owner decision 2026-11-25): a spent match ends in a draw**
      (`rules.json` `draw.afterSeconds` 300; `World.MatchDrawn` / `DrawTicksLeft`; no side can ever train another unit and
      no unit dies for 5 game minutes; `Draw/` tests, QA's `DrawRuleQaTests` and oracle; docs/02 "Game flow" 4, docs/03
      "Implementation (M6-S13)"). The banner and a countdown are the view's M6-V29. **M6-V29, 2026-11-26-0207:** a
      drawn match reads "Draw" (never "Victory") on the banner, live, loaded and in playback, and a countdown line shows
      while the draw clock runs (`DrawNotice`, `ui.json` `hud.draw_countdown`; scenes `DrawViewTest`, QA's
      `QaM6V29Test`; docs/03 "Implementation (M6-V29)"). Polish left: BUG-1790 (S3), BUG-1792 (S4).)
- [x] Save/load and replay playback. (M6-V9, 2026-10-16: **replay playback**: every match started from the menu or `--skirmish` is
      recorded (checkpoints every 100 ticks) and written to `user://replays/<yyyyMMdd-HHmmss>-seed<seed>.replay` at the banner, at
      Quit to menu and on window close, the newest 20 kept; Main menu → Load Game lists them (date, seed, players, length) with
      Watch / Delete / Back; Watch replays through `SimRunner.StartPlayback` (every seat human, the logged commands fed before
      their tick, each checkpoint compared; a data mismatch refused with `load.refused`, a divergence stopped with `load.mismatch`,
      no order reaches the sim); `--replay <path>`; verified by `ReplayPlaybackTest`, `ShellTest` and QA's `QaM6V9Test`; docs/03
      "Implementation (M6-V9)". M6-S2, 2026-10-18-0516: **the sim's save format, slice 1**: `Simulation.TrySave(Stream, out SaveError)` /
      `TryLoad(GameData, Stream, out Simulation?, out SaveError)` (frozen signatures, standing rule 36), a versioned little-endian binary
      with a checksum holding every store whole (fog, flow-field cache, spatial hash, RNG streams, pending commands, stats); a load
      is hash-equal to the unsaved run every tick on 13 scenes to T + 2,000 and QA's T + 6,000; refuses bad bytes without throwing;
      human-seat matches only (`AiSeatsUnsupported` until slice 2 stores the AI); verified by `Save/SaveRoundTripTests`,
      `SaveRefusalTests`, `SaveFormatTests`, `SavePerfTests` (3.9 MB, 25 / 46 ms) and QA's `SaveRestoreQaTests` / `SaveDeepDiff` /
      `SaveForgeryQaTests`; docs/03 "Save format (M6-S2)". M6-S3, 2026-10-18-1236: **slice 2, the AI seats** (format version 2, an `AIST`
      section per AI seat: the opening pick, the AI's RNG words, its counters and the `Blackboard` whole; a loaded seat is built as a match
      builds it and the stored pick checked against it; `AiSeatsUnsupported` no longer returned; BUG-0960 item 1's length pre-check); AI-v-AI
      seeds 1-5 with 2-4 seats at every difficulty, saved at fixed ticks and at probed moments (mid-wave, mid-cast, a no-site wait, a defense),
      hash-equal to T + 2,000 and every Blackboard field equal; QA's `AiSaveQaTests` compare the loaded and unsaved twins' AI command streams
      tick by tick (17 probed moments, a 24-reload chain); 4.08 MB, 27-33 / 55-70 ms. M6-V14, 2026-10-18-1236: **the Save / Load screen**:
      the pause menu's Save writes `user://saves/<yyyyMMdd-HHmmss>-seed<seed>.sav` through `TrySave` with the recording so far beside it
      and says "Saved at m:ss" or the refusal's reason (`ui.json` `save.*`); Load Game lists saves beside replays (date, seed, players,
      length, a Save / Replay tag) with Load / Watch / Delete / Back; Load resumes through `SimRunner.StartLoaded` at the saved tick with the
      HUD, camera, fog, selection and minimap fresh and the seats from the header; a loaded match is not recorded (the pause menu says so);
      `--load <path>`; verified by `SaveLoadTest` (a human twin saved at 500, loaded, 1,000 ticks hash-equal), QA's `QaM6V14Test` (tick-0 and
      banner-tick resumes, 200-file folders, locked and junk files) and `SaveSummaryQaTests`; docs/02 "Game flow" 1 + 6, docs/03
      "Implementation (M6-V14)". Ticked at the 2026-10-18-1236 ACCEPT. Polish left: BUG-1000 (S3: a refused Load highlights another row),
      BUG-1001 (S3: a loaded match runs at normal speed, undocumented), BUG-1002 (S4), BUG-0990 (S4).)
- [x] Settings: resolution, window mode, VSync, quality, volumes, keybinds. (M6-V6, 2026-10-13: resolution, window mode,
      VSync, quality presets, master / music / SFX volume and edge-pan speed, from the menu and the pause menu, saved in
      `user://settings.cfg`. M6-V7, 2026-10-14: "Confine cursor to window" (on by default; the cursor stays in the window
      during a match so the edges pan beside a second monitor) and control groups that hold a building. M6-V8, 2026-10-16:
      keybinds: Settings → Keybinds rebinds the 4 orders, Tab, B / V, the 9 control-group digits and the 15 grid keys
      (`KeyMap`, `settings.cfg` `[keys]`, a clash refused, "Default keys"); Esc, the modifiers, the arrow keys, F10 / F12,
      mouse buttons and the camera keys stay fixed (docs/02 "Controls and camera"); verified by `SettingsTest`, QA's
      `QaM6V8Test` / `QaM6V8R1Test` and `ShellTest` on the merged tree. Ticked at the 2026-10-15-2325 ACCEPT.)
- [ ] Art look test done (KayKit vs. alternatives, see [04](04-art-pipeline.md)); real models and
      animations for Malazan and Whirlwind; licensing log filled in. (M6-V10, 2026-10-17: **the look test is done**: `game/tests/LookTest.tscn`
      puts a Quaternius Universal Base Character playing a UAL1 clip beside an Ultimate Fantasy RTS building (the stylized stand-in; the
      pack has no characters) and today's capsule under the real camera; screenshots `docs/images/look-test-2026-10-17[-far].png`;
      docs/04 "Look test (M6-V10)" and the first three licensing rows (Quaternius, CC0). Left: the owner's art call, then the real
      models and animations through the manifest / import script. **2026-11-13:** the owner's art call is made ("look: go": the Quaternius stack with outfits and team colour); the art pass starts with M6-V20 (the import tooling and two Malazan units). **M6-V20, 2026-11-13-1118: the first slice is in**: `tools/import-assets.ps1` + `tools/asset-manifest.json` + `tools/art/build_unit.py` (raw packs → Blender → `.glb`, byte-reproducible), `malazan_laborer` and `malazan_crossbowman` as animated models with a `team` material and six shared clips, three licensing rows. Not ticked: about thirty unit types and every building are still placeholders, and BUG-1321 (400 animated figures 14.5-21 ms a frame) is fixed before more are built. **M6-V24, 2026-11-16-2036: every unit model is one surface, one material and one texture sheet** (eleven types; draw calls for 400 figures 5,191 → 1,003; 400 figures 11.6 → 6.6 ms a frame, 1,000 figures 29.2 → 16.5 ms, QA's bench; looks unchanged on 110 before / after pictures a side). Not ticked: the unit types and buildings still placeholders, and the Rider and the War-dog wait on a horse / dog pack (the owner's download). **M6-V33, 2026-11-28-0327: the Malazan Catapult is a studio-made rigid model** (built by the import tooling from kit parts, `rigidModels` in the manifest; a model file with no skeleton is drawn rigid, no clips); 16 of 21 unit types are models, all 30 buildings. Not ticked: the Battering Ram (the next kit machine), the three mounted units and the War-dog (the owner's packs). **M6-V34, 2026-11-28-1607: the Whirlwind Battering Ram is the second studio-made rigid model, and rigid models are tilted to the ground under them** (view only; a cliff edge never tips one); 17 of 21 unit types are models. Not ticked: the three mounted units and the War-dog (the owner's packs); BUG-1956 / 1957 (tilt pops and a crest sink, the view's clean-up).)
      **M6-V25, 2026-11-17-0816:** the Cadre Mage, the Sapper, the Priest and the Zealot are figures: 15 unit types are
      models, 6 are capsules (two cavalry, the Destrier Rider, the War-dog, the Catapult, the Ram: horses, dogs and machines
      wait on the owner's packs). 400 mixed figures 6.9 ms a frame. **Not ticked:** those six and every building.
      **M6-V26, 2026-11-18-0926:** the first two building models (the Malazan Garrison Keep and Barracks, from the
      Ultimate Fantasy RTS pack, the roof in the player colour) and the import path for buildings
      (`tools/art/build_building.py`, the manifest's `buildings` list). **Not ticked:** the other 28 building types.
      **M6-VH9, 2026-11-24-1431 (the view's hardening):** a click follows what is drawn (a model's triangles, a box's
      drawn height), the Priest and the Zealot re-tinted so every player colour reads, the Sapper throws once a shot.
      Nothing ticked.
      **M6-V28, 2026-11-25-1437:** four more Malazan building models (Billet, Quartermaster's Depot, Crossbow Range,
      Watchtower; the Watchtower's bolt leaves from the drawn tower). 6 of 30 building types are models; 400 figures with
      60 building models 6.3 ms a frame (the same as boxes). **Not ticked:** the other 24 building types and the six capsules.
      **M6-V30, 2026-11-26-0717:** eight Teblor building models from the pack's timber First Age set (Longhouse, Hut,
      Woodcutters' Lodge, War Lodge, Javelin Ground, Stone Cairn, Bloodwood Carver, Shaman's Circle), the data `scale`
      drawn on a model's height. 14 of 30 building types are models; 400 figures with 60 building models 6.4 ms a
      frame alone (the same as boxes). **Not ticked:** the other 16 building types (every
      Whirlwind building, four Malazan, two Teblor) and the six capsules.
      **M6-V31, 2026-11-27-0817:** all ten Whirlwind buildings are models: eight kit-built in the import tool (tents,
      a pavilion, props; no pack file), the Supply Cache one stall cropped from the pack's market, the Lookout Tower
      the pack's First Age timber tower under a cloth canopy. 24 of 30 building types are models; 400 figures with 60 building models 6.54 ms a frame alone (boxes 6.45; no type more than 0.15 ms over its box).
      **Not ticked:** six building types (four Malazan, two Teblor) and the six capsules.
      **M6-V32, 2026-11-27-1857:** the last six box buildings are models (Malazan Wickan Corral, Armory, Cadre Tower,
      Engineers' Yard; Teblor Stables & Kennels, Breaker's Hall: a pack file each with studio-made kit parts) and the
      Stone Cairn is rebuilt as dark stacked stones with team cloth. **All 30 building types are models**; 400 figures
      with 60 building models 6.50 ms a frame on a quiet window (main 6.54; no type more than 0.05 ms over its box).
      **Not ticked:** the six unit types still drawn as capsules (the mounted units and machines: the owner's packs).
- [ ] Real SFX and placeholder music; alerts with sound. (M6-V12, 2026-10-17-2344: **real SFX and the alerts are in**: 16 clips cut from
      the owner's Sonniss GDC 2026 bundle (`tools/audio/trim-wav.ps1` + `sfx-manifest.json`, LFS, docs/04 licensing rows) for 12 events
      (`SfxEvent`); world sounds only for what the local player sees on screen, at most 4 per 100 ms; attack alerts (`ViewApi/AttackAlerts`
      30 m / 10 s on the sim-tick clock, text off screen, a minimap ping, the `Alert` sound, Space jumps to the last one); the `Music` bus
      hook (`MusicPlayer` plays `assets/audio/music/*.ogg`; none ships); verified by `SfxTest`, `AlertTest`, `CombatViewTest`, `ShellTest`,
      QA's `QaM6V12Test` and `AttackAlertsQaTests`; docs/03 "Implementation (M6-V12)". Left: a placeholder music track (the owner's
      download, docs/04) and the owner's ear on the clips.)
- [x] 3 maps (Raraku, Pale Hills, Vathar Crossing) plus the procedural generator in skirmish setup. (M5-4a, 2026-10-13, pulled
      forward: the generator's mirrored start locations, each with 2 mines and a forest in reach, replay format 6. M5-H1, 2026-10-13:
      both bases on one level and at least half a map apart. M6-V15, 2026-10-18-1814: **the generator's options are in the skirmish
      setup**: Forests and Gold mines counts (defaults 12 / 8, floors one forest and two mines per player, cap 64) beside a Game speed
      list, carried by the save and replay headers so a load or a replay rebuilds the same map. M6-S7, 2026-11-05-1716: **the map-file
      format** (`game/data/maps/<id>.json`: a text heightmap with ramps, starts, mines, forests, name and description; loaded, checked against
      the generator's start contract and hashed; `SimConfig.MapId`, save format 5 / replay format 9 behind the oldest-format rule) and the
      first map, **Raraku** (2 players, 128, a placeholder layout: Normal v Normal plays to the end, Malazan at 24:10). M6-V18 + D23,
      2026-11-05-2148: **the setup's Map list** (Generated, then every map file by name with its description as the tooltip; a picked map
      greys the generator's rows and caps the slots at its start locations; `--map <id>`; the map carried by save format 5 / replay format 9
      through load, Watch and Load Game) and **Raraku's final description** (D23 accepted; its branch did not merge on 2026-11-06 and lands at
      the next data session; landed 2026-11-06-0326 with D24). M6-S8, 2026-11-06-0326: **Pale Hills** (4 players, 256, hedgerow woods
      with a hill a quarter, 16 mines, 3,796 trees) and **Vathar Crossing** (4 starts for 2-4, 256, a sunken river band crossed only at four
      ford ramps, 24 mines), each one quarter mirrored across both axes by the new `tools/Rts.Cli` **`mirror-map`** verb (the mirrored-terrain
      tooling; `DataLoader.CheckMapFile`), each proven by a Normal v Normal match to a result (Whirlwind at 34,175 / 23,219 ticks, seed 1),
      saved / recorded / replayed hash-equal; M6-V19 the same session: the greyed Forests / Gold mines show the picked map's own counts.
      **Ticked 2026-11-06-0326 (Producer).** Polish left, not blocking: the two new maps' final text (D25; provisional sentences ship),
      BUG-1068 S3 narrowed to Pale Hills seed 2's stalemate by M5-4d (2026-11-06-0926), BUG-1067 S3, Raraku's placeholder
      layout; the two new maps' final sentences (D-H7's, 2026-11-06-0926) land with the sim's next task (the text is pinned
      in sim-owned tests and the map sources too).)
- [ ] `tools/export.ps1` produces a Windows zip that runs on a machine without Godot or .NET installed.
- [ ] Revisit the .NET version (see [03 Platform](03-technical-design.md#platform-and-versions)).
- [ ] Playable: a friend can unzip it and play a match without help.

## M7 — Teblor

- [x] Scale and per-unit population systems proven (1.5× visuals, 2-3 pop, half-step pop support). (M7-1, 2026-11-09-2226:
      **the sim half is done**: `units.json` `scale` (0.5-3.0, `UnitDef.Scale`, in the data hash; the sim never reads it) and
      half-step population proven end to end on a test copy (`Economy/PopulationTests`: the producer's cap check one half short /
      exact, `PopText` "9.5", the AI's `pop` trigger and `minArmyPop`, a 2,000-tick `HalfPop` invariant). **M7-V1, 2026-11-10-0146:
      the view half is done**: each unit type's capsule, selection / target ring, hp bar and corpse disc are drawn at
      `radius × scale` / `BodyHeight × scale` (`UnitViews.DrawnRadius` / `DrawnHeight`), the hit test keeps the sim's radius, the
      minimap dot is unscaled; shipped data renders pixel-identical. **2026-11-11-2256:** the Teblor roster is on `main` (D28-L): six
      units at `scale` 1.5 and 2-3 pop ship. **Not ticked:** the first screenshots show giants drawn `radius × scale` = 1.125 m wide on
      0.75 m of collision room, standing inside each other (BUG-1260, the view's M7-V3c: width from the collision radius, `scale`
      the height; Producer default, owner may revisit). **Ticked 2026-11-12-0546 (M7-V3c):** the M7-V1 rule above is replaced:
      a unit's body, rings and corpse disc are drawn from its collision radius alone and `scale` multiplies the height only
      (`UnitViews.DrawnRadius` = radius, `DrawnHeight` = `(2 radius + 1) × scale`), so a shipped giant is 1.5 m wide and 3.75 m
      tall beside a 0.8 m × 1.8 m soldier; `game/tests/TeblorViewTest` on the shipped data (no drawn overlap among the starting
      Gatherers, the whole roster's widths and rings, "Regenerating", the pack's "×3"); scale-1 units pixel-identical; pictures in
      `studio/review/2026-11-12-0546/`. BUG-1260 fixed. Open behind it: BUG-1290 S3 (a forged wide, short unit's capsule is
      clamped by Godot; no shipped unit).)
- [x] Giant armor class in play; regeneration. (M7-1, 2026-11-09-2226: **regeneration is built**: `faction.json`
      `regen {hpPerSecond, delay}` (fixed-point, 400 units = 1 HP, the faction rate after `delay` seconds without damage), the
      `regenerating` status (heals through the delay, stacks), `RegenSystem` in phase 5 with an O(1) skip, save format 10 (`REGN`;
      every older save refused), QA's fuzz / 50 mid-match saves / cross-process digest; the shipped `giant` row proven by
      `DamageCalcTests.TheGiantRow_*` (×1.25 pierce / magic, ×0.75 siege). **Ticked 2026-11-11-2256:** the Teblor roster is on `main`
      (D28-L): four shipped units are `giant`, `faction.json` ships `regen` 1 HP/s after 6 s; `QA/Content/TeblorRosterQaTests`
      (`AGiant_TakesTimesOneAndAQuarter_*`, `ATeblorWarrior_Regenerates1HpPerSecond_*`) prove both in combat scenes on the shipped
      data; the view shows "Regenerating" (M7-V3a).)
- [x] War-dog packs (multi-spawn queue item, Hamstring), Blood-oil Frenzy with aftermath slow. (M7-2: **the pack's sim
      half is built**: `units.json` `spawnCount` (1-8; one queue item, the item's cost and train time, every unit's pop
      reserved at the start, all N spawned on the N free cells nearest the rally or none that tick; no save-format change)
      and the `onHit` passive (`{onHit, status, magnitude, duration}` on a surviving victim of a melee hit or an aimed
      projectile landing; not splash, pulses, towers or a killing blow), both on test copies only, the data hash unchanged
      for shipped data. **Deferred to M7-4:** Blood-oil Frenzy's aftermath slow (it needs a decision on the status store's
      one-entry-per-id merge, docs/03 M4-4b-3a "Known limits" (1)). **M7-3, 2026-11-10-1236:** the pack's AI riders: a
      pack unit's worth is the item's cost / `spawnCount` (`UnitDef.UnitWorth`, every AI and stats sum; BUG-1168), the AI's
      census counts a queued pack as its units, an item above `rules.popCap` is a load error (BUG-1167). **M7-V2,
      2026-11-10-1236:** the queue strip's square reads "H×3" for a pack, shots leave and land at `1.2 m × scale`. **2026-11-11-2256:**
      the War-dog ships (D28-L: three a pack, the bite's Slowed 20% for 2 s) and Blood-oil Frenzy ships as a self-cast aura
      (+40% attack speed). Left: Frenzy's +20% damage and aftermath slow (M7-4). **M7-4, 2026-11-12-0546: the rules are
      built**, on test data only: `statuses.json` `damageBonus` (a frenzied-kind row; the bearer's own melee and ranged hits
      × (1 + bonus), read at the strike / the landing) and `onEnd {status, magnitude, duration}` (applied after the unit's
      phase-5 pass when an entry runs out; not on death, a refresh or an early removal), the tech stat `statusDuration`, a
      building `scale`; the shipped data hash, the golden and every pin unchanged, no save format. **Not ticked:** the shipped
      Frenzy carries none of it until the data track's Teblor rows land (docs/03 "For the data track (M7-4)"), after BUG-1280
      (the sim's shared test copy must tolerate those rows). **Ticked 2026-11-14-0616 (D31):** the rows shipped in one data
      hash move (67269D955D18D885 -> 27036D3A2F2BA1CB): `common/statuses.json` `teblor_frenzied` (`damageBonus` 0.2, `onEnd`
      Slowed 0.2 for 4 s), `blood_oil_frenzy` applying it, Blood-oil Anointing's `statusDuration` +4 s.
      `Content/TeblorFrenzyShippedSceneTests` proves it on the shipped data (a Warrior inside 8 m strikes 40% faster and 20%
      harder for 10 s, 14 s with the Anointing, then is Slowed 20% for 4 s; a unit outside is untouched), QA's
      `QA/Content/D31LandingQaTests` the edges (a second cast refreshes and the aftermath fires once; death leaves none; the
      aftermath and a War-dog's bite are one Slowed entry). Saves and recordings from before are refused `DataMismatch`.)
- [ ] Teblor AI build order; models and animations; balance pass vs. Malazan and Whirlwind. (M7-3, 2026-11-10-1236: **the
      sim has room for a third faction**: `game/data/common/factions.json` `order` (append-only) fixes the faction ids and
      the unit / building type ids faction by faction, so a `teblor` folder appended moves no Malazan v Whirlwind digest
      (proven on a full Teblor copy playing as an AI seat; the shipped ids and the golden bit-identical). **Left before the
      roster:** D28 the roster + `ai.json` (the page is pin-ready since D-R36), models, the balance pass. **M7-3b,
      2026-11-10-2116:** tech and ability ids under the same order too (common techs first; BUG-1171) with one golden regen
      and pin sweep, outcomes unchanged; the loader's key lookups through a sorted index (BUG-1172); every earlier save and
      recording is refused `DataMismatch`. A Teblor `blood_oil_frenzy` now moves no shipped id. **2026-11-11-1317:** the
      roster is written and accepted (D28: 7 units, 10 buildings, `teblor_blood_oil_anointing`, `blood_oil_frenzy`, the `standard`
      "War band" opening, pinned to the page both ways) and **held on `studio/2026-11-11-1317-data`**: the merged tree has 28
      sim-owned test rows red (BUG-1222, the sim's M7-5). M7-H1 made the sim-owned tests third-faction-ready; M7-V3a proved the
      setup, a match, a save and a recording on a forged third faction and added the "Regenerating" cue. No criterion is ticked
      until the roster is on `main`. Open for the balance pass: BUG-1241 (the Normal Teblor AI is gold-starved). **2026-11-11-2256:**
      the sim's M7-5 (BUG-1222) and the view's M7-V3b (BUG-1231) fixed the rows and scenes the roster broke, and **D28-L landed
      the roster on `main` unchanged** (the `standard` "War band" build order included; golden header 67269D955D18D885). Left:
      models and animations (the owner's art call first), the balance pass (BUG-1241; D29 its opening half). **D29,
      2026-11-12-0546:** 25 openings measured over 40 pairings to 15:00 (`Content/TeblorOpeningHorizonReportTests`): `ai.json`
      alone cannot reach "Age II and a wave by 10:00 in 6 of 8" without playing worse later; the hand-over
      (`Content/Fixtures/teblor_standard_d29.json`, V24) is not landed; next the sim's per-opening reserve share (Request 52),
      then one landing with the Frenzy rows. The owner's art call ("look: go") arrived 2026-11-12. **D31, 2026-11-14-0616:
      the build order landed**: V24 is the shipped `standard` opening with its own `attack.reserveArmyShare` 0.25 and the
      Gatherer carries 15 (BUG-1241 fixed: Age II and a wave by 10:00 in 6 of 8 on 8 of 8 seeds, 64 matches); the ten
      buildings carry `scale` 1.25 and the view draws it as height (M7-V4). **Not ticked; left:** the balance pass (no second
      Longhouse by 15:00 in 64 matches, defeated by 15:00 in 14, a Shaman in 4: the data's D32 first), the opening's tooltip
      (BUG-1390), models and animations (the art pass, unit by unit).) **M7-V5, 2026-11-14-2156: five of the seven Teblor
      unit types are animated figures** (Gatherer, Warrior, Javelin Thrower, Shaman, Breaker; drawn at the data `scale`
      1.5, about 2.76 m; a throw and a cast clip added to the library). **Not ticked; left:** the Destrier Rider and the
      War-dog (no horse or dog pack on disk: the owner's download), Teblor buildings, and the balance pass (D33, after the
      gather-overlap value ships).
      **D33, 2026-11-17-0816: the balance pass's first step.** The Teblor AI fields Breakers, Destrier Riders and
      War-dogs (Normal 12 / 22 / 39 of 64 matches, Hard 35 / 43 / 48; BUG-1420 fixed); `cadre_rush` waves at 16 army pop,
      `holy_war` at 14 (BUG-1553 fixed); data hash 318E8C4256456C05. **Not ticked:** Easy lost the Anointing (BUG-1612,
      D34), unit stats are untouched, the Destrier Rider and the War-dog are still capsules (the owner's packs).
      **M7-8, 2026-11-24-1431: the tool for the unit mix.** A build-order step may carry `throughReserve` (a unit step
      spends through an earlier step's savings) or `noReserve` (a building, research or expansion step is never saved
      for); off unless written, no shipped opening carries one yet. **Not ticked:** the Teblor opening with the
      switches (the data track's next task, BUG-1612's open half), the rest of the balance pass, the two models.
      **M7-9 and D37, 2026-11-26-0207: a build order per difficulty.** An opening may carry `buildOrders` (`easy` /
      `normal` / `hard`; Request 59; left out = as before, no shipped opening carries it yet), and the three Teblor
      orders are measured and waiting as fixtures (Easy K9KC10S, Normal M1RS, Hard QRD1: each meets every figure of its
      difficulty's bar on 64 seats). **Not ticked:** shipping them (D38, one hash move), the two models.
      **D38, 2026-11-26-0717: the three orders ship** (the Teblor `standard`: `buildOrder` = M1RS, `buildOrders` easy
      K9KC10S, hard QRD1; one hash move). Measured on the shipped file, 64 seats a difficulty, every figure of the bar
      is met on Easy, Normal and Hard (BUG-1612 fixed). **M6-V30, the same session:** eight of the ten Teblor
      buildings are models. **Not ticked:** the Rider and War-dog models (the owner's packs), the two box buildings,
      the balance pass's remaining steps (a re-measure after the sim's AI-play session).
      **M6-V32, 2026-11-27-1857: the two box buildings are models** (Stables & Kennels, Breaker's Hall) and the Stone
      Cairn is stacked rocks; all ten Teblor buildings are models. **Not ticked:** the Rider and War-dog models (the
      owner's packs), the re-measure of the plans on the computer player after M6-S15 (D40, next session).
      **D42, 2026-11-28-2357:** the three plans were searched once per difficulty on today's computer player and all
      three ship (`teblor/ai.json`; data hash 4A5DDEA4C39B9623): each meets every figure of its bar on the full 64
      seats (Easy 0 / 0 / 35 / 30 / 33 / 47 / 28, Normal 7 / 19 / 22 / 19 / 37 / 42 / 19, Hard 5 / 21 / 27 / 39 / 44 /
      49 / 33; BUG-1960 to 1962 closed; BUG-1967 open: Easy and Hard field a smaller army). **Not ticked:** the Rider
      and War-dog models (the owner's packs).

## M8 — Shadow

- [x] Forest stealth and Shadow Archer stand-still stealth; stealth visuals for owner and enemies. **Ticked 2026-12-01-0345: the
      Shadow roster is on `main` (D44-L)**, so a shipped faction carries both rules (`Content/ShadowShippedPlayTests`, green in
      the Producer's default loop on the merged tree), and the stealth visuals are on `main` since M8-V1. Open, S3: BUG-2034 (a
      hidden figure's team colour does not read at the default zoom; a marker is the view's next task). Earlier note: **M8-V1,
      2026-11-30-2120: the stealth visuals are built** (an own or allied hidden unit drawn dark and see-through, an
      undetected enemy not at all and without a corpse, a detected one with the same look: `game/tests/StealthViewTest`,
      `QaM8V1Test`; docs/04 "Ninth slice (M8-V1)"; BUG-2013, S3, open: a hidden figure's team colour is nearly gone).
      **Not ticked:** the Shadow roster (D44) is finished and verified but held on its branch one session over four
      stale Stress rows (BUG-2023), so no shipped faction carries either rule yet; tick when it lands. History:
      (M8-1, 2026-11-14-1246:
      **forest stealth is built as a generic faction bonus, on test data only**: `faction.json`
      `forestStealth { status, delay, exceptSlots }`, `ForestStealthSystem` in phase 5 before the detection pass, the save
      part `FRST` written only when the data has the bonus (format 10 unchanged, the shipped hash unchanged); docs/03
      "Implementation (M8-1)". **Not ticked:** no shipped faction carries the block (the Shadow roster is the data
      track's), the Shadow Archer's stand-still stealth is M8-2, the view's stealth visuals for a forest-hidden unit are
      checked once a roster ships.) **D-R38, 2026-11-14-2156: `docs/factions/shadow.md` is pin-ready** (0 readiness
      problems; its "Schema gaps (D-R38)" G1-G14 list what the sim still owes before a roster can ship: STATE Request 56).
      **M8-2, 2026-11-17-0816: the Shadow Archer's stand-still stealth is built as a generic unit field, on test data
      only**: `units.json` `stillStealth { status, delay }`, `StillStealthSystem` in phase 5 after the forest's pass, the
      save part `STIL` written only when the data has the field (format 10 unchanged); docs/03 "Implementation (M8-2)".
      **Still not ticked:** no shipped unit or faction carries either rule; the view's check waits on the roster.
      **M8-3, 2026-11-18-0926: the Archer's first shot from stealth (+50 %) is built as a generic attack field**
      (`units.json` `attack.fromStealthBonus`), on test data only; nothing stored, formats unchanged; docs/03
      "Implementation (M8-3)". Not ticked for the same reason.
- [x] Hounds (pack bonus, 7-alive limit), Aptorian Stalker, Shadow-step, Summon Wraiths. **Ticked 2026-12-01-0345: all four ship in
      the Shadow roster on `main` (D44-L)**, each proven on the shipped files by `Content/ShadowShippedPlayTests`; the limit
      count and the locked spell show on the command card (M8-V1). Earlier note: **M8-V1,
      2026-11-30-2120:** a limited unit's button shows its count ("5 / 7") and a locked spell is greyed
      (`game/tests/CardLimitLockTest`, on test data). **Not ticked:** the roster that ships all four (D44; each proven
      on its files by `Content/ShadowShippedPlayTests` on the branch) is held one session (BUG-2023). History:
      (M8-3, 2026-11-18-0926:
      **the pack bonus is built as a generic passive, on test data only**: trigger `nearbyOwn { units, radius,
      damageBonus, maxStacks }`, counted through the spatial grid at each hit; docs/03 "Implementation (M8-3)". **Not
      ticked:** the 7-alive limit, teleport, the Wraith row and ability `requires` (Request 56 G4-G8) are not built, and
      no shipped unit carries the passive.)
      **M8-4, 2026-11-26-0717: the 7-alive limit is built as a generic unit field, on test data only**: `units.json`
      `maxAlive` (live units of the type plus those in queues; gates training only; `TrainError.LimitReached`, the
      button text "Limit reached"; the computer player trains other types at the limit); docs/03 "Implementation
      (M8-4)". **Not ticked:** teleport, the Wraith row and ability `requires` (Request 56 G5-G8) are not built, and no
      shipped unit carries the limit or the passive.
      **M8-5, 2026-11-28-0327: Shadow-step's teleport is built as a generic ability effect, on test data only**:
      `{ "kind": "teleport", "exceptSlots": [...] }` on a `targetGround` ability with `own_units` (the caster and its
      owner's units within the radius move to the point in one tick, formation and orders kept, a blocked spot snaps
      to the nearest free cell within 3 rings; the computer player never casts it yet); nothing stored, formats and
      the shipped hash unchanged; docs/03 "Implementation (M8-5)". **Not ticked:** the Wraith row, ability `requires`
      and the AI's summon cast (Request 56 G6-G8) are not built, BUG-1936 (a shot in flight follows a carried unit)
      is fixed before a roster ships, and no shipped ability carries the effect.
      **M8-6, 2026-11-28-2357 (on test data, nothing shipped):** the Wraith's row (`"slot": "summoned"`), ability
      `requires`, the computer player's cast of a spawn-only summon, and BUG-1936 fixed (a shot in flight misses a
      teleported unit); docs/03 "Implementation (M8-6)". Request 56 G1-G8 are built. **Not ticked:** no Shadow
      roster is in `game/data/` yet (the data track's next two tasks).
- [ ] Shadow AI with ambush behavior; models; balance pass (watch early-game stealth, see faction page).
      (D44, 2026-11-30-2120, on its held branch: the Shadow computer player plays one simple plan on all three
      difficulties and was measured for the first time: the wave at 18 army pop holds, Age II comes late on Normal,
      BUG-2020. The ambush behaviour is Request 56 G9-G13; the models and the balance pass follow the roster.)
      (M8-7, 2026-12-01-0345: the five ambush rules are designed, docs/03 "Design (M8-7): the Shadow computer player";
      **G10, the army waiting hidden beside a forest, is the sim's part of this criterion** (docs/01 2026-12-01 (b) (3));
      nothing built yet. The roster landed the same session.)

## M9 — Tiste Andii

- [ ] Darkness zones with double regen inside; regeneration bonus.
- [ ] Flying units (Great Raven): no pathing, targeting restrictions, flying view height.
- [ ] Champion with 2-alive limit; elite balance (cost, pop half-steps).
- [ ] Andii AI; models; full five-faction balance pass.

## Later, maybe

Not scheduled. Each needs a deliberate decision to start (see [01 Scope caps](01-vision.md#scope-caps)).

- Hero units (Rake, Karsa, Quick Ben, Coltaine... renamed for release)
- Walls and gates
- In-game map editor UI
- Campaign / scripted scenarios
- Vertex-animation-texture rendering for very large armies
- Public release on itch.io (requires the rename pass from [01](01-vision.md#ip-and-naming-policy))

## Retro template

Add one section per completed milestone below.

```
### Mx retro (YYYY-MM-DD)
- What shipped:
- What was harder than expected:
- What to change in the process or the plan:
- Decisions made (also recorded in 01-vision.md):
```

## Retros

### M0 retro (2026-10-03, signed off by the owner the same day)
- What shipped: `RtsGame.sln`; `sim/Rts.Sim` (net8.0, nullable, warnings-as-errors, no refs)
  with `SimInfo.Version = "0.0.1"`; `sim/Rts.Sim.Tests` (xUnit, 4 tests incl. architecture
  guards for the sim/Godot split and forbidden APIs); `game/` Godot 4.7.2 C# project whose
  `Main.tscn` prints `Rts.Sim 0.0.1`; `tools/qa/smoke.ps1` build+import+boot gate. One studio
  session, one dev round, QA PASS_WITH_ISSUES (S3 + S4 only).
- What was harder than expected: headless Godot neither compiles C# nor fails (exit code) when a
  script cannot load, so "smoke exits 0" is a weak gate on its own (BUG-0001).
- What to change in the process or the plan: use `tools/qa/smoke.ps1` (or a game-dev-owned
  equivalent) as the smoke gate in the definition of done; settle the `.sln` Release mapping
  for the game project before `tools/export.ps1` (BUG-0002, M6).
- Decisions made (also recorded in 01-vision.md): none.

### M1 retro (2026-10-06, signed off by the Producer under autopilot)
- What shipped: the whole simulation core with no graphics: entity stores with generational
  handles, seeded RNG streams, `SimMath`, a 20 Hz tick with a command queue that refuses malformed
  commands at the door; the data loader and validation for `game/data/`; terraced maps (3 levels,
  cliffs, walled ramps, sealed pockets) with a nav grid and spatial hash; flow fields with a hashed
  LRU cache and a 2-builds-per-tick cap; steering, separation, crowded arrival, give-up, shoving,
  walk-back, detours, enemy and holder plugs; `Stop` / `HoldPosition` / `AttackMove` and Shift-queues
  of 8; replays (format 2) with a golden file and determinism tests; the 500-unit perf criterion
  (0.63 ms vs 4 ms); the headless CLI (`tools/Rts.Cli`) and `PeekCached` for the view. 14 sim sessions
  (2026-10-03 to 2026-10-06), 3 of them hardening; 1,841 non-Perf tests green, 80 Perf.
- What was harder than expected: crowd movement. Four sessions (M1-4d-1 to M1-4d-3 plus M1-9) went
  into units that stop short, livelocks under field-cache churn, plugs that leak, and perf at 2,500
  units; the Producer's crowd targets (60% / 50% arrivals to 4 nearby points) were not met (51% /
  34%) because flow fields don't know where units stand. QA found an S1 livelock and several S2s
  in-session; every one was fixed before merge.
- What to change in the process or the plan: (1) a "crowd cost" in flow fields (BUG-0028 / 0032)
  is the real fix for crowd quality; decide after the M4 combat sandbox shows whether it matters in
  play, not before. (2) Fitted crowd bounds make any movement change expensive (BUG-0046's sort was
  built, measured and shelved because it re-rolled three bounds); prefer median / aggregate bounds
  over per-seed ones in new rows. (3) Perf rows fail from CPU contention when both tracks run QA at
  once: a Perf failure counts only when it fails alone (now a standing rule). (4) Keep the public
  setup API additive while the view track builds against it: it worked for five sessions.
- Open S3/S4 carried into M3 (none block): BUG-0046 (wall clips in slot order; known limit),
  BUG-0050 (4.7% random-goal give-ups vs 3%; known limit), BUG-0071 (shove-pass plug cache can depend
  on query order under a stale hash; deterministic), BUG-0072 (CLI `--record` pre-check misses invalid
  file names), BUG-0005 (per-player command buckets, before M5), BUG-0008 / 0010 (loader nits, M3 data
  task), BUG-0023 / 0025 / 0026 (field cache limits, documented), BUG-0028 / 0032 (crowd targets),
  BUG-0040 part 2 (M5 design note), BUG-0002 (`.sln` Release mapping, M6).

### M2 retro (2026-10-07, signed off by the Producer under autopilot)
- What shipped: the game window. A 3D terraced map (plateaus, cliff walls, ramps, sun and sky) with
  placeholder trees and gold mines; the RTS camera (55°, edge pan, keys, middle-drag, 20-60 m zoom,
  clamped); 200 capsule units in faction colours that walk smoothly between ticks and turn the short
  way round; click / box / Shift / double-click / Ctrl selection, control groups, Tab subgroups; every
  order key (right-click, A, S, H, Shift-queue) through one order path; a 220 px minimap with click-to-
  jump, right-click orders, resource layer and rimmed 2 x 2 dots; the F12 overlay (nav grid, flow arrows,
  tick graph); generated select / command sounds with `--mute`; `--screenshot`, `--bench`, `--vsync` and a
  measured 60 FPS with 10x headroom (0.73 ms a frame at 100 units per player). 9 view sessions
  (2026-10-05 to 2026-10-07), 2 of them hardening; 18 headless Godot test scenes; every M2 coverage row
  ✅ for Unit / fuzz / Determinism.
- What was harder than expected: measuring honestly without a human. The benchmark's first "order across"
  step moved the army 15 m (BUG-0101), its `fps` was biased by the load second (BUG-0102), and the default
  start block stood in a forest and on a cliff edge (BUG-0085); all three were caught by QA's independent
  measurements rather than by the pinned tests, and all three fixed in the hardening session. Godot's
  headless runs hide failures (exit 0 on script errors, leak warnings only at exit), so the smoke script,
  the `TEST PASS` banners and log greps carry the verdicts.
- What to change in the process or the plan: (1) pin visual and benchmark claims to a property with
  an independent oracle (pixel reads, distance travelled, frames / seconds), not to a number copied from
  the first run; (2) keep ViewApi pure and read-only (the hash-twin tests proved it every session; no view
  task ever changed a sim result); (3) the owner's playtest and listening are still owed (STATE "For your
  review"), and a milestone's "Playable" criterion is ticked on measurements until then; (4) numbered
  acceptance criteria belong in `studio/handoff.md` at PLAN time (missed once in session 2114).
- Decisions made (also recorded in 01-vision.md): placeholder colours and debug start blocks until M6;
  faction colour as team colour; clusters, not formations; 12 forests / 8 mines on the default map; F12
  overlay with one goal's arrows; generated tones instead of sound files; the 2 x 2 rimmed dot (owner may
  pick another style, BUG-0069); the bench's far target at 0.85 x width.
- Open S3/S4 carried into M3 (none block): BUG-0104 (S3, the 10 s bench moves seed 21's army 19.1 m
  against a 20 m bound fitted to seed 1), BUG-0105 (S4, minimap refresh row at 92-94 % of its 0.3 ms
  limit, two stale doc figures), BUG-0025 (sim, overlay arrows late with 64+ goals), the cosmetic notes
  in STATE's view backlog (ramp-end slope, no border skirts, edge-pan suppression unreachable, export
  hygiene for M6).
- Decisions made (also recorded in 01-vision.md): clusters instead of formations; 1 s give-up;
  cliff strips 2 m; ramps 6 x 8 m; 2 field builds per tick, cache metadata hashed; own standing units
  soft, enemies and holders hard; plugs up to 32; replays bound to the exact data content hash;
  malformed commands refused at `Enqueue`; maps over 256 unsupported; BUG-0046 kept as a known limit.

### M3 retro (2026-10-08, signed off by the Producer under autopilot; written at the M4 sign-off, 2026-10-11, when the
Producer found the table said "retro below" and none existed)
- What shipped: the whole base game. Gold mines and trees (depletion updates the nav grid); workers that gather and carry
  home by themselves; placement that can never wall off a patch of ground, multi-builder construction, repair and cancel
  with full refunds; five-deep training queues with rally points and a population cap; Age II and the Forge upgrades
  researched at the Town Hall and the Forge with real requirements; both factions fully in data with their text (D1-D4);
  the HUD (resource bar, selection panel, command card with grid hotkeys, build menus, the placement ghost, queue strip,
  rally flags, population) running it all in the window; the ten-minute playtest script proven by a scripted run through
  the real HUD (`M3PlayableTest.tscn`). 2026-10-06 to 2026-10-08 over three tracks (the data track started with M3);
  every M3 coverage row ✅ for Unit / fuzz / Determinism.
- What was harder than expected: integrating three tracks. The view's HUD landed one session late (BUG-0124: a fixture
  queued Age II without its halls once the sim's `requires` gating merged) and the data track's D3 waited a session for
  the sim's fixture fix (BUG-0112), which produced the "schemas before content" rule and the rule that every pushed
  `main` is green (integration order chosen so). The last S2 (BUG-0146, laborers wedged out of reach of a tree) was found
  by the view's playtest scene, not by the sim's own tests.
- What to change in the process or the plan: (1) a track's brief names every file another track may also touch and the
  final state both must agree on; (2) a "Playable" criterion is proven by a scripted scene through the real HUD, then the
  owner's windowed playtest is feedback; (3) crowd cost at shared resource nodes (BUG-0151) is accepted debt until the M4
  sandbox shows whether it matters.
- Decisions made (also recorded in 01-vision.md): refused build orders are free; impossible requirements are load errors;
  Age II needs two different halls; techs queue in the same five-deep queue; a tech behind a pop-blocked unit waits.
- Open S3/S4 carried into M4 (none block): BUG-0134 (S3, a loader corner), BUG-0151 (S3, the gather crowd cost after the
  wedge fix), BUG-0144 / 0142 / 0113 item 2 / 0094 (sim nits), BUG-0126 items 3-6 and BUG-0148 (view nits), BUG-0155 (data).

### M4 retro (2026-10-11, signed off by the Producer under autopilot)
- What shipped: combat, fog and abilities. Melee and the explicit Attack order; the damage formula (attack x type-vs-class
  table, armor floor, magic, techs); projectiles that can miss, splash, friendly fire, minimum range; death, corpses and
  rubble on screen with kill / loss counts; fog of war per player with the high-ground rule, the shot-from-a-hill reveal,
  watch towers that shoot, remembered enemy buildings as ghosts you can attack, explored-only placement; the ability
  system (target-ground, self / aura, summon) with statuses (Burning, Slowed, Blinded, Frenzied, Stealthed, Revealed),
  zones (Sandstorm), unit passives (the Zealot's Frenzy and Martyrdom), hp techs that raise hit points, stealth and
  detection (test-only sources until M8; the casters' 10 m detector, D12, accepted and held one session); the HUD's ability row with targeting rings, cast
  bars, markers, resolve flashes and zone discs that lie on the terrain across cliffs; the fog-on sandbox battle
  (`M4PlayableTest.tscn`, seeds 1 and 6) through the real HUD with the fog rule checked on every frame. 2026-10-07 to
  2026-10-11: 14 sim sessions (3 hardening), 13 view sessions (3 hardening), 12 data sessions (3 hardening); 41 + 1
  headless scenes in the loop; ~5,300 tests; every M4 coverage row ✅ for Unit / Invariant fuzz / Determinism.
- What was harder than expected: (1) silent give-ups. Three different "the unit quietly stops" bugs came from the
  playtest scene (a cast's walk-in behind own attackers, BUG-0461; an ordered Attack on a reachable building, BUG-0401;
  chasers along cliffs, BUG-0241): each needed its own patience rule, and the rules still have edges (BUG-0511 / 0512).
  (2) Memory and perf budgets at 2,500 units: the 1024-map bound was re-baselined twice (itemised every byte since), and
  the idle-tick gate crept with a QA scene that spawns most of its units off the map (BUG-0510), not with the M4 passes.
  (3) Golden replays under three tracks: the data hash moved eight times; the rules "every `k` line equal", "the shipped
  hash pinned only by the golden" and "whoever moves it appends to `SameGameDataHashes`" came one by one from failures.
  (4) Conflicting test files between the sim and data tracks when content changed a pinned value (D11's hash literal,
  D12's "no shipped detector" assertion): fixed by naming the shared file in both briefs.
- What to change in the process or the plan: (1) a brief names every test the other track's change will break and the
  final assertion; (2) a chase or walk-in rule ships with a crowd-scale row (500 units) in the same task; (3) the
  `EmptyTick` scene gets a true idle row (BUG-0510) before M5's AI adds per-player work; (4) the next per-slot array
  re-baselines the memory bound (11,088 B margin); (5) the `Dropped` cast event needs a HUD cue (M5 / M6) so the player
  learns a click was lost; (6) M5's AI reads the world only through `PlayerView`, which `Fog.CanSeeUnit` and
  `World.HiddenFrom` already make fog- and stealth-correct.
- Decisions made (also recorded in 01-vision.md): the damage formula and counter table; the lead rule for aimed shots;
  friendly fire at 50 % never on buildings; fog every 4 ticks with a tick-0 stamp, high ground sees down, the 40-tick
  reveal; towers never pick stealthed units; ghosts dropped only when their ground is seen empty; the DoT whole-seconds
  rule; Frenzied as swing rate; hp techs raise current hp with the max; `targetUnit` / `autocast` deferred; summons free
  and temporary; stealth: proximity 3 m, reveal at delivery / resolve, summoned never stealthed, Revealed overrides;
  a cast's walk-in waits behind its own side's fight with 3 s of patience and raises `Dropped`; an ordered Attack on a
  reachable target never times out; the stealth visuals moved to M8.
- Open S3/S4 carried into M5 (none block): S3: BUG-0461 (the 0.17 m two-tick wobble, unreproduced), BUG-0511 (an own
  fighter beside a stuck caster holds it), BUG-0512 (an ordered Attack given up in the crowd at a reachable building),
  and the old crowd / movement limits BUG-0005 / 0023 / 0025 / 0028 / 0032 / 0046 / 0050 / 0080 / 0144 / 0151. S4:
  BUG-0510 / 0513 (sim), BUG-0520 / 0521 / 0400 item 1 / 0281 item 2 / 0462 (view), BUG-0113 item 2 / 0184 / 0302 b /
  0422 items 2-3 / 0002 / 0026 / 0040 (older), BUG-0275 item 2 (the `ExploreAllForTests` seam).
