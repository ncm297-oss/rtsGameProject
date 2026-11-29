using System.Diagnostics;
using System.Numerics;
using Rts.Sim.Abilities;
using Rts.Sim.Ai;
using Rts.Sim.Data;
using Rts.Sim.Entities;
using Xunit.Abstractions;
using static Rts.Sim.Tests.TeleportScenes;

namespace Rts.Sim.Tests;

/// <summary>
/// M8-6 criterion 9: no allocation on the new per-tick and per-think paths, and what they cost. Allocation rows (default
/// loop): a computer player's thinks with the spawn-only summon rule (cast, then on cooldown, with enemies in sight) and with
/// an unmet requirement read every think, 0 bytes over 2,000 ticks after a warm-up; the cast door with a requirement
/// (<see cref="AbilitySystem.CanUse"/> / <see cref="World.IsAbilityUnlocked"/>); a teleport resolve with 500 shots in flight
/// (half at carried units), and the ticks that fly and land them. Cost rows (<c>Perf</c>, measured and reported, no
/// threshold): a think on the summon rule, and a tick and a teleport resolve with 500 shots in flight.
/// </summary>
[Collection(SerialCollection.Name)]
public class M86CostTests
{
    private readonly ITestOutputHelper _out;

    public M86CostTests(ITestOutputHelper output) => _out = output;

