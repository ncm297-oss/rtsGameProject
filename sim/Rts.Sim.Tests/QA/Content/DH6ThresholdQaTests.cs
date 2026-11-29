using Rts.Sim.Ai;
using Rts.Sim.Data;
using Xunit.Abstractions;

namespace Rts.Sim.Tests.QA.Content;

/// <summary>
/// QA for D-H6 (session 2026-10-18-1236): BUG-0982's "keep 18" decision re-measured on two seeds the developer did not
/// pick (the 4th and 5th smallest in 1-500 making <c>cadre_rush</c> v <c>raider_rush</c>; the dev used 7, 8, 14), the
/// same thresholds (18 / 16 / 14, cost the floor of the Age I mix at that pop) and the same Producer rule extended to all
/// five seeds; Easy's opening read from the built simulation, not from the test-side pick helper; and the KnownBeatenAlive
/// pattern (<c>crossbow_push</c> v <c>raider_rush</c>) looked for on that pairing's 4th and 5th seeds (seed 25 showed it
/// from M5-4g to M5-4d as a named allowance, BUG-1010; taken out by D-R33).
/// </summary>
public class DH6ThresholdQaTests
{
    private const int Tps = SimConstants.TicksPerSecond;
    private const int Ticks = 24_000;
    private readonly ITestOutputHelper _out;

    public DH6ThresholdQaTests(ITestOutputHelper output) => _out = output;

    private static List<ulong> PairSeeds(int malazan, int whirlwind, int count)
    {
        var seeds = new List<ulong>();
        for (ulong s = 1; s <= 500 && seeds.Count < count; s++)
            if (Rts.Sim.Tests.Content.AiOpeningSeeds.Pick(s, 0, AiDifficulty.Normal) == malazan
                && Rts.Sim.Tests.Content.AiOpeningSeeds.Pick(s, 1, AiDifficulty.Normal) == whirlwind) seeds.Add(s);
        Assert.Equal(count, seeds.Count);
        return seeds;
    }

