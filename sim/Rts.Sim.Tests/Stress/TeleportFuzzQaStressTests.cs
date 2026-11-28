using System.Numerics;
using Rts.Sim.Abilities;
using Rts.Sim.Data;
using Rts.Sim.Determinism;
using Rts.Sim.Entities;
using Rts.Sim.Map;
using Rts.Sim.Save;
using Xunit.Abstractions;

namespace Rts.Sim.Tests.Stress;

/// <summary>
/// QA, M8-5 (session 2026-11-28-0327): the teleport's snap and bookkeeping under a seeded fuzz with a full oracle. On the
/// three shipped maps (one base packed with Billets each) and generated maps, each cast: a fresh group of 1-60 own units of
/// the three radius classes (0.4, 0.75, 0.9) round a caster, foreign units mixed in, a freed slot; a cast point drawn from
/// the map's edges and corners (some off the map), blocked cells (cliffs, buildings, trees, mines, the border), other units'
/// centres, the caster's own place (0 m) and open ground. <see cref="TeleportSystem.Teleport"/> is called as phase 6 calls
/// it. After each cast, against an oracle written plainly from docs/03 "Implementation (M8-5)": exactly the carried set
/// moved (the caster first; nothing when the caster can't be placed); a unit whose wanted point stands lands exactly on
/// it, every other on <see cref="TeleportScenes.OracleSnap"/>'s cell given the cells already handed out this cast, or stays;
/// no NaN; every moved unit on the map, on a standable cell with a standable neighbour, <c>PrevPosition == Position</c>; no
/// two snapped units in one cell; the spatial hash a fresh rebuild's.
/// </summary>
public class TeleportFuzzQaStressTests
{
    private readonly ITestOutputHelper _out;

    public TeleportFuzzQaStressTests(ITestOutputHelper output) => _out = output;

    private static GameData D => TeleportScenes.Data;

    /// <summary>The default-loop slice: 600 casts on each shipped map and on one generated map.</summary>
    [Theory]
    [InlineData("pale_hills", 600)]
    [InlineData("vathar_crossing", 600)]
    [InlineData("raraku", 600)]
    [InlineData(null, 600)]
    public void Fuzz_Quick(string? map, int casts) => Run(map, 11UL, casts);

    /// <summary>The full fuzz: 5,000 casts on each shipped map and 5,000 over five generated maps (20,000 casts).</summary>
    [Trait("Category", "Stress")]
    [Theory]
    [InlineData("pale_hills", 5000, 1UL)]
    [InlineData("vathar_crossing", 5000, 2UL)]
    [InlineData("raraku", 5000, 3UL)]
    [InlineData(null, 1000, 4UL)]
    [InlineData(null, 1000, 5UL)]
    [InlineData(null, 1000, 6UL)]
    [InlineData(null, 1000, 7UL)]
    [InlineData(null, 1000, 8UL)]
    public void Fuzz_Full(string? map, int casts, ulong seed) => Run(map, seed, casts);

    private static int Players(string? map) => map == null ? 3 : Math.Min(3, D.Maps[D.FindMap(map)].Players);

    private static Simulation NewSim(string? map, ulong seed)
    {
        if (map == null) return new Simulation(new SimConfig(seed, 3, 256, 1024) { Data = D });
        int s = D.Maps[D.FindMap(map)].Size;
        return new Simulation(new SimConfig(seed, Players(map), 256, 1024) { Data = D, MapId = map, Map = MapGenParams.Default with { Width = s, Height = s } });
    }

    /// <summary>Packs Billets round the first start (and a few elsewhere), so cast points land inside a crowded base.</summary>
    private static int PackBase(World w, ref SimRng rng)
    {
        NavGrid g = w.NavGrid;
        int billet = D.FindBuilding("malazan_billet");
        int placed = 0;
        int start = g.StartLocations[0].Cell, sx = start % g.Width, sy = start / g.Width;
        for (int dy = -12; dy <= 12; dy += 2)
            for (int dx = -12; dx <= 12; dx += 3)
            {
                int x = sx + dx, y = sy + dy;
                if (!g.InBounds(x, y) || (Math.Abs(dx) <= 3 && Math.Abs(dy) <= 3)) continue;
                if (w.Buildings.Spawn(0, billet, y * g.Width + x, out _)) placed++;
            }
        for (int k = 0; k < 60; k++)
            if (w.Buildings.Spawn(1, billet, rng.NextInt(0, g.Width * g.Height), out _)) placed++;
        return placed;
    }

