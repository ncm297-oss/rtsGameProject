using Rts.Sim.Ai;
using Rts.Sim.Data;
using Rts.Sim.Tests.Content;
using Xunit.Abstractions;

namespace Rts.Sim.Tests.QA.Content;

/// <summary>
/// QA for D21 (three named openings per faction, session 2026-10-18-0516). Content rules the loader does not check, read
/// from the shipped files: every opening can actually field its own army mix (a trainer for every unit stands in the order,
/// an Age I unit needs no Age II), every research step has a Forge built in the same order, the wave's cost is what the
/// Age I mix costs at that pop (a wave that can't be reached never leaves), the player-facing description quotes the
/// opening's own wave pop, names don't collide with a building's name, and Easy stays on opening 0. D40 (BUG-1840 item 3):
/// the step checks read the list each difficulty's seat plays (<see cref="AiOpening.BuildOrderFor"/>), not <c>buildOrder</c>.
/// The Stress rows replay every Malazan x Whirlwind pairing on its second- and third-smallest seeds (the report uses the
/// smallest; the third is D-H6's).
/// </summary>
public class D21OpeningsQaTests
{
    private readonly ITestOutputHelper _out;

    public D21OpeningsQaTests(ITestOutputHelper output) => _out = output;

    private static string[] Factions => ContentFactions.Keys; // D-R37: the data's factions, not a typed pair

    /// <summary>D21's opening count per faction, typed from its page; a faction the data adds fails naming this table.</summary>
    private static readonly Dictionary<string, int> OpeningCounts = new() { ["malazan"] = 3, ["whirlwind"] = 3, ["teblor"] = 1, ["shadow"] = 1 };

    public static TheoryData<string, int> AllOpenings()
    {
        var rows = new TheoryData<string, int>();
        foreach (string f in Factions)
            for (int i = 0; i < TestSim.Data.Ai[TestSim.Data.FindFaction(f)].Openings.Length; i++) rows.Add(f, i);
        return rows;
    }

    private static AiOpening Opening(string faction, int index) => TestSim.Data.Ai[TestSim.Data.FindFaction(faction)].Openings[index];

    /// <summary>
    /// D40 (BUG-1840 item 3): what a seat of each difficulty plays of <paramref name="o"/> (<see cref="AiOpening.BuildOrderFor"/>,
    /// the list <c>AiPlayer</c> resolves), never <c>buildOrder</c> alone: the Teblor <c>standard</c> ships <c>easy</c> and
    /// <c>hard</c> entries since D38, so a check on <c>buildOrder</c> alone skips two of the lists seats play.
    /// </summary>
    private static IEnumerable<(AiDifficulty Difficulty, System.Collections.Immutable.ImmutableArray<AiStep> Steps)> SeatLists(AiOpening o)
    {
        foreach (AiDifficulty x in Enum.GetValues<AiDifficulty>()) yield return (x, o.BuildOrderFor(x));
    }

