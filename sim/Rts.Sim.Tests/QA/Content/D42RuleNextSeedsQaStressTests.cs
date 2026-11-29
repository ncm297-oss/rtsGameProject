using System.Text.Json.Nodes;
using Rts.Sim.Ai;
using Rts.Sim.Data;
using Rts.Sim.Tests.Content;
using Xunit.Abstractions;

namespace Rts.Sim.Tests.QA.Content;

/// <summary>
/// QA D42 (session 2026-11-28-2357, focus 4), reported, not judged: the re-stated "Fast Age II" rule with the nine pairing
/// seeds replaced by the next three smallest seeds of each pairing (the 4th to 6th in 1-500) on Normal and on Hard, the
/// threshold table kept as malazan.md's (seed 8 is the rule's own seed). Malazan <c>cadre_rush</c> on seat 0 against each
/// Whirlwind opening on seat 1, the menu's map, 20 minutes, at 18, 16 and 14 army pop with D21's cost (as
/// <see cref="D42CadreRushRuleReportTests"/> plays them). Prints each threshold's destroyed count and the pick under both
/// readings of "the threshold table". Asserts only that every seat played the pairing it was picked for.
/// </summary>
[Trait("Category", "Stress")]
public class D42RuleNextSeedsQaStressTests(ITestOutputHelper output)
{
    private static ulong[] NextSeeds(AiDifficulty x, int whirlwind) =>
        D42CadreRushRuleReportTests.Seeds(x, 2, whirlwind, 6).Skip(3).ToArray();

    [Fact]
    public void QA_RulePick_OnTheNextThreeSeedsOfEachPairing_Report()
    {
        int malazan = TestSim.Data.FindFaction("malazan");
        AiOpening shipped = TestSim.Data.Ai[malazan].Openings[2];
        Assert.Equal("cadre_rush", shipped.Id);
        int ships = shipped.AttackMinHalfPop / 2;
        double perPop = AiOpeningPairsReportTests.AgeOneMixPerPop(shipped);
        var jobs = new List<(AiDifficulty X, int Pop, GameData D, int W, ulong Seed)>();
        foreach (AiDifficulty x in new[] { AiDifficulty.Normal, AiDifficulty.Hard })
        {
            for (int j = 0; j < 3; j++) output.WriteLine($"{x} v Whirlwind opening {j}: next seeds {string.Join(", ", NextSeeds(x, j))}");
            foreach (int pop in CadreRushRule.Thresholds)
            {
                int cost = (int)Math.Floor(perPop * pop);
                GameData d = pop == ships ? TestSim.Data : AiScenes.DataWithAi("malazan", root =>
                    AiScenes.Opening(root, 2)["attack"] = new JsonObject { ["minArmyPop"] = pop, ["minArmyCost"] = cost });
                for (int j = 0; j < 3; j++)
                    foreach (ulong s in NextSeeds(x, j)) jobs.Add((x, pop, d, j, s));
            }
        }
        var rows = new CadreRushRule.PairRow[jobs.Count];
        var clock = System.Diagnostics.Stopwatch.StartNew();
        Parallel.For(0, jobs.Count, new ParallelOptions { MaxDegreeOfParallelism = 6 }, k =>
        {
            var job = jobs[k];
            Simulation sim = AiSpendingReportTests.MenuMap(AiScenes.Seats(job.X, SeatController.Ai, SeatController.Ai), job.Seed, job.D);
            Assert.Equal((2, job.W), (sim.AiOpening(0), sim.AiOpening(1)));
            int fell = -1;
            for (int t = 0; t < 24_000; t++)
            {
                sim.Tick();
                if (fell < 0 && sim.World.IsDefeated(0)) fell = sim.TickNumber;
            }
            rows[k] = new CadreRushRule.PairRow(job.X, job.Pop, sim.AiOf(1)!.Opening.Id, job.Seed, fell >= 0);
            if (fell >= 0) lock (output) output.WriteLine($"  destroyed: {job.X} {job.Pop} {sim.AiOf(1)!.Opening.Id} seed {job.Seed} at {fell / 20 / 60}:{fell / 20 % 60:00}");
        });
        output.WriteLine($"{jobs.Count} matches in {clock.Elapsed.TotalSeconds:0} s");
        string[] lines = PageTables.FactionLines("malazan");
        var normal = CadreRushRule.NormalThresholdRows(lines);
        var both = normal.Concat(CadreRushRule.HardThresholdRows(lines)).ToList();
        var pairs = rows.ToList();
        foreach (int pop in CadreRushRule.Thresholds)
        {
            var v = CadreRushRule.Test(pop, normal, pairs);
            output.WriteLine($"  {pop}: Malazan destroyed Normal {pairs.Count(p => p.Pop == pop && p.Diff == AiDifficulty.Normal && p.MalazanDestroyed)} + Hard {pairs.Count(p => p.Pop == pop && p.Diff == AiDifficulty.Hard && p.MalazanDestroyed)} = {v.Destroyed} against {v.DestroyedAtEighteen}; passes {v.Passes}");
        }
        output.WriteLine($"  next three seeds: the rule picks {CadreRushRule.Pick(ships, normal, pairs)} (Normal's threshold table), {CadreRushRule.StrictPick(ships, both, pairs)} (Normal's and Hard's); ships {ships}");
        // And the 18 matches of the page's nine seeds together with these (36 a difficulty pair): reported too.
        var all = pairs.Concat(CadreRushRule.NormalPairRows(lines)).Concat(CadreRushRule.HardPairRows(lines)).ToList();
        foreach (int pop in CadreRushRule.Thresholds)
            output.WriteLine($"  page's nine + next three, {pop}: destroyed {all.Count(p => p.Pop == pop && p.MalazanDestroyed)}");
    }
}
