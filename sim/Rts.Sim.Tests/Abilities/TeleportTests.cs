using System.Collections.Immutable;
using System.Numerics;
using Rts.Sim.Abilities;
using Rts.Sim.Combat;
using Rts.Sim.Commands;
using Rts.Sim.Data;
using Rts.Sim.Entities;
using Rts.Sim.Map;
using Rts.Sim.Save;
using Xunit.Abstractions;
using static Rts.Sim.Tests.AbilityScenes;
using static Rts.Sim.Tests.TeleportScenes;

namespace Rts.Sim.Tests;

/// <summary>
/// M8-5 criteria 2-7: the teleport rule (docs/01 2026-11-28 (b) (2); docs/03 "Implementation (M8-5)") on the test abilities of
/// <see cref="TeleportScenes"/>: the kept formation, who goes, the snap and its order, the state after the move, orders kept,
/// and the two stealth rules. Combat is off unless a row says otherwise (the scenes are about positions).
/// </summary>
public class TeleportTests
{
    private readonly ITestOutputHelper _out;

    public TeleportTests(ITestOutputHelper output) => _out = output;

    private static GameData D => TeleportScenes.Data;

    /// <summary>Orders <paramref name="caster"/> (owner <paramref name="owner"/>) to cast ability <paramref name="key"/> at <paramref name="point"/> and runs to the resolve; returns its tick.</summary>
    private static int CastAndResolve(Simulation sim, EntityHandle caster, string key, Vector2 point, int owner = 0)
    {
        int slot = Slot(sim.World.Data, sim.World.Units.TypeId[caster.Index], key);
        sim.Enqueue(Command.UseAbility(owner, caster, slot, point));
        return TickOf(sim, caster, resolved: true);
    }

    /// <summary>
    /// Orders the cast and runs until <paramref name="early"/> ticks before its resolve are left to run (0: the resolve is the
    /// next tick; 1: a command enqueued now applies in the resolve's phase 1, since a command waits one tick); returns the
    /// resolve's tick number.
    /// </summary>
    private static int CastToTheEve(Simulation sim, EntityHandle caster, string key, Vector2 point, int early = 0)
    {
        int slot = Slot(sim.World.Data, sim.World.Units.TypeId[caster.Index], key);
        sim.Enqueue(Command.UseAbility(0, caster, slot, point));
        int start = TickOf(sim, caster, resolved: false);
        int resolve = start + sim.World.Data.Abilities[sim.World.Data.FindAbility(key)].CastTicks - 1;
        while (sim.TickNumber < resolve - early) sim.Tick();
        Assert.Equal(UnitState.Casting, sim.World.Units.State[caster.Index]);
        return resolve;
    }

    private static Vector2 Pos(Simulation sim, EntityHandle h) => sim.World.Units.Position[h.Index];

    /// <summary>Criterion 5 for a unit after a tick in which it was carried and did not walk: on the map, on a standable cell, no slide drawn.</summary>
    private static void AssertSetDown(Simulation sim, EntityHandle h)
    {
        UnitStore u = sim.World.Units;
        Assert.True(Standable(sim.World, u.Position[h.Index]), $"unit {h.Index} at {u.Position[h.Index]}: not a standable cell");
        Assert.Equal(u.Position[h.Index], u.PrevPosition[h.Index]);
    }

    /// <summary>The 1 m grid offsets within 3.9 m of the origin, origin excluded, nearest first then by angle-free index order.</summary>
    private static List<Vector2> GridOffsets(int n)
    {
        var all = new List<Vector2>();
        for (int y = -3; y <= 3; y++)
            for (int x = -3; x <= 3; x++)
                if ((x != 0 || y != 0) && x * x + y * y <= 15) all.Add(new Vector2(x, y));
        Assert.True(all.Count >= n, $"only {all.Count} offsets");
        return all.OrderBy(v => v.LengthSquared()).ThenBy(v => v.Y).ThenBy(v => v.X).Take(n).ToList();
    }

    // ---------------- Criterion 2: the formation ----------------

    /// <summary>
    /// On open ground the caster lands exactly on the cast point and every carried unit at its offset from the caster as it
    /// was (within 0.0001 m: the sum rounds), facing kept; nobody else moves.
    /// </summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(12)]
    [InlineData(40)]
    public void Formation_OnOpenGround_IsKept(int n)
    {
        Simulation sim = Flat(size: 64);
        UnitStore u = sim.World.Units;
        Vector2 c = CombatScenes.At(sim, 16, 16);
        EntityHandle mage = CombatScenes.Place(sim, 0, Mage(D), c);
        var carried = new List<(EntityHandle H, Vector2 Offset, float Facing)>();
        foreach (Vector2 off in GridOffsets(n))
        {
            EntityHandle h = CombatScenes.Place(sim, 0, Infantry(D), c + off);
            u.Facing[h.Index] = 0.25f * carried.Count;
            carried.Add((h, off, u.Facing[h.Index]));
        }
        EntityHandle far = CombatScenes.Place(sim, 0, Infantry(D), c + new Vector2(0f, 6f));
        sim.Tick();
        Vector2 point = c + new Vector2(10f, 1.5f);
        CastAndResolve(sim, mage, Step, point);
        Assert.Equal(point, Pos(sim, mage));
        AssertSetDown(sim, mage);
        foreach ((EntityHandle h, Vector2 off, float facing) in carried)
        {
            Vector2 now = Pos(sim, h) - Pos(sim, mage);
            Assert.True(Vector2.Distance(now, off) <= 0.0001f, $"unit {h.Index}: offset {now}, was {off}");
            Assert.Equal(facing, u.Facing[h.Index]);
            AssertSetDown(sim, h);
        }
        Assert.Equal(c + new Vector2(0f, 6f), Pos(sim, far));
    }

