using Rts.Sim.Data;

namespace Rts.Sim.Tests.Content;

/// <summary>
/// D42 (BUG-1851, BUG-1963): <see cref="CadreRushRule"/> does what docs/01 2026-11-28 (f) (4) says, on forged tables (each
/// test of the rule failing alone, the shipped value kept while it passes, the lowest passing value of 16 or less taken
/// when it fails, else 18), and its pick from malazan.md's four tables is the threshold the file ships.
/// </summary>
public class D42CadreRushRuleTests
{
    private static readonly ulong[] TableSeeds = { 7, 8, 14 };

    /// <summary>
    /// A forged pair of tables: every threshold of both difficulties waves on every seed, Age II at 8:00, nobody destroyed;
    /// <paramref name="edit"/> changes the rows before they are read.
    /// </summary>
    private static (List<CadreRushRule.ThresholdRow> Table, List<CadreRushRule.PairRow> Pairs) Tables(
        Func<CadreRushRule.ThresholdRow, CadreRushRule.ThresholdRow>? table = null, Func<CadreRushRule.PairRow, CadreRushRule.PairRow>? pair = null)
    {
        var t = new List<CadreRushRule.ThresholdRow>();
        var p = new List<CadreRushRule.PairRow>();
        foreach (AiDifficulty x in new[] { AiDifficulty.Normal, AiDifficulty.Hard })
            foreach (int pop in CadreRushRule.Thresholds)
            {
                // The rule's threshold table is Normal's (CadreRushRule's summary); the pairing rows are both difficulties'.
                if (x == AiDifficulty.Normal)
                    foreach (ulong seed in TableSeeds) t.Add(new CadreRushRule.ThresholdRow(x, pop, seed, true, 480, -1));
                foreach (string w in new[] { "standard", "raider_rush", "holy_war" })
                    for (ulong k = 0; k < 3; k++) p.Add(new CadreRushRule.PairRow(x, pop, w, 10 + k, false));
            }
        return (t.Select(table ?? (r => r)).ToList(), p.Select(pair ?? (r => r)).ToList());
    }

    [Fact]
    public void AllPass_TheShippedValueStays()
    {
        var (t, p) = Tables();
        Assert.Equal(16, CadreRushRule.Pick(16, t, p));
        Assert.Equal(18, CadreRushRule.Pick(18, t, p));
        Assert.Equal(14, CadreRushRule.Pick(14, t, p));
    }

    [Fact]
    public void OneMoreSideLost_StillPasses_TwoMoreFail()
    {
        // One more Malazan side destroyed at 16 than at 18 (over both difficulties): 16 still passes and stays.
        var (t, p) = Tables(pair: r => r with { MalazanDestroyed = r.Pop == 16 && r.Diff == AiDifficulty.Hard && r.Whirlwind == "raider_rush" && r.Seed == 10 });
        Assert.True(CadreRushRule.Test(16, t, p).Passes);
        Assert.Equal(16, CadreRushRule.Pick(16, t, p));
        // Two more (one on each difficulty, the 18 matches read together): 16 fails, 14 passes and is the lowest of 16 or less.
        (t, p) = Tables(pair: r => r with { MalazanDestroyed = r.Pop == 16 && r.Whirlwind == "raider_rush" && r.Seed == 10 });
        CadreRushRule.Verdict v = CadreRushRule.Test(16, t, p);
        Assert.Equal((2, 0, false), (v.Destroyed, v.DestroyedAtEighteen, v.Passes));
        Assert.Equal(14, CadreRushRule.Pick(16, t, p));
        // The allowance is counted from 18's losses: two lost at 18 and three at 16 pass, four fail.
        (t, p) = Tables(pair: r => r with { MalazanDestroyed = r.Whirlwind == "holy_war" && r.Diff == AiDifficulty.Normal && (r.Pop == 18 ? r.Seed <= 11 : r.Pop == 16) });
        Assert.Equal((3, 2, true), (CadreRushRule.Test(16, t, p).Destroyed, CadreRushRule.Test(16, t, p).DestroyedAtEighteen, CadreRushRule.Test(16, t, p).Passes));
        (t, p) = Tables(pair: r => r with { MalazanDestroyed = r.Whirlwind == "holy_war" && (r.Pop == 18 ? r.Seed <= 11 && r.Diff == AiDifficulty.Normal : r.Pop == 16 && r.Seed <= 11) });
        Assert.Equal((4, 2, false), (CadreRushRule.Test(16, t, p).Destroyed, CadreRushRule.Test(16, t, p).DestroyedAtEighteen, CadreRushRule.Test(16, t, p).Passes));
    }

    [Fact]
    public void SeedEightWithoutAWave_Fails()
    {
        var (t, p) = Tables(table: r => r with { Waved = !(r.Pop == 16 && r.Seed == 8) });
        Assert.False(CadreRushRule.Test(16, t, p).SeedEightWaves);
        Assert.Equal(14, CadreRushRule.Pick(16, t, p));
        // The other reading (Hard's threshold rows read too): a Hard seed 8 without a wave at every threshold, 18 included,
        // fails every threshold, so only "else 18" is left.
        (t, p) = Tables();
        var both = t.Concat(t.Select(r => r with { Diff = AiDifficulty.Hard, Waved = r.Seed != 8 })).ToList();
        Assert.Equal(16, CadreRushRule.Pick(16, t, p));
        Assert.Equal(18, CadreRushRule.StrictPick(16, both, p));
        Assert.False(CadreRushRule.Test(18, both, p).Passes);
        // Another seed without a wave does not fail the test.
        (t, p) = Tables(table: r => r with { Waved = !(r.Pop == 16 && r.Seed == 14) });
        Assert.True(CadreRushRule.Test(16, t, p).Passes);
    }

