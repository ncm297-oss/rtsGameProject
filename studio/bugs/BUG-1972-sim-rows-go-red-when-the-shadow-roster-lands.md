# BUG-1972: Sim test rows go red as soon as the shipped data carries a summoned row or an ability `requires` (one of them new in M8-6)

| Field | Value |
| --- | --- |
| Severity | S2 |
| Status | fixed (M8-6 fix round 1, 2026-11-29; tests and docs only) |
| Found | 2026-11-28-2357, task M8-6 |
| System | sim tests (`Data/AbilityRequiresLoaderTests`, `DataValidationTests`, `QA/TrainedAtLoaderQaTests`, `ProductionTests`, `QA/DataLoaderQaTests`, `Draw/DrawScenes` / `DrawReachScan`, `SummonTests`, `AbilityLoaderTests`) |
| Fixed by | M8-6 fix round 1 (sim, 2026-11-29). Items 2-5: a summoned row is checked as never trained (`TrainedAt` "", `TrainedAtTypeId` -1, train time 0, pop 0, in no `Trains` list) and every template row exactly as before. Item 6: `DrawReachScan.UnitsOf` and `DrawScenes.Cheapest` leave summoned-slot types out as `World.CanStillTrain` does (and so do `DrawReachTests`' and `QA/M6Sh3DrawQaTests`' cheapest-unit helpers and `QA/M6S15QaTests`' clause scan). Items 1 and 7: the "none shipped" pins read `TestSim.TwoFactionData`, plus a check that any shipped requirement resolves to own or common ids and any shipped summon spawns a unit. docs/03 "For the data track (M8-6)" names the hash rows, the now-tolerant sim rows and the Content rows. Rehearsal (scratch `m86-fix1-rehearsal`, the two rows on Teblor): the default loop's only non-Content reds are the five golden-header hash rows |

## Repro
Rule 58 rehearsal: a scratch clone of `43757250` (plus QA's two new files) with docs/03 "For the data track (M8-6)"'s two
rows added to the shipped data as written there: the Wraith row (`"slot": "summoned"`, no training fields) appended to a
third faction's `units.json`, Summon Wraiths (`"kind": "summon"`, spawn-only, `"requires": [<own tech>]`) appended to that
faction's `abilities.json` and to its caster's `abilities`. Teblor stood in for the Shadow, which has no folder yet. Then the
default loop, exactly `dotnet test sim/Rts.Sim.Tests --filter "Category!=Perf&Category!=Stress&Category!=Soak"`:
`Failed: 51, Passed: 11,359, Skipped: 19` (27 m 5 s).

## Expected
Criterion 10: the new rows tolerate shipped data that already carries the new data, "so the Shadow roster does not break
these tests when it lands"; rule 59: a sim test about every shipped row does not assume what the new content changes.
docs/03 "For the data track (M8-6)" names the rows the data track must expect to go red; the data track cannot edit
sim-owned test folders.

## Actual
Sim-owned rows red because of the two rows themselves (not the hash):
1. **New in M8-6:** `AbilityRequiresLoaderTests.TheTestData_ResolvesATechAndABuilding` pins "no shipped ability names a
   requirement" (line 51): red with `summon_wraiths`.
2. `DataValidationTests.ShippedData_TrainedAt_ResolvesForAll14Units`: every shipped unit's `trainedAt` must resolve: red with
   `shadow_wraith` (the developer re-stated the sibling `..._EachFillAllSevenSlotsOnce` in the same file, not this one).
3. `QA/TrainedAtLoaderQaTests.ShippedData_EveryUnitTrainsAtAnOwnFactionBuilding_AndTheTableIsItsInverse`: `TrainedAtTypeId`
   -1 not in range.
4. `ProductionTests.UnitsTrainedAt_ListsEachBuildingsUnits_Sorted`: the `Trains` lists hold every unit (22 expected, 21).
5. `QA/DataLoaderQaTests` x5 (`ByteMutationFuzz_*`, `FindUnitAndFindFaction_*`, `RenamedTempCopy_*`, `Utf8Bom_*`,
   `ZeroAndEmptyWhereAllowed_*`): the shared sanity check asserts `u.TrainTicks > 0` for every unit; a summoned row has 0.
6. `Draw/DropOffClauseTests.OtherFactions_ABankThatPaysTheSmallDropOff_IsNotSpent(teblor)`: the test oracle
   (`DrawScenes.Cheapest`, `DrawReachScan`) still counts the zero-cost summoned type as a trainable "free unit" (bank set to
   -1 gold), while M8-6 changed `World.Draw` to leave summoned-slot types out. The oracle no longer mirrors the rule.
7. `SummonTests.TheTestSummons_LoadAsSummon` and `AbilityLoaderTests.Summon_WithASpawnEffect_Loads`: "no shipped ability is a
   summon" pins (M4-4b-3b era).

Red for the expected reason only (the rehearsal did not regenerate the golden header; the data track does):
`M86ContentHashTests`, `FactionOrderTests`, `MaxAliveLoaderTests`, `StillStealthLoaderTests`, `QA/PackQaTests` hash rows.
The other 34 red rows are `Content/` and `QA/Content/` (the data track's), many of them Teblor-specific artifacts of the
stand-in; the developer named two of them in docs/03.

## Notes
All tests-only. Item 1 is the M8-6 developer's own new row (criterion 10). Items 2-7 are older sim rows, but M8-6 is the
task that makes the content legal and docs/03's hand-over to the data track names none of them; without a fix the data
task that lands the Wraith and Summon Wraiths goes red in folders it may not edit. Fix: filter `IsSummonedSlot` rows (and
assert their own shape: `TrainedAtTypeId == -1`, `TrainTicks == 0`) in 2-5, teach `DrawScenes.Cheapest` / `DrawReachScan`
the summoned rule in 6, drop or narrow the "none shipped" pins in 1 and 7, and add the rows to docs/03's hand-over table.
- **M6-SH4 F (docs/01 2026-11-29 (a) (1)):** the two older rows of this family were re-stated the same way: `Data/TeleportLoaderTests.TheTestTeleports_Load_AndNoneShips` and `Vision/StealthTests.TheData_StealthedAndRevealedLoad_AndOnlyTheTestSourcesExist` pin "none" on `TestSim.TwoFactionData` and run a shape check over all shipped data; each is a theory over the shipped data and `ShadowShapedCopy` (a fourth faction with Shadow-step's teleport and a `stillStealth` unit), green on both.