    // ---------------- Criterion 3: who goes ----------------

    /// <summary>
    /// Own units within the radius go, a worker and a summoned unit among them; an own unit outside it, an own siege unit
    /// (excepted), an ally's, an enemy's, a dead unit and an own building stay.
    /// </summary>
    [Fact]
    public void WhoGoes_OwnUnitsInTheRadius_NotExcepted_NotAllied_NotEnemy_NotDead_NoBuilding()
    {
        var seats = ImmutableArray.Create(
            new PlayerSeat(D.FindFaction("malazan"), SeatController.Human, AiDifficulty.Normal, 1),
            new PlayerSeat(D.FindFaction("whirlwind"), SeatController.Human, AiDifficulty.Normal, 1),
            new PlayerSeat(D.FindFaction("teblor"), SeatController.Human, AiDifficulty.Normal, 0));
        var sim = TestSim.Explored(new Simulation(new SimConfig(1, 3, 64, 512) { Data = D, Combat = false, Seats = seats }, LocalMovementTests.Flat(48)));
        World w = sim.World;
        UnitStore u = w.Units;
        Vector2 c = CombatScenes.At(sim, 16, 16);
        EntityHandle mage = CombatScenes.Place(sim, 0, Mage(D), c);
        EntityHandle inside = CombatScenes.Place(sim, 0, Infantry(D), c + new Vector2(2f, 0f));
        EntityHandle worker = CombatScenes.Place(sim, 0, Laborer(D), c + new Vector2(-2f, 0f));
        Assert.True(u.TrySpawn(0, Infantry(D), D.Units[Infantry(D)], c + new Vector2(0f, -2f), 100_000, out EntityHandle summoned));
        EntityHandle outside = CombatScenes.Place(sim, 0, Infantry(D), c + new Vector2(4.5f, 0f));
        EntityHandle siege = CombatScenes.Place(sim, 0, Catapult(D), c + new Vector2(0f, 2.5f));
        EntityHandle ally = CombatScenes.Place(sim, 1, D.FindUnit("whirlwind_raider"), c + new Vector2(1.5f, 1.5f));
        EntityHandle enemy = CombatScenes.Place(sim, 2, D.FindUnit("teblor_war_dog"), c + new Vector2(-1.5f, 1.5f));
        EntityHandle dead = CombatScenes.Place(sim, 0, Infantry(D), c + new Vector2(-1.5f, -1.5f));
        Assert.True(w.Buildings.Spawn(0, D.FindBuilding("malazan_billet"), 13 * w.NavGrid.Width + 17, out EntityHandle billet));
        Assert.True(CombatSystem.BuildingDistanceSquared(w, billet.Index, c) < 16f, "the billet must lie within the radius");
        sim.Tick();
        Assert.True(w.AreAllied(0, 1) && !w.AreAllied(0, 2));
        u.Free(dead);
        var stay = new[] { outside, siege, ally, enemy };
        Vector2[] before = stay.Select(h => Pos(sim, h)).ToArray();
        var go = new[] { inside, worker, summoned };
        Vector2[] offsets = go.Select(h => Pos(sim, h) - c).ToArray();
        int count = u.Count, billetCell = w.Buildings.Cell[billet.Index];
        Vector2 point = c + new Vector2(10f, 0f);
        CastAndResolve(sim, mage, Step, point);
        Assert.Equal(point, Pos(sim, mage));
        for (int k = 0; k < go.Length; k++)
            Assert.True(Vector2.Distance(Pos(sim, go[k]) - point, offsets[k]) <= 0.0001f, $"unit {go[k].Index} did not go");
        for (int k = 0; k < stay.Length; k++) Assert.Equal(before[k], Pos(sim, stay[k]));
        Assert.False(u.IsAlive(dead));
        Assert.Equal(count, u.Count);
        Assert.True(w.Buildings.IsAlive(billet));
        Assert.Equal(billetCell, w.Buildings.Cell[billet.Index]);
        Assert.True(u.IsSummoned(summoned.Index));
    }

