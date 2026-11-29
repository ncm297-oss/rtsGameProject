using System.Collections.Concurrent;
using Rts.Sim.Ai;
using Rts.Sim.Data;
using Rts.Sim.Tests.Content;
using Xunit.Abstractions;

namespace Rts.Sim.Tests.QA.Content;

/// <summary>
/// QA (D38 inspection, 2026-11-26-0717, focus 2): the 64-seat row of each difficulty re-measured on the shipped file by
/// QA's own loop, not the developer's (<c>D34TeblorStepOrderReportTests.Play</c> / <c>D38ShippedOrdersReportTests</c>).
/// It uses the same row (four maps, the Teblor against the Malazan on seat 0 and the Whirlwind on seat 1, the same difficulty
/// on both seats, seeds 1-8, to 15:00) and the same definitions: "fielded" means alive and owned at a whole-second sample,
/// a second Longhouse means two finished halls at one sample, and defeat or the Anointing count by 15:00. Every seat also
/// checks that it plays its difficulty's list (<c>AiPlayer.Steps</c>). The expected figures were the brief's (D37's rows);
/// since D40 (BUG-1853) they are teblor.md's dated re-measured table, read in D37's column order. A sim change that moves
/// Teblor play moves this row (rule 41). <c>D38QA_DIFFS</c> narrows a run.
/// </summary>
[Trait("Category", "Stress")]
public class D38ShippedOrdersQaStressTests(ITestOutputHelper output)
{
    // D40 (BUG-1853): the expected figures were the D38 brief's (D37's rows), typed here: Easy 1 / 0 / 38 / 28 / 34 / 42 / 22,
    // Normal 9 / 23 / 23 / 18 / 30 / 40 / 18, Hard 11 / 23 / 23 / 40 / 42 / 47 / 25. The sim's M6-S14 and M6-S15 moved Teblor
    // play, so the row now reads the page's dated table (PageRow), as the developer's row does, through its own reader.

    /// <summary>
    /// D40: <paramref name="x"/>'s seven figures in teblor.md's latest measured table: the row whose first cell is the
    /// difficulty; its fourth cell holds the figures in D37's column order. D42 (BUG-1960 to 1962, the file ships D42's
    /// plans): the latest table is "The unit mix, third search (... D42 ...)"'s first; was D40's "re-measured" table.
    /// </summary>
    private static string PageRow(AiDifficulty x)
    {
        string[] lines = PageTables.FactionLines("teblor");
        int h = PageTables.HeadingStartingWith(lines, "## The unit mix, third search (BUG-1960, BUG-1961, BUG-1962, D42");
        Assert.True(h >= 0, "teblor.md has no D42 section");
        List<string>? table = PageTables.TablesInSection(lines, h).FirstOrDefault();
        Assert.True(table != null, "teblor.md's D42 section has no table");
        string[] header = PageTables.Cells(table![0]);
        Assert.Equal("defeated / 2nd Longhouse / Shaman / Breaker / Rider / War-dog / Anointing", header[3]);
        string[]? row = table.Skip(2).Select(r => PageTables.Cells(r)).FirstOrDefault(c => c[0] == x.ToString());
        Assert.True(row != null, $"teblor.md's D42 table has no {x} row");
        Assert.Matches(@"^\d+ / \d+ / \d+ / \d+ / \d+ / \d+ / \d+$", row![3]);
        return row[3];
    }

    private sealed record Seen(AiDifficulty Diff, string Map, bool Defeated, bool TwoHalls, bool Shaman, bool Breaker, bool Rider, bool Dog, bool Anointed);

