using System.Numerics;
using System.Text.Json.Nodes;
using Rts.Sim.Abilities;
using Rts.Sim.Ai;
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
/// QA (2026-11-28-2357, M8-6, tier full): attacks on the summoned slot (A), ability <c>requires</c> (B), the computer player's
/// spawn-only summon rule (C) and BUG-1936's lost shots (D), beyond the developer's rows. Test data only (rule 58: rows
/// looked up by id through <see cref="SummonedSlotScenes"/> / <see cref="TeleportScenes"/>).
/// </summary>
public class M86QaTests
{
    private readonly ITestOutputHelper _out;

    public M86QaTests(ITestOutputHelper output) => _out = output;

    // ---------------------------------------------------------------- A: loader

    private static DataLoadResult LoadWith(Action<TestDataDir> edit)
    {
        using TestDataDir dir = TestDataDir.CopyOfShipped();
        SummonedSlotScenes.AddTo(dir);
        edit(dir);
        return DataLoader.LoadAll(dir.Path);
    }

    /// <summary>A summoned unit that itself carries a summon of its own type loads, and in play a summoned Wraith casting it makes Wraiths (each a summon, free, expiring).</summary>
    [Fact]
    public void A_ASummonedUnit_CarryingASummonOfItsOwnType_Loads_AndItsSummonsAreSummoned()
    {
        GameData d = SummonedSlotScenes.DataWith(dir =>
            SummonedSlotScenes.AppendAbilities(dir, "malazan", SummonedSlotScenes.Wraith, SummonedSlotScenes.QuickWraiths));
        int wraith = SummonedSlotScenes.WraithType(d);
        Assert.Single(d.Units[wraith].Abilities);
        var sim = TestSim.Explored(new Simulation(new SimConfig(1, 2, 64, 512) { Data = d }, LocalMovementTests.Flat(48)));
        UnitStore u = sim.World.Units;
        Vector2 at = CombatScenes.At(sim, 20, 20);
        // A summoned Wraith (made by the Mage's summon resolve).
        SummonSystem.Summon(sim.World, 0, d.Abilities[d.FindAbility(SummonedSlotScenes.QuickWraiths)], at);
        sim.World.Spatial.Rebuild(u);
        List<EntityHandle> first = SummonTests.Summoned(sim.World);
        Assert.Equal(2, first.Count);
        EntityHandle caster = first[0];
        sim.Tick();
        sim.Enqueue(Command.UseAbility(0, caster, 0, u.Position[caster.Index]));
        AbilityScenes.TickOf(sim, caster, resolved: true);
        Assert.Equal(4, u.SummonedUnits);
        Assert.Equal(0, sim.World.HalfPop[0]);
        // All gone within the lifetime (3 s) plus slack.
        for (int t = 0; t < 100; t++) sim.Tick();
        Assert.Equal(0, u.SummonedUnits);
        Assert.Equal(0, u.Count);
    }

    /// <summary>A summoned row with the same id as a template unit is the duplicate-id error (one error naming the id), not a silent override.</summary>
    [Fact]
    public void A_ASummonedRow_WithATemplateUnitsId_IsTheDuplicateIdError()
    {
        DataLoadResult r = LoadWith(dir => dir.EditJson("factions/malazan/units.json", root =>
            root["units"]!.AsArray().Add(SummonedSlotScenes.WraithRow("malazan_heavy_infantry"))));
        Assert.False(r.Ok);
        Assert.Contains(r.Errors, e => e.Message.Contains("malazan_heavy_infantry", StringComparison.Ordinal));
        _out.WriteLine(string.Join("\n", r.Errors));
    }

    /// <summary>A wrong-case slot ("Summoned") is an unknown slot naming the accepted spelling; an ability <c>requires</c> naming a summoned unit is refused (a unit is no requirement).</summary>
    [Fact]
    public void A_AWrongCaseSlot_AndARequiresNamingAUnit_AreRefused()
    {
        DataLoadResult r = LoadWith(dir => dir.SetUnitField("malazan", SummonedSlotScenes.Wraith, "slot", "\"Summoned\""));
        Assert.False(r.Ok);
        Assert.Contains(r.Errors, e => e.Path.EndsWith(".slot", StringComparison.Ordinal) && e.Message.Contains("'summoned'", StringComparison.Ordinal));
        DataLoadResult r2 = LoadWith(dir => dir.EditJson("factions/malazan/abilities.json", root =>
            root["abilities"]!.AsArray().Single(a => (string)a!["id"]! == SummonedSlotScenes.QuickWraiths)!["requires"] = new JsonArray(SummonedSlotScenes.Wraith)));
        Assert.False(r2.Ok);
        DataError e2 = Assert.Single(r2.Errors);
        Assert.Equal("factions/malazan/abilities.json", e2.File);
        Assert.EndsWith(".requires[0]", e2.Path, StringComparison.Ordinal);
        _out.WriteLine(string.Join("\n", r.Errors.Concat(r2.Errors)));
    }

