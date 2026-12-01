using System;
using System.IO;
using System.Text.Json.Nodes;
using Godot;
using Rts.Sim.Data;

namespace Rts.Game.Tests;

/// <summary>
/// M8-V1's forged data: copies of the shipped JSON (under the user data folder, one folder per copy) with the Shadow's hooks on
/// Malazan rows, so the view's stealth look, the limit count and the locked spell are tested before the Shadow roster lands
/// (the schema is on main: docs/03 "Implementation (M8-1)", "(M8-2)", "(M8-4)", "(M8-6)"). Rows are looked up by id and edited,
/// an added ability replaces one of the same id (rule 58). Each copy is made once a run.
/// </summary>
public static class M8TestData
{
    private static GameData? _stealth, _card, _lostShot;

    /// <summary>The stand-still stealth delay of the stealth copy (seconds): short, so a row waits half a second, not three.</summary>
    public const float StillDelay = 0.5f;

    /// <summary>The unit types the stealth copy gives <c>stillStealth</c> (a capsule type, two figures, a rigid machine).</summary>
    public static readonly string[] StillUnits = { "malazan_wickan_lancer", "malazan_heavy_infantry", "malazan_crossbowman", "malazan_catapult" };

    /// <summary>
    /// The shipped data with the Malazan faction's <c>forestStealth</c> (<c>stealthed</c>, 3 s, no excepted slot) and <c>stillStealth</c> (<c>stealthed</c>, <see cref="StillDelay"/>) on <see cref="StillUnits"/>.
    /// </summary>
    public static GameData Stealth()
    {
        if (_stealth != null) return _stealth;
        string to = CopyOfShippedData("stealthview-data");
        Edit(to, "factions/malazan/faction.json", root =>
            root["forestStealth"] = new JsonObject { ["status"] = "stealthed", ["delay"] = 3 });
        Edit(to, "factions/malazan/units.json", root =>
        {
            foreach (string id in StillUnits)
                Unit(root, id)["stillStealth"] = new JsonObject { ["status"] = "stealthed", ["delay"] = StillDelay };
        });
        return _stealth = Load(to, "stealth");
    }

    /// <summary>The ability the card copy adds to the Cadre Mage, locked until <see cref="LockTech"/> is researched.</summary>
    public const string LockedAbility = "zz_test_locked_step";

    /// <summary>The tech the locked ability requires (research time cut to a second in the card copy).</summary>
    public const string LockTech = "melee_weapons_1";

    /// <summary>The unit the card copy limits, and its limit (<c>Economy/UnitLimitTests</c>' model: the Heavy Infantry at 7).</summary>
    public const string LimitedUnit = "malazan_heavy_infantry";

    /// <inheritdoc cref="LimitedUnit"/>
    public const int Limit = 7;

    /// <summary>
    /// The shipped data with the Heavy Infantry's <c>maxAlive</c> 7, and the Cadre Mage's abilities its own plus
    /// <see cref="LockedAbility"/> (a Shadow-step-shaped teleport that <c>requires</c> <see cref="LockTech"/>, whose research
    /// takes a second here).
    /// </summary>
    public static GameData Card()
    {
        if (_card != null) return _card;
        string to = CopyOfShippedData("cardlimit-data");
        Edit(to, "factions/malazan/units.json", root =>
        {
            Unit(root, LimitedUnit)["maxAlive"] = Limit;
            JsonObject mage = Unit(root, "malazan_cadre_mage");
            var list = new JsonArray();
            foreach (JsonNode? a in mage["abilities"]?.AsArray() ?? new JsonArray()) if ((string?)a != LockedAbility) list.Add((string?)a);
            list.Add(LockedAbility);
            mage["abilities"] = list;
        });
        Edit(to, "factions/malazan/abilities.json", root => AddAbility(root, JsonNode.Parse($$"""
            { "id": "{{LockedAbility}}", "displayName": "Test Step", "description": "Test only.", "kind": "targetGround", "range": 12,
              "radius": 4, "castTime": 1, "cooldown": 40, "affects": "own_units", "autocast": false, "requires": ["{{LockTech}}"],
              "effects": [ { "kind": "teleport" } ] }
            """)!.AsObject()));
        Edit(to, "common/techs.json", root =>
        {
            foreach (JsonNode? t in root["techs"]!.AsArray())
                if ((string?)t!["id"] == LockTech) t["researchTime"] = 1;
        });
        return _card = Load(to, "card");
    }

