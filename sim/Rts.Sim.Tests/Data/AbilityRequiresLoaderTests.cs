using System.Text.Json.Nodes;
using Rts.Sim.Data;
using static Rts.Sim.Tests.SummonedSlotScenes;

namespace Rts.Sim.Tests;

/// <summary>
/// M8-6 criterion 3's loader rows (Request 56 G7): <c>abilities.json</c> <c>requires</c>, resolved exactly as a unit's: a tech
/// (common or the ability's own faction's) and a building of its own faction load into <see cref="AbilityDef.RequiresTechs"/>
/// / <see cref="AbilityDef.RequiresBuildings"/>; an unknown id, another faction's building or tech, and a malformed id are one
/// error each at <c>abilities[i].requires[j]</c>; an empty list loads as none. Rule 58: abilities looked up by id.
/// </summary>
public class AbilityRequiresLoaderTests
{
    private const string MalazanAbilities = "factions/malazan/abilities.json";

    private static int IndexOf(TestDataDir dir, string id)
    {
        JsonArray list = JsonNode.Parse(File.ReadAllText(dir.FullPath(MalazanAbilities)))!["abilities"]!.AsArray();
        for (int i = 0; i < list.Count; i++)
            if ((string)list[i]!["id"]! == id) return i;
        throw new InvalidOperationException(id);
    }

    /// <summary>The test data with <c>zz_test_locked_wraiths</c>' requires written as <paramref name="json"/>; the result and the ability's index.</summary>
    private static (DataLoadResult Result, int Index) LoadWith(string json)
    {
        using TestDataDir dir = TestDataDir.CopyOfShipped();
        AddTo(dir);
        dir.EditJson(MalazanAbilities, root =>
        {
            JsonObject a = root["abilities"]!.AsArray().Select(n => n!.AsObject()).Single(x => (string)x["id"]! == LockedTech);
            a["requires"] = JsonNode.Parse(json);
        });
        return (DataLoader.LoadAll(dir.Path), IndexOf(dir, LockedTech));
    }

    [Fact]
    public void TheTestData_ResolvesATechAndABuilding()
    {
        GameData d = SummonedSlotScenes.Data;
        AbilityDef tech = d.Abilities[d.FindAbility(LockedTech)], tower = d.Abilities[d.FindAbility(LockedTower)];
        Assert.Equal(new[] { Tech }, tech.Requires.ToArray());
        Assert.Equal(new[] { d.FindTech(Tech) }, tech.RequiresTechs.ToArray());
        Assert.Empty(tech.RequiresBuildings);
        Assert.True(tech.HasRequirement);
        Assert.Equal(new[] { d.FindBuilding(Tower) }, tower.RequiresBuildings.ToArray());
        Assert.Empty(tower.RequiresTechs);
        Assert.False(d.Abilities[d.FindAbility(SummonWraiths)].HasRequirement);
        // No ability of the two factions names a requirement (BUG-1972: a third faction, the Shadow, may ship one) ...
        Assert.All(TestSim.TwoFactionData.Abilities, a => Assert.False(a.HasRequirement || a.Requires.Length > 0, a.Key));
        // ... and any shipped ability that names one resolves every id to a tech or a building of its own faction (or common).
        GameData s = TestSim.Data;
        foreach (AbilityDef a in s.Abilities)
        {
            Assert.Equal(a.Requires.Length > 0, a.HasRequirement);
            Assert.Equal(a.Requires.Distinct().Count(), a.RequiresTechs.Length + a.RequiresBuildings.Length); // repeats collapse
            foreach (int t in a.RequiresTechs) Assert.True(s.Techs[t].Faction < 0 || s.Techs[t].Faction == a.Faction, a.Key);
            foreach (int b in a.RequiresBuildings) Assert.Equal(a.Faction, s.Buildings[b].Faction);
        }
    }

    [Theory]
    [InlineData("[\"age_ii\"]")]
    [InlineData("[\"moranth_supply\", \"malazan_cadre_tower\"]")]
    [InlineData("[\"malazan_cadre_tower\", \"malazan_cadre_tower\"]")]
    public void ATechCommonOrOwn_AndAnOwnBuilding_Load(string json)
    {
        (DataLoadResult r, _) = LoadWith(json);
        Assert.True(r.Ok, string.Join("; ", r.Errors));
        Assert.True(r.Data!.Abilities[r.Data.FindAbility(LockedTech)].HasRequirement);
    }

    [Fact]
    public void AnEmptyList_LoadsAsNoRequirement()
    {
        (DataLoadResult r, _) = LoadWith("[]");
        Assert.True(r.Ok, string.Join("; ", r.Errors));
        AbilityDef a = r.Data!.Abilities[r.Data.FindAbility(LockedTech)];
        Assert.False(a.HasRequirement);
        Assert.Empty(a.Requires);
    }

    [Theory]
    [InlineData("[\"moranth_supply\", \"zz_no_such_thing\"]", 1, "unknown tech or building 'zz_no_such_thing'")]
    [InlineData("[\"whirlwind_tent\"]", 0, "'whirlwind_tent' belongs to faction 'whirlwind', not 'malazan', so it can never be met")]
    [InlineData("[\"dryjhnas_prophecy\"]", 0, "'dryjhnas_prophecy' belongs to faction 'whirlwind', not 'malazan', so it can never be met")]
    [InlineData("[\"Moranth Supply\"]", 0, "is not snake_case")]
    public void ABadEntry_IsOneError_AtItsPath(string json, int entry, string text)
    {
        (DataLoadResult r, int index) = LoadWith(json);
        Assert.False(r.Ok);
        DataError e = Assert.Single(r.Errors);
        Assert.Equal((MalazanAbilities, $"abilities[{index}].requires[{entry}]"), (e.File, e.Path));
        Assert.Contains(text, e.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ANonList_IsAnError()
    {
        (DataLoadResult r, _) = LoadWith("\"moranth_supply\"");
        Assert.False(r.Ok);
        Assert.Contains(r.Errors, e => e.File == MalazanAbilities && e.Message.Contains("expected a list", StringComparison.Ordinal));
    }
}
