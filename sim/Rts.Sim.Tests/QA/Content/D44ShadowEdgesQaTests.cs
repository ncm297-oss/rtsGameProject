using System.Collections.Immutable;
using System.Numerics;
using Rts.Sim.Abilities;
using Rts.Sim.Combat;
using Rts.Sim.Commands;
using Rts.Sim.Data;
using Rts.Sim.Economy;
using Rts.Sim.Entities;
using Rts.Sim.Map;
using Xunit.Abstractions;

namespace Rts.Sim.Tests.QA.Content;

/// <summary>
/// QA for D44 (session 2026-11-30-0427): the Shadow's mechanics at their edges on the shipped files (no copy), the cases the
/// developer's <c>Content/ShadowShippedPlayTests</c> does not reach. Every number is read from the loaded data.
/// <list type="bullet">
/// <item>Forest stealth: a unit one cell (diagonally) from a tree hides, two cells away never; a hit that takes hit points
/// resets the delay; the delay holds at delay - 1 ticks and hides at delay.</item>
/// <item>Shadowed: an Archer whose facing changes without its position changing stays hidden; its first arrow at a
/// building carries the bonus and the second does not.</item>
/// <item>Pack Hunter: a mate exactly at the reach counts; one 0.05 m beyond does not.</item>
/// <item>The limit: the limit-th and the next Hound ordered at two Kennels in the same tick: one accepted, one refused.</item>
/// <item>Shadow-step onto a cliff, with a Wraith and a Thrall in the group: everyone stands on a passable cell, the Wraith
/// and the Thrall go.</item>
/// <item>Summon Wraiths Shift-queued before Wraith-binding: not queued, nothing made after the research either.</item>
/// <item>A Wraith at second 20: alive at the lifetime's last tick, gone at the next.</item>
/// </list>
/// </summary>
public class D44ShadowEdgesQaTests(ITestOutputHelper output)
{
    private const string Thrall = "shadow_thrall", Warrior = "shadow_edur_warrior", Archer = "shadow_archer";
    private const string Sorcerer = "shadow_krisnan_sorcerer", Hound = "shadow_hound", Wraith = "shadow_wraith";

    private static GameData D => TestSim.Data;

    private static Simulation Scene(string opponent = "malazan", bool combat = true, int size = 48, int units = 128, Heightmap? map = null)
    {
        GameData d = D;
        var seats = ImmutableArray.Create(
            new PlayerSeat(d.FindFaction("shadow"), SeatController.Human, AiDifficulty.Normal),
            new PlayerSeat(d.FindFaction(opponent), SeatController.Human, AiDifficulty.Normal));
        return new Simulation(new SimConfig(1, 2, units, 8 * units + 32) { Data = d, Combat = combat, Seats = seats }, map ?? LocalMovementTests.Flat(size));
    }

    private static EntityHandle Place(Simulation sim, int owner, string type, Vector2 at) => CombatScenes.Place(sim, owner, D.FindUnit(type), at);

    private static Vector2 At(Simulation sim, int x, int y, float dx = 0f, float dy = 0f) => CombatScenes.At(sim, x, y, dx, dy);

    private static int ForestDelay => D.Factions[D.FindFaction("shadow")].ForestStealthDelayTicks;

    // ---------- forest stealth ----------

    /// <summary>A Warrior on hold in the cell diagonal to a tree hides; one two cells away (diagonal) never does.</summary>
    [Theory]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public void AWarrior_NCellsDiagonalFromATree_HidesOnlyWhenAdjacent(int cells, bool hides)
    {
        Simulation sim = Scene(combat: false);
        ForestScenes.Tree(sim, 20, 20);
        EntityHandle h = Place(sim, 0, Warrior, At(sim, 20 + cells, 20 + cells));
        sim.Enqueue(Command.HoldPosition(0, h));
        bool ever = false;
        for (int t = 0; t < ForestDelay * 3; t++) { sim.Tick(); ever |= sim.World.IsStealthed(h.Index); }
        Assert.Equal(hides, ever);
    }