    /// <summary>A caster whose own slot is excepted still goes (the caster always goes); another unit of that slot beside it stays.</summary>
    [Fact]
    public void ACasterWhoseOwnSlotIsExcepted_StillGoes()
    {
        Simulation sim = Flat();
        Vector2 c = CombatScenes.At(sim, 16, 16);
        EntityHandle caster = CombatScenes.Place(sim, 0, Catapult(D), c);
        EntityHandle other = CombatScenes.Place(sim, 0, Catapult(D), c + new Vector2(0f, 2.5f));
        EntityHandle foot = CombatScenes.Place(sim, 0, Infantry(D), c + new Vector2(2f, 0f));
        Assert.Equal(UnitSlot.Siege, D.Units[Catapult(D)].Slot);
        Assert.NotEqual(0, D.Abilities[D.FindAbility(Step)].Effects[0].ExceptSlots & (1 << (int)UnitSlot.Siege));
        sim.Tick();
        Vector2 otherAt = Pos(sim, other), point = c + new Vector2(8f, 0f);
        CastAndResolve(sim, caster, Step, point);
        Assert.Equal(point, Pos(sim, caster));
        Assert.Equal(otherAt, Pos(sim, other));
        Assert.True(Vector2.Distance(Pos(sim, foot), point + new Vector2(2f, 0f)) <= 0.0001f);
    }

    // ---------------- Criterion 4: the snap ----------------

    private const int PlateauX0 = 24, PlateauY0 = 4, PlateauSize = 10;

    /// <summary>
    /// 40 x 40 cells: a level-1 plateau on cells 24-33 x 4-13 (its rim cells are cliffs, its inside open) with a 3-wide ramp
    /// down on its south edge (cells 28-30 of row 14, so it is not a closed pocket), a Billet on cells 8-9 x 24-25, a tree on
    /// cell (10, 10). The outer ring is blocked, as on every map.
    /// </summary>
    private static Simulation SnapMap(int units = 64)
    {
        const int n = 40;
        var levels = new byte[n * n];
        var elevations = new float[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                bool plateau = x >= PlateauX0 && x < PlateauX0 + PlateauSize && y >= PlateauY0 && y < PlateauY0 + PlateauSize;
                bool ramp = y == PlateauY0 + PlateauSize && x >= 28 && x <= 30;
                levels[y * n + x] = (byte)(plateau ? 1 : 0);
                elevations[y * n + x] = plateau ? MapConstants.LevelHeight : ramp ? MapConstants.LevelHeight / 2 : 0f;
            }
        Simulation sim = On(new Heightmap(n, n, levels, elevations), units);
        World w = sim.World;
        Assert.True(w.Buildings.Spawn(0, D.FindBuilding("malazan_billet"), 24 * w.NavGrid.Width + 8, out _));
        ForestScenes.Tree(sim, 10, 10);
        return sim;
    }

    /// <summary>The wanted points of the snap rows: a cliff cell (off its centre), a Billet's cell (a tie), a tree's centre (a four-way tie), a point off the map.</summary>
    public static TheoryData<string, string> SnapCases()
    {
        var data = new TheoryData<string, string>();
        foreach (string where in new[] { "cliff", "building", "forest", "offMap" })
            foreach (string type in new[] { "malazan_heavy_infantry", "teblor_warrior", "malazan_catapult" })
                data.Add(where, type);
        return data;
    }

    /// <summary>A snap case's wanted point and the carried unit's offset from the caster (the caster stands 8 m off the cast point, on open ground).</summary>
    private static (Vector2 Wanted, Vector2 Offset) Case(Simulation sim, string where) => where switch
    {
        "cliff" => (CombatScenes.At(sim, PlateauX0, 8, 0.3f, 0.1f), new Vector2(3f, 0f)),
        "building" => (CombatScenes.At(sim, 8, 24, 0.2f, 0.2f), new Vector2(3f, 0f)),
        "forest" => (CombatScenes.At(sim, 10, 10), new Vector2(3f, 0f)),
        "offMap" => (new Vector2(-1f, 30f), new Vector2(-3f, 0f)),
        _ => throw new ArgumentException(where),
    };

    /// <summary>
    /// A wanted point on a cliff cell, in a building's footprint, on a tree and off the map lands on the nearest standable
    /// cell's centre by the documented order (nearest ring, then nearest centre, then the lower cell index), the same for
    /// radius classes 0.4, 0.75 and 0.9 (standing is per cell for every size: walkers are checked by centre). The cliff row
    /// lands on the plateau above (any level). The hand-checked cells: the cliff (25, 8) on the plateau; the Billet (8, 23),
    /// the lower of a tie with (7, 24); the tree (10, 9), the first of its four orthogonal neighbours in index order.
    /// </summary>
    [Theory]
    [MemberData(nameof(SnapCases))]
    public void Snap_LandsOnTheNearestStandableCell_ByTheDocumentedOrder(string where, string type)
    {
        Simulation sim = SnapMap();
        World w = sim.World;
        NavGrid g = w.NavGrid;
        (Vector2 wanted, Vector2 off) = Case(sim, where);
        Vector2 point = wanted - off, casterAt = point - (off.X > 0 ? new Vector2(8f, 0f) : new Vector2(-8f, 0f));
        Assert.False(Standable(w, wanted));
        Assert.True(Standable(w, point) && Standable(w, casterAt) && Standable(w, casterAt + off), "the scene's own points must stand");
        EntityHandle mage = CombatScenes.Place(sim, 0, Mage(D), casterAt);
        EntityHandle unit = CombatScenes.Place(sim, 0, D.FindUnit(type), casterAt + off);
        sim.Tick();
        int expected = OracleSnap(w, wanted, Array.Empty<int>());
        Assert.True(expected >= 0);
        int? hand = where switch
        {
            "cliff" => 8 * g.Width + 25,
            "building" => 23 * g.Width + 8,
            "forest" => 9 * g.Width + 10,
            _ => null,
        };
        if (hand != null) Assert.Equal(hand.Value, expected);
        CastAndResolve(sim, mage, All, point);
        Assert.Equal(point, Pos(sim, mage));
        Assert.Equal(g.CellCenter(expected % g.Width, expected / g.Width), Pos(sim, unit));
        AssertSetDown(sim, unit);
        if (where == "cliff") Assert.Equal(1, g.LevelAt(25, 8));
        _out.WriteLine($"{where} / {type}: landed on cell ({expected % g.Width}, {expected / g.Width})");
    }

