using System.Collections.Immutable;
using System.Numerics;
using Rts.Sim.Combat;
using Rts.Sim.Commands;
using Rts.Sim.Data;
using Rts.Sim.Entities;
using Rts.Sim.Map;
using Rts.Sim.Tests.Save;
using Xunit.Abstractions;

namespace Rts.Sim.Tests.QA;

/// <summary>
/// QA M6-S18 re-check (fix round 1, BUG-1996): the edges of <c>DropSwing</c>'s <c>counted</c> rule. docs/03 "For the view
/// track (M6-S18)": GivenUp is written on the tick the windup is dropped when that tick is before T + W, including phases
/// 11 / 11b; ReleasedNothing only on T + W itself. Here: a windup started in phase 10 and dropped in phase 11 of the same
/// tick; two drops of one tick, one in phase 11 and one in 11b; a save at every tick round phase-11 drops, loaded and run on;
/// and several brawl layouts with seeded Stops and re-orders, checked every tick against the view's note
/// (<see cref="SwingEndQaTests.Oracle"/>).
/// </summary>
public class SwingEndRecheckQaTests(ITestOutputHelper output)
{
    private static (Simulation Sim, EntityHandle Bow, EntityHandle Target) CrossbowScene()
    {
        Simulation sim = CombatScenes.Flat(48, units: 16);
        GameData d = sim.World.Data;
        int xbow = d.FindUnit("malazan_crossbowman");
        AttackDef attack = d.Units[xbow].Attack;
        Vector2 at = CombatScenes.At(sim, 10, 12);
        EntityHandle a = CombatScenes.Place(sim, 0, xbow, at);
        float radii = d.Units[xbow].Radius + d.Units[CombatScenes.HeavyInfantry].Radius;
        EntityHandle target = CombatScenes.Place(sim, 1, CombatScenes.HeavyInfantry, at + new Vector2(radii + attack.MinRange + (attack.Range - attack.MinRange) / 3f, 0f));
        sim.World.Units.Hold[target.Index] = true;
        CombatScenes.Spot(sim, 0, target);
        sim.Enqueue(Command.Attack(0, a, target, false));
        return (sim, a, target);
    }

    /// <summary>A player-0 Heavy Infantry touching <paramref name="victim"/>, holding, whose blow releases in the next phase 10 and lands in its phase 11.</summary>
    private static void PlaceKiller(Simulation sim, EntityHandle victim)
    {
        UnitStore u = sim.World.Units;
        GameData d = sim.World.Data;
        int hi = CombatScenes.HeavyInfantry;
        EntityHandle killer = CombatScenes.Place(sim, 0, hi, u.Position[victim.Index] + new Vector2(0f, d.Units[hi].Radius * 2f + 0.05f));
        u.Target[killer.Index] = victim;
        u.TargetIsBuilding[killer.Index] = false;
        u.Hold[killer.Index] = true;
        u.State[killer.Index] = UnitState.Attacking;
        u.WindupTicks[killer.Index] = 1;
        u.CooldownTicks[killer.Index] = d.Units[hi].Attack.CooldownTicks;
        u.Hp[victim.Index] = 1;
    }

    /// <summary>
    /// The windup starts in phase 10 of tick T and its target is killed by a blow in phase 11 of T: GivenUp (T is before
    /// T + W). The view reads it from tick T + 1 with no windup and nothing of the cooldown gone: given up.
    /// </summary>
    [Fact]
    public void AWindupStartedThisTick_WhoseTargetDiesInPhase11_ReadsGivenUp()
    {
        (Simulation probe, EntityHandle pb, _) = CrossbowScene();
        int n = CombatScenes.RunUntil(probe, () => probe.World.Units.WindupTicks[pb.Index] > 0, 400);
        Assert.True(probe.World.Units.WindupTicks[pb.Index] > 0, "the probe never swung");

        (Simulation sim, EntityHandle a, EntityHandle target) = CrossbowScene();
        for (int k = 0; k < n - 1; k++) sim.Tick();
        UnitStore u = sim.World.Units;
        AttackDef attack = sim.World.Data.Units[u.TypeId[a.Index]].Attack;
        Assert.Equal(0, u.WindupTicks[a.Index]);
        Assert.Equal(SwingEnd.None, u.LastSwing[a.Index]);
        PlaceKiller(sim, target);
        sim.Tick();
        Assert.False(u.IsAlive(target), "the blow must kill the target in phase 11 of the tick the windup starts");
        Assert.Equal(attack.CooldownTicks, u.CooldownTicks[a.Index]); // the swing started in this tick's phase 10
        Assert.Equal(0, u.WindupTicks[a.Index]);
        Assert.Equal(SwingEnd.GivenUp, u.LastSwing[a.Index]);
        // And it stays so after a save and load.
        Simulation loaded = SaveTestRun.Load(TestSim.Data, SaveTestRun.Save(sim));
        Assert.Equal(SwingEnd.GivenUp, loaded.World.Units.LastSwing[a.Index]);
    }