    /// <summary>
    /// The developer's three seeds plus the 4th and 5th: per threshold and seed, the Malazan first wave, Age II and defeat.
    /// Asserts the rule (lowest of 16 / 14 at which seed 8 waves, no seed standing at 20:00 at 18 is defeated, and Age II on
    /// every seed is at most 60 s later than at 18, else 18) still picks the shipped number, and prints whether the new seeds
    /// alone would argue otherwise. D33 (2026-11-17, BUG-1524): the "no seed lost" test is D33's re-statement of the rule
    /// (D-H6's rule picked 14 since the sim's M6-S10, where seed 8 falls), and the shipped number is 16 since D33; the row
    /// keeps its name ("KeepEighteen" was D-H6's decision) so its history stays findable. D40 (2026-11-28, on <c>bb17bf3b</c>,
    /// BUG-1851, un-skipped): since the sim's M6-S14 D33's rule over five seeds picked 18 while the file ships 16, held by the
    /// allowance <c>Bug1851RuleAgainstFile</c>. D42 (2026-11-29, BUG-1851 and BUG-1963 closed): the rule is the re-stated one
    /// (<c>Content/CadreRushRule</c>), its threshold table these five seeds and its 18 pairing matches malazan.md's; the row
    /// asserts that its pick is the shipped value, and pins malazan.md's sentence on the 4th and 5th seeds and its five-seed
    /// pick to this run.
    /// </summary>
    [Fact]
    [Trait("Category", "Stress")]
    public void Bug0982_KeepEighteen_HoldsOnTwoMoreSeeds()
    {
        List<ulong> all = PairSeeds(2, 1, 5);
        Assert.Equal(new ulong[] { 7, 8, 14 }, all.Take(3));
        ulong[] seeds = all.ToArray();
        int[] pops = { 18, 16, 14 };
        int malazan = TestSim.Data.FindFaction("malazan");
        AiOpening shipped = TestSim.Data.Ai[malazan].Openings[2];
        Assert.Equal("cadre_rush", shipped.Id);
        // The description's number is the shipped wave pop (the brief's "description == attack.minArmyPop").
        Assert.Contains($"The first wave waits for {shipped.AttackMinHalfPop / 2} army pop.", shipped.Description);
        // D33 (2026-11-17): 16 pop / 1,184 (was 18 / 1,332, D21's number kept by D-H6). D40: the shipped pop is asserted once,
        // by BUG-1851's allowance at the end (its Ships side), so a forged file reaches the allowance; the cost is D21's rule below.
        double perPop = 0, weight = 0;
        AiComposition one = shipped.Compositions[0];
        for (int k = 0; k < one.Units.Length; k++)
        {
            UnitDef u = TestSim.Data.Units[one.Units[k]];
            weight += one.Weights[k];
            perPop += one.Weights[k] * (u.CostGold + u.CostWood) / (u.HalfPop / 2.0);
        }
        perPop /= weight;
        Assert.Equal(1332, (int)Math.Floor(perPop * 18));
        Assert.Equal(shipped.AttackMinCost, (int)Math.Floor(perPop * shipped.AttackMinHalfPop / 2));
        var waved = new int[pops.Length, seeds.Length];
        var ageTwo = new int[pops.Length, seeds.Length];
        var fell = new int[pops.Length, seeds.Length];
        var peaks = new int[pops.Length, seeds.Length];
        for (int i = 0; i < pops.Length; i++)
        {
            int pop = pops[i], cost = (int)Math.Floor(perPop * pop);
            GameData data = AiScenes.DataWithAi("malazan", root =>
                AiScenes.Opening(root, 2)["attack"] = new System.Text.Json.Nodes.JsonObject { ["minArmyPop"] = pop, ["minArmyCost"] = cost });
            for (int j = 0; j < seeds.Length; j++)
            {
                Simulation sim = Rts.Sim.Tests.Content.AiSpendingReportTests.MenuMap(AiScenes.Seats(AiDifficulty.Normal, SeatController.Ai, SeatController.Ai), seeds[j], data);
                Assert.Equal((2, 1), (sim.AiOpening(0), sim.AiOpening(1)));
                (waved[i, j], ageTwo[i, j], fell[i, j]) = (-1, -1, -1);
                int peak = 0;
                for (int t = 0; t < Ticks; t++)
                {
                    sim.Tick();
                    if (t % 20 == 0) peak = Math.Max(peak, ArmyHalfPop(sim, 0));
                    if (waved[i, j] < 0 && sim.AiOf(0)!.Board.WavesStarted > 0) waved[i, j] = sim.TickNumber;
                    if (ageTwo[i, j] < 0 && sim.World.Age(0) >= 2) ageTwo[i, j] = sim.TickNumber;
                    if (fell[i, j] < 0 && sim.World.IsDefeated(0)) fell[i, j] = sim.TickNumber;
                }
                peaks[i, j] = peak;
                _out.WriteLine($"| {pop} / {cost} | {seeds[j]} | {Sec(waved[i, j])} ({sim.AiOf(0)!.Board.WavesStarted}) | {Sec(ageTwo[i, j])} | {Sec(fell[i, j])} | {peak / 2.0} | whirlwind waves {sim.AiOf(1)!.Board.WavesStarted}, defeated {Sec(sim.World.IsDefeated(1) ? 0 : -1)}");
            }
        }
        // D42 (BUG-1851, BUG-1963): the re-stated rule (Content/CadreRushRule, docs/01 2026-11-28 (f) (4)) with these five
        // seeds as its threshold table and the 18 pairing matches read from malazan.md. Was D33's rule over the five seeds
        // ("no seed standing at 18 defeated" in place of the pairing count), held by BUG-1851's allowance from D40 to D42.
        var table = new List<Rts.Sim.Tests.Content.CadreRushRule.ThresholdRow>();
        for (int i = 0; i < pops.Length; i++)
            for (int j = 0; j < seeds.Length; j++)
                table.Add(new(AiDifficulty.Normal, pops[i], seeds[j], waved[i, j] >= 0, ageTwo[i, j] < 0 ? -1 : ageTwo[i, j] / Tps, fell[i, j] < 0 ? -1 : fell[i, j] / Tps));
        string[] lines = Rts.Sim.Tests.Content.PageTables.FactionLines("malazan");
        var pairs = Rts.Sim.Tests.Content.CadreRushRule.NormalPairRows(lines).Concat(Rts.Sim.Tests.Content.CadreRushRule.HardPairRows(lines)).ToList();
        foreach (int pop in pops)
        {
            var v = Rts.Sim.Tests.Content.CadreRushRule.Test(pop, table, pairs);
            _out.WriteLine($"  {pop} pop over 5 seeds: seed 8 waves {v.SeedEightWaves}; Age II within 60 s on every seed {v.AgeTwoInTime}; Malazan sides destroyed over the 18 pairing matches {v.Destroyed} against {v.DestroyedAtEighteen}; passes {v.Passes}");
        }
        int pick = Rts.Sim.Tests.Content.CadreRushRule.Pick(shipped.AttackMinHalfPop / 2, table, pairs);
        // Would the new seeds alone change anything? (a lower threshold makes a seed wave that never waved at 18)
        for (int i = 1; i < pops.Length; i++)
            for (int j = 3; j < seeds.Length; j++)
                if (waved[0, j] < 0 && waved[i, j] >= 0)
                    _out.WriteLine($"  NOTE: seed {seeds[j]} sends no wave at 18 but does at {pops[i]}");
        _out.WriteLine($"  rule over 5 seeds picks {pick}; shipped {shipped.AttackMinHalfPop / 2}");
        // D40 (BUG-1851): the page's sentence on the 4th and 5th seeds is this run's (every threshold gives the same cells, or
        // the sentence's "at every threshold" is false), and so is its five-seed pick.
        for (int i = 1; i < pops.Length; i++)
            for (int j = 3; j < seeds.Length; j++)
                Assert.True((waved[i, j], ageTwo[i, j], fell[i, j], peaks[i, j]) == (waved[0, j], ageTwo[0, j], fell[0, j], peaks[0, j]),
                    $"seed {seeds[j]} at {pops[i]} pop differs from 18: malazan.md's 'at every threshold' sentence on the 4th and 5th seeds must be re-written");
        string page = System.Text.RegularExpressions.Regex.Replace(string.Join(" ", Rts.Sim.Tests.Content.PageTables.FactionLines("malazan").Select(l => l.Trim())), @"\s+", " ");
        Assert.True(waved[0, 3] < 0 && ageTwo[0, 3] < 0 && fell[0, 3] >= 0 && waved[0, 4] < 0 && ageTwo[0, 4] >= 0 && fell[0, 4] >= 0,
            "the sentence's shape (seed 18: no wave, no Age II, destroyed; seed 23: no wave, Age II, destroyed) no longer holds: re-write it");
        Assert.Contains($"at every threshold seed {seeds[3]} sends no wave, never reaches Age II and is destroyed at {Sec(fell[0, 3])} (peak {peaks[0, 3] / 2.0} pop), "
            + $"and seed {seeds[4]} sends no wave, reaches Age II at {Sec(ageTwo[0, 4])} and is destroyed at {Sec(fell[0, 4])} (peak {peaks[0, 4] / 2.0}). "
            + $"The re-stated rule over all five seeds picks {pick} ", page, StringComparison.Ordinal);
        Rts.Sim.Tests.Content.CadreRushRule.AssertPickIsShipped(pick, shipped, "QA's five seeds and the 18 pairing matches");
    }

