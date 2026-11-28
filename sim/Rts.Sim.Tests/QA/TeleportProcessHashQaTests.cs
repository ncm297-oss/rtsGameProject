using System.Numerics;
using Rts.Sim.Abilities;
using Rts.Sim.Commands;
using Rts.Sim.Data;
using Rts.Sim.Determinism;
using Rts.Sim.Entities;
using Rts.Sim.Map;
using Xunit.Abstractions;

namespace Rts.Sim.Tests.QA;

/// <summary>
/// QA, M8-5 (session 2026-11-28-0327): a 2,000-tick teleport match on test data whose state hash every 100 ticks is printed
/// (and, with <c>RTS_QA_HASH_OUT</c> set, appended to that file), so two separate test processes can be compared (criterion
/// 9 across processes). Combat on, four Cadre Mages a side casting the quick test teleport whenever ready, at points up to
/// 10 m off (edges clamped onto the map), infantry attack-moving from tick 600. In-process it asserts twins and at least 20
/// teleports.
/// </summary>
public class TeleportProcessHashQaTests
{
    private readonly ITestOutputHelper _out;

    public TeleportProcessHashQaTests(ITestOutputHelper output) => _out = output;

    private static GameData D => TeleportScenes.Data;

    [Theory]
    [InlineData(21UL)]
    [InlineData(22UL)]
    public void TeleportMatch_HashesPrintedForACrossProcessCompare(ulong seed)
    {
        Simulation a = NewSim(seed), b = NewSim(seed);
        var rng = new SimRng(seed, 853);
        var lines = new List<string>();
        int teleports = 0, quick = D.FindAbility(TeleportScenes.Quick);
        var cmds = new List<Command>();
        string? saveDir = Environment.GetEnvironmentVariable("RTS_QA_SAVE_DIR");
        bool swapped = false;
        for (int t = 0; t < 2000; t++)
        {
            if (!swapped && !string.IsNullOrEmpty(saveDir) && t >= 300 && MidTeleportCast(a.World))
            {
                // Process 1 writes a save taken mid-cast; process 2 (the file there) loads that file in place of the twin.
                string path = Path.Combine(saveDir, $"teleport-{seed}.sav");
                if (!File.Exists(path)) File.WriteAllBytes(path, Rts.Sim.Tests.Save.SaveTestRun.Save(a));
                else
                {
                    b = Rts.Sim.Tests.Save.SaveTestRun.Load(D, File.ReadAllBytes(path));
                    lines.Add($"seed {seed}: loaded the other process's save before tick {t}");
                }
                Assert.Equal(a.StateHash(), b.StateHash());
                swapped = true;
            }
            Orders(a, ref rng, cmds);
            foreach (Command c in cmds) { a.Enqueue(c); b.Enqueue(c); }
            a.Tick();
            b.Tick();
            Assert.True(a.StateHash() == b.StateHash(), $"twins differ after tick {t}");
            foreach (AbilityEvent e in a.World.AbilityEvents) if (e.Resolved && !e.Dropped && e.Ability == quick) teleports++;
            if ((t + 1) % 100 == 0) lines.Add($"seed {seed} tick {t + 1}: {a.StateHash():X16}");
        }
        lines.Add($"seed {seed}: {teleports} teleports");
        foreach (string l in lines) _out.WriteLine(l);
        string? file = Environment.GetEnvironmentVariable("RTS_QA_HASH_OUT");
        if (!string.IsNullOrEmpty(file)) File.AppendAllLines(file, lines);
        Assert.True(teleports >= 20, $"only {teleports} teleports");
    }

    private static bool MidTeleportCast(World w)
    {
        UnitStore u = w.Units;
        for (int i = 0; i < u.Capacity; i++)
            if (u.Alive[i] && u.State[i] == UnitState.Casting && u.CastTicks[i] > 1
                && TeleportSystem.IsTeleport(w.Data.Abilities[w.Data.Units[u.TypeId[i]].Abilities[u.CastAbility[i]]]))
                return true;
        return false;
    }

    private static Simulation NewSim(ulong seed)
    {
        var sim = new Simulation(new SimConfig(seed, 2, 64, 1024) { Data = D });
        NavGrid g = sim.World.NavGrid;
        var rng = new SimRng(seed, 854);
        var open = new List<int>();
        for (int c = 0; c < g.Width * g.Height; c++) if (g.IsPassable(c % g.Width, c / g.Width)) open.Add(c);
        int centre = open[rng.NextInt(0, open.Count)];
        for (int p = 0; p < 2; p++)
            for (int k = 0; k < 14; k++)
            {
                int type = k < 4 ? TeleportScenes.Mage(D) : p == 0 ? TeleportScenes.Infantry(D) : TeleportScenes.Warrior(D);
                int at = open[rng.NextInt(0, open.Count)];
                int cx = centre % g.Width + (p == 0 ? -10 : 10) + rng.NextInt(-3, 4), cy = centre / g.Width + rng.NextInt(-3, 4);
                if (g.IsPassable(cx, cy)) at = cy * g.Width + cx;
                sim.Enqueue(Command.SpawnUnit(p, type, g.CellCenter(at % g.Width, at / g.Width)));
            }
        return sim;
    }

    private static void Orders(Simulation sim, ref SimRng rng, List<Command> into)
    {
        into.Clear();
        UnitStore u = sim.World.Units;
        int mage = TeleportScenes.Mage(D), slot = TeleportScenes.Slot(D, mage, TeleportScenes.Quick);
        float edge = sim.World.NavGrid.Width * MapConstants.CellSize - 0.5f;
        for (int i = 0; i < u.Capacity; i++)
        {
            if (!u.Alive[i]) continue;
            var h = new EntityHandle(i, u.Generation[i]);
            if (u.TypeId[i] == mage)
            {
                if (u.CastAbility[i] >= 0 || sim.TickNumber + 1 < u.AbilityReadyTick[i * DataLimits.MaxUnitAbilities + slot]) continue;
                Vector2 to = Vector2.Clamp(u.Position[i] + new Vector2(rng.NextInt(-1000, 1001) / 100f, rng.NextInt(-1000, 1001) / 100f), new Vector2(0.5f), new Vector2(edge));
                into.Add(Command.UseAbility(u.Owner[i], h, slot, to));
            }
            else if (sim.TickNumber % 200 == 7 && sim.TickNumber >= 600)
            {
                for (int tries = 0; tries < 8; tries++)
                {
                    int j = rng.NextInt(0, u.Capacity);
                    if (u.Alive[j] && u.Owner[j] != u.Owner[i]) { into.Add(Command.AttackMove(u.Owner[i], h, u.Position[j])); break; }
                }
            }
        }
    }
}
