using System.Collections.Immutable;
using System.Numerics;
using Rts.Sim.Combat;
using Rts.Sim.Commands;
using Rts.Sim.Data;
using Rts.Sim.Entities;
using Rts.Sim.Map;
using Rts.Sim.Replays;
using Rts.Sim.Tests.Draw;
using Rts.Sim.Tests.Save;
using Rts.Sim.ViewApi;
using Xunit.Abstractions;

namespace Rts.Sim.Tests;

/// <summary>
/// M6-S18 item C (Request 61, BUG-1983 / BUG-1984; docs/03 "Implementation (M6-S18)", "For the view track (M6-S18)"): per
/// unit, how its last swing ended (<see cref="UnitStore.LastSwing"/>): none yet, given up, released nothing, released.
/// Criterion 6: each value on a ranged unit (the Crossbowman), a melee unit (Heavy Infantry), the Catapult (minimum range) and
/// the Battering Ram, written on the tick docs/03 names; the same after a save taken inside the cooldown and loaded, and in
/// playback; a reused slot starts at none.
/// </summary>
public class SwingEndTests(ITestOutputHelper output)
{
    public enum Kind { Ranged, Melee, Catapult, Ram }

    private sealed class Scene
    {
        public required Simulation Sim;
        public required EntityHandle Attacker, Target;
        public required bool TargetIsBuilding;
        public required AttackDef Attack;
        public UnitStore U => Sim.World.Units;
        public int I => Attacker.Index;
    }

    private static string TypeOf(Kind kind) => kind switch
    {
        Kind.Ranged => "malazan_crossbowman",
        Kind.Melee => "malazan_heavy_infantry",
        Kind.Catapult => "malazan_catapult",
        _ => "whirlwind_battering_ram",
    };

    /// <summary>
    /// A flat 48-cell map: the attacker (player 0) at (10, 12) and its target (player 1): a holding Heavy Infantry at a gap the
    /// attack reaches (a third of the way between its minimum range and its range, or touching for melee), spotted for good;
    /// or, for the Ram, a house of player 1's beside it, seen by a spotter. The Attack order is applied and the scene ticked
    /// until the first windup has started.
    /// </summary>
    private static Scene Make(Kind kind)
    {
        Simulation sim = CombatScenes.Flat(48, units: 16);
        GameData d = sim.World.Data;
        int type = d.FindUnit(TypeOf(kind));
        AttackDef attack = d.Units[type].Attack;
        Vector2 at = CombatScenes.At(sim, 10, 12);
        EntityHandle attacker = CombatScenes.Place(sim, 0, type, at);
        EntityHandle target;
        bool building = kind == Kind.Ram;
        if (building)
        {
            int house = d.FindBuilding("malazan_billet");
            Assert.True(sim.World.Buildings.Spawn(1, house, 11 * sim.World.NavGrid.Width + 11, out target));
            int fw = d.Buildings[house].FootprintWidth;
            CombatScenes.Spotter(sim, 0, CombatScenes.At(sim, 10, 10));
            // Stand the Ram against the house's west face.
            sim.World.Units.Position[attacker.Index] = new Vector2(11 * MapConstants.CellSize - d.Units[type].Radius - 0.1f, (11 + fw * 0.5f) * MapConstants.CellSize);
            CombatScenes.Place(sim, 1, CombatScenes.HeavyInfantry, CombatScenes.At(sim, 44, 44)); // keeps player 1 in
        }
        else
        {
            float radii = d.Units[type].Radius + d.Units[CombatScenes.HeavyInfantry].Radius;
            float gap = attack.ProjectileTypeId >= 0 ? attack.MinRange + (attack.Range - attack.MinRange) / 3f : 0.1f;
            target = CombatScenes.Place(sim, 1, CombatScenes.HeavyInfantry, at + new Vector2(radii + gap, 0f));
            sim.World.Units.Hold[target.Index] = true;
            CombatScenes.Spot(sim, 0, target);
        }
        sim.World.Units.PrevPosition[attacker.Index] = sim.World.Units.Position[attacker.Index];
        Assert.Equal(SwingEnd.None, sim.World.Units.LastSwing[attacker.Index]);
        sim.Enqueue(Command.Attack(0, attacker, target, building));
        int ran = CombatScenes.RunUntil(sim, () => sim.World.Units.WindupTicks[attacker.Index] > 0, 400);
        Assert.True(sim.World.Units.WindupTicks[attacker.Index] > 0, $"{kind}: no windup in {ran} ticks");
        Assert.Equal(attack.WindupTicks, sim.World.Units.WindupTicks[attacker.Index]);
        Assert.Equal(SwingEnd.None, sim.World.Units.LastSwing[attacker.Index]);
        return new Scene { Sim = sim, Attacker = attacker, Target = target, TargetIsBuilding = building, Attack = attack };
    }

