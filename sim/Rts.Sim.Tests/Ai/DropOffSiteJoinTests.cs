using System.Text.Json.Nodes;
using Rts.Sim.Ai;
using Rts.Sim.Commands;
using Rts.Sim.Data;
using Rts.Sim.Entities;
using Rts.Sim.Tests.Save;
using Xunit.Abstractions;

namespace Rts.Sim.Tests;

/// <summary>
/// M6-S16 C criterion 3 (BUG-1934; docs/01 2026-11-28 (d) (4), docs/03 "Implementation (M6-S16)" C): a seat with no finished
/// drop-off never gives up on a drop-off site. The site join rule (M5-H1 / M5-H2, BUG-0640 / BUG-0650) stops sending workers
/// to a site after <see cref="EconomyManager.MaxJoins"/> joins with no rise in its hit points; that cap no longer holds a
/// drop-off site while the seat has no finished drop-off. The scene (flat map, a Malazan Normal AI seat): its Keep gone, an
/// empty bank (so no hall site and no small drop-off is placed), a Depot site whose three joins are spent (the board's join
/// count set as the sweep's Pale Hills seed 2 match left it: three joins, the hit points never risen), and one Laborer with
/// 10 wood standing beside it. On the base 4f479090 nobody was ever sent to the site (red); the guards (a finished drop-off
/// elsewhere, a house site) were green there.
/// </summary>
public class DropOffSiteJoinTests
{
    private readonly ITestOutputHelper _out;

    public DropOffSiteJoinTests(ITestOutputHelper output) => _out = output;

    internal static readonly Lazy<GameData> s_quiet = new(() => AiScenes.DataWithAi("malazan", root =>
    {
        foreach (JsonNode? o in root["openings"]!.AsArray())
            AiScenes.SetBuildOrder(o, AiScenes.BuildOrder(("time", 3600, "train", "malazan_laborer", 1)));
    }));

    private const int SiteX = 18, SiteY = 30;

    /// <summary>
    /// The scene: seat 0's buildings and workers gone, a <paramref name="siteKey"/> site at (18, 30) with its joins spent, one
    /// Laborer carrying 10 wood beside it, the bank empty; with <paramref name="dropOff"/> a finished Depot far off (30, 52).
    /// </summary>
    internal static Simulation Scene(string siteKey, bool dropOff, out EntityHandle site, out EntityHandle worker, out List<Command> log)
    {
        GameData data = s_quiet.Value;
        Simulation sim = AiScenes.Flat(AiScenes.Seats(AiDifficulty.Normal, SeatController.Ai, SeatController.Human), data);
        World w = sim.World;
        for (int k = 0; k < w.Buildings.Capacity; k++)
            if (w.Buildings.Alive[k] && w.Buildings.Owner[k] == 0) Assert.True(w.Buildings.Free(w.Buildings.HandleOf(k)));
        for (int i = 0; i < w.Units.Capacity; i++)
            if (w.Units.Alive[i] && w.Units.Owner[i] == 0) w.Units.Free(new EntityHandle(i, w.Units.Generation[i]));
        Assert.True(w.Buildings.Spawn(0, data.FindBuilding(siteKey), SiteY * AiScenes.FlatSize + SiteX, out site, site: true));
        if (dropOff) Assert.True(w.Buildings.Spawn(0, data.FindBuilding("malazan_depot"), 52 * AiScenes.FlatSize + 30, out _));
        worker = CombatScenes.Place(sim, 0, data.FindUnit("malazan_laborer"), w.NavGrid.CellCenter(SiteX - 3, SiteY + 1));
        w.Units.Cargo[worker.Index] = 10;
        w.Units.CargoKind[worker.Index] = ResourceKind.Wood;
        w.Ledger.AddCarried(0, ResourceKind.Wood, 10); // the ledger's carried count, as a gather would have kept it
        w.Ledger.Gold[0] = 0;
        w.Ledger.Wood[0] = 0;
        Blackboard board = sim.AiOf(0)!.Board;
        board.SiteGeneration[site.Index] = site.Generation;
        board.SiteJoins[site.Index] = (byte)EconomyManager.MaxJoins;
        board.SiteJoinHp[site.Index] = w.Buildings.Hp[site.Index];
        board.ScoutPhase = 2; // the scout's sweep done: the one Laborer is not taken to scout
        log = AiScenes.Log(sim, 0);
        return sim;
    }

    private static int SiteBuilds(Simulation sim, List<Command> log, int type) =>
        log.Count(c => c.Kind == CommandKind.Build && c.TypeId == type && c.Position == sim.AiOf(0)!.CellCentre(SiteY * AiScenes.FlatSize + SiteX));