    // ---------------------------------------------------------------- B: requires

    private static GameData BData => SummonedSlotScenes.Data;

    private static int Heavy => BData.FindUnit(SummonedSlotScenes.HeavyKey);

    private static int ReadyTick(Simulation sim, EntityHandle unit, string key) =>
        sim.World.Units.AbilityReadyTick[unit.Index * DataLimits.MaxUnitAbilities + TeleportScenes.Slot(sim.World.Data, sim.World.Units.TypeId[unit.Index], key)];

    private static Simulation BSim() =>
        TestSim.Explored(new Simulation(new SimConfig(1, 2, 64, 512) { Data = BData }, LocalMovementTests.Flat(48)));

    /// <summary>
    /// A Shift-queued cast sent while met (behind a march), whose required building dies mid-walk: dropped when popped (no
    /// cast, no cooldown). The same with the building rebuilt before the pop: it casts.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void B_AQueuedCastBehindAMarch_TheBuildingDiesMidWalk_IsDroppedAtThePop_UnlessRebuilt(bool rebuilt)
    {
        Simulation sim = BSim();
        World w = sim.World;
        UnitStore u = w.Units;
        EntityHandle tower = TowerTests.PlaceBuilding(sim, 0, BData.FindBuilding(SummonedSlotScenes.Tower), 5, 5);
        EntityHandle caster = CombatScenes.Place(sim, 0, Heavy, CombatScenes.At(sim, 10, 20));
        sim.Tick();
        int slot = TeleportScenes.Slot(BData, Heavy, SummonedSlotScenes.LockedTower);
        var refused = new List<CommandRefusal>();
        sim.RefusedForTests = (c, why, _) => { if (c.Kind == CommandKind.UseAbility) refused.Add(why); };
        sim.Enqueue(Command.Move(0, caster, CombatScenes.At(sim, 30, 20)));
        sim.Enqueue(Command.UseAbility(0, caster, slot, CombatScenes.At(sim, 30, 20), queued: true));
        for (int t = 0; t < 5; t++) sim.Tick();
        Assert.Empty(refused);
        Assert.Equal(1, u.QueueCount[caster.Index]);
        Assert.Equal(UnitState.Moving, u.State[caster.Index]);
        Assert.True(w.Buildings.Free(tower));
        if (rebuilt) TowerTests.PlaceBuilding(sim, 0, BData.FindBuilding(SummonedSlotScenes.Tower), 5, 12);
        bool cast = false;
        int most = 0;
        for (int t = 0; t < 400; t++)
        {
            sim.Tick();
            cast |= AbilityScenes.Had(sim, caster, resolved: true);
            most = Math.Max(most, u.SummonedUnits);
        }
        Assert.Equal(rebuilt, cast);
        Assert.Equal(rebuilt ? 2 : 0, most);
        if (!rebuilt) Assert.Equal(0, ReadyTick(sim, caster, SummonedSlotScenes.LockedTower));
        Assert.Equal(0, u.QueueCount[caster.Index]);
    }

    /// <summary>A save taken between the research finishing and the cast: the loaded copy casts the same, hash-equal after every tick.</summary>
    [Fact]
    public void B_ASaveBetweenTheResearchAndTheCast_CastsTheSame()
    {
        Simulation sim = BSim();
        EntityHandle caster = CombatScenes.Place(sim, 0, Heavy, CombatScenes.At(sim, 20, 20));
        for (int t = 0; t < 3; t++) sim.Tick();
        sim.World.Techs.Set(0, BData.FindTech(SummonedSlotScenes.Tech), true);
        sim.Tick();
        Simulation loaded = SaveTestRun.Load(BData, SaveTestRun.Save(sim));
        Assert.Equal(sim.StateHash(), loaded.StateHash());
        Assert.True(loaded.World.IsAbilityUnlocked(0, BData.FindAbility(SummonedSlotScenes.LockedTech)));
        int slot = TeleportScenes.Slot(BData, Heavy, SummonedSlotScenes.LockedTech);
        foreach (Simulation s in new[] { sim, loaded }) s.Enqueue(Command.UseAbility(0, caster, slot, s.World.Units.Position[caster.Index]));
        int most = 0, mostLoaded = 0;
        for (int t = 0; t < 120; t++)
        {
            sim.Tick();
            loaded.Tick();
            Assert.True(sim.StateHash() == loaded.StateHash(), $"differ after {t}");
            most = Math.Max(most, sim.World.Units.SummonedUnits);
            mostLoaded = Math.Max(mostLoaded, loaded.World.Units.SummonedUnits);
        }
        Assert.Equal((2, 2), (most, mostLoaded));
    }

