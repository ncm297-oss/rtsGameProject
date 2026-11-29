using System.Numerics;
using Rts.Sim.Combat;
using Rts.Sim.Commands;
using Rts.Sim.Data;
using Rts.Sim.Entities;
using Rts.Sim.Tests.Save;
using Xunit.Abstractions;

namespace Rts.Sim.Tests.Stress;

/// <summary>
/// QA (2026-11-28-2357, M8-6 D, BUG-1936): a replay and a save across two processes, between a teleport's carry and the
/// landing of a shot that lost its victim. Real ticks: a Crossbowman of player 1 shoots the Mage and the Heavy Infantry
/// while the Mage casts the test teleport; the first cast delay whose resolve leaves a lost shot in flight is the scene.
/// This process saves on that tick and runs 40 more; a fresh child <c>dotnet test</c> of this row (1) plays the scene from
/// scratch (a replay of the same commands) and (2) loads this process's save, and prints both 40-tick hash lists, which
/// must equal this process's.
/// </summary>
public class M86TwoProcessQaStressTests
{
    private const string Variable = "RTS_QA_M86_TWO_PROCESS";
    private const string Marker = "QA-M86-2P ";
    private const int After = 40;
    private readonly ITestOutputHelper _out;

    public M86TwoProcessQaStressTests(ITestOutputHelper output) => _out = output;

    private static GameData D => TeleportScenes.Data;

    private static Simulation Scene(int delay, out EntityHandle mage)
    {
        Simulation sim = TestSim.Explored(new Simulation(new SimConfig(1, 2, 128, 8 * 128 + 32) { Data = D, Combat = true }, LocalMovementTests.Flat(64)));
        UnitStore u = sim.World.Units;
        Vector2 c = CombatScenes.At(sim, 16, 16);
        mage = CombatScenes.Place(sim, 0, TeleportScenes.Mage(D), c);
        EntityHandle victim = CombatScenes.Place(sim, 0, TeleportScenes.Infantry(D), c + new Vector2(1.5f, 0f));
        CombatScenes.Place(sim, 1, D.FindUnit("malazan_crossbowman"), c + new Vector2(1.5f, 12f));
        u.Hold[mage.Index] = u.Hold[victim.Index] = true;
        sim.World.Spatial.Rebuild(u);
        for (int t = 0; t < delay; t++) sim.Tick();
        sim.Enqueue(Command.UseAbility(0, mage, TeleportScenes.Slot(D, TeleportScenes.Mage(D), TeleportScenes.Step), c + new Vector2(-6f, 0f)));
        return sim;
    }

    private static bool LostShotInFlight(World w)
    {
        ProjectileStore p = w.Projectiles;
        for (int k = 0; k < p.Capacity; k++)
            if (p.Alive[k] && !p.VictimIsBuilding[k] && p.Victim[k].Generation == ProjectileSystem.LostVictimGeneration) return true;
        return false;
    }

    /// <summary>The first delay (and the tick count from its start) whose resolve leaves a lost shot in flight; the sim stopped there.</summary>
    private static Simulation AtTheLostShot(out int delay, out int ticks)
    {
        for (delay = 0; delay < 120; delay++)
        {
            Simulation sim = Scene(delay, out EntityHandle mage);
            for (ticks = 0; ticks < 200; ticks++)
            {
                sim.Tick();
                if (AbilityScenes.Had(sim, mage, resolved: true))
                {
                    if (LostShotInFlight(sim.World)) return sim;
                    break;
                }
            }
        }
        throw new Xunit.Sdk.XunitException("no delay left a lost shot in flight");
    }

    private static string Hashes(Simulation sim)
    {
        var list = new List<string>();
        for (int t = 0; t < After; t++)
        {
            sim.Tick();
            list.Add(sim.StateHash().ToString("X16"));
        }
        Assert.False(LostShotInFlight(sim.World), "the lost shot never landed");
        return string.Join(",", list);
    }

    [Fact]
    [Trait("Category", "Stress")]
    public void ASaveAndAReplay_BetweenTheCarryAndTheLanding_EqualAcrossTwoProcesses()
    {
        string? path = Environment.GetEnvironmentVariable(Variable);
        if (!string.IsNullOrEmpty(path))
        {
            // The child: the scene from scratch (the same commands, a replay), then the parent's save.
            Simulation replay = AtTheLostShot(out _, out _);
            Simulation loaded = SaveTestRun.Load(D, File.ReadAllBytes(path));
            Assert.Equal(replay.StateHash(), loaded.StateHash());
            _out.WriteLine(Marker + Hashes(replay) + "|" + Hashes(loaded));
            return;
        }
        Simulation sim = AtTheLostShot(out int delay, out int ticks);
        string file = Path.Combine(Path.GetTempPath(), $"qa-m86-2p-{Environment.ProcessId}.sav");
        File.WriteAllBytes(file, SaveTestRun.Save(sim));
        try
        {
            string mine = Hashes(sim);
            string child = MapFileTests.RunChild(typeof(M86TwoProcessQaStressTests), nameof(ASaveAndAReplay_BetweenTheCarryAndTheLanding_EqualAcrossTwoProcesses), Variable, Marker, 300, file);
            Assert.Equal(mine + "|" + mine, child);
            _out.WriteLine($"delay {delay}, resolve after {ticks + 1} ticks; {After} ticks equal in the replay and the loaded save of the child");
        }
        finally
        {
            File.Delete(file);
        }
    }
}
