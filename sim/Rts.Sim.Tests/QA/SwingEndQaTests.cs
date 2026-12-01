using System.Collections.Immutable;
using System.Numerics;
using Rts.Sim.Combat;
using Rts.Sim.Commands;
using Rts.Sim.Data;
using Rts.Sim.Entities;
using Rts.Sim.Map;
using Rts.Sim.Tests.Save;
using Rts.Sim.ViewApi;
using Xunit.Abstractions;

namespace Rts.Sim.Tests.QA;

/// <summary>
/// QA M6-S18 (Request 61): the sim's swing end (<see cref="UnitStore.LastSwing"/>) against the view's own live note (docs/04
/// M6-V36 slice; <c>game/scripts/UnitViews.NoteSwing</c>), re-made here as a per-tick oracle: between ticks, a unit with no
/// windup inside a cooldown whose gone share is under a windup gave its swing up on that tick (GivenUp); exactly a windup gone is
/// the release tick, where a ranged unit fired iff a shot naming it as the attacker sits at its launch point (Released, else
/// ReleasedNothing). docs/03 "For the view track (M6-S18)": GivenUp "on the tick the windup is dropped ... when that tick is
/// before T + W".
/// </summary>
public class SwingEndQaTests(ITestOutputHelper output)
{
    internal sealed class Oracle
    {
        public int Checked, GivenUpSeen, ReleaseSeen;
        public readonly List<string> Wrong = new();
        private readonly int[] _gen, _start;
        private readonly SwingEnd[] _kind;

        public Oracle(int capacity)
        {
            _gen = new int[capacity];
            _start = new int[capacity];
            _kind = new SwingEnd[capacity];
        }

        public void Check(World world)
        {
            UnitStore u = world.Units;
            for (int i = 0; i < u.Capacity; i++)
            {
                if (!u.Alive[i] || u.Statuses.Count[i] != 0) continue;
                AttackDef attack = world.Data.Units[u.TypeId[i]].Attack;
                if (attack.WindupTicks == 0 || u.WindupTicks[i] != 0 || u.CooldownTicks[i] <= 0) continue;
                int gone = attack.CooldownTicks - u.CooldownTicks[i];
                int start = world.TickNumber - gone;
                bool noted = _gen[i] == u.Generation[i] && _start[i] == start && _kind[i] != SwingEnd.None;
                if (gone < attack.WindupTicks)
                {
                    if (noted) continue;
                    Note(i, u.Generation[i], start, SwingEnd.GivenUp);
                    GivenUpSeen++;
                    Checked++;
                    if (u.LastSwing[i] != SwingEnd.GivenUp)
                        Wrong.Add($"tick {world.TickNumber} slot {i} ({world.Data.Units[u.TypeId[i]].Key}): windup dropped {gone} of {attack.WindupTicks} ticks in (view: given up), sim {u.LastSwing[i]}");
                    continue;
                }
                if (gone != attack.WindupTicks || noted) continue;
                ReleaseSeen++;
                Note(i, u.Generation[i], start, SwingEnd.Released);
                if (attack.ProjectileTypeId < 0)
                {
                    if (u.LastSwing[i] is not (SwingEnd.Released or SwingEnd.ReleasedNothing))
                        Wrong.Add($"tick {world.TickNumber} slot {i}: melee release tick, sim {u.LastSwing[i]}");
                    continue;
                }
                Checked++;
                SwingEnd expected = Fired(world, i) ? SwingEnd.Released : SwingEnd.ReleasedNothing;
                if (u.LastSwing[i] != expected)
                    Wrong.Add($"tick {world.TickNumber} slot {i} ({world.Data.Units[u.TypeId[i]].Key}): release tick, view {expected}, sim {u.LastSwing[i]}");
            }
        }

        private void Note(int i, int gen, int start, SwingEnd kind)
        {
            _gen[i] = gen;
            _start[i] = start;
            _kind[i] = kind;
        }

