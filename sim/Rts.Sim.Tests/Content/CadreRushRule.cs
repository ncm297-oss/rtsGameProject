using System.Text.RegularExpressions;
using Rts.Sim.Data;

namespace Rts.Sim.Tests.Content;

/// <summary>
/// D42 (BUG-1851, BUG-1963): the "Fast Age II" wave-size rule as docs/01 2026-11-28 (f) (4) words it, read on Normal and
/// Hard together (malazan.md "The rule"). A threshold passes when seed 8 waves at it, Age II comes on every seed of the
/// threshold table no more than 60 s later than at 18, and over the nine pairing seeds on Normal and on Hard (18 matches)
/// at most one more Malazan side is destroyed than at 18. The shipped threshold stays while it passes; when it fails, the
/// lowest threshold of 16 or less that passes; else 18. The pick is computed from the rows (the page's tables or a run),
/// never typed. "The threshold table" is read as malazan.md's one table of that name, Normal's (BUG-0982's seeds 7, 8,
/// 14), the reading of docs/01's own worked example ("on the figures of D40 this picks 16 (5 destroyed against 4)": D40 had
/// no Hard threshold table); D42 also measured the same seeds at Hard, where seed 8 waves at no threshold, 18 included, so
/// read into the first test it would fail every threshold and leave only the rule's "else 18" (malazan.md, D42's section,
/// and its Question 1 for the Producer). <see cref="StrictPick"/> computes that reading for the report.
/// </summary>
internal static class CadreRushRule
{
    /// <summary>The thresholds measured (army pop), 18 first: the reference every test reads against.</summary>
    internal static readonly int[] Thresholds = { 18, 16, 14 };

    /// <summary>One row of a threshold table (<c>cadre_rush</c> v <c>raider_rush</c>): did the Malazan side wave, its Age II and defeat in seconds (-1: never).</summary>
    internal sealed record ThresholdRow(AiDifficulty Diff, int Pop, ulong Seed, bool Waved, int AgeTwoSec, int DefeatedSec);

    /// <summary>One row of a pairing table (<c>cadre_rush</c> v a Whirlwind opening): was the Malazan side destroyed by 20:00.</summary>
    internal sealed record PairRow(AiDifficulty Diff, int Pop, string Whirlwind, ulong Seed, bool MalazanDestroyed);

    /// <summary>The three tests of the rule at <paramref name="pop"/>, with the Malazan sides destroyed at it and at 18 (over every pairing row).</summary>
    internal sealed record Verdict(int Pop, bool SeedEightWaves, bool AgeTwoInTime, int Destroyed, int DestroyedAtEighteen)
    {
        /// <summary>At most one more side destroyed than at 18.</summary>
        public bool FewEnoughLost => Destroyed <= DestroyedAtEighteen + 1;

        public bool Passes => SeedEightWaves && AgeTwoInTime && FewEnoughLost;
    }

    /// <summary>The rule's three tests at <paramref name="pop"/> on <paramref name="table"/> and <paramref name="pairs"/>.</summary>
    internal static Verdict Test(int pop, IReadOnlyList<ThresholdRow> table, IReadOnlyList<PairRow> pairs)
    {
        var eights = table.Where(r => r.Pop == pop && r.Seed == 8).ToList();
        Assert.True(eights.Count > 0, $"no seed-8 row at {pop} pop in the threshold table");
        bool inTime = true;
        foreach (ThresholdRow at18 in table.Where(r => r.Pop == 18))
        {
            ThresholdRow? r = table.SingleOrDefault(x => x.Pop == pop && x.Diff == at18.Diff && x.Seed == at18.Seed);
            Assert.True(r != null, $"the threshold table has no {at18.Diff} seed {at18.Seed} row at {pop} pop");
            if (at18.AgeTwoSec >= 0 && (r!.AgeTwoSec < 0 || r.AgeTwoSec > at18.AgeTwoSec + 60)) inTime = false;
        }
        int lost = pairs.Count(p => p.Pop == pop && p.MalazanDestroyed), lost18 = pairs.Count(p => p.Pop == 18 && p.MalazanDestroyed);
        Assert.Equal(pairs.Count(p => p.Pop == 18), pairs.Count(p => p.Pop == pop));
        return new Verdict(pop, eights.All(r => r.Waved), inTime, lost, lost18);
    }

    /// <summary>The rule's pick with <paramref name="shipped"/> the threshold the file ships.</summary>
    internal static int Pick(int shipped, IReadOnlyList<ThresholdRow> table, IReadOnlyList<PairRow> pairs)
    {
        if (Test(shipped, table, pairs).Passes) return shipped;
        foreach (int pop in Thresholds.Where(p => p <= 16).OrderBy(p => p))
            if (Test(pop, table, pairs).Passes) return pop;
        return 18;
    }

    // ---- the page's tables

    /// <summary>malazan.md's section holding the Hard tables and the rule's verdict (D42).</summary>
    internal const string D42Section = "## The Fast Age II wave size on Normal and Hard (BUG-1851, BUG-1963, D42, 2026-11-29)";

