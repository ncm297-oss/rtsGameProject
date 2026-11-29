using System.Numerics;
using Rts.Sim.Abilities;
using Rts.Sim.Combat;
using Rts.Sim.Data;
using Rts.Sim.Determinism;
using Rts.Sim.Entities;
using Rts.Sim.Map;
using Rts.Sim.Save;
using Xunit.Abstractions;

namespace Rts.Sim.Tests;

/// <summary>
/// M8-6's invariant fuzz: summons of the summoned-slot Wraith, teleports and shots in flight mixed at a full unit store, with
/// seeded random operations: a summon resolved round a random own Mage (<see cref="SummonSystem.Summon"/>, as phase 6 calls
/// it; a full store drops the rest), a teleport of a random Mage to a random point (<see cref="TeleportSystem.Teleport"/>),
/// a burst of aimed shots and lobs at random live units with 1-12 ticks of flight, a random unit freed, or a tick (combat
/// on: shots land, summons expire). After every operation: no exception; the unit count, the summoned count and the free
/// list agree with the slots; the projectile count with its slots; after a summon or a teleport the spatial hash is a
/// fresh rebuild's; and after a teleport, against an oracle: every aimed shot at a unit that moved lost its victim (never
/// alive again), every other shot (a unit left where it stood, a lob, a shot at a building) kept its victim.
/// </summary>
public class M86FuzzTests
{
    private readonly ITestOutputHelper _out;

    public M86FuzzTests(ITestOutputHelper output) => _out = output;

    private static readonly Lazy<GameData> s_data = new(() => SummonedSlotScenes.DataWith(dir =>
    {
        TeleportScenes.AddTo(dir);
        // The fuzz calls the resolves with the defs; the list only has to load (at most four).
        dir.SetUnitField("malazan", SummonedSlotScenes.MageKey, "abilities",
            $"[\"{SummonedSlotScenes.SummonWraiths}\", \"{TeleportScenes.Step}\", \"{TeleportScenes.All}\"]");
    }));

    private static GameData D => s_data.Value;

    /// <summary>The default-loop slice: three seeds, 1,500 operations each.</summary>
    [Theory]
    [InlineData(1UL)]
    [InlineData(2UL)]
    [InlineData(3UL)]
    public void Fuzz_Quick(ulong seed) => Run(seed, 1500);

    /// <summary>The longer fuzz: ten seeds, 10,000 operations each.</summary>
    [Trait("Category", "Stress")]
    [Theory]
    [InlineData(11UL)]
    [InlineData(12UL)]
    [InlineData(13UL)]
    [InlineData(14UL)]
    [InlineData(15UL)]
    [InlineData(16UL)]
    [InlineData(17UL)]
    [InlineData(18UL)]
    [InlineData(19UL)]
    [InlineData(20UL)]
    public void Fuzz_Full(ulong seed) => Run(seed, 10_000);