    /// <summary>An ability on a summoned unit that needs a tech: refused until the owner researches it, then cast by the Wraith.</summary>
    [Fact]
    public void B_AnAbilityOnASummonedUnit_ThatNeedsATech_IsRefusedUntilResearched()
    {
        GameData d = SummonedSlotScenes.DataWith(dir =>
            SummonedSlotScenes.AppendAbilities(dir, "malazan", SummonedSlotScenes.Wraith, SummonedSlotScenes.LockedTech));
        var sim = TestSim.Explored(new Simulation(new SimConfig(1, 2, 64, 512) { Data = d }, LocalMovementTests.Flat(48)));
        UnitStore u = sim.World.Units;
        SummonSystem.Summon(sim.World, 0, d.Abilities[d.FindAbility(SummonedSlotScenes.SummonWraiths)], CombatScenes.At(sim, 20, 20));
        sim.World.Spatial.Rebuild(u);
        EntityHandle wraith = SummonTests.Summoned(sim.World)[0];
        sim.Tick();
        var refused = new List<CommandRefusal>();
        sim.RefusedForTests = (c, why, _) => { if (c.Kind == CommandKind.UseAbility) refused.Add(why); };
        sim.Enqueue(Command.UseAbility(0, wraith, 0, u.Position[wraith.Index]));
        for (int t = 0; t < 20; t++) sim.Tick();
        Assert.Equal(new[] { CommandRefusal.AbilityUnavailable }, refused);
        Assert.Equal(3, u.SummonedUnits);
        sim.World.Techs.Set(0, d.FindTech(SummonedSlotScenes.Tech), true);
        sim.Enqueue(Command.UseAbility(0, wraith, 0, u.Position[wraith.Index]));
        AbilityScenes.TickOf(sim, wraith, resolved: true);
        Assert.Equal(5, u.SummonedUnits);
        Assert.Single(refused);
    }

    /// <summary>The view's read is read-only: asking it every tick for every player and ability leaves the state hash as a twin that never asks.</summary>
    [Fact]
    public void B_TheViewRead_ChangesNoState()
    {
        Simulation a = BSim(), b = BSim();
        foreach (Simulation s in new[] { a, b })
        {
            CombatScenes.Place(s, 0, Heavy, CombatScenes.At(s, 20, 20));
            TowerTests.PlaceBuilding(s, 0, BData.FindBuilding(SummonedSlotScenes.Tower), 5, 5);
        }
        for (int t = 0; t < 50; t++)
        {
            for (int p = -1; p <= 2; p++)
                for (int id = -1; id <= BData.Abilities.Length; id++)
                    a.World.IsAbilityUnlocked(p, id);
            a.Tick();
            b.Tick();
            Assert.Equal(b.StateHash(), a.StateHash());
        }
    }

    // ---------------------------------------------------------------- C: the computer player's summon

    private static GameData COpen => SummonCastAiTests.Open;

    private static int CastsOver(Simulation sim, int ticks, Action<Simulation>? each = null)
    {
        int casts = 0;
        sim.AiOf(0)!.SentForTests = c => { if (c.Kind == CommandKind.UseAbility) casts++; };
        for (int t = 0; t < ticks; t++)
        {
            sim.Tick();
            each?.Invoke(sim);
        }
        return casts;
    }

    /// <summary>The reach exactly on the caster's sight (two enemies exactly 16 m away on the axes, revealed) counts; 1 cm beyond does not.</summary>
    [Theory]
    [InlineData(AiDifficulty.Easy)]
    [InlineData(AiDifficulty.Normal)]
    [InlineData(AiDifficulty.Hard)]
    public void C_EnemiesExactlyOnTheSight_Count(AiDifficulty difficulty)
    {
        float sight = COpen.Units[COpen.FindUnit(SummonedSlotScenes.MageKey)].Sight;
        Simulation on = SummonCastAiTests.Staged(COpen, difficulty, new[] { new Vector2(sight, 0f), new Vector2(0f, sight) });
        Simulation off = SummonCastAiTests.Staged(COpen, difficulty, new[] { new Vector2(sight + 0.01f, 0f), new Vector2(0f, sight + 0.01f) });
        // The offsets are exact in float at these magnitudes only if the rally is; check the distance as stored.
        int mage = COpen.FindUnit(SummonedSlotScenes.MageKey);
        UnitStore u = on.World.Units;
        int m = Enumerable.Range(0, u.Capacity).Single(i => u.Alive[i] && u.TypeId[i] == mage);
        for (int i = 0; i < u.Capacity; i++)
            if (u.Alive[i] && u.Owner[i] == 1) _out.WriteLine($"{difficulty}: enemy at {Vector2.Distance(u.Position[i], u.Position[m]):R} m (sight {sight})");
        Assert.True(CastsOver(on, 600) > 0, "never cast with two enemies exactly on its sight");
        Assert.Equal(0, CastsOver(off, 600));
    }

