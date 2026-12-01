# BUG-2034: After M6-VH12, hidden figures and hidden Catapults still cannot be told apart by colour at zoom 40 (Bone on sand, every colour on the upland)

| Field | Value |
| --- | --- |
| Severity | S2 (M6-VH12 criterion 1 not met; the brief's QA focus: "cannot be told apart in some colour or on some ground = FAIL") |
| Status | open (needs a Producer / owner decision: not closable inside the brief's limits, see Notes) |
| Found | 2026-12-01-0345, task M6-VH12 (QA) |
| System | view: `UnitViews` hidden look (`HiddenOpacity` 0.3, `HiddenDarkness` 0.7, `HiddenTeamDarkShare` 0.5), `team_colour.gdshader` |
| Fixed by | |

## Repro
1. `& $env:GODOT --path game res://tests/StealthViewTest.tscn -- --shots <dir>` (windowed, 1152 x 648, zoom 40).
2. Open `stealth-colours-1-4.png`, `-5-8.png`, `-1-4-upland.png`, `-5-8-upland.png`, `stealth-own-vs-found-enemy-sand-8-2.png`
   and `-upland-8-2.png` at real size. Back row hidden (capsule, figure, Catapult per colour), front row seen.

## Expected
Criterion 1: "an own hidden figure and a found enemy's of another colour can be told apart at real size, in every one of the
eight colours on both grounds, and a hidden figure is still plainly different from a seen one".

## Actual
- Hidden capsules: every colour plainly readable on both grounds (pass).
- Hidden is still plainly different from seen (pass; BUG-2011 not back). The mid-ease picture (look 0.45) shows no pop.
- **Hidden figures, sand:** a faint tint at best. Jade, Crimson, Cobalt, Violet just about at real size; Iron, Ochre, Rose
  and **Bone** read as ground-coloured grey-brown. Bone (157, 146, 121) and Ochre (163, 144, 110) are the same smudge;
  `stealth-own-vs-found-enemy-sand-8-2.png`: own hidden Bone Heavies and the found Ochre Heavies look the same.
- **Hidden figures, upland:** all eight colours are the same green-grey: Crimson (142, 144, 101), Ochre (144, 150, 99),
  Bone (141, 155, 116), Iron (121, 139, 102). Own Bone against found Ochre on the upland: not told apart.
- **Hidden Catapults:** the same brown in all eight colours at real size on sand (means 145-163, 133-144, 105-118) and the
  same green-brown on the upland. docs/04 "Clean-up (M6-VH12)" says "a hidden machine keeps a tint on its team panels":
  only visible at 3x.
- Own Iron beside a found Crimson on sand: told apart only when looked for (the Crimson column is slightly warmer).
- The scene's own measured means reproduce the developer's numbers exactly (same pixels).

## Notes
- **Measured levers (QA scratch copy only, never the product; `StealthViewTest`'s printed means, hidden figure on sand):**

  | Variant | Crimson | Bone | Jade | upland Crimson |
  | --- | --- | --- | --- | --- |
  | shipped (opacity 0.3, share 0.5) | (160, 135, 110) | (157, 146, 121) | (138, 143, 110) | (142, 144, 101) |
  | share 0 (team not darkened) | (166, 136, 111) | (171, 161, 134) | (138, 151, 114) | (150, 144, 102) |
  | share -1.5 (team brightened 2.05x) | (181, 137, 114) | (190, 180, 154) | (140, 168, 124) | (167, 145, 106) |
  | `HiddenOpacity` 0.45, share 0.5 | (151, 117, 100) | (144, 134, 115) | (117, 134, 101) | (137, 123, 91) |

  Only brightening the team texels (a negative share) makes the figures' colours visibly separate at 3x, and Bone stays
  near the sand either way (sand (194, 181, 142); even a seen Bone figure is (187, 179, 165)). Raising `HiddenOpacity`
  to 0.45 makes figures darker, not more colourful.
- **Inside the brief's limits it cannot be closed:** the brief fixes "the team-coloured part darkened about half as much as
  the rest" and keeps `HiddenOpacity` / `HiddenDarkness`. Darkening less (share 0) moves the colours only a few levels.
  Options for the Producer / owner: (a) team texels brightened rather than darkened (a shader factor below 0, no new
  constant beyond the share; changes the ruling's wording); (b) team texels drawn more opaque than the rest (a per-texel
  alpha in `team_colour.gdshader`; changes what `HiddenOpacity` means for the team part); (c) a small team-coloured marker
  under hidden units (a new look element); (d) accept: own and enemy hidden figures are told apart by the health bar,
  ring and hover (BUG-2013's "keep"). Bone on sand stays the hard case under (a) to (b); only (c) solves it.
- The Shadow roster (merged from `origin/studio/2026-11-30-0427-data` in a QA scratch copy) has no models yet: its hidden
  Archers and Edur Warriors are capsules and keep their colour (Crimson / Jade, Bone / Ochre told apart). When its models
  arrive they inherit this bug.
- Related: BUG-2013 (the original report), BUG-2011 (the look's two constants).
