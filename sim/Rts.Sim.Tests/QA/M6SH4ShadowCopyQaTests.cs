using System.Text.Json.Nodes;
using Rts.Sim.Data;

namespace Rts.Sim.Tests.QA;

/// <summary>
/// QA, M6-SH4 F (QA focus (8), rules 58 / 59): the two re-stated "none ships" pins (<c>Data/TeleportLoaderTests</c>,
/// <c>Vision/StealthTests</c>) run on a Shadow-shaped copy QA made by its own hand, not the developer's
/// <c>ShadowShapedCopy</c>: a fourth faction <c>shade</c> built from the <b>Teblor</b> files (not Malazan's), its teleport a
/// <b>new</b> ability added beside the faction's own (not a rewrite of one) and carried by its caster, a second, faction-level
/// stealth source (an ability that applies <c>stealthed</c>), and a stand-still stealth on its ranged unit. The pins' shape
/// checks must accept it and count exactly what was added; the "none" halves read only the first two factions.
/// </summary>
public class M6SH4ShadowCopyQaTests
{
    private static readonly Lazy<GameData> s_copy = new(() =>
    {
        // M6-S18 (roster-ready, the sim track's re-statement): QA's copy is laid on the data before the roster
        // (PreRosterData), so it counts what it adds whether or not the shipped data carries the Shadow roster.
        using TestDataDir dir = PreRosterData.Copy();
        string from = dir.FullPath("factions/teblor"), to = dir.FullPath("factions/shade");
        Directory.CreateDirectory(to);
        foreach (string file in Directory.GetFiles(from))
            File.WriteAllText(Path.Combine(to, Path.GetFileName(file)), File.ReadAllText(file)
                .Replace("teblor_", "shade_").Replace("\"blood_oil_frenzy\"", "\"shade_blood_oil_frenzy\"").Replace("shade_frenzied", "teblor_frenzied"));
        dir.EditJson("factions/shade/faction.json", root => root["id"] = "shade");
        dir.EditJson("factions/shade/abilities.json", root =>
        {
            JsonArray list = root["abilities"]!.AsArray();
            list.Add(new JsonObject
            {
                ["id"] = "shade_slip", ["displayName"] = "Slip", ["description"] = "QA's copy: carries own units through shadow.",
                ["kind"] = "targetGround", ["range"] = 14, ["radius"] = 5, ["castTime"] = 0.8, ["cooldown"] = 45,
                ["affects"] = "own_units",
                ["effects"] = new JsonArray(new JsonObject { ["kind"] = "teleport", ["exceptSlots"] = new JsonArray("siege", "unique") }),
            });
            list.Add(new JsonObject
            {
                ["id"] = "shade_veil", ["displayName"] = "Veil", ["description"] = "QA's copy: hides nearby own units.",
                ["kind"] = "selfAura", ["radius"] = 6, ["castTime"] = 0.5, ["cooldown"] = 60, ["affects"] = "own_units",
                ["effects"] = new JsonArray(new JsonObject { ["kind"] = "applyStatus", ["status"] = "stealthed", ["duration"] = 8 }),
            });
        });
        dir.SetUnitField("shade", "shade_shaman", "abilities", "[\"shade_blood_oil_frenzy\", \"shade_slip\", \"shade_veil\"]");
        dir.SetUnitField("shade", "shade_javelin_thrower", "stillStealth", "{\"status\": \"stealthed\", \"delay\": 2.5}");
        dir.EditJson("common/factions.json", root => root["order"]!.AsArray().Add("shade"));
        DataLoadResult r = DataLoader.LoadAll(dir.Path);
        Assert.True(r.Ok, string.Join(Environment.NewLine, r.Errors));
        return r.Data!;
    });

    /// <summary>The copy loads with four factions, the teleport and the two stealth sources where QA put them.</summary>
    [Fact]
    public void QasCopy_Loads_WithTheShadeFaction()
    {
        GameData d = s_copy.Value;
        Assert.Equal(PreRosterData.Count + 1, d.Factions.Length); // M6-S18: the factions before the roster (three) and the one it adds
        Assert.Equal("shade", d.Factions[PreRosterData.Count].Key);
        Assert.True(d.Units[d.FindUnit("shade_javelin_thrower")].HasStillStealth);
        Assert.Contains(d.Abilities[d.FindAbility("shade_slip")].Effects, e => e.Kind == AbilityEffectKind.Teleport);
    }

    /// <summary>The teleport pin's shape check on QA's copy: exactly the one teleport added, accepted.</summary>
    [Fact]
    public void TeleportShapeCheck_OnQasCopy_FindsTheOneTeleport()
    {
        Assert.Equal(1, TeleportLoaderTests.AssertTeleportsWellFormed(s_copy.Value));
        Assert.Equal(0, TeleportLoaderTests.AssertTeleportsWellFormed(PreRosterData.Data)); // M6-S18: the data before the roster has none
    }

    /// <summary>The stealth pin's shape check on QA's copy: exactly the one stand-still stealth unit, the ability source accepted.</summary>
    [Fact]
    public void StealthShapeCheck_OnQasCopy_FindsTheOneStandStillStealth()
    {
        Assert.Equal(1, StealthTests.AssertStealthSourcesWellFormed(s_copy.Value));
        Assert.Equal(0, StealthTests.AssertStealthSourcesWellFormed(PreRosterData.Data)); // M6-S18: the data before the roster has none
    }

    /// <summary>
    /// The "none" halves read the first two factions only: on QA's copy their first two factions are unchanged (Malazan,
    /// Whirlwind), so a fourth faction with every new source can't turn the pins red. Checked by key, so it fails if
    /// <see cref="TestSim.TwoFactionData"/> ever stops being the first two of the shipped order.
    /// </summary>
    [Fact]
    public void TheNoneHalves_ReadOnlyTheFirstTwoFactions()
    {
        Assert.Equal(new[] { s_copy.Value.Factions[0].Key, s_copy.Value.Factions[1].Key }, TestSim.TwoFactionData.Factions.Select(f => f.Key).ToArray());
        Assert.Equal(2, TestSim.TwoFactionData.Factions.Length);
    }
}
