using Rts.Sim.Ai;
using Rts.Sim.Commands;
using Rts.Sim.Data;
using Rts.Sim.Entities;
using Xunit.Abstractions;

namespace Rts.Sim.Tests;

/// <summary>
/// M6-S16 (the brief's constraint: an AI think allocates nothing with the new rules): 0 bytes over 2,000 ticks, after a
/// warm-up, with no test hook growing, on B's path (a hunting seat on its leg with a Raider standing inside its defend radius,
/// so the census skips it every think and the defense holds) and on C's path (a seat with no finished drop-off whose Depot
/// site, ringed two deep by trees as BUG-0650's site is, can never be reached: the join beyond the cap is sent every
/// <see cref="EconomyManager.StalledThinks"/> thinks for good). A's path is QA's "hold" row of
/// <c>M6S15QaTests.AnAiThink_OnTheNewPaths_AllocatesNothing</c> (the BUG-1935 scene, which now trains and then waits
/// starved with no drop-off). The C row also prints the Builds sent in 6,000 ticks (QA focus 3).
/// </summary>
[Collection(SerialCollection.Name)]
public class M6S16ThinkCostTests
{
    private readonly ITestOutputHelper _out;

    public M6S16ThinkCostTests(ITestOutputHelper output) => _out = output;

    [Fact]
    public void AnAiThink_OnBsPath_AllocatesNothing()
    {
        Simulation sim = HuntLeavesTheRaidTests.OnALeg(out int leg, out _);
        AiPlayer ai = sim.AiOf(0)!;
        int hx = (int)(ai.HallPoint.X / Map.MapConstants.CellSize), hy = (int)(ai.HallPoint.Y / Map.MapConstants.CellSize);
        CombatScenes.Place(sim, 1, sim.World.Data.FindUnit("whirlwind_raider"), sim.World.NavGrid.CellCenter(hx, hy + 4));
        for (int t = 0; t < 200; t++) sim.Tick();
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int t = 0; t < 2_000; t++) sim.Tick();
        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        _out.WriteLine($"B: {bytes} bytes over 2,000 ticks; hunting {ai.Board.Hunting} sweep {ai.Board.HuntSweep} (leg {leg}), defending {ai.Board.Defending}, intruders {ai.IntruderCount}");
        Assert.True(ai.IntruderCount > 0, "the raider is no intruder");
        Assert.Equal(0, bytes);
    }

    [Fact]
    public void AnAiThink_OnCsPath_AllocatesNothing_AndTheUnreachableSiteIsJoinedEveryStalledThinks()
    {
        Simulation sim = DropOffSiteJoinTests.Scene("malazan_depot", false, out EntityHandle site, out _, out _);
        World w = sim.World;
        int tree = w.Data.FindResource("tree");
        int sx = w.Buildings.Cell[site.Index] % AiScenes.FlatSize, sy = w.Buildings.Cell[site.Index] / AiScenes.FlatSize;
        BuildingDef depot = w.Data.Buildings[w.Buildings.TypeId[site.Index]];
        for (int y = sy - 2; y < sy + depot.FootprintHeight + 2; y++)
            for (int x = sx - 2; x < sx + depot.FootprintWidth + 2; x++)
                if (x < sx || x >= sx + depot.FootprintWidth || y < sy || y >= sy + depot.FootprintHeight)
                    Assert.True(w.Resources.Spawn(tree, y * AiScenes.FlatSize + x, w.Data.Rules.TreeWood, out _), $"tree ({x}, {y})");
        int builds = 0;
        sim.AiOf(0)!.SentForTests = c => { if (c.Kind == CommandKind.Build) builds++; }; // allocated once, here
        for (int t = 0; t < 400; t++) sim.Tick();
        int warm = builds;
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int t = 0; t < 2_000; t++) sim.Tick();
        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        for (int t = 0; t < 3_600; t++) sim.Tick();
        int thinks = 6_000 / sim.AiOf(0)!.ThinkTicks;
        _out.WriteLine($"C: {bytes} bytes over 2,000 ticks; Builds {builds} in 6,000 ticks ({warm} in the warm-up) over {thinks} thinks; site hp {w.Buildings.Hp[site.Index]}, still a site {w.Buildings.UnderConstruction[site.Index]}");
        Assert.True(w.Buildings.UnderConstruction[site.Index], "the ringed site was reached");
        Assert.True(builds > warm, "no join while measured");
        Assert.True(builds <= thinks / EconomyManager.StalledThinks + 1, $"{builds} Builds in {thinks} thinks");
        Assert.Equal(0, bytes);
    }
}
