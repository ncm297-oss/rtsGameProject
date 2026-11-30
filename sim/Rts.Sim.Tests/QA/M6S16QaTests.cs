using System.Numerics;
using System.Text.Json.Nodes;
using Rts.Sim.Ai;
using Rts.Sim.Commands;
using Rts.Sim.Data;
using Rts.Sim.Entities;
using Rts.Sim.Map;
using Xunit.Abstractions;

namespace Rts.Sim.Tests;

/// <summary>
/// QA M6-S16 (session 2026-11-28-1607, tier full): attacks on the three cures. A (BUG-1935, income needs somewhere to
/// deliver) from both sides: an ally's drop-off is not the seat's own (the sim agrees: nothing it gathers comes home), a
/// drop-off finished just before the think, a bank that pays for nothing. B (BUG-1932, a hunt leaves the raid on its base to
/// the defense) with combat on: the enemy's last units standing inside the hunter's defend radius (soldiers, workers, a mix,
/// a raider stepping in and out of the 48 m line) must still die and the match end. C (BUG-1934): an unreachable drop-off
/// site joined past the cap must not keep a second, reachable site from being built.
/// </summary>
public class M6S16QaTests
{
    private readonly ITestOutputHelper _out;

    public M6S16QaTests(ITestOutputHelper output) => _out = output;

    private static void Thinks(Simulation sim, int n)
    {
        int think = sim.AiOf(0)!.ThinkTicks;
        for (int k = 0; k < n; k++)
            do sim.Tick(); while ((sim.TickNumber - 1) % think != 0);
    }

    // ---------- A ----------

    private static readonly Lazy<GameData> s_mix = new(() => AiScenes.DataWithAi("malazan", root =>
    {
        foreach (JsonNode? o in root["openings"]!.AsArray())
        {
            AiScenes.SetBuildOrder(o, AiScenes.BuildOrder(("time", 3600, "build", "malazan_billet", 0)));
            o!["compositions"] = new JsonArray(
                new JsonObject { ["age"] = 1, ["units"] = new JsonObject { ["malazan_heavy_infantry"] = 35, ["malazan_crossbowman"] = 30 } },
                new JsonObject { ["age"] = 2, ["units"] = new JsonObject { ["malazan_heavy_infantry"] = 35, ["malazan_crossbowman"] = 30 } });
        }
    }));

