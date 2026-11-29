# BUG-1936: An aimed shot in flight at a unit a teleport carries is re-led to the unit's new place and crosses the gap in its remaining ticks

| Field | Value |
| --- | --- |
| Severity | S3 |
| Status | fixed (M8-6, 2026-11-29; latent until then: no shipped ability teleports) |
| Found | 2026-11-28-0327, task M8-5 |
| System | combat: `ProjectileSystem.Track`, with the M8-5 teleport (`Abilities/TeleportSystem`) |
| Fixed by | M8-6 (sim, 2026-11-29): `ProjectileSystem.LoseMovedVictims`, called at the end of `TeleportSystem.Teleport`; regression rows `Abilities/TeleportShotTests` and the flipped `QA/TeleportQaTests.Bug1936_AnAimedBoltInFlight_AtACarriedVictim_KeepsItsAimPoint_AndMisses` |

## Repro
On the M8-5 test data (`sim/Rts.Sim.Tests/Abilities/TeleportScenes.cs`), combat on:
1. An enemy Crossbowman fires at a Heavy Infantry standing beside a Cadre Mage (the bolt is an aimed, led projectile).
2. While the bolt flies, the Mage's `zz_test_teleport` resolves and carries the Infantry 10 m.

## Expected
Not decided (docs/03 "Implementation (M8-5)", Questions for the Producer, 4). The developer's recommendation: a carried
victim's shots keep their course and land where they were aimed (the step dodges them), as a shot at a unit now faster
than the lead speed already does.

## Actual
`ProjectileSystem.Track` (phase 10) reads only the victim's `Velocity` (unchanged by a teleport) to decide whether to re-lead,
then `ProjectileStore.Steer` sets the shot's velocity to `(new place - shot position) / ticksLeft`: the bolt turns and
covers the 10 m in its last few ticks, landing on the unit (read from the code; no test row was written for it in M8-5).

QA (2026-11-28-0327) confirmed it by test: `sim/Rts.Sim.Tests/QA/TeleportQaTests.Bug1936_AnAimedBoltInFlight_FollowsACarriedVictim_AndHits`
(a Crossbowman bolt with 3 or more ticks left, the victim carried 10 m by `zz_test_teleport_all`: the bolt turns and the
victim loses hit points). The row pins today's behaviour; flip it when the Producer decides Question 4.

## Notes
Unreachable on shipped data (no teleport ships; the computer player never casts one). The fix belongs with the roster task
that ships Shadow-step: the teleport could note its carried units for the tick, or `Track` could refuse a re-lead whose
new aim point is farther from the old one than the lead speed allows over the ticks left.

## Fix (M8-6, docs/01 2026-11-28 (f) (2))
From the tick a teleport moves a unit (the caster, a carried or a snapped unit; not one set down where it stood), every
aimed shot in flight at it loses its victim: the shot's `Victim` keeps the slot with generation 0, which no unit slot ever
has (`ProjectileSystem.LostVictimGeneration`). It is then a shot whose target died in flight: never re-led, it lands at
its aim point, strikes nothing (no splash) and its impact is a miss, also when the unit is carried back onto that point.
Lobs, shots at buildings and units left where they stood keep their victims; a tower's aimed shot follows the rule. No
new saved field and no save-format step (the victim handle was already saved and hashed). docs/03 "Implementation (M8-6)"
D. QA's pinning row was flipped and renamed (it now asserts the aim point never moves, a missed impact at it, and no hit
point lost).