    private static Seen PlayOne(GameData data, AiDifficulty x, string map, string opponent, ulong seed)
    {
        int teblor = data.FindFaction("teblor");
        bool teblorFirst = opponent == "malazan";
        var mine = new PlayerSeat(teblor, SeatController.Ai, x);
        var theirs = new PlayerSeat(data.FindFaction(opponent), SeatController.Ai, x);
        PlayerSeat[] seats = teblorFirst ? new[] { mine, theirs } : new[] { theirs, mine };
        int me = teblorFirst ? 0 : 1;
        Simulation sim;
        if (map == "generated") sim = AiScenes.Generated(seats, seed, false, out _, data: data);
        else
        {
            int size = data.Maps[data.FindMap(map)].Size;
            sim = AiScenes.Generated(seats, seed, false, out _, data: data, configure: c => c with { MapId = map, Map = c.Map with { Width = size, Height = size } });
        }
        AiPlayer ai = sim.AiOf(me)!;
        if (!ai.Steps.SequenceEqual(data.Ai[teblor].Openings[0].BuildOrderFor(x))) throw new InvalidOperationException($"{x} seat does not play its list");
        int shaman = data.FindUnit("teblor_shaman"), breaker = data.FindUnit("teblor_breaker"), rider = data.FindUnit("teblor_destrier_rider"), dog = data.FindUnit("teblor_war_dog");
        int longhouse = data.FindBuilding("teblor_longhouse");
        bool fell = false, two = false, sh = false, br = false, ri = false, dg = false;
        World w = sim.World;
        int end = 15 * 60 * SimConstants.TicksPerSecond;
        while (sim.TickNumber < end)
        {
            sim.Tick();
            fell |= w.IsDefeated(me);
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
        bool anointed = w.TechResearchedTick(me, data.FindTech("teblor_blood_oil_anointing")) >= 0;
        return new Seen(x, map, fell, two, sh, br, ri, dg, anointed);
    }

    [Fact]
    public void QA_ShippedFile_SixtyFourSeats_EqualThePagesTable_Report()
    {
        string? only = Environment.GetEnvironmentVariable("D38QA_DIFFS");
        AiDifficulty[] diffs = only is { Length: > 0 } ? only.Split(',').Select(Enum.Parse<AiDifficulty>).ToArray() : Enum.GetValues<AiDifficulty>();
        GameData data = TestSim.Data;
        string[] maps = { "generated", "raraku", "pale_hills", "vathar_crossing" };
        var jobs = new List<(AiDifficulty X, string M, string O, ulong S)>();
        foreach (AiDifficulty x in diffs)
            foreach (string m in maps)
                foreach (string o in new[] { "malazan", "whirlwind" })
                    for (ulong s = 1; s <= 8; s++) jobs.Add((x, m, o, s));
        var seen = new Seen[jobs.Count];
        var errors = new ConcurrentQueue<string>();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        Parallel.For(0, jobs.Count, new ParallelOptions { MaxDegreeOfParallelism = 6 }, i =>
        {
            var j = jobs[i];
            try { seen[i] = PlayOne(data, j.X, j.M, j.O, j.S); }
            catch (Exception e) { errors.Enqueue($"{j.X} {j.M} {j.O} {j.S}: {e.Message}"); }
        });
        Assert.True(errors.IsEmpty, string.Join("\n", errors));
        output.WriteLine($"QA D38: {jobs.Count} matches in {clock.Elapsed.TotalSeconds:0} s, data {data.ContentHash():X16}");
        var differ = new List<string>();
        foreach (AiDifficulty x in diffs)
        {
            var g = seen.Where(r => r.Diff == x).ToList();
            Assert.Equal(64, g.Count);
            string row = $"{g.Count(r => r.Defeated)} / {g.Count(r => r.TwoHalls)} / {g.Count(r => r.Shaman)} / {g.Count(r => r.Breaker)} / {g.Count(r => r.Rider)} / {g.Count(r => r.Dog)} / {g.Count(r => r.Anointed)}";
            string want = PageRow(x);
            output.WriteLine($"| {x} | {row} | page {want} | {(row == want ? "equal" : "DIFFERS")} |");
            if (row != want) differ.Add($"{x}: QA {row}, page {want}");
        }
        Assert.True(differ.Count == 0, string.Join("; ", differ));
    }
}