    /// <summary>
    /// BUG-1935's shape (no Keep, no drop-off, 40 / 74, a known mine, the Heavy the pick, the Crossbowman payable) with a third
    /// seat, a human ally of seat 0 (team 1) whose Keep, a drop-off, stands on the map: an ally's drop-off is not the seat's own,
    /// so the pick is still "never payable" and the Crossbowman is trained; and the sim agrees that the seat has no income (its
    /// bank never rises over 3,000 ticks although its Laborers are sent to the mine).
    /// </summary>
    [Fact]
    public void A_AnAllysDropOff_IsNotIncome_TheSeatSpendsAndItsBankNeverRises()
    {
        GameData data = s_mix.Value;
        int malazan = data.FindFaction("malazan"), whirlwind = data.FindFaction("whirlwind");
        PlayerSeat[] seats =
        {
            new(malazan, SeatController.Ai, AiDifficulty.Normal, 1),
            new(whirlwind, SeatController.Human, AiDifficulty.Normal, 2),
            new(malazan, SeatController.Human, AiDifficulty.Normal, 1),
        };
        Simulation sim = AiScenes.Flat(seats, data, explored: false);
        World w = sim.World;
        bool kept = false;
        for (int i = 0; i < w.Resources.Capacity; i++)
        {
            if (!w.Resources.Alive[i] || data.Resources[w.Resources.TypeId[i]].Resource != ResourceKind.Gold) continue;
            if (!kept && w.Resources.Cell[i] % AiScenes.FlatSize < 20)
            {
                kept = true;
                continue;
            }
            w.Resources.Take(w.Resources.HandleOf(i), int.MaxValue);
        }
        Assert.True(kept);
        Assert.True(w.Buildings.Spawn(0, data.FindBuilding("malazan_barracks"), 40 * AiScenes.FlatSize + 4, out _));
        Assert.True(w.Buildings.Spawn(0, data.FindBuilding("malazan_crossbow_range"), 46 * AiScenes.FlatSize + 4, out _));
        Assert.True(w.Buildings.Spawn(0, data.FindBuilding("malazan_billet"), 52 * AiScenes.FlatSize + 4, out _));
        Assert.True(w.Buildings.Spawn(0, data.FindBuilding("malazan_billet"), 56 * AiScenes.FlatSize + 4, out _));
        int keep = data.FindBuilding("malazan_garrison_keep");
        for (int k = 0; k < w.Buildings.Capacity; k++)
            if (w.Buildings.Alive[k] && w.Buildings.Owner[k] == 0 && w.Buildings.TypeId[k] == keep) Assert.True(w.Buildings.Free(w.Buildings.HandleOf(k)));
        // The ally's Depot right by seat 0's kept mine, to make the point plain.
        Assert.True(w.Buildings.Spawn(2, data.FindBuilding("malazan_depot"), 18 * AiScenes.FlatSize + 14, out _));
        w.Units.Hold[CombatScenes.Place(sim, 0, data.FindUnit("malazan_crossbowman"), w.NavGrid.CellCenter(16, 26)).Index] = true;
        w.Ledger.Gold[0] = 40;
        w.Ledger.Wood[0] = 74;
        List<Command> log = AiScenes.Log(sim, 0);
        Assert.Equal(0, w.Ledger.FinishedDropOffs[0]);
        Assert.True(w.Ledger.FinishedDropOffs[2] > 0);
        bool never = false;
        int maxGold = 0;
        sim.AiOf(0)!.ThoughtForTests = a => never |= a.PickNeverPayable();
        for (int t = 0; t < 3_000; t++)
        {
            sim.Tick();
            maxGold = Math.Max(maxGold, w.Gold[0]);
        }
        int gathers = log.Count(c => c.Kind == CommandKind.Gather);
        _out.WriteLine($"never payable {never}; Trains {string.Join(", ", log.Where(c => c.Kind == CommandKind.Train).Select(c => $"{data.Units[c.TypeId].Key}@{c.Tick}"))}; Gathers {gathers}; bank {w.Gold[0]} / {w.Wood[0]} (max gold {maxGold})");
        Assert.True(never, "the ally's drop-off counted as the seat's income");
        Assert.Contains(log, c => c.Kind == CommandKind.Train && c.TypeId == data.FindUnit("malazan_crossbowman"));
        Assert.True(maxGold <= 40, $"the seat's gold rose to {maxGold}: it delivers somewhere, so A's 'no income' was wrong");
    }

    /// <summary>
    /// A drop-off finished just before a think: the seat's own Depot is put down finished one tick before its first think (as
    /// if its last builder finished it then); that think already counts it as income, so the seat waits for its pick (no
    /// Train, not "never payable"), as on the base.
    /// </summary>
    [Fact]
    public void A_ADropOffFinishedTheTickBeforeTheThink_IsIncomeAtOnce()
    {
        Simulation sim = SpendWhatItHasTests.Scene(s_mix.Value, 40, 74, out List<Command> log, keepGold: true, noHall: true);
        World w = sim.World;
        AiPlayer ai = sim.AiOf(0)!;
        bool never = false;
        ai.ThoughtForTests = a => never |= a.PickNeverPayable();
        // Ticks to the one before a think, then the Depot appears finished.
        while (sim.TickNumber < 1 || sim.TickNumber % ai.ThinkTicks != 0) sim.Tick();
        Assert.True(w.Buildings.Spawn(0, s_mix.Value.FindBuilding("malazan_depot"), 30 * AiScenes.FlatSize + 30, out _));
        int before = log.Count(c => c.Kind == CommandKind.Train);
        Thinks(sim, 3);
        _out.WriteLine($"from tick {sim.TickNumber}: never payable {never}; Trains {log.Count(c => c.Kind == CommandKind.Train)} (before {before})");
        // The first think (tick 1) had no drop-off and may have trained already (A); after the Depot stands it must not.
        Assert.Equal(before, log.Count(c => c.Kind == CommandKind.Train));
        never = false;
        Thinks(sim, 2);
        Assert.False(never, "a finished Depot of its own and still 'never payable'");
    }