    /// <summary>A small mesa (level 1) right of <paramref name="rally"/>'s cell: cells x in [rx+3, rx+7], y in [ry-3, ry+3].</summary>
    private static Heightmap Mesa(int rx, int ry)
    {
        int n = AiScenes.FlatSize;
        var levels = new byte[n * n];
        var elevations = new float[n * n];
        for (int y = ry - 3; y <= ry + 3; y++)
            for (int x = rx + 3; x <= rx + 7; x++)
            {
                levels[y * n + x] = 1;
                elevations[y * n + x] = MapConstants.LevelHeight;
            }
        return new Heightmap(n, n, levels, elevations);
    }

    /// <summary>
    /// Fog (high ground): two enemies on a mesa 8-10 m from the Mage, inside its 16 m sight but up a cliff, are unseen: no
    /// cast. With an ally's unit standing beside them on the mesa (shared vision, M6-S5) the seat sees them, and casts.
    /// </summary>
    [Theory]
    [InlineData(AiDifficulty.Easy, false)]
    [InlineData(AiDifficulty.Normal, false)]
    [InlineData(AiDifficulty.Hard, false)]
    [InlineData(AiDifficulty.Normal, true)]
    public void C_EnemiesInsideTheSight_UpACliff_AreUnseen_AndNoCast_UnlessAnAllySeesThem(AiDifficulty difficulty, bool allyEyes)
    {
        GameData d = COpen;
        PlayerSeat[] seats =
        {
            new(d.FindFaction("malazan"), SeatController.Ai, difficulty, 1),
            new(d.FindFaction("whirlwind"), SeatController.Human, difficulty, 2),
            new(d.FindFaction("malazan"), SeatController.Human, difficulty, 1),
        };
        // The rally on a flat map (the probe), then the same seats on a map with a mesa beside it.
        Simulation probe = AiScenes.Flat(seats, d, workers: 0);
        BuildMaps.SetTotals(probe, 0, 0, 0);
        do probe.Tick(); while ((probe.TickNumber - 1) % probe.AiOf(0)!.ThinkTicks != 0);
        Vector2 rally = probe.AiOf(0)!.Board.Rally;
        Assert.True(probe.World.NavGrid.WorldToCell(rally, out int rx, out int ry));

        Simulation sim = AiScenes.Flat(seats, d, workers: 0, map: Mesa(rx, ry));
        BuildMaps.SetTotals(sim, 0, 0, 0);
        AiPlayer ai = sim.AiOf(0)!;
        do sim.Tick(); while ((sim.TickNumber - 1) % ai.ThinkTicks != 0);
        Assert.Equal(rally, ai.Board.Rally);
        World w = sim.World;
        Assert.Equal(0, w.NavGrid.LevelAt(rx, ry));
        CombatScenes.Place(sim, 0, d.FindUnit(SummonedSlotScenes.MageKey), rally);
        int raider = d.FindUnit("whirlwind_raider");
        EntityHandle e1 = CombatScenes.Place(sim, 1, raider, w.NavGrid.CellCenter(rx + 4, ry));
        EntityHandle e2 = CombatScenes.Place(sim, 1, raider, w.NavGrid.CellCenter(rx + 5, ry));
        Assert.Equal(1, w.NavGrid.LevelAt(rx + 4, ry));
        Assert.True(Vector2.Distance(w.Units.Position[e2.Index], rally) < 16f - 2f);
        if (allyEyes)
        {
            EntityHandle eyes = CombatScenes.Place(sim, 2, d.FindUnit("malazan_laborer"), w.NavGrid.CellCenter(rx + 6, ry + 1));
            w.Units.Hold[eyes.Index] = true;
        }
        bool seen = false, unseen = false;
        int casts = CastsOver(sim, 600, s =>
        {
            bool now = s.World.Fog.CanSeeUnit(0, e1.Index) && s.World.Fog.CanSeeUnit(0, e2.Index);
            seen |= now;
            unseen |= !now;
        });
        _out.WriteLine($"{difficulty} ally {allyEyes}: casts {casts}, seen ever {seen}, unseen ever {unseen}");
        if (allyEyes)
        {
            Assert.True(seen, "precondition: the ally's sight shows the enemies to the seat");
            Assert.True(casts > 0, "the seat sees two enemies (through its ally) inside its Mage's sight and never casts");
        }
        else
        {
            Assert.False(seen, "precondition: the enemies up the cliff are unseen");
            Assert.Equal(0, casts);
        }
    }

