using System.Text.Json.Nodes;
using Rts.Sim.Data;

namespace Rts.Sim.Tests.Content;

/// <summary>
/// D43: a data copy with a fourth, Shadow-shaped faction appended to the shipped three, so the content checks can be run on
/// what the Shadow roster will bring before it exists (rule 55: the copy uses the hooks the roster will use: the summoned
/// row, the spawn that names it, an ability <c>requires</c>, the forest stealth, the teleport). Built here, not through the
/// sim's <c>Abilities/SummonedSlotScenes</c> (rule 58's BUG-1280 lesson: the data track's own copy).
/// <para>
/// The faction's files are the Malazan ones with every id renamed to shadow.md's id for the same slot (units and buildings
/// from the page's Units and Buildings tables, the faction upgrade from its Techs table), each unit's <c>trainedAt</c> the
/// page's "Trained at" building, the names the page's. Its numbers stay the Malazan ones except where the roster's new hooks
/// are: the Wraith's row and Summon Wraiths come from the page (<see cref="ShadowSummonPage"/>), Shadow-step from the page's
/// bullet (<see cref="ShadowStepPagePinTests.CopyEntry"/>, under its shipped id), the faction block's <c>forestStealth</c>
/// from "Faction bonus", and Wraith-binding carries no stat effect (the ability's <c>requires</c> is its effect). Rule 58:
/// should the shipped data ever carry a <c>shadow</c> folder, the copy replaces it rather than adding a second one.
/// </para>
/// </summary>
internal static class ShadowShapedCopy
{
    /// <summary>The fourth faction's id.</summary>
    public const string Faction = "shadow";

    /// <summary>The faction upgrade's id (shadow.md "Techs").</summary>
    public const string Tech = "shadow_wraith_binding";

    /// <summary>The caster that carries Shadow-step and Summon Wraiths.</summary>
    public const string Sorcerer = "shadow_krisnan_sorcerer";

    /// <summary>The faction the files are cloned from.</summary>
    private const string Model = "malazan";

    /// <summary>The copy's faction files, relative to <c>game/data/</c>.</summary>
    public static readonly string[] Files =
    {
        "factions/shadow/faction.json", "factions/shadow/units.json", "factions/shadow/buildings.json",
        "factions/shadow/techs.json", "factions/shadow/abilities.json", "factions/shadow/ai.json", "common/factions.json",
    };

    /// <summary>The shipped data plus the fourth faction, written from <paramref name="shadow"/> (shadow.md's lines; default the page), loaded.</summary>
    public static GameData Data(string[]? shadow = null, Action<TestDataDir>? also = null)
    {
        DataLoadResult r = Load(shadow, also, out _);
        Assert.True(r.Ok, "the Shadow-shaped copy does not load:\n" + string.Join("\n", r.Errors));
        return r.Data!;
    }

    /// <summary>
    /// The copy loaded (it may fail: a test of a page edit reads the errors), with <see cref="Files"/>' text in
    /// <paramref name="files"/> for a <see cref="ContentScope"/>.
    /// </summary>
    public static DataLoadResult Load(string[]? shadow, Action<TestDataDir>? also, out Dictionary<string, string> files)
    {
        using TestDataDir dir = TestDataDir.CopyOfShipped();
        AddTo(dir, shadow);
        also?.Invoke(dir);
        files = Files.ToDictionary(f => f, f => File.ReadAllText(dir.FullPath(f)), StringComparer.Ordinal);
        return DataLoader.LoadAll(dir.Path);
    }

    /// <summary>A <see cref="ContentScope"/> on the copy: its data, and its faction files for <see cref="ContentScope.ReadDataFile"/>.</summary>
    public static ContentScope Scope(string[]? shadow = null, Action<TestDataDir>? also = null)
    {
        DataLoadResult r = Load(shadow, also, out Dictionary<string, string> files);
        Assert.True(r.Ok, "the Shadow-shaped copy does not load:\n" + string.Join("\n", r.Errors));
        return new ContentScope { CopyData = r.Data!, Files = files };
    }

