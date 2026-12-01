# BUG-2021: the Watch Tower's attack (value, cooldown, range) and detector radius are held to their page by no content check, for any faction

| Field | Value |
| --- | --- |
| Severity | S3 (a pin gap: a wrong number would ship unnamed; every shipped number equals its page today) |
| Status | open |
| Found | 2026-11-30-0427, task D44 (QA focus 1: 30+ one-number mutations of the Shadow files) |
| System | content pins (`Content/BuildingContentTests` and the QA building tables) |
| Fixed by | |

## Repro
On a scratch copy of the tree (D44's head, `a9f0089d`), change one number in a faction's `buildings.json` Watch Tower
`attack` and run every content row of the default loop:
`dotnet test sim/Rts.Sim.Tests --no-build --filter "(FullyQualifiedName~.Content.)&Category!=Stress&Category!=Soak&Category!=Perf"`.

| Mutation | Rows red | Which |
| --- | --- | --- |
| `shadow_spire` `attack.range` 18 -> 16 | 3 | only the hash-history rows (`D38ShippedOrdersTests.TheHashMovedOnce_*`, `QA.D38QaTests.TheShippedHash_*`, `QA.D42QaTests.TheRebuiltBaseData_*`) |
| `shadow_spire` `attack.value` 10 -> 12 | 3 | the same three |
| `shadow_spire` `attack.cooldown` 2 -> 3 | 3 | the same three |
| `malazan` tower `attack.range` 18 -> 16 | 13 | hash-history rows only (D32 / D33 / D34 / D38 / D42 fixtures) |

## Expected
Each faction page's Buildings table writes the Watch Tower's attack in its Provides cell ("Attack 10 pierce / 2 s, range
18; sight 24; detector 16 m"), and docs/02 "Buildings" gives the template's. A changed number in the file should turn a
row red that names the tower and the field, as a changed hp, cost, build time or sight does (`BuildingContentTests.J*`).

**QA re-check (2026-11-30-2120, same method on a scratch clone of `f8d5105e`, 2,889 content rows each):** confirmed
(`shadow_spire` `attack.range` 18 -> 16 and `attack.value` 10 -> 12: 3 rows red each, the three hash-history rows only).
Correction to the draft: the **detector radius** has no page pin either. `shadow_spire` `detector` 16 -> 14 turns red only
the hash rows and `ShadowShippedPlayTests.TheShadowSpire_DetectsAHiddenUnitInsideThePagesRadius_NotBeyond` (a play row,
not a page pin); `malazan_watchtower` `detector` 16 -> 14 is named only by `BuildingContentTests.K3_*`, by accident (its
expected message types "data has detector 16"), plus hash-history rows. `BuildingContentTests.K` reads whether a tower
has an attack and a detector, never their numbers. The sight is pinned: `shadow_spire` `sight` 24 -> 20 turns `J`, `J2`,
`J3`, `J4` red.

## Actual
Only the rows that pin the content hash go red, and they say "the hash moved", not which number. Once the next hash move
is regenerated, a tower attack that differs from its page would ship with every row green.

## Notes
Not D44's doing: the gap is the same for the three earlier factions (the Malazan row above). D44's criterion 2 ("the
page pins that run for the other three factions run for the Shadow") holds. Cure for the data track: teach
`BuildingContentTests`' Buildings-table pin (or the QA building roster) to read the Watch Tower's attack value, type,
cooldown and range and its detector radius from the Provides cell, both ways, for every faction.
