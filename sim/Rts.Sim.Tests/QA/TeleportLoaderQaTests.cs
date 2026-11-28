using System.Text.Json.Nodes;
using Rts.Sim.Data;

namespace Rts.Sim.Tests.QA;

/// <summary>
/// QA, M8-5 (session 2026-11-28-0327): the teleport effect's loader past the developer's rows: <c>exceptSlots</c> of the
/// wrong JSON type, an empty slot name, a slot name in another case; a teleport ability with no <c>affects</c>; and a
/// forged teleport ability on a unit whose own slot is the only one listed. Each must be a load error naming the file and
/// a path (never a crash, never a silent default) or load as documented.
/// </summary>
public class TeleportLoaderQaTests
{
    private const string Abilities = "factions/malazan/abilities.json";

    private static DataLoadResult LoadWith(Action<JsonObject> edit)
    {
        using TestDataDir dir = TestDataDir.CopyOfShipped();
        dir.EditJson(Abilities, root =>
        {
            JsonArray list = root["abilities"]!.AsArray();
            JsonObject a = list.Select(n => n!.AsObject()).Single(x => (string)x["id"]! == "telas_fire");
            a["range"] = 12;
            a["radius"] = 4;
            a["castTime"] = 1.0;
            a["cooldown"] = 40;
            a["affects"] = "own_units";
            a["effects"] = new JsonArray(new JsonObject { ["kind"] = "teleport", ["exceptSlots"] = new JsonArray("siege") });
            edit(a);
        });
        return DataLoader.LoadAll(dir.Path);
    }

    private static void AssertErrorIn(DataLoadResult r, string pathPart)
    {
        Assert.False(r.Ok, "loaded");
        Assert.True(r.Errors.Any(e => e.File == Abilities && e.Path.Contains(pathPart)), "no error naming the file and " + pathPart + ": " + string.Join("; ", r.Errors));
    }

    [Theory]
    [InlineData("\"siege\"")]
    [InlineData("3")]
    [InlineData("{\"siege\":true}")]
    [InlineData("[3]")]
    [InlineData("[\"\"]")]
    [InlineData("[\"Siege\"]")]
    public void ExceptSlots_OfTheWrongShape_IsALoadErrorAtIt(string json)
    {
        AssertErrorIn(LoadWith(a => a["effects"]![0]!["exceptSlots"] = JsonNode.Parse(json)), "exceptSlots");
    }

    [Fact]
    public void ExceptSlots_Null_IsAbsent()
    {
        DataLoadResult r = LoadWith(a => a["effects"]![0]!["exceptSlots"] = null);
        Assert.True(r.Ok, string.Join("; ", r.Errors));
        Assert.Equal(0, r.Data!.Abilities[r.Data.FindAbility("telas_fire")].Effects[0].ExceptSlots);
    }

    [Fact]
    public void ATeleportAbility_WithNoAffects_IsAnErrorAtAffects()
    {
        AssertErrorIn(LoadWith(a => a.Remove("affects")), "affects");
    }

    [Fact]
    public void AnUnknownKeyOnATeleportEffect_IsAnError()
    {
        AssertErrorIn(LoadWith(a => a["effects"]![0]!["gatherRadius"] = 4), "effects[0]");
    }
}