    /// <summary>
    /// The tries rule: a summon sent and then cancelled every time (a Stop after the cast starts, so it never lands and the
    /// ready tick never moves) is re-sent at most <see cref="AbilityManager.MaxTries"/> times while the caster stands there.
    /// </summary>
    [Fact]
    public void C_ASummonThatNeverLands_IsSentAtMostMaxTries()
    {
        GameData d = COpen;
        float sight = d.Units[d.FindUnit(SummonedSlotScenes.MageKey)].Sight;
        Simulation sim = SummonCastAiTests.Staged(d, AiDifficulty.Normal, new[] { new Vector2(sight - 4f, -0.5f), new Vector2(sight - 4f, 0.5f) });
        UnitStore u = sim.World.Units;
        int mageType = d.FindUnit(SummonedSlotScenes.MageKey);
        int mage = Enumerable.Range(0, u.Capacity).Single(i => u.Alive[i] && u.TypeId[i] == mageType && u.Owner[i] == 0);
        var h = new EntityHandle(mage, u.Generation[mage]);
        int stops = 0;
        int casts = CastsOver(sim, 2400, s =>
        {
            if (s.World.Units.CastAbility[mage] >= 0)
            {
                s.Enqueue(Command.Stop(0, h));
                stops++;
            }
        });
        _out.WriteLine($"sends {casts}, stops {stops}, summoned {u.SummonedUnits}, ready {u.AbilityReadyTick[mage * DataLimits.MaxUnitAbilities]}");
        Assert.True(casts >= 1);
        Assert.Equal(0, u.SummonedUnits);
        Assert.True(casts <= AbilityManager.MaxTries, $"re-sent {casts} times (MaxTries {AbilityManager.MaxTries})");
    }

    /// <summary>
    /// 50 Mage casters of a Hard seat at a full unit store (filled with revealed enemies round them): no exception, the store
    /// never over capacity, every summon resolves (spawning what fits: nothing), and no caster is sent the summon more than
    /// once per cooldown plus the tries.
    /// </summary>
    [Fact]
    public void C_FiftyCasters_AtAFullUnitStore()
    {
        GameData d = COpen;
        Simulation sim = SummonCastAiTests.Staged(d, AiDifficulty.Hard, new[] { new Vector2(6f, 0f), new Vector2(0f, 6f) });
        World w = sim.World;
        UnitStore u = w.Units;
        Vector2 rally = sim.AiOf(0)!.Board.Rally;
        int mageType = d.FindUnit(SummonedSlotScenes.MageKey), raider = d.FindUnit("whirlwind_raider");
        for (int k = 0; k < 49; k++)
            CombatScenes.Place(sim, 0, mageType, ClampIn(w, rally + new Vector2((k % 7) * 1.2f - 4f, (k / 7) * 1.2f - 4f)));
        var rng = new Determinism.SimRng(86, 1);
        while (u.FreeCount > 0)
        {
            Vector2 at = ClampIn(w, rally + new Vector2(rng.NextInt(-1200, 1201) / 100f, rng.NextInt(-1200, 1201) / 100f));
            CombatScenes.Spot(sim, 0, CombatScenes.Place(sim, 1, raider, at));
        }
        Assert.Equal(u.Capacity, u.Count);
        var sentTo = new Dictionary<int, int>();
        sim.AiOf(0)!.SentForTests = c =>
        {
            if (c.Kind != CommandKind.UseAbility) return;
            sentTo[c.Unit.Index] = sentTo.GetValueOrDefault(c.Unit.Index) + 1;
        };
        int resolves = 0;
        for (int t = 0; t < 900; t++)
        {
            sim.Tick();
            Assert.True(u.Count <= u.Capacity);
            foreach (AbilityEvent e in w.AbilityEvents) if (e.Resolved && !e.Dropped && e.Owner == 0) resolves++;
        }
        int cooldown = d.Abilities[d.FindAbility(SummonedSlotScenes.SummonWraiths)].CooldownTicks;
        _out.WriteLine($"casters sent to {sentTo.Count}, sends {sentTo.Values.Sum()}, max per caster {sentTo.Values.DefaultIfEmpty(0).Max()}, resolves {resolves}, summoned {u.SummonedUnits}, cooldown {cooldown}");
        Assert.True(sentTo.Count >= 40, $"only {sentTo.Count} of 50 casters were sent the summon");
        Assert.True(resolves >= 40);
        Assert.All(sentTo.Values, n => Assert.True(n <= AbilityManager.MaxTries, $"a caster was sent the summon {n} times inside one cooldown"));
    }

    private static Vector2 ClampIn(World w, Vector2 p)
    {
        float edge = w.NavGrid.Width * MapConstants.CellSize - 1f;
        return Vector2.Clamp(p, new Vector2(1f, 1f), new Vector2(edge, edge));
    }