    /// <summary>Released: written on the release tick (the windup's last tick, phase 10) and not before; a shot left or a hit was dealt.</summary>
    [Theory]
    [InlineData(Kind.Ranged)]
    [InlineData(Kind.Melee)]
    [InlineData(Kind.Catapult)]
    [InlineData(Kind.Ram)]
    public void Released_OnTheReleaseTick(Kind kind)
    {
        Scene s = Make(kind);
        int swung = s.Sim.TickNumber - 1; // the tick whose phase 10 started the windup
        int shots = s.Sim.World.Projectiles.Count;
        int hp = s.TargetIsBuilding ? s.Sim.World.Buildings.Hp[s.Target.Index] : s.U.Hp[s.Target.Index];
        while (s.U.WindupTicks[s.I] > 0)
        {
            Assert.Equal(SwingEnd.None, s.U.LastSwing[s.I]);
            s.Sim.Tick();
        }
        Assert.Equal(swung + s.Attack.WindupTicks, s.Sim.TickNumber - 1); // the release tick
        Assert.Equal(SwingEnd.Released, s.U.LastSwing[s.I]);
        if (s.Attack.ProjectileTypeId >= 0) Assert.Equal(shots + 1, s.Sim.World.Projectiles.Count);
        else Assert.True((s.TargetIsBuilding ? s.Sim.World.Buildings.Hp[s.Target.Index] : s.U.Hp[s.Target.Index]) < hp, "no hit dealt");
        AssertSurvivesASaveInTheCooldown(s, SwingEnd.Released);
    }

    /// <summary>Given up: a Stop applied with two or more of the windup's ticks still to run ends it, written on the Stop's tick (phase 1).</summary>
    [Theory]
    [InlineData(Kind.Ranged)]
    [InlineData(Kind.Melee)]
    [InlineData(Kind.Catapult)]
    [InlineData(Kind.Ram)]
    public void GivenUp_OnTheTickTheWindupIsDropped(Kind kind)
    {
        Scene s = Make(kind);
        Assert.True(s.U.WindupTicks[s.I] >= 2);
        int shots = s.Sim.World.Projectiles.Count;
        s.Sim.Enqueue(Command.Stop(0, s.Attacker));
        s.Sim.Tick(); // a command sent between ticks applies in the tick after the next (Simulation.Enqueue)
        Assert.True(s.U.WindupTicks[s.I] >= 2, "the windup must still have two ticks to run when the Stop applies");
        Assert.Equal(SwingEnd.None, s.U.LastSwing[s.I]);
        s.Sim.Tick(); // the Stop's tick: phase 1
        Assert.Equal(0, s.U.WindupTicks[s.I]);
        Assert.Equal(SwingEnd.GivenUp, s.U.LastSwing[s.I]);
        Assert.True(s.U.CooldownTicks[s.I] > 0, "the cooldown keeps counting");
        Assert.Equal(shots, s.Sim.World.Projectiles.Count);
        AssertSurvivesASaveInTheCooldown(s, SwingEnd.GivenUp);
    }

    /// <summary>
    /// Released nothing: on the release tick nothing left. The Crossbowman's and the Heavy Infantry's target stepped past range
    /// and grace, the Catapult's inside its minimum range, the Ram's house razed on that tick (before phase 10: "dead on that
    /// tick").
    /// </summary>
    [Theory]
    [InlineData(Kind.Ranged)]
    [InlineData(Kind.Melee)]
    [InlineData(Kind.Catapult)]
    [InlineData(Kind.Ram)]
    public void ReleasedNothing_OnTheReleaseTick(Kind kind)
    {
        Scene s = Make(kind);
        while (s.U.WindupTicks[s.I] > 1) s.Sim.Tick();
        Assert.Equal(SwingEnd.None, s.U.LastSwing[s.I]);
        int shots = s.Sim.World.Projectiles.Count;
        UnitStore u = s.U;
        Vector2 from = u.Position[s.I];
        float radii = s.TargetIsBuilding ? 0f : u.Radius[s.I] + u.Radius[s.Target.Index];
        switch (kind)
        {
            case Kind.Ranged:
            case Kind.Melee:
                Step(u, s.Target.Index, from + new Vector2(radii + s.Attack.Range + CombatConstants.WindupGrace + 1f, 0f));
                break;
            case Kind.Catapult:
                Step(u, s.Target.Index, from + new Vector2(radii + s.Attack.MinRange * 0.5f, 0f));
                break;
            case Kind.Ram:
                s.Sim.World.Buildings.Damage(s.Target, int.MaxValue);
                Assert.False(s.Sim.World.Buildings.IsAlive(s.Target));
                break;
        }
        s.Sim.Tick();
        Assert.Equal(0, s.U.WindupTicks[s.I]);
        Assert.Equal(SwingEnd.ReleasedNothing, s.U.LastSwing[s.I]);
        Assert.Equal(shots, s.Sim.World.Projectiles.Count);
        AssertSurvivesASaveInTheCooldown(s, SwingEnd.ReleasedNothing);
    }

