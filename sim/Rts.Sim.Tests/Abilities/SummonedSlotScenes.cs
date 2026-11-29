using System.Text.Json.Nodes;
using Rts.Sim.Data;

namespace Rts.Sim.Tests;

/// <summary>
/// M8-6 test data (no shipped file changes): a <c>"slot": "summoned"</c> unit and summons of it, and abilities with
/// <c>requires</c>, on the Malazan side.
/// <list type="bullet">
/// <item><c>zz_test_wraith</c>: the Shadow page's Wraith numbers (40 hp, 0 armor, light, 8 magic melee every 1.5 s, speed
/// 4.5, sight 12), slot <c>summoned</c>, no training fields.</item>
/// <item><c>zz_test_summon_wraiths</c>: Summon Wraiths' shape, spawn only (3 Wraiths for 20 s; cast 1.0 s, cooldown 50 s), and
/// <c>zz_test_summon_wraiths_quick</c>, the same with 2 Wraiths for 3 s, cast 0.5 s, cooldown 4 s: both on the Cadre Mage after
/// its shipped abilities.</item>
/// <item><c>zz_test_locked_wraiths</c>: the quick summon requiring the Malazan tech <c>moranth_supply</c>, and
/// <c>zz_test_tower_wraiths</c>, requiring a finished <c>malazan_cadre_tower</c>: both on the Heavy Infantry (the Mage's list
/// would pass <see cref="DataLimits.MaxUnitAbilities"/>).</item>
/// <item><c>moranth_supply</c> gains <c>+10 hp</c> for <c>zz_test_wraith</c> (a tech's <c>units</c> list naming it).</item>
/// </list>
/// Rule 58: every row is looked up by id and replaced when the copy already has it, else added; a unit's <c>abilities</c>
/// gains an id only when it lacks it; tests find an ability's slot by its id (<see cref="TeleportScenes.Slot"/>).
/// </summary>
internal static class SummonedSlotScenes
{
    internal const string Wraith = "zz_test_wraith";
    internal const string SummonWraiths = "zz_test_summon_wraiths";
    internal const string QuickWraiths = "zz_test_summon_wraiths_quick";
    internal const string LockedTech = "zz_test_locked_wraiths";
    internal const string LockedTower = "zz_test_tower_wraiths";
    internal const string Tech = "moranth_supply";
    internal const string Tower = "malazan_cadre_tower";
    internal const string MageKey = "malazan_cadre_mage";
    internal const string HeavyKey = "malazan_heavy_infantry";

    /// <summary>The shipped data plus the test rows (see the type's summary).</summary>
    internal static GameData Data => s_data.Value;

    private static readonly Lazy<GameData> s_data = new(() => DataWith(null));

    /// <summary>The shipped data plus the test rows, then <paramref name="also"/>'s edits.</summary>
    internal static GameData DataWith(Action<TestDataDir>? also) => AiScenes.DataWith(dir =>
    {
        AddTo(dir);
        also?.Invoke(dir);
    });

    /// <summary>The Wraith row (the Shadow page's numbers), slot <c>summoned</c>, with none of the training fields.</summary>
    internal static JsonObject WraithRow(string id = Wraith) => new()
    {
        ["id"] = id, ["displayName"] = "Test Wraith", ["description"] = "Test only.", ["slot"] = DataLimits.SummonedSlotId,
        ["model"] = "malazan/malazan_heavy_infantry", ["hp"] = 40, ["armor"] = 0, ["armorClass"] = "light",
        ["attack"] = new JsonObject { ["value"] = 8, ["type"] = "magic", ["cooldown"] = 1.5, ["range"] = 0.5, ["windup"] = 0.3 },
        ["speed"] = 4.5, ["sight"] = 12, ["radius"] = 0.4, ["tags"] = new JsonArray("infantry", "biological"),
    };