    /// <summary>Easy picks opening 0 on both seats for seeds 1-50, read from the constructed simulation (the AI's own pick), not the test-side mirror.</summary>
    [Fact]
    public void Easy_PicksOpeningZero_InTheBuiltSimulation_Seeds1To50()
    {
        for (ulong seed = 1; seed <= 50; seed++)
        {
            Simulation sim = AiScenes.Flat(AiScenes.Seats(AiDifficulty.Easy, SeatController.Ai, SeatController.Ai), seed: seed);
            Assert.True(sim.AiOpening(0) == 0 && sim.AiOpening(1) == 0, $"seed {seed}: Easy picked {sim.AiOpening(0)} / {sim.AiOpening(1)}");
            for (int p = 0; p < 2; p++) Assert.Equal(sim.AiOpening(p), Rts.Sim.Tests.Content.AiOpeningSeeds.Pick(seed, p, AiDifficulty.Easy));
        }
    }

    /// <summary>
    /// The beaten-but-alive pattern (<c>crossbow_push</c> v <c>raider_rush</c>, seed 19 = the 3rd seed): the pairing's 4th
    /// and 5th seeds, printed (first wave, defeat, peak army, standing at 20:00). Fails only on the existing rule (no wave
    /// and not defeated), except for the seeds named in <see cref="KnownBeatenAlive"/>, so a further unlisted case shows here.
    /// </summary>
    [Fact]
    [Trait("Category", "Stress")]
    public void CrossbowPushVersusRaiderRush_FourthAndFifthSeeds()
    {
        List<ulong> seeds = PairSeeds(1, 1, 5);
        Assert.Equal(19UL, seeds[2]);
        Assert.Equal(25UL, seeds[3]);
        var bad = new List<string>();
        foreach (ulong seed in seeds.Skip(3))
        {
            Simulation sim = Rts.Sim.Tests.Content.AiSpendingReportTests.MenuMap(AiScenes.Seats(AiDifficulty.Normal, SeatController.Ai, SeatController.Ai), seed);
            Assert.Equal((1, 1), (sim.AiOpening(0), sim.AiOpening(1)));
            int first = -1, fell = -1, peak = 0;
            for (int t = 0; t < Ticks; t++)
            {
                sim.Tick();
                if (first < 0 && sim.AiOf(0)!.Board.WavesStarted > 0) first = sim.TickNumber;
                if (fell < 0 && sim.World.IsDefeated(0)) fell = sim.TickNumber;
                if (t % 20 == 0) peak = Math.Max(peak, ArmyHalfPop(sim, 0));
            }
            _out.WriteLine($"seed {seed}: crossbow_push first wave {Sec(first)} ({sim.AiOf(0)!.Board.WavesStarted}), defeated {Sec(fell)}{(fell >= 0 ? $" (tick {fell})" : "")}, peak {peak / 2.0}, at 20:00 pop {sim.World.HalfPop[0] / 2.0}; raider_rush waves {sim.AiOf(1)!.Board.WavesStarted}");
            bool known = Array.IndexOf(KnownBeatenAlive, seed) >= 0;
            if (first < 0 && fell < 0)
            {
                if (known) _out.WriteLine($"  KNOWN (BUG-1010): seed {seed} crossbow_push sent no wave and was beaten but not defeated; see KnownBeatenAlive");
                else bad.Add($"seed {seed}: crossbow_push no wave and not defeated");
            }
            else if (known) _out.WriteLine($"  the known case seed {seed} now passes the rule: take it out of KnownBeatenAlive (BUG-1010)");
        }
        Assert.True(bad.Count == 0, string.Join("\n", bad));
    }