    /// <summary>
    /// A hidden Warrior beside a tree loses hit points to an enemy blow: it is shown, and hides again exactly the faction's
    /// delay after the hit (not before: delay - 1 ticks after it is still seen).
    /// </summary>
    [Fact]
    public void AHitThatTakesHitPoints_ResetsTheForestDelay_ExactlyTheDelay()
    {
        Simulation sim = TestSim.Explored(Scene());
        World w = sim.World;
        UnitStore u = w.Units;
        ForestScenes.Tree(sim, 20, 20);
        EntityHandle h = Place(sim, 0, Warrior, At(sim, 21, 20));
        u.Hp[h.Index] = 100_000;
        sim.Enqueue(Command.HoldPosition(0, h));
        sim.Tick();
        sim.Tick();
        Assert.True(w.IsStealthed(h.Index));
        // A Malazan Laborer strikes it once (it holds, so it does not strike back), then is taken away.
        EntityHandle foe = Place(sim, 1, "malazan_laborer", u.Position[h.Index] + new Vector2(0.95f, 0f));
        // Detection reads the fog's last update (docs/03 M4-5), which runs on its own cadence: wait for the foe to detect it.
        int waited = CombatScenes.RunUntil(sim, () => w.IsDetectedBy(1, h.Index), 40);
        output.WriteLine($"detected after {waited} ticks");
        Assert.True(w.IsDetectedBy(1, h.Index), "the adjacent foe does not detect the hidden Warrior");
        sim.Enqueue(Command.Attack(1, foe, h, false));
        int full = u.Hp[h.Index];
        CombatScenes.RunUntil(sim, () => u.Hp[h.Index] < full, 200);
        Assert.True(u.Hp[h.Index] < full, "the Laborer never struck");
        int hit = sim.TickNumber - 1;
        u.Free(foe);
        Assert.False(w.IsStealthed(h.Index), "still hidden in the tick it lost hit points");
        int back = -1;
        for (int t = 0; t < ForestDelay * 3 && back < 0; t++)
        {
            sim.Tick();
            if (w.IsStealthed(h.Index)) back = sim.TickNumber - 1;
        }
        output.WriteLine($"hit at {hit}, hidden again at {back}, delay {ForestDelay}");
        Assert.Equal(ForestDelay, back - hit);
    }

    // ---------- Shadowed ----------

    /// <summary>The hidden Archer's facing turns a quarter every tick for 5 s, its position never changes: it stays hidden.</summary>
    [Fact]
    public void AnArcherThatTurnsWithoutMoving_StaysHidden()
    {
        Simulation sim = Scene(combat: false);
        World w = sim.World;
        EntityHandle a = Place(sim, 0, Archer, At(sim, 10, 10));
        sim.Enqueue(Command.HoldPosition(0, a));
        int delay = D.Units[D.FindUnit(Archer)].StillStealthDelayTicks;
        for (int t = 0; t <= delay + 1; t++) sim.Tick();
        Assert.True(w.IsStealthed(a.Index));
        Vector2 p = w.Units.Position[a.Index];
        for (int t = 0; t < 100; t++)
        {
            w.Units.Facing[a.Index] += MathF.PI / 2f;
            sim.Tick();
            Assert.Equal(p, w.Units.Position[a.Index]);
            Assert.True(w.IsStealthed(a.Index), $"a turn on the spot ended the stand-still stealth at tick {sim.TickNumber - 1}");
        }
    }

