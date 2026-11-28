using System.Numerics;
using Rts.Sim.Abilities;
using Rts.Sim.Commands;
using Rts.Sim.Data;
using Rts.Sim.Determinism;
using Rts.Sim.Entities;
using Rts.Sim.Map;
using Rts.Sim.Replays;
using Rts.Sim.Tests.Save;
using Xunit.Abstractions;

namespace Rts.Sim.Tests;

/// <summary>
/// M8-5 criterion 9: a 2,000-tick match on the test data (<see cref="TeleportScenes"/>), two hostile players on a generated
/// map (cliffs, trees, the edge: the snap gets used), each with four Cadre Mages casting the quick test teleport
/// (<c>zz_test_teleport_quick</c>: 4 s cooldown) at a random point in range whenever it is ready, among infantry that
/// attack-move into the other side. Twins hash-equal after every tick; a save taken mid-cast (during <c>castTime</c>) and one
/// taken on the tick after a resolve, each loaded and continued beside the run, hash-equal to it after every tick to the
/// end; the recording plays back equal. At least 20 teleports resolve.
/// </summary>
public class TeleportMatchTests
{
    private const int Ticks = 2000;
    private const int Capacity = 64;
    private static GameData D => TeleportScenes.Data;
    private readonly ITestOutputHelper _out;

    public TeleportMatchTests(ITestOutputHelper output) => _out = output;

    private static Simulation NewSim(ulong seed, out ReplayRecorder? recorder, bool record)
    {
        var sim = new Simulation(new SimConfig(seed, 2, Capacity, 1024) { Data = D });
        recorder = record ? new ReplayRecorder(sim, checkpointInterval: 50, commandCapacity: 16_384) : null;
        NavGrid g = sim.World.NavGrid;
        var open = new List<int>();
        for (int c = 0; c < g.Width * g.Height; c++)
            if (g.IsPassable(c % g.Width, c / g.Width)) open.Add(c);
        var rng = new SimRng(seed, 851);
        int centre = open[rng.NextInt(0, open.Count)];
        int cx = centre % g.Width, cy = centre / g.Width;
        int mage = TeleportScenes.Mage(D), heavy = TeleportScenes.Infantry(D), raider = D.FindUnit("whirlwind_raider"), cat = TeleportScenes.Catapult(D);
        for (int p = 0; p < 2; p++)
            for (int k = 0; k < 16; k++)
            {
                int type = k < 4 ? mage : k == 4 ? cat : p == 0 ? heavy : raider;
                int at = Near(g, open, cx + (p == 0 ? -12 : 12), cy, ref rng);
                sim.Enqueue(Command.SpawnUnit(p, type, g.CellCenter(at % g.Width, at / g.Width)));
            }
        return sim;
    }

    private static int Near(NavGrid g, List<int> open, int x, int y, ref SimRng rng)
    {
        for (int tries = 0; tries < 30; tries++)
        {
            int px = x + rng.NextInt(-3, 4), py = y + rng.NextInt(-3, 4);
            if (g.IsPassable(px, py)) return py * g.Width + px;
        }
        return open[rng.NextInt(0, open.Count)];
    }

    /// <summary>
    /// This tick's commands, read off <paramref name="sim"/>: every 150 ticks the non-mages move to a random point within 8 m
    /// (until tick 1,200; teleports then carry walkers) or attack-move to a random live enemy (from tick 1,200: the sides
    /// meet); every mage that is free and whose quick teleport is ready casts it at a random point within 10 m (on the map).
    /// </summary>
    private static void Orders(Simulation sim, ref SimRng rng, List<Command> into)
    {
        into.Clear();
        World w = sim.World;
        UnitStore u = w.Units;
        int mage = TeleportScenes.Mage(D), quick = TeleportScenes.Slot(D, mage, TeleportScenes.Quick);
        float edge = w.NavGrid.Width * MapConstants.CellSize - 1f;
        for (int i = 0; i < u.Capacity; i++)
        {
            if (!u.Alive[i]) continue;
            var h = new EntityHandle(i, u.Generation[i]);
            if (u.TypeId[i] == mage)
            {
                if (u.CastAbility[i] >= 0 || sim.TickNumber + 1 < u.AbilityReadyTick[i * DataLimits.MaxUnitAbilities + quick]) continue;
                Vector2 to = u.Position[i] + new Vector2(rng.NextInt(-700, 701) / 100f, rng.NextInt(-700, 701) / 100f);
                to = Vector2.Clamp(to, new Vector2(1f, 1f), new Vector2(edge, edge));
                into.Add(Command.UseAbility(u.Owner[i], h, quick, to));
            }
            else if (sim.TickNumber % 150 == 3 && sim.TickNumber < 1200)
            {
                Vector2 to = Vector2.Clamp(u.Position[i] + new Vector2(rng.NextInt(-800, 801) / 100f, rng.NextInt(-800, 801) / 100f), new Vector2(1f, 1f), new Vector2(edge, edge));
                into.Add(Command.Move(u.Owner[i], h, to));
            }
            else if (sim.TickNumber % 150 == 3)
            {
                Vector2 to = u.Position[i];
                for (int tries = 0; tries < 8; tries++)
                {
                    int j = rng.NextInt(0, u.Capacity);
                    if (u.Alive[j] && u.Owner[j] != u.Owner[i]) { to = u.Position[j]; break; }
                }
                into.Add(Command.AttackMove(u.Owner[i], h, to));
            }
        }
    }

