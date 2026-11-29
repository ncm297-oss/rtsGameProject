using System.Numerics;
using Rts.Sim.Abilities;
using Rts.Sim.Combat;
using Rts.Sim.Commands;
using Rts.Sim.Data;
using Rts.Sim.Entities;
using Rts.Sim.Map;
using Xunit.Abstractions;
using static Rts.Sim.Tests.AbilityScenes;
using static Rts.Sim.Tests.TeleportScenes;

namespace Rts.Sim.Tests.QA;

/// <summary>
/// QA, M8-5 (session 2026-11-28-0327): the teleport against carried units in every kind of business (mid-swing, loaded,
/// building, Shift-queued, burning and slowed, the target of a bolt in flight), a caster that dies during its cast, two
/// casters resolving on one tick with overlapping groups, a cast point 0 m away, and cast points the command layer must
/// refuse (NaN, infinite, far off the map). On <see cref="TeleportScenes"/>' test data.
/// </summary>
public class TeleportQaTests
{
    private readonly ITestOutputHelper _out;

    public TeleportQaTests(ITestOutputHelper output) => _out = output;

    private static GameData D => TeleportScenes.Data;

    private static Vector2 Pos(Simulation sim, EntityHandle h) => sim.World.Units.Position[h.Index];

    private static void Cast(Simulation sim, EntityHandle caster, string key, Vector2 point, int owner = 0) =>
        sim.Enqueue(Command.UseAbility(owner, caster, Slot(sim.World.Data, sim.World.Units.TypeId[caster.Index], key), point));

    /// <summary>A melee unit carried mid wind-up out of reach never lands that swing (the strike checks the gap at the end of the wind-up).</summary>
    [Fact]
    public void AMeleeUnitCarriedMidWindup_DoesNotLandThatSwing()
    {
        Simulation sim = Flat(size: 64, combat: true);
        World w = sim.World;
        UnitStore u = w.Units;
        Vector2 c = CombatScenes.At(sim, 16, 16);
        EntityHandle mage = CombatScenes.Place(sim, 0, Mage(D), c);
        EntityHandle striker = CombatScenes.Place(sim, 0, Infantry(D), c + new Vector2(2f, 0f));
        EntityHandle foe = CombatScenes.Place(sim, 1, Laborer(D), c + new Vector2(3.4f, 0f));
        u.Hold[foe.Index] = true;
        u.Hp[foe.Index] = 10_000;
        sim.Enqueue(Command.Attack(0, striker, foe, false));
        int ran = CombatScenes.RunUntil(sim, () => u.WindupTicks[striker.Index] >= 3, 400);
        Assert.True(u.WindupTicks[striker.Index] >= 3, "never wound up");
        int hp = u.Hp[foe.Index];
        AbilityDef step = D.Abilities[D.FindAbility(Step)];
        Vector2 off = Pos(sim, striker) - Pos(sim, mage), point = Pos(sim, mage) + new Vector2(0f, 12f);
        TeleportSystem.Teleport(w, mage.Index, step, point);
        Assert.True(Vector2.Distance(Pos(sim, striker), point + off) < 0.0001f, $"not carried: at {Pos(sim, striker)}, wanted {point + off}");
        for (int t = 0; t < 6; t++) sim.Tick();
        _out.WriteLine($"wound up after {ran} ticks; hp {hp} -> {u.Hp[foe.Index]}, striker state {u.State[striker.Index]}, target kept {u.Target[striker.Index] == foe}");
        Assert.Equal(hp, u.Hp[foe.Index]);
        Assert.Equal(foe, u.Target[striker.Index]);
        // It keeps the target: it walks back and strikes again.
        int back = CombatScenes.RunUntil(sim, () => u.Hp[foe.Index] < hp, 600);
        _out.WriteLine($"struck again {back} ticks later");
        Assert.True(u.Hp[foe.Index] < hp, "the carried attacker never struck its target again");
    }

