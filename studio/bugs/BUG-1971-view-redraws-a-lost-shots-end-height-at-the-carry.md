# BUG-1971: A shot that loses its teleported victim reads as a new shot to the view; its drawn end drops to the launch height

| Field | Value |
| --- | --- |
| Severity | S4 |
| Status | fixed (M8-V1) |
| Found | 2026-11-28-2357, task M8-6 |
| System | view: `game/scripts/ProjectileViews.cs` `ObserveHeights`, with M8-6's `ProjectileSystem.LoseMovedVictims` |
| Fixed by | M8-V1 (`ProjectileViews.ObserveHeights`; view only) |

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

## Fix (M8-V1)
- `ProjectileViews.ObserveHeights` keeps a slot's shot (and its two heights, its drawn start and its aim) when only its victim
  handle's generation changed: the same attacker, launch, owner and type, the same victim slot. That is the teleport's lost
  marker (M8-6's `LoseMovedVictims`), so the shot is drawn as one whose target died in flight: its end height and its landing
  flash's height are the victim's.
- `LostShotViewTest`, new (on `M8TestData.LostShot`: the Heavy Infantry at data scale 1.5 with an instant teleport): (T) a
  Desert Archer's arrow at the Heavy, the Heavy carried 8 m off the tick after the arrow is first seen: the drawn end height
  1.8 m on every tick of the flight, the arrow's drawn height moves 0.054 m in the frame of the carry (as between any two other
  ticks), the flash at 1.8 m; (D) the Heavy freed in flight: the same, unchanged. Red on the base: the end height 0.6 m off and
  the flash at 1.2 m.
- docs/03 "Implementation (M8-6)" Known limits (4) and "For the view track (M8-6)" still describe the drop (the sim track's
  section; left for that track or the Producer to strike).
