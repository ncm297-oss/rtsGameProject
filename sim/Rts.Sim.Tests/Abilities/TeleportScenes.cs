using System.Numerics;
using System.Text.Json.Nodes;
using Rts.Sim.Abilities;
using Rts.Sim.Data;
using Rts.Sim.Entities;
using Rts.Sim.Map;

namespace Rts.Sim.Tests;

/// <summary>
/// M8-5 test data and helpers: the <c>teleport</c> effect on test-only abilities (no shipped file changes). Shadow-step's
/// numbers (docs/factions/shadow.md "Abilities": range 12, radius 4, cast 1.0 s, cooldown 40 s) on <c>zz_test_teleport</c>.
/// <list type="bullet">
/// <item>Malazan Cadre Mage: <c>telas_fire</c>, then <c>zz_test_teleport</c> (siege excepted), <c>zz_test_teleport_all</c>
/// (nothing excepted), <c>zz_test_teleport_quick</c> (siege excepted, 4 s cooldown: the match rows).</item>
/// <item>Malazan Catapult (radius 0.9, slot siege): <c>zz_test_teleport</c> (its own slot excepted: the caster still goes),
/// <c>zz_test_teleport_wide</c> (radius 16, range 30, nothing excepted: the cost rows).</item>
/// <item>Teblor Shaman (radius 0.75): its shipped abilities, then <c>zz_test_teleport_teblor</c> (nothing excepted).</item>
/// </list>
/// Rule 58: the units' lists are read from the copy and appended to, and tests find an ability's slot by its id
/// (<see cref="Slot"/>), never by a fixed index.
/// </summary>
internal static class TeleportScenes
{
    internal const string Step = "zz_test_teleport";
    internal const string All = "zz_test_teleport_all";
    internal const string Quick = "zz_test_teleport_quick";
    internal const string Wide = "zz_test_teleport_wide";
    internal const string Teblor = "zz_test_teleport_teblor";

    /// <summary>The shipped data plus the test teleports (see the type's summary).</summary>
    internal static GameData Data => s_data.Value;

    private static readonly Lazy<GameData> s_data = new(() => DataWith(null));

    /// <summary>The shipped data plus the test teleports, then <paramref name="also"/>'s edits.</summary>
    internal static GameData DataWith(Action<TestDataDir>? also) => AiScenes.DataWith(dir =>
    {
        AddTo(dir);
        also?.Invoke(dir);
    });

    /// <summary>A teleport ability as JSON (Shadow-step's shape: targetGround, own_units, one teleport effect).</summary>
    internal static JsonObject Ability(string id, double range, double radius, double castTime, double cooldown, params string[] except)
    {
        var effect = new JsonObject { ["kind"] = "teleport" };
        if (except.Length > 0)
        {
            var slots = new JsonArray();
            foreach (string s in except) slots.Add(s);
            effect["exceptSlots"] = slots;
        }
        return new JsonObject
        {
            ["id"] = id, ["displayName"] = "Test Teleport", ["description"] = "Test only.", ["kind"] = "targetGround",
            ["range"] = range, ["radius"] = radius, ["castTime"] = castTime, ["cooldown"] = cooldown, ["affects"] = "own_units",
            ["autocast"] = false, ["effects"] = new JsonArray(effect),
        };
    }

    /// <summary>Adds the test teleports to a data copy and appends them to the three units' lists (see the type's summary).</summary>
    internal static void AddTo(TestDataDir dir)
    {
        dir.EditJson("factions/malazan/abilities.json", root =>
        {
            JsonArray list = root["abilities"]!.AsArray();
            list.Add(Ability(Step, 12, 4, 1.0, 40, "siege"));
            list.Add(Ability(All, 12, 4, 1.0, 40));
            list.Add(Ability(Quick, 12, 4, 1.0, 4, "siege"));
            list.Add(Ability(Wide, 30, 16, 1.0, 40));
        });
        dir.EditJson("factions/teblor/abilities.json", root => root["abilities"]!.AsArray().Add(Ability(Teblor, 12, 4, 1.0, 40)));
        Append(dir, "malazan", "malazan_cadre_mage", Step, All, Quick);
        Append(dir, "malazan", "malazan_catapult", Step, Wide);
        Append(dir, "teblor", "teblor_shaman", Teblor);
    }

