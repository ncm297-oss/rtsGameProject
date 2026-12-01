# BUG-2013: With the new hidden look (0.3 / 0.7), an own hidden figure and a detected enemy's look alike at the default zoom

| Field | Value |
| --- | --- |
| Severity | S3 (a look, and a conflict between the BUG-2011 ruling's constants and criterion 3's "every one of the eight player colours still tells own from enemy"; the Producer's or owner's call) |
| Status | open |
| Found | 2026-11-30-2120, task M8-V1 (QA re-check, fix round 1) |
| System | view: `UnitViews.HiddenOpacity` / `HiddenDarkness`, `team_colour.gdshader` `hidden_dark` |
| Fixed by | |

## Repro
1. `& $env:GODOT --path game res://tests/QaM8V1Test.tscn -- --shots <dir>` (windowed). The picture
   `qa-own-vs-enemy-hidden-zoom40.png` shows three own hidden Heavies (Iron, left) beside three enemy hidden Heavies
   (Crimson, right) that the own ones detect (proximity), with one seen Heavy of each below. Its log:
   `(pic duo) slot 13 owner 2: Stealthed True, detected by own True, shown True, look 1.00`.
2. `& $env:GODOT --path game res://tests/StealthViewTest.tscn -- --shots <dir>`: `stealth-colours-1-4.png` and
   `-5-8.png` (back row hidden, front row seen, every player colour, zoom 40).

## Expected
Criterion 3: "every one of the eight player colours still tells own from enemy". Criterion 4: a detected enemy's hidden
unit is drawn "with the same see-through look". Together, the team colour is what tells an own hidden figure from a found
enemy one.

## Actual
At zoom 40 a hidden figure is a dark, brown-grey silhouette about 15 x 20 px. The team colour of its cloth is nearly gone.
In the enemy picture, enlarged six times, the Crimson hidden Heavies are a little warmer than the Iron ones. At real size,
the two columns look the same. Only the seen pair below (one Iron, one Crimson) reads at a glance. In the colour
pictures, the hidden figures of Ochre, Crimson, Cobalt, Violet, Rose and Bone cannot be told apart. Jade and Iron keep
a faint tint. Capsules and the Catapult keep their hue.
On capsules, related: a light colour's lit half takes the sand's colour. Bone (#E3D3AC) is close to the sand even when seen. Hidden, the Bone capsule's lit top
averages (197, 187, 155) on sand of (193, 181, 142), and only its shaded half (123, 119, 100) shows. The Shadow's units are capsules
until their models arrive (`m8v1-rehearsal-hidden-archers.png`: Iron capsules, which read well).

## Notes
This follows from the BUG-2011 ruling: about 0.3 opacity and 0.7 darkness, so that a hidden figure "reads plainly on its
own". It does that. docs/04 says so ("a dark see-through silhouette without its team colour at zoom 40"). The cost is that
own and enemy can no longer be told apart among hidden figures. A health bar (when hurt), a selection ring or hovering
still tells them. Options for the Producer or owner: keep it (rule that the bar, ring and hover are enough); darken
everything but the team surface (the shader knows the team mask); lower `HiddenDarkness` for figures only; or add the
"detected" marker that docs/03 M4-V8 allowed (Question 2 in docs/04, recommended "keep").

## Fix (M6-VH12, partly; see docs/04 "Clean-up (M6-VH12)" Question 1)
The team colour is darkened by `UnitViews.HiddenTeamDarkShare` (0.5) of the rest's: a model's team texels through
`team_colour.gdshader`'s `hidden_team_dark`, a capsule's overlays toward its own colour darkened. Rows: `StealthViewTest` (C).
Capsules and machines keep their colour plainly; figures keep a faint tint; Bone on sand is not told apart, because the
see-through (`HiddenOpacity` 0.3) dominates.

QA (2026-12-01-0345): the mechanism holds (`StealthViewTest` (C) PASS on head, 24 rows red on the base with stubs that keep
the base's look). Capsules keep their colour plainly on both grounds. Figures and Catapults do not read their colour at
real size on the upland in any colour, nor Bone / Ochre / Iron / Rose figures on sand, and hidden Catapults are the same
brown in every colour (the developer's "machines keep their colour plainly" holds only at 3x). Still open as BUG-2034
(S2 for M6-VH12's criterion 1), with the measured levers and the options for the Producer / owner.
