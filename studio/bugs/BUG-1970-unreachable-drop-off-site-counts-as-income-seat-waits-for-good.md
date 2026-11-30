# BUG-1970: A drop-off site no worker can reach counts as income, so a seat with no drop-off still waits for its pick for good

| Field | Value |
| --- | --- |
| Severity | S4 (a staged shape: placement keeps a placed site reachable, so not seen in play) |
| Status | fixed (M6-SH4 B, 2026-11-29; docs/01 2026-11-29 (b) (2)) |
| Found | 2026-11-28-1607, task M6-S16 (QA, focus items (1) and (3)) |
| System | AI income rule (`AiPlayer.Obtainable`, M6-S16 A) and the site join rule (`EconomyManager.Sites`, M6-S16 C) |
| Fixed by | M6-SH4 B (sim, session 2026-11-29-0917): `AiPlayer.HasDropOffSite` / `SiteSpent` (a drop-off site whose joins are spent with no rise in hit points is no income, for `Obtainable` and `ReserveFillable` alike); tests `Ai/SpentDropOffSiteTests` (four rows red on the base 47efdca2, the guards green), `Ai/M6SH4ThinkCostTests`; QA's row re-stated as `M6S16QaTests.A_AnUnreachableDropOffSite_OnceItsJoinsAreSpent_IsNoIncome_TheSeatSpends_Measured` |

## Repro
1. `dotnet test sim/Rts.Sim.Tests --filter "FullyQualifiedName~M6S16QaTests.A_AnUnreachableDropOffSite_CountsAsIncome_TheSeatWaitsForGood_Measured"`
   (BUG-1935's scene, `SpendWhatItHasTests.Scene(mix, 40, 74, keepGold: true, noHall: true)`, plus a Malazan Depot site of
   seat 0's at (40, 14) ringed two deep by trees, BUG-0650's shape).

## Expected
docs/01 2026-11-28 (d) (2): income means somewhere to deliver. A drop-off site that no worker can ever reach is nowhere to
deliver, so the seat (no finished drop-off, a pick it can't pay for, a payable mix unit) should spend as BUG-1935's cure
makes it do.

## Actual
`Obtainable` asks `HasDropOff || HasDropOffSite()`, and any own drop-off site counts. Over 6,000 ticks: no Train,
`PickNeverPayable` never true, the bank 40 / 74 throughout, `World.CanStillTrain(0)` true all along (the seat holds a match
open, BUG-1935's shape through the site), and C joins the unreachable site every `StalledThinks` thinks (99 Builds in
6,000 ticks, the seat's Laborers re-sent each time). On the base 4f479090 the seat waited the same way (no regression: the
gap BUG-1935's cure leaves).

## Notes
- The developer's question 2 in docs/03 "Implementation (M6-S16)" says placement keeps a placed site reachable, so the
  shape should not arise in play; QA agrees it is staged. Recorded so the next income or site-join change can close it
  (for example: a drop-off site whose join count is past `MaxJoins` with no hit-point rise does not count as income).
- `SetReserve`'s `ReserveFillable` reads the same test, so the reserve has the same blind spot.
- **M6-SH4 B (fixed):** in this bug's scene C still joins the site every `StalledThinks` thinks (99 Builds in 6,000 ticks); the third join's think (180) makes it spent, the pick reads "never payable" from then, the Crossbowman is trained at 201 (bank 4 / 29) and from 521 the seat cannot train. B moved no shipped match (every row of the per-item table equal to the tree after A).