    /// <summary>
    /// BUG-1936 (filed by the developer from reading, confirmed here by QA at M8-5; flipped at M8-6 as docs/01 2026-11-28 (f)
    /// (2) decides): an aimed bolt in flight at a unit a teleport carries 10 m keeps its aim point, lands there and misses (a
    /// shot whose target died in flight); before M8-6 it turned after the unit and hit.
    /// </summary>
    [Fact]
    public void Bug1936_AnAimedBoltInFlight_AtACarriedVictim_KeepsItsAimPoint_AndMisses()
    {
        Simulation sim = Flat(size: 64, combat: true);
        World w = sim.World;
        UnitStore u = w.Units;
        ProjectileStore p = w.Projectiles;
        Vector2 c = CombatScenes.At(sim, 16, 16);
        EntityHandle mage = CombatScenes.Place(sim, 0, Mage(D), c);
        EntityHandle victim = CombatScenes.Place(sim, 0, Infantry(D), c + new Vector2(1.5f, 0f));
        u.Hold[victim.Index] = true;
        u.Hold[mage.Index] = true;
        EntityHandle bow = CombatScenes.Place(sim, 1, D.FindUnit("malazan_crossbowman"), c + new Vector2(1.5f, -14.5f));
        u.Hold[bow.Index] = true;
        CombatScenes.Spot(sim, 1, victim);
        sim.Enqueue(Command.Attack(1, bow, victim, false));
        int k = -1;
        CombatScenes.RunUntil(sim, () => (k = InFlightAt(p, victim)) >= 0 && p.TicksLeft[k] >= 3, 400);
        Assert.True(k >= 0 && p.TicksLeft[k] >= 3, "no bolt in flight with 3 ticks left");
        int hp = u.Hp[victim.Index], left = p.TicksLeft[k];
        Vector2 aimed = p.Target[k];
        TeleportSystem.Teleport(w, mage.Index, D.Abilities[D.FindAbility(All)], c + new Vector2(-10f, 0f));
        Assert.True(Vector2.Distance(Pos(sim, victim), c + new Vector2(-8.5f, 0f)) < 0.0001f, "not carried");
        bool missed = false;
        for (int t = 0; t < left + 2 && p.Alive[k]; t++)
        {
            sim.Tick();
            if (p.Alive[k]) Assert.Equal(aimed, p.Target[k]); // never re-led
            else foreach (ProjectileImpact impact in w.Impacts) missed |= impact.Position == aimed && !impact.Hit;
        }
        _out.WriteLine($"bolt aimed at {aimed}, {left} ticks left; victim now at {Pos(sim, victim)}; hp {hp} -> {u.Hp[victim.Index]}");
        Assert.False(p.Alive[k], "the bolt never landed");
        Assert.True(missed, "no missed impact at the aim point");
        Assert.Equal(hp, u.Hp[victim.Index]);
    }

    private static int InFlightAt(ProjectileStore p, EntityHandle victim)
    {
        for (int i = 0; i < p.Capacity; i++)
            if (p.Alive[i] && !p.VictimIsBuilding[i] && p.Victim[i] == victim) return i;
        return -1;
    }

    /// <summary>A caster that dies during its cast time never resolves: nobody moves.</summary>
    [Fact]
    public void ACasterThatDiesDuringItsCast_MovesNobody()
    {
        Simulation sim = Flat(size: 64);
        UnitStore u = sim.World.Units;
        Vector2 c = CombatScenes.At(sim, 16, 16);
        EntityHandle mage = CombatScenes.Place(sim, 0, Mage(D), c);
        EntityHandle near = CombatScenes.Place(sim, 0, Infantry(D), c + new Vector2(2f, 0f));
        sim.Tick();
        Cast(sim, mage, Step, c + new Vector2(10f, 0f));
        TickOf(sim, mage, resolved: false);
        sim.Tick();
        Vector2 nearAt = Pos(sim, near);
        u.Free(mage);
        bool resolved = false;
        for (int t = 0; t < 60; t++)
        {
            sim.Tick();
            foreach (AbilityEvent e in sim.World.AbilityEvents) resolved |= e.Caster == mage && e.Resolved;
        }
        Assert.False(resolved);
        Assert.True(Vector2.Distance(Pos(sim, near), nearAt) < 0.5f, $"moved to {Pos(sim, near)}");
    }