    /// <summary>
    /// BUG-1996, the landing route: the Crossbowman's windup is counted down to its last tick in phase 10, and a shot (another
    /// player-0 Crossbowman's, one tick from landing) kills its target in phase 11 of that same tick, one tick before the
    /// release. <c>DropDeadReferences</c> drops the windup after phase 10's count: given up, not released nothing.
    /// </summary>
    [Fact]
    public void GivenUp_WhenAShotLandingInPhase11_KillsTheTarget_TheTickBeforeTheRelease()
    {
        Scene s = Make(Kind.Ranged);
        while (s.U.WindupTicks[s.I] > 2) s.Sim.Tick();
        Assert.Equal(2, s.U.WindupTicks[s.I]);
        EntityHandle shooter = CombatScenes.Place(s.Sim, 0, CombatScenes.Crossbowman, CombatScenes.At(s.Sim, 40, 40));
        s.U.Hold[shooter.Index] = true;
        Vector2 tp = s.U.Position[s.Target.Index];
        // Half a meter out at a meter a tick: it lands in the next tick's phase 11.
        Assert.True(s.Sim.World.Projectiles.TrySpawn(tp + new Vector2(0f, 0.5f), tp, 1f, s.Attack.ProjectileTypeId, 0,
            CombatScenes.Crossbowman, shooter, s.Target, false));
        s.U.Hp[s.Target.Index] = 1;
        s.Sim.Tick();
        Assert.False(s.U.IsAlive(s.Target), "the shot must kill the target in phase 11 of this tick");
        AssertGivenUpTheTickBeforeTheRelease(s);
    }

    /// <summary>
    /// BUG-1996, the collapse route: the Ram's windup is counted down to its last tick in phase 10; in phase 11 a player-0
    /// Heavy Infantry's blow kills player 1's last unit, so in phase 11b player 1 is defeated and its house (the Ram's target)
    /// collapses, one tick before the release. <c>DropDeadReferences</c> after the collapse: given up.
    /// </summary>
    [Fact]
    public void GivenUp_WhenADefeatCollapsesTheTargetBuilding_TheTickBeforeTheRelease()
    {
        Scene s = Make(Kind.Ram);
        Assert.True(s.Attack.WindupTicks >= 2, "the row needs a windup of two ticks or more");
        while (s.U.WindupTicks[s.I] > 2) s.Sim.Tick();
        Assert.Equal(2, s.U.WindupTicks[s.I]);
        UnitStore u = s.U;
        int keeper = -1;
        for (int i = 0; i < u.Capacity; i++) if (u.Alive[i] && u.Owner[i] == 1) keeper = i;
        Assert.True(keeper >= 0, "player 1 has no unit");
        var keeperHandle = new EntityHandle(keeper, u.Generation[keeper]);
        CombatScenes.Spot(s.Sim, 0, keeperHandle);
        GameData d = s.Sim.World.Data;
        int hi = CombatScenes.HeavyInfantry;
        EntityHandle killer = CombatScenes.Place(s.Sim, 0, hi, u.Position[keeper] + new Vector2(0f, d.Units[hi].Radius * 2f + 0.05f));
        u.Target[killer.Index] = keeperHandle;
        u.TargetIsBuilding[killer.Index] = false;
        u.Hold[killer.Index] = true;
        u.State[killer.Index] = UnitState.Attacking;
        u.WindupTicks[killer.Index] = 1; // releases in the next phase 10, the hit lands in its phase 11
        u.CooldownTicks[killer.Index] = d.Units[hi].Attack.CooldownTicks;
        u.Hp[keeper] = 1;
        Assert.False(s.Sim.World.IsDefeated(1));
        s.Sim.Tick();
        Assert.False(u.IsAlive(keeperHandle), "the blow must kill player 1's last unit in phase 11");
        Assert.True(s.Sim.World.IsDefeated(1), "player 1 must be defeated in phase 11b");
        Assert.False(s.Sim.World.Buildings.IsAlive(s.Target), "the house must collapse in phase 11b");
        AssertGivenUpTheTickBeforeTheRelease(s);
    }

