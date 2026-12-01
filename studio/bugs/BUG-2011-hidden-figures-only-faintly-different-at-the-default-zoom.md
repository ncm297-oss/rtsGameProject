# BUG-2011: At the default zoom a hidden figure reads only faintly different; the developer's pictures were taken closer than the closest zoom

| Field | Value |
| --- | --- |
| Severity | S3 (readability; the constants are the owner's to tune) |
| Status | open |
| Found | 2026-11-30-0427, task M8-V1 (QA) |
| System | view: `UnitViews` hidden look (`HiddenOpacity` 0.45, `HiddenDarkness` 0.5) |
| Fixed by | |

## Repro
Windowed: `& $env:GODOT --path game res://tests/QaM8V1Test.tscn -- --shots <dir>` (and again with `--placeholder`). It
saves `qa-open-zoom40.png` / `qa-open-zoom60.png` (own grey-blue and ally orange: a capsule, a Heavy, a Crossbowman and
a Catapult hidden in the back row, the same walking seen in front, own selected, all hurt so the bars show) and
`qa-forest-zoom40.png` / `-60` (six figures hidden at a forest edge, one seen Heavy walking).

## Expected
Brief M8-V1 C: an own or allied hidden unit is "a dark, see-through figure, plainly different from a normal one at the
default zoom (40) and in every team colour". Rule 92 asks for the developer's own picture at the default zoom.

## Actual
- The developer's pictures (`stealth-own-ally.png`, `stealth-colours-1-4.png`, `-5-8.png`) are at zoom 20 and 18
  (`Camera.SetZoom(20f)` / `(18f)` in `StealthViewTest`); the camera's range is 20 to 60, default 40. None is at the
  default zoom.
- At zoom 40 a hidden capsule is plainly different (own grey: pixel (100, 103, 104) hidden against (126, 134, 145) seen).
  A hidden figure is about 12 px tall and reads as a fainter, browner smudge of itself: told apart side by side and by
  the white stealth mark over it, but not "plainly" on its own. At zoom 60 (fully out) only the mark tells them apart.
- A light team colour gets pale, not dark: the ally's (orange) hidden capsule on sand is (208, 171, 104) against (239,
  193, 91) seen and (193, 181, 142) ground. It reads as "faded into the sand" rather than "dark".

## Notes
Not a FAIL: every unit does change, the mark is there, and the numbers are view constants the brief asks the owner to
judge (docs/04 "Ninth slice (M8-V1)"). Options for the owner: a lower `HiddenOpacity` (0.3) or a stronger
`HiddenDarkness` (0.7) for figures; or a rim or outline at far zoom. The developer should retake the pictures at zoom 40.

## Status at 2026-11-30-2120 (resumed QA)
Not re-shot this round: the early gate failed. The constants are unchanged at `0955f94a`
(`UnitViews.cs:252` `HiddenOpacity = 0.45f`, `:255` `HiddenDarkness = 0.5f`). Producer ruling: stays S3 but is folded
into fix round 1, because criterion 3 says "plainly different at the default zoom". Retake the developer's pictures at
zoom 40. Tune the two constants (about 0.3 opacity, about 0.7 darkness) so that, at zoom 40, a hidden figure (not only
a capsule) reads plainly on its own in both a light and a dark team colour, and a light colour goes dark, not pale.
At zoom 60 it is acceptable to rely on the white mark. Put the new values in docs/04.

## Fix (M8-V1 fix round 1)
`UnitViews.HiddenOpacity` 0.45 -> 0.3, `HiddenDarkness` 0.5 -> 0.7 (docs/04 "Ninth slice (M8-V1)" table updated).
`StealthViewTest`'s pictures are now at the default zoom: `stealth-own-ally-zoom40.png` / `-zoom60.png` and
`stealth-colours-1-4.png` / `-5-8.png` at 40. Measured on `qa-open-zoom40.png` (`QaM8V1Test -- --shots`): sand (193, 181,
142); the ally's orange capsule hidden (133, 105, 63) shaded to (201, 171, 116) lit, seen (242, 197, 95), so it goes darker,
not paler; the own grey capsule hidden (89, 89, 83) against (126, 134, 145) seen; a hidden figure is a dark see-through
silhouette without its team colour, (67, 57, 54) to (126, 117, 91). At zoom 60 the white mark tells them apart.
Regression: `StealthViewTest` (O) checks the drawn transparency and darkening against the constants.
