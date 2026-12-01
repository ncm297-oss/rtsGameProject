# BUG-2022: Shadow-step's and the K'risnan Sorcerer's descriptions say "soldiers", but the step carries Thralls too; the Sanctum's says its Sorcerer "binds Wraiths" with no word of Wraith-binding

| Field | Value |
| --- | --- |
| Severity | S4 (player-facing words; every number is right and every content pin is green) |
| Status | open |
| Found | 2026-11-30-2120, task D44 (QA focus 4, the words) |
| System | data words (`game/data/factions/shadow/abilities.json`, `units.json`, `buildings.json`), shadow.md "Owner review (D44, shipped)" |
| Fixed by | |

## Repro
1. Read the shipped descriptions:
   - `shadow_step`: "Moves the caster and own **soldiers** within 4 m to a point up to 12 m away in an instant, keeping their formation. Siege stays behind."
   - `shadow_krisnan_sorcerer`: "Shadow-steps nearby **soldiers** across the field in an instant and blasts clumped foes with dusk magic. Detects hidden units."
   - `shadow_sanctum`: "Trains the K'risnan Sorcerer, who steps soldiers through shadow **and binds Wraiths**; needs Age II."
2. Run `Content/ShadowShippedPlayTests.ShadowStep_CarriesTheCasterAndOwnUnitsInThePagesRadius_ToItsRange_WithTheirFormation_LeavingTheRam`
   (green): the Thrall inside the 4 m lands at the point plus its offset. shadow.md "Shadow-step as built": "Workers and
   summoned Wraiths go too."

## Expected
The words say who the step carries: own units (workers included), siege excepted. The Sanctum's line says the Wraiths come
with Wraith-binding (as the Forge's and the tech's lines do).

## Actual
A player reading "soldiers" will not expect a Thrall chopping beside the Sorcerer to vanish with the group (and lose its
gather trip). The Sanctum's line promises Wraiths from the start; Summon Wraiths is refused until Wraith-binding is in.

## Notes
D-R38 proposed these words and D44 shipped them to the letter (the owner's review table). Possible wording, each under
144 characters: "Moves the caster and own units within 4 m, workers too, ..." / "who steps troops through shadow and, with
Wraith-binding, summons Wraiths". The owner's call; the description pins (`AbilityContentTests`, `UnitContentTests`,
`ShadowShippedRosterPinTests`) would follow the page.
