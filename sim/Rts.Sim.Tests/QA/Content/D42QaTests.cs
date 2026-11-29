using System.Text.Json.Nodes;
using Rts.Sim.Ai;
using Rts.Sim.Data;
using Rts.Sim.Save;
using Rts.Sim.Tests.Content;
using Rts.Sim.Tests.Save;
using Xunit.Abstractions;

namespace Rts.Sim.Tests.QA.Content;

/// <summary>
/// QA D42 (session 2026-11-28-2357, data track, QA standard). Checks of D42 from QA's side that run in the default loop:
/// <list type="bullet">
/// <item>The diff base's Teblor lists (the D37 fixtures put back on a shipped copy) are rebuilt and differ in hash from the
/// shipped data and the golden header; a save made on them with a Teblor AI seat is refused <c>DataMismatch</c> by the
/// branch, never thrown, and loads on the rebuilt base data (focus 6).</item>
/// <item>The shipped lists differ from the base lists in exactly the steps the review table names, by exactly those values
/// (focus 5: the review table against the diff).</item>
/// <item>The re-stated "Fast Age II" rule re-implemented independently from docs/01 2026-11-28 (f) (4)'s words and compared
/// with <see cref="CadreRushRule"/> on malazan.md's tables (both readings of "the threshold table") and on 4,000 seeded random
/// tables (focus 4: does the rule's test really compute the pick).</item>
/// </list>
/// </summary>
public class D42QaTests(ITestOutputHelper output)
{
    private static readonly string[] Keys = { "easy", "normal", "hard" };

    /// <summary>The diff base's Teblor data: the shipped files with the three lists put back to the D37 fixtures (D38's lists).</summary>
    private static readonly Lazy<GameData> s_base = new(() => AiScenes.DataWithAi("teblor", root =>
    {
        JsonObject o = root["openings"]![0]!.AsObject();
        o["buildOrder"] = D37TeblorFixtureTests.Fixture("normal")["buildOrder"]!.DeepClone();
        o["buildOrders"]!["easy"] = D37TeblorFixtureTests.Fixture("easy")["buildOrder"]!.DeepClone();
        o["buildOrders"]!["hard"] = D37TeblorFixtureTests.Fixture("hard")["buildOrder"]!.DeepClone();
    }));

    internal static GameData BaseData => s_base.Value;

    private static string GoldenHeader() =>
        File.ReadAllText(Path.Combine(TestDataDir.RepoRoot(), "sim", "Rts.Sim.Tests", "Replays", "cross_map_seed1.replay"));

    [Fact]
    public void TheRebuiltBaseData_DiffersFromTheShipped_AndTheGoldenHeaderIsTheShipped()
    {
        ulong b = BaseData.ContentHash(), s = TestSim.Data.ContentHash();
        output.WriteLine($"base copy {b:X16}, shipped {s:X16}");
        Assert.NotEqual(b, s);
        string golden = GoldenHeader();
        Assert.Contains("data-hash " + s.ToString("X16"), golden);
        Assert.DoesNotContain("data-hash " + b.ToString("X16"), golden);
        int t = BaseData.FindFaction("teblor");
        foreach (AiDifficulty x in Enum.GetValues<AiDifficulty>())
            Assert.False(BaseData.Ai[t].Openings[0].BuildOrderFor(x).SequenceEqual(TestSim.Data.Ai[t].Openings[0].BuildOrderFor(x)), $"{x}: the base list is the shipped list");
    }

