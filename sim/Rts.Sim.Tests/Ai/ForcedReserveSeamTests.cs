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
/// M6-SH4 A (BUG-1933): the forced reserve's rows that read its own members (<see cref="AiPlayer.ForcedReserveDue"/>,
/// <see cref="AiPlayer.ForcedReserve"/>, the <see cref="AiPlayer.ForcedReserveOffForTests"/> seam), so they do not build on
/// the base; the scene is <see cref="ForcedReserveTests"/>'. Criterion 1's named-step guards, criterion 5's twin and save.
/// </summary>
public class ForcedReserveSeamTests
{
    private readonly ITestOutputHelper _out;

    public ForcedReserveSeamTests(ITestOutputHelper output) => _out = output;

    private static void Thinks(Simulation sim, int n)
    {
        int think = sim.AiOf(0)!.ThinkTicks;
        for (int k = 0; k < n; k++)
            do sim.Tick(); while ((sim.TickNumber - 1) % think != 0);
    }

    /// <summary>The criterion scene: at the first think the rule holds and names the Barracks (step 1) as the forced reserve, 0 / 150.</summary>
    [Theory]
    [InlineData("malazan")]
    [InlineData("whirlwind")]
    [InlineData("teblor")]
    public void TheCriterionScene_NamesTheArmyBuildingStep_AtTheFirstThink(string faction)
    {
        Simulation sim = ForcedReserveTests.Scene(ForcedReserveTests.Standard(faction), faction, waves: 1, gold: 200, wood: 0);
        bool due = false, forced = false;
        int step = -2, wood = -1;
        sim.AiOf(0)!.ThoughtForTests = a =>
        {
            if (step != -2) return;
            (due, forced, step, wood) = (a.ForcedReserveDue(), a.ForcedReserve, a.ReserveStep, a.ReserveWood);
        };
        Thinks(sim, 1);
        _out.WriteLine($"{faction}: due {due}, forced {forced}, step {step}, reserve wood {wood}");
        Assert.True(due);
        Assert.True(forced);
        Assert.Equal(1, step);
        Assert.Equal(150, wood);
    }

    /// <summary>Guard: with no worker the rule does not hold.</summary>
    [Fact]
    public void Guard_NoWorker_TheRuleDoesNotHold()
    {
        Simulation sim = ForcedReserveTests.Scene(ForcedReserveTests.Standard("malazan"), "malazan", waves: 1, gold: 0, wood: 100); // no gold: no Laborer retrained
        World w = sim.World;
        for (int i = 0; i < w.Units.Capacity; i++)
            if (w.Units.Alive[i] && w.Units.Owner[i] == 0) w.Units.Free(new EntityHandle(i, w.Units.Generation[i]));
        bool any = false;
        sim.AiOf(0)!.ThoughtForTests = a => any |= a.ForcedReserveDue() || a.ForcedReserve;
        Thinks(sim, 20);
        Assert.False(any);
    }

    /// <summary>Guard: an army-building site (the Crossbow Range) stops the rule.</summary>
    [Fact]
    public void Guard_AnArmyBuildingSite_TheRuleDoesNotHold()
    {
        GameData d = ForcedReserveTests.Standard("malazan");
        Simulation sim = ForcedReserveTests.Scene(d, "malazan", waves: 1, gold: 200, wood: 0);
        Assert.True(sim.World.Buildings.Spawn(0, d.FindBuilding("malazan_crossbow_range"), 46 * AiScenes.FlatSize + 4, out _, site: true));
        bool any = false;
        sim.AiOf(0)!.ThoughtForTests = a => any |= a.ForcedReserveDue() || a.ForcedReserve;
        Thinks(sim, 5);
        Assert.False(any);
    }

    /// <summary>Guard: the <c>noReserve</c> Barracks step is never named; the next army-building step (the Crossbow Range, step 2) is.</summary>
    [Fact]
    public void Guard_ANoReserveStep_IsSkipped_TheNextIsNamed()
    {
        Simulation sim = ForcedReserveTests.Scene(ForcedReserveTests.NoReserveData.Value, "malazan", waves: 1, gold: 200, wood: 0);
        int step = -2;
        sim.AiOf(0)!.ThoughtForTests = a => { if (step == -2) step = a.ForcedReserve ? a.ReserveStep : -1; };
        Thinks(sim, 1);
        Assert.Equal(2, step);
    }

