# Rehearsal: a Shadow-shaped fourth faction on `main` (PLAN of session 2026-11-30-0427)

Made by the Producer at the PLAN (rules 54 / 55), on scratch clones of `main` at `c79eda1f`. **Not game data:**
a test copy for this session's builders and QA. Delete the folder when the roster is on `main`.

## What the copy is

`common/factions.json` and `factions/shadow/*.json` here are what `Content/ShadowRosterCopy.AddTo` writes on a
copy of the shipped data (the Malazan files under shadow.md's ids, names and descriptions; the Wraith's row, the
two abilities and the `forestStealth` block from the page), plus by hand: every unit's `model` is
`shadow/<id>` (no such file: capsules); the Archer carries `stillStealth` and `attack.fromStealthBonus` 0.5;
the Hound is a melee unit with the `nearbyOwn` passive and `maxAlive` 7; the Ram is a melee ram with
`attack.targets` `buildings`. **Its other numbers and its `ai.json` are the Malazan ones**, so every page pin
of the Shadow is red on it by construction. Every hook the roster uses is in it.

To lay it on a scratch clone: copy `common` and `factions` over `game/data/`, then build. To tell "the hash
moved" rows from real ones, regenerate the golden's header on that clone (`RTS_REGEN_GOLDEN=1` on
`ReplayGoldenTests.CrossMapSeed1_ReproducesEveryCheckpoint`, then run without); the PLAN's run below did not.

## What the PLAN ran on it

- The data loads: `DataValidationTests` 421 / 421.
- **The scene loop: 150 of 150 PASS** (`tools/qa/scene-loop.ps1 -TimeoutSec 1200`, beside two test loops; all
  LFS models pulled). No view scene needs a change for a fourth faction with capsules and boxes.
- **The default loop: 359 failed / 11,614 passed / 20 skipped of 11,993** (`main` alone: 0 / 11,604 / 20 of
  11,624). 313 red rows are under `Content/` and `QA/Content/` (the data track's: page pins against Malazan
  numbers, and the landing work); 46 are sim-owned, below. **No computer-player match pin is among them**
  (`MatchCriterionTests`, `StandardPresetPinQaTests`, `NonHardMatchPinQaTests`, `CounterCompositionTests`,
  `ReserveTwinTests`, `SharedVisionFfaPinTests`, `OutcomePinM73bQaTests`, the premap replays, the golden's `k`
  lines: all green).
- **Not run at the PLAN:** the Stress, Soak and Perf categories on this tree (the sim's QA runs Stress on the
  roster tree this session).
