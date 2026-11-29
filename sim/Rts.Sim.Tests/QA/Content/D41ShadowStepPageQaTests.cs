using System.Globalization;
using System.Numerics;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Rts.Sim.Commands;
using Rts.Sim.Data;
using Rts.Sim.Entities;
using Rts.Sim.Tests.Content;

namespace Rts.Sim.Tests.QA.Content;

/// <summary>
/// QA (D41): shadow.md's Shadow-step read independently of <see cref="ShadowStepPagePinTests"/>' parser and then played: the
/// page's bullet is parsed with a plain field-by-field reader, loaded on a copy of the shipped data, and cast in a sim, so the
/// "Shadow-step as built" claims (caster goes, own infantry and workers go, siege stays, an enemy stays, formation kept) are
/// held to what the sim does with the page's own numbers, not the test teleport's.
/// </summary>
public class D41ShadowStepPageQaTests
{
    private const string Id = "zz_qa_d41_shadow_step";

    /// <summary>The "- **Shadow-step:**" bullet in "## Abilities", continuation lines joined.</summary>
    private static string Bullet()
    {
        string[] lines = PageTables.FactionLines("shadow");
        int h = Array.FindIndex(lines, l => l.TrimEnd() == "## Abilities");
        Assert.True(h >= 0, "shadow.md has no '## Abilities'");
        int i = Array.FindIndex(lines, h, l => l.StartsWith("- **Shadow-step:**", StringComparison.Ordinal));
        Assert.True(i > h, "no Shadow-step bullet");
        var sb = new System.Text.StringBuilder(lines[i]);
        for (int j = i + 1; j < lines.Length && lines[j].StartsWith("  ", StringComparison.Ordinal); j++) sb.Append(' ').Append(lines[j].Trim());
        return sb.ToString();
    }

    private static string Str(string bullet, string key)
    {
        Match m = Regex.Match(bullet, $"`{key}` `([a-zA-Z_]+)`");
        Assert.True(m.Success, $"no `{key}` string field");
        return m.Groups[1].Value;
    }

    private static double Num(string bullet, string key)
    {
        Match m = Regex.Match(bullet, $"`{key}` (\\d+(?:\\.\\d+)?)\\b");
        Assert.True(m.Success, $"no `{key}` number field");
        return double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
    }

    /// <summary>The page's entry as JSON, read field by field (the description from the Owner review row).</summary>
    private static JsonObject Entry()
    {
        string b = Bullet();
        Match eff = Regex.Match(b, @"one effect `(\{.*?\})`");
        Assert.True(eff.Success, "no one-effect JSON");
        Match auto = Regex.Match(b, @"`autocast` (true|false)");
        Assert.True(auto.Success, "no `autocast`");
        string[] row = PageTables.FactionLines("shadow").Single(l => l.StartsWith("| `abilities.json` | `shadow_step` |", StringComparison.Ordinal))
            .Split('|').Select(c => c.Trim()).ToArray();
        return new JsonObject
        {
            ["id"] = Id, ["displayName"] = row[3], ["description"] = row[4],
            ["kind"] = Str(b, "kind"), ["range"] = Num(b, "range"), ["radius"] = Num(b, "radius"),
            ["castTime"] = Num(b, "castTime"), ["cooldown"] = Num(b, "cooldown"), ["affects"] = Str(b, "affects"),
            ["autocast"] = auto.Groups[1].Value == "true", ["effects"] = new JsonArray(JsonNode.Parse(eff.Groups[1].Value)),
        };
    }

    private static GameData PageData()
    {
        JsonObject entry = Entry();
        using TestDataDir dir = TestDataDir.CopyOfShipped();
        dir.EditJson("factions/malazan/abilities.json", root => root["abilities"]!.AsArray().Add(entry));
        TeleportScenes.Append(dir, "malazan", "malazan_cadre_mage", Id);
        DataLoadResult r = DataLoader.LoadAll(dir.Path);
        Assert.True(r.Ok, "the page's Shadow-step does not load:\n" + string.Join("\n", r.Errors));
        return r.Data!;
    }

