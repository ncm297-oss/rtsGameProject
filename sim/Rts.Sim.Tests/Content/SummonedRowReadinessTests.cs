using Rts.Sim.Data;
using Rts.Sim.Tests.QA.Content;

namespace Rts.Sim.Tests.Content;

/// <summary>
/// D43 (docs/03 "For the data track (M8-6)", the "Content tests" row): the content rows that read every unit as trained, or
/// forge Summon Wraiths, run through their own bodies on <see cref="ShadowRosterCopy"/>, a copy with a fourth, Shadow-shaped
/// faction that carries the Wraith's summoned row, Summon Wraiths with <c>requires</c> and the Wraith-binding tech. Each is
/// green on the shipped data (its own [Fact]) and here on the copy. Before D43 each went red on the copy (BUG-1972's
/// content-side twins): <see cref="UnitContentTests.A_EachFaction_HasSevenUnits_OnePerSlot_InSlotOrder"/> (the file's slot
/// list and the unit count held the Wraith), <see cref="BuildingContentTests.E_EveryUnitTrainsAtAnOwnFactionBuilding_OfTheMatchingSlot"/>
/// ("trainedAt '' is not a building id"), <see cref="UnitRosterQaTests.EveryUnit_TrainsAtItsOwnFactionsHallForItsSlot"/>
/// (the same), and <see cref="DR38ShadowPageQaTests"/>' three Summon Wraiths rows (a duplicate <c>summon_wraiths</c>).
/// <see cref="PagePinReadinessTests"/> reads the pages only (no data unit row), so it is green on the copy before and after.
/// </summary>
public class SummonedRowReadinessTests
{
    private static readonly Lazy<ContentScope> s_scope = new(() => ShadowRosterCopy.Scope());

    /// <summary>The copy is what the brief asks for: four factions, the Wraith summoned and untrained, Summon Wraiths with requires.</summary>
    [Fact]
    public void TheCopy_CarriesAFourthShadowShapedFaction_WithTheSummonedRowTheSpawnAndTheRequirement()
    {
        GameData d = s_scope.Value.CopyData;
        Assert.Equal(TestSim.Data.Factions.Select(f => f.Key).Append(ShadowRosterCopy.Faction), d.Factions.Select(f => f.Key));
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

    /// <summary>Every page the readiness check reads is ready on the copy too (shadow.md now a data faction's page, not one ahead).</summary>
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
