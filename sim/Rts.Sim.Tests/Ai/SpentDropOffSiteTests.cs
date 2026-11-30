using System.Text.Json.Nodes;
using Rts.Sim.Ai;
using Rts.Sim.Commands;
using Rts.Sim.Data;
using Rts.Sim.Entities;
using Rts.Sim.Save;
using Rts.Sim.Tests.Save;
using Xunit.Abstractions;

namespace Rts.Sim.Tests;

/// <summary>
/// M6-SH4 B criterion 4 (BUG-1970; docs/01 2026-11-29 (b) (2), docs/03 "Implementation (M6-SH4)" B): a drop-off site whose
/// joins are spent with no rise in its hit points is not somewhere to deliver, for "can it ever pay" (and so the spending and
/// starved rules) and for the reserve's <see cref="AiPlayer.ReserveFillable"/> alike. The scene is BUG-1935's
/// (<see cref="SpendWhatItHasTests.Scene"/>: no Keep, no finished drop-off, 40 / 74, a known mine, the Heavy the pick, the
/// Crossbowman payable) plus a Depot site that no worker can reach (ringed two deep by trees, BUG-0650's shape) whose board
/// join count is set to three spent joins at its hit points. On the base 47efdca2 the site counted as income, so the seat
/// waited for its pick (the first two rows were red there); the guards (joins left; hit points risen since the last join)
/// were green there.
/// </summary>
public class SpentDropOffSiteTests
{
    private readonly ITestOutputHelper _out;

    public SpentDropOffSiteTests(ITestOutputHelper output) => _out = output;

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

    /// <summary>BUG-1935's mix data (a far house step, the Heavy then the Crossbowman).</summary>
    internal static GameData MixData => s_mix.Value;

    /// <summary>The Heavy-then-Crossbow mix and a Barracks step due at once (0 / 150: a reserve of wood), a wave from 1 half-pop at no cost.</summary>
    private static readonly Lazy<GameData> s_reserve = new(() => AiScenes.DataWithAi("malazan", root =>
    {
        foreach (JsonNode? o in root["openings"]!.AsArray())
        {
            AiScenes.SetBuildOrder(o, AiScenes.BuildOrder(("time", 0, "build", "malazan_barracks", 0)));
            o!["compositions"] = new JsonArray(
                new JsonObject { ["age"] = 1, ["units"] = new JsonObject { ["malazan_heavy_infantry"] = 35, ["malazan_crossbowman"] = 30 } },
                new JsonObject { ["age"] = 2, ["units"] = new JsonObject { ["malazan_heavy_infantry"] = 35, ["malazan_crossbowman"] = 30 } });
            o["attack"] = new JsonObject { ["minArmyPop"] = 1, ["minArmyCost"] = 0 };
        }
        root["difficulties"]!["normal"]!["buildOrderSlack"] = 0;
    }));

    internal const int SiteX = 40, SiteY = 14;

    /// <summary>
    /// The scene on <paramref name="data"/>: BUG-1935's shape plus the ringed Depot site at (40, 14) with the board's join count
    /// <paramref name="joins"/> at its hit points less <paramref name="hpRise"/> (a rise since the last join when above 0).
    /// </summary>
    internal static Simulation Scene(GameData data, int joins, int hpRise, out EntityHandle site, out List<Command> log, bool heavy = false)
    {
        Simulation sim = SpendWhatItHasTests.Scene(data, 40, 74, out log, keepGold: true, noHall: true, heavy: heavy);
        World w = sim.World;
        int depotType = data.FindBuilding("malazan_depot"), tree = data.FindResource("tree");
        Assert.True(w.Buildings.Spawn(0, depotType, SiteY * AiScenes.FlatSize + SiteX, out site, site: true));
        BuildingDef depot = data.Buildings[depotType];
        for (int y = SiteY - 2; y < SiteY + depot.FootprintHeight + 2; y++)
            for (int x = SiteX - 2; x < SiteX + depot.FootprintWidth + 2; x++)
                if (x < SiteX || x >= SiteX + depot.FootprintWidth || y < SiteY || y >= SiteY + depot.FootprintHeight)
                    Assert.True(w.Resources.Spawn(tree, y * AiScenes.FlatSize + x, w.Data.Rules.TreeWood, out _), $"tree ({x}, {y})");
        Blackboard board = sim.AiOf(0)!.Board;
        board.SiteGeneration[site.Index] = site.Generation;
        board.SiteJoins[site.Index] = (byte)joins;
        board.SiteJoinHp[site.Index] = w.Buildings.Hp[site.Index] - hpRise;
        return sim;
    }

    private static void Thinks(Simulation sim, int n)
    {
        int think = sim.AiOf(0)!.ThinkTicks;
        for (int k = 0; k < n; k++)
            do sim.Tick(); while ((sim.TickNumber - 1) % think != 0);
    }

    private static string Sent(List<Command> log) => string.Join(", ", log.Where(c => c.Kind is CommandKind.Train or CommandKind.Build).Select(c =>
        $"{c.Kind}:{(c.Kind == CommandKind.Train ? TestSim.Data.Units[c.TypeId].Key : TestSim.Data.Buildings[c.TypeId].Key)}@{c.Tick}"));

