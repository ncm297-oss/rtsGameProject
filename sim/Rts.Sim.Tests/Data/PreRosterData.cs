using Rts.Sim.Data;

namespace Rts.Sim.Tests;

/// <summary>
/// M6-S18 item E (rule 90; docs/01 2026-11-30 (b) (3)): the shipped data cut to the factions that carry none of M8's hooks,
/// for the rows that say "the shipped data has none" (no stealth source, no limit, no teleport, no summoned row, no ability
/// requirement, no first-shot or pack bonus) and the differential rows ("without the field the hash / the save is what
/// <c>main</c> writes"). It keeps the leading factions of <c>common/factions.json</c>'s order up to the first one that carries
/// a hook (<see cref="CarriesAHook"/>), through <see cref="TestDataDir.CutToFirstFactions"/>: appended factions move no id
/// (M7-3 / M7-3b), so its ids, content hash and save bytes are those of the data before the Shadow roster, whether or not the
/// shipped data carries the roster. Until the roster lands it is the shipped data itself (<see cref="TestSim.Data"/>).
/// </summary>
internal static class PreRosterData
{
    private static readonly Lazy<int> s_count = new(() => FactionsBeforeTheHooks(TestSim.Data));
    private static readonly Lazy<GameData> s_data = new(() => Count == TestSim.Data.Factions.Length ? TestSim.Data : DataWith(_ => { }));

    /// <summary>How many of the shipped factions, in order, come before the first that carries an M8 hook.</summary>
    internal static int Count => s_count.Value;

    /// <summary>Whether the shipped data is the pre-roster data itself (no faction carries a hook).</summary>
    internal static bool IsTheShippedData => Count == TestSim.Data.Factions.Length;

    /// <summary>The pre-roster data, loaded (cached; the shipped data's own object while no faction carries a hook).</summary>
    internal static GameData Data => s_data.Value;

    /// <summary>The ids of the pre-roster factions, in order.</summary>
    internal static IReadOnlyList<string> Factions => TestSim.ShippedFactions.Take(Count).ToList();

    /// <summary>A temp copy of the shipped data cut to the pre-roster factions (deleted on dispose).</summary>
    internal static TestDataDir Copy()
    {
        TestDataDir dir = TestDataDir.CopyOfShipped();
        dir.CutToFirstFactions(Count);
        return dir;
    }

    /// <summary>The pre-roster copy edited by <paramref name="edit"/>, loaded (fails the test on a load error).</summary>
    internal static GameData DataWith(Action<TestDataDir> edit)
    {
        using TestDataDir dir = Copy();
        edit(dir);
        DataLoadResult r = DataLoader.LoadAll(dir.Path);
        Assert.True(r.Data != null, string.Join("; ", r.Errors));
        return r.Data!;
    }

    /// <summary><see cref="CombatScenes.Flat"/> on the pre-roster data: a sim on a flat map whose data carries none of M8's hooks.</summary>
    internal static Simulation Flat(int size = 48, int units = 64, int players = 2, ulong seed = 1) =>
        new(TestSim.Config(Seed: seed, PlayerCount: players, UnitCapacity: units, CommandCapacity: 8 * units + 32) with { Data = Data }, LocalMovementTests.Flat(size));

    /// <summary>The leading factions of <paramref name="data"/> before the first that <see cref="CarriesAHook"/>.</summary>
    internal static int FactionsBeforeTheHooks(GameData data)
    {
        int f = 0;
        while (f < data.Factions.Length && !CarriesAHook(data, f)) f++;
        return f;
    }

    /// <summary>
    /// Whether faction <paramref name="f"/> of <paramref name="data"/> carries one of M8's hooks: the forest stealth (M8-1), a unit
    /// with the stand-still stealth (M8-2), a first-shot bonus or a pack passive (M8-3), a limit (M8-4), a teleport (M8-5), a
    /// summoned row or an ability requirement (M8-6).
    /// </summary>
    internal static bool CarriesAHook(GameData data, int f)
    {
        if (data.Factions[f].HasForestStealth) return true;
        foreach (UnitDef u in data.Units)
            if (u.Faction == f && (u.HasStillStealth || u.Attack.FromStealthBonus > 0f || u.NearbyPassive >= 0 || u.MaxAlive > 0 || u.IsSummonedSlot)) return true;
        foreach (AbilityDef a in data.Abilities)
        {
            if (a.Faction != f) continue;
            if (a.HasRequirement) return true;
            foreach (AbilityEffect e in a.Effects)
                if (e.Kind == AbilityEffectKind.Teleport) return true;
        }
        return false;
    }
}