    // ---------------------------------------------------------------- D: BUG-1936

    private static GameData DData => TeleportScenes.Data;

    private sealed record Scene(Simulation Sim, Vector2 C, EntityHandle Mage, EntityHandle Victim, EntityHandle Bow);

    private static Scene Make(int projectiles = 0)
    {
        var config = new SimConfig(1, 2, 128, 8 * 128 + 32) { Data = DData, Combat = true, ProjectileCapacity = projectiles };
        Simulation sim = TestSim.Explored(new Simulation(config, LocalMovementTests.Flat(64)));
        UnitStore u = sim.World.Units;
        Vector2 c = CombatScenes.At(sim, 16, 16);
        EntityHandle mage = CombatScenes.Place(sim, 0, TeleportScenes.Mage(DData), c);
        EntityHandle victim = CombatScenes.Place(sim, 0, TeleportScenes.Infantry(DData), c + new Vector2(1.5f, 0f));
        EntityHandle bow = CombatScenes.Place(sim, 1, DData.FindUnit("malazan_crossbowman"), c + new Vector2(0f, 60f));
        foreach (EntityHandle h in new[] { mage, victim, bow }) u.Hold[h.Index] = true;
        sim.World.Spatial.Rebuild(u);
        return new Scene(sim, c, mage, victim, bow);
    }

    private static int Shoot(Simulation sim, EntityHandle attacker, EntityHandle victim, int ticks)
    {
        ProjectileStore p = sim.World.Projectiles;
        ProjectileDef pd = DData.Projectiles[DData.FindProjectile("bolt")];
        Vector2 to = sim.World.Units.Position[victim.Index];
        Vector2 from = to + new Vector2(0f, -(pd.SpeedPerTick * ticks - 0.5f * pd.SpeedPerTick));
        int k = 0;
        while (p.Alive[k]) k++;
        Assert.True(p.TrySpawn(from, to, pd.SpeedPerTick, pd.Id, 1, sim.World.Units.TypeId[attacker.Index], attacker, victim, false, 0, false));
        Assert.Equal(ticks, p.TicksLeft[k]);
        return k;
    }

    private static AbilityDef Step => DData.Abilities[DData.FindAbility(TeleportScenes.Step)];

    private static void AssertMissesAt(Simulation sim, int k, Vector2 aimed, EntityHandle[] untouched)
    {
        UnitStore u = sim.World.Units;
        int[] hp = untouched.Select(h => u.IsAlive(h) ? u.Hp[h.Index] : -1).ToArray();
        ProjectileStore p = sim.World.Projectiles;
        for (int t = 0; t < 100 && p.Alive[k]; t++)
        {
            sim.Tick();
            if (p.Alive[k]) Assert.Equal(aimed, p.Target[k]);
            else Assert.Contains(sim.World.Impacts.ToArray(), im => im.Position == aimed && !im.Hit);
        }
        Assert.False(p.Alive[k]);
        for (int i = 0; i < untouched.Length; i++)
            if (hp[i] >= 0) Assert.Equal(hp[i], u.Hp[untouched[i].Index]);
    }

    /// <summary>A bolt with 1 tick left at a carried unit lands next tick at its aim point and misses.</summary>
    [Fact]
    public void D_ABoltWithOneTickLeft_AtACarriedUnit_Misses()
    {
        Scene s = Make();
        World w = s.Sim.World;
        int k = Shoot(s.Sim, s.Bow, s.Victim, 1);
        Vector2 aimed = w.Projectiles.Target[k];
        TeleportSystem.Teleport(w, s.Mage.Index, Step, s.C + new Vector2(-10f, 0f));
        Assert.False(w.Units.IsAlive(w.Projectiles.Victim[k]));
        AssertMissesAt(s.Sim, k, aimed, new[] { s.Victim });
    }

    /// <summary>500 bolts in flight at one carried unit (1-20 ticks left): every one loses it, none strikes, the unit's HP is untouched.</summary>
    [Fact]
    public void D_FiveHundredBolts_AtOneCarriedUnit_AllMiss()
    {
        Scene s = Make(projectiles: 600);
        World w = s.Sim.World;
        UnitStore u = w.Units;
        var slots = new List<int>();
        for (int n = 0; n < 500; n++) slots.Add(Shoot(s.Sim, s.Bow, s.Victim, 1 + n % 20));
        int hp = u.Hp[s.Victim.Index];
        TeleportSystem.Teleport(w, s.Mage.Index, Step, s.C + new Vector2(-10f, 0f));
        Assert.All(slots, k => Assert.Equal(new EntityHandle(s.Victim.Index, ProjectileSystem.LostVictimGeneration), w.Projectiles.Victim[k]));
        int hits = 0, misses = 0;
        for (int t = 0; t < 25; t++)
        {
            s.Sim.Tick();
            foreach (ProjectileImpact im in w.Impacts) { if (im.Hit) hits++; else misses++; }
        }
        Assert.Equal((0, 500), (hits, misses));
        Assert.Equal(hp, u.Hp[s.Victim.Index]);
        Assert.Equal(0, w.Projectiles.Count);
    }

