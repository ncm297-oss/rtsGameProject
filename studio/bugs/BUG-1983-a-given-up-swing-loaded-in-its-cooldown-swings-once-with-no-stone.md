# BUG-1983: A Catapult swing given up before its release, saved and loaded before its cooldown ends, swings its arm once with no stone

| Field | Value |
| --- | --- |
| Severity | S4 |
| Status | open |
| Found | 2026-11-29-0917, task M6-V35 (developer; latent, a known limit) |
| System | unit views (the machines' swing, `UnitViews.SwingShare` / `NoteGivenUpSwings`) |
| Fixed by | |

## Repro
1. A Catapult attacks a unit; in its 0.4 s windup the target dies (or it is told to Stop).
2. Within the next 5 s (its cooldown), save the game and load it.
3. Watch the Catapult after the load.

## Expected
The arm stays at rest until its next windup (as it does live and in a replay: `MachineArmTest` (6)).

## Actual
About a windup's time after the swing was given up, the loaded match's arm jumps to the stop beam and is winched back over
the cooldown, with no stone thrown.

## Notes
- The sim's cooldown counts down the same after a release and after a swing given up in its windup (`WindupTicks` is set to
  0 either way, `CooldownTicks` keeps counting), so no saved field tells the two apart. The view notes a given-up swing on
  the tick it sees it (from the runner's every tick), which a load starts without.
- QA (M6-V35) confirmed: `game/tests/QaM6V35Test` row (B), Stop mid-windup, saved 12 ticks later, loaded into a fresh
  view: `live arm -0.00 deg, the loaded view -55.29 deg` (prints `KNOWN BUG-1983 (open)`, fails only with `-- --strict`).
  BUG-1984 is the same family live (a windup that ends with no shot).
- Exact fix: one remembered bit in the sim (the swing released), with a save-format step taken for other reasons. docs/04
  "Unit models" (M6-V35) Question 2.

## M6-V36 (the same family)
- A windup that ends with no shot (BUG-1984's cure is a note the view takes live, from the shots of the release tick) loaded
  inside its cooldown is drawn as a throw: `NoShotArmTest` (L), saved 3 ticks after the release: the loaded view's arm at
  -56.70 deg with the stone out against the live -33.82 with the stone in; 20 ticks after: -48.09 / out against the live 0.00 /
  in. Prints `NO SHOT ARM TEST KNOWN BUG-1983 (open)`, fails only with `-- --strict`. In a recording it is drawn as live.
- The Ram's log (M6-V36 `hang`) shares the arm's timing and its given-up note, so a Ram swing given up before its hit and
  loaded inside its cooldown swings the log once. Not a separate row.
- The exact fix stays one remembered bit in the sim, now "the swing released a shot" (it covers both).