    [Theory]
    [MemberData(nameof(ContentFactions.Theory), MemberType = typeof(ContentFactions))]
    public void EachFaction_ShipsThreeOpenings_StandardFirst_UniqueIdsAndNames(string faction)
    {
        AiDef ai = TestSim.Data.Ai[TestSim.Data.FindFaction(faction)];
        int n = ContentFactions.Typed(OpeningCounts, faction, "D21OpeningsQaTests.OpeningCounts");
        Assert.Equal(n, ai.Openings.Length);
        Assert.Equal("standard", ai.Openings[0].Id);
        Assert.Equal(n, ai.Openings.Select(o => o.Id).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(n, ai.Openings.Select(o => o.DisplayName).Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    /// <summary>The holy_camp rename's reason, as a rule: no opening is named like one of the faction's buildings or units.</summary>
    [Theory]
    [MemberData(nameof(AllOpenings))]
    public void OpeningName_IsNotABuildingOrUnitName(string faction, int index)
    {
        GameData d = TestSim.Data;
        int f = d.FindFaction(faction);
        string name = Opening(faction, index).DisplayName;
        foreach (BuildingDef b in d.Buildings)
            if (b.Faction == f) Assert.False(string.Equals(b.DisplayName, name, StringComparison.OrdinalIgnoreCase), $"{faction} opening {index} is named like the building {b.Key}");
        foreach (UnitDef u in d.Units)
            if (u.Faction == f) Assert.False(string.Equals(u.DisplayName, name, StringComparison.OrdinalIgnoreCase), $"{faction} opening {index} is named like the unit {u.Key}");
    }

    /// <summary>Every unit in either age's mix is the faction's own, has a trainer the opening builds (or the hall), and an Age I unit needs nothing of Age II.</summary>
    [Theory]
    [MemberData(nameof(AllOpenings))]
    public void EveryCompositionUnit_HasATrainerTheOpeningBuilds_AndFitsItsAge(string faction, int index)
    {
        GameData d = TestSim.Data;
        int f = d.FindFaction(faction);
        AiOpening o = Opening(faction, index);
        int ageTwo = Array.FindIndex(d.Techs.ToArray(), t => t.Key == "age_ii");
        Assert.True(ageTwo >= 0);
        foreach ((AiDifficulty x, var steps) in SeatLists(o))
        {
            var built = new HashSet<int>();
            foreach (AiStep s in steps)
                if (s.Action == AiStepAction.Build) built.Add(s.Target);
            CompositionsFit(d, f, o, x, built, ageTwo);
        }
    }

    /// <summary>The composition check on one seat's list (<paramref name="built"/>: the buildings its steps place).</summary>
    private static void CompositionsFit(GameData d, int f, AiOpening o, AiDifficulty x, HashSet<int> built, int ageTwo)
    {
        string faction = d.Factions[f].Key;
        foreach (AiComposition c in o.Compositions)
        {
            Assert.NotEmpty(c.Units);
            foreach (int u in c.Units)
            {
                UnitDef def = d.Units[u];
                Assert.True(def.Faction == f, $"{faction} {o.Id} age {c.Age}: {def.Key} is not the faction's");
                Assert.NotEqual(UnitSlot.Worker, def.Slot);
                BuildingDef trainer = d.Buildings[def.TrainedAtTypeId];
                Assert.True(trainer.Slot == BuildingSlot.TownHall || built.Contains(trainer.Id),
                    $"{faction} {o.Id} age {c.Age}: {def.Key} trains at {trainer.Key}, which the {x} seat's list never builds");
                if (c.Age == 1)
                {
                    Assert.DoesNotContain(ageTwo, def.RequiresTechs);
                    Assert.DoesNotContain(ageTwo, trainer.RequiresTechs);
                }
            }
        }
    }

    /// <summary>Every research step's tech is researched at a slot the order builds; every build / research requirement is met by an earlier step (or the start).</summary>
    [Theory]
    [MemberData(nameof(AllOpenings))]
    public void EveryStepRequirement_StandsEarlierInTheSameOrder(string faction, int index)
    {
        GameData d = TestSim.Data;
        AiOpening o = Opening(faction, index);
        foreach ((AiDifficulty x, var steps) in SeatLists(o)) RequirementsStandEarlier(d, faction, o, x, steps);
    }

    /// <summary>The requirement check on one seat's list.</summary>
    private static void RequirementsStandEarlier(GameData d, string faction, AiOpening o, AiDifficulty x, System.Collections.Immutable.ImmutableArray<AiStep> steps)
    {
        var buildings = new HashSet<int>();
        var techs = new HashSet<int>();
        foreach (BuildingDef b in d.Buildings)
            if (b.Faction == d.FindFaction(faction) && b.Slot == BuildingSlot.TownHall) buildings.Add(b.Id);
        for (int i = 0; i < steps.Length; i++)
        {
            AiStep s = steps[i];
            string at = $"{faction} {o.Id} ({x} seat's list) step {i + 1} ({s.TargetKey})";
            if (s.Action == AiStepAction.Build)
            {
                foreach (int t in d.Buildings[s.Target].RequiresTechs) Assert.True(techs.Contains(t), $"{at}: needs {d.Techs[t].Key}, not researched earlier");
                foreach (int b in d.Buildings[s.Target].RequiresBuildings) Assert.True(buildings.Contains(b), $"{at}: needs {d.Buildings[b].Key}, not built earlier");
                buildings.Add(s.Target);
            }
            else if (s.Action == AiStepAction.Research)
            {
                TechDef t = d.Techs[s.Target];
                foreach (int r in t.RequiresTechs) Assert.True(techs.Contains(r), $"{at}: needs {d.Techs[r].Key}, not researched earlier");
                Assert.True(buildings.Any(b => d.Buildings[b].Slot == t.ResearchedAtSlot), $"{at}: no {t.ResearchedAtSlot} built earlier");
                techs.Add(s.Target);
            }
        }
    }

    /// <summary>
    /// The shape the brief asks for: at most 40 steps, exactly one <c>expand</c>, house steps up to the cap and no house beyond
    /// 12 (the 12th house is the D15 C question; the measurement kept it).
    /// </summary>
    [Theory]
    [MemberData(nameof(AllOpenings))]
    public void Shape_AtMost40Steps_OneExpand_HousesThroughTheCap(string faction, int index)
    {
        GameData d = TestSim.Data;
        int f = d.FindFaction(faction);
        AiOpening o = Opening(faction, index);
        BuildingDef house = d.Buildings.Single(b => b.Faction == f && b.Slot == BuildingSlot.House);
        BuildingDef hall = d.Buildings.Single(b => b.Faction == f && b.Slot == BuildingSlot.TownHall);
        foreach ((AiDifficulty x, var steps) in SeatLists(o))
        {
            string who = $"{faction} {o.Id} ({x} seat's list)";
            Assert.InRange(steps.Length, 1, 40);
            Assert.True(steps.Count(s => s.Action == AiStepAction.Expand) == 1, $"{who}: {steps.Count(s => s.Action == AiStepAction.Expand)} expand steps");
            int houses = steps.Count(s => s.Action == AiStepAction.Build && s.Target == house.Id);
            int capHalf = hall.HalfPopProvided + houses * house.HalfPopProvided;
            _out.WriteLine($"{who}: {houses} houses, cap from the hall and houses {capHalf / 2.0} of {d.Rules.HalfPopCap / 2.0}");
            Assert.True(capHalf >= d.Rules.HalfPopCap, $"{who}: houses reach only {capHalf / 2.0} pop");
            Assert.True(houses <= 12, $"{who}: {houses} house steps");
            // Every pop-triggered house is due before the cap it leads to: a house at pop p is due while the cap is above p.
            int cap = hall.HalfPopProvided;
            foreach (AiStep s in steps)
            {
                if (s.Action != AiStepAction.Build || s.Target != house.Id || s.Trigger != AiStepTrigger.Pop) continue;
                Assert.True(s.At <= cap, $"{who}: a house at pop {s.At / 2.0} can't come due with the cap at {cap / 2.0}");
                cap += house.HalfPopProvided;
            }
        }
    }

    /// <summary>
    /// D40 (BUG-1840 item 3): the static checks above read every list a seat plays: each shipped opening's
    /// <c>buildOrders</c> entries are among <see cref="SeatLists"/>, and the Teblor <c>standard</c> (entries for Easy and
    /// Hard since D38) gives three different lists, so a check that went back to <c>buildOrder</c> alone would miss two.
    /// </summary>
    [Fact]
    public void SeatLists_HoldEveryEntry_TheTeblorStandardsThree()
    {
        foreach (string faction in Factions)
            foreach (AiOpening o in TestSim.Data.Ai[TestSim.Data.FindFaction(faction)].Openings)
            {
                var lists = SeatLists(o).Select(l => l.Steps).ToList();
                foreach (var entry in o.BuildOrders)
                    if (entry.Length > 0) Assert.True(lists.Any(l => l == entry), $"{faction} {o.Id}: a buildOrders entry no seat's list reads");
            }
        AiOpening teblor = Opening("teblor", 0);
        Assert.Equal(3, SeatLists(teblor).Select(l => l.Steps).Distinct().Count());
    }

    /// <summary>
    /// The wave can be reached: <c>minArmyCost</c> is at most what <c>minArmyPop</c> of the Age I mix costs (compositions are
    /// by pop) and not far under it (a cost far below the pop's makes the cost meaningless).
    /// </summary>
    [Theory]
    [MemberData(nameof(AllOpenings))]
    public void WaveCost_IsTheAgeOneMixCostAtTheWavePop(string faction, int index)
    {
        GameData d = TestSim.Data;
        AiOpening o = Opening(faction, index);
        AiComposition one = o.Compositions[0];
        Assert.Equal(1, one.Age);
        double weight = 0, perPop = 0;
        for (int k = 0; k < one.Units.Length; k++)
        {
            UnitDef u = d.Units[one.Units[k]];
            weight += one.Weights[k];
            perPop += one.Weights[k] * (u.CostGold + u.CostWood) / (u.HalfPop / 2.0);
        }
        perPop /= weight;
        double atPop = perPop * o.AttackMinHalfPop / 2.0;
        _out.WriteLine($"{faction} {o.Id}: wave {o.AttackMinHalfPop / 2.0} pop / {o.AttackMinCost}; the Age I mix costs {perPop:0.00} a pop, {atPop:0.0} at the wave pop");
        Assert.True(o.AttackMinCost <= Math.Ceiling(atPop), $"{faction} {o.Id}: minArmyCost {o.AttackMinCost} above the mix's {atPop:0.0} at {o.AttackMinHalfPop / 2.0} pop");
        Assert.True(o.AttackMinCost >= 0.9 * atPop, $"{faction} {o.Id}: minArmyCost {o.AttackMinCost} far under the mix's {atPop:0.0}");
    }

    /// <summary>The player-facing description quotes the wave pop ("… 16 army pop"): it must be the opening's own number.</summary>
    [Theory]
    [MemberData(nameof(AllOpenings))]
    public void Description_QuotesTheOpeningsOwnWavePop(string faction, int index)
    {
        AiOpening o = Opening(faction, index);
        Assert.InRange(o.DisplayName.Length, 1, 40);
        Assert.InRange(o.Description.Length, 1, 200);
        Assert.Contains($"{o.AttackMinHalfPop / 2} army pop", o.Description);
    }

    /// <summary>Easy keeps opening 0 on both seats, seeds 1-50; Normal and Hard reach all three openings for both seats in 1-50.</summary>
    [Fact]
    public void Easy_AlwaysStandard_NormalAndHard_ReachEveryOpening()
    {
        for (int p = 0; p < 2; p++)
        {
            var normal = new HashSet<int>();
            var hard = new HashSet<int>();
            for (ulong seed = 1; seed <= 50; seed++)
            {
                Assert.Equal(0, Rts.Sim.Tests.Content.AiOpeningSeeds.Pick(seed, p, AiDifficulty.Easy));
                normal.Add(Rts.Sim.Tests.Content.AiOpeningSeeds.Pick(seed, p, AiDifficulty.Normal));
                hard.Add(Rts.Sim.Tests.Content.AiOpeningSeeds.Pick(seed, p, AiDifficulty.Hard));
            }
            Assert.Equal(new[] { 0, 1, 2 }, normal.OrderBy(x => x));
            Assert.Equal(new[] { 0, 1, 2 }, hard.OrderBy(x => x));
        }
    }

    /// <summary>
    /// The 9 pairings again on a second seed each (the second-smallest in 1-500 making the pair; the report used the
    /// smallest): two Normal AI seats on the menu's map for 20 minutes, both send a wave. A side defeated without a wave
    /// still passes, printed with the bug that covers it (<see cref="DefeatedWithoutAWave"/>): BUG-0982 was settled by
    /// measurement as "keep 18" (D-H6; the malazan page's "This opening can fall to a rush without ever attacking", and the
    /// section "Fast Age II against the raider rush (BUG-0982, D-H6, 2026-10-18)"), so <c>cadre_rush</c> v
    /// <c>raider_rush</c> seed 8 dies with no wave by design; BUG-1010 tracks that pattern on every Malazan opening. The row
    /// turns strict (<c>first[p] &gt;= 0</c>) only if a later change makes those openings wave under pressure. Since D-R32
    /// (2026-10-26) each run also pins its cells of both pages' Age II tables
    /// (<c>Content/AiOpeningPairsReportTests.AssertAgeTwoCells</c>).
    /// </summary>
    [Theory]
    [Trait("Category", "Stress")]
    [MemberData(nameof(Pairs))]
    public void EveryPairing_SecondSeed_BothSidesWaveIn20Minutes(int malazan, int whirlwind) => BothSidesWave(malazan, whirlwind, 2);

    /// <summary>
    /// D-H6: the same on a third seed per pairing (the third-smallest in 1-500), with the same allowance as the second (see
    /// there), plus any case named in <see cref="KnownBeatenAlive"/> (none since D34).
    /// </summary>
    [Theory]
    [Trait("Category", "Stress")]
    [MemberData(nameof(Pairs))]
    public void EveryPairing_ThirdSeed_BothSidesWaveIn20Minutes(int malazan, int whirlwind) => BothSidesWave(malazan, whirlwind, 3);

    /// <summary>The pairing's <paramref name="nth"/>-smallest seed in 1-500, 20 minutes Normal v Normal; prints each side's opening, first wave, Age II, defeat and peak army.</summary>
    private void BothSidesWave(int malazan, int whirlwind, int nth)
    {
        ulong seed = 0;
        int found = 0;
        for (ulong s = 1; s <= 500 && found < nth; s++)
            if (Rts.Sim.Tests.Content.AiOpeningSeeds.Pick(s, 0, AiDifficulty.Normal) == malazan && Rts.Sim.Tests.Content.AiOpeningSeeds.Pick(s, 1, AiDifficulty.Normal) == whirlwind) { seed = s; found++; }
        Assert.Equal(nth, found);
        Simulation sim = Rts.Sim.Tests.Content.AiSpendingReportTests.MenuMap(AiScenes.Seats(AiDifficulty.Normal, SeatController.Ai, SeatController.Ai), seed);
        Assert.Equal((malazan, whirlwind), (sim.AiOpening(0), sim.AiOpening(1)));
        var first = new[] { -1, -1 };
        var fell = new[] { -1, -1 };
        var ageTwo = new[] { -1, -1 };
        var peakArmy = new int[2];
        var defending = new int[2];
        for (int t = 0; t < 24_000; t++)
        {
            sim.Tick();
            for (int p = 0; p < 2; p++)
            {
                if (sim.TickNumber % sim.AiOf(p)!.ThinkTicks == 0 && sim.AiOf(p)!.Board.Defending) defending[p]++;
                if (first[p] < 0 && sim.AiOf(p)!.Board.WavesStarted > 0) first[p] = sim.TickNumber;
                if (fell[p] < 0 && sim.World.IsDefeated(p)) fell[p] = sim.TickNumber;
                if (ageTwo[p] < 0 && sim.World.Age(p) >= 2) ageTwo[p] = sim.TickNumber;
            }
            if (t % 20 == 0)
                for (int p = 0; p < 2; p++) peakArmy[p] = Math.Max(peakArmy[p], ArmyHalfPop(sim, p));
        }
        string Sec(int tick) => tick < 0 ? "never" : $"{tick / 20 / 60}:{tick / 20 % 60:00}";
        string Side(int p) => $"{sim.World.Data.Factions[sim.AiOf(p)!.Faction].Key} {sim.AiOf(p)!.Opening.Id} first wave {Sec(first[p])} ({sim.AiOf(p)!.Board.WavesStarted} waves), Age II {Sec(ageTwo[p])}, defeated {Sec(fell[p])}{(fell[p] >= 0 ? $" (tick {fell[p]})" : "")}, thinks defending {defending[p]}, at 20:00 pop {sim.World.HalfPop[p] / 2.0} / cap {sim.World.HalfPopCap[p] / 2.0}, gold {sim.World.Gold[p]}, wood {sim.World.Wood[p]}";
        _out.WriteLine($"seed {seed} (#{nth} of the pairing): {Side(0)}; {Side(1)}; peak army pop {peakArmy[0] / 2.0} / {peakArmy[1] / 2.0}");
        for (int p = 0; p < 2; p++)
        {
            if (first[p] < 0 && fell[p] >= 0) _out.WriteLine($"  allowed: player {p} ({sim.AiOf(p)!.Opening.Id}) was defeated without a wave ({DefeatedWithoutAWave(p, malazan, whirlwind)})");
            bool known = Array.IndexOf(KnownBeatenAlive, (malazan, whirlwind, seed, p)) >= 0;
            if (known && first[p] < 0 && fell[p] < 0)
            {
                _out.WriteLine($"  KNOWN (D-H6 finding, BUG-1010): player {p} ({sim.AiOf(p)!.Opening.Id}) sent no wave and was beaten but not defeated (BUG-0982's pattern on another opening); see KnownBeatenAlive");
                continue;
            }
            if (known) _out.WriteLine($"  the known case seed {seed} player {p} now passes the rule: take it out of KnownBeatenAlive (BUG-1010)");
            Assert.True(first[p] >= 0 || sim.World.IsDefeated(p), $"seed {seed}: player {p} ({sim.AiOf(p)!.Opening.Id}) sent no wave in 20 minutes and was not defeated");
        }
        Rts.Sim.Tests.Content.AiOpeningPairsReportTests.AssertAgeTwoCells(malazan, whirlwind, nth, seed, ageTwo, fell);
    }

    /// <summary>
    /// BUG-1011 item 3: the bug a side defeated without a wave is credited to. BUG-0982's "keep 18" covers only
    /// <c>cadre_rush</c> (Malazan opening 2) against <c>raider_rush</c> (Whirlwind opening 1); BUG-1010 tracks any Malazan
    /// opening beaten by <c>raider_rush</c> without a wave. Any other case names no bug, so the printed line says to report it.
    /// </summary>
    private static string DefeatedWithoutAWave(int player, int malazan, int whirlwind)
    {
        if (player == 0 && whirlwind == 1 && malazan == 2) return "BUG-0982, kept by measurement; BUG-1010";
        if (player == 0 && whirlwind == 1) return "BUG-1010, a Malazan opening beaten by raider_rush without a wave";
        return "no bug covers this case yet: report it";
    }

    /// <summary>
    /// Cases the "defeated" allowance doesn't cover, by (Malazan opening, Whirlwind opening, seed, player), named here
    /// instead of loosening the rule for every row. Empty since D-R33 (2026-11-07, BUG-1110): the one entry,
    /// <c>crossbow_push</c> v <c>raider_rush</c> seed 19 player 0 (D-H6's finding, BUG-1010: no wave, army peak 7 pop,
    /// still standing at 20:00 through D-H7's re-measure on 2026-11-06), passes the rule since M5-4d (the AI hunts the last
    /// units once it knows no enemy building). Re-measured on <c>af7047b</c>: the run printed "the known case seed 19 player
    /// 0 now passes the rule: take it out of KnownBeatenAlive (BUG-1010)"; the side still sends no wave (peak 7 pop, 876
    /// thinks defending, no Age II) and is defeated at 10:24 (tick 12,484), so BUG-1010's "falls to the raider rush without
    /// attacking" still holds and only "standing at 20:00" is gone. With the entry out, the row fails again if a later
    /// change leaves the side standing without a wave. <c>DH6ThresholdQaTests</c> keeps the pairing's 4th and 5th seeds the same way.
    /// **Re-listed at the 2026-11-07-0236 merge (the Producer):** since M5-4d slice 2 (the AI rebuilds what it loses) the same
    /// side stands at 20:00 again: its hall razed, its last worker rebuilds and the hunt has not found it (at 20:00 pop 1 / cap 0,
    /// 522 gold, 210 wood, no wave, 340 thinks defending; the Whirlwind 1 wave, Age II 10:21; today, since the sim's M5-H6, 502 gold,
    /// 270 wood and the Whirlwind's Age II 10:34, as the Whirlwind table's re-printed cell). BUG-1010's pattern with BUG-1116 /
    /// BUG-1119 underneath; <c>DR33QaTests.KnownBeatenAlive_HoldsOnlyTheNamedCases</c> pins this one entry. Seed 25 stays out.
    /// **Taken out again by D34 (2026-11-18, BUG-1010 / malazan.md Question 3 of D-R39):** re-measured on <c>0317e7e</c>,
    /// the row printed "the known case seed 19 player 0 now passes the rule: take it out of KnownBeatenAlive"; the side sends
    /// its first wave at 6:46 (6 waves), reaches Age II at 11:31 and stands at 20:00 (pop 19 / cap 66). The list is empty, and
    /// <c>DR33QaTests</c> pins it so; a side left standing without a wave fails its row again.
    /// </summary>
    private static readonly (int Malazan, int Whirlwind, ulong Seed, int Player)[] KnownBeatenAlive = { };

    /// <summary>Determinism per pairing with the shipped openings: two Normal v Normal runs on the pair's smallest seed, equal state hashes every 50 ticks for 6,000 ticks, and the same commands sent.</summary>
    [Theory]
    [Trait("Category", "Stress")]
    [MemberData(nameof(Pairs))]
    public void EveryPairing_TwoRuns_SameHashes(int malazan, int whirlwind)
    {
        ulong seed = Rts.Sim.Tests.Content.AiOpeningSeeds.SmallestPair(malazan, whirlwind);
        Simulation a = Rts.Sim.Tests.Content.AiSpendingReportTests.MenuMap(AiScenes.Seats(AiDifficulty.Normal, SeatController.Ai, SeatController.Ai), seed);
        Simulation b = Rts.Sim.Tests.Content.AiSpendingReportTests.MenuMap(AiScenes.Seats(AiDifficulty.Normal, SeatController.Ai, SeatController.Ai), seed);
        Assert.Equal((malazan, whirlwind), (a.AiOpening(0), a.AiOpening(1)));
        Assert.Equal((malazan, whirlwind), (b.AiOpening(0), b.AiOpening(1)));
        for (int t = 1; t <= 6000; t++)
        {
            a.Tick();
            b.Tick();
            if (t % 50 == 0) Assert.True(a.StateHash() == b.StateHash(), $"seed {seed}: runs differ at tick {t}");
        }
        for (int p = 0; p < 2; p++) Assert.Equal(a.AiOf(p)!.CommandsSent, b.AiOf(p)!.CommandsSent);
    }

    private static int ArmyHalfPop(Simulation sim, int player)
    {
        var u = sim.World.Units;
        int army = 0;
        for (int s = 0; s < u.Capacity; s++)
            if (u.Alive[s] && u.Owner[s] == player && sim.World.Data.Units[u.TypeId[s]].Slot != UnitSlot.Worker) army += sim.World.Data.Units[u.TypeId[s]].HalfPop;
        return army;
    }

    public static TheoryData<int, int> Pairs()
    {
        var rows = new TheoryData<int, int>();
        for (int i = 0; i < 3; i++)
            for (int j = 0; j < 3; j++) rows.Add(i, j);
        return rows;
    }
}