    private void Run(string? map, ulong seed, int casts)
    {
        Simulation sim = NewSim(map, seed);
        World w = sim.World;
        UnitStore u = w.Units;
        NavGrid g = w.NavGrid;
        var rng = new SimRng(seed, 8505);
        int billets = PackBase(w, ref rng);
        var open = new List<int>();
        var blocked = new List<int>();
        for (int c = 0; c < g.Width * g.Height; c++)
            (g.IsPassable(c % g.Width, c / g.Width) ? open : blocked).Add(c);
        int[] types = { TeleportScenes.Infantry(D), TeleportScenes.Warrior(D), TeleportScenes.Catapult(D), TeleportScenes.Laborer(D) };
        var casters = new (int Type, string Key)[]
        {
            (TeleportScenes.Catapult(D), TeleportScenes.Wide), (TeleportScenes.Catapult(D), TeleportScenes.Step),
            (TeleportScenes.Mage(D), TeleportScenes.Step), (TeleportScenes.Mage(D), TeleportScenes.All),
            (TeleportScenes.Shaman(D), TeleportScenes.Teblor),
        };
        float side = g.Width * MapConstants.CellSize;
        var live = new List<EntityHandle>();
        var given = new HashSet<int>();
        int moved = 0, snapped = 0, stayed = 0, unplaced = 0, exact = 0;
        var kinds = new int[7];
        for (int n = 0; n < casts; n++)
        {
            foreach (EntityHandle h in live) if (u.IsAlive(h)) u.Free(h);
            live.Clear();
            (int casterType, string key) = casters[rng.NextInt(0, casters.Length)];
            AbilityDef a = D.Abilities[D.FindAbility(key)];
            int players = Players(map);
            int owner = rng.NextInt(0, players);
            int home = open[rng.NextInt(0, open.Count)];
            Vector2 from = g.CellCenter(home % g.Width, home / g.Width) + new Vector2(rng.NextInt(-90, 91) / 100f, rng.NextInt(-90, 91) / 100f);
            Assert.True(u.TrySpawn(owner, casterType, D.Units[casterType], from, out EntityHandle caster));
            live.Add(caster);
            int group = rng.NextInt(1, 61);
            for (int k = 0; k < group; k++)
            {
                // Mostly inside the radius, some just past it; every spot on a standable cell (as units stand).
                float reach = a.Radius * (rng.NextInt(0, 115) / 100f);
                float ang = rng.NextInt(0, 6283) / 1000f;
                Vector2 at = from + reach * new Vector2(SimMath.Cos(ang), SimMath.Sin(ang));
                if (!TeleportScenes.Standable(w, at)) continue;
                int t = types[rng.NextInt(0, types.Length)];
                int who = rng.NextInt(0, 10) < 8 ? owner : (owner + 1 + rng.NextInt(0, players - 1)) % players;
                if (!u.TrySpawn(who, t, D.Units[t], at, out EntityHandle h)) break;
                live.Add(h);
            }
            if (live.Count > 2 && rng.NextInt(0, 4) == 0)
            {
                // A freed slot inside the group (a unit that died).
                int k = rng.NextInt(1, live.Count);
                u.Free(live[k]);
                live.RemoveAt(k);
            }
            int kind = rng.NextInt(0, 7);
            kinds[kind]++;
            Vector2 point = kind switch
            {
                0 => new Vector2(rng.NextInt(0, 2) * side + rng.NextInt(-150, 151) / 100f, rng.NextInt(0, 2) * side + rng.NextInt(-150, 151) / 100f), // corners
                1 => rng.NextInt(0, 2) == 0
                    ? new Vector2(rng.NextInt(0, 2) * side + rng.NextInt(-200, 201) / 100f, rng.NextInt(0, (int)side * 100) / 100f)
                    : new Vector2(rng.NextInt(0, (int)side * 100) / 100f, rng.NextInt(0, 2) * side + rng.NextInt(-200, 201) / 100f), // edges
                2 or 3 => Cell(g, blocked[rng.NextInt(0, blocked.Count)], ref rng), // cliffs, buildings, trees, mines, the border
                4 => u.Position[live[rng.NextInt(0, live.Count)].Index], // onto a unit (the caster: 0 m)
                5 => u.Position[caster.Index], // 0 m away
                _ => Cell(g, open[rng.NextInt(0, open.Count)], ref rng),
            };
            w.Spatial.Rebuild(u);

            // The oracle: who goes and where, written plainly.
            var before = new Vector2[u.Capacity];
            for (int i = 0; i < u.Capacity; i++) before[i] = u.Position[i];
            var expect = (Vector2[])before.Clone();
            var expectSnap = new bool[u.Capacity];
            given.Clear();
            int ci = caster.Index;
            bool casterPlaced = Place(w, point, given, out Vector2 casterTo, out bool casterSnap);
            if (casterPlaced)
            {
                expect[ci] = casterTo;
                expectSnap[ci] = casterSnap;
                for (int j = 0; j < u.Capacity; j++)
                {
                    if (j == ci || !u.Alive[j] || u.Owner[j] != owner) continue;
                    if (Vector2.DistanceSquared(before[j], from) > a.Radius * a.Radius) continue;
                    if ((a.Effects[0].ExceptSlots & (1 << (int)D.Units[u.TypeId[j]].Slot)) != 0) continue;
                    if (Place(w, point + (before[j] - from), given, out Vector2 to, out bool snap))
                    {
                        expect[j] = to;
                        expectSnap[j] = snap;
                    }
                    else stayed++;
                }
            }
            else unplaced++;

            TeleportSystem.Teleport(w, ci, a, point);

            var snapCells = new HashSet<int>();
            for (int i = 0; i < u.Capacity; i++)
            {
                if (!u.Alive[i]) continue;
                Vector2 p = u.Position[i];
                Assert.True(float.IsFinite(p.X) && float.IsFinite(p.Y), $"{map}/{seed} cast {n}: unit {i} at {p}");
                Assert.True(expect[i] == p, $"{map}/{seed} cast {n} ({key}, kind {kind}, point {point}): unit {i} at {p}, the oracle says {expect[i]} (from {before[i]})");
                if (p == before[i]) continue;
                moved++;
                Assert.Equal(p, u.PrevPosition[i]);
                Assert.True(g.WorldToCell(p, out int x, out int y) && g.IsPassable(x, y), $"{map}/{seed} cast {n}: unit {i} on a cell it can't stand on");
                Assert.True(AnyStandableNeighbour(g, x, y), $"{map}/{seed} cast {n}: unit {i} on cell ({x}, {y}) with no standable neighbour");
                if (expectSnap[i])
                {
                    snapped++;
                    Assert.True(snapCells.Add(y * g.Width + x), $"{map}/{seed} cast {n}: two snapped units on cell ({x}, {y})");
                }
                else exact++;
            }
            byte[] kept = HashBytes(w);
            w.Spatial.Rebuild(u);
            Assert.True(kept.AsSpan().SequenceEqual(HashBytes(w)), $"{map}/{seed} cast {n}: the spatial hash differs from a fresh rebuild");
        }
        _out.WriteLine($"{map ?? "generated"} seed {seed}: {casts} casts on {g.Width} cells ({billets} Billets); moved {moved} (exact {exact}, snapped {snapped}), "
            + $"left behind {stayed}, casters unplaced {unplaced}; point kinds {string.Join("/", kinds)}");
    }