    /// <summary>
    /// Two units whose wanted points lie in one tree's cell snap to different cells: the lower slot takes the nearest, the
    /// other the nearest left (the cast gave the first away). Placed overlapping on the cast's last tick, so no shove parts
    /// them first.
    /// </summary>
    [Fact]
    public void TwoUnitsSnappingTowardOneCell_GetDifferentCells()
    {
        Simulation sim = SnapMap();
        World w = sim.World;
        NavGrid g = w.NavGrid;
        Vector2 tree = CombatScenes.At(sim, 10, 10), point = CombatScenes.At(sim, 10, 12, 0f, -1f); // 3 m below the tree's centre
        EntityHandle mage = CombatScenes.Place(sim, 0, Mage(D), point + new Vector2(-8f, 0f));
        sim.Tick();
        CastToTheEve(sim, mage, All, point);
        Vector2 casterAt = Pos(sim, mage);
        Vector2 wantA = tree + new Vector2(0.6f, 0f), wantB = tree + new Vector2(0.6f, 0.2f);
        EntityHandle a = CombatScenes.Place(sim, 0, Infantry(D), casterAt + (wantA - point));
        EntityHandle b = CombatScenes.Place(sim, 0, Infantry(D), casterAt + (wantB - point));
        Assert.True(a.Index < b.Index);
        int cellA = OracleSnap(w, wantA, Array.Empty<int>());
        int cellB = OracleSnap(w, wantB, new[] { cellA });
        Assert.Equal(OracleSnap(w, wantB, Array.Empty<int>()), cellA); // both want the one cell
        Assert.Equal((10 * g.Width + 11, 11 * g.Width + 10), (cellA, cellB));
        sim.Tick();
        Assert.True(Had(sim, mage, resolved: true));
        Assert.Equal(g.CellCenter(11, 10), Pos(sim, a));
        Assert.Equal(g.CellCenter(10, 11), Pos(sim, b));
    }

    /// <summary>A 7 x 7 block of trees round cell (<paramref name="cx"/>, <paramref name="cy"/>): no standable cell within 3 rings of its centre.</summary>
    private static void Forest7(Simulation sim, int cx, int cy)
    {
        for (int y = cy - 3; y <= cy + 3; y++)
            for (int x = cx - 3; x <= cx + 3; x++) ForestScenes.Tree(sim, x, y);
    }

    /// <summary>A carried unit with no standable cell within the rings stays where it is; the caster (snapped out of the wood) and the rest go.</summary>
    [Fact]
    public void AUnitWithNoStandableCellWithinTheRings_Stays()
    {
        Simulation sim = Flat(size: 64);
        World w = sim.World;
        NavGrid g = w.NavGrid;
        Forest7(sim, 30, 30);
        Vector2 heart = CombatScenes.At(sim, 30, 30), point = CombatScenes.At(sim, 30, 28, 0f, 1f); // 1 m inside the block's ring 2
        Vector2 casterAt = point + new Vector2(-10f, 0f), off = heart - point;
        Assert.True(off.Length() < 4f);
        EntityHandle mage = CombatScenes.Place(sim, 0, Mage(D), casterAt);
        EntityHandle stuck = CombatScenes.Place(sim, 0, Infantry(D), casterAt + off);
        sim.Tick();
        Assert.Equal(-1, OracleSnap(w, heart, Array.Empty<int>()));
        int casterCell = OracleSnap(w, point, Array.Empty<int>());
        Assert.True(casterCell >= 0);
        Vector2 stuckAt = Pos(sim, stuck);
        CastAndResolve(sim, mage, All, point);
        Assert.Equal(g.CellCenter(casterCell % g.Width, casterCell / g.Width), Pos(sim, mage));
        Assert.Equal(stuckAt, Pos(sim, stuck));
        AssertSetDown(sim, mage);
    }