    /// <summary>
    /// Two casters whose groups overlap resolve on one tick in slot order: the lower slot carries the other caster (and the
    /// shared unit) first, then the second caster's teleport, gathered round where it now stands, carries them all again. The
    /// same both runs (state hash), and the end positions follow from the rule.
    /// </summary>
    [Fact]
    public void TwoCastersOnOneTick_OverlappingGroups_ResolveInSlotOrder_Deterministically()
    {
        (Vector2 A, Vector2 B, Vector2 X, ulong Hash) Run()
        {
            Simulation sim = Flat(size: 64);
            Vector2 c = CombatScenes.At(sim, 16, 16);
            EntityHandle a = CombatScenes.Place(sim, 0, Mage(D), c);
            EntityHandle b = CombatScenes.Place(sim, 0, Mage(D), c + new Vector2(2f, 0f));
            EntityHandle x = CombatScenes.Place(sim, 0, Infantry(D), c + new Vector2(1f, 1.5f));
            Assert.True(a.Index < b.Index);
            sim.Tick();
            Vector2 a0 = Pos(sim, a), b0 = Pos(sim, b), x0 = Pos(sim, x);
            Cast(sim, a, Step, c + new Vector2(10f, 0f));
            Cast(sim, b, Step, c + new Vector2(0f, 10f));
            int r = TickOf(sim, a, resolved: true);
            Assert.True(Had(sim, b, resolved: true), "the two did not resolve on one tick");
            Vector2 pb = c + new Vector2(0f, 10f);
            Assert.Equal(pb, Pos(sim, b));
            Assert.True(Vector2.Distance(Pos(sim, a), pb + (a0 - b0)) < 0.0001f, $"A at {Pos(sim, a)}");
            Assert.True(Vector2.Distance(Pos(sim, x), pb + (x0 - b0)) < 0.0001f, $"X at {Pos(sim, x)}");
            _out.WriteLine($"resolve {r}: A {Pos(sim, a)}, B {Pos(sim, b)}, X {Pos(sim, x)}");
            return (Pos(sim, a), Pos(sim, b), Pos(sim, x), sim.StateHash());
        }
        var one = Run();
        var two = Run();
        Assert.Equal(one, two);
    }

    /// <summary>A cast point 0 m away (on the caster): nobody moves, and a hidden stand-still unit stays hidden (docs/03: set down where it stood, it has not moved).</summary>
    [Fact]
    public void ACastPointZeroMetresAway_MovesNobody_AndKeepsAStillUnitHidden()
    {
        GameData d = DataWith(dir => dir.SetUnitField("malazan", "malazan_heavy_infantry", "stillStealth", StillScenes.Block(3)));
        Simulation sim = Flat(d, size: 64);
        World w = sim.World;
        Vector2 c = CombatScenes.At(sim, 16, 16, 0.3f, -0.2f);
        EntityHandle mage = CombatScenes.Place(sim, 0, Mage(d), c);
        EntityHandle hidden = CombatScenes.Place(sim, 0, Infantry(d), c + new Vector2(2f, 0.5f));
        for (int t = 0; t < 80; t++) sim.Tick();
        Assert.True(StillScenes.Held(sim, hidden));
        Vector2 m0 = Pos(sim, mage), h0 = Pos(sim, hidden);
        sim.Enqueue(Command.UseAbility(0, mage, Slot(d, Mage(d), Step), m0));
        TickOf(sim, mage, resolved: true);
        Assert.Equal(m0, Pos(sim, mage));
        Assert.Equal(h0, Pos(sim, hidden));
        for (int t = 0; t < 5; t++)
        {
            sim.Tick();
            Assert.True(StillScenes.Held(sim, hidden) && w.IsStealthed(hidden.Index), $"shown {t + 1} ticks after a 0 m teleport");
        }
    }