        private static bool Fired(World world, int i)
        {
            ProjectileStore p = world.Projectiles;
            var self = new EntityHandle(i, world.Units.Generation[i]);
            // A tower's shot is not the unit's (unit and building handles both start at generation 1: BUG-1988's blind spot).
            for (int k = 0; k < p.Capacity; k++)
                if (p.Alive[k] && p.Position[k] == p.PrevPosition[k] && !ShotEnds.Of(p, k).AttackerIsBuilding && ShotEnds.Of(p, k).Attacker == self) return true;
            return false;
        }
    }

    /// <summary>
    /// A brawl like the developer's recorded one (Heavy Infantry, Crossbowmen, Catapults vs Raiders, Desert Archers, Rams), no
    /// Stops: every tick, every unit's value must be what the view notes. Targets killed by another unit's blow in phase 11 of
    /// the tick before the attacker's release are the case this row hunts (DropDeadReferences drops the windup after phase
    /// 10 counted it down to 1).
    /// </summary>
    [Fact]
    public void InABrawl_TheSimsSwingEnd_IsWhatTheViewNotes_EveryTick()
    {
        // The brawl draws nothing from the RNG, so one seed is the whole case (11, 12 and 13 ran the same 2 wrong rows).
        Simulation sim = Brawl(11, out _);
        var oracle = new Oracle(sim.World.Units.Capacity);
        while (sim.TickNumber < 700)
        {
            sim.Tick();
            oracle.Check(sim.World);
        }
        output.WriteLine($"checked {oracle.Checked}, given-up notes {oracle.GivenUpSeen}, release ticks {oracle.ReleaseSeen}, wrong {oracle.Wrong.Count}");
        foreach (string w in oracle.Wrong.Take(20)) output.WriteLine(w);
        Assert.True(oracle.GivenUpSeen > 0 && oracle.ReleaseSeen > 0, "the brawl saw no swing ends");
        Assert.Empty(oracle.Wrong);
    }

    /// <summary>
    /// Direct: a Crossbowman's windup counted down to its last tick in phase 10, and its target killed in phase 11 of that
    /// same tick (one tick before the release). docs/03: the drop is before T + W, so GivenUp; the view notes given up.
    /// </summary>
    [Fact]
    public void ATargetKilledInPhase11_TheTickBeforeTheRelease_ReadsGivenUp()
    {
        Simulation sim = CombatScenes.Flat(48, units: 16);
        GameData d = sim.World.Data;
        int xbow = d.FindUnit("malazan_crossbowman");
        AttackDef attack = d.Units[xbow].Attack;
        Assert.True(attack.WindupTicks >= 2, "the row needs a windup of two ticks or more");
        Vector2 at = CombatScenes.At(sim, 10, 12);
        EntityHandle a = CombatScenes.Place(sim, 0, xbow, at);
        float radii = d.Units[xbow].Radius + d.Units[CombatScenes.HeavyInfantry].Radius;
        EntityHandle target = CombatScenes.Place(sim, 1, CombatScenes.HeavyInfantry, at + new Vector2(radii + attack.MinRange + (attack.Range - attack.MinRange) / 3f, 0f));
        sim.World.Units.Hold[target.Index] = true;
        CombatScenes.Spot(sim, 0, target);
        // A second player-0 attacker whose melee hit lands in phase 11: a Heavy Infantry touching the target, its own windup
        // timed by starting it so its release falls on the crossbow's second-to-last windup tick.
        sim.Enqueue(Command.Attack(0, a, target, false));
        CombatScenes.RunUntil(sim, () => sim.World.Units.WindupTicks[a.Index] > 0, 400);
        UnitStore u = sim.World.Units;
        while (u.WindupTicks[a.Index] > 2) sim.Tick();
        Assert.Equal(2, u.WindupTicks[a.Index]);
        // Next tick: phase 10 takes it to 1; a blow must kill the target in phase 11. Queue a lethal pending hit by hand would
        // reach into phase internals; instead place a killer whose windup-0 swing lands this tick is data-dependent. Use the
        // simplest honest route: hp 1 and a player-0 Heavy Infantry touching it, holding, already at cooldown 0 and with its
        // windup started so it releases on that tick.
        int hi = CombatScenes.HeavyInfantry;
        AttackDef melee = d.Units[hi].Attack;
        Vector2 tp = u.Position[target.Index];
        EntityHandle killer = CombatScenes.Place(sim, 0, hi, tp + new Vector2(0f, d.Units[hi].Radius * 2f + 0.05f));
        u.Target[killer.Index] = target;
        u.TargetIsBuilding[killer.Index] = false;
        u.Hold[killer.Index] = true;
        u.State[killer.Index] = UnitState.Attacking;
        u.WindupTicks[killer.Index] = 1; // releases in the next phase 10, the hit lands in its phase 11
        u.CooldownTicks[killer.Index] = melee.CooldownTicks;
        u.Hp[target.Index] = 1;
        sim.Tick();
        Assert.False(u.IsAlive(target), "the target must die in phase 11 of this tick");
        output.WriteLine($"after the kill tick: windup {u.WindupTicks[a.Index]}, cooldown {u.CooldownTicks[a.Index]} of {attack.CooldownTicks} (gone {attack.CooldownTicks - u.CooldownTicks[a.Index]} < windup {attack.WindupTicks}), LastSwing {u.LastSwing[a.Index]}");
        Assert.Equal(0, u.WindupTicks[a.Index]);
        Assert.True(attack.CooldownTicks - u.CooldownTicks[a.Index] < attack.WindupTicks, "the view reads this tick as before the release");
        Assert.Equal(SwingEnd.GivenUp, u.LastSwing[a.Index]);
    }