    private static Vector2 Cell(NavGrid g, int c, ref SimRng rng) =>
        g.CellCenter(c % g.Width, c / g.Width) + new Vector2(rng.NextInt(-99, 100) / 100f, rng.NextInt(-99, 100) / 100f);

    /// <summary>The oracle's placement: exactly on a standable wanted point; else the oracle snap (handed-out cells excluded), marking it; else none.</summary>
    private static bool Place(World w, Vector2 wanted, HashSet<int> given, out Vector2 to, out bool snap)
    {
        snap = false;
        if (TeleportScenes.Standable(w, wanted))
        {
            to = wanted;
            return true;
        }
        int cell = TeleportScenes.OracleSnap(w, wanted, given);
        if (cell < 0)
        {
            to = default;
            return false;
        }
        given.Add(cell);
        snap = true;
        to = w.NavGrid.CellCenter(cell % w.NavGrid.Width, cell / w.NavGrid.Width);
        return true;
    }

    private static bool AnyStandableNeighbour(NavGrid g, int x, int y)
    {
        for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
                if ((dx != 0 || dy != 0) && g.IsPassable(x + dx, y + dy)) return true;
        return false;
    }

    private static byte[] HashBytes(World w)
    {
        var sw = new SaveWriter();
        w.Spatial.WriteTo(sw);
        return sw.Raw();
    }
}