    /// <summary>The windup is gone, less than a windup of the cooldown has run (the view's "before the release"), and the sim reads given up.</summary>
    private static void AssertGivenUpTheTickBeforeTheRelease(Scene s)
    {
        Assert.Equal(0, s.U.WindupTicks[s.I]);
        Assert.Equal(s.Attack.WindupTicks - 1, s.Attack.CooldownTicks - s.U.CooldownTicks[s.I]);
        Assert.Equal(SwingEnd.GivenUp, s.U.LastSwing[s.I]);
    }

    private static void Step(UnitStore u, int i, Vector2 to)
    {
        u.Position[i] = to;
        u.PrevPosition[i] = to;
    }

    /// <summary>None: a unit that has not swung reads none; a slot reused after a unit with a released swing died starts at none.</summary>
    [Fact]
    public void None_BeforeAnySwing_AndOnAReusedSlot()
    {
        Scene s = Make(Kind.Melee);
        while (s.U.WindupTicks[s.I] > 0) s.Sim.Tick();
        Assert.Equal(SwingEnd.Released, s.U.LastSwing[s.I]);
        s.U.Free(s.Attacker);
        Assert.Equal(SwingEnd.None, s.U.LastSwing[s.I]);
        EntityHandle again = CombatScenes.Place(s.Sim, 0, CombatScenes.Crossbowman, CombatScenes.At(s.Sim, 30, 30));
        Assert.Equal(s.I, again.Index);
        Assert.Equal(SwingEnd.None, s.U.LastSwing[again.Index]);
        s.Sim.Tick();
        Assert.Equal(SwingEnd.None, s.U.LastSwing[again.Index]);
    }

    /// <summary>A later swing overwrites the value: given up, then the next swing released.</summary>
    [Fact]
    public void TheNextSwing_OverwritesTheValue()
    {
        Scene s = Make(Kind.Ranged);
        s.Sim.Enqueue(Command.Stop(0, s.Attacker));
        s.Sim.Tick();
        s.Sim.Tick();
        Assert.Equal(SwingEnd.GivenUp, s.U.LastSwing[s.I]);
        s.Sim.Enqueue(Command.Attack(0, s.Attacker, s.Target, false));
        CombatScenes.RunUntil(s.Sim, () => s.U.LastSwing[s.I] != SwingEnd.GivenUp, 400);
        Assert.Equal(SwingEnd.Released, s.U.LastSwing[s.I]);
    }

    /// <summary>A save taken inside the cooldown, loaded, reads the same value; save, load, save is byte for byte; both run on alike.</summary>
    private static void AssertSurvivesASaveInTheCooldown(Scene s, SwingEnd expected)
    {
        for (int t = 0; t < 3; t++) s.Sim.Tick();
        Assert.True(s.U.CooldownTicks[s.I] > 0, "the save is not inside the cooldown");
        Assert.Equal(expected, s.U.LastSwing[s.I]);
        byte[] bytes = SaveTestRun.Save(s.Sim);
        Simulation loaded = SaveTestRun.Load(TestSim.Data, bytes);
        Assert.Equal(expected, loaded.World.Units.LastSwing[s.I]);
        Assert.Equal(bytes, SaveTestRun.Save(loaded));
        for (int t = 0; t < 20; t++)
        {
            s.Sim.Tick();
            loaded.Tick();
            Assert.Equal(s.Sim.StateHash(), loaded.StateHash());
            Assert.Equal(s.U.LastSwing[s.I], loaded.World.Units.LastSwing[s.I]);
        }
    }