    /// <summary>The scaled victim of the lost-shot copy and the teleport it carries itself off with.</summary>
    public const string ScaledUnit = "malazan_heavy_infantry", Blink = "zz_test_blink";

    /// <summary>The data <c>scale</c> of <see cref="ScaledUnit"/> in the lost-shot copy (BUG-1971's Teblor size).</summary>
    public const float Scale = 1.5f;

    /// <summary>
    /// The shipped data with the Heavy Infantry at data <c>scale</c> 1.5 and its one ability <see cref="Blink"/>: an instant
    /// teleport of the caster (and own units within 2 m) up to 12 m (BUG-1971's case: a shot at a scaled unit that a teleport carries).
    /// </summary>
    public static GameData LostShot()
    {
        if (_lostShot != null) return _lostShot;
        string to = CopyOfShippedData("lostshot-data");
        Edit(to, "factions/malazan/units.json", root =>
        {
            JsonObject heavy = Unit(root, ScaledUnit);
            heavy["scale"] = Scale;
            heavy["abilities"] = new JsonArray(Blink);
        });
        Edit(to, "factions/malazan/abilities.json", root => AddAbility(root, JsonNode.Parse($$"""
            { "id": "{{Blink}}", "displayName": "Test Blink", "description": "Test only.", "kind": "targetGround", "range": 12,
              "radius": 2, "castTime": 0, "cooldown": 10, "affects": "own_units", "autocast": false,
              "effects": [ { "kind": "teleport" } ] }
            """)!.AsObject()));
        return _lostShot = Load(to, "lost shot");
    }

    // A fresh copy of the shipped data's JSON in the user data folder under `name`; returns its path.
    private static string CopyOfShippedData(string name)
    {
        string from = ProjectSettings.GlobalizePath("res://data"), to = Path.Combine(OS.GetUserDataDir(), name);
        if (Directory.Exists(to)) Directory.Delete(to, recursive: true);
        Directory.CreateDirectory(to);
        foreach (string dir in Directory.GetDirectories(from, "*", SearchOption.AllDirectories))
            Directory.CreateDirectory(dir.Replace(from, to));
        foreach (string file in Directory.GetFiles(from, "*.json", SearchOption.AllDirectories))
            File.Copy(file, file.Replace(from, to));
        return to;
    }

    private static void Edit(string root, string file, Action<JsonNode> edit)
    {
        string path = Path.Combine(root, file);
        JsonNode node = JsonNode.Parse(File.ReadAllText(path))!;
        edit(node);
        File.WriteAllText(path, node.ToJsonString());
    }

    private static JsonObject Unit(JsonNode root, string id)
    {
        foreach (JsonNode? u in root["units"]!.AsArray())
            if ((string?)u!["id"] == id) return u.AsObject();
        throw new InvalidOperationException($"no unit {id} in the shipped data");
    }

    private static void AddAbility(JsonNode root, JsonObject ability)
    {
        JsonArray list = root["abilities"]!.AsArray();
        for (int k = list.Count - 1; k >= 0; k--)
            if ((string?)list[k]!["id"] == (string?)ability["id"]) list.RemoveAt(k);
        list.Add(ability);
    }

    private static GameData Load(string path, string what)
    {
        DataLoadResult r = DataLoader.LoadAll(path);
        if (!r.Ok) throw new InvalidOperationException($"{what} test data: " + string.Join("; ", r.Errors));
        return r.Data!;
    }
}