    internal static Simulation Brawl(int seed, out GameData d)
    {
        var seats = ImmutableArray.Create(new PlayerSeat(0, SeatController.Human, AiDifficulty.Normal), new PlayerSeat(1, SeatController.Human, AiDifficulty.Normal));
        var config = new SimConfig((ulong)seed, 2, 96, 2048)
        {
            Data = TestSim.Data,
            Map = MapGenParams.Default with { Width = 64, Height = 64, Level1Plateaus = 0, Level2Plateaus = 0, Forests = 0, GoldMines = 0, StartLocations = 0 },
            Seats = seats,
        };
        var sim = new Simulation(config);
        GameData data = sim.World.Data;
        d = data;
        Vector2 C(int x, int y) => sim.World.NavGrid.CellCenter(x, y);
        sim.Enqueue(Command.SpawnBuilding(0, data.FindBuilding("malazan_garrison_keep"), C(20, 40)));
        for (int k = 0; k < 10; k++)
        {
            sim.Enqueue(Command.SpawnUnit(0, data.FindUnit("malazan_heavy_infantry"), C(26, 22 + 2 * k)));
            sim.Enqueue(Command.SpawnUnit(0, data.FindUnit("malazan_crossbowman"), C(22, 22 + 2 * k)));
            sim.Enqueue(Command.SpawnUnit(1, data.FindUnit("whirlwind_raider"), C(36, 22 + 2 * k)));
            sim.Enqueue(Command.SpawnUnit(1, data.FindUnit("whirlwind_desert_archer"), C(40, 22 + 2 * k)));
        }
        for (int k = 0; k < 3; k++)
        {
            sim.Enqueue(Command.SpawnUnit(0, data.FindUnit("malazan_catapult"), C(16, 26 + 4 * k)));
            sim.Enqueue(Command.SpawnUnit(1, data.FindUnit("whirlwind_battering_ram"), C(30, 46 + 2 * k)));
        }
        sim.Tick();
        sim.Tick();
        UnitStore u = sim.World.Units;
        for (int i = 0; i < u.Capacity; i++)
        {
            if (!u.Alive[i]) continue;
            var h = new EntityHandle(i, u.Generation[i]);
            Vector2 to = u.Owner[i] == 0 ? C(38, 31) : C(22, 31);
            if (data.Units[u.TypeId[i]].Attack.Targets == AttackTargets.Buildings) to = C(22, 42);
            sim.Enqueue(Command.AttackMove(u.Owner[i], h, to));
        }
        return sim;
    }
}