    private static readonly Vector2[] Pair = { new(10f, -0.5f), new(10f, 0.5f), new(11f, 0f) };

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnAiThink_OnTheSummonRule_AndAnUnmetRequirement_AllocatesNothing(bool locked)
    {
        GameData d = locked ? SummonCastAiTests.Locked : SummonCastAiTests.Open;
        Simulation sim = SummonCastAiTests.Staged(d, AiDifficulty.Hard, Pair);
        for (int t = 0; t < 200; t++) sim.Tick();
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int t = 0; t < 2_000; t++) sim.Tick();
        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        AiPlayer ai = sim.AiOf(0)!;
        _out.WriteLine($"{(locked ? "locked" : "open")}: {bytes} bytes over 2,000 ticks; casts sent {ai.Board.CastsSent}");
        Assert.True(locked ? ai.Board.CastsSent == 0 : ai.Board.CastsSent > 0);
        Assert.Equal(0, bytes);
    }

    [Fact]
    public void TheCastDoor_WithARequirement_AllocatesNothing()
    {
        GameData d = SummonedSlotScenes.Data;
        var sim = new Simulation(new SimConfig(1, 2, 16, 64) { Data = d }, LocalMovementTests.Flat(48));
        int heavy = d.FindUnit(SummonedSlotScenes.HeavyKey);
        EntityHandle h = CombatScenes.Place(sim, 0, heavy, CombatScenes.At(sim, 10, 10));
        int slot = Slot(d, heavy, SummonedSlotScenes.LockedTower), ability = d.FindAbility(SummonedSlotScenes.LockedTower);
        World w = sim.World;
        Vector2 p = CombatScenes.At(sim, 10, 10);
        bool any = false;
        AllocationProbe.AssertZero(() =>
        {
            for (int k = 0; k < 1000; k++) any |= AbilitySystem.CanUse(w, h.Index, slot, p) | w.IsAbilityUnlocked(0, ability);
        }, _out);
        Assert.False(any);
    }

    /// <summary>500 aimed shots in flight on a flat map, half at units round a Mage (carried by its Shadow-step), half at units far off; returns the scene.</summary>
    private static (Simulation Sim, EntityHandle Mage, Vector2[] Start) FiveHundredShots()
    {
        GameData d = TeleportScenes.Data;
        Simulation sim = TestSim.Explored(new Simulation(new SimConfig(1, 2, 64, 544) { Data = d, Combat = true, ProjectileCapacity = 512 }, LocalMovementTests.Flat(64)));
        UnitStore u = sim.World.Units;
        Vector2 c = CombatScenes.At(sim, 20, 20), far = CombatScenes.At(sim, 44, 44);
        EntityHandle mage = CombatScenes.Place(sim, 0, Mage(d), c);
        var near = new List<EntityHandle> { mage };
        var away = new List<EntityHandle>();
        for (int k = 0; k < 12; k++)
        {
            near.Add(CombatScenes.Place(sim, 0, Infantry(d), c + new Vector2(-1.5f + k % 4, -1.5f + k / 4)));
            away.Add(CombatScenes.Place(sim, 0, Infantry(d), far + new Vector2(-1.5f + k % 4, -1.5f + k / 4)));
        }
        for (int i = 0; i < u.Capacity; i++) if (u.Alive[i]) u.Hold[i] = true;
        sim.World.Spatial.Rebuild(u);
        return (sim, mage, (Vector2[])u.Position.Clone());
    }

    private static void Fill(Simulation sim, int count)
    {
        GameData d = TeleportScenes.Data;
        World w = sim.World;
        UnitStore u = w.Units;
        ProjectileDef bolt = d.Projectiles[d.FindProjectile("bolt")];
        int bow = d.FindUnit("malazan_crossbowman");
        int n = 0;
        for (int round = 0; n < count; round++)
            for (int i = 0; i < u.Capacity && n < count; i++)
            {
                if (!u.Alive[i]) continue;
                Vector2 to = u.Position[i], from = to + new Vector2(0f, -(10f + round % 5));
                if (!w.Projectiles.TrySpawn(from, to, bolt.SpeedPerTick, bolt.Id, 1, bow, default, new EntityHandle(i, u.Generation[i]), false)) return;
                n++;
            }
    }

    private static void Reset(Simulation sim, Vector2[] start)
    {
        World w = sim.World;
        UnitStore u = w.Units;
        ProjectileStore p = w.Projectiles;
        for (int k = 0; k < p.Capacity; k++) if (p.Alive[k]) p.Free(k);
        for (int i = 0; i < u.Capacity; i++)
        {
            if (!u.Alive[i]) continue;
            u.Position[i] = start[i];
            u.PrevPosition[i] = start[i];
        }
        w.Spatial.Rebuild(u);
        Fill(sim, 500);
    }

    [Fact]
    public void ATeleportResolve_With500ShotsInFlight_AndTheTicksAfter_AllocateNothing()
    {
        (Simulation sim, EntityHandle mage, Vector2[] start) = FiveHundredShots();
        // The store sized to hold them.
        Assert.True(sim.World.Projectiles.Capacity >= 500, $"projectile store {sim.World.Projectiles.Capacity}");
        AbilityDef step = TeleportScenes.Data.Abilities[TeleportScenes.Data.FindAbility(Step)];
        Vector2 point = CombatScenes.At(sim, 20, 30);
        AllocationProbe.AssertZero(() => TeleportSystem.Teleport(sim.World, mage.Index, step, point), _out, () => Reset(sim, start));
        int lost = 0;
        ProjectileStore p = sim.World.Projectiles;
        for (int k = 0; k < p.Capacity; k++) if (p.Alive[k] && p.Victim[k].Generation == Combat.ProjectileSystem.LostVictimGeneration) lost++;
        _out.WriteLine($"{p.Count} shots in flight, {lost} lost their victim");
        Assert.True(lost > 100 && lost < p.Count);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int t = 0; t < 20; t++) sim.Tick();
        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(0, bytes);
    }

    [Fact]
    [Trait("Category", "Perf")]
    public void ATeleportResolve_AndATick_With500ShotsInFlight_Cost_Reported()
    {
        (Simulation sim, EntityHandle mage, Vector2[] start) = FiveHundredShots();
        AbilityDef step = TeleportScenes.Data.Abilities[TeleportScenes.Data.FindAbility(Step)];
        Vector2 point = CombatScenes.At(sim, 20, 30);
        const int runs = 200;
        var resolve = new double[runs];
        var tick = new double[runs];
        double freq = Stopwatch.Frequency;
        for (int k = 0; k < runs + 20; k++)
        {
            Reset(sim, start);
            long t0 = Stopwatch.GetTimestamp();
            TeleportSystem.Teleport(sim.World, mage.Index, step, point);
            long t1 = Stopwatch.GetTimestamp();
            sim.Tick();
            long t2 = Stopwatch.GetTimestamp();
            if (k < 20) continue;
            resolve[k - 20] = (t1 - t0) * 1e6 / freq;
            tick[k - 20] = (t2 - t1) * 1e6 / freq;
        }
        Array.Sort(resolve);
        Array.Sort(tick);
        _out.WriteLine($"with 500 shots in flight: a 13-unit teleport resolve median {resolve[runs / 2]:F1} us (worst {resolve[^1]:F1}); the tick after it median {tick[runs / 2]:F1} us (worst {tick[^1]:F1})");
        Assert.True(resolve[runs / 2] > 0);
    }

    [Fact]
    [Trait("Category", "Perf")]
    public void AnAiThink_OnTheSummonRule_Cost_Reported()
    {
        Simulation sim = SummonCastAiTests.Staged(SummonCastAiTests.Open, AiDifficulty.Hard, Pair);
        AiPlayer ai = sim.AiOf(0)!;
        for (int t = 0; t < 200; t++) sim.Tick();
        var thinks = new List<double>();
        double freq = Stopwatch.Frequency;
        for (int t = 0; t < 4_000; t++)
        {
            bool thinking = sim.TickNumber % ai.ThinkTicks == 0;
            long t0 = Stopwatch.GetTimestamp();
            sim.Tick();
            if (thinking) thinks.Add((Stopwatch.GetTimestamp() - t0) * 1e6 / freq);
        }
        thinks.Sort();
        _out.WriteLine($"{thinks.Count} think ticks (the whole tick, the think in it): median {thinks[thinks.Count / 2]:F1} us, worst {thinks[^1]:F1} us; casts sent {ai.Board.CastsSent}");
        Assert.True(ai.Board.CastsSent > 0);
    }
}
