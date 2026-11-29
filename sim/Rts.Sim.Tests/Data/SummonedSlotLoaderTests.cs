using System.Collections.Immutable;
using System.Text.Json.Nodes;
using Rts.Sim.Data;
using Rts.Sim.Economy;
using static Rts.Sim.Tests.SummonedSlotScenes;

namespace Rts.Sim.Tests;

/// <summary>
/// M8-6 criterion 1 (Request 56 G6, docs/01 2026-11-28 (f) (1)): <c>"slot": "summoned"</c> in <c>units.json</c>. A summoned
/// row named by a spawn effect of its own faction loads, beside the seven template units; each refusal is one error naming
/// the file, the unit (or the list) and the field: the six training fields one at a time and together, a row no spawn
/// effect names, a train step and an army mix naming it, <c>"summoned"</c> in either <c>exceptSlots</c> list; a second unit
/// in a template slot is still refused. On <see cref="SummonedSlotScenes"/>' test data (rule 58: rows looked up by id).
/// </summary>
public class SummonedSlotLoaderTests
{
    private const string MalazanUnits = "factions/malazan/units.json";

    /// <summary>The index of the row with id <paramref name="id"/> in a copy's units file (the error paths' index).</summary>
    private static int RowOf(TestDataDir dir, string faction, string id)
    {
        JsonArray a = JsonNode.Parse(File.ReadAllText(dir.FullPath($"factions/{faction}/units.json")))!["units"]!.AsArray();
        for (int i = 0; i < a.Count; i++)
            if ((string)a[i]!["id"]! == id) return i;
        throw new InvalidOperationException(id);
    }

    /// <summary>The test data copy, then <paramref name="edit"/>; the load's result and the Wraith row's index.</summary>
    private static (DataLoadResult Result, int Row) LoadWith(Action<TestDataDir>? edit)
    {
        using TestDataDir dir = TestDataDir.CopyOfShipped();
        AddTo(dir);
        edit?.Invoke(dir);
        return (DataLoader.LoadAll(dir.Path), RowOf(dir, "malazan", Wraith));
    }

    private static void AssertOnlyErrors(DataLoadResult r, params (string File, string Path, string Text)[] want)
    {
        Assert.False(r.Ok);
        string all = string.Join("; ", r.Errors);
        Assert.True(r.Errors.Count == want.Length, $"want {want.Length} errors, got: {all}");
        foreach ((string file, string path, string text) in want)
            Assert.True(r.Errors.Any(e => e.File == file && e.Path == path && e.Message.Contains(text, StringComparison.Ordinal)),
                $"no error at {file} {path} ({text}): {all}");
    }

    [Fact]
    public void ASummonedRow_NamedByASpawnEffect_Loads_BesideTheSevenTemplateUnits()
    {
        GameData d = SummonedSlotScenes.Data;
        UnitDef w = d.Units[WraithType(d)];
        Assert.Equal(UnitDef.SummonedSlot, w.Slot);
        Assert.True(w.IsSummonedSlot);
        Assert.False(w.IsWorker);
        Assert.Equal((0, 0, 0, 0, "", -1, 0), (w.CostGold, w.CostWood, w.HalfPop, w.TrainTicks, w.TrainedAt, w.TrainedAtTypeId, w.MaxAlive));
        Assert.Empty(w.Requires);
        Assert.Empty(w.RequiresTechs);
        Assert.Empty(w.RequiresBuildings);
        Assert.Equal((40, 0, 12f, 4.5f / SimConstants.TicksPerSecond), (w.Hp, w.Armor, w.Sight, w.SpeedPerTick));
        // The faction keeps one unit in each template slot; the summoned row is an eighth beside them.
        int malazan = d.FindFaction("malazan");
        UnitSlot[] template = d.Units.Where(u => u.Faction == malazan && !u.IsSummonedSlot).Select(u => u.Slot).OrderBy(s => s).ToArray();
        Assert.Equal(Enum.GetValues<UnitSlot>(), template);
        Assert.Contains(w.Id, d.Factions[malazan].Units);
        // No building trains it.
        Assert.All(d.Trains, list => Assert.DoesNotContain(w.Id, list));
        // The spawn effect names it; a template-slot spawn (the shipped rule) still loads beside it.
        Assert.Equal(w.Id, d.Abilities[d.FindAbility(SummonWraiths)].Effects[0].Unit);
        // A tech's units list may name it (moranth_supply's test effect).
        TechDef tech = d.Techs[d.FindTech(Tech)];
        Assert.Contains(tech.Effects, e => e.Stat == TechStat.Hp && e.Units.Contains(w.Id));
    }