    /// <summary>
    /// The pairing's seeds (here the 4th and 5th) where <c>crossbow_push</c> may send no wave and still stand at 20:00, named
    /// instead of loosening the rule. Empty since D-R33 (2026-11-07, BUG-1110): the one entry, seed 25 (D-R32, 2026-10-26,
    /// BUG-1010: no wave, army peak 12 pop, down to 1 pop but standing at 20:00 through D-H7's re-measure on 2026-11-06),
    /// passes the rule since M5-4d (the AI hunts the last units once it knows no enemy building). Re-measured on
    /// <c>af7047b</c>: the run printed "the known case seed 25 now passes the rule: take it out of KnownBeatenAlive
    /// (BUG-1010)"; the side still sends no wave (peak 12 pop, <c>raider_rush</c> 2 waves) and is defeated at 12:34
    /// (tick 15,084), so "falls to the raider rush without attacking" still holds (since the sim's M5-4d slice 2, re-run
    /// by QA in D-R34 on 2026-11-07: still no wave, defeated at 12:33, tick 15,068). With the entry out, the row fails again
    /// if a later change leaves the side standing without a wave. The 3rd seed, 19, was <c>D21OpeningsQaTests.KnownBeatenAlive</c>'s
    /// entry, taken out the same way.
    /// </summary>
    private static readonly ulong[] KnownBeatenAlive = { };

    private static int ArmyHalfPop(Simulation sim, int player)
    {
        var u = sim.World.Units;
        int army = 0;
        for (int s = 0; s < u.Capacity; s++)
            if (u.Alive[s] && u.Owner[s] == player && sim.World.Data.Units[u.TypeId[s]].Slot != UnitSlot.Worker) army += sim.World.Data.Units[u.TypeId[s]].HalfPop;
        return army;
    }

    private static string Sec(int tick) => tick < 0 ? "never" : $"{tick / Tps / 60}:{tick / Tps % 60:00}";
}