    /// <summary>A loaded worker keeps its cargo; a Shift-queued march is kept and walked out after the teleport (the unit ends at the queued goal).</summary>
    [Fact]
    public void CargoAndAShiftQueue_AreKept()
    {
        Simulation sim = Flat(size: 64);
        World w = sim.World;
        UnitStore u = w.Units;
        Vector2 c = CombatScenes.At(sim, 16, 16);
        EntityHandle mage = CombatScenes.Place(sim, 0, Mage(D), c);
        EntityHandle loaded = CombatScenes.Place(sim, 0, Laborer(D), c + new Vector2(-2f, 0f));
        u.Cargo[loaded.Index] = 7;
        EntityHandle walker = CombatScenes.Place(sim, 0, Infantry(D), c + new Vector2(0f, 2f));
        u.Hold[mage.Index] = true;
        Vector2 first = CombatScenes.At(sim, 16, 40), last = CombatScenes.At(sim, 50, 50);
        sim.Enqueue(Command.Move(0, walker, first));
        sim.Enqueue(Command.Move(0, walker, last, queued: true));
        sim.Tick();
        sim.Tick();
        int queued = u.QueueCount[walker.Index];
        Assert.True(queued >= 1, "the queue is empty");
        Vector2 offL = Pos(sim, loaded) - Pos(sim, mage), offW = Pos(sim, walker) - Pos(sim, mage), point = Pos(sim, mage) + new Vector2(12f, 0f);
        TeleportSystem.Teleport(w, mage.Index, D.Abilities[D.FindAbility(Step)], point);
        Assert.True(Vector2.Distance(Pos(sim, loaded), point + offL) < 0.0001f && Vector2.Distance(Pos(sim, walker), point + offW) < 0.0001f, "not carried");
        Assert.Equal(7, u.Cargo[loaded.Index]);
        Assert.Equal(queued, u.QueueCount[walker.Index]);
        Assert.Equal((UnitState.Moving, first), (u.State[walker.Index], u.Goal[walker.Index]));
        int ran = CombatScenes.RunUntil(sim, () => u.State[walker.Index] == UnitState.Idle && u.QueueCount[walker.Index] == 0, 3000);
        _out.WriteLine($"queue {queued}; idle after {ran} ticks, {Vector2.Distance(Pos(sim, walker), last):F2} m from the queued goal");
        Assert.True(Vector2.Distance(Pos(sim, walker), last) < 1.5f, "the queued march was not walked out");
        Assert.Equal(7, u.Cargo[loaded.Index]);
    }
    /// <summary>Burning and slowed travel with a carried unit, their ticks left unchanged by the move.</summary>
    [Fact]
    public void StatusesTravelWithTheUnit()
    {
        Simulation sim = Flat(size: 64, combat: true);
        World w = sim.World;
        Vector2 c = CombatScenes.At(sim, 16, 16);
        EntityHandle mage = CombatScenes.Place(sim, 0, Mage(D), c);
        EntityHandle hurt = CombatScenes.Place(sim, 0, Infantry(D), c + new Vector2(2f, 0f));
        sim.Tick();
        int burning = D.FindStatus("burning"), slowed = D.FindStatus("slowed");
        StatusSystem.Apply(w, hurt.Index, burning, 2f, 200, -1);
        StatusSystem.Apply(w, hurt.Index, slowed, 0.3f, 200, -1);
        var b0 = StatusOf(sim, hurt, burning);
        var s0 = StatusOf(sim, hurt, slowed);
        TeleportSystem.Teleport(w, mage.Index, D.Abilities[D.FindAbility(Step)], c + new Vector2(10f, 0f));
        Assert.Equal(b0, StatusOf(sim, hurt, burning));
        Assert.Equal(s0, StatusOf(sim, hurt, slowed));
        int hp = w.Units.Hp[hurt.Index];
        for (int t = 0; t < 40; t++) sim.Tick();
        Assert.True(w.Units.Hp[hurt.Index] < hp, "burning stopped after the teleport");
        Assert.True(StatusOf(sim, hurt, slowed).Ticks > 0);
    }