    /// <summary>
    /// A bank that pays for nothing at all (no drop-off, 10 / 10): A's "never payable" is true, nothing is trained or built,
    /// nothing throws, and the draw rule calls the seat unable to train (so it holds no match open).
    /// </summary>
    [Fact]
    public void A_ABankThatPaysForNothing_SendsNoTrain_AndCannotTrain()
    {
        Simulation sim = SpendWhatItHasTests.Scene(s_mix.Value, 10, 10, out List<Command> log, keepGold: true, noHall: true);
        bool never = false;
        sim.AiOf(0)!.ThoughtForTests = a => never |= a.PickNeverPayable();
        for (int t = 0; t < 2_000; t++) sim.Tick();
        _out.WriteLine($"never payable {never}; Trains {log.Count(c => c.Kind == CommandKind.Train)} Builds {log.Count(c => c.Kind == CommandKind.Build)}; can train {sim.World.CanStillTrain(0)}");
        Assert.True(never);
        Assert.DoesNotContain(log, c => c.Kind is CommandKind.Train or CommandKind.Build);
        Assert.False(sim.World.CanStillTrain(0));
        Assert.Equal(10, sim.World.Gold[0]);
    }

    /// <summary>
    /// Measured, kept green (BUG-1970, S4): BUG-1935's scene plus a Depot site of seat 0's that no worker can ever reach (ringed
    /// two deep by trees, BUG-0650's shape). On M6-S16's tree A's rule counted any drop-off site as somewhere to deliver, so the
    /// seat waited for its pick for good (no Train in 6,000 ticks, "never payable" never true, the bank 40 / 74 throughout,
    /// able to train all along). M6-SH4 B (docs/01 2026-11-29 (b) (2)) re-states the row to what now happens: C joins the site
    /// every <see cref="EconomyManager.StalledThinks"/> thinks (Builds at 61, 121, 181, ...: 99 in 6,000 ticks, as before);
    /// once its three joins are spent with no rise in hit points (the third at think 180) the site is no income, the pick is
    /// "never payable" from that think, the Crossbowman is trained at 201 (bank 4 / 29) and from 521 the seat cannot train
    /// (it holds no match open). Placement keeps a placed site reachable, so this is a staged shape.
    /// </summary>
    [Fact]
    public void A_AnUnreachableDropOffSite_OnceItsJoinsAreSpent_IsNoIncome_TheSeatSpends_Measured() // M6-SH4 B: was ..._CountsAsIncome_TheSeatWaitsForGood_Measured
    {
        Simulation sim = SpendWhatItHasTests.Scene(s_mix.Value, 40, 74, out List<Command> log, keepGold: true, noHall: true);
        World w = sim.World;
        int depotType = s_mix.Value.FindBuilding("malazan_depot"), tree = s_mix.Value.FindResource("tree");
        const int sx = 40, sy = 14;
        Assert.True(w.Buildings.Spawn(0, depotType, sy * AiScenes.FlatSize + sx, out EntityHandle site, site: true));
        BuildingDef depot = s_mix.Value.Buildings[depotType];
        for (int y = sy - 2; y < sy + depot.FootprintHeight + 2; y++)
            for (int x = sx - 2; x < sx + depot.FootprintWidth + 2; x++)
                if (x < sx || x >= sx + depot.FootprintWidth || y < sy || y >= sy + depot.FootprintHeight)
                    Assert.True(w.Resources.Spawn(tree, y * AiScenes.FlatSize + x, w.Data.Rules.TreeWood, out _), $"tree ({x}, {y})");
        bool never = false, alwaysCan = true;
        int neverAt = -1, cannotAt = -1;
        sim.AiOf(0)!.ThoughtForTests = a =>
        {
            bool n = a.PickNeverPayable();
            never |= n;
            if (n && neverAt < 0) neverAt = a.Now;
        };
        for (int t = 0; t < 6_000; t++)
        {
            sim.Tick();
            alwaysCan &= w.CanStillTrain(0);
            if (!alwaysCan && cannotAt < 0) cannotAt = sim.TickNumber;
        }
        int builds = log.Count(c => c.Kind == CommandKind.Build && c.TypeId == depotType);
        _out.WriteLine($"6,000 ticks: Trains {string.Join(", ", log.Where(c => c.Kind == CommandKind.Train).Select(c => $"{s_mix.Value.Units[c.TypeId].Key}@{c.Tick}"))}; Builds to the ringed Depot {builds} (at {string.Join(", ", log.Where(c => c.Kind == CommandKind.Build && c.TypeId == depotType).Take(4).Select(c => c.Tick))} ...); never payable first at {neverAt}; can train until {cannotAt}; bank {w.Gold[0]} / {w.Wood[0]}; site still {w.Buildings.UnderConstruction[site.Index]}");
        Assert.True(w.Buildings.UnderConstruction[site.Index]);
        // M6-SH4 B: was Assert.False(never), Assert.True(alwaysCan), no Train, gold 40 (the site counted as income for good).
        int think = sim.AiOf(0)!.ThinkTicks;
        Assert.True(never, "a spent site still counted as income");
        Assert.True(neverAt >= 0 && neverAt <= (EconomyManager.MaxJoins * EconomyManager.StalledThinks + 1) * think, $"never payable first at {neverAt}");
        Assert.False(alwaysCan);
        Assert.Contains(log, c => c.Kind == CommandKind.Train && c.TypeId == s_mix.Value.FindUnit("malazan_crossbowman"));
        Assert.Equal(4, w.Gold[0]);
        Assert.True(builds > EconomyManager.MaxJoins && builds <= 6_000 / think / EconomyManager.StalledThinks + 1, $"{builds} joins (C's churn unchanged)");
    }