    /// <summary>A caster that cannot be placed (the cast point in the heart of a wood) moves nothing, and the cooldown is spent.</summary>
    [Fact]
    public void ACasterThatCannotBePlaced_MovesNothing_AndTheCooldownIsSpent()
    {
        Simulation sim = Flat(size: 64);
        World w = sim.World;
        UnitStore u = w.Units;
        Forest7(sim, 30, 30);
        Vector2 point = CombatScenes.At(sim, 30, 30);
        EntityHandle mage = CombatScenes.Place(sim, 0, Mage(D), point + new Vector2(-11f, 0f));
        EntityHandle near = CombatScenes.Place(sim, 0, Infantry(D), point + new Vector2(-9f, 0f));
        sim.Tick();
        Vector2 mageAt = Pos(sim, mage), nearAt = Pos(sim, near);
        int r = CastAndResolve(sim, mage, All, point);
        Assert.Equal(mageAt, Pos(sim, mage));
        Assert.Equal(nearAt, Pos(sim, near));
        int slot = Slot(D, Mage(D), All);
        Assert.Equal(r + D.Abilities[D.FindAbility(All)].CooldownTicks, u.AbilityReadyTick[mage.Index * DataLimits.MaxUnitAbilities + slot]);
        Assert.Equal(UnitState.Idle, u.State[mage.Index]);
    }

    // ---------------- Criterion 5: the state after the move ----------------

    /// <summary>The spatial hash's whole index as a save writes it.</summary>
    private static byte[] HashBytes(World w)
    {
        var sw = new SaveWriter();
        w.Spatial.WriteTo(sw);
        return sw.Raw();
    }

    /// <summary>
    /// Straight after the resolve (the system called between ticks, as phase 6 calls it), for every carried unit: on the map,
    /// on a standable cell, <c>PrevPosition == Position</c>; and the spatial hash is a fresh rebuild's. 40 units of the three
    /// radius classes round a Catapult casting the wide teleport at eight points: open ground, the plateau, the cliff rim, the
    /// tree, the Billet and the map's edges.
    /// </summary>
    [Fact]
    public void AfterAnyTeleport_EveryCarriedUnitStands_NoSlide_AndTheHashIsFresh()
    {
        Simulation sim = SnapMap(units: 128);
        World w = sim.World;
        UnitStore u = w.Units;
        AbilityDef wide = D.Abilities[D.FindAbility(Wide)];
        Vector2 home = CombatScenes.At(sim, 16, 18);
        EntityHandle caster = CombatScenes.Place(sim, 0, Catapult(D), home);
        int[] types = { Infantry(D), Warrior(D), Catapult(D) };
        var carried = new List<EntityHandle> { caster };
        // A 1.9 m grid (wider than two Catapults' radii) within 7 m of the caster: no shove moves anyone.
        var spots = new List<Vector2>();
        for (int y = -3; y <= 3; y++)
            for (int x = -3; x <= 3; x++)
                if ((x != 0 || y != 0) && new Vector2(x, y).Length() * 1.9f <= 7f) spots.Add(new Vector2(x, y) * 1.9f);
        foreach (Vector2 o in spots.Take(40))
        {
            Assert.True(Standable(w, home + o));
            carried.Add(CombatScenes.Place(sim, 0, types[carried.Count % 3], home + o));
        }
        Assert.Equal(41, carried.Count);
        for (int t = 0; t < 3; t++) sim.Tick();
        foreach (EntityHandle h in carried) Assert.Equal(u.Position[h.Index], u.PrevPosition[h.Index]);
        Vector2[] points =
        {
            CombatScenes.At(sim, 16, 30), CombatScenes.At(sim, 28, 8), CombatScenes.At(sim, PlateauX0, 9, 0.4f), CombatScenes.At(sim, 10, 10),
            CombatScenes.At(sim, 8, 24, 0.5f, 0.5f), CombatScenes.At(sim, 1, 20), CombatScenes.At(sim, 20, 38), CombatScenes.At(sim, 38, 38),
        };
        int caster0 = caster.Index;
        foreach (Vector2 p in points)
        {
            TeleportSystem.Teleport(w, caster0, wide, p);
            foreach (EntityHandle h in carried)
            {
                Assert.True(u.IsAlive(h));
                Assert.True(Standable(w, u.Position[h.Index]), $"to {p}: unit {h.Index} at {u.Position[h.Index]}");
                Assert.Equal(u.Position[h.Index], u.PrevPosition[h.Index]);
            }
            byte[] kept = HashBytes(w);
            w.Spatial.Rebuild(u);
            Assert.Equal(HashBytes(w), kept);
        }
    }

