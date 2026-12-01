# BUG-1983: A Catapult swing given up before its release, saved and loaded before its cooldown ends, swings its arm once with no stone

| Field | Value |
| --- | --- |
| Severity | S4 |
| Status | fixed (M6-VH12, QA-verified 2026-12-01-0345) |
| Found | 2026-11-29-0917, task M6-V35 (developer; latent, a known limit) |
| System | unit views (the machines' swing, `UnitViews.SwingShare` / `NoteGivenUpSwings`) |
| Fixed by | M6-VH12 (2026-12-01-0345, view track): `UnitViews.NoteOf` reads the sim's saved `UnitStore.LastSwing` |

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

## Fix (M6-VH12)
`UnitViews.NoteOf` reads `UnitStore.LastSwing` (GivenUp: at rest; ReleasedNothing on a ranged machine: eased back with the
stone kept; Released: thrown). The view's own notes are removed. Rows: `game/tests/QaM6V35Test.cs` (B),
`game/tests/NoShotArmTest.cs` (L).

QA (2026-12-01-0345): `game/tests/QaM6VH12SwingTest.cs` (new, red on the base): the Catapult and the Ram, each ending
(Released, GivenUp by a Stop mid-windup, ReleasedNothing: the target freed or a Stop landing on the release tick), saved
after every tick from the windup's start to the cooldown's end and loaded into a fresh view: 479 loads, 0 drawn otherwise
than live (share, angle, stone, log pose, `LastSwing`, hash); given up: at rest with the stone kept for the whole cooldown;
released nothing on the Catapult: the stone never hidden; and a freed slot reused by a new Catapult reads no swing. On the
base the Catapult's given-up and released-nothing rows and the Ram's given-up row draw a throw after the load (92, 91 and
54 loads; e.g. live 0.00 deg, loaded -56.36 deg). `QaM6V35Test -- --strict` (B) -0.00 against -0.00 and `NoShotArmTest --
--strict` (L) -33.82 / -0.00 with the stone in, as live: PASS. A Ram blow that released nothing still swings fully, as
docs/04 says.