    /// <summary>The hidden Archer's first arrow at an enemy building deals x (1 + fromStealthBonus), its second x 1.</summary>
    [Fact]
    public void TheArchersFirstShotFromHiding_AtABuilding_CarriesTheBonus_TheSecondDoesNot()
    {
        Simulation sim = TestSim.Explored(Scene());
        World w = sim.World;
        UnitDef archer = D.Units[D.FindUnit(Archer)];
        EntityHandle a = Place(sim, 0, Archer, At(sim, 10, 20));
        sim.Enqueue(Command.HoldPosition(0, a));
        for (int t = 0; t <= archer.StillStealthDelayTicks + 1; t++) sim.Tick();
        Assert.True(w.IsStealthed(a.Index));
        EntityHandle b = TowerTests.PlaceBuilding(sim, 1, D.FindBuilding("malazan_billet"), 16, 20);
        int expectedFirst = CombatSystem.DamageToBuilding(w, archer.Attack, 0, b.Index, 1f + archer.Attack.FromStealthBonus);
        int expectedPlain = CombatSystem.DamageToBuilding(w, archer.Attack, 0, b.Index, 1f);
        Assert.NotEqual(expectedFirst, expectedPlain);
        sim.Enqueue(Command.Attack(0, a, b, true));
        var hits = new List<int>();
        for (int t = 0; t < 600 && hits.Count < 2; t++)
        {
            int before = w.Buildings.Hp[b.Index];
            sim.Tick();
            if (w.Buildings.Hp[b.Index] < before) hits.Add(before - w.Buildings.Hp[b.Index]);
        }
        output.WriteLine($"hits {string.Join(", ", hits)}; expected {expectedFirst} then {expectedPlain}");
        Assert.Equal(new[] { expectedFirst, expectedPlain }, hits);
    }

    // ---------- Pack Hunter ----------

    /// <summary>One mate exactly at the passive's radius counts (the edge counts); one 0.05 m beyond does not.</summary>
    [Theory]
    [InlineData(0f, true)]
    [InlineData(0.05f, false)]
    public void AMate_AtTheReach_Counts_BeyondItDoesNot(float beyond, bool counts)
    {
        UnitDef hd = D.Units[D.FindUnit(Hound)];
        UnitPassive pack = hd.Passives[hd.NearbyPassive];
        Simulation sim = Scene();
        World w = sim.World;
        Vector2 p = At(sim, 20, 20);
        EntityHandle h = Place(sim, 0, Hound, p);
        EntityHandle victim = Place(sim, 1, "malazan_laborer", p + new Vector2(1.6f, 0f));
        w.Units.Hp[victim.Index] = 1_000_000;
        EntityHandle mate = Place(sim, 0, Hound, p - new Vector2(pack.Radius + beyond, 0f));
        sim.Enqueue(Command.HoldPosition(0, mate));
        sim.Enqueue(Command.HoldPosition(0, h));
        sim.Enqueue(Command.Attack(0, h, victim, false));
        int dmg = HitBonusScenes.FirstHits(sim, victim, 1)[0].Damage;
        float dist = Vector2.Distance(w.Units.Position[h.Index], w.Units.Position[mate.Index]);
        UnitDef vd = D.Units[D.FindUnit("malazan_laborer")];
        int with = DamageCalc.Compute(D.DamageTable, hd.Attack, 0, vd.ArmorClass, vd.Armor, 1f + pack.DamageBonus);
        int without = DamageCalc.Compute(D.DamageTable, hd.Attack, 0, vd.ArmorClass, vd.Armor, 1f);
        output.WriteLine($"distance at the blow {dist}, damage {dmg} (with {with}, without {without})");
        Assert.Equal(counts ? with : without, dmg);
    }

    // ---------- the limit ----------