    [Fact]
    public void AgeTwoMoreThanSixtySecondsLater_Fails_SixtyPasses()
    {
        var (t, p) = Tables(table: r => r with { AgeTwoSec = r.Pop == 16 && r.Seed == 14 ? 480 + 60 : r.AgeTwoSec });
        Assert.True(CadreRushRule.Test(16, t, p).AgeTwoInTime);
        (t, p) = Tables(table: r => r with { AgeTwoSec = r.Pop == 16 && r.Seed == 14 ? 480 + 61 : r.AgeTwoSec });
        Assert.False(CadreRushRule.Test(16, t, p).AgeTwoInTime);
        // Never in Age II where 18 reaches it fails too; a seed that never reaches it at 18 is not read.
        (t, p) = Tables(table: r => r with { AgeTwoSec = r.Pop == 16 && r.Seed == 7 ? -1 : r.AgeTwoSec });
        Assert.False(CadreRushRule.Test(16, t, p).AgeTwoInTime);
        (t, p) = Tables(table: r => r with { AgeTwoSec = r.Seed == 7 && r.Pop != 14 ? -1 : r.AgeTwoSec });
        Assert.True(CadreRushRule.Test(16, t, p).AgeTwoInTime);
    }

    [Fact]
    public void NothingPasses_PicksEighteen_AndTheLowestPassingIsTaken()
    {
        var (t, p) = Tables(table: r => r with { Waved = r.Pop == 18 });
        Assert.Equal(18, CadreRushRule.Pick(16, t, p));
        // 16 fails, 14 passes: 14 (the lowest of 16 or less that passes).
        (t, p) = Tables(table: r => r with { Waved = r.Pop != 16 });
        Assert.Equal(14, CadreRushRule.Pick(16, t, p));
        // Shipped 18 passes: it stays, though 14 and 16 pass too (a passing value is not traded for a lower one).
        (t, p) = Tables();
        Assert.Equal(18, CadreRushRule.Pick(18, t, p));
    }

    /// <summary>
    /// The rule's pick, computed from malazan.md's tables (Normal's threshold table, the 18 pairing matches of D40's Normal
    /// table and D42's Hard table), is the threshold <c>cadre_rush</c> ships; and D42's "threshold by threshold" table is the
    /// rule's three tests at each threshold, as computed (its destroyed counts and its verdicts), with the page's pick
    /// sentence. The other reading (Hard's threshold rows read too) is computed and must be what the page says it is.
    /// </summary>
    [Fact]
    public void TheRulesPick_FromThePagesTables_IsTheShippedValue()
    {
        string[] lines = PageTables.FactionLines("malazan");
        AiOpening cadre = TestSim.Data.Ai[TestSim.Data.FindFaction("malazan")].Openings.Single(o => o.Id == "cadre_rush");
        int ships = cadre.AttackMinHalfPop / 2;
        int pick = CadreRushRule.PickFromPage(lines, ships, out var table, out var pairs);
        Assert.Equal(9, table.Count);
        Assert.All(table, r => Assert.Equal(AiDifficulty.Normal, r.Diff));
        Assert.Equal(54, pairs.Count);
        CadreRushRule.AssertPickIsShipped(pick, cadre, "malazan.md's tables");
        // The verdict table, row by row: "18 / 1,332 | yes (7:32) | yes ... | 2 + 2 = 4, against 4 | yes".
        List<string[]> rows = CadreRushRule.Table(lines, CadreRushRule.D42Section,
            "| wave | seed 8 waves | Age II no more than 60 s later than at 18 on every seed | Malazan sides destroyed (Normal + Hard), against 18's | passes |");
        Assert.Equal(CadreRushRule.Thresholds.Length, rows.Count);
        foreach (string[] c in rows)
        {
            int pop = int.Parse(c[0].Split(' ')[0]);
            CadreRushRule.Verdict v = CadreRushRule.Test(pop, table, pairs);
            int normal = pairs.Count(p => p.Pop == pop && p.Diff == AiDifficulty.Normal && p.MalazanDestroyed);
            Assert.StartsWith(v.SeedEightWaves ? "yes" : "no", c[1], StringComparison.Ordinal);
            Assert.StartsWith(v.AgeTwoInTime ? "yes" : "no", c[2], StringComparison.Ordinal);
            Assert.StartsWith($"{normal} + {v.Destroyed - normal} = {v.Destroyed}, against {v.DestroyedAtEighteen}", c[3], StringComparison.Ordinal);
            Assert.Equal(v.Passes ? "yes" : "no", c[4]);
        }
        string text = System.Text.RegularExpressions.Regex.Replace(string.Join(" ", lines), @"\s+", " ");
        Assert.Contains($"**the rule picks {pick}**, the value the file ships.", text, StringComparison.Ordinal);
        // The other reading: Hard's threshold rows read into the first two tests too.
        var both = table.Concat(CadreRushRule.HardThresholdRows(lines)).ToList();
        int other = CadreRushRule.StrictPick(ships, both, pairs);
        Assert.Equal(18, other);
        Assert.All(CadreRushRule.Thresholds, pop => Assert.False(CadreRushRule.Test(pop, both, pairs).SeedEightWaves));
        Assert.Contains("Read with Hard's threshold table as well, the first test fails at every threshold, 18 included", text, StringComparison.Ordinal);
    }

    /// <summary>The page's time cells read as the tables print them.</summary>
    [Fact]
    public void TheTimeCells_Read()
    {
        Assert.Equal(493, CadreRushRule.Seconds("8:13"));
        Assert.Equal(-1, CadreRushRule.Seconds("never"));
        Assert.Throws<FormatException>(() => CadreRushRule.Seconds("8:1"));
    }
}