    /// <summary>The page's description is one or two sentences of at most 144 characters, docs/03's word for word.</summary>
    [Fact]
    public void ThePagesDescription_IsDocs03s_AndWithinTheTextLimit()
    {
        string desc = (string)Entry()["description"]!;
        Assert.Equal("Moves the caster and own soldiers within 4 m to a point up to 12 m away in an instant, keeping their formation. Siege stays behind.", desc);
        Assert.True(desc.Length <= 144, $"{desc.Length} characters");
        Assert.Equal("Shadow-step", (string)Entry()["displayName"]!);
    }

    /// <summary>
    /// The page's ability, cast in a sim: the caster lands on the point; own infantry and a worker inside 4 m keep their
    /// offsets; an own Catapult inside 4 m and an enemy inside 4 m stay; an own unit at 4.5 m stays.
    /// </summary>
    [Fact]
    public void ThePagesShadowStep_Played_DoesWhatThePageSays()
    {
        GameData d = PageData();
        var sim = TestSim.Explored(new Simulation(new SimConfig(1, 2, 64, 544) { Data = d, Combat = false }, LocalMovementTests.Flat(48)));
        UnitStore u = sim.World.Units;
        Vector2 c = CombatScenes.At(sim, 16, 16);
        EntityHandle mage = CombatScenes.Place(sim, 0, d.FindUnit("malazan_cadre_mage"), c);
        EntityHandle inf = CombatScenes.Place(sim, 0, d.FindUnit("malazan_heavy_infantry"), c + new Vector2(2f, 0f));
        EntityHandle worker = CombatScenes.Place(sim, 0, d.FindUnit("malazan_laborer"), c + new Vector2(-2f, 1f));
        EntityHandle siege = CombatScenes.Place(sim, 0, d.FindUnit("malazan_catapult"), c + new Vector2(0f, 2.5f));
        EntityHandle far = CombatScenes.Place(sim, 0, d.FindUnit("malazan_heavy_infantry"), c + new Vector2(4.5f, 0f));
        EntityHandle enemy = CombatScenes.Place(sim, 1, d.FindUnit("teblor_warrior"), c + new Vector2(-1.5f, -1.5f));
        sim.Tick();
        Vector2 infOff = u.Position[inf.Index] - c, workOff = u.Position[worker.Index] - c;
        Vector2 siegeAt = u.Position[siege.Index], farAt = u.Position[far.Index], enemyAt = u.Position[enemy.Index];
        int slot = TeleportScenes.Slot(d, u.TypeId[mage.Index], Id);
        Vector2 point = c + new Vector2(11f, 0f);
        sim.Enqueue(Command.UseAbility(0, mage, slot, point));
        AbilityScenes.TickOf(sim, mage, resolved: true);
        Assert.Equal(point, u.Position[mage.Index]);
        Assert.True(Vector2.Distance(u.Position[inf.Index] - point, infOff) <= 0.0001f, "infantry did not go");
        Assert.True(Vector2.Distance(u.Position[worker.Index] - point, workOff) <= 0.0001f, "worker did not go");
        Assert.Equal(siegeAt, u.Position[siege.Index]);
        Assert.Equal(farAt, u.Position[far.Index]);
        Assert.Equal(enemyAt, u.Position[enemy.Index]);
        int ab = d.FindAbility(Id);
        Assert.Equal(40 * SimConstants.TicksPerSecond, d.Abilities[ab].CooldownTicks);
    }

    /// <summary>No line anywhere on the page still calls the teleport refused, planned or unsupported, in any wording.</summary>
    [Fact]
    public void NoLine_StillSaysTeleportIsRefusedPlannedOrUnsupported()
    {
        var rx = new Regex(@"refus|planned|not supported|PlannedAbility", RegexOptions.IgnoreCase);
        string[] lines = PageTables.FactionLines("shadow");
        string[] bad = lines.Select((l, i) => (l, i))
            .Where(x => Regex.IsMatch(x.l, "teleport|Shadow-step|G5", RegexOptions.IgnoreCase) && rx.IsMatch(x.l))
            // "Before M8-5 `teleport` was a planned effect kind the loader turned away": past tense, allowed.
            .Where(x => !x.l.Contains("Before M8-5", StringComparison.Ordinal))
            .Select(x => $"line {x.i + 1}: {x.l}").ToArray();
        Assert.True(bad.Length == 0, string.Join("\n", bad));
    }
}
