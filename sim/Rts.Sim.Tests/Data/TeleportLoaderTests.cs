using System.Text.Json.Nodes;
using Rts.Sim.Ai;
using Rts.Sim.Data;

namespace Rts.Sim.Tests;

/// <summary>
/// M8-5 criterion 1: the <c>teleport</c> effect in <c>abilities.json</c> (docs/factions/shadow.md "Schema gaps" G5:
/// <c>{ "kind": "teleport", "exceptSlots": ["siege"] }</c> on a <c>targetGround</c> ability with <c>affects</c>
/// <c>own_units</c>, its <c>radius</c> the gather radius). The wanted shape loads on a forged ability; every refusal is an
/// error naming the file and the field. Rule 58: the forged ability is found by its id in the copy, never by index.
/// </summary>
public class TeleportLoaderTests
{
    private const string Abilities = "factions/malazan/abilities.json";

    /// <summary>The index of ability <paramref name="id"/> in an abilities.json root.</summary>
    private static int IndexOf(JsonObject root, string id)
    {
        JsonArray list = root["abilities"]!.AsArray();
        for (int i = 0; i < list.Count; i++)
            if ((string)list[i]!["id"]! == id) return i;
        throw new InvalidOperationException(id);
    }

    /// <summary>The index of Telas Fire in the shipped Malazan file (where the errors are reported).</summary>
    private static int TelasIndex => IndexOf(JsonNode.Parse(File.ReadAllText(Path.Combine(TestDataDir.Shipped, "factions", "malazan", "abilities.json")))!.AsObject(), "telas_fire");

    /// <summary>
    /// The shipped data with Telas Fire made Shadow-step's shape (range 12, radius 4, cast 1.0, cooldown 40, own_units, one
    /// teleport effect excepting siege), then <paramref name="edit"/> applied to that ability.
    /// </summary>
    private static DataLoadResult LoadWith(Action<JsonObject>? edit = null)
    {
        using TestDataDir dir = TestDataDir.CopyOfShipped();
        dir.EditJson(Abilities, root =>
        {
            JsonObject a = root["abilities"]![IndexOf(root, "telas_fire")]!.AsObject();
            a["range"] = 12;
            a["radius"] = 4;
            a["castTime"] = 1.0;
            a["cooldown"] = 40;
            a["affects"] = "own_units";
            a["effects"] = new JsonArray(new JsonObject { ["kind"] = "teleport", ["exceptSlots"] = new JsonArray("siege") });
            edit?.Invoke(a);
        });
        return DataLoader.LoadAll(dir.Path);
    }

    private static JsonObject Effect(JsonObject a) => a["effects"]![0]!.AsObject();

    private static void AssertErrorAt(DataLoadResult r, string path, string? text = null)
    {
        Assert.False(r.Ok);
        Assert.True(r.Errors.Any(e => e.File == Abilities && e.Path == path && (text == null || e.Message.Contains(text))),
            $"no error at {Abilities} {path}: " + string.Join("; ", r.Errors));
    }

    private static string P(string tail) => $"abilities[{TelasIndex}]{tail}";

    [Fact]
    public void TheWantedShape_Loads_AndTeleportIsNoLongerPlanned()
    {
        DataLoadResult r = LoadWith();
        Assert.True(r.Ok, string.Join("\n", r.Errors));
        AbilityDef a = r.Data!.Abilities[r.Data.FindAbility("telas_fire")];
        Assert.Equal((AbilityKind.TargetGround, 12f, 4f, 20, 800, AbilityAffects.OwnUnits), (a.Kind, a.Range, a.Radius, a.CastTicks, a.CooldownTicks, a.Affects));
        AbilityEffect e = Assert.Single(a.Effects);
        Assert.Equal(AbilityEffectKind.Teleport, e.Kind);
        Assert.Equal(1 << (int)UnitSlot.Siege, e.ExceptSlots);
        Assert.Equal((-1, -1, -1), (e.DamageType, e.Status, e.Unit));
        Assert.DoesNotContain("teleport", DataLimits.PlannedAbilityEffectKindIds);
        Assert.Equal(4, DataLimits.AbilityEffectKindIds.IndexOf("teleport"));
        Assert.Equal(4, (int)AbilityEffectKind.Teleport);
    }