    // ---------- B, combat on ----------

    private static readonly Lazy<GameData> s_hunt = new(() => AiScenes.DataWith(dir =>
        dir.EditJson("factions/malazan/ai.json", root =>
        {
            foreach (JsonNode? o in root["openings"]!.AsArray())
            {
                AiScenes.SetBuildOrder(o, AiScenes.BuildOrder(("time", 3600, "train", "malazan_laborer", 1)));
                o["attack"] = new JsonObject { ["minArmyPop"] = 2, ["minArmyCost"] = 0 };
            }
        })));

    private static readonly StartLocation[] s_starts =
        { new(7 * 256 + 136, 0), new(240 * 256 + 128, 0), new(200 * 256 + 200, 0), new(200 * 256 + 40, 0) };

    /// <summary>
    /// HuntLeavesTheRaidTests' scene with combat on: the 256 m flat map, seat 0 a Normal Malazan AI with six Heavy Infantry
    /// hunting on a sweep leg (player 1's only building a far, unseen Town Hall); then that hall goes, so player 1's units put
    /// down next are its last, and the match ends only when they die.
    /// </summary>
    private static Simulation HuntingWithCombat()
    {
        Simulation sim = AiScenes.Flat(AiScenes.Seats(AiDifficulty.Normal, SeatController.Ai, SeatController.Human), s_hunt.Value,
            combat: true, map: LocalMovementTests.Flat(256).WithStartLocations(s_starts));
        World w = sim.World;
        AiPlayer ai = sim.AiOf(0)!;
        ai.Board.WaveCooldownUntil = int.MaxValue;
        sim.Tick();
        for (int i = 0; i < w.Buildings.Capacity; i++)
            if (w.Buildings.Alive[i] && w.Buildings.Owner[i] == 1) Assert.True(w.Buildings.Free(new EntityHandle(i, w.Buildings.Generation[i])));
        for (int i = 0; i < w.Units.Capacity; i++)
            if (w.Units.Alive[i] && w.Units.Owner[i] == 1) w.Units.Free(new EntityHandle(i, w.Units.Generation[i]));
        Assert.True(w.Buildings.Spawn(1, s_hunt.Value.FindBuilding(AiScenes.BuildingKey("whirlwind", BuildingSlot.TownHall)), 120 * 256 + 90, out EntityHandle hall));
        int heavy = s_hunt.Value.FindUnit("malazan_heavy_infantry");
        for (int k = 0; k < 6; k++) CombatScenes.Place(sim, 0, heavy, w.NavGrid.CellCenter(70 + k % 2, 100 + k / 2));
        Thinks(sim, 1);
        ai.Board.WavesStarted = 1;
        ai.Board.HuntsStarted = 1;
        ai.Board.WaveCooldownUntil = 0;
        Thinks(sim, 1);
        Assert.True(ai.Board.Hunting, "no hunt began");
        while ((Array.IndexOf(ai.Board.HuntVisited, true) < 0 || ai.Board.HuntSweep < 0) && sim.TickNumber < 8_000) Thinks(sim, 1);
        Assert.True(ai.Board.Hunting && ai.Board.HuntSweep >= 0, "the hunt is on no leg");
        if (w.Buildings.IsAlive(hall)) Assert.True(w.Buildings.Free(hall));
        return sim;
    }