    /// <summary>A builder carried off its site does no work from afar; it walks back and finishes the building.</summary>
    [Fact]
    public void ABuilderCarriedOffItsSite_WorksNotFromAfar_AndFinishesLater()
    {
        Simulation sim = TestSim.Explored(new Simulation(new SimConfig(5, 2, 64, 512) { Data = D }, LocalMovementTests.Flat(64)));
        World w = sim.World;
        UnitStore u = w.Units;
        BuildingStore b = w.Buildings;
        w.Ledger.Gold[0] = 5000;
        w.Ledger.Wood[0] = 5000;
        Vector2 c = CombatScenes.At(sim, 20, 20);
        EntityHandle worker = CombatScenes.Place(sim, 0, Laborer(D), c);
        int billet = D.FindBuilding("malazan_billet");
        Vector2 anchor = CombatScenes.At(sim, 22, 20);
        sim.Enqueue(Command.Build(0, worker, billet, anchor));
        int site = -1;
        CombatScenes.RunUntil(sim, () => u.State[worker.Index] == UnitState.Building && (site = SiteOf(b, billet)) >= 0 && b.Work[site] > 0, 2000);
        Assert.True(site >= 0 && b.Work[site] > 0, "never started building");
        EntityHandle mage = CombatScenes.Place(sim, 0, Mage(D), Pos(sim, worker) + new Vector2(-1.5f, 0f));
        Assert.True(Standable(w, Pos(sim, mage)));
        int work = b.Work[site];
        Vector2 off = Pos(sim, worker) - Pos(sim, mage), point = Pos(sim, mage) + new Vector2(-12f, 0f), was = Pos(sim, worker);
        TeleportSystem.Teleport(w, mage.Index, D.Abilities[D.FindAbility(Step)], point);
        Assert.True(Vector2.Distance(Pos(sim, worker), point + off) < 0.0001f, $"not carried: worker {was} -> {Pos(sim, worker)}, mage -> {Pos(sim, mage)}, point {point}");
        sim.Tick();
        _out.WriteLine($"work {work} -> {b.Work[site]} the tick after; worker state {u.State[worker.Index]}, build target kept");
        Assert.Equal(work, b.Work[site]);
        int ran = CombatScenes.RunUntil(sim, () => b.Work[site] > work, 1000);
        Assert.True(b.Work[site] > work, "never went back to work");
        _out.WriteLine($"back at work {ran} ticks later");
    }

    private static int SiteOf(BuildingStore b, int type)
    {
        for (int i = 0; i < b.Capacity; i++)
            if (b.Alive[i] && b.TypeId[i] == type) return i;
        return -1;
    }

    /// <summary>A teleport cast at a NaN, infinite or far-off-map point is refused by the command layer or harmless: no NaN position, nobody off the map.</summary>
    [Theory]
    [InlineData(float.NaN, 10f)]
    [InlineData(float.PositiveInfinity, 10f)]
    [InlineData(10f, float.NegativeInfinity)]
    [InlineData(-5000f, 30f)]
    [InlineData(30f, 1e9f)]
    public void ABadCastPoint_IsRefusedOrHarmless(float x, float y)
    {
        Simulation sim = Flat(size: 48);
        UnitStore u = sim.World.Units;
        Vector2 c = CombatScenes.At(sim, 16, 16);
        EntityHandle mage = CombatScenes.Place(sim, 0, Mage(D), c);
        EntityHandle near = CombatScenes.Place(sim, 0, Infantry(D), c + new Vector2(2f, 0f));
        sim.Tick();
        Cast(sim, mage, Step, new Vector2(x, y));
        for (int t = 0; t < 120; t++)
        {
            sim.Tick();
            foreach (EntityHandle h in new[] { mage, near })
            {
                Vector2 p = Pos(sim, h);
                Assert.True(float.IsFinite(p.X) && float.IsFinite(p.Y), $"unit {h.Index} at {p}");
                Assert.True(Standable(sim.World, p) || sim.World.NavGrid.WorldToCell(p, out _, out _), $"unit {h.Index} off the map at {p}");
            }
        }
    }
}
