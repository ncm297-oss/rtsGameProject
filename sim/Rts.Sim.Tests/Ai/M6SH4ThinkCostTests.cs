using Rts.Sim.Ai;
using Rts.Sim.Data;
using Rts.Sim.Entities;
using Xunit.Abstractions;

namespace Rts.Sim.Tests;

/// <summary>
/// M6-SH4 criterion 6 (rule 47): an AI think allocates 0 bytes over 2,000 ticks, after a 400-tick warm-up, on A's path (the
/// forced reserve named at every think: <see cref="ForcedReserveTests"/>' scene with the Barracks priced 0 / 3,000 wood in a
/// test copy, so the seat saves for it the whole run and holds every other build) and on B's path (the spent drop-off site
/// read at every think: <see cref="SpentDropOffSiteTests"/>' scene). BUG-0914's form: each scene runs once unmeasured first,
/// and a failure names the first allocating tick.
/// </summary>
[Collection(SerialCollection.Name)]
public class M6SH4ThinkCostTests
{
    private readonly ITestOutputHelper _out;

    public M6SH4ThinkCostTests(ITestOutputHelper output) => _out = output;

    private static readonly Lazy<GameData> s_dearBarracks = new(() =>
        ForcedReserveTests.Data("malazan", ForcedReserveTests.StandardOrder("malazan"), dir => ForcedReserveTests.PriceBarracks(dir, 0, 3_000)));

    private readonly record struct Run(long Bytes, int FirstTick, long FirstBytes, int Thinks, int Hits);

    /// <summary>Warms 400 ticks, then measures 2,000 ticks one by one; <paramref name="hit"/> is asked at every measured think's end.</summary>
    private static Run Measure(Simulation sim, Func<AiPlayer, bool> hit)
    {
        AiPlayer ai = sim.AiOf(0)!;
        bool measuring = false;
        int thinks = 0, hits = 0;
        ai.ThoughtForTests = a =>
        {
            if (!measuring) return;
            thinks++;
            if (hit(a)) hits++;
        }; // allocated once, here
        for (int t = 0; t < 400; t++) sim.Tick();
        measuring = true;
        long bytes = 0, firstBytes = 0;
        int firstTick = -1;
        for (int t = 0; t < 2_000; t++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            sim.Tick();
            long tick = GC.GetAllocatedBytesForCurrentThread() - before;
            if (tick != 0 && firstTick < 0) (firstTick, firstBytes) = (sim.TickNumber, tick);
            bytes += tick;
        }
        return new Run(bytes, firstTick, firstBytes, thinks, hits);
    }

    private static Run APath() => Measure(ForcedReserveTests.Scene(s_dearBarracks.Value, "malazan", waves: 1, gold: 200, wood: 0), a => a.ForcedReserve);

    private static Run BPath()
    {
        Simulation sim = SpentDropOffSiteTests.Scene(SpentDropOffSiteTests.MixData, EconomyManager.MaxJoins, 0, out EntityHandle site, out _);
        sim.AiOf(0)!.SentForTests = null; // the scene's command log is a growing list (the test's, not the think's)
        return Measure(sim, a => a.SiteSpent(site.Index) && !a.HasDropOffSite());
    }

    [Fact]
    public void AnAiThink_OnAsPath_TheForcedReserveNamedEveryThink_AllocatesNothing()
    {
        Run warm = APath(), run = APath();
        _out.WriteLine($"A: warm-up twin {warm.Bytes} B; measured {run.Bytes} B over 2,000 ticks (first at {run.FirstTick}: {run.FirstBytes} B); forced reserve named at {run.Hits} of {run.Thinks} thinks");
        Assert.True(run.Thinks > 0 && run.Hits == run.Thinks, $"the forced reserve was named at {run.Hits} of {run.Thinks} thinks");
        Assert.True(run.Bytes == 0, $"A: {run.Bytes} B, the first at tick {run.FirstTick} ({run.FirstBytes} B); the twin {warm.Bytes} B");
    }

    [Fact]
    public void AnAiThink_OnBsPath_TheSpentSiteReadEveryThink_AllocatesNothing()
    {
        Run warm = BPath(), run = BPath();
        _out.WriteLine($"B: warm-up twin {warm.Bytes} B; measured {run.Bytes} B over 2,000 ticks (first at {run.FirstTick}: {run.FirstBytes} B); the site spent and no income at {run.Hits} of {run.Thinks} thinks");
        Assert.True(run.Thinks > 0 && run.Hits == run.Thinks, $"the spent site was read at {run.Hits} of {run.Thinks} thinks");
        Assert.True(run.Bytes == 0, $"B: {run.Bytes} B, the first at tick {run.FirstTick} ({run.FirstBytes} B); the twin {warm.Bytes} B");
    }
}