    /// <summary>
    /// limit - 1 Hounds alive; two Train orders, one at each Kennels, enqueued for the same tick: exactly one is accepted and
    /// one refused with LimitReached, and exactly one Hound's cost is paid.
    /// </summary>
    [Fact]
    public void TheLimitthAndTheNextHound_FromTwoKennelsInOneTick_OneAccepted_OneRefused()
    {
        Simulation sim = Scene(combat: false);
        World w = sim.World;
        int hound = D.FindUnit(Hound), kennels = D.FindBuilding("shadow_kennels"), house = D.FindBuilding("shadow_hearth_house");
        int limit = D.Units[hound].MaxAlive;
        w.Techs.Set(0, D.FindTech("age_ii"), true);
        int gw = w.NavGrid.Width;
        Assert.True(w.Buildings.Spawn(0, D.FindBuilding("shadow_longhall"), 30 * gw + 30, out _));
        Assert.True(w.Buildings.Spawn(0, kennels, 4 * gw + 4, out EntityHandle k1));
        Assert.True(w.Buildings.Spawn(0, kennels, 4 * gw + 14, out EntityHandle k2));
        for (int i = 0; i < 6; i++) Assert.True(w.Buildings.Spawn(0, house, 12 * gw + 4 + 3 * i, out _));
        BuildMaps.SetTotals(sim, 0, 20_000, 20_000);
        List<TrainError> refused = UnitLimitTests.Refusals(sim);
        UnitLimitTests.PlaceLive(sim, 0, hound, limit - 1);
        sim.Tick();
        int gold = w.Gold[0], wood = w.Wood[0];
        sim.Enqueue(Command.Train(0, ProductionMaps.In(sim, k1.Index), hound));
        sim.Enqueue(Command.Train(0, ProductionMaps.In(sim, k2.Index), hound));
        UnitLimitTests.Apply(sim);
        Assert.Equal(new[] { TrainError.LimitReached }, refused);
        Assert.Equal(limit, UnitLimitTests.Count(w, 0, hound));
        UnitDef hd = D.Units[hound];
        Assert.Equal((gold - hd.CostGold, wood - hd.CostWood), (w.Gold[0], w.Wood[0]));
    }

    // ---------- Shadow-step ----------

    /// <summary>
    /// A plateau (level 1) with cliff rims; the Sorcerer steps its group (an Edur Warrior, a Thrall and a summoned Wraith)
    /// onto a point whose carried offsets land on the cliff rim: the caster lands; every carried unit, the Wraith and the
    /// Thrall included, moved and stands on a passable cell.
    /// </summary>
    [Fact]
    public void ShadowStep_OntoACliffEdge_WithAWraithAndAThrall_EveryoneLandsOnStandableGround()
    {
        const int n = 48, x0 = 26, y0 = 10, size = 10;
        var levels = new byte[n * n];
        var elevations = new float[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                bool plateau = x >= x0 && x < x0 + size && y >= y0 && y < y0 + size;
                bool ramp = y == y0 + size && x >= 30 && x <= 32;
                levels[y * n + x] = (byte)(plateau ? 1 : 0);
                elevations[y * n + x] = plateau ? MapConstants.LevelHeight : ramp ? MapConstants.LevelHeight / 2 : 0f;
            }
        Simulation sim = TestSim.Explored(Scene(combat: false, map: new Heightmap(n, n, levels, elevations)));
        World w = sim.World;
        UnitStore u = w.Units;
        int step = D.Units[D.FindUnit(Sorcerer)].Abilities.IndexOf(D.FindAbility("shadow_step"));
        int summon = D.Units[D.FindUnit(Sorcerer)].Abilities.IndexOf(D.FindAbility("summon_wraiths"));
        w.Techs.Set(0, D.FindTech("shadow_wraith_binding"), true);
        float range = D.Abilities[D.FindAbility("shadow_step")].Range;
        // The caster west of the plateau's west rim; the point 1 cell inside the rim, so +x offsets go deeper, -x offsets land on the rim.
        Vector2 point = At(sim, x0 + 1, 14, 0.2f, 0f);
        Vector2 casterAt = point - new Vector2(range - 0.5f, 0f);
        EntityHandle caster = Place(sim, 0, Sorcerer, casterAt);
        EntityHandle warrior = Place(sim, 0, Warrior, casterAt + new Vector2(0f, 2f));
        EntityHandle thrall = Place(sim, 0, Thrall, casterAt + new Vector2(-1.5f, -1f));
        sim.Tick();
        sim.Enqueue(Command.UseAbility(0, caster, summon, u.Position[caster.Index]));
        AbilityScenes.TickOf(sim, caster, resolved: true);
        var wraiths = SummonTests.Summoned(w).Where(h => u.TypeId[h.Index] == D.FindUnit(Wraith)).ToList();
        Assert.NotEmpty(wraiths);
        // Bring one Wraith inside the gather radius and let the cooldown of the cast not matter (another ability).
        EntityHandle wraith = wraiths[0];
        u.Position[wraith.Index] = u.Position[caster.Index] + new Vector2(-1f, 1.5f);
        sim.Tick();
        EntityHandle[] group = { warrior, thrall, wraith };
        Vector2[] before = group.Select(g => u.Position[g.Index]).ToArray();
        Vector2 from = u.Position[caster.Index];
        Assert.True(Vector2.Distance(from, point) <= range);
        sim.Enqueue(Command.UseAbility(0, caster, step, point));
        AbilityScenes.TickOf(sim, caster, resolved: true);
        Assert.True(Vector2.Distance(point, u.Position[caster.Index]) < 1e-3f, $"the caster stands at {u.Position[caster.Index]}, not {point}");
        for (int k = 0; k < group.Length; k++)
        {
            Vector2 now = u.Position[group[k].Index];
            output.WriteLine($"{D.Units[u.TypeId[group[k].Index]].Key}: {before[k]} -> {now}");
            Assert.True(u.IsAlive(group[k]));
            Assert.True(Vector2.Distance(before[k], now) > range / 2f, $"{D.Units[u.TypeId[group[k].Index]].Key} was not carried");
            Assert.True(TeleportScenes.Standable(w, now), $"{D.Units[u.TypeId[group[k].Index]].Key} stands on a blocked cell at {now}");
        }
    }

