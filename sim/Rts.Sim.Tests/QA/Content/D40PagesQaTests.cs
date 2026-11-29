using System.Text.RegularExpressions;
using Rts.Sim.Tests.Content;

namespace Rts.Sim.Tests.QA.Content;

/// <summary>
/// QA for D40 (session 2026-11-28-0327, tier standard): the bar's verdict on teblor.md is worked out from the page, not
/// re-read. The re-measured table's "bar" cells must be the bar paragraph's numbers (docs/01 2026-11-24 ACCEPT (3)(c), as
/// teblor.md writes it under D-H10), its "figures missed" the count of figures past the bar, and each cell of the verdict
/// table "figure: met / **not met** (bar)" with "seats short" the sum of the misses. A re-measure that moves a figure
/// without re-judging it fails here (the Stress rows only pin the figures).
/// </summary>
public class D40PagesQaTests
{
    private static readonly string[] Figures = { "defeated", "2nd Longhouse", "Shaman", "Breaker", "Rider", "War-dog", "Anointing" };

    /// <summary>The bar paragraph's numbers for <paramref name="difficulty"/>, in the table's figure order; null where no bar.</summary>
    private static (string Op, int Value)?[] Bar(string page, string difficulty)
    {
        Match m = Regex.Match(page, @"The bar \(docs/01 2026-11-24 ACCEPT \(3\)\(c\);[^:]*: (.*?)\n\n", RegexOptions.Singleline);
        Assert.True(m.Success, "teblor.md has no bar paragraph");
        string text = Regex.Replace(m.Groups[1].Value, @"\s+", " ");
        Match d = Regex.Match(text, @"\*\*" + difficulty + @"\*\* ([^*]+?)(;|\.$|$)");
        Assert.True(d.Success, $"the bar paragraph has no {difficulty}");
        var bar = new (string Op, int Value)?[Figures.Length];
        foreach (string part in d.Groups[1].Value.Split(", "))
        {
            Match p = Regex.Match(part.Trim(), @"^(.+?) (>=|at most|<=) ?(\d+)$");
            if (!p.Success) p = Regex.Match(part.Trim(), @"^(defeated) (<=) (\d+)$");
            Assert.True(p.Success, $"cannot read bar part '{part}'");
            string name = p.Groups[1].Value;
            int k = name == "defeated" ? 0 : Array.IndexOf(Figures, name);
            Assert.True(k >= 0, $"unknown bar figure '{name}'");
            bar[k] = (k == 0 ? "<=" : ">=", int.Parse(p.Groups[3].Value));
        }
        return bar;
    }

    [Fact]
    public void Teblor_D40Verdict_IsTheBarAppliedToTheTable()
    {
        string[] lines = PageTables.FactionLines("teblor");
        string page = string.Join("\n", lines);
        // D42: the D40 section is a dated record now (D38ShippedOrdersReportTests.MeasuredSection is D42's); this row keeps reading it.
        int h = PageTables.Heading(lines, D38ShippedOrdersReportTests.D40Section, "teblor.md");
        List<List<string>> tables = PageTables.TablesInSection(lines, h);
        Assert.True(tables.Count >= 2, "the D40 section needs the figures table and the verdict table");
        int totalMissed = 0, totalShort = 0;
        foreach (string difficulty in new[] { "Easy", "Normal", "Hard" })
        {
            string[] row = tables[0].Skip(2).Select(r => PageTables.Cells(r, stripBackticks: true)).Single(c => c[0] == difficulty);
            int[] fig = row[3].Split(" / ").Select(int.Parse).ToArray();
            Assert.Equal(7, fig.Length);
            (string Op, int Value)?[] bar = Bar(page, difficulty);
            string[] barCells = row[5].Split(" / ");
            Assert.Equal(7, barCells.Length);
            string[] verdict = tables[1].Skip(2).Select(r => PageTables.Cells(r)).Single(c => c[0] == difficulty);
            int missed = 0, shortBy = 0;
            var shorts = new List<int>();
            for (int k = 0; k < 7; k++)
            {
                string wantBarCell = bar[k] is { } b ? $"{b.Op} {b.Value}" : "—";
                Assert.True(barCells[k] == wantBarCell, $"{difficulty} {Figures[k]}: the table's bar cell is '{barCells[k]}', the bar paragraph says '{wantBarCell}'");
                string want;
                if (bar[k] is not { } bb) want = $"{fig[k]}: no bar";
                else
                {
                    int gap = bb.Op == "<=" ? fig[k] - bb.Value : bb.Value - fig[k];
                    bool met = gap <= 0;
                    if (!met) { missed++; shortBy += gap; shorts.Add(gap); }
                    want = met ? $"{fig[k]}: met ({bb.Op} {bb.Value})" : $"{fig[k]}: **not met** ({bb.Op} {bb.Value})";
                }
                Assert.True(verdict[k + 1] == want, $"{difficulty} {Figures[k]}: the verdict cell is '{verdict[k + 1]}', the table and the bar give '{want}'");
            }
            Assert.Equal(missed.ToString(), row[6]);
            Assert.Equal($"{string.Join(" + ", shorts)} = {shortBy}", verdict[8]);
            totalMissed += missed;
            totalShort += shortBy;
        }
        Assert.Contains($"the three shipped orders miss {totalMissed} of the bar's 20 figures", Regex.Replace(page, @"\s+", " "), StringComparison.Ordinal);
        Assert.Contains($"{totalShort} seats short", Regex.Replace(page, @"\s+", " "), StringComparison.Ordinal);
    }
}
