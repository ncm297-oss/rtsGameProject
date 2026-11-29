# BUG-1971: A shot that loses its teleported victim reads as a new shot to the view; its drawn end drops to the launch height

| Field | Value |
| --- | --- |
| Severity | S4 |
| Status | open (latent: no shipped ability teleports) |
| Found | 2026-11-28-2357, task M8-6 |
| System | view: `game/scripts/ProjectileViews.cs` `ObserveHeights`, with M8-6's `ProjectileSystem.LoseMovedVictims` |
| Fixed by | |

## Repro
`QA/M86QaTests.D_TheViewsVictimType_OfALostShot_IsNone_UnlikeADeadTargetsShot` (passes; it pins the read the view sees):
after a teleport carries a shot's victim, `ShotEnds.Of(store, k).VictimUnitType(...)` is -1 (the handle's generation is the
lost marker 0), while a shot whose victim simply died still reads the corpse's type. `ProjectileViews.ObserveHeights`
(line 280-292) treats a changed `ShotEnds.Victim` as a new shot and recomputes `_toHeight` from `VictimUnitType`, so it
takes `LaunchHeight` (1.2 m).

## Expected
The brief's QA focus (4): "the view's projectile drawing needs nothing new". BUG-1936's rule is "the shot behaves as a
shot whose target died in flight"; a dead target's shot keeps its drawn end height.

## Actual
For a victim of scale above 1 (the Teblor's 1.5: 1.8 m) the drawn end of the bolt in flight drops by 0.6 m in the frame
of the carry, and its landing flash sits at 1.2 m. For scale 1 nothing changes. The developer documented this (docs/03
"Implementation (M8-6)" Known limits (4), "For the view track (M8-6)", Producer question 4).

## Notes
Nothing ships a teleport yet. A view-track fix: keep a slot's heights when only the victim's generation changed (same
index, same attacker, launch, owner and type).
