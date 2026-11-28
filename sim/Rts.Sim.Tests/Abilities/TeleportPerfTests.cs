using System.Diagnostics;
using System.Numerics;
using Rts.Sim.Abilities;
using Rts.Sim.Data;
using Rts.Sim.Entities;
using Xunit.Abstractions;
using static Rts.Sim.Tests.TeleportScenes;

namespace Rts.Sim.Tests;

/// <summary>
/// M8-5 criterion 10: the resolve of a teleport allocates nothing (40 units, some snapping off the map's edge), and what a
/// 200-unit teleport costs (measured and reported; no threshold).
/// </summary>
[Collection(SerialCollection.Name)]
public class TeleportPerfTests
{
    private static GameData D => TeleportScenes.Data;
    private readonly ITestOutputHelper _out;

    public TeleportPerfTests(ITestOutputHelper output) => _out = output;

    /// <summary>
    /// A caster of type <paramref name="casterType"/> and <paramref name="n"/> Heavy Infantry on a 1 m grid round it (nearest
    /// first, at least √<paramref name="minD2"/> m off it so nobody overlaps the caster, at most <paramref name="within"/> m) on
    /// a flat 64-cell map, settled; returns the caster and every unit's start.
    /// </summary>
    private static (Simulation Sim, EntityHandle Caster, Vector2[] Start) Crowd(int casterType, int n, float within, int minD2)
    {
        Simulation sim = Flat(size: 64, units: n + 16);
        UnitStore u = sim.World.Units;
        Vector2 home = CombatScenes.At(sim, 32, 32);
        EntityHandle caster = CombatScenes.Place(sim, 0, casterType, home);
        int r = (int)within;
        var spots = new List<Vector2>();
        for (int y = -r; y <= r; y++)
            for (int x = -r; x <= r; x++)
                if (x * x + y * y >= minD2 && x * x + y * y <= within * within) spots.Add(new Vector2(x, y));
        spots = spots.OrderBy(v => v.LengthSquared()).ThenBy(v => v.Y).ThenBy(v => v.X).ToList();
        Assert.True(spots.Count >= n, $"only {spots.Count} spots");
        foreach (Vector2 o in spots.Take(n)) CombatScenes.Place(sim, 0, Infantry(D), home + o);
        for (int t = 0; t < 3; t++) sim.Tick();
        return (sim, caster, (Vector2[])u.Position.Clone());
    }

    /// <summary>Puts every unit back where <paramref name="start"/> has it and the hash with them (unmeasured, between runs).</summary>
    private static void Restore(World w, Vector2[] start)
    {
        UnitStore u = w.Units;
        for (int i = 0; i < u.Capacity; i++)
        {
            if (!u.Alive[i]) continue;
            u.Position[i] = start[i];
            u.PrevPosition[i] = start[i];
        }
        w.Spatial.Rebuild(u);
    }

    /// <summary>A 40-unit teleport whose formation hangs off the map's edge (so the snap runs, and some units stay) allocates nothing.</summary>
    [Fact]
    public void ATeleportResolve_Of40Units_SomeSnapping_AllocatesNothing()
    {
        (Simulation sim, EntityHandle caster, Vector2[] start) = Crowd(Mage(D), 40, 4f, 1);
        World w = sim.World;
        UnitStore u = w.Units;
        AbilityDef all = D.Abilities[D.FindAbility(All)];
        Vector2 edge = CombatScenes.At(sim, 1, 30); // the first open column: the formation's west half is off the map
        int c = caster.Index;
        Action resolve = () => TeleportSystem.Teleport(w, c, all, edge);
        Action setup = () => Restore(w, start);
        AllocationProbe.AssertZero(resolve, _out, setup);
        int moved = 0, onCentre = 0;
        for (int i = 0; i < u.Capacity; i++)
        {
            if (!u.Alive[i]) continue;
            if (u.Position[i] != start[i]) moved++;
            if (w.NavGrid.WorldToCell(u.Position[i], out int x, out int y) && w.NavGrid.CellCenter(x, y) == u.Position[i] && i != c) onCentre++;
        }
        _out.WriteLine($"{moved} of 41 moved, {onCentre} set on a cell centre (snapped)");
        Assert.Equal(edge, u.Position[c]);
        Assert.True(moved >= 30 && onCentre > 0, $"{moved} moved, {onCentre} snapped: not the snap row");
    }

    /// <summary>
    /// What a 200-unit teleport costs (the wide test teleport, 16 m): open ground (every unit lands exactly) and against the
    /// map's corner (many snap, some stay). Measured and reported; no threshold (the brief: measure and report).
    /// </summary>
    [Fact]
    [Trait("Category", "Perf")]
    public void ATeleportOf200Units_Cost_Reported()
    {
        (Simulation sim, EntityHandle caster, Vector2[] start) = Crowd(Catapult(D), 200, 12f, 4);
        World w = sim.World;
        AbilityDef wide = D.Abilities[D.FindAbility(Wide)];
        int c = caster.Index;
        foreach ((string name, Vector2 point) in new[] { ("open ground", CombatScenes.At(sim, 32, 50)), ("the corner", CombatScenes.At(sim, 2, 2)) })
        {
            const int runs = 200;
            var samples = new double[runs];
            long freq = Stopwatch.Frequency;
            for (int k = 0; k < runs + 20; k++)
            {
                Restore(w, start);
                long t0 = Stopwatch.GetTimestamp();
                TeleportSystem.Teleport(w, c, wide, point);
                double us = (Stopwatch.GetTimestamp() - t0) * 1_000_000.0 / freq;
                if (k >= 20) samples[k - 20] = us; // the first 20 warm up
            }
            int moved = 0;
            for (int i = 0; i < w.Units.Capacity; i++)
                if (w.Units.Alive[i] && w.Units.Position[i] != start[i]) moved++;
            Array.Sort(samples);
            _out.WriteLine($"200-unit teleport to {name}: median {samples[runs / 2]:F1} us, mean {samples.Average():F1} us, worst {samples[^1]:F1} us; {moved} of 201 moved");
            Assert.True(moved > 0);
        }
    }
}