    private void Run(ulong seed, int operations)
    {
        const int Capacity = 96;
        var sim = new Simulation(new SimConfig(seed, 2, Capacity, 1024) { Data = D, Combat = true, ProjectileCapacity = 256 }, LocalMovementTests.Flat(48));
        TestSim.Explored(sim);
        World w = sim.World;
        UnitStore u = w.Units;
        ProjectileStore p = w.Projectiles;
        NavGrid g = w.NavGrid;
        var rng = new SimRng(seed, 8606);
        int mage = SummonedSlotScenes.Mage(D);
        int[] types = { mage, D.FindUnit("malazan_heavy_infantry"), D.FindUnit("malazan_crossbowman"), D.FindUnit("malazan_catapult"), D.FindUnit("whirlwind_raider") };
        AbilityDef wraiths = D.Abilities[D.FindAbility(SummonedSlotScenes.SummonWraiths)];
        AbilityDef[] teleports = { D.Abilities[D.FindAbility(TeleportScenes.Step)], D.Abilities[D.FindAbility(TeleportScenes.All)], D.Abilities[D.FindAbility(TeleportScenes.Wide)] };
        int[] shots = { D.FindProjectile("bolt"), D.FindProjectile("magic_bolt"), D.FindProjectile("catapult_stone") };
        float side = g.Width * MapConstants.CellSize;
        Vector2 Anywhere() => g.CellCenter(rng.NextInt(1, g.Width - 1), rng.NextInt(1, g.Height - 1));
        // Fill the store to its last few slots: a mixed crowd round the middle, two players.
        while (u.FreeCount > 4)
        {
            int t = types[rng.NextInt(0, types.Length)];
            Vector2 at = new Vector2(side / 2, side / 2) + new Vector2(rng.NextInt(-2000, 2001) / 100f, rng.NextInt(-2000, 2001) / 100f);
            Assert.True(u.TrySpawn(rng.NextInt(0, 2), t, D.Units[t], at, out _));
        }
        w.Spatial.Rebuild(u);
        int summons = 0, teleportsDone = 0, lost = 0, kept = 0, fired = 0, ticks = 0, wraithsMade = 0;
        int wraith = SummonedSlotScenes.WraithType(D);
        for (int n = 0; n < operations; n++)
        {
            int op = rng.NextInt(0, 10);
            string at = $"seed {seed} op {n} (kind {op})";
            if (op <= 1)
            {
                int caster = RandomLive(u, ref rng, mage);
                if (caster >= 0)
                {
                    int before = u.Count;
                    SummonSystem.Summon(w, u.Owner[caster], wraiths, u.Position[caster]);
                    wraithsMade += u.Count - before;
                    summons++;
                    AssertSpatialFresh(w, at);
                }
            }
            else if (op <= 3)
            {
                int caster = RandomLive(u, ref rng, mage);
                if (caster >= 0)
                {
                    Vector2[] wasAt = u.Position.ToArray();
                    bool[] wasAlive = u.Alive.ToArray();
                    EntityHandle[] victims = p.Victim.ToArray();
                    Vector2 point = rng.NextInt(0, 5) == 0 ? new Vector2(rng.NextInt(-300, (int)side * 100 + 300) / 100f, rng.NextInt(-300, (int)side * 100 + 300) / 100f) : Anywhere();
                    TeleportSystem.Teleport(w, caster, teleports[rng.NextInt(0, teleports.Length)], point);
                    teleportsDone++;
                    for (int k = 0; k < p.Capacity; k++)
                    {
                        if (!p.Alive[k]) continue;
                        EntityHandle v = victims[k];
                        bool aimedAtUnit = !p.VictimIsBuilding[k] && D.Projectiles[p.ProjectileTypeId[k]].Kind == ProjectileKind.Aimed;
                        bool movedVictim = aimedAtUnit && wasAlive[v.Index] && u.Generation[v.Index] == v.Generation && u.Position[v.Index] != wasAt[v.Index];
                        if (movedVictim)
                        {
                            Assert.True(p.Victim[k] == new EntityHandle(v.Index, ProjectileSystem.LostVictimGeneration), $"{at}: shot {k} at a moved unit kept its victim");
                            Assert.False(u.IsAlive(p.Victim[k]));
                            lost++;
                        }
                        else
                        {
                            Assert.True(p.Victim[k] == v, $"{at}: shot {k} at a unit that did not move lost its victim");
                            kept++;
                        }
                    }
                    AssertSpatialFresh(w, at);
                }
            }
            else if (op <= 5)
            {
                for (int s = rng.NextInt(1, 30); s > 0; s--)
                {
                    int victim = RandomLive(u, ref rng, -1);
                    if (victim < 0) break;
                    ProjectileDef pd = D.Projectiles[shots[rng.NextInt(0, shots.Length)]];
                    int flight = rng.NextInt(1, 13);
                    Vector2 to = u.Position[victim];
                    float angle = rng.NextInt(0, 6283) / 1000f;
                    Vector2 from = to + (pd.SpeedPerTick * flight - 0.5f * pd.SpeedPerTick) * new Vector2(SimMath.Cos(angle), SimMath.Sin(angle));
                    int shooter = RandomLive(u, ref rng, -1);
                    int attackerType = pd.Kind == ProjectileKind.Lob ? D.FindUnit("malazan_catapult") : u.TypeId[shooter];
                    if (pd.Kind == ProjectileKind.Aimed && D.Units[attackerType].Attack.ProjectileTypeId < 0) attackerType = D.FindUnit("malazan_crossbowman");
                    if (p.TrySpawn(from, to, pd.SpeedPerTick, pd.Id, u.Owner[shooter], attackerType, new EntityHandle(shooter, u.Generation[shooter]),
                        new EntityHandle(victim, u.Generation[victim]), false)) fired++;
                }
            }
            else if (op == 6)
            {
                int victim = RandomLive(u, ref rng, -1);
                if (victim >= 0) u.Free(new EntityHandle(victim, u.Generation[victim]));
            }
            else
            {
                sim.Tick();
                ticks++;
                // Refill what died, so the store stays near full.
                while (u.FreeCount > 4)
                {
                    int t = types[rng.NextInt(0, types.Length)];
                    if (!u.TrySpawn(rng.NextInt(0, 2), t, D.Units[t], Anywhere(), out _)) break;
                }
                w.Spatial.Rebuild(u);
            }
            AssertCounts(w, at);
        }
        _out.WriteLine($"seed {seed}: {operations} operations, {summons} summons ({wraithsMade} Wraiths made), {teleportsDone} teleports, {fired} shots fired, "
            + $"{lost} shots lost to a teleport, {kept} kept through one, {ticks} ticks; store {u.Count} / {u.Capacity}");
        Assert.True(lost > 0 && kept > 0 && wraithsMade > 0, "the fuzz never exercised a lost shot, a kept shot and a made Wraith");
    }

