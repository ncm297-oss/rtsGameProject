using System.Collections.Concurrent;
using Rts.Sim.Data;
using Xunit.Abstractions;

namespace Rts.Sim.Tests.Content;

/// <summary>
/// D38 (BUG-1612, rule 75): the three Teblor orders measured on the shipped file itself (the data as loaded, each seat
/// playing the list of its difficulty), on D34's row as D37 measured them (<see cref="D34TeblorStepOrderReportTests.Play"/>:
/// the Teblor against the Malazan on seat 0 and the Whirlwind on seat 1, the same difficulty on both seats, four maps,
/// seeds 1-8, to 15:00; 64 seats a difficulty). Each difficulty's seven figures (defeated / 2nd Longhouse / Shaman /
/// Breaker / Destrier Rider / War-dog / Anointing) must equal that difficulty's row of teblor.md's latest measured table,
/// read from the page (never typed here): K9KC10S on Easy, M1RS on Normal, QRD1 on Hard. Until the sim's M6-S14 that was
/// D37's table; since D40 (BUG-1853) it is "The unit mix, re-measured (BUG-1853, D40, 2026-11-28)", whose rows carry the
/// commit they were measured on. A sim change that moves Teblor play moves these rows; the data task after it
/// re-measures them and writes a new dated table (rule 41). <c>D38_DIFFS</c> (default all three), <c>D38_THREADS</c>
/// (default and cap 6) narrow a run; a run on fewer seeds is not possible (the comparison is the full row).
/// </summary>
[Trait("Category", "Stress")]
public class D38ShippedOrdersReportTests(ITestOutputHelper output)
{
    /// <summary>The order D37 named for each difficulty, as teblor.md's D37 table writes it.</summary>
    internal static string OrderOf(AiDifficulty x) => x switch
    {
        AiDifficulty.Easy => D37TeblorNormalOrderReportTests.EasyOrder,
        AiDifficulty.Normal => D37TeblorNormalOrderReportTests.NormalOrder,
        _ => D37TeblorNormalOrderReportTests.HardOrder,
    };

    /// <summary>D40's section on teblor.md: the 21 figures re-measured on the computer player of the sim's M6-S15 (BUG-1853).</summary>
    internal const string MeasuredSection = "## The unit mix, re-measured (BUG-1853, D40, 2026-11-28)";

    /// <summary>The first table of <see cref="MeasuredSection"/>'s header: one row a difficulty, the commit measured on, the seven figures.</summary>
    internal static readonly string[] MeasuredHeader =
        { "difficulty", "order", "measured on", "defeated / 2nd Longhouse / Shaman / Breaker / Rider / War-dog / Anointing", "D38's row (7b05cd6)", "bar", "figures missed" };

    /// <summary>
    /// D40 (BUG-1853): <paramref name="x"/>'s row of teblor.md's re-measured table (<see cref="MeasuredSection"/>): its
    /// seven figures, and in <paramref name="commit"/> the commit they were measured on. The row's order must be the one
    /// <see cref="OrderOf"/> names for the difficulty.
    /// </summary>
    internal static string MeasuredRow(AiDifficulty x, out string commit)
    {
        string[] lines = PageTables.FactionLines("teblor");
        int h = PageTables.Heading(lines, MeasuredSection, "teblor.md");
        List<List<string>> tables = PageTables.TablesInSection(lines, h);
        Assert.True(tables.Count > 0, $"teblor.md '{MeasuredSection}' has no table");
        Assert.Equal(MeasuredHeader, PageTables.Cells(tables[0][0]));
        foreach (string row in tables[0].Skip(2))
        {
            string[] c = PageTables.Cells(row, stripBackticks: true);
            if (c[0] != x.ToString()) continue;
            Assert.Equal(OrderOf(x), c[1]);
            Assert.Matches("^[0-9a-f]{8}$", c[2]);
            commit = c[2];
            return c[3];
        }
        Assert.Fail($"teblor.md '{MeasuredSection}' has no {x} row");
        commit = "";
        return "";
    }