    /// <summary>
    /// Two drops in one tick, both one tick before their release: a Crossbowman whose target (player 1's last unit) is
    /// killed in phase 11, and a Ram whose house collapses in phase 11b when player 1 is defeated. The second
    /// <c>DropDeadReferences</c> must not rewrite the first's value; both read GivenUp.
    /// </summary>
    [Fact]
    public void ADropInPhase11_AndAnotherInPhase11b_OfOneTick_BothReadGivenUp()
    {
        Simulation sim = CombatScenes.Flat(48, units: 16);
        GameData d = sim.World.Data;
        UnitStore u = sim.World.Units;
        int ramType = d.FindUnit("whirlwind_battering_ram");
        int house = d.FindBuilding("malazan_billet");
        Assert.True(sim.World.Buildings.Spawn(1, house, 11 * sim.World.NavGrid.Width + 11, out EntityHandle home));
        int fw = d.Buildings[house].FootprintWidth;
        EntityHandle ram = CombatScenes.Place(sim, 0, ramType, CombatScenes.At(sim, 10, 12));
        u.Position[ram.Index] = new Vector2(11 * MapConstants.CellSize - d.Units[ramType].Radius - 0.1f, (11 + fw * 0.5f) * MapConstants.CellSize);
        u.PrevPosition[ram.Index] = u.Position[ram.Index];
        CombatScenes.Spotter(sim, 0, CombatScenes.At(sim, 10, 10));
        EntityHandle keeper = CombatScenes.Place(sim, 1, CombatScenes.HeavyInfantry, CombatScenes.At(sim, 40, 40));
        u.Hold[keeper.Index] = true;
        CombatScenes.Spot(sim, 0, keeper);
        sim.Enqueue(Command.Attack(0, ram, home, true));
        CombatScenes.RunUntil(sim, () => u.WindupTicks[ram.Index] > 0, 400);
        while (u.WindupTicks[ram.Index] > 2) sim.Tick();
        Assert.Equal(2, u.WindupTicks[ram.Index]);

        // A Crossbowman mid-windup on the keeper, two ticks from its release, as the Ram is.
        int xbow = d.FindUnit("malazan_crossbowman");
        AttackDef bowAttack = d.Units[xbow].Attack;
        float radii = d.Units[xbow].Radius + d.Units[CombatScenes.HeavyInfantry].Radius;
        EntityHandle bow = CombatScenes.Place(sim, 0, xbow, u.Position[keeper.Index] - new Vector2(radii + bowAttack.MinRange + (bowAttack.Range - bowAttack.MinRange) / 3f, 0f));
        u.PrevPosition[bow.Index] = u.Position[bow.Index];
        u.Target[bow.Index] = keeper;
        u.TargetIsBuilding[bow.Index] = false;
        u.Hold[bow.Index] = true;
        u.State[bow.Index] = UnitState.Attacking;
        u.WindupTicks[bow.Index] = 2;
        u.CooldownTicks[bow.Index] = bowAttack.CooldownTicks - (bowAttack.WindupTicks - 2);
        PlaceKiller(sim, keeper);
        Assert.False(sim.World.IsDefeated(1));

        sim.Tick();
        Assert.False(u.IsAlive(keeper), "the blow must kill player 1's last unit in phase 11");
        Assert.True(sim.World.IsDefeated(1), "player 1 must be defeated in phase 11b");
        Assert.False(sim.World.Buildings.IsAlive(home), "the house must collapse in phase 11b");
        output.WriteLine($"bow: windup {u.WindupTicks[bow.Index]} {u.LastSwing[bow.Index]}; ram: windup {u.WindupTicks[ram.Index]} {u.LastSwing[ram.Index]}");
        Assert.Equal(0, u.WindupTicks[bow.Index]);
        Assert.Equal(0, u.WindupTicks[ram.Index]);
        Assert.Equal(SwingEnd.GivenUp, u.LastSwing[bow.Index]);
        Assert.Equal(SwingEnd.GivenUp, u.LastSwing[ram.Index]);
    }