    // ---------- Summon Wraiths ----------

    /// <summary>
    /// A Shift-queued Summon Wraiths given before Wraith-binding is not queued: the Sorcerer's queue stays empty, and once the
    /// tech is in, no Wraith appears from the old order.
    /// </summary>
    [Fact]
    public void SummonWraiths_ShiftQueuedBeforeTheResearch_IsNotQueued_AndNothingComesLater()
    {
        Simulation sim = TestSim.Explored(Scene(combat: false));
        World w = sim.World;
        UnitStore u = w.Units;
        EntityHandle caster = Place(sim, 0, Sorcerer, At(sim, 10, 10));
        int index = D.Units[D.FindUnit(Sorcerer)].Abilities.IndexOf(D.FindAbility("summon_wraiths"));
        sim.Tick();
        // A long walk first, then the queued summon behind it.
        sim.Enqueue(Command.Move(0, caster, At(sim, 40, 10)));
        sim.Enqueue(Command.UseAbility(0, caster, index, At(sim, 40, 10), queued: true));
        sim.Tick();
        sim.Tick();
        Assert.Equal(0, u.QueueCount[caster.Index]);
        w.Techs.Set(0, D.FindTech("shadow_wraith_binding"), true);
        for (int t = 0; t < 400; t++) sim.Tick();
        Assert.Empty(SummonTests.Summoned(w));
    }

    // ---------- the two stealths together (QA session 2026-11-30-2120) ----------