    /// <summary>
    /// The per-unit caches that measure a walk start again (docs/03 "Implementation (M8-5)", the reset list): the stuck count,
    /// the progress mark, the flank memory; for a unit not walking the arrived anchor and a pending walk-back; a chase's
    /// marks; a retaliation's anchor moves with the unit. A walker's goal, goal cell and order tick are kept.
    /// </summary>
    [Fact]
    public void TheWalkCaches_AreReset_TheOrdersKept()
    {
        Simulation sim = Flat(size: 64);
        World w = sim.World;
        UnitStore u = w.Units;
        AbilityDef step = D.Abilities[D.FindAbility(Step)];
        Vector2 c = CombatScenes.At(sim, 16, 16);
        EntityHandle mage = CombatScenes.Place(sim, 0, Mage(D), c);
        EntityHandle idle = CombatScenes.Place(sim, 0, Infantry(D), c + new Vector2(2f, 0f));
        EntityHandle walker = CombatScenes.Place(sim, 0, Infantry(D), c + new Vector2(0f, 2f));
        EntityHandle avenger = CombatScenes.Place(sim, 0, Infantry(D), c + new Vector2(-2f, 0f));
        EntityHandle foe = CombatScenes.Place(sim, 1, D.FindUnit("whirlwind_raider"), c + new Vector2(-12f, 0f));
        sim.Enqueue(Command.Move(0, walker, CombatScenes.At(sim, 40, 40)));
        sim.Tick();
        sim.Tick();
        int i = idle.Index, k = walker.Index, v = avenger.Index;
        u.GoalCell[i] = 99;
        u.WalkBack[i] = UnitStore.WalkBackPending + 3;
        u.StuckTicks[i] = 7;
        u.Flank[k] = 12345;
        u.StuckTicks[k] = 9;
        u.BestRemaining[k] = 3f;
        Vector2 goal = u.Goal[k];
        int goalCell = u.GoalCell[k], orderTick = u.OrderTick[k];
        u.Target[v] = foe;
        u.Mode[v] = CombatMode.Retaliate;
        u.AnchorPosition[v] = u.Position[v] + new Vector2(0.5f, 0f);
        u.ChaseStall[v] = 2;
        u.ChaseSwitches[v] = 3;
        u.ChaseChainBest[v] = 1f;
        u.ChaseBest[v] = 0.5f;
        Vector2 point = c + new Vector2(10f, 0f), delta = point - c;
        TeleportSystem.Teleport(w, mage.Index, step, point);
        Assert.Equal((-1, UnitStore.WalkBackUsed, 0), (u.GoalCell[i], u.WalkBack[i], u.StuckTicks[i]));
        Assert.Equal((0, 0, float.PositiveInfinity), (u.Flank[k], u.StuckTicks[k], u.BestRemaining[k]));
        Assert.Equal((UnitState.Moving, goal, goalCell, orderTick), (u.State[k], u.Goal[k], u.GoalCell[k], u.OrderTick[k]));
        Assert.Equal(foe, u.Target[v]);
        Assert.Equal(CombatMode.Retaliate, u.Mode[v]);
        Assert.True(Vector2.Distance(u.AnchorPosition[v], u.Position[v] + new Vector2(0.5f, 0f)) < 0.0001f);
        Assert.True(Vector2.Distance(u.Position[v], c + new Vector2(-2f, 0f) + delta) < 0.0001f);
        float gap = Vector2.Distance(u.Position[v], u.Position[foe.Index]) - u.Radius[v] - u.Radius[foe.Index];
        Assert.Equal((0, (byte)0, 0f), (u.ChaseStall[v], u.ChaseSwitches[v], u.ChaseChainBest[v]));
        Assert.Equal(gap, u.ChaseBest[v], 4);
    }

    // ---------------- Criterion 6: orders kept ----------------

    /// <summary>A unit marching when carried goes on to its goal from the new place and arrives.</summary>
    [Fact]
    public void AMarchingUnit_GoesOnToItsGoal()
    {
        Simulation sim = Flat(size: 64);
        UnitStore u = sim.World.Units;
        Vector2 c = CombatScenes.At(sim, 16, 16), goal = CombatScenes.At(sim, 50, 40);
        EntityHandle mage = CombatScenes.Place(sim, 0, Mage(D), c);
        EntityHandle marcher = CombatScenes.Place(sim, 0, Infantry(D), c + new Vector2(1f, 1f));
        sim.Tick();
        int resolve = CastToTheEve(sim, mage, Step, c + new Vector2(10f, 0f), early: 1);
        // The march applies in the resolve's phase 1, so the unit is Moving when it is carried.
        sim.Enqueue(Command.Move(0, marcher, goal));
        Vector2 before = Pos(sim, marcher);
        sim.Tick();
        sim.Tick();
        Assert.True(Had(sim, mage, resolved: true));
        Assert.Equal(resolve, sim.TickNumber - 1);
        Assert.True(Vector2.Distance(Pos(sim, marcher), before) > 9f, "not carried");
        Assert.Equal(UnitState.Moving, u.State[marcher.Index]);
        Assert.Equal(goal, u.Goal[marcher.Index]);
        int ran = CombatScenes.RunUntil(sim, () => u.State[marcher.Index] != UnitState.Moving, 2000);
        _out.WriteLine($"arrived {ran} ticks after the teleport, {Vector2.Distance(Pos(sim, marcher), goal):F2} m from the goal");
        Assert.Equal(UnitState.Idle, u.State[marcher.Index]);
        Assert.True(Vector2.Distance(Pos(sim, marcher), goal) < 1.5f);
    }