    /// <summary>
    /// The 64-seat rows of the shipped file equal teblor.md's re-measured table (D40, BUG-1853; was D37's table until the
    /// sim's M6-S14 moved Teblor play, skipped with BUG-1853 from M6-S14 to D40).
    /// </summary>
    [Fact]
    public void ShippedFile_SixtyFourSeats_EqualTheMeasuredTable_Report()
    {
        string? only = Environment.GetEnvironmentVariable("D38_DIFFS");
        AiDifficulty[] diffs = only is { Length: > 0 } ? only.Split(',').Select(Enum.Parse<AiDifficulty>).ToArray() : Enum.GetValues<AiDifficulty>();
        int threads = Math.Clamp(int.TryParse(Environment.GetEnvironmentVariable("D38_THREADS"), out int n) ? n : 6, 1, 6);
        GameData data = TestSim.Data;
        string[] maps = { "generated", "raraku", "pale_hills", "vathar_crossing" };
        string[] opponents = { "malazan", "whirlwind" };
        var jobs = new List<(string M, string O, ulong S, AiDifficulty X)>();
        foreach (AiDifficulty x in diffs)
            for (ulong seed = 1; seed <= 8; seed++)
                foreach (string mp in maps)
                    foreach (string o in opponents) jobs.Add((mp, o, seed, x));
        var rows = new D34TeblorStepOrderReportTests.Seat[jobs.Count];
        var errors = new ConcurrentQueue<string>();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        Parallel.For(0, jobs.Count, new ParallelOptions { MaxDegreeOfParallelism = threads }, i =>
        {
            var j = jobs[i];
            try { rows[i] = D34TeblorStepOrderReportTests.Play("shipped", data, j.M, j.O, j.S, j.X); }
            catch (Exception e) { errors.Enqueue($"{j.X} {j.S} {j.M} {j.O}: {e}"); }
        });
        Assert.True(errors.IsEmpty, string.Join("\n", errors));
        output.WriteLine($"D38: the shipped file ({data.ContentHash():X16}), {jobs.Count} matches to 15:00 in {clock.Elapsed.TotalSeconds:0} s on {threads} threads, seeds 1-8 (64 seats a difficulty)");
        output.WriteLine("| difficulty | order | defeated / 2nd Longhouse / Shaman / Breaker / Rider / War-dog / Anointing | the page's row (commit) | equal |");
        var differ = new List<string>();
        foreach (AiDifficulty x in diffs)
        {
            var g = rows.Where(r => r.Diff == x).ToList();
            Assert.Equal(64, g.Count);
            string row = $"{g.Count(r => r.DefeatedAt >= 0)} / {g.Count(r => r.HallAt >= 0)} / {g.Count(r => r.Fielded[1])} / {g.Count(r => r.Fielded[2])} / "
                + $"{g.Count(r => r.Fielded[3])} / {g.Count(r => r.Fielded[4])} / {g.Count(r => r.AnointedAt >= 0)}";
            string page = MeasuredRow(x, out string commit);
            output.WriteLine($"| {x} | {OrderOf(x)} | {row} | {page} ({commit}) | {(row == page ? "yes" : "NO")} |");
            if (row != page) differ.Add($"{x} ({OrderOf(x)}): shipped {row}, the page {page} (measured on {commit})");
        }
        output.WriteLine("Per map (defeated / Shaman / Breaker / Rider / War-dog / Anointing, 16 seats a map):");
        foreach (AiDifficulty x in diffs)
            output.WriteLine($"| {x} | " + string.Join(" | ", maps.Select(mp =>
            {
                var g = rows.Where(r => r.Diff == x && r.Map == mp).ToList();
                return $"{mp} {g.Count(r => r.DefeatedAt >= 0)}/{g.Count(r => r.Fielded[1])}/{g.Count(r => r.Fielded[2])}/{g.Count(r => r.Fielded[3])}/{g.Count(r => r.Fielded[4])}/{g.Count(r => r.AnointedAt >= 0)}";
            })) + " |");
        Assert.True(differ.Count == 0, "the shipped file's rows differ from teblor.md's re-measured table: " + string.Join("; ", differ));
    }
}