- A bare save-format bump (11 -> 12) on another clone: 15 rows red, all sim-owned (listed in the sim's brief);
  no row under `Content/` or `QA/Content/` and no view scene pins the format as a literal.

## Sim-owned rows (46; the sim track re-states them in M6-S18 item E; no other track edits them)

Four follow the regenerated golden header without an edit (check them on the clone after the regen):
`FactionOrderTests.TheShippedContentHash_IsTheGoldenHeaders`, `QA.PackQaTests.TheShippedDataHash_IsTheGoldenHeaders`,
and, if they then pass, `MaxAliveLoaderTests.TheHash_*`, `StillStealthLoaderTests.TheHash_*`,
`M86ContentHashTests.TheHash_*` (these three also remove a field from a copy: re-state on `PreRosterData`
where the regen alone does not make them green).

One is a memory bound, not a "none ships" row: `QA.FieldBuildFairnessQaTests+Serial.World_1024Map_ShippedData_CacheStays32_MemoryBounded`
read 232,849,048 bytes against a bound of 232,639,848 + 131,072 (78,128 over; 4 radius classes as before).
Measure what the stealth stores add per world and re-state the bound by what the data carries (as it already
does by class count), with the figure and the reason in the comment. Not a blanket raise.

```
FactionOrderTests.TheShippedContentHash_IsTheGoldenHeaders
ForestStealthLoaderTests.TheBlock_Loads_StatusDelayAndExceptedSlots
ForestStealthLoaderTests.TheShippedData_HasNoBlock_AndNoFactionHasTheBonus
ForestStealthMatchTests.AForgedForestPart_IsRefused_NeverTrusted
ForestStealthMatchTests.AForgedSave_ThePartWithoutTheBlock_OrTheBlockWithoutThePart_IsRefused
ForestStealthMatchTests.ChangingAForestTimer_ChangesTheStateHash_WhenTheDataHasTheBlock
ForestStealthTests.OnDataWithoutTheBlock_NoPerUnitStateExists_AndThePassReturnsAtOnce
M86ContentHashTests.TheHash_IsTheGoldensWithoutTheNewFields_AndMovesWithEach
MaxAliveLoaderTests.NoShippedUnit_HasALimit
MaxAliveLoaderTests.TheHash_IsUnchangedWithoutTheField_MovesWithIt_AndWithItsValue
QA.FieldBuildFairnessQaTests+Serial.World_1024Map_ShippedData_CacheStays32_MemoryBounded
QA.ForestStealthQaTests.AForgedHeldByte_OnAnOwnUnitWithoutTheEntry_IsRefused
QA.ForestStealthQaTests.ANullBlock_EitherLoadsAsAbsent_OrIsOneError
QA.M6SH4ShadowCopyQaTests.QasCopy_Loads_WithTheShadeFaction
QA.M6SH4ShadowCopyQaTests.StealthShapeCheck_OnQasCopy_FindsTheOneStandStillStealth
QA.M6SH4ShadowCopyQaTests.TeleportShapeCheck_OnQasCopy_FindsTheOneTeleport
QA.PackQaTests.TheShippedDataHash_IsTheGoldenHeaders
QA.SaveSummaryMapIdQaTests.TheVersionGate_AndAnUnreadablePreset_GiveNoMapId
QA.StartingResourcesQaTests.AFormat3Save_TruncatedAnywhereAroundTheMissingField_IsRefused
Save.SaveFormatTests.AFormat3Save_IsRefusedSinceFormat10(ai: False)
Save.SaveFormatTests.AFormat3Save_IsRefusedSinceFormat10(ai: True)
Save.SaveFormatTests.ASaveBeforeFormat10_IsFormatVersionMismatch(ai: False)
Save.SaveFormatTests.ASaveBeforeFormat10_IsFormatVersionMismatch(ai: True)
Save.SaveFormatTests.TheUnitStore_EndsWithItsRegenPart_BeforeTheLedger
Save.SaveRefusalTests.AnAiSave_InAFormatBeforeTheCounterMemory_IsFormatVersionMismatch(version: 6)
Save.SaveRefusalTests.AnAiSave_InAFormatBeforeTheCounterMemory_IsFormatVersionMismatch(version: 7)
Save.SaveRefusalTests.AnAiSave_InAFormatBeforeTheHunt_IsFormatVersionMismatch(version: 3)
Save.SaveRefusalTests.AnAiSave_InAFormatBeforeTheHunt_IsFormatVersionMismatch(version: 4)
Save.SaveRefusalTests.AnAiSave_InAFormatBeforeTheHunt_IsFormatVersionMismatch(version: 5)
StealthContentHashTests.TheStealthKinds_TheRulesFields_AndADetector_EachChangeTheHash
StealthLoaderTests.AStealthedStatusWithoutARevealedOne_IsRefused_AtStatuses_WithOneError
StealthTests.TheData_StealthedAndRevealedLoad_AndOnlyTheTestSourcesExist(data: "shadowShapedCopy")
StealthTests.TheData_StealthedAndRevealedLoad_AndOnlyTheTestSourcesExist(data: "shipped")
StillStealthLoaderTests.Null_ReadsAsAbsent
StillStealthLoaderTests.TheField_Loads_StatusAndDelay_OnOneUnitOnly
StillStealthLoaderTests.TheHash_IsUnchangedWithoutTheField_MovesWithIt_AndWithEachField
StillStealthLoaderTests.TheShippedData_HasNoField
StillStealthMatchTests.AForgedSave_ThePartWithoutTheField_OrTheFieldWithoutThePart_IsRefused
StillStealthMatchTests.ChangingAnyStillField_ChangesTheStateHash_WhenTheDataHasTheField
StillStealthSaveBytesTests.ASaveOnTheForestCopy_IsTheBytesMainWrites
StillStealthSaveBytesTests.ASaveOnTheShippedData_IsTheBytesMainWrites
StillStealthTests.C9_OnDataWithoutTheField_NoStoreExists_AndThePassReturnsAtOnce
TeleportLoaderTests.TheTestTeleports_Load_AndNoneShips(data: "shadowShapedCopy")
TeleportSaveBytesTests.ABrawlSave_OnDataWithAnUnfieldedTeleport_IsTheShippedSave
TeleportSaveBytesTests.AComputerPlayerMatchSave_OnDataWithAnUnfieldedTeleport_IsTheShippedSave
UnitLimitTests.TheAccessor_GivesCountAndLimit_FalseWithoutOne
```

## Content classes red on the copy (the data track's; counts of rows)

```
     96 QA.Content.AiContentQaTests
     77 QA.Content.AiContentFileSideQaTests
     23 Content.AbilityContentTests
     19 Content.UnitContentTests
     14 QA.Content.DescriptionWordingQaTests
     13 QA.Content.DH8DescriptionRuleQaTests
     12 QA.Content.PagePinCultureQaTests
     11 QA.Content.DescriptionRoleQaTests
      4 Content.TeblorLandingPinTests
      4 Content.BuildingContentTests
      3 QA.Content.D33QaTests
      3 QA.Content.D30LandingQaTests
      3 QA.Content.D20PinQaTests
      3 Content.D34HashMoveTests
      3 Content.AiContentTests
      2 QA.Content.DR35ProsePinQaTests
      2 QA.Content.D34QaTests
      2 Content.TechContentTests
      2 Content.HitBonusPinTests
      1 QA.Content.ZealotPassivePinQaTests
      1 QA.Content.UnitRosterQaTests
      1 QA.Content.TechRosterQaTests
      1 QA.Content.TeblorRosterQaTests
      1 QA.Content.SharedTechTextQaTests
      1 QA.Content.D42QaTests
      1 QA.Content.D38QaTests
      1 QA.Content.D34HashMoveQaTests
      1 QA.Content.D21OpeningsQaTests
      1 QA.Content.D20DefenseWordingQaTests
      1 QA.Content.BuildingRosterQaTests
      1 QA.Content.AiHouseRuleReportTests
      1 Content.TeblorRosterPinTests
      1 Content.SummonedRowReadinessTests
      1 Content.D38ShippedOrdersTests
      1 Content.D32PreFixtureTests
      1 Content.AiSpendingReportTests
```