    /// <summary>Writes the fourth faction into <paramref name="dir"/> (see the type's summary).</summary>
    public static void AddTo(TestDataDir dir, string[]? shadow = null)
    {
        string[] page = shadow ?? PageTables.FactionLines(Faction);
        string[] docs03 = PageTables.Lines(ShadowSummonPage.Docs03);
        string folder = dir.FullPath("factions/" + Faction);
        if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        Directory.CreateDirectory(folder);
        foreach (string file in new[] { "faction.json", "units.json", "buildings.json", "techs.json", "ai.json" })
            File.Copy(dir.FullPath($"factions/{Model}/{file}"), Path.Combine(folder, file));

        // Slot -> the page's id and name, for units and buildings; the Malazan id of each slot -> the page's id.
        (string[] uh, List<string[]> units) = PageTables.NamedTable(page, "Units", "shadow.md");
        (string[] bh, List<string[]> buildings) = PageTables.NamedTable(page, "Buildings", "shadow.md");
        var unitBySlot = units.ToDictionary(r => SlotId(r[Array.IndexOf(uh, "Slot")]), r => r);
        var buildingBySlot = buildings.ToDictionary(r => SlotId(r[Array.IndexOf(bh, "Slot")]), r => r);
        var buildingIdByName = buildings.ToDictionary(r => r[Array.IndexOf(bh, "Name")], r => r[Array.IndexOf(bh, "Id")], StringComparer.Ordinal);
        var rename = new Dictionary<string, string>(StringComparer.Ordinal);
        JsonArray modelUnits = Root(dir, $"factions/{Model}/units.json")["units"]!.AsArray();
        foreach (JsonNode? u in modelUnits) rename[(string)u!["id"]!] = unitBySlot[(string)u["slot"]!][Array.IndexOf(uh, "Id")];
        foreach (JsonNode? b in Root(dir, $"factions/{Model}/buildings.json")["buildings"]!.AsArray())
            rename[(string)b!["id"]!] = buildingBySlot[(string)b["slot"]!][Array.IndexOf(bh, "Id")];
        foreach (JsonNode? t in Root(dir, $"factions/{Model}/techs.json")["techs"]!.AsArray()) rename[(string)t!["id"]!] = Tech;

        string[] shipped = { "faction.json", "units.json", "buildings.json", "techs.json", "ai.json" };
        foreach (string file in shipped) dir.EditJson($"factions/{Faction}/{file}", root => Rename(root, rename));

        dir.EditJson($"factions/{Faction}/faction.json", root =>
        {
            root["id"] = Faction;
            (root["displayName"], root["description"]) = Words(ShadowStepPagePinTests.OwnerReview(page, Faction));
            root["bonus"] = new JsonObject { ["displayName"] = "Children of Shadow", ["description"] = OwnerReviewBonus(page) };
            root["forestStealth"] = new JsonObject { ["status"] = "stealthed", ["delay"] = 3, ["exceptSlots"] = new JsonArray("siege") };
        });
        dir.EditJson($"factions/{Faction}/units.json", root =>
        {
            JsonArray list = root["units"]!.AsArray();
            foreach (JsonObject u in list.Select(n => n!.AsObject()))
            {
                string[] row = unitBySlot[(string)u["slot"]!];
                u["displayName"] = row[Array.IndexOf(uh, "Unit")];
                u["description"] = ShadowStepPagePinTests.OwnerReview(page, (string)u["id"]!).Description;
                u["trainedAt"] = buildingIdByName[row[Array.IndexOf(uh, "Trained at")]];
                u.Remove("abilities");
                if ((string)u["id"]! == Sorcerer) u["abilities"] = new JsonArray(ShadowStepPagePinTests.ShippedId, ShadowSummonPage.SummonId);
            }
            list.Add(ShadowSummonPage.WraithRow(page, docs03));
        });
        dir.EditJson($"factions/{Faction}/buildings.json", root =>
        {
            foreach (JsonObject b in root["buildings"]!.AsArray().Select(n => n!.AsObject()))
            {
                string[] row = buildingBySlot[(string)b["slot"]!];
                b["displayName"] = row[Array.IndexOf(bh, "Name")];
                b["description"] = ShadowStepPagePinTests.OwnerReview(page, (string)b["id"]!).Description;
            }
        });
        dir.EditJson($"factions/{Faction}/techs.json", root =>
        {
            JsonObject t = root["techs"]!.AsArray().Single()!.AsObject();
            (t["displayName"], t["description"]) = Words(ShadowStepPagePinTests.OwnerReview(page, Tech));
            t["effects"] = new JsonArray(); // the grant is Summon Wraiths' requires (G7), not a tech stat
        });
        JsonObject step = ShadowStepPagePinTests.CopyEntry(page);
        step["id"] = ShadowStepPagePinTests.ShippedId;
        File.WriteAllText(Path.Combine(folder, "abilities.json"),
            new JsonObject { ["abilities"] = new JsonArray(step, ShadowSummonPage.SummonEntry(page)) }.ToJsonString());
        dir.EditJson("common/factions.json", root =>
        {
            JsonArray order = root["order"]!.AsArray();
            if (!order.Any(x => (string?)x == Faction)) order.Add(Faction);
        });
    }

    private static (JsonNode, JsonNode) Words((string Name, string Description) w) => (JsonValue.Create(w.Name), JsonValue.Create(w.Description));

    /// <summary>The Owner review row "`faction.json` bonus"'s description.</summary>
    private static string OwnerReviewBonus(string[] page)
    {
        int h = PageTables.HeadingStartingWith(page, "## Owner review");
        string[] row = PageTables.FirstTableRows(page, h, stripBackticks: true).Single(r => r[0].Replace("`", "") == "faction.json bonus");
        return row[3];
    }

    private static JsonObject Root(TestDataDir dir, string rel) => JsonNode.Parse(File.ReadAllText(dir.FullPath(rel)))!.AsObject();

    /// <summary>"Town Hall" -> "town_hall": a page's Slot cell as the file's slot id.</summary>
    private static string SlotId(string cell) => cell.Replace(' ', '_').ToLowerInvariant();

    /// <summary>Every string value of <paramref name="node"/> that is a key of <paramref name="map"/> becomes its value.</summary>
    private static void Rename(JsonNode node, Dictionary<string, string> map)
    {
        switch (node)
        {
            case JsonObject o:
                // Keys too: an ai.json composition's "units" is an object keyed by unit id.
                foreach (string key in o.Select(kv => kv.Key).ToArray())
                {
                    JsonNode? v = o[key];
                    if (v is JsonValue s && s.TryGetValue(out string? text) && map.TryGetValue(text, out string? to)) o[key] = to;
                    else if (v != null) Rename(v, map);
                    if (!map.TryGetValue(key, out string? newKey)) continue;
                    JsonNode? moved = o[key];
                    o.Remove(key);
                    o[newKey] = moved;
                }
                break;
            case JsonArray a:
                for (int i = 0; i < a.Count; i++)
                {
                    JsonNode? v = a[i];
                    if (v is JsonValue s && s.TryGetValue(out string? text) && map.TryGetValue(text, out string? to)) a[i] = to;
                    else if (v != null) Rename(v, map);
                }
                break;
        }
    }
}