    [Fact]
    public void ExceptSlots_IsOptional_AndTakesEverySlotName()
    {
        DataLoadResult none = LoadWith(a => Effect(a).Remove("exceptSlots"));
        Assert.True(none.Ok, string.Join("\n", none.Errors));
        Assert.Equal(0, none.Data!.Abilities[none.Data.FindAbility("telas_fire")].Effects[0].ExceptSlots);
        DataLoadResult empty = LoadWith(a => Effect(a)["exceptSlots"] = new JsonArray());
        Assert.True(empty.Ok, string.Join("\n", empty.Errors));
        DataLoadResult every = LoadWith(a =>
        {
            var all = new JsonArray();
            foreach (string s in DataLimits.SlotIds) all.Add(s);
            Effect(a)["exceptSlots"] = all;
        });
        Assert.True(every.Ok, string.Join("\n", every.Errors));
        Assert.Equal((1 << DataLimits.SlotIds.Length) - 1, every.Data!.Abilities[every.Data.FindAbility("telas_fire")].Effects[0].ExceptSlots);
    }

    /// <summary>As <c>faction.json</c> <c>forestStealth.exceptSlots</c>: an unknown, repeated or null slot name is an error at its entry.</summary>
    [Fact]
    public void ExceptSlots_UnknownRepeatedOrNullName_IsAnErrorAtTheEntry()
    {
        AssertErrorAt(LoadWith(a => Effect(a)["exceptSlots"] = new JsonArray("siege", "artillery")), P(".effects[0].exceptSlots[1]"), "unknown slot 'artillery'");
        AssertErrorAt(LoadWith(a => Effect(a)["exceptSlots"] = new JsonArray("siege", "worker", "siege")), P(".effects[0].exceptSlots[2]"), "listed twice");
        AssertErrorAt(LoadWith(a => Effect(a)["exceptSlots"] = new JsonArray("siege", null)), P(".effects[0].exceptSlots[1]"), "missing");
    }

    [Theory]
    [InlineData("selfAura")]
    [InlineData("summon")]
    public void ATeleport_OnAnyOtherAbilityKind_IsAnErrorAtTheEffectKind(string kind)
    {
        DataLoadResult r = LoadWith(a =>
        {
            a["kind"] = kind;
            a.Remove("range");
        });
        AssertErrorAt(r, P(".effects[0].kind"), "a 'teleport' effect belongs on a targetGround ability");
    }

    [Theory]
    [InlineData("enemy_units")]
    [InlineData("all_units")]
    public void ATeleport_WithAnyOtherAffects_IsAnErrorAtAffects(string affects)
    {
        AssertErrorAt(LoadWith(a => a["affects"] = affects), P(".affects"), "affects must be 'own_units'");
    }

    /// <summary>Every field another effect kind uses is refused on a teleport, each at its path.</summary>
    [Theory]
    [InlineData("type", "\"magic\"")]
    [InlineData("amount", "10")]
    [InlineData("buildings", "true")]
    [InlineData("friendlyFire", "0.5")]
    [InlineData("status", "\"burning\"")]
    [InlineData("magnitude", "10")]
    [InlineData("duration", "4")]
    [InlineData("blocksVision", "true")]
    [InlineData("statuses", "[]")]
    [InlineData("unit", "\"malazan_heavy_infantry\"")]
    [InlineData("count", "3")]
    [InlineData("lifetime", "20")]
    public void AnyOtherEffectField_OnATeleport_IsAnError(string field, string json)
    {
        AssertErrorAt(LoadWith(a => Effect(a)[field] = JsonNode.Parse(json)), P($".effects[0].{field}"), "a 'teleport' effect has no such field");
    }

    /// <summary>Producer decision (docs/01 2026-11-28 (b) (f)): a teleport is an ability's only effect; with any other, refused "not supported yet".</summary>
    [Theory]
    [InlineData("{\"kind\":\"damage\",\"type\":\"magic\",\"amount\":10}")]
    [InlineData("{\"kind\":\"applyStatus\",\"status\":\"burning\",\"magnitude\":10,\"duration\":4}")]
    [InlineData("{\"kind\":\"teleport\"}")]
    public void ATeleport_WithAnyOtherEffect_IsNotSupportedYet(string other)
    {
        DataLoadResult after = LoadWith(a => a["effects"]!.AsArray().Add(JsonNode.Parse(other)));
        AssertErrorAt(after, P(".effects"), "not supported yet");
        DataLoadResult before = LoadWith(a => a["effects"]!.AsArray().Insert(0, JsonNode.Parse(other)));
        AssertErrorAt(before, P(".effects"), "not supported yet");
    }