    /// <summary>
    /// A save at every tick from 220 to 290 of QA's brawl (the window holds its phase-11 drops the tick before a release),
    /// each loaded, saved again (byte-identical) and run alongside the live sim for 15 ticks: the state hash and every unit's
    /// swing end equal on every tick.
    /// </summary>
    [Fact]
    [Trait("Category", "Stress")] // 71 save-load-save round trips: 44 s alone in Debug, minutes on a shared machine; Release
    public void ASaveAtEveryTickRoundPhase11Drops_LoadsAndRunsOnWithTheSameSwingEnds()
    {
        Simulation sim = SwingEndQaTests.Brawl(11, out GameData d);
        UnitStore u = sim.World.Units;
        while (sim.TickNumber < 220) sim.Tick();
        var twins = new List<(Simulation Twin, int SavedAt)>();
        var prevWindup = new int[u.Capacity];
        var prevGen = new int[u.Capacity];
        int phase11Drops = 0, compared = 0;
        while (sim.TickNumber < 300)
        {
            if (sim.TickNumber <= 290)
            {
                byte[] bytes = SaveTestRun.Save(sim);
                Simulation twin = SaveTestRun.Load(TestSim.Data, bytes);
                Assert.Equal(bytes, SaveTestRun.Save(twin));
                Assert.Equal(u.LastSwing, twin.World.Units.LastSwing);
                twins.Add((twin, sim.TickNumber));
            }
            for (int i = 0; i < u.Capacity; i++)
            {
                prevWindup[i] = u.Alive[i] ? u.WindupTicks[i] : 0;
                prevGen[i] = u.Generation[i];
            }
            sim.Tick();
            for (int i = 0; i < u.Capacity; i++)
            {
                if (!u.Alive[i] || prevGen[i] != u.Generation[i] || prevWindup[i] == 0 || u.WindupTicks[i] != 0) continue;
                AttackDef attack = d.Units[u.TypeId[i]].Attack;
                // Dropped after phase 10 counted it to its last tick: a phase-11 drop the tick before the release.
                if (prevWindup[i] == 2 && attack.CooldownTicks - u.CooldownTicks[i] == attack.WindupTicks - 1)
                {
                    phase11Drops++;
                    Assert.Equal(SwingEnd.GivenUp, u.LastSwing[i]);
                }
            }
            ulong hash = sim.StateHash();
            foreach ((Simulation twin, int savedAt) in twins)
            {
                // Each twin runs 15 ticks past its save: enough to straddle a drop saved before it (a windup is 6 to 9 ticks).
                if (sim.TickNumber - savedAt > 15) continue;
                twin.Tick();
                Assert.Equal(sim.TickNumber, twin.TickNumber);
                Assert.Equal(hash, twin.StateHash());
                Assert.Equal(u.LastSwing, twin.World.Units.LastSwing);
                compared++;
            }
        }
        output.WriteLine($"twins {twins.Count}, twin-ticks compared {compared}, phase-11 drops the tick before a release {phase11Drops}");
        Assert.True(phase11Drops > 0, "the window holds no phase-11 drop: the row no longer covers BUG-1996");
    }