    [Theory]
    [InlineData(AiDifficulty.Easy)]
    [InlineData(AiDifficulty.Normal)]
    [InlineData(AiDifficulty.Hard)]
    public void ASaveFromTheBase_WithATeblorAiSeat_IsRefusedDataMismatch_NotThrown_AndLoadsOnTheBase(AiDifficulty x)
    {
        GameData d = BaseData;
        PlayerSeat[] seats = { new(d.FindFaction("teblor"), SeatController.Ai, x), new(d.FindFaction("malazan"), SeatController.Ai, x) };
        Simulation sim = AiScenes.Generated(seats, 1, false, out _, data: d);
        Assert.Equal("standard", sim.AiOf(0)!.Opening.Id);
        // 9:40: past the 8:00 / 8:45 / 9:00 / 9:30 steps that moved, so the stored step board is at work.
        while (sim.TickNumber < 11_600) sim.Tick();
        byte[] bytes = SaveTestRun.Save(sim);
        SaveError onBranch = SaveError.None;
        Exception? thrown = Record.Exception(() => onBranch = SaveTestRun.TryLoad(TestSim.Data, bytes));
        output.WriteLine($"{x}: save at {sim.TickNumber}, {bytes.Length} bytes: on the branch {onBranch}, thrown {thrown?.GetType().Name ?? "none"}");
        Assert.Null(thrown);
        Assert.Equal(SaveError.DataMismatch, onBranch);
        using (var ms = new MemoryStream(bytes))
        {
            Assert.False(Simulation.TryLoad(TestSim.Data, ms, out Simulation? none, out SaveError e));
            Assert.Null(none);
            Assert.Equal(SaveError.DataMismatch, e);
        }
        Simulation back = SaveTestRun.Load(d, bytes);
        Assert.Equal(sim.StateHash(), back.StateHash());
        for (int i = 0; i < 200; i++) { sim.Tick(); back.Tick(); }
        Assert.Equal(sim.StateHash(), back.StateHash());
    }

    /// <summary>A save made on the branch is refused by the base data too (the refusal is both ways, the hash not the file).</summary>
    [Fact]
    public void ASaveFromTheBranch_IsRefusedByTheBase()
    {
        GameData d = TestSim.Data;
        PlayerSeat[] seats = { new(d.FindFaction("teblor"), SeatController.Ai, AiDifficulty.Normal), new(d.FindFaction("whirlwind"), SeatController.Ai, AiDifficulty.Normal) };
        Simulation sim = AiScenes.Generated(seats, 2, false, out _, data: d);
        while (sim.TickNumber < 2_000) sim.Tick();
        byte[] bytes = SaveTestRun.Save(sim);
        Assert.Equal(SaveError.DataMismatch, SaveTestRun.TryLoad(BaseData, bytes));
        Assert.Equal(sim.StateHash(), SaveTestRun.Load(d, bytes).StateHash());
    }

    /// <summary>
    /// The shipped lists against the base lists (the D37 fixtures), step by step: exactly the steps the review table names
    /// change, to exactly its values; every other step and every other field of the opening is byte-equal.
    /// </summary>
    [Fact]
    public void TheShippedLists_DifferFromTheBase_InExactlyTheReviewTablesSteps()
    {
        // (difficulty, 1-based step, trigger kind, new value, old value), from the developer's report / review table.
        var expected = new (string Key, int Step, string Kind, int Now, int Was)[]
        {
            ("easy", 6, "pop", 12, 11),
            ("normal", 19, "time", 630, 600),  // Bloodwood Carver
            ("normal", 23, "time", 570, 540),  // Breakers Hall
            ("normal", 24, "time", 525, 480),  // expand
            ("normal", 26, "time", 570, 540),  // Shamans' Circle
            ("hard", 6, "pop", 12, 11),
            ("hard", 25, "time", 540, 600),    // Stables
        };
        JsonObject file = TeblorOpeningVariantsReportTests.Shipped();
        var seen = new List<string>();
        foreach (string key in Keys)
        {
            JsonArray now = D38TeblorOrders.ListOf(file, key), was = D37TeblorFixtureTests.Fixture(key)["buildOrder"]!.AsArray();
            Assert.Equal(was.Count, now.Count);
            for (int i = 0; i < now.Count; i++)
            {
                if (JsonNode.DeepEquals(now[i], was[i])) continue;
                JsonObject n = now[i]!.AsObject(), w = was[i]!.AsObject();
                // Only the trigger moved: the same action, id, count and switches.
                foreach (var (f, v) in w) if (f != "at") Assert.True(JsonNode.DeepEquals(v, n[f]), $"{key} step {i + 1}: '{f}' changed");
                Assert.Equal(w.Count, n.Count);
                string kind = n["at"]!.AsObject().Single().Key;
                Assert.Equal(w["at"]!.AsObject().Single().Key, kind);
                seen.Add($"{key} {i + 1} {kind} {(int)n["at"]![kind]!} was {(int)w["at"]![kind]!}");
            }
        }
        output.WriteLine(string.Join("\n", seen));
        Assert.Equal(expected.Select(e => $"{e.Key} {e.Step} {e.Kind} {e.Now} was {e.Was}"), seen);
        // Every field but the lists is the base's (name, description, compositions, attack).
        foreach (var (f, v) in D37TeblorFixtureTests.Fixture("normal"))
            if (f != "buildOrder") Assert.True(JsonNode.DeepEquals(v, file[f]), $"{f} changed");
    }

