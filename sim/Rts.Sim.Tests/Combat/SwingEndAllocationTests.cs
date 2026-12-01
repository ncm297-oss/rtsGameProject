using System.Numerics;
using Rts.Sim.Combat;
using Rts.Sim.Entities;
using Xunit.Abstractions;

namespace Rts.Sim.Tests;

/// <summary>
/// M6-S18 criterion 6, the allocation row: 2,000 units fighting (a 1,000 v 1,000 mixed brawl: melee, crossbows, archers,
/// casters, Catapults) for 200 ticks allocate 0 bytes while swings end in every way (the values are written where the combat
/// code already is; nothing scans or allocates for them).
/// </summary>
[Collection(SerialCollection.Name)]
public class SwingEndAllocationTests(ITestOutputHelper output)
{
    [Fact]
    public void TwoThousandUnitsFighting_200Ticks_AllocateNothing_WhileSwingsEnd()
    {
        Simulation sim = CombatScenes.Flat(size: 128, units: 2000);
        CombatScenes.MixedBrawl(sim, 1000, new Vector2(128f, 128f), gap: 6f);
        World w = sim.World;
        UnitStore u = w.Units;
        CombatScenes.RunUntil(sim, () => w.Kills[0] + w.Kills[1] >= 4, 2000);
        var before = new SwingEnd[u.Capacity];
        var written = new int[4];
        Action ticks = () =>
        {
            for (int t = 0; t < 200; t++)
            {
                Array.Copy(u.LastSwing, before, before.Length);
                sim.Tick();
                for (int i = 0; i < u.Capacity; i++)
                    if (u.LastSwing[i] != before[i]) written[(int)u.LastSwing[i]]++;
            }
        };
        AllocationProbe.AssertZero(ticks, output);
        output.WriteLine($"values written in the measured ticks (none / given up / released nothing / released): {string.Join(" / ", written)}; {u.Count} alive");
        Assert.True(written[(int)SwingEnd.Released] > 0, "no swing released in the measured ticks");
        Assert.True(written[(int)SwingEnd.GivenUp] + written[(int)SwingEnd.ReleasedNothing] > 0, "no swing ended without a release");
    }
}