    /// <summary>
    /// A Shadow Archer walks along a row of trees toward a far target: the move ends its stand-still stealth, but forest
    /// stealth holds every tick it is beside a tree (moving is neither an attack nor damage), and its first arrow, loosed the
    /// moment it is in range (well inside the stand-still delay), still carries the first-shot bonus ("from either stealth");
    /// its second does not.
    /// </summary>
    [Fact]
    public void AnArcherWalkingAlongAForestEdge_StaysHidden_AndItsFirstShot_CarriesTheBonusFromForestStealth()
    {
        Simulation sim = TestSim.Explored(Scene(size: 64));
        World w = sim.World;
        UnitStore u = w.Units;
        UnitDef archer = D.Units[D.FindUnit(Archer)];
        for (int x = 6; x <= 40; x++) ForestScenes.Tree(sim, x, 20);
        EntityHandle a = Place(sim, 0, Archer, At(sim, 8, 21)); // idle, not on hold: it must walk to its target
        for (int t = 0; t <= ForestDelay + 1; t++) sim.Tick();
        Assert.True(w.IsStealthed(a.Index), "the Archer beside the trees is not hidden before it walks");

        // Walk along the row of trees, checking every tick it moved beside one.
        sim.Enqueue(Command.Move(0, a, At(sim, 30, 21)));
        int lastMove = -1, besideTicks = 0, firstLanded = -1;
        Vector2 last = u.Position[a.Index];
        for (int t = 0; t < 1200; t++)
        {
            sim.Tick();
            int now = sim.TickNumber - 1;
            if (u.Position[a.Index] != last) (last, lastMove) = (u.Position[a.Index], now);
            else if (lastMove >= 0) break; // arrived: the first tick it stood
            if (lastMove == now && ForestStealthSystem.BesideTree(w, u.Position[a.Index]))
            {
                besideTicks++;
                Assert.True(w.IsStealthed(a.Index), $"the walking Archer beside the trees is seen at tick {now} ({u.Position[a.Index]})");
            }
        }
        Assert.True(w.IsStealthed(a.Index), "the Archer is not hidden where it stopped beside the trees");

        // At once (the stand-still delay has not run), a target 14 m along the row, inside its range and sight.
        EntityHandle target = Place(sim, 1, "malazan_laborer", At(sim, 37, 21));
        u.Hp[target.Index] = 1_000_000;
        u.Hold[target.Index] = true;
        sim.World.Fog.Update();
        sim.Enqueue(Command.Attack(0, a, target, false));
        var hits = new List<int>();
        for (int t = 0; t < 600 && hits.Count < 2; t++)
        {
            int before = u.Hp[target.Index];
            sim.Tick();
            if (u.Hp[target.Index] < before)
            {
                hits.Add(before - u.Hp[target.Index]);
                if (firstLanded < 0) firstLanded = sim.TickNumber - 1;
            }
        }
        output.WriteLine($"walked beside trees {besideTicks} ticks; last move {lastMove}; first arrow landed {firstLanded}; hits {string.Join(", ", hits)}");
        Assert.True(besideTicks > 40, $"the Archer walked beside the trees only {besideTicks} ticks");
        Assert.True(firstLanded - lastMove < archer.StillStealthDelayTicks,
            "the first arrow landed after the stand-still delay: the row would measure the stand-still stealth, not the forest's");
        UnitDef v = D.Units[D.FindUnit("malazan_laborer")];
        int bonus = DamageCalc.Compute(D.DamageTable, archer.Attack, 0, v.ArmorClass, v.Armor, 1f + archer.Attack.FromStealthBonus);
        int plain = DamageCalc.Compute(D.DamageTable, archer.Attack, 0, v.ArmorClass, v.Armor, 1f);
        Assert.Equal(new[] { bonus, plain }, hits);
    }

