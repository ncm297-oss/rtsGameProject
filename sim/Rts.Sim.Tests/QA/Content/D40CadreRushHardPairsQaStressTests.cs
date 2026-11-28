using System.Text.Json.Nodes;
using Rts.Sim.Ai;
using Rts.Sim.Data;
using Rts.Sim.Tests.Content;
using Xunit.Abstractions;

namespace Rts.Sim.Tests.QA.Content;

/// <summary>
/// QA for D40 (session 2026-11-28-0327, tier standard; BUG-1851's recommendation, rule 75): the developer measured what
/// 16 and 18 army pop cost on the <c>cadre_rush</c> pairings at Normal only (malazan.md "What 16 and 18 cost on the
/// <c>cadre_rush</c> pairings"), but <c>cadre_rush</c> is also played by Hard seats. This row plays the same nine-run
/// table at Hard v Hard (each pairing's three smallest Hard seeds in 1-500), at 18 / 1,332 (a copy) and the shipped 16
/// (the file as loaded), and prints the same columns plus the over-nine-seeds summary, so the recommendation can be read
/// on the second difficulty. A report: it asserts only the pick of openings on every run.
/// </summary>
[Trait("Category", "Stress")]
public class D40CadreRushHardPairsQaStressTests(ITestOutputHelper output)
{
    private const int Ticks = 24_000;
    private const int Tps = SimConstants.TicksPerSecond;

    private static string Sec(int tick) => tick < 0 ? "never" : $"{tick / Tps / 60}:{tick / Tps % 60:00}";

    private static ulong[] HardSeeds(int malazan, int whirlwind, int count)
    {
        var seeds = new List<ulong>();
        for (ulong s = 1; s <= 500 && seeds.Count < count; s++)
            if (AiOpeningSeeds.Pick(s, 0, AiDifficulty.Hard) == malazan && AiOpeningSeeds.Pick(s, 1, AiDifficulty.Hard) == whirlwind) seeds.Add(s);
        Assert.Equal(count, seeds.Count);
        return seeds.ToArray();
    }

    [Fact]
    public void QA_CadreRushPairs_Hard_SixteenAgainstEighteen_Report()
    {
        int malazan = TestSim.Data.FindFaction("malazan");
        AiOpening shipped = TestSim.Data.Ai[malazan].Openings[2];
        Assert.Equal("cadre_rush", shipped.Id);
        int shippedPop = shipped.AttackMinHalfPop / 2;
        double perPop = AiOpeningPairsReportTests.AgeOneMixPerPop(shipped);
        var jobs = new List<(int Pop, int Cost, GameData Data, int Whirlwind, ulong Seed)>();
        foreach (int pop in new[] { 18, 16 })
        {
            int cost = (int)Math.Floor(perPop * pop);
            GameData data = pop == shippedPop ? TestSim.Data : AiScenes.DataWithAi("malazan", root =>
                AiScenes.Opening(root, 2)["attack"] = new JsonObject { ["minArmyPop"] = pop, ["minArmyCost"] = cost });
            for (int j = 0; j < 3; j++)
                foreach (ulong seed in HardSeeds(2, j, 3)) jobs.Add((pop, cost, data, j, seed));
        }
        var printed = new string[jobs.Count];
        var res = new (int First, int Waves, int Fell, int WFell)[jobs.Count];
        Parallel.For(0, jobs.Count, new ParallelOptions { MaxDegreeOfParallelism = 6 }, k =>
        {
            var job = jobs[k];
            Simulation sim = AiSpendingReportTests.MenuMap(AiScenes.Seats(AiDifficulty.Hard, SeatController.Ai, SeatController.Ai), job.Seed, job.Data);
            Assert.Equal((2, job.Whirlwind), (sim.AiOpening(0), sim.AiOpening(1)));
            var first = new[] { -1, -1 };
            var fell = new[] { -1, -1 };
            for (int t = 0; t < Ticks; t++)
            {
                sim.Tick();
                for (int p = 0; p < 2; p++)
                {
                    if (first[p] < 0 && sim.AiOf(p)!.Board.WavesStarted > 0) first[p] = sim.TickNumber;
                    if (fell[p] < 0 && sim.World.IsDefeated(p)) fell[p] = sim.TickNumber;
                }
            }
            res[k] = (first[0], sim.AiOf(0)!.Board.WavesStarted, fell[0], fell[1]);
            printed[k] = $"| {job.Pop} / {job.Cost:#,0} | {sim.AiOf(1)!.Opening.Id} | {job.Seed} | {Sec(first[0])} ({sim.AiOf(0)!.Board.WavesStarted}) | {Sec(fell[0])} | "
                + $"{Sec(first[1])} ({sim.AiOf(1)!.Board.WavesStarted}) | {Sec(fell[1])} |";
        });
        output.WriteLine($"D40 QA: cadre_rush against each Whirlwind opening at 18 and 16 pop ({shippedPop} ships), HARD v HARD, menu map, {Ticks} ticks");
        output.WriteLine(AiOpeningPairsReportTests.CadreRushPairsHeader);
        output.WriteLine("| --- | --- | --- | --- | --- | --- | --- |");
        foreach (string row in printed) output.WriteLine(row);
        foreach (int pop in new[] { 18, 16 })
        {
            var idx = Enumerable.Range(0, jobs.Count).Where(k => jobs[k].Pop == pop).ToList();
            output.WriteLine($"  {pop}: Malazan sides waving {idx.Count(k => res[k].First >= 0)} of {idx.Count}, waves {idx.Sum(k => res[k].Waves)}, "
                + $"Malazan destroyed {idx.Count(k => res[k].Fell >= 0)}, Whirlwind destroyed {idx.Count(k => res[k].WFell >= 0)}");
        }
    }
}