    /// <summary>Appends <paramref name="ids"/> to unit <paramref name="unit"/>'s <c>abilities</c> list as the copy has it (absent: empty).</summary>
    internal static void Append(TestDataDir dir, string faction, string unit, params string[] ids)
    {
        dir.EditJson($"factions/{faction}/units.json", root =>
        {
            JsonObject u = root["units"]!.AsArray().Select(n => n!.AsObject()).Single(x => (string)x["id"]! == unit);
            JsonArray list = u["abilities"] as JsonArray ?? new JsonArray();
            if (u["abilities"] == null) u["abilities"] = list;
            foreach (string id in ids) list.Add(id);
        });
    }

    /// <summary>Unit type <paramref name="type"/>'s slot for ability <paramref name="key"/> (looked up by id).</summary>
    internal static int Slot(GameData d, int type, string key)
    {
        int id = d.FindAbility(key);
        Assert.True(id >= 0, key);
        int slot = d.Units[type].Abilities.IndexOf(id);
        Assert.True(slot >= 0, $"{d.Units[type].Key} lacks {key}");
        return slot;
    }

    internal static int Mage(GameData d) => d.FindUnit("malazan_cadre_mage");
    internal static int Catapult(GameData d) => d.FindUnit("malazan_catapult");
    internal static int Shaman(GameData d) => d.FindUnit("teblor_shaman");
    internal static int Infantry(GameData d) => d.FindUnit("malazan_heavy_infantry");
    internal static int Warrior(GameData d) => d.FindUnit("teblor_warrior");
    internal static int Laborer(GameData d) => d.FindUnit("malazan_laborer");

    /// <summary>A flat <paramref name="size"/>-cell sim on <paramref name="data"/> (combat off by default), explored for every player.</summary>
    internal static Simulation Flat(GameData? data = null, int size = 48, int units = 128, int players = 2, bool combat = false) =>
        TestSim.Explored(new Simulation(new SimConfig(1, players, units, 8 * units + 32) { Data = data ?? Data, Combat = combat }, LocalMovementTests.Flat(size)));

    /// <summary>A sim on <paramref name="map"/> with <see cref="Data"/> (combat off), explored.</summary>
    internal static Simulation On(Heightmap map, int units = 128, int players = 2, bool combat = false) =>
        TestSim.Explored(new Simulation(new SimConfig(1, players, units, 8 * units + 32) { Data = Data, Combat = combat }, map));

    /// <summary>Whether <paramref name="p"/> lies on the map on a standable (passable) cell.</summary>
    internal static bool Standable(World w, Vector2 p) => w.NavGrid.WorldToCell(p, out int x, out int y) && w.NavGrid.IsPassable(x, y);

    /// <summary>
    /// The oracle of the snap order, written plainly: every passable cell within <see cref="TeleportSystem.SearchRings"/>
    /// Chebyshev rings of <paramref name="wanted"/>'s cell (ring 0 excluded) and not in <paramref name="given"/>, sorted by
    /// ring, then by the squared distance from its centre to the point, then by cell index; the first, or -1.
    /// </summary>
    internal static int OracleSnap(World w, Vector2 wanted, ICollection<int> given)
    {
        NavGrid g = w.NavGrid;
        int wx = (int)MathF.Floor(wanted.X / MapConstants.CellSize), wy = (int)MathF.Floor(wanted.Y / MapConstants.CellSize);
        var cells = new List<(int Ring, float D2, int Cell)>();
        for (int y = wy - TeleportSystem.SearchRings; y <= wy + TeleportSystem.SearchRings; y++)
            for (int x = wx - TeleportSystem.SearchRings; x <= wx + TeleportSystem.SearchRings; x++)
            {
                int ring = Math.Max(Math.Abs(x - wx), Math.Abs(y - wy));
                if (ring == 0 || !g.IsPassable(x, y) || given.Contains(y * g.Width + x)) continue;
                cells.Add((ring, Vector2.DistanceSquared(wanted, g.CellCenter(x, y)), y * g.Width + x));
            }
        if (cells.Count == 0) return -1;
        return cells.OrderBy(c => c.Ring).ThenBy(c => c.D2).ThenBy(c => c.Cell).First().Cell;
    }
}