    /// <summary>
    /// Shadow-step carries a Warrior hidden beside one tree to the side of another, and a Shadow Archer hidden by standing still
    /// in the open to more open ground: the Warrior is hidden every tick after the step (the step is not an attack or damage);
    /// the Archer is seen after the step and hides again exactly its stand-still delay after it was set down.
    /// </summary>
    [Fact]
    public void ShadowStep_KeepsForestStealth_ButRestartsTheArchersStandStillDelay()
    {
        Simulation sim = TestSim.Explored(Scene(combat: false));
        World w = sim.World;
        UnitStore u = w.Units;
        float range = D.Abilities[D.FindAbility("shadow_step")].Range;
        int step = D.Units[D.FindUnit(Sorcerer)].Abilities.IndexOf(D.FindAbility("shadow_step"));
        int still = D.Units[D.FindUnit(Archer)].StillStealthDelayTicks;
        int shift = (int)MathF.Floor(range / MapConstants.CellSize);
        ForestScenes.Tree(sim, 20, 20);
        ForestScenes.Tree(sim, 20 + shift, 20);
        // Cells are 2 m: the Warrior 2 m from the caster and diagonal to tree A; the Archer 2.7 m from it, two cells clear of
        // any tree; the step's shift lands the Warrior diagonal to tree B and the Archer clear of it.
        EntityHandle caster = Place(sim, 0, Sorcerer, At(sim, 21, 22));
        EntityHandle warrior = Place(sim, 0, Warrior, At(sim, 21, 21));
        EntityHandle archer = Place(sim, 0, Archer, At(sim, 21, 22, 2.5f, 1.0f));
        foreach (EntityHandle h in new[] { caster, warrior, archer }) sim.Enqueue(Command.HoldPosition(0, h));
        for (int t = 0; t <= Math.Max(ForestDelay, still) + 2; t++) sim.Tick();
        Assert.True(w.IsStealthed(warrior.Index), "the Warrior beside the first tree is not hidden");
        Assert.True(w.IsStealthed(archer.Index), "the Archer standing still in the open is not hidden");
        Assert.False(ForestStealthSystem.BesideTree(w, u.Position[archer.Index]), "the Archer is beside a tree: the row would not test the open");

        Vector2 point = u.Position[caster.Index] + new Vector2(shift * MapConstants.CellSize, 0f);
        Vector2 archerBefore = u.Position[archer.Index];
        sim.Enqueue(Command.UseAbility(0, caster, step, point));
        int resolved = AbilityScenes.TickOf(sim, caster, resolved: true);
        Assert.True(Vector2.Distance(archerBefore, u.Position[archer.Index]) > range / 2f, "the Archer was not carried");
        Assert.True(ForestStealthSystem.BesideTree(w, u.Position[warrior.Index]), $"the Warrior landed at {u.Position[warrior.Index]}, not beside the second tree");
        Assert.False(ForestStealthSystem.BesideTree(w, u.Position[archer.Index]), "the Archer landed beside a tree");
        // The stealth passes run before the ability pass in a tick (Simulation.Tick), so the step is read one tick later.
        sim.Tick();
        Assert.False(w.IsStealthed(archer.Index), "the carried Archer is still hidden the tick after it was set down");
        Assert.True(w.IsStealthed(warrior.Index), "the carried Warrior is seen the tick after the step");
        int back = -1;
        for (int t = 0; t < still * 3 && back < 0; t++)
        {
            sim.Tick();
            Assert.True(w.IsStealthed(warrior.Index), $"the carried Warrior is seen at tick {sim.TickNumber - 1}");
            if (w.IsStealthed(archer.Index)) back = sim.TickNumber - 1;
        }
        output.WriteLine($"step resolved at {resolved}; Archer hidden again at {back}; stand-still delay {still}");
        Assert.Equal(resolved + still, back);
    }

    /// <summary>A Wraith is alive at its lifetime's last tick (second 20 minus one tick after the resolve) and gone at the next.</summary>
    [Fact]
    public void AWraith_AtSecond20_IsGoneExactlyAtItsLifetime()
    {
        Simulation sim = TestSim.Explored(Scene(combat: false));
        World w = sim.World;
        UnitStore u = w.Units;
        w.Techs.Set(0, D.FindTech("shadow_wraith_binding"), true);
        EntityHandle caster = Place(sim, 0, Sorcerer, At(sim, 20, 20));
        int index = D.Units[D.FindUnit(Sorcerer)].Abilities.IndexOf(D.FindAbility("summon_wraiths"));
        sim.Enqueue(Command.UseAbility(0, caster, index, u.Position[caster.Index]));
        int resolve = AbilityScenes.TickOf(sim, caster, resolved: true);
        var wraiths = SummonTests.Summoned(w).ToList();
        int lifetime = D.Abilities[D.FindAbility("summon_wraiths")].Effects[0].LifetimeTicks;
        Assert.Equal(20 * SimConstants.TicksPerSecond, lifetime);
        int lastAlive = -1;
        while (sim.TickNumber < resolve + lifetime + 3)
        {
            sim.Tick();
            if (wraiths.All(h => u.IsAlive(h))) lastAlive = sim.TickNumber - 1;
        }
        output.WriteLine($"resolve {resolve}, last tick all alive {lastAlive}, lifetime {lifetime}");
        Assert.Equal(resolve + lifetime - 1, lastAlive);
    }
}