    private static (int X, int Y) HallCell(AiPlayer ai) => ((int)(ai.HallPoint.X / MapConstants.CellSize), (int)(ai.HallPoint.Y / MapConstants.CellSize));

    private static int Alive(World w, int player)
    {
        int n = 0;
        for (int i = 0; i < w.Units.Capacity; i++)
            if (w.Units.Alive[i] && w.Units.Owner[i] == player) n++;
        return n;
    }

    /// <summary>
    /// The enemy's last units stand inside the hunter's defend radius (combat on): soldiers (the defense must kill them),
    /// workers (the hunt must still go for them: workers trigger no defense), and a mix. Each match must end with seat 0's win
    /// inside 12,000 ticks.
    /// </summary>
    [Theory]
    [InlineData(2, 0)]
    [InlineData(0, 3)]
    [InlineData(2, 2)]
    public void B_TheEnemysLastUnits_InsideTheHuntersDefendRadius_StillDie_TheMatchEnds(int raiders, int workers)
    {
        Simulation sim = HuntingWithCombat();
        World w = sim.World;
        AiPlayer ai = sim.AiOf(0)!;
        (int hx, int hy) = HallCell(ai);
        int raider = s_hunt.Value.FindUnit("whirlwind_raider"), follower = s_hunt.Value.FindUnit("whirlwind_camp_follower");
        for (int k = 0; k < raiders; k++) CombatScenes.Place(sim, 1, raider, w.NavGrid.CellCenter(hx + 3 + k, hy + 6));
        for (int k = 0; k < workers; k++) CombatScenes.Place(sim, 1, follower, w.NavGrid.CellCenter(hx - 2 - k, hy + 7));
        int start = sim.TickNumber;
        while (!sim.MatchOver && sim.TickNumber < start + 12_000) sim.Tick();
        _out.WriteLine($"{raiders} raiders, {workers} workers: over {sim.MatchOver} at {sim.TickNumber} ({sim.TickNumber - start} after the raid); p1 alive {Alive(w, 1)}, p0 alive {Alive(w, 0)}; hunting {ai.Board.Hunting} defending {ai.Board.Defending}");
        Assert.True(sim.MatchOver, $"the match did not end within 12,000 ticks of the raid (p1 units alive {Alive(w, 1)})");
        Assert.Equal(0, Alive(w, 1));
    }