    private static int RandomLive(UnitStore u, ref SimRng rng, int type)
    {
        for (int tries = 0; tries < 64; tries++)
        {
            int i = rng.NextInt(0, u.Capacity);
            if (u.Alive[i] && (type < 0 || u.TypeId[i] == type)) return i;
        }
        return -1;
    }

    private static void AssertCounts(World w, string at)
    {
        UnitStore u = w.Units;
        int alive = 0, summoned = 0;
        for (int i = 0; i < u.Capacity; i++)
        {
            if (!u.Alive[i]) continue;
            alive++;
            if (u.IsSummoned(i)) summoned++;
            Assert.False(float.IsNaN(u.Position[i].X) || float.IsNaN(u.Position[i].Y), $"{at}: NaN position");
        }
        Assert.True(alive == u.Count && alive + u.FreeCount == u.Capacity, $"{at}: {alive} alive, count {u.Count}, free {u.FreeCount}");
        Assert.True(summoned == u.SummonedUnits, $"{at}: {summoned} summoned alive, kept count {u.SummonedUnits}");
        ProjectileStore p = w.Projectiles;
        int shots = 0;
        for (int k = 0; k < p.Capacity; k++) if (p.Alive[k]) shots++;
        Assert.True(shots == p.Count, $"{at}: {shots} shots alive, count {p.Count}");
    }

    private static void AssertSpatialFresh(World w, string at)
    {
        byte[] kept = HashBytes(w);
        w.Spatial.Rebuild(w.Units);
        Assert.True(kept.AsSpan().SequenceEqual(HashBytes(w)), $"{at}: the spatial hash differs from a fresh rebuild");
    }

    private static byte[] HashBytes(World w)
    {
        var sw = new SaveWriter();
        w.Spatial.WriteTo(sw);
        return sw.Raw();
    }
}
