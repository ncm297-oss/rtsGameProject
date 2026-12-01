using System.Text.Json.Nodes;
using Rts.Sim.Data;

namespace Rts.Sim.Tests;

/// <summary>
/// M6-SH4 F (rules 58 / 59): a copy of the shipped data that carries what the Shadow roster will ship and no shipped faction
/// has yet: a fourth faction <c>shadow</c> appended to the order (a whole copy of Malazan's files with its ids renamed,
/// <see cref="FactionOrderTests.AddTeblor"/>'s method, since the loader wants every faction's files and every template slot),
/// whose <c>shadow_step</c> ability is docs/factions/shadow.md's Shadow-step (target ground, range 12, radius 4, cast 1.0 s,
/// cooldown 40 s, own units, one <c>teleport</c> effect excepting siege) and whose <c>shadow_crossbowman</c> carries the
/// Shadow Archer's <c>stillStealth</c> block (<c>stealthed</c>, 3 s). The shipped factions are left as they are. The "none
/// ships" pins re-stated in M6-SH4 (<c>Data/TeleportLoaderTests</c>, <c>Vision/StealthTests</c>) are run on it.
/// </summary>
internal static class ShadowShapedCopy
{
    /// <summary>The copy, loaded once.</summary>
    internal static GameData Data => s_data.Value;

    private static readonly Lazy<GameData> s_data = new(() =>
    {
        // M6-S18 (roster-ready): built on the data before the roster, so it adds its shadow faction to data without one.
        using TestDataDir dir = PreRosterData.Copy();
        Add(dir);
        DataLoadResult r = DataLoader.LoadAll(dir.Path);
        Assert.True(r.Ok, string.Join(Environment.NewLine, r.Errors));
        return r.Data!;
    });

    /// <summary>Adds the <c>shadow</c> faction to <paramref name="dir"/> (see the type's summary), listed after the shipped order.</summary>
    internal static void Add(TestDataDir dir)
    {
        string from = dir.FullPath("factions/malazan"), to = dir.FullPath("factions/shadow");
        Assert.False(Directory.Exists(to), "the shipped data has a shadow folder: this copy is no longer needed as written");
        Directory.CreateDirectory(to);
        foreach (string file in Directory.GetFiles(from))
        {
            string text = File.ReadAllText(file)
                .Replace("malazan_", "shadow_")
                .Replace("moranth_supply", "shadow_blackwood")
                .Replace("\"telas_fire\"", "\"shadow_step\"")
                .Replace("\"cusser\"", "\"shadow_cusser\"");
            File.WriteAllText(Path.Combine(to, Path.GetFileName(file)), text);
        }
        dir.EditJson("factions/shadow/faction.json", root => root["id"] = "shadow");
        dir.EditJson("factions/shadow/abilities.json", root =>
        {
            foreach (JsonNode? n in root["abilities"]!.AsArray())
            {
                JsonObject a = n!.AsObject();
                if ((string?)a["id"] != "shadow_step") continue;
                a["kind"] = "targetGround";
                a["range"] = 12;
                a["radius"] = 4;
                a["castTime"] = 1.0;
                a["cooldown"] = 40;
                a["affects"] = "own_units";
                a["effects"] = new JsonArray(new JsonObject { ["kind"] = "teleport", ["exceptSlots"] = new JsonArray("siege") });
            }
        });
        dir.SetUnitField("shadow", "shadow_crossbowman", "stillStealth", StillScenes.Block(3));
        dir.EditJson("common/factions.json", root =>
        {
            JsonArray order = root["order"]!.AsArray();
            order.Add("shadow");
        });
    }
}