    /// <summary>
    /// A recorded brawl built by commands on an open generated map (Heavy Infantry, Crossbowmen and Catapults against Raiders,
    /// Desert Archers and Battering Rams, a Malazan hall for the Rams; every 7 ticks a Stop to one unit mid-windup and one to a
    /// unit whose Stop applies on its release tick), 600 ticks: every
    /// unit's value equals the live run's on every tick in playback, and in a twin loaded from a save at tick 300. All four
    /// values are seen.
    /// </summary>
    [Fact]
    public void ARecordedBrawl_LiveAndPlaybackAndALoad_ReadTheSameValueEveryTick()
    {
        var seats = ImmutableArray.Create(new PlayerSeat(0, SeatController.Human, AiDifficulty.Normal), new PlayerSeat(1, SeatController.Human, AiDifficulty.Normal));
        var config = new SimConfig(11, 2, 96, 2048)
        {
            Data = TestSim.Data,
            Map = MapGenParams.Default with { Width = 64, Height = 64, Level1Plateaus = 0, Level2Plateaus = 0, Forests = 0, GoldMines = 0, StartLocations = 0 },
            Seats = seats,
        };
        var sim = new Simulation(config);
        var rec = new ReplayRecorder(sim, checkpointInterval: 10, commandCapacity: 4096);
        GameData d = sim.World.Data;
        Vector2 C(int x, int y) => sim.World.NavGrid.CellCenter(x, y);
        sim.Enqueue(Command.SpawnBuilding(0, d.FindBuilding("malazan_garrison_keep"), C(20, 40)));
        for (int k = 0; k < 8; k++)
        {
            sim.Enqueue(Command.SpawnUnit(0, d.FindUnit("malazan_heavy_infantry"), C(26, 24 + 2 * k)));
            sim.Enqueue(Command.SpawnUnit(0, d.FindUnit("malazan_crossbowman"), C(22, 24 + 2 * k)));
            sim.Enqueue(Command.SpawnUnit(1, d.FindUnit("whirlwind_raider"), C(36, 24 + 2 * k)));
            sim.Enqueue(Command.SpawnUnit(1, d.FindUnit("whirlwind_desert_archer"), C(40, 24 + 2 * k)));
        }
        for (int k = 0; k < 3; k++)
        {
            sim.Enqueue(Command.SpawnUnit(0, d.FindUnit("malazan_catapult"), C(16, 26 + 4 * k)));
            sim.Enqueue(Command.SpawnUnit(1, d.FindUnit("whirlwind_battering_ram"), C(30, 46 + 2 * k)));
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
        const int ticks = 600, saveAt = 300;
        var live = new SwingEnd[ticks + 1][];
        var seen = new int[4];
        Simulation? loaded = null;
        // A Stop sent after the save goes to the loaded twin too, so the two run on alike.
        void Stop(int k)
        {
            Command stop = Command.Stop(u.Owner[k], new EntityHandle(k, u.Generation[k]));
            sim.Enqueue(stop);
            loaded?.Enqueue(stop);
        }
        while (sim.TickNumber < ticks)
        {
            if (sim.TickNumber % 7 == 0)
            {
                int pick = (sim.TickNumber / 7 * 13) % u.Capacity;
                if (u.Alive[pick] && u.WindupTicks[pick] > 1) Stop(pick);
                // BUG-1996: and one to the next unit two ticks from its release, so the Stop applies (phase 1, two ticks on)
                // on its release tick: released nothing. Before the fix the brawl read that value only from phase-11 drops
                // the tick before a release, which are given up.
                for (int j = 1; j < u.Capacity; j++)
                {
                    int k = (pick + j) % u.Capacity;
                    if (!u.Alive[k] || u.WindupTicks[k] != 2) continue;
                    Stop(k);
                    break;
                }
            }
            if (sim.TickNumber == saveAt) loaded = SaveTestRun.Load(TestSim.Data, SaveTestRun.Save(sim));
            sim.Tick();
            loaded?.Tick();
            live[sim.TickNumber] = (SwingEnd[])u.LastSwing.Clone();
            for (int i = 0; i < u.Capacity; i++) if (u.Alive[i]) seen[(int)u.LastSwing[i]]++;
            if (loaded != null)
            {
                Assert.Equal(sim.StateHash(), loaded.StateHash());
                Assert.Equal(live[sim.TickNumber], loaded.World.Units.LastSwing);
            }
        }
        output.WriteLine($"unit-ticks reading none / given up / released nothing / released: {string.Join(" / ", seen)}");
        Assert.All(seen, n => Assert.True(n > 0, "a value never seen"));
        Replay replay = rec.ToReplay();
        Simulation played = StoodAtDrawTests.PlayBack(replay, TestSim.Data, p =>
        {
            if (live[p.TickNumber] != null) Assert.Equal(live[p.TickNumber], p.World.Units.LastSwing); // the two setup ticks are not kept
        });
        Assert.Equal(ticks, played.TickNumber);
    }
}