    // ------------------------------------------------------------------ the rule, re-implemented

    /// <summary>
    /// docs/01 2026-11-28 (f) (4), as QA reads its words, written without <see cref="CadreRushRule"/>: a threshold passes
    /// when (a) every seed-8 row of the threshold rows at it waved, (b) every threshold row's Age II at it is at most 60 s
    /// later than the same difficulty and seed's at 18 (a row that never reaches it while 18 does fails; a seed 18 never
    /// reaches is not read), and (c) the pairing rows lose at most one more Malazan side at it than at 18. The shipped value
    /// stays while it passes; else the lowest of {14, 16} that passes; else 18.
    /// </summary>
    private static int QaPick(int shipped, IReadOnlyList<CadreRushRule.ThresholdRow> table, IReadOnlyList<CadreRushRule.PairRow> pairs)
    {
        bool Passes(int pop)
        {
            bool eight = false, allEight = true;
            foreach (var r in table)
                if (r.Pop == pop && r.Seed == 8) { eight = true; allEight &= r.Waved; }
            if (!eight || !allEight) return false;
            foreach (var r18 in table)
            {
                if (r18.Pop != 18 || r18.AgeTwoSec < 0) continue;
                foreach (var r in table)
                    if (r.Pop == pop && r.Diff == r18.Diff && r.Seed == r18.Seed && (r.AgeTwoSec < 0 || r.AgeTwoSec - r18.AgeTwoSec > 60)) return false;
            }
            int lost = 0, lost18 = 0;
            foreach (var p in pairs)
            {
                if (!p.MalazanDestroyed) continue;
                if (p.Pop == pop) lost++;
                if (p.Pop == 18) lost18++;
            }
            return lost - lost18 <= 1;
        }
        if (Passes(shipped)) return shipped;
        if (Passes(14)) return 14;
        if (Passes(16)) return 16;
        return 18;
    }