    /// <summary>Carried twice in two ticks: a bolt fired before the first carry and one fired between the carries both miss.</summary>
    [Fact]
    public void D_AUnitCarriedTwiceInTwoTicks_LosesBothShots()
    {
        Scene s = Make();
        World w = s.Sim.World;
        UnitStore u = w.Units;
        int first = Shoot(s.Sim, s.Bow, s.Victim, 12);
        Vector2 aimedFirst = w.Projectiles.Target[first];
        int hp = u.Hp[s.Victim.Index];
        TeleportSystem.Teleport(w, s.Mage.Index, Step, s.C + new Vector2(-10f, 0f));
        int second = Shoot(s.Sim, s.Bow, s.Victim, 10);
        Vector2 aimedSecond = w.Projectiles.Target[second];
        Assert.True(u.IsAlive(w.Projectiles.Victim[second]));
        s.Sim.Tick();
        TeleportSystem.Teleport(w, s.Mage.Index, Step, s.C + new Vector2(-10f, 10f));
        Assert.False(u.IsAlive(w.Projectiles.Victim[first]));
        Assert.False(u.IsAlive(w.Projectiles.Victim[second]));
        Assert.Equal(ProjectileSystem.LostVictimGeneration, w.Projectiles.Victim[first].Generation);
        int hits = 0;
        for (int t = 0; t < 20; t++)
        {
            s.Sim.Tick();
            if (w.Projectiles.Alive[first]) Assert.Equal(aimedFirst, w.Projectiles.Target[first]);
            if (w.Projectiles.Alive[second]) Assert.Equal(aimedSecond, w.Projectiles.Target[second]);
            foreach (ProjectileImpact im in w.Impacts) if (im.Hit) hits++;
        }
        Assert.Equal(0, hits);
        Assert.Equal(hp, u.Hp[s.Victim.Index]);
    }

    /// <summary>
    /// The victim dies after the carry and its slot is taken by a new unit standing exactly on the shot's aim point before it
    /// lands: the shot still misses (the new unit's generation is never the lost marker) and the newcomer takes nothing.
    /// </summary>
    [Fact]
    public void D_TheVictimDiesAfterTheCarry_AndItsSlotIsReusedOnTheAimPoint_StillAMiss()
    {
        Scene s = Make();
        World w = s.Sim.World;
        UnitStore u = w.Units;
        int k = Shoot(s.Sim, s.Bow, s.Victim, 10);
        Vector2 aimed = w.Projectiles.Target[k];
        TeleportSystem.Teleport(w, s.Mage.Index, Step, s.C + new Vector2(-10f, 0f));
        s.Sim.Tick();
        u.Free(s.Victim);
        EntityHandle newcomer = CombatScenes.Place(s.Sim, 0, TeleportScenes.Infantry(DData), aimed);
        Assert.Equal(s.Victim.Index, newcomer.Index); // the freed slot is reused
        u.Hold[newcomer.Index] = true;
        w.Spatial.Rebuild(u);
        AssertMissesAt(s.Sim, k, aimed, new[] { newcomer });
    }

    /// <summary>A shot whose victim died before the teleport, its slot reused by a unit the teleport carries: the shot's (dead) handle is left as it was and it misses.</summary>
    [Fact]
    public void D_AShotAtAUnitDeadBeforeTheTeleport_WhoseSlotACarriedUnitTook_IsLeftAlone()
    {
        Scene s = Make();
        World w = s.Sim.World;
        UnitStore u = w.Units;
        int k = Shoot(s.Sim, s.Bow, s.Victim, 10);
        EntityHandle old = w.Projectiles.Victim[k];
        Vector2 aimed = w.Projectiles.Target[k];
        u.Free(s.Victim);
        EntityHandle newcomer = CombatScenes.Place(s.Sim, 0, TeleportScenes.Infantry(DData), s.C + new Vector2(1.5f, 0f));
        Assert.Equal(old.Index, newcomer.Index);
        w.Spatial.Rebuild(u);
        TeleportSystem.Teleport(w, s.Mage.Index, Step, s.C + new Vector2(-10f, 0f));
        Assert.NotEqual(s.C + new Vector2(1.5f, 0f), u.Position[newcomer.Index]); // carried
        Assert.Equal(old, w.Projectiles.Victim[k]);
        AssertMissesAt(s.Sim, k, aimed, new[] { newcomer });
    }

