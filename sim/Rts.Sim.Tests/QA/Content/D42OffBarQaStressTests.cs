using System.Collections.Concurrent;
using Rts.Sim.Ai;
using Rts.Sim.Data;
using Rts.Sim.Tests.Content;
using Xunit.Abstractions;

namespace Rts.Sim.Tests.QA.Content;

/// <summary>
/// QA D42 (session 2026-11-28-2357, focus 1 and 3), a measurement through QA's own loop: each difficulty's 64 seats (D38's
/// row: four maps, seeds 1-8, the Teblor against the Malazan on seat 0 and the Whirlwind on seat 1, the same difficulty on
/// both seats, to 15:00) played twice, on the shipped file (D42's lists) and on the diff base's lists (the D37 fixtures put
/// back, <see cref="D42QaTests.BaseData"/>). For both it counts the bar's seven figures and must equal teblor.md's D42 table
/// (the plan's row, and its "D40's row" column for the base); and it prints what the bar does not count, seat for seat on
/// the same seats: the first wave, the army's gold + wood worth at 10:00 and 15:00, Gatherers at 15:00, units trained,
/// units lost and units killed by 15:00, and the opponent's defeat. <c>D42QA_DIFFS</c> narrows a run.
/// </summary>
[Trait("Category", "Stress")]
public class D42OffBarQaStressTests(ITestOutputHelper output)
{
    private sealed record Seat(bool Shipped, AiDifficulty Diff, string Map, string Opp, ulong Seed, int[] Fig, int Wave, int Army10, int Army15, int Workers15,
        int Trained, int Lost, int Kills, bool OppFell, int Gathered);

    private static int Worth(World w, GameData d, int p)
    {
        int a = 0;
        for (int s = 0; s < w.Units.Capacity; s++)
            if (w.Units.Alive[s] && w.Units.Owner[s] == p && !d.Units[w.Units.TypeId[s]].IsWorker) a += d.Units[w.Units.TypeId[s]].UnitWorth;
        return a;
    }

    private static Seat PlayOne(bool shipped, GameData data, AiDifficulty x, string map, string opp, ulong seed)
    {
        int teblor = data.FindFaction("teblor");
        bool first = opp == "malazan";
        var mine = new PlayerSeat(teblor, SeatController.Ai, x);
        var theirs = new PlayerSeat(data.FindFaction(opp), SeatController.Ai, x);
        PlayerSeat[] seats = first ? new[] { mine, theirs } : new[] { theirs, mine };
        int me = first ? 0 : 1, them = 1 - me;
        Simulation sim = map == "generated"
            ? AiScenes.Generated(seats, seed, false, out _, data: data)
            : AiScenes.Generated(seats, seed, false, out _, data: data, configure: c => c with { MapId = map, Map = c.Map with { Width = data.Maps[data.FindMap(map)].Size, Height = data.Maps[data.FindMap(map)].Size } });
        AiPlayer ai = sim.AiOf(me)!;
        if (!ai.Steps.SequenceEqual(data.Ai[teblor].Openings[0].BuildOrderFor(x))) throw new InvalidOperationException($"{x} seat does not play its list");
        int shaman = data.FindUnit("teblor_shaman"), breaker = data.FindUnit("teblor_breaker"), rider = data.FindUnit("teblor_destrier_rider"), dog = data.FindUnit("teblor_war_dog");
        int longhouse = data.FindBuilding("teblor_longhouse");
        bool fell = false, two = false, sh = false, br = false, ri = false, dg = false;
        int wave = -1, army10 = 0;
        World w = sim.World;
        while (sim.TickNumber < 18_000)
        {
            sim.Tick();
            fell |= w.IsDefeated(me);
            if (wave < 0 && ai.Board.WavesStarted > 0) wave = sim.TickNumber;
            if (sim.TickNumber == 12_000) army10 = Worth(w, data, me);
            if (sim.TickNumber % SimConstants.TicksPerSecond != 0) continue;
            for (int s = 0; s < w.Units.Capacity; s++)
            {
                if (!w.Units.Alive[s] || w.Units.Owner[s] != me) continue;
                int t = w.Units.TypeId[s];
                sh |= t == shaman; br |= t == breaker; ri |= t == rider; dg |= t == dog;
            }
            int halls = 0;
            for (int s = 0; s < w.Buildings.Capacity; s++)
                if (w.Buildings.Alive[s] && w.Buildings.Owner[s] == me && !w.Buildings.UnderConstruction[s] && w.Buildings.TypeId[s] == longhouse) halls++;
            two |= halls >= 2;
        }
        int workers = 0;
        for (int s = 0; s < w.Units.Capacity; s++)
            if (w.Units.Alive[s] && w.Units.Owner[s] == me && data.Units[w.Units.TypeId[s]].IsWorker) workers++;
        bool anointed = w.TechResearchedTick(me, data.FindTech("teblor_blood_oil_anointing")) >= 0;
        int[] fig = { fell ? 1 : 0, two ? 1 : 0, sh ? 1 : 0, br ? 1 : 0, ri ? 1 : 0, dg ? 1 : 0, anointed ? 1 : 0 };
        return new Seat(shipped, x, map, opp, seed, fig, wave, army10, Worth(w, data, me), workers, w.UnitsTrained[me], w.UnitLosses[me], w.UnitKills[me],
            w.IsDefeated(them), w.GatheredGold[me] + w.GatheredWood[me]);
    }