    /// <summary>A unit carried while it fights an ordered target keeps the target and lands a blow on it afterwards.</summary>
    [Fact]
    public void AnAttacker_KeepsItsTarget()
    {
        Simulation sim = Flat(size: 64, combat: true);
        World w = sim.World;
        UnitStore u = w.Units;
        Vector2 c = CombatScenes.At(sim, 16, 16);
        EntityHandle mage = CombatScenes.Place(sim, 0, Mage(D), c);
        EntityHandle striker = CombatScenes.Place(sim, 0, Infantry(D), c + new Vector2(1.5f, 0f));
        EntityHandle foe = CombatScenes.Place(sim, 1, Laborer(D), c + new Vector2(24f, 0f));
        u.Hold[foe.Index] = true;
        CombatScenes.Spot(sim, 0, foe);
        sim.Tick();
        int resolve = CastToTheEve(sim, mage, Step, c + new Vector2(11f, 0f), early: 1);
        sim.Enqueue(Command.Attack(0, striker, foe, false)); // applies in the resolve's phase 1
        sim.Tick();
        sim.Tick();
        Assert.True(Had(sim, mage, resolved: true));
        Assert.Equal((foe, CombatMode.Ordered), (u.Target[striker.Index], u.Mode[striker.Index]));
        int hp = u.Hp[foe.Index];
        CombatScenes.RunUntil(sim, () => !u.IsAlive(foe) || u.Hp[foe.Index] < hp, 1200);
        Assert.True(!u.IsAlive(foe) || u.Hp[foe.Index] < hp, "the carried attacker never struck its target");
        _out.WriteLine($"resolve {resolve}, first blow by tick {sim.TickNumber - 1}");
    }

    /// <summary>A gatherer carried away from its mine mid-loop walks back and delivers again (its loop, node and site kept).</summary>
    [Fact]
    public void AGatherer_KeepsItsLoop_AndDeliversAgain()
    {
        Simulation sim = TestSim.Explored(new Simulation(new SimConfig(5, 1, 32, 160) { Data = D }, ResourceMaps.Flat(32, 20)));
        World w = sim.World;
        UnitStore u = w.Units;
        EntityHandle mine = ResourceMaps.Spawn(w, w.Data.FindResource("gold_mine"), 16, 8, 2500);
        GatherMaps.Building(sim, 8, 7, type: w.Data.FindBuilding("malazan_garrison_keep"));
        EntityHandle worker = GatherMaps.Unit(sim, GatherMaps.At(sim, 13, 6), type: Laborer(D));
        sim.Enqueue(Command.Gather(0, worker, GatherMaps.At(sim, 17, 8)));
        int gathered = CombatScenes.RunUntil(sim, () => u.State[worker.Index] == UnitState.Gathering && u.Cargo[worker.Index] >= 3, 2000);
        Assert.True(u.Cargo[worker.Index] >= 3, "never gathered");
        // The mage beside the worker on the first open side (west, south, north, east), 1.5 m off; the cast 10 m south of it.
        Vector2 side = new[] { new Vector2(-1.5f, 0f), new Vector2(0f, 1.5f), new Vector2(0f, -1.5f), new Vector2(1.5f, 0f) }
            .First(o => Standable(w, Pos(sim, worker) + o));
        EntityHandle mage = CombatScenes.Place(sim, 0, Mage(D), Pos(sim, worker) + side);
        Vector2 point = Pos(sim, mage) + new Vector2(0f, 10f);
        Assert.True(Standable(w, point - side));
        int gold = w.Gold[0];
        CastAndResolve(sim, mage, Step, point);
        Assert.True(Vector2.Distance(Pos(sim, worker), point - side) < 0.0001f, "not carried");
        Assert.Equal(mine, u.GatherNode[worker.Index]);
        Assert.True(EconomySystemOnLoop(u, worker.Index));
        int ran = CombatScenes.RunUntil(sim, () => w.Gold[0] > gold, 3000);
        _out.WriteLine($"gathered {gathered} ticks, delivered {ran} ticks after the teleport");
        Assert.True(w.Gold[0] > gold, "never delivered after the teleport");
    }

    private static bool EconomySystemOnLoop(UnitStore u, int i) => Economy.EconomySystem.OnLoop(u, i);

    /// <summary>
    /// A unit carried while it is itself casting goes on casting: its state, timer and cast point are kept, and a ground cast
    /// resolves at its point when its timer ends, even from out of range (range is checked when a cast starts, not at its
    /// resolve). Written in docs/03 "Implementation (M8-5)".
    /// </summary>
    [Fact]
    public void AUnitCarriedMidCast_GoesOnCasting_AndResolvesAtItsPoint()
    {
        Simulation sim = Flat(size: 64);
        World w = sim.World;
        UnitStore u = w.Units;
        Vector2 c = CombatScenes.At(sim, 16, 16);
        EntityHandle mage = CombatScenes.Place(sim, 0, Mage(D), c);
        EntityHandle other = CombatScenes.Place(sim, 0, Mage(D), c + new Vector2(0f, 2f));
        sim.Tick();
        int resolve = CastToTheEve(sim, mage, Step, c + new Vector2(12f, 0f), early: 1);
        Vector2 fire = c + new Vector2(-14f, 2f); // in Telas Fire's 16 m range now, 26 m off after the teleport
        int telas = Slot(D, Mage(D), "telas_fire");
        sim.Enqueue(Command.UseAbility(0, other, telas, fire)); // starts in the resolve's phase 1, before the teleport
        sim.Tick();
        sim.Tick();
        Assert.True(Had(sim, mage, resolved: true) && Had(sim, other, resolved: false));
        Assert.Equal(UnitState.Casting, u.State[other.Index]);
        Assert.Equal(fire, u.CastPoint[other.Index]);
        Assert.True(Vector2.Distance(Pos(sim, other), fire) > D.Abilities[D.FindAbility("telas_fire")].Range);
        int at = TickOf(sim, other, resolved: true);
        Assert.Equal(resolve + D.Abilities[D.FindAbility("telas_fire")].CastTicks - 1, at);
        AbilityEvent e = w.AbilityEvents.ToArray().Single(x => x.Caster == other && x.Resolved);
        Assert.Equal(fire, e.Point);
    }