    /// <summary>
    /// Through real ticks: a Crossbowman of player 1 shoots the Heavy Infantry while the Mage casts the teleport, the cast
    /// delayed 0-79 ticks so the bow fires on the very tick of the resolve at least once. On a resolve tick, a shot already in
    /// flight at the Infantry has lost it; a shot fired that tick (phase 10, after the phase-6 resolve) keeps its live victim.
    /// </summary>
    [Fact]
    public void D_AShotFiredOnTheVeryTickOfTheTeleport_KeepsItsVictim()
    {
        int firedOnResolve = 0, lostOnResolve = 0, totalShots = 0;
        for (int delay = 0; delay < 80; delay++)
        {
            Scene s = Make();
            World w = s.Sim.World;
            UnitStore u = w.Units;
            ProjectileStore p = w.Projectiles;
            u.Hold[s.Bow.Index] = false;
            u.Position[s.Bow.Index] = u.PrevPosition[s.Bow.Index] = s.C + new Vector2(1.5f, 12f);
            w.Spatial.Rebuild(u);
            int slot = TeleportScenes.Slot(DData, TeleportScenes.Mage(DData), TeleportScenes.Step);
            for (int t = 0; t < delay; t++) s.Sim.Tick();
            s.Sim.Enqueue(Command.UseAbility(0, s.Mage, slot, s.C + new Vector2(-6f, 0f)));
            for (int t = 0; t < 200; t++)
            {
                bool[] aliveBefore = p.Alive.ToArray();
                EntityHandle[] victimBefore = p.Victim.ToArray();
                s.Sim.Tick();
                for (int k = 0; k < p.Capacity; k++) if (p.Alive[k] && !aliveBefore[k]) totalShots++;
                if (!AbilityScenes.Had(s.Sim, s.Mage, resolved: true)) continue;
                for (int k = 0; k < p.Capacity; k++)
                {
                    if (!p.Alive[k] || (p.Victim[k].Index != s.Victim.Index && p.Victim[k].Index != s.Mage.Index) || p.VictimIsBuilding[k]) continue;
                    if (aliveBefore[k] && victimBefore[k] == p.Victim[k] && victimBefore[k].Generation != ProjectileSystem.LostVictimGeneration)
                        Assert.Fail($"delay {delay}: a shot in flight before the resolve kept its victim");
                    if (aliveBefore[k] && victimBefore[k] != p.Victim[k]) lostOnResolve++;
                    if (!aliveBefore[k])
                    {
                        Assert.True(u.IsAlive(p.Victim[k]), $"delay {delay}: a shot fired on the resolve tick lost its victim");
                        firedOnResolve++;
                    }
                }
                break;
            }
        }
        _out.WriteLine($"shots fired on a resolve tick: {firedOnResolve}; shots lost on a resolve tick: {lostOnResolve}; shots fired before the resolves {totalShots}");
        Assert.True(firedOnResolve > 0, "no delay put a shot's firing on the resolve tick");
        Assert.True(lostOnResolve > 0, "no delay had a shot in flight at the resolve");
    }

    /// <summary>
    /// The view's read of a lost shot: <see cref="ShotEnds.VictimUnitType"/> is -1 from the carry on (the generation-0 marker),
    /// while a shot whose victim died in flight still reads the corpse's type. So the view does see a difference between a
    /// lost shot and a dead-target shot (BUG-1971); the sim rule itself is the same.
    /// </summary>
    [Fact]
    public void D_TheViewsVictimType_OfALostShot_IsNone_UnlikeADeadTargetsShot()
    {
        Scene s = Make();
        World w = s.Sim.World;
        UnitStore u = w.Units;
        int lost = Shoot(s.Sim, s.Bow, s.Victim, 10);
        int dead = Shoot(s.Sim, s.Bow, s.Mage, 10);
        int infantry = TeleportScenes.Infantry(DData);
        Assert.Equal(infantry, ShotEnds.Of(w.Projectiles, lost).VictimUnitType(u.Alive, u.Generation, u.TypeId));
        TeleportSystem.Teleport(w, s.Mage.Index, DData.Abilities[DData.FindAbility(TeleportScenes.Step)], s.C + new Vector2(-10f, 0f));
        // The Mage was carried too; take a fresh dead-target shot at the Bow instead and kill the Bow.
        int deadShot = Shoot(s.Sim, s.Mage, s.Bow, 10);
        int bowType = u.TypeId[s.Bow.Index];
        u.Free(s.Bow);
        Assert.Equal(-1, ShotEnds.Of(w.Projectiles, lost).VictimUnitType(u.Alive, u.Generation, u.TypeId));
        Assert.Equal(bowType, ShotEnds.Of(w.Projectiles, deadShot).VictimUnitType(u.Alive, u.Generation, u.TypeId));
        _ = dead;
    }
}