    /// <summary>
    /// Red on the base: the Depot site with its joins spent and no finished drop-off gets a Build at the next stalled think
    /// (within <see cref="EconomyManager.StalledThinks"/> + 1 thinks), sent to the loaded Laborer; the site is finished and
    /// the Laborer delivers there (sent to gather again, its loads come home: the bank rises from 0 within 1,500 ticks).
    /// </summary>
    [Fact]
    public void NoFinishedDropOff_ADropOffSiteWithItsJoinsSpent_IsJoinedFinishedAndDeliveredTo()
    {
        Simulation sim = Scene("malazan_depot", false, out EntityHandle site, out EntityHandle worker, out List<Command> log);
        World w = sim.World;
        int depot = w.Data.FindBuilding("malazan_depot"), think = sim.AiOf(0)!.ThinkTicks, finished = -1;
        for (int t = 0; t < 6_000 && (finished < 0 || sim.TickNumber < finished + 1_500) && (finished < 0 || w.Gold[0] + w.Wood[0] == 0); t++)
        {
            sim.Tick();
            if (finished < 0 && !w.Buildings.UnderConstruction[site.Index]) finished = sim.TickNumber;
        }
        Command join = log.First(c => c.Kind == CommandKind.Build && c.TypeId == depot);
        _out.WriteLine($"join at {join.Tick} (unit {join.Unit.Index}), finished {finished}, bank {w.Gold[0]} / {w.Wood[0]} at {sim.TickNumber}, cargo {w.Units.Cargo[worker.Index]}; builds {SiteBuilds(sim, log, depot)}");
        Assert.True(join.Tick <= (EconomyManager.StalledThinks + 1) * think + 1, $"joined at {join.Tick}");
        Assert.Equal(worker, join.Unit);
        Assert.Equal(sim.AiOf(0)!.CellCentre(SiteY * AiScenes.FlatSize + SiteX), join.Position);
        Assert.True(finished > 0, "the site was never finished");
        Assert.Equal(site, w.Buildings.HandleOf(site.Index));
        Assert.True(w.Gold[0] + w.Wood[0] > 0, $"nothing delivered 1,500 ticks after the site stood (bank {w.Gold[0]} / {w.Wood[0]})");
    }

    /// <summary>Guard (green on the base): with a finished drop-off elsewhere the cap holds as before: no Build to the spent Depot site in 40 thinks.</summary>
    [Fact]
    public void Guard_AFinishedDropOffElsewhere_TheCapHolds()
    {
        Simulation sim = Scene("malazan_depot", true, out _, out _, out List<Command> log);
        int think = sim.AiOf(0)!.ThinkTicks;
        for (int t = 0; t < 40 * think; t++) sim.Tick();
        _out.WriteLine(string.Join(", ", log.Where(c => c.Kind == CommandKind.Build).Select(c => $"{c.TypeId}@{c.Tick}")));
        Assert.Equal(0, SiteBuilds(sim, log, sim.World.Data.FindBuilding("malazan_depot")));
    }

    /// <summary>Guard (green on the base): a house (Billet) site with its joins spent is still left alone, no drop-off or not.</summary>
    [Fact]
    public void Guard_AHouseSiteWithItsJoinsSpent_IsLeftAlone()
    {
        Simulation sim = Scene("malazan_billet", false, out _, out _, out List<Command> log);
        int think = sim.AiOf(0)!.ThinkTicks;
        for (int t = 0; t < 40 * think; t++) sim.Tick();
        _out.WriteLine(string.Join(", ", log.Where(c => c.Kind == CommandKind.Build).Select(c => $"{c.TypeId}@{c.Tick}")));
        Assert.Equal(0, SiteBuilds(sim, log, sim.World.Data.FindBuilding("malazan_billet")));
    }

    /// <summary>The twin (the scene twice, hash-equal for 2,000 ticks) and a save between two thinks after the join that loads equal and plays the same 1,000 ticks.</summary>
    [Fact]
    public void Twin_AndASaveAfterTheJoin_FollowTheRun()
    {
        Simulation a = Scene("malazan_depot", false, out _, out _, out List<Command> log);
        Simulation b = Scene("malazan_depot", false, out _, out _, out _);
        int depot = a.World.Data.FindBuilding("malazan_depot");
        Simulation? load = null;
        for (int t = 0; t < 2000; t++)
        {
            a.Tick();
            b.Tick();
            load?.Tick();
            Assert.True(a.StateHash() == b.StateHash(), $"twins diverged at tick {a.TickNumber}");
            if (load != null) Assert.True(a.StateHash() == load.StateHash(), $"the load diverged at tick {a.TickNumber}");
            if (load == null && log.Any(c => c.Kind == CommandKind.Build && c.TypeId == depot) && (a.TickNumber - 1) % a.AiOf(0)!.ThinkTicks == 1)
            {
                byte[] bytes = SaveTestRun.Save(a);
                load = SaveTestRun.Load(s_quiet.Value, bytes);
                Assert.Equal(bytes, SaveTestRun.Save(load));
                SaveTestRun.AssertSameState(a, load, "after the join, between two thinks");
            }
        }
        Assert.NotNull(load);
        Assert.True(a.TickNumber >= 1000);
    }
}