    /// <summary>The header of a threshold table (the Normal one under BUG-0982's section, the Hard one under <see cref="D42Section"/>).</summary>
    internal const string ThresholdHeader = "| minArmyPop / minArmyCost | seed | waved at (waves) | Age II at | defeated at | peak army pop |";

    /// <summary>"8:13" -> 493; "never" -> -1.</summary>
    internal static int Seconds(string cell) =>
        Regex.Match(cell, @"^(\d+):(\d\d)$") is { Success: true } m ? int.Parse(m.Groups[1].Value) * 60 + int.Parse(m.Groups[2].Value)
        : cell == "never" ? -1 : throw new FormatException($"not a time: '{cell}'");

    private static int PopOf(string cell) => int.Parse(cell.Split(' ')[0]);

    /// <summary>The table headed <paramref name="header"/> in the section starting at <paramref name="heading"/>: its body rows as cells (backticks stripped).</summary>
    internal static List<string[]> Table(string[] lines, string heading, string header)
    {
        List<string>? t = PageTables.TablesInSection(lines, PageTables.Heading(lines, heading, "malazan.md")).FirstOrDefault(tb => tb[0] == header);
        Assert.True(t != null, $"malazan.md '{heading}' has no table headed {header}");
        return t!.Skip(2).Select(r => PageTables.Cells(r, stripBackticks: true)).ToList();
    }

    /// <summary>Threshold rows from a table's cells.</summary>
    internal static List<ThresholdRow> ThresholdRows(AiDifficulty x, List<string[]> rows) => rows.Select(c => new ThresholdRow(
        x, PopOf(c[0]), ulong.Parse(c[1]), !c[2].StartsWith("never", StringComparison.Ordinal), Seconds(c[3]), Seconds(c[4]))).ToList();

    /// <summary>Pairing rows from a table's cells (the <see cref="AiOpeningPairsReportTests.CadreRushPairsHeader"/> shape).</summary>
    internal static List<PairRow> PairRows(AiDifficulty x, List<string[]> rows) => rows.Select(c => new PairRow(
        x, PopOf(c[0]), c[1], ulong.Parse(c[2]), c[4] != "never")).ToList();

    /// <summary>Normal's threshold table (BUG-0982's section, the pairing's three smallest Normal seeds).</summary>
    internal static List<ThresholdRow> NormalThresholdRows(string[] lines) =>
        ThresholdRows(AiDifficulty.Normal, Table(lines, "## " + AiOpeningPairsReportTests.Bug0982Section, ThresholdHeader));

    /// <summary>Normal's nine pairing seeds (D40's table under BUG-0982's section).</summary>
    internal static List<PairRow> NormalPairRows(string[] lines) =>
        PairRows(AiDifficulty.Normal, Table(lines, "## " + AiOpeningPairsReportTests.Bug0982Section, AiOpeningPairsReportTests.CadreRushPairsHeader));

    /// <summary>Hard's threshold table (<see cref="D42Section"/>).</summary>
    internal static List<ThresholdRow> HardThresholdRows(string[] lines) => ThresholdRows(AiDifficulty.Hard, Table(lines, D42Section, ThresholdHeader));

    /// <summary>Hard's nine pairing seeds (<see cref="D42Section"/>).</summary>
    internal static List<PairRow> HardPairRows(string[] lines) => PairRows(AiDifficulty.Hard, Table(lines, D42Section, AiOpeningPairsReportTests.CadreRushPairsHeader));

    /// <summary>
    /// The rule's pick from malazan.md's tables, with <paramref name="shipped"/> the threshold the file ships: the threshold
    /// table (Normal's) and the nine pairing seeds on Normal and on Hard.
    /// </summary>
    internal static int PickFromPage(string[] lines, int shipped, out List<ThresholdRow> table, out List<PairRow> pairs)
    {
        table = NormalThresholdRows(lines);
        pairs = NormalPairRows(lines).Concat(HardPairRows(lines)).ToList();
        return Pick(shipped, table, pairs);
    }

    /// <summary>
    /// The other reading (reported, not the rule's): the first two tests read the threshold table's seeds on Normal and on
    /// Hard (<paramref name="table"/> holds both difficulties' rows).
    /// </summary>
    internal static int StrictPick(int shipped, IReadOnlyList<ThresholdRow> table, IReadOnlyList<PairRow> pairs) => Pick(shipped, table, pairs);

    /// <summary>
    /// The rule's pick is the shipped threshold (BUG-1851 and BUG-1963 closed by D42 with no data byte; was the named
    /// allowance <c>Bug1851RuleAgainstFile</c>, "the rule picks 18, the file ships 16", from D40 to D42).
    /// </summary>
    internal static void AssertPickIsShipped(int pick, AiOpening shipped, string over)
    {
        int ships = shipped.AttackMinHalfPop / 2;
        Assert.True(pick == ships, $"over {over} the rule (malazan.md 'The rule', docs/01 2026-11-28 (f) (4)) picks {pick} and cadre_rush ships {ships}: "
            + "re-read the tables and re-decide (BUG-1851 was closed by D42 on the rule's pick being the shipped value)");
    }
}