    /// <summary>A spawn effect naming a template-slot unit still loads beside a summoned row (the shipped rule).</summary>
    [Fact]
    public void ASpawnEffect_MayStillNameATemplateUnit()
    {
        (DataLoadResult r, _) = LoadWith(dir => PutAbility(dir, "malazan", Summon("zz_test_summon_heavy", "malazan_heavy_infantry", 2, 5, 0.5, 5)));
        Assert.True(r.Ok, string.Join("; ", r.Errors));
        GameData d = r.Data!;
        Assert.Equal(d.FindUnit("malazan_heavy_infantry"), d.Abilities[d.FindAbility("zz_test_summon_heavy")].Effects[0].Unit);
    }

    /// <summary>The siege filter reads a summoned row as not siege; the worker rule as no worker.</summary>
    [Fact]
    public void TheSiegeFilter_ReadsASummonedRow_AsNotSiege()
    {
        GameData d = SummonedSlotScenes.Data;
        UnitDef w = d.Units[WraithType(d)];
        var siege = new TechEffect { Stat = TechStat.Attack, Amount = 1, AttackType = -1, Tags = ImmutableArray<int>.Empty, Units = ImmutableArray<int>.Empty, Siege = 1, Statuses = ImmutableArray<int>.Empty };
        Assert.False(TechState.Matches(d, siege, w));
        Assert.True(TechState.Matches(d, siege with { Siege = 0 }, w));
        Assert.True(TechState.Matches(d, siege with { Siege = -1 }, w));
    }

    [Theory]
    [InlineData("trainedAt", "\"malazan_barracks\"")]
    [InlineData("cost", "{\"gold\": 0, \"wood\": 0}")]
    [InlineData("pop", "0")]
    [InlineData("trainTime", "1")]
    [InlineData("requires", "[]")]
    [InlineData("maxAlive", "1")]
    [InlineData("maxAlive", "null")]
    public void EachTrainingField_OnASummonedRow_IsOneError_NamingTheFileTheUnitAndTheField(string field, string json)
    {
        (DataLoadResult r, int row) = LoadWith(dir => dir.SetUnitField("malazan", Wraith, field, json));
        AssertOnlyErrors(r, (MalazanUnits, $"units[{row}].{field}", $"{Wraith}: a 'summoned' unit has no {field}"));
    }

    [Fact]
    public void AllSixTrainingFields_Together_AreSixErrors()
    {
        (DataLoadResult r, int row) = LoadWith(dir =>
        {
            dir.SetUnitField("malazan", Wraith, "trainedAt", "\"malazan_barracks\"");
            dir.SetUnitField("malazan", Wraith, "cost", "{\"gold\": 50, \"wood\": 0}");
            dir.SetUnitField("malazan", Wraith, "pop", "1");
            dir.SetUnitField("malazan", Wraith, "trainTime", "10");
            dir.SetUnitField("malazan", Wraith, "requires", "[\"moranth_supply\"]");
            dir.SetUnitField("malazan", Wraith, "maxAlive", "7");
        });
        AssertOnlyErrors(r, new[] { "trainedAt", "cost", "pop", "trainTime", "requires", "maxAlive" }
            .Select(f => (MalazanUnits, $"units[{row}].{f}", $"{Wraith}: a 'summoned' unit has no {f}")).ToArray());
    }

    [Fact]
    public void ASummonedRow_NoSpawnEffectNames_IsOneError_AtItsSlot()
    {
        (DataLoadResult r, _) = LoadWith(dir => PutUnit(dir, "malazan", WraithRow("zz_test_lost_wraith")));
        using TestDataDir probe = TestDataDir.CopyOfShipped();
        AddTo(probe);
        PutUnit(probe, "malazan", WraithRow("zz_test_lost_wraith"));
        int row = RowOf(probe, "malazan", "zz_test_lost_wraith");
        AssertOnlyErrors(r, (MalazanUnits, $"units[{row}].slot", "zz_test_lost_wraith: no spawn effect of faction 'malazan' names this 'summoned' unit"));
    }

    /// <summary>A spawn effect of another faction naming the Wraith is refused where it is written (the Wraith itself is still named at home).</summary>
    [Fact]
    public void ASpawnEffectOfAnotherFaction_NamingTheSummonedUnit_IsRefusedAtTheEffect()
    {
        (DataLoadResult r, _) = LoadWith(dir => PutAbility(dir, "whirlwind", Summon("zz_test_foreign_wraiths", Wraith, 2, 5, 0.5, 5)));
        Assert.False(r.Ok);
        Assert.Single(r.Errors);
        Assert.Equal("factions/whirlwind/abilities.json", r.Errors[0].File);
        Assert.EndsWith(".effects[0].unit", r.Errors[0].Path, StringComparison.Ordinal);
        Assert.Contains($"unit '{Wraith}' belongs to faction 'malazan'", r.Errors[0].Message, StringComparison.Ordinal);
    }