    private static bool AnyMidCast(World w)
    {
        UnitStore u = w.Units;
        for (int i = 0; i < u.Capacity; i++)
            if (u.Alive[i] && u.State[i] == UnitState.Casting && u.CastTicks[i] > 1 && TeleportSystem.IsTeleport(w.Data.Abilities[w.Data.Units[u.TypeId[i]].Abilities[u.CastAbility[i]]]))
                return true;
        return false;
    }

    private static int Teleports(World w)
    {
        int n = 0, quick = w.Data.FindAbility(TeleportScenes.Quick);
        foreach (AbilityEvent e in w.AbilityEvents)
            if (e.Resolved && !e.Dropped && e.Ability == quick) n++;
        return n;
    }

    private static Simulation SaveAndLoad(Simulation sim)
    {
        byte[] bytes = SaveTestRun.Save(sim);
        Simulation loaded = SaveTestRun.Load(D, bytes);
        Assert.True(bytes.AsSpan().SequenceEqual(SaveTestRun.Save(loaded)), "save -> load -> save differs");
        Assert.Equal(sim.StateHash(), loaded.StateHash());
        return loaded;
    }

    [Theory]
    [InlineData(1UL)]
    [InlineData(4UL)]
    public void ATeleportMatch_Twins_ASaveMidCast_ASaveAfterAResolve_AndTheReplay_AllHashEqual(ulong seed)
    {
        Simulation a = NewSim(seed, out ReplayRecorder? rec, record: true), b = NewSim(seed, out _, record: false);
        Simulation? midCast = null, afterResolve = null;
        int midCastAt = -1, afterResolveAt = -1, teleports = 0, snapped = 0;
        var rng = new SimRng(seed, 852);
        var commands = new List<Command>();
        for (int t = 0; t < Ticks; t++)
        {
            if (midCast == null && t >= 300 && AnyMidCast(a.World))
            {
                midCast = SaveAndLoad(a);
                midCastAt = t;
            }
            Orders(a, ref rng, commands);
            foreach (Command c in commands)
            {
                a.Enqueue(c);
                b.Enqueue(c);
                midCast?.Enqueue(c);
                afterResolve?.Enqueue(c);
            }
            a.Tick();
            b.Tick();
            midCast?.Tick();
            afterResolve?.Tick();
            ulong hash = a.StateHash();
            Assert.True(b.StateHash() == hash, $"seed {seed}: twins differ after tick {t}");
            Assert.True(midCast == null || midCast.StateHash() == hash, $"seed {seed}: the copy saved mid-cast at {midCastAt} differs after tick {t}");
            Assert.True(afterResolve == null || afterResolve.StateHash() == hash, $"seed {seed}: the copy saved after a resolve at {afterResolveAt} differs after tick {t}");
            int now = Teleports(a.World);
            teleports += now;
            snapped += Snapped(a.World);
            if (afterResolve == null && t >= 600 && now > 0)
            {
                afterResolve = SaveAndLoad(a);
                afterResolveAt = t;
            }
        }
        _out.WriteLine($"seed {seed}: {teleports} teleports, {snapped} units set on a cell centre after one; saved mid-cast before tick {midCastAt}, "
            + $"after a resolve after tick {afterResolveAt}; units left {a.World.Units.Count}, kills {a.World.Kills[0]}/{a.World.Kills[1]}");
        Assert.True(teleports >= 20, $"only {teleports} teleports");
        Assert.True(midCast != null && afterResolve != null, "a save point was never reached");
        Replay replay = rec!.ToReplay();
        Assert.Equal(ReplayError.None, ReplayFormat.TryRead(ReplayFormat.Write(replay), out Replay? back));
        ReplayResult result = ReplayPlayer.Run(back!, D);
        Assert.True(result.Ok, $"seed {seed}: replay {result.Error} at tick {result.Tick}");
        Assert.Equal(Ticks, result.TicksRun);
    }

    /// <summary>Live units standing exactly on a cell centre with no slide drawn this tick: a rough count of the snaps (and of units placed on centres).</summary>
    private static int Snapped(World w)
    {
        if (Teleports(w) == 0) return 0;
        UnitStore u = w.Units;
        int n = 0;
        for (int i = 0; i < u.Capacity; i++)
        {
            if (!u.Alive[i] || u.Position[i] != u.PrevPosition[i] || !w.NavGrid.WorldToCell(u.Position[i], out int x, out int y)) continue;
            if (w.NavGrid.CellCenter(x, y) == u.Position[i]) n++;
        }
        return n;
    }
}