    /// <summary>
    /// Measured, kept green: a raider micro'd by its human to step in and out of the 48 m line every 2 s (40 m and 58 m from
    /// the Keep). Two runs end on the same tick with the same hash. QA 2026-11-28-1607: the Heavy Infantry never catch the
    /// micro'd Raider in 12,000 ticks, on the base 4f479090 and on M6-S16 alike, with the same end hash (B3C6EBF359D44726):
    /// B changes nothing here, and a human kiting a faster unit is a player's choice, not an AI fault; so the row does not
    /// assert the match ends.
    /// </summary>
    [Fact]
    public void B_ARaiderSteppingInAndOutOfTheLine_Measured_Deterministic()
    {
        ulong first = 0;
        int firstEnd = 0;
        for (int run = 0; run < 2; run++)
        {
            Simulation sim = HuntingWithCombat();
            World w = sim.World;
            AiPlayer ai = sim.AiOf(0)!;
            Vector2 hall = ai.HallPoint, dir = new(0f, 1f);
            Vector2 inside = hall + dir * (ai.Rules.DefendRadius - 8f), outside = hall + dir * (ai.Rules.DefendRadius + 10f);
            EntityHandle r = CombatScenes.Place(sim, 1, s_hunt.Value.FindUnit("whirlwind_raider"), outside);
            int start = sim.TickNumber, flips = 0;
            while (!sim.MatchOver && sim.TickNumber < start + 12_000)
            {
                if ((sim.TickNumber - start) % 40 == 0 && w.Units.IsAlive(r))
                {
                    sim.Enqueue(Command.Move(1, r, flips % 2 == 0 ? inside : outside));
                    flips++;
                }
                sim.Tick();
            }
            _out.WriteLine($"run {run}: over {sim.MatchOver} at {sim.TickNumber} ({sim.TickNumber - start} after), flips {flips}, raider alive {w.Units.IsAlive(r)}; hash {sim.StateHash():X16}");
            if (run == 0)
            {
                first = sim.StateHash();
                firstEnd = sim.TickNumber;
            }
            else
            {
                Assert.Equal(firstEnd, sim.TickNumber);
                Assert.Equal(first, sim.StateHash());
            }
        }
    }

    // ---------- C ----------

    /// <summary>
    /// Two sites with no finished drop-off: the Depot site with its joins spent ringed two deep by trees (no worker can reach it,
    /// BUG-0650's shape), so C joins it every <see cref="EconomyManager.StalledThinks"/> thinks for good; and a reachable Billet
    /// site nobody works. The churn on the first must not keep the one Laborer from the second: the Billet is finished inside
    /// 3,000 ticks. Prints the Builds to each.
    /// </summary>
    [Fact]
    public void C_AnUnreachableDropOffSite_JoinedForGood_DoesNotStarveASecondReachableSite()
    {
        Simulation sim = DropOffSiteJoinTests.Scene("malazan_depot", false, out EntityHandle site, out _, out List<Command> log);
        World w = sim.World;
        int tree = w.Data.FindResource("tree");
        int sx = w.Buildings.Cell[site.Index] % AiScenes.FlatSize, sy = w.Buildings.Cell[site.Index] / AiScenes.FlatSize;
        BuildingDef depot = w.Data.Buildings[w.Buildings.TypeId[site.Index]];
        for (int y = sy - 2; y < sy + depot.FootprintHeight + 2; y++)
            for (int x = sx - 2; x < sx + depot.FootprintWidth + 2; x++)
                if (x < sx || x >= sx + depot.FootprintWidth || y < sy || y >= sy + depot.FootprintHeight)
                    Assert.True(w.Resources.Spawn(tree, y * AiScenes.FlatSize + x, w.Data.Rules.TreeWood, out _), $"tree ({x}, {y})");
        int billetType = w.Data.FindBuilding("malazan_billet");
        Assert.True(w.Buildings.Spawn(0, billetType, 44 * AiScenes.FlatSize + 14, out EntityHandle billet, site: true));
        int finished = -1;
        for (int t = 0; t < 3_000 && finished < 0; t++)
        {
            sim.Tick();
            if (!w.Buildings.UnderConstruction[billet.Index]) finished = sim.TickNumber;
        }
        int toDepot = log.Count(c => c.Kind == CommandKind.Build && c.TypeId == depot.Id), toBillet = log.Count(c => c.Kind == CommandKind.Build && c.TypeId == billetType);
        _out.WriteLine($"Billet finished at {finished}; Builds to the ringed Depot {toDepot}, to the Billet {toBillet}; Depot site still {w.Buildings.UnderConstruction[site.Index]}");
        Assert.True(w.Buildings.UnderConstruction[site.Index], "the ringed Depot site was reached");
        Assert.True(finished > 0, $"the reachable Billet site was never finished (Builds to the Depot {toDepot}, to the Billet {toBillet})");
    }
}