    [Fact]
    public void TheRulesPick_FromThePage_BothReadings_IsQasPick()
    {
        string[] lines = PageTables.FactionLines("malazan");
        AiOpening cadre = TestSim.Data.Ai[TestSim.Data.FindFaction("malazan")].Openings.Single(o => o.Id == "cadre_rush");
        int ships = cadre.AttackMinHalfPop / 2;
        var normal = CadreRushRule.NormalThresholdRows(lines);
        var hard = CadreRushRule.HardThresholdRows(lines);
        var pairs = CadreRushRule.NormalPairRows(lines).Concat(CadreRushRule.HardPairRows(lines)).ToList();
        Assert.Equal(9, normal.Count);
        Assert.Equal(9, hard.Count);
        Assert.Equal(54, pairs.Count);
        // The seeds the rule reads: the threshold table's are raider_rush's 7, 8 and 14 on both difficulties; the pairing's nine.
        Assert.Equal(new ulong[] { 7, 8, 14 }, normal.Select(r => r.Seed).Distinct().OrderBy(s => s));
        Assert.Equal(new ulong[] { 7, 8, 14 }, hard.Select(r => r.Seed).Distinct().OrderBy(s => s));
        Assert.Equal(new ulong[] { 7, 8, 13, 14, 16, 17, 20, 24, 27 }, pairs.Select(r => r.Seed).Distinct().OrderBy(s => s));
        int normalOnly = QaPick(ships, normal, pairs), both = QaPick(ships, normal.Concat(hard).ToList(), pairs);
        output.WriteLine($"ships {ships}; the threshold table read as Normal's: QA {normalOnly}, CadreRushRule {CadreRushRule.Pick(ships, normal, pairs)}; "
            + $"as Normal's and Hard's: QA {both}, CadreRushRule {CadreRushRule.StrictPick(ships, normal.Concat(hard).ToList(), pairs)}");
        foreach (int pop in CadreRushRule.Thresholds)
        {
            int lost = pairs.Count(p => p.Pop == pop && p.MalazanDestroyed);
            output.WriteLine($"  {pop}: Normal seed 8 waves {normal.Single(r => r.Pop == pop && r.Seed == 8).Waved}, Hard seed 8 waves {hard.Single(r => r.Pop == pop && r.Seed == 8).Waved}, Malazan destroyed {lost} (Normal {pairs.Count(p => p.Pop == pop && p.Diff == AiDifficulty.Normal && p.MalazanDestroyed)})");
        }
        Assert.Equal(CadreRushRule.Pick(ships, normal, pairs), normalOnly);
        Assert.Equal(CadreRushRule.StrictPick(ships, normal.Concat(hard).ToList(), pairs), both);
        Assert.Equal(16, normalOnly);
        Assert.Equal(18, both);
        // If the file shipped 18 or 14 instead, what would each reading pick? (the "stays while it passes" clause)
        Assert.Equal(CadreRushRule.Pick(18, normal, pairs), QaPick(18, normal, pairs));
        Assert.Equal(CadreRushRule.Pick(14, normal, pairs), QaPick(14, normal, pairs));
        output.WriteLine($"  shipped 18 -> {QaPick(18, normal, pairs)}; shipped 14 -> {QaPick(14, normal, pairs)} (Normal's table)");
    }

    /// <summary>4,000 seeded random table pairs: <see cref="CadreRushRule.Pick"/> equals QA's reading on every one.</summary>
    [Fact]
    public void TheRulesPick_OnRandomTables_IsQasPick()
    {
        var rng = new Random(4242); // test-side only
        int[] pops = { 18, 16, 14 };
        ulong[] tseeds = { 7, 8, 14 };
        string[] ww = { "standard", "raider_rush", "holy_war" };
        var picks = new int[19];
        for (int k = 0; k < 4_000; k++)
        {
            bool withHard = rng.Next(2) == 0;
            var table = new List<CadreRushRule.ThresholdRow>();
            var pairs = new List<CadreRushRule.PairRow>();
            foreach (AiDifficulty x in new[] { AiDifficulty.Normal, AiDifficulty.Hard })
                foreach (int pop in pops)
                {
                    if (x == AiDifficulty.Normal || withHard)
                        foreach (ulong s in tseeds)
                        {
                            int age = rng.Next(10) == 0 ? -1 : 360 + rng.Next(200);
                            table.Add(new CadreRushRule.ThresholdRow(x, pop, s, rng.Next(4) != 0, age, rng.Next(3) == 0 ? 600 + rng.Next(600) : -1));
                        }
                    foreach (string w in ww)
                        for (ulong s = 0; s < 3; s++) pairs.Add(new CadreRushRule.PairRow(x, pop, w, 20 + s, rng.Next(5) == 0));
                }
            int shipped = pops[rng.Next(3)];
            int theirs = CadreRushRule.Pick(shipped, table, pairs), mine = QaPick(shipped, table, pairs);
            Assert.True(theirs == mine, $"case {k}: CadreRushRule {theirs}, QA {mine} (shipped {shipped}, hard rows {withHard})");
            picks[mine]++;
        }
        output.WriteLine($"picks: 14 x{picks[14]}, 16 x{picks[16]}, 18 x{picks[18]}");
        Assert.True(picks[14] > 0 && picks[16] > 0 && picks[18] > 0, "the random tables never reached one of the picks");
    }
}