    /// <summary>Criterion 4 (red on the base): the spent site is no income: the Crossbowman is trained within two thinks, the Heavy is not.</summary>
    [Fact]
    public void ASpentDropOffSite_IsNoIncome_TrainsThePayableUnitWithinTwoThinks()
    {
        Simulation sim = Scene(s_mix.Value, EconomyManager.MaxJoins, 0, out EntityHandle site, out List<Command> log);
        Thinks(sim, 2);
        _out.WriteLine(Sent(log));
        Assert.True(sim.World.Buildings.UnderConstruction[site.Index]);
        Assert.Contains(log, c => c.Kind == CommandKind.Train && c.TypeId == s_mix.Value.FindUnit("malazan_crossbowman"));
        Assert.DoesNotContain(log, c => c.Kind == CommandKind.Train && c.TypeId == s_mix.Value.FindUnit("malazan_heavy_infantry"));
    }

    /// <summary>Criterion 4 (red on the base): with its one free Crossbowman the seat is starved at the first think.</summary>
    [Fact]
    public void ASpentDropOffSite_IsNoIncome_TheSeatIsStarved()
    {
        Simulation sim = Scene(s_mix.Value, EconomyManager.MaxJoins, 0, out _, out _);
        int stamp = -2;
        sim.AiOf(0)!.ThoughtForTests = a => { if (stamp == -2) stamp = a.Board.StarvedSince; };
        Thinks(sim, 1);
        Assert.True(stamp >= 0, "not starved at the first think");
    }

    /// <summary>Guard (green on the base): a site with joins left (two of three) still counts: no Train in two thinks, not starved.</summary>
    [Fact]
    public void Guard_ASiteWithJoinsLeft_StillCounts()
    {
        Simulation sim = Scene(s_mix.Value, EconomyManager.MaxJoins - 1, 0, out _, out List<Command> log);
        Thinks(sim, 2);
        _out.WriteLine(Sent(log));
        Assert.DoesNotContain(log, c => c.Kind == CommandKind.Train);
        Assert.Equal(-1, sim.AiOf(0)!.Board.StarvedSince);
    }

    /// <summary>Guard (green on the base): a site whose hit points rose since its last join still counts, joins spent or not: no Train in two thinks, not starved.</summary>
    [Fact]
    public void Guard_ASiteWhoseHitPointsRose_StillCounts()
    {
        Simulation sim = Scene(s_mix.Value, EconomyManager.MaxJoins, 1, out _, out List<Command> log);
        Thinks(sim, 2);
        _out.WriteLine(Sent(log));
        Assert.DoesNotContain(log, c => c.Kind == CommandKind.Train);
        Assert.Equal(-1, sim.AiOf(0)!.Board.StarvedSince);
    }

    /// <summary>
    /// The reserve's side (one meaning of income, <see cref="AiPlayer.ReserveFillable"/>): with no hall the think's reserve is
    /// the hall rebuild's (275 / 275, <c>HallFirst</c>); with the spent site as the only drop-off it can never be filled, so it
    /// does not hold the Crossbowman (red on the base); with joins left it can, and holds it (green on the base).
    /// </summary>
    [Theory]
    [InlineData(EconomyManager.MaxJoins, false)]
    [InlineData(EconomyManager.MaxJoins - 1, true)]
    public void TheReserve_ASpentSiteFillsNothing(int joins, bool fillable)
    {
        Simulation sim = Scene(s_reserve.Value, joins, 0, out _, out List<Command> log, heavy: true);
        bool reserved = false, seenFillable = false;
        sim.AiOf(0)!.ThoughtForTests = a =>
        {
            if (a.ReserveStep < 0 && !a.HallReserved) return;
            reserved = true;
            seenFillable |= a.ReserveFillable;
        };
        Thinks(sim, 2);
        _out.WriteLine($"joins {joins}: reserved {reserved}, fillable {seenFillable}; {Sent(log)}");
        Assert.True(reserved);
        Assert.Equal(fillable, seenFillable);
        Assert.Equal(!fillable, log.Any(c => c.Kind == CommandKind.Train && c.TypeId == s_reserve.Value.FindUnit("malazan_crossbowman")));
    }

    /// <summary>Criterion 5: the determinism twin of the spent-site scene, 2,000 ticks hash-equal.</summary>
    [Fact]
    public void Twin_SameHashes()
    {
        Simulation a = Scene(s_mix.Value, EconomyManager.MaxJoins, 0, out _, out _), b = Scene(s_mix.Value, EconomyManager.MaxJoins, 0, out _, out _);
        for (int t = 0; t < 2_000; t++)
        {
            a.Tick();
            b.Tick();
            Assert.True(a.StateHash() == b.StateHash(), $"twins diverged at tick {a.TickNumber}");
        }
    }

    /// <summary>Criterion 5: a save between two thinks after the Train (the spent site read from the saved board) loads equal, saves the same bytes, plays the same 1,000 ticks.</summary>
    [Fact]
    public void ASaveBetweenTwoThinks_FollowsTheRun()
    {
        Assert.Equal(12, SaveFormat.CurrentVersion); // M6-S18: format 12 (was 11)
        Simulation a = Scene(s_mix.Value, EconomyManager.MaxJoins, 0, out _, out List<Command> log);
        Thinks(a, 2);
        Assert.Contains(log, c => c.Kind == CommandKind.Train);
        a.Tick();
        byte[] bytes = SaveTestRun.Save(a);
        Simulation load = SaveTestRun.Load(s_mix.Value, bytes);
        SaveTestRun.AssertSameState(a, load, "between two thinks");
        Assert.Equal(bytes, SaveTestRun.Save(load));
        for (int t = 0; t < 1_000; t++)
        {
            a.Tick();
            load.Tick();
            Assert.True(a.StateHash() == load.StateHash(), $"the load diverged at tick {a.TickNumber}");
        }
    }
}