    // ---------------- Criterion 7: stealth ----------------

    /// <summary>
    /// A stand-still-stealth unit (forged on the Heavy Infantry, 3 s) hidden and carried is shown from the next tick's pass
    /// and hides again only after its full delay counted from the move: the resolve's tick R, held again from R + 60.
    /// </summary>
    [Fact]
    public void StandStillStealth_ACarriedHiddenUnit_IsShown_AndHidesAgainAfterItsFullDelay()
    {
        GameData d = DataWith(dir => dir.SetUnitField("malazan", "malazan_heavy_infantry", "stillStealth", StillScenes.Block(3)));
        Simulation sim = Flat(d, size: 64);
        World w = sim.World;
        Vector2 c = CombatScenes.At(sim, 16, 16);
        EntityHandle mage = CombatScenes.Place(sim, 0, Mage(d), c);
        EntityHandle archer = CombatScenes.Place(sim, 0, Infantry(d), c + new Vector2(2f, 0f));
        for (int t = 0; t < 80; t++) sim.Tick();
        Assert.True(StillScenes.Held(sim, archer) && w.IsStealthed(archer.Index), "not hidden before the cast");
        int slot = Slot(d, Mage(d), Step);
        sim.Enqueue(Command.UseAbility(0, mage, slot, c + new Vector2(10f, 0f)));
        int r = TickOf(sim, mage, resolved: true);
        Assert.True(Vector2.Distance(Pos(sim, archer), c + new Vector2(12f, 0f)) < 0.0001f, "not carried");
        int delay = d.Units[Infantry(d)].StillStealthDelayTicks;
        Assert.Equal(60, delay);
        sim.Tick(); // R + 1: the pass sees the move
        Assert.False(StillScenes.Held(sim, archer));
        Assert.False(w.IsStealthed(archer.Index));
        while (sim.TickNumber < r + delay)
        {
            sim.Tick();
            Assert.False(StillScenes.Held(sim, archer), $"held again at tick {sim.TickNumber - 1}, before R + {delay}");
        }
        sim.Tick(); // tick R + 60
        Assert.Equal(r + delay, sim.TickNumber - 1);
        Assert.True(StillScenes.Held(sim, archer) && w.IsStealthed(archer.Index), "not hidden again at R + delay");
    }

    /// <summary>
    /// A forest-stealth unit (the Malazan forged with the faction block, 3 s) hidden beside one tree and carried beside
    /// another stays hidden on every tick: a teleport is neither an attack nor damage for the forest.
    /// </summary>
    [Fact]
    public void ForestStealth_ACarriedHiddenUnit_FromOneForestEdgeToAnother_StaysHidden()
    {
        GameData d = DataWith(dir => dir.EditJson("factions/malazan/faction.json", r => r["forestStealth"] = ForestScenes.Block(3)));
        Simulation sim = Flat(d, size: 64);
        World w = sim.World;
        ForestScenes.Tree(sim, 10, 10);
        ForestScenes.Tree(sim, 17, 10);
        EntityHandle scout = CombatScenes.Place(sim, 0, Infantry(d), CombatScenes.At(sim, 11, 10));
        EntityHandle mage = CombatScenes.Place(sim, 0, Mage(d), CombatScenes.At(sim, 11, 12));
        for (int t = 0; t < 80; t++) sim.Tick();
        Assert.True(ForestScenes.Held(sim, scout) && w.IsStealthed(scout.Index), "not hidden before the cast");
        int lastAttack = w.Units.Forest!.LastAttackTick[scout.Index];
        int slot = Slot(d, Mage(d), Step);
        sim.Enqueue(Command.UseAbility(0, mage, slot, CombatScenes.At(sim, 16, 12)));
        bool resolved = false;
        for (int t = 0; t < 200; t++)
        {
            sim.Tick();
            resolved |= Had(sim, mage, resolved: true);
            Assert.True(ForestScenes.Held(sim, scout) && w.IsStealthed(scout.Index), $"seen at tick {sim.TickNumber - 1}");
        }
        Assert.True(resolved);
        Assert.Equal(CombatScenes.At(sim, 16, 10), Pos(sim, scout));
        Assert.True(ForestStealthSystem.BesideTree(w, Pos(sim, scout)));
        Assert.Equal(lastAttack, w.Units.Forest!.LastAttackTick[scout.Index]);
    }
}