    /// <summary>A faction with three summoned rows (each named) loads; a second faction may have its own.</summary>
    [Fact]
    public void ThreeSummonedRows_AndASecondFactionsOwn_Load()
    {
        (DataLoadResult r, _) = LoadWith(dir =>
        {
            foreach (string id in new[] { "zz_test_wraith_b", "zz_test_wraith_c" })
            {
                PutUnit(dir, "malazan", WraithRow(id));
                PutAbility(dir, "malazan", Summon("zz_test_summon_" + id, id, 1, 5, 0.5, 5));
            }
            PutUnit(dir, "whirlwind", WraithRow("zz_test_desert_wraith"));
            PutAbility(dir, "whirlwind", Summon("zz_test_summon_desert", "zz_test_desert_wraith", 1, 5, 0.5, 5));
        });
        Assert.True(r.Ok, string.Join("; ", r.Errors));
        GameData d = r.Data!;
        Assert.Equal(3, d.Units.Count(u => u.Faction == d.FindFaction("malazan") && u.IsSummonedSlot));
        Assert.Equal(1, d.Units.Count(u => u.Faction == d.FindFaction("whirlwind") && u.IsSummonedSlot));
    }

    [Fact]
    public void ATrainStep_NamingASummonedUnit_IsOneError()
    {
        (DataLoadResult r, _) = LoadWith(dir => dir.EditJson("factions/malazan/ai.json", root =>
            AiScenes.SetBuildOrder(AiScenes.Opening(root), AiScenes.BuildOrder(("time", 10, "train", Wraith, 1)))));
        Assert.False(r.Ok);
        DataError e = Assert.Single(r.Errors);
        Assert.Equal("factions/malazan/ai.json", e.File);
        Assert.Contains("buildOrder", e.Path, StringComparison.Ordinal);
        Assert.Contains($"unit '{Wraith}' is a 'summoned' unit: it is never trained", e.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AnArmyMix_NamingASummonedUnit_IsOneError()
    {
        (DataLoadResult r, _) = LoadWith(dir => dir.EditJson("factions/malazan/ai.json", root =>
            AiScenes.Opening(root)["compositions"]![0]!["units"]![Wraith] = 1));
        Assert.False(r.Ok);
        DataError e = Assert.Single(r.Errors);
        Assert.Equal("factions/malazan/ai.json", e.File);
        Assert.EndsWith($".units.{Wraith}", e.Path, StringComparison.Ordinal);
        Assert.Contains("is a 'summoned' unit: it is never trained", e.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Summoned_InForestStealthExceptSlots_IsOneError()
    {
        (DataLoadResult r, _) = LoadWith(dir => dir.EditJson("factions/malazan/faction.json", root =>
            root["forestStealth"] = new JsonObject { ["status"] = "stealthed", ["delay"] = 3, ["exceptSlots"] = new JsonArray("siege", "summoned") }));
        AssertOnlyErrors(r, ("factions/malazan/faction.json", "forestStealth.exceptSlots[1]", "'summoned' is not a template slot"));
    }

    [Fact]
    public void Summoned_InATeleportsExceptSlots_IsOneError()
    {
        (DataLoadResult r, _) = LoadWith(dir => PutAbility(dir, "malazan", TeleportScenes.Ability("zz_test_teleport_summoned", 12, 4, 1.0, 40, "summoned")));
        Assert.False(r.Ok);
        DataError e = Assert.Single(r.Errors);
        Assert.Equal("factions/malazan/abilities.json", e.File);
        Assert.EndsWith(".effects[0].exceptSlots[0]", e.Path, StringComparison.Ordinal);
        Assert.Contains("'summoned' is not a template slot", e.Message, StringComparison.Ordinal);
    }

    /// <summary>The one-per-slot rule still holds for the template slots: a second <c>line</c> unit is refused at its slot.</summary>
    [Fact]
    public void ASecondUnitInATemplateSlot_IsStillRefused()
    {
        int row = -1;
        (DataLoadResult r, _) = LoadWith(dir =>
        {
            dir.EditJson(MalazanUnits, root =>
            {
                JsonArray list = root["units"]!.AsArray();
                JsonObject copy = JsonNode.Parse(list.Single(n => (string)n!["id"]! == "malazan_heavy_infantry")!.ToJsonString())!.AsObject();
                copy["id"] = "zz_test_second_line";
                list.Add(copy);
                row = list.Count - 1;
            });
        });
        AssertOnlyErrors(r, (MalazanUnits, $"units[{row}].slot", "slot 'line' is already filled by 'malazan_heavy_infantry'"));
    }
}