    /// <summary>A spawn-only summon of <paramref name="count"/> <paramref name="unit"/> for <paramref name="lifetime"/> s, with <paramref name="requires"/> when given.</summary>
    internal static JsonObject Summon(string id, string unit, int count, double lifetime, double castTime, double cooldown, params string[] requires)
    {
        var a = new JsonObject
        {
            ["id"] = id, ["displayName"] = "Test Wraiths", ["description"] = "Test only.", ["kind"] = "summon",
            ["castTime"] = castTime, ["cooldown"] = cooldown, ["autocast"] = false,
            ["effects"] = new JsonArray(new JsonObject { ["kind"] = "spawn", ["unit"] = unit, ["count"] = count, ["lifetime"] = lifetime }),
        };
        if (requires.Length > 0) a["requires"] = new JsonArray(requires.Select(r => (JsonNode?)JsonValue.Create(r)).ToArray());
        return a;
    }

    /// <summary>Adds the test rows to a data copy (see the type's summary).</summary>
    internal static void AddTo(TestDataDir dir)
    {
        PutUnit(dir, "malazan", WraithRow());
        PutAbility(dir, "malazan", Summon(SummonWraiths, Wraith, 3, 20, 1.0, 50));
        PutAbility(dir, "malazan", Summon(QuickWraiths, Wraith, 2, 3, 0.5, 4));
        PutAbility(dir, "malazan", Summon(LockedTech, Wraith, 2, 3, 0.5, 4, Tech));
        PutAbility(dir, "malazan", Summon(LockedTower, Wraith, 2, 3, 0.5, 4, Tower));
        AppendAbilities(dir, "malazan", MageKey, SummonWraiths, QuickWraiths);
        AppendAbilities(dir, "malazan", HeavyKey, LockedTech, LockedTower);
        dir.EditJson("factions/malazan/techs.json", root =>
        {
            JsonObject tech = root["techs"]!.AsArray().Select(n => n!.AsObject()).Single(t => (string)t["id"]! == Tech);
            JsonArray effects = tech["effects"]!.AsArray();
            bool has = effects.Any(e => (string?)e!["stat"] == "hp" && e["appliesTo"]?["units"] is JsonArray us && us.Any(x => (string?)x == Wraith));
            if (!has)
                effects.Add(new JsonObject { ["stat"] = "hp", ["amount"] = 10, ["appliesTo"] = new JsonObject { ["units"] = new JsonArray(Wraith) } });
        });
    }

    /// <summary>Rule 58: replaces the unit row with <paramref name="row"/>'s id in <paramref name="faction"/>'s file, or adds it.</summary>
    internal static void PutUnit(TestDataDir dir, string faction, JsonObject row) => dir.EditJson($"factions/{faction}/units.json", root =>
        Put(root["units"]!.AsArray(), row));

    /// <summary>Rule 58: replaces the ability with <paramref name="row"/>'s id in <paramref name="faction"/>'s file, or adds it (the file made when absent).</summary>
    internal static void PutAbility(TestDataDir dir, string faction, JsonObject row)
    {
        string rel = $"factions/{faction}/abilities.json";
        if (!File.Exists(dir.FullPath(rel))) File.WriteAllText(dir.FullPath(rel), "{ \"abilities\": [] }");
        dir.EditJson(rel, root => Put(root["abilities"]!.AsArray(), row));
    }

    private static void Put(JsonArray list, JsonObject row)
    {
        string id = (string)row["id"]!;
        for (int i = 0; i < list.Count; i++)
        {
            if ((string?)list[i]!["id"] != id) continue;
            list[i] = row;
            return;
        }
        list.Add(row);
    }

    /// <summary>Rule 58: appends each of <paramref name="ids"/> the unit's <c>abilities</c> list lacks (absent: an empty list).</summary>
    internal static void AppendAbilities(TestDataDir dir, string faction, string unit, params string[] ids) =>
        dir.EditJson($"factions/{faction}/units.json", root =>
        {
            JsonObject u = root["units"]!.AsArray().Select(n => n!.AsObject()).Single(x => (string)x["id"]! == unit);
            JsonArray list = u["abilities"] as JsonArray ?? new JsonArray();
            if (u["abilities"] == null) u["abilities"] = list;
            foreach (string id in ids)
                if (!list.Any(x => (string?)x == id)) list.Add(id);
        });

    internal static int WraithType(GameData d) => d.FindUnit(Wraith);
    internal static int Mage(GameData d) => d.FindUnit(MageKey);
}
