# BUG-2012: An undetected hidden enemy killed in the first frame after a load leaves a corpse (BUG-2010's record is empty until the unit views' first sync)

| Field | Value |
| --- | --- |
| Severity | S2 (M8-V1 QA focus (2): "nothing of an undetected hidden enemy leaks (... a death marker when it dies unseen) ... A leak found with a fix of a few lines = FAIL, for one fix round"; BUG-2010's ruling: "no corpse marker or wreck for a unit that was not drawn when it died in a seen cell". The window is narrow, see Notes: the Producer may rule it S3) |
| Status | fixed |
| Found | 2026-11-30-2120, task M8-V1 (QA re-check, fix round 1) |
| System | view: `game/scripts/UnitViews.cs` (`_hiddenAliveGen`, `HidAtLastLook`), `game/scripts/CombatViews.cs` (`KeptDeaths`), `game/scripts/Match.cs` (`Start` / `StartLoaded`: `UnitViews.Bind` with no first sync) |
| Fixed by | M8-V1 fix round 2 (`5cbafa4d`), QA-checked 2026-11-30-2120 |

## Repro
`game/tests/QaM8V1Test.tscn` row (G) (prints `KNOWN BUG-2012`; fails with `-- --strict`):
1. Stealth test data (`M8TestData.Stealth`), a 3-player team match with fog. An enemy Heavy stands still in a seen cell
   until it is Stealthed and undetected (not drawn). Its HP is held at 1, and an own Catapult's splash on a seen enemy
   Laborer 1 m away kills it.
2. The sim is saved on the tick before the death, then loaded into a fresh `Match` through `Match.StartLoaded`.
3. Its first frame runs in the scene tree's order: `SimRunner` (the first child of `Match`) ticks before `World3D/UnitViews`
   syncs. Then the unit views sync, and the combat views sync.
4. `& $env:GODOT --headless --path game res://tests/QaM8V1Test.tscn -- --strict`

## Expected
No corpse. The unit is Stealthed and undetected when the save loads (`hidden and undetected on load True`), so it is never
drawn, and it dies in a cell the player sees.

## Actual
```
(G) load, views synced before the first tick: saved on tick 1080, hidden and undetected on load True, died on the loaded sim's first tick True (tick 1081, live run 1081): corpse shown 0, held back 0
(G) load, first tick before the first view sync (tree order): saved on tick 1239, hidden and undetected on load True, died on the loaded sim's first tick True (tick 1240, live run 1240): corpse shown 1, held back 0
QA M8V1 TEST FAIL: (G) BUG-2012: ...
```
The control row passes: with one `UnitViews.Sync` before the first tick, the corpse is dropped. The tree-order row fails.

## Notes
`HidAtLastLook` reads `_hiddenAliveGen`, which `UnitViews.Sync` writes. `UnitViews.Bind` makes the array new (all 0) and
does not sync. `Match.StartLoaded` binds the views and returns; ticking starts on the next frame, and there the
`SimRunner` is processed before `World3D/UnitViews`. A load takes longer than a tick, so that frame's delta is large, and the
runner usually runs one or more ticks before the unit views first look. A hidden enemy that dies on one of those ticks
has no record, so `KeptDeaths` keeps its death, and its corpse (or a Catapult's wreck) shows.
The window is narrow: only the ticks of the first frame after a load. The same root cause is behind the developer's own
caveat, "units spawned and killed between two view syncs are never recorded". That needs a unit that is Stealthed within
one frame of spawning, which no current stealth source does (both have a delay of seconds).
A likely fix of a line or two: sync the unit views once at the end of `Match.Start` / `StartLoaded`, after the fog is bound
(for example `units.Sync(sim.World, 0f)`), so the record holds the loaded state before the first tick. Keep row (G)'s
control green.

## Fix (M8-V1 fix round 2)
`Match.Wire` (shared by `Start`, `StartLoaded` and `StartReplay`) calls `units.Sync(sim.World, _runner.Alpha)` once right
after the unit views are bound and given the fog, runner and camera, so `_hiddenAliveGen` holds the started, loaded or
replayed state before the runner's first tick. Regression: `QaM8V1Test` row (G), tree order, now prints `corpse shown 0,
held back 0` and the scene prints `QA M8V1 TEST PASS` with `-- --strict` (it printed `corpse shown 1` before). The caveat of
a unit spawned and Stealthed between two view syncs is unchanged (no current stealth source can do that).

## QA re-check (fix round 2, session 2026-11-30-2120)
VERIFIED. `QaM8V1Test` (worktree, headless, no `--strict` flag): both (G) rows print "hidden and undetected on load True, died on
the loaded sim's first tick True ... corpse shown 0, held back 0"; `QA M8V1 TEST PASS`. Row (G) is now a hard check on every
run (the `--strict` flag is accepted and ignored). New check in both (G) rows: right after `Match.StartLoaded`, before any
tick, the Wire-time look agrees with the loaded fog on every slot (no seen unit recorded as hidden, no hidden unit drawn, no
dead slot shown) and the enemy's hidden record equals "hidden on load": 0 disagreeing slots. Wire-path scenes green:
`SaveLoadTest`, `ReplayPlaybackTest`, `MatchOverViewTest`, `StealthViewTest`, `QaM6V14Test`, `QaM6V9Test`, `CombatViewTest`,
`BuildingGroupsTest`, `SelectionTest`, `QaM8V1*`; smoke PASS.