    /// <summary>teblor.md's D42 table: the plan's row (cell 3) and D40's row (cell 4) for <paramref name="x"/>.</summary>
    private static (string Plan, string D40) PageRows(AiDifficulty x)
    {
        string[] lines = PageTables.FactionLines("teblor");
        int h = PageTables.HeadingStartingWith(lines, "## The unit mix, third search (BUG-1960, BUG-1961, BUG-1962, D42");
        Assert.True(h >= 0);
        List<string> table = PageTables.TablesInSection(lines, h).First();
        string[] row = table.Skip(2).Select(r => PageTables.Cells(r)).Single(c => c[0] == x.ToString());
        return (row[3], row[4]);
    }

    private static string Sec(double tick) => $"{(int)tick / 20 / 60}:{(int)tick / 20 % 60:00}";

    [Fact]
    public void QA_ShippedAgainstBase_SameSeats_BarAndOffBar_Report()
    {
        string? only = Environment.GetEnvironmentVariable("D42QA_DIFFS");
        AiDifficulty[] diffs = only is { Length: > 0 } ? only.Split(',').Select(Enum.Parse<AiDifficulty>).ToArray() : Enum.GetValues<AiDifficulty>();
        GameData shippedData = TestSim.Data, baseData = D42QaTests.BaseData;
        output.WriteLine($"shipped {shippedData.ContentHash():X16}, base copy {baseData.ContentHash():X16}");
        string[] maps = { "generated", "raraku", "pale_hills", "vathar_crossing" };
        var jobs = new List<(bool S, AiDifficulty X, string M, string O, ulong Seed)>();
        foreach (bool s in new[] { true, false })
            foreach (AiDifficulty x in diffs)
                foreach (string m in maps)
                    foreach (string o in new[] { "malazan", "whirlwind" })
                        for (ulong seed = 1; seed <= 8; seed++) jobs.Add((s, x, m, o, seed));
        var seats = new Seat[jobs.Count];
        var errors = new ConcurrentQueue<string>();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        Parallel.For(0, jobs.Count, new ParallelOptions { MaxDegreeOfParallelism = 6 }, i =>
        {
            var j = jobs[i];
            try { seats[i] = PlayOne(j.S, j.S ? shippedData : baseData, j.X, j.M, j.O, j.Seed); }
            catch (Exception e) { errors.Enqueue($"{j.S} {j.X} {j.M} {j.O} {j.Seed}: {e.Message}"); }
        });
        Assert.True(errors.IsEmpty, string.Join("\n", errors));
        output.WriteLine($"QA D42: {jobs.Count} matches in {clock.Elapsed.TotalSeconds:0} s");
        var differ = new List<string>();
        output.WriteLine("| difficulty | list | 7 figures | Gatherers 15:00 | army 10:00 | army 15:00 | first wave (seats) | trained | lost | kills | opponent destroyed | gathered |");
        foreach (AiDifficulty x in diffs)
        {
            var (planRow, d40Row) = PageRows(x);
            foreach (bool s in new[] { false, true })
            {
                var g = seats.Where(r => r.Diff == x && r.Shipped == s).ToList();
                Assert.Equal(64, g.Count);
                string row = string.Join(" / ", Enumerable.Range(0, 7).Select(k => g.Sum(r => r.Fig[k])));
                string want = s ? planRow : d40Row;
                var waved = g.Where(r => r.Wave >= 0).ToList();
                output.WriteLine($"| {x} | {(s ? "shipped" : "base")} | {row} (page {want}) | {g.Sum(r => r.Workers15)} | {g.Sum(r => r.Army10):#,0} | {g.Sum(r => r.Army15):#,0} | "
                    + $"{(waved.Count > 0 ? Sec(waved.Average(r => r.Wave)) : "none")} ({waved.Count}) | {g.Sum(r => r.Trained)} | {g.Sum(r => r.Lost)} | {g.Sum(r => r.Kills)} | {g.Count(r => r.OppFell)} | {g.Sum(r => r.Gathered):#,0} |");
                if (row != want) differ.Add($"{x} {(s ? "shipped" : "base")}: QA {row}, page {want}");
            }
            // Seat for seat on the same seats.
            var pairs = seats.Where(r => r.Diff == x && r.Shipped).Select(n => (New: n, Old: seats.Single(o => !o.Shipped && o.Diff == x && o.Map == n.Map && o.Opp == n.Opp && o.Seed == n.Seed))).ToList();
            int armyDown = pairs.Count(p => p.New.Army15 < p.Old.Army15), armyUp = pairs.Count(p => p.New.Army15 > p.Old.Army15);
            int halved = pairs.Count(p => p.Old.Army15 > 0 && p.New.Army15 * 2 < p.Old.Army15);
            int zeroArmy = pairs.Count(p => p.New.Army15 == 0), zeroArmyOld = pairs.Count(p => p.Old.Army15 == 0);
            int waveLater = pairs.Count(p => p.Old.Wave >= 0 && (p.New.Wave < 0 || p.New.Wave > p.Old.Wave)), waveSooner = pairs.Count(p => p.New.Wave >= 0 && (p.Old.Wave < 0 || p.New.Wave < p.Old.Wave));
            int workersDown = pairs.Count(p => p.New.Workers15 < p.Old.Workers15);
            output.WriteLine($"  {x} seat for seat: army 15:00 lower in {armyDown}, higher in {armyUp}, under half in {halved}; no army at 15:00 {zeroArmy} (base {zeroArmyOld}); "
                + $"first wave later or lost {waveLater}, sooner or gained {waveSooner}; Gatherers fewer in {workersDown}");
            foreach (string m in maps)
            {
                var pm = pairs.Where(p => p.New.Map == m).ToList();
                output.WriteLine($"    {m}: army 15:00 {pm.Sum(p => p.Old.Army15):#,0} -> {pm.Sum(p => p.New.Army15):#,0}; army 10:00 {pm.Sum(p => p.Old.Army10):#,0} -> {pm.Sum(p => p.New.Army10):#,0}; "
                    + $"lost {pm.Sum(p => p.Old.Lost)} -> {pm.Sum(p => p.New.Lost)}; kills {pm.Sum(p => p.Old.Kills)} -> {pm.Sum(p => p.New.Kills)}; defeated {pm.Sum(p => p.Old.Fig[0])} -> {pm.Sum(p => p.New.Fig[0])}");
            }
        }
        Assert.True(differ.Count == 0, string.Join("; ", differ));
    }
}