    [Fact]
    public void ExceptSlots_OnAnyOtherEffectKind_IsAnError()
    {
        DataLoadResult r = LoadWith(a =>
        {
            a["affects"] = "enemy_units";
            a["effects"] = new JsonArray(new JsonObject
            {
                ["kind"] = "applyStatus", ["status"] = "burning", ["magnitude"] = 10, ["duration"] = 4, ["exceptSlots"] = new JsonArray("siege"),
            });
        });
        AssertErrorAt(r, P(".effects[0].exceptSlots"), "a 'applyStatus' effect has no such field");
    }

    /// <summary>The ability still needs what every target-ground ability needs: its range and its radius (the gather radius).</summary>
    [Fact]
    public void ATeleportAbility_NeedsItsRangeAndRadius()
    {
        AssertErrorAt(LoadWith(a => a.Remove("radius")), P(".radius"), "missing");
        AssertErrorAt(LoadWith(a => a.Remove("range")), P(".range"), "missing");
    }

    /// <summary>
    /// The test data's abilities (TeleportScenes) load as written; no ability of the two first factions teleports, and any
    /// shipped teleport is the shape the loader takes. M6-SH4 F (docs/01 2026-11-29 (a) (1), BUG-1972's pattern): was "no
    /// shipped ability teleports" over all shipped data, which goes red the day the Shadow roster ships Shadow-step; now the
    /// "none" pin reads <see cref="TestSim.TwoFactionData"/> and every shipped faction gets the shape check
    /// (<see cref="AssertTeleportsWellFormed"/>). Run on the shipped data and on <see cref="ShadowShapedCopy"/> (a fourth
    /// faction carrying Shadow-step), where exactly one teleport is found and checked.
    /// </summary>
    [Theory]
    [InlineData("shipped")]
    [InlineData("shadowShapedCopy")]
    public void TheTestTeleports_Load_AndNoneShips(string data) // M6-SH4 F: the name kept; "none" is the two first factions'
    {
        GameData d = TeleportScenes.Data;
        AbilityDef step = d.Abilities[d.FindAbility(TeleportScenes.Step)];
        Assert.Equal((12f, 4f, 20, 800), (step.Range, step.Radius, step.CastTicks, step.CooldownTicks));
        Assert.Equal(1 << (int)UnitSlot.Siege, step.Effects[0].ExceptSlots);
        Assert.Equal(0, d.Abilities[d.FindAbility(TeleportScenes.All)].Effects[0].ExceptSlots);
        foreach (AbilityDef a in TestSim.TwoFactionData.Abilities) // was: TestSim.Data.Abilities
            Assert.DoesNotContain(a.Effects, e => e.Kind == AbilityEffectKind.Teleport);
        GameData checkedData = data == "shipped" ? TestSim.Data : ShadowShapedCopy.Data;
        int found = AssertTeleportsWellFormed(checkedData);
        if (data != "shipped") Assert.Equal(1, found);
    }

    /// <summary>
    /// M6-SH4 F: every teleport effect in <paramref name="d"/> is the shape <c>BuildTeleport</c> takes: alone on a target-ground
    /// ability of a faction, with a range and a radius (the gather radius), no damage type, status or unit, its except-mask
    /// inside the seven template slots. Returns how many it checked.
    /// </summary>
    internal static int AssertTeleportsWellFormed(GameData d)
    {
        int found = 0;
        foreach (AbilityDef a in d.Abilities)
            foreach (AbilityEffect e in a.Effects)
            {
                if (e.Kind != AbilityEffectKind.Teleport) continue;
                found++;
                Assert.Equal(AbilityKind.TargetGround, a.Kind);
                Assert.True(a.Faction >= 0 && a.Range > 0f && a.Radius > 0f, a.Key);
                Assert.Single(a.Effects);
                Assert.Equal((-1, -1, -1), (e.DamageType, e.Status, e.Unit));
                Assert.Equal(0, e.ExceptSlots & ~((1 << Blackboard.SlotCount) - 1));
            }
        return found;
    }
}