    /// <summary>
    /// Brawl layouts mixed by a seed (unit kinds per slot, rows shuffled), with seeded Stops and re-ordered attack-moves to
    /// random units on random ticks, 900 ticks each: every tick, every unit's swing end is what the view notes. All three
    /// written values are seen across the layouts, and phase-11 drops the tick before a release occur.
    /// </summary>
    [Fact]
    public void SeededBrawlsWithStopsAndReorders_TheSimsSwingEnd_IsWhatTheViewNotes_EveryTick()
    {
        int checkedTotal = 0, givenUp = 0, releases = 0, phase11Drops = 0;
        var seen = new int[4];
        var wrong = new List<string>();
        foreach (int seed in new[] { 3, 17, 29, 41, 58 })
        {
            Simulation sim = SeededBrawl(seed);
            UnitStore u = sim.World.Units;
            GameData d = sim.World.Data;
            var oracle = new SwingEndQaTests.Oracle(u.Capacity);
            uint rng = (uint)seed * 2654435761u + 1u;
            uint Next() { rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5; return rng; }
            var prevWindup = new int[u.Capacity];
            var prevGen = new int[u.Capacity];
            while (sim.TickNumber < 900)
            {
                if (Next() % 4 == 0)
                {
                    int k = (int)(Next() % (uint)u.Capacity);
                    if (u.Alive[k])
                    {
                        var h = new EntityHandle(k, u.Generation[k]);
                        if (Next() % 2 == 0) sim.Enqueue(Command.Stop(u.Owner[k], h));
                        else sim.Enqueue(Command.AttackMove(u.Owner[k], h, sim.World.NavGrid.CellCenter(u.Owner[k] == 0 ? 38 : 22, 20 + (int)(Next() % 24))));
                    }
                }
                for (int i = 0; i < u.Capacity; i++)
                {
                    prevWindup[i] = u.Alive[i] ? u.WindupTicks[i] : 0;
                    prevGen[i] = u.Generation[i];
                }
                sim.Tick();
                oracle.Check(sim.World);
                for (int i = 0; i < u.Capacity; i++)
                {
                    if (!u.Alive[i]) continue;
                    seen[(int)u.LastSwing[i]]++;
                    if (prevGen[i] != u.Generation[i] || prevWindup[i] != 2 || u.WindupTicks[i] != 0) continue;
                    AttackDef attack = d.Units[u.TypeId[i]].Attack;
                    if (attack.CooldownTicks - u.CooldownTicks[i] == attack.WindupTicks - 1) phase11Drops++;
                }
            }
            checkedTotal += oracle.Checked;
            givenUp += oracle.GivenUpSeen;
            releases += oracle.ReleaseSeen;
            foreach (string w in oracle.Wrong) wrong.Add($"seed {seed}: {w}");
        }
        output.WriteLine($"checked {checkedTotal}, given-up notes {givenUp}, release ticks {releases}, phase-11 drops {phase11Drops}, wrong {wrong.Count}");
        output.WriteLine($"unit-ticks reading none / given up / released nothing / released: {string.Join(" / ", seen)}");
        foreach (string w in wrong.Take(20)) output.WriteLine(w);
        Assert.Empty(wrong);
        Assert.True(seen[1] > 0 && seen[2] > 0 && seen[3] > 0, "a written value never seen");
        Assert.True(phase11Drops > 0, "no phase-11 drop the tick before a release: the row no longer covers BUG-1996");
    }

    private static Simulation SeededBrawl(int seed)
    {
        var seats = ImmutableArray.Create(new PlayerSeat(0, SeatController.Human, AiDifficulty.Normal), new PlayerSeat(1, SeatController.Human, AiDifficulty.Normal));
        var config = new SimConfig((ulong)seed, 2, 128, 4096)
        {
            Data = TestSim.Data,
            Map = MapGenParams.Default with { Width = 64, Height = 64, Level1Plateaus = 0, Level2Plateaus = 0, Forests = 0, GoldMines = 0, StartLocations = 0 },
            Seats = seats,
        };
        var sim = new Simulation(config);
        GameData d = sim.World.Data;
        Vector2 C(int x, int y) => sim.World.NavGrid.CellCenter(x, y);
        string[] p0 = { "malazan_heavy_infantry", "malazan_crossbowman", "malazan_catapult" };
        string[] p1 = { "whirlwind_raider", "whirlwind_desert_archer", "whirlwind_battering_ram" };
        uint rng = (uint)seed * 40503u + 7u;
        uint Next() { rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5; return rng; }
        sim.Enqueue(Command.SpawnBuilding(0, d.FindBuilding("malazan_garrison_keep"), C(20, 40)));
        for (int k = 0; k < 24; k++)
        {
            uint r = Next() % 10;
            int kind = r < 5 ? 0 : r < 9 ? 1 : 2; // mostly line and bows, some machines
            sim.Enqueue(Command.SpawnUnit(0, d.FindUnit(p0[kind]), C(kind == 2 ? 14 : 22 + (int)(Next() % 5), 18 + (int)(Next() % 28))));
            sim.Enqueue(Command.SpawnUnit(1, d.FindUnit(p1[kind]), C(kind == 2 ? 30 : 36 + (int)(Next() % 6), kind == 2 ? 44 + (int)(Next() % 6) : 18 + (int)(Next() % 28))));
        }
        sim.Tick();
        sim.Tick();
        UnitStore u = sim.World.Units;
        for (int i = 0; i < u.Capacity; i++)
        {
            if (!u.Alive[i]) continue;
            var h = new EntityHandle(i, u.Generation[i]);
            Vector2 to = u.Owner[i] == 0 ? C(38, 31) : C(22, 31);
            if (d.Units[u.TypeId[i]].Attack.Targets == AttackTargets.Buildings) to = C(22, 42);
            sim.Enqueue(Command.AttackMove(u.Owner[i], h, to));
        }
        return sim;
    }
}
