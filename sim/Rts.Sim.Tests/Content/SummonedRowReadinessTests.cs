using Rts.Sim.Data;
using Rts.Sim.Tests.QA.Content;

namespace Rts.Sim.Tests.Content;

/// <summary>
/// D43 (docs/03 "For the data track (M8-6)", the "Content tests" row): the content rows that read every unit as trained, or
/// forge Summon Wraiths, made ready for a summoned row. D43 ran them through their own bodies on <see cref="ShadowRosterCopy"/>,
/// a copy with a fourth, Shadow-shaped faction; since D44 the shipped files carry the Shadow (the Wraith's summoned row,
/// Summon Wraiths with <c>requires</c>, the Wraith-binding tech), so each row here runs on the shipped data, the twin of its
/// class's own row, and the copy rows stay for the copy (it still loads with the shipped Shadow in it: rule 58, the copy
/// replaces the folder). Before D43 each went red on the copy (BUG-1972's content-side twins):
/// <see cref="UnitContentTests.A_EachFaction_HasSevenUnits_OnePerSlot_InSlotOrder"/> (the file's slot list and the unit count
/// held the Wraith), <see cref="BuildingContentTests.E_EveryUnitTrainsAtAnOwnFactionBuilding_OfTheMatchingSlot"/> ("trainedAt
/// '' is not a building id"), <see cref="UnitRosterQaTests.EveryUnit_TrainsAtItsOwnFactionsHallForItsSlot"/> (the same), and
/// <see cref="DR38ShadowPageQaTests"/>' three Summon Wraiths rows (a duplicate <c>summon_wraiths</c>).
/// <see cref="PagePinReadinessTests"/> reads the pages only (no data unit row).
/// </summary>
public class SummonedRowReadinessTests
{
    private static readonly Lazy<ContentScope> s_scope = new(() => ShadowRosterCopy.Scope());

    /// <summary>D44: the shipped data is what the brief asks for: four factions, the Wraith summoned and untrained, Summon Wraiths with requires.</summary>
    [Fact]
    public void TheShippedData_CarriesTheShadow_WithTheSummonedRowTheSpawnAndTheRequirement() =>
        CarriesTheShadow(TestSim.Data);

    /// <summary>D43's row: the copy carries the same shapes (its faction replaces the shipped Shadow folder, so it is still four factions).</summary>
    [Fact]
    public void TheCopy_CarriesAFourthShadowShapedFaction_WithTheSummonedRowTheSpawnAndTheRequirement()
    {
        GameData d = s_scope.Value.CopyData;
        Assert.Equal(TestSim.Data.Factions.Select(f => f.Key), d.Factions.Select(f => f.Key));
        CarriesTheShadow(d);
    }

    private static void CarriesTheShadow(GameData d)
    {
        Assert.Equal(new[] { "malazan", "whirlwind", "teblor", ShadowRosterCopy.Faction }, d.Factions.Select(f => f.Key));
        int shadow = d.FindFaction(ShadowRosterCopy.Faction);
        UnitDef wraith = d.Units[d.FindUnit(ShadowSummonPage.WraithId)];
        Assert.True(wraith.IsSummonedSlot && wraith.Faction == shadow && wraith.TrainedAt.Length == 0 && wraith.TrainTicks == 0 && wraith.HalfPop == 0);
        Assert.Equal(7, d.Units.Count(u => u.Faction == shadow && !u.IsSummonedSlot));
        AbilityDef summon = d.Abilities[d.FindAbility(ShadowSummonPage.SummonId)];
        Assert.Equal(AbilityKind.Summon, summon.Kind);
        Assert.Equal(wraith.Id, Assert.Single(summon.Effects).Unit);
        Assert.Equal(new[] { d.Techs.Single(t => t.Key == ShadowRosterCopy.Tech).Id }, summon.RequiresTechs.ToArray());
        Assert.True(summon.HasRequirement);
        UnitDef sorcerer = d.Units[d.FindUnit(ShadowRosterCopy.Sorcerer)];
        Assert.Contains(summon.Id, sorcerer.Abilities);
        Assert.True(Abilities.TeleportSystem.IsTeleport(d.Abilities[d.FindAbility(ShadowStepPagePinTests.ShippedId)]));
        Assert.True(d.Factions[shadow].ForestStealthStatus >= 0);
    }

    [Fact]
    public void UnitContentTests_A_PassesOnTheCopy()
    {
        using IDisposable _ = ContentScope.Use(s_scope.Value);
        Assert.Contains(ShadowRosterCopy.Faction, ContentFactions.Keys);
        new UnitContentTests().A_EachFaction_HasSevenUnits_OnePerSlot_InSlotOrder();
    }

    [Fact]
    public void BuildingContentTests_E_PassesOnTheCopy()
    {
        using IDisposable _ = ContentScope.Use(s_scope.Value);
        new BuildingContentTests().E_EveryUnitTrainsAtAnOwnFactionBuilding_OfTheMatchingSlot();
    }

    [Fact]
    public void UnitRosterQaTests_EveryUnitTrainsAt_PassesOnTheCopy()
    {
        using IDisposable _ = ContentScope.Use(s_scope.Value);
        new UnitRosterQaTests().EveryUnit_TrainsAtItsOwnFactionsHallForItsSlot();
    }

    /// <summary>D44: the three rows above on the shipped files, which carry the Wraith (the twins of the classes' own rows).</summary>
    [Fact]
    public void TheThreeTrainedAtRows_PassOnTheShippedFiles()
    {
        Assert.Contains(ShadowRosterCopy.Faction, ContentFactions.Keys);
        Assert.Contains(TestSim.Data.Units, u => u.IsSummonedSlot);
        new UnitContentTests().A_EachFaction_HasSevenUnits_OnePerSlot_InSlotOrder();
        new BuildingContentTests().E_EveryUnitTrainsAtAnOwnFactionBuilding_OfTheMatchingSlot();
        new UnitRosterQaTests().EveryUnit_TrainsAtItsOwnFactionsHallForItsSlot();
    }

    /// <summary>Every page the readiness check reads is ready on the copy too (shadow.md a data faction's page, not one ahead).</summary>
    [Fact]
    public void PagePinReadiness_PassesOnTheCopy()
    {
        using IDisposable _ = ContentScope.Use(s_scope.Value);
        Assert.Contains(ShadowRosterCopy.Faction, ContentFactions.Keys);
        foreach (string faction in ContentFactions.Pages)
        {
            List<string> problems = PagePinReadinessTests.Problems(faction, PageTables.FactionLines(faction));
            Assert.True(problems.Count == 0, $"{faction}.md on the copy:\n" + string.Join("\n", problems));
        }
    }

    [Fact]
    public void DR38_SummonWraithsRow_PassesOnTheCopy() => DR38ShadowPageQaTests.SummonRowPasses(dir => ShadowRosterCopy.AddTo(dir));

    [Theory]
    [InlineData("| — | 1.0 s | 50 s |", "| 1 m | 1.0 s | 50 s |", "Radius")]
    [InlineData("| — | 1.0 s | 50 s |", "| — | 1.0 s | 55 s |", "Cooldown")]
    public void DR38_SummonWraithsRowColumns_AreReadOnTheCopy(string find, string replace, string column) =>
        DR38ShadowPageQaTests.SummonRowColumnIsRead(find, replace, column, dir => ShadowRosterCopy.AddTo(dir));
}