    /// <summary>Guard's control: the same Laborer step without <c>throughReserve</c> waits (120 gold - 50 is under the reserve's 100).</summary>
    [Fact]
    public void Guard_WithoutThroughReserve_TheTrainStepWaits()
    {
        GameData d = ForcedReserveTests.GoldBarracks(throughReserve: false).Value;
        Simulation sim = ForcedReserveTests.Scene(d, "malazan", waves: 1, gold: 120, wood: 0);
        List<Command> log = AiScenes.Log(sim, 0);
        Thinks(sim, 3);
        Assert.DoesNotContain(log, c => c.Kind == CommandKind.Train);
    }

    /// <summary>Guard: with <c>WavesStarted</c> 0 the seat plays tick for tick as with the rule switched off (the base's play), 3,000 ticks.</summary>
    [Fact]
    public void Guard_NoWaveSent_PlaysAsWithTheRuleOff()
    {
        GameData d = ForcedReserveTests.Standard("malazan");
        Simulation a = ForcedReserveTests.Scene(d, "malazan", waves: 0, gold: 200, wood: 0);
        Simulation b = ForcedReserveTests.Scene(d, "malazan", waves: 0, gold: 200, wood: 0);
        b.AiOf(0)!.ForcedReserveOffForTests = true;
        for (int t = 0; t < 3_000; t++)
        {
            a.Tick();
            b.Tick();
            Assert.True(a.StateHash() == b.StateHash(), $"diverged at tick {a.TickNumber}");
        }
    }

    /// <summary>The control of the guard above: with a wave sent the two part (the rule acts).</summary>
    [Fact]
    public void WithAWaveSent_TheRulePartsFromTheRuleOff()
    {
        GameData d = ForcedReserveTests.Standard("malazan");
        Simulation a = ForcedReserveTests.Scene(d, "malazan", waves: 1, gold: 200, wood: 0);
        Simulation b = ForcedReserveTests.Scene(d, "malazan", waves: 1, gold: 200, wood: 0);
        b.AiOf(0)!.ForcedReserveOffForTests = true;
        int parted = -1;
        for (int t = 0; t < 3_000 && parted < 0; t++)
        {
            a.Tick();
            b.Tick();
            if (a.StateHash() != b.StateHash()) parted = a.TickNumber;
        }
        _out.WriteLine($"parted at tick {parted}");
        Assert.True(parted > 0);
    }

    /// <summary>Criterion 5: the determinism twin of the criterion scene, 2,000 ticks hash-equal.</summary>
    [Fact]
    public void Twin_SameHashes()
    {
        GameData d = ForcedReserveTests.Standard("malazan");
        Simulation a = ForcedReserveTests.Scene(d, "malazan", 1, 200, 0), b = ForcedReserveTests.Scene(d, "malazan", 1, 200, 0);
        for (int t = 0; t < 2_000; t++)
        {
            a.Tick();
            b.Tick();
            Assert.True(a.StateHash() == b.StateHash(), $"twins diverged at tick {a.TickNumber}");
        }
    }

    /// <summary>
    /// Criterion 5: a save between two thinks of the forced reserve (named at the think before) loads to the same state, saves
    /// to the same bytes and plays the same 1,000 ticks; the format is the current one (12 since M6-S18, its own step; was 11).
    /// </summary>
    [Fact]
    public void ASaveBetweenTwoThinks_OfTheForcedReserve_FollowsTheRun()
    {
        Assert.Equal(12, SaveFormat.CurrentVersion); // M6-S18: format 12 (was 11)
        GameData d = ForcedReserveTests.Standard("malazan");
        Simulation a = ForcedReserveTests.Scene(d, "malazan", 1, 200, 0);
        bool forced = false;
        a.AiOf(0)!.ThoughtForTests = x => forced = x.ForcedReserve;
        Thinks(a, 3);
        Assert.True(forced, "the forced reserve was not named at the last think");
        a.Tick();
        byte[] bytes = SaveTestRun.Save(a);
        Simulation load = SaveTestRun.Load(d, bytes);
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
