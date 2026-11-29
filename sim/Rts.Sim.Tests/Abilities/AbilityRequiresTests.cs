using System.Numerics;
using Rts.Sim.Abilities;
using Rts.Sim.Commands;
using Rts.Sim.Data;
using Rts.Sim.Entities;
using static Rts.Sim.Tests.AbilityScenes;
using static Rts.Sim.Tests.CombatScenes;
using static Rts.Sim.Tests.SummonedSlotScenes;

namespace Rts.Sim.Tests;

/// <summary>
/// M8-6 criterion 3 (Request 56 G7, docs/01 2026-11-28 (f) (1)): an ability's <c>requires</c> is a start rule read through
/// <see cref="AbilitySystem.CanUse"/>. While unmet a <c>UseAbility</c> command and a Shift-queued one are refused (as any
/// refused cast), nothing starts, and the ability's ready tick does not move; once the tech is researched, or the building
/// finished, the same command casts; a cast started before its required building died finishes. Per player: one player's
/// research unlocks only its own casters. The view's read, <see cref="World.IsAbilityUnlocked"/>, says the same.
/// On <see cref="SummonedSlotScenes"/>' test data: the Heavy Infantry's <c>zz_test_locked_wraiths</c> (needs
/// <c>moranth_supply</c>) and <c>zz_test_tower_wraiths</c> (needs a finished <c>malazan_cadre_tower</c>).
/// </summary>
public class AbilityRequiresTests
{
    private static GameData D => SummonedSlotScenes.Data;

    private static Simulation Sim(int units = 64) =>
        TestSim.Explored(new Simulation(new SimConfig(1, 2, units, 512) { Data = D, Combat = false }, LocalMovementTests.Flat(48)));

    private static int Heavy => D.FindUnit(HeavyKey);

    private static int SlotOf(string key) => TeleportScenes.Slot(D, Heavy, key);

    private static int ReadyTick(Simulation sim, EntityHandle unit, string key) =>
        sim.World.Units.AbilityReadyTick[unit.Index * DataLimits.MaxUnitAbilities + SlotOf(key)];

    private static List<CommandRefusal> Refusals(Simulation sim)
    {
        var list = new List<CommandRefusal>();
        sim.RefusedForTests = (c, why, _) =>
        {
            if (c.Kind == CommandKind.UseAbility) list.Add(why);
        };
        return list;
    }

    [Fact]
    public void Unmet_ACommandAndAQueuedCast_DoNothing_AndTheReadyTickDoesNotMove_ThenTheTechUnlocksIt()
    {
        Simulation sim = Sim();
        World w = sim.World;
        UnitStore u = w.Units;
        Vector2 p = At(sim, 20, 20);
        EntityHandle caster = Place(sim, 0, Heavy, p);
        sim.Tick();
        List<CommandRefusal> refused = Refusals(sim);
        int ability = D.FindAbility(LockedTech);
        Assert.False(w.IsAbilityUnlocked(0, ability));
        sim.Enqueue(Command.UseAbility(0, caster, SlotOf(LockedTech), p));
        sim.Enqueue(Command.UseAbility(0, caster, SlotOf(LockedTech), p, queued: true));
        for (int t = 0; t < 40; t++)
        {
            sim.Tick();
            Assert.False(Had(sim, caster, resolved: false));
            Assert.Equal(-1, u.CastAbility[caster.Index]);
            Assert.Equal(0, u.QueueCount[caster.Index]);
            Assert.Equal(0, ReadyTick(sim, caster, LockedTech));
        }
        Assert.Equal(new[] { CommandRefusal.AbilityUnavailable, CommandRefusal.AbilityUnavailable }, refused);
        Assert.Equal(0, u.SummonedUnits);

        w.Techs.Set(0, D.FindTech(Tech), true);
        Assert.True(w.IsAbilityUnlocked(0, ability));
        sim.Enqueue(Command.UseAbility(0, caster, SlotOf(LockedTech), p));
        int resolve = TickOf(sim, caster, resolved: true);
        Assert.Equal(2, u.SummonedUnits);
        Assert.Equal(resolve + D.Abilities[ability].CooldownTicks, ReadyTick(sim, caster, LockedTech));
        Assert.Equal(2, refused.Count);
    }

    /// <summary>A Shift-queued cast behind a march, sent while unmet, is refused at once (never queued), so it does not cast when the tech lands mid-walk.</summary>
    [Fact]
    public void AQueuedCastBehindAMarch_SentWhileUnmet_IsNeverQueued()
    {
        Simulation sim = Sim();
        World w = sim.World;
        UnitStore u = w.Units;
        EntityHandle caster = Place(sim, 0, Heavy, At(sim, 10, 20));
        sim.Tick();
        List<CommandRefusal> refused = Refusals(sim);
        sim.Enqueue(Command.Move(0, caster, At(sim, 30, 20)));
        sim.Enqueue(Command.UseAbility(0, caster, SlotOf(LockedTech), At(sim, 30, 20), queued: true));
        for (int t = 0; t < 3; t++) sim.Tick();
        Assert.Equal(new[] { CommandRefusal.AbilityUnavailable }, refused);
        Assert.Equal(0, u.QueueCount[caster.Index]);
        Assert.Equal(UnitState.Moving, u.State[caster.Index]);
        for (int t = 0; t < 10; t++) sim.Tick();
        w.Techs.Set(0, D.FindTech(Tech), true); // mid-walk
        for (int t = 0; t < 400; t++)
        {
            sim.Tick();
            Assert.False(Had(sim, caster, resolved: false));
        }
        Assert.Equal(0, u.SummonedUnits);
        Assert.Equal(0, ReadyTick(sim, caster, LockedTech));
    }

    [Fact]
    public void ABuildingRequirement_ASiteDoesNotCount_AFinishedOneDoes()
    {
        Simulation sim = Sim();
        World w = sim.World;
        UnitStore u = w.Units;
        Vector2 p = At(sim, 20, 20);
        EntityHandle caster = Place(sim, 0, Heavy, p);
        EntityHandle site = TowerTests.PlaceBuilding(sim, 0, D.FindBuilding(Tower), 5, 5, site: true);
        sim.Tick();
        List<CommandRefusal> refused = Refusals(sim);
        int ability = D.FindAbility(LockedTower);
        sim.Enqueue(Command.UseAbility(0, caster, SlotOf(LockedTower), p));
        for (int t = 0; t < 30; t++) sim.Tick();
        Assert.Single(refused);
        Assert.False(w.IsAbilityUnlocked(0, ability));
        Assert.Equal(0, ReadyTick(sim, caster, LockedTower));

        w.Buildings.SetWork(site.Index, w.Buildings.WorkNeeded(D.FindBuilding(Tower)));
        Assert.True(w.IsAbilityUnlocked(0, ability));
        Assert.False(w.IsAbilityUnlocked(1, ability)); // the other player has none
        sim.Enqueue(Command.UseAbility(0, caster, SlotOf(LockedTower), p));
        TickOf(sim, caster, resolved: true);
        Assert.Equal(2, u.SummonedUnits);
        Assert.Single(refused);
    }

    /// <summary>A start rule only: a cast under way when its required building dies finishes (and its cooldown starts); the next one is refused.</summary>
    [Fact]
    public void ACastStartedBeforeTheRequiredBuildingDied_Finishes()
    {
        Simulation sim = Sim();
        World w = sim.World;
        UnitStore u = w.Units;
        Vector2 p = At(sim, 20, 20);
        EntityHandle caster = Place(sim, 0, Heavy, p);
        EntityHandle tower = TowerTests.PlaceBuilding(sim, 0, D.FindBuilding(Tower), 5, 5);
        sim.Tick();
        sim.Enqueue(Command.UseAbility(0, caster, SlotOf(LockedTower), p));
        int start = TickOf(sim, caster, resolved: false);
        Assert.True(w.Buildings.Free(tower));
        Assert.False(w.IsAbilityUnlocked(0, D.FindAbility(LockedTower)));
        int resolve = TickOf(sim, caster, resolved: true);
        Assert.Equal(start + D.Abilities[D.FindAbility(LockedTower)].CastTicks - 1, resolve);
        Assert.Equal(2, u.SummonedUnits);
        Assert.Equal(resolve + D.Abilities[D.FindAbility(LockedTower)].CooldownTicks, ReadyTick(sim, caster, LockedTower));
        // Off cooldown, the next cast is refused: the building is gone.
        List<CommandRefusal> refused = Refusals(sim);
        while (sim.TickNumber <= ReadyTick(sim, caster, LockedTower)) sim.Tick();
        sim.Enqueue(Command.UseAbility(0, caster, SlotOf(LockedTower), p));
        for (int t = 0; t < 5; t++) sim.Tick();
        Assert.Equal(new[] { CommandRefusal.AbilityUnavailable }, refused);
        Assert.Equal(-1, u.CastAbility[caster.Index]);
    }

    /// <summary>A required building destroyed and rebuilt: locked while it is gone, unlocked again once a new one is finished.</summary>
    [Fact]
    public void ARequiredBuilding_DestroyedAndRebuilt_LocksAndUnlocksAgain()
    {
        Simulation sim = Sim();
        World w = sim.World;
        int ability = D.FindAbility(LockedTower);
        EntityHandle tower = TowerTests.PlaceBuilding(sim, 0, D.FindBuilding(Tower), 5, 5);
        Place(sim, 0, Heavy, At(sim, 20, 20));
        Assert.True(w.IsAbilityUnlocked(0, ability));
        Assert.True(w.Buildings.Free(tower));
        Assert.False(w.IsAbilityUnlocked(0, ability));
        TowerTests.PlaceBuilding(sim, 0, D.FindBuilding(Tower), 12, 5);
        Assert.True(w.IsAbilityUnlocked(0, ability));
    }

    /// <summary>Two casters of two players, one unlocked: only that one casts.</summary>
    [Fact]
    public void TwoPlayers_OnlyTheOneWhoResearchedIt_Casts()
    {
        Simulation sim = Sim();
        World w = sim.World;
        UnitStore u = w.Units;
        EntityHandle mine = Place(sim, 0, Heavy, At(sim, 10, 20));
        EntityHandle theirs = Place(sim, 1, Heavy, At(sim, 35, 20));
        sim.Tick();
        w.Techs.Set(0, D.FindTech(Tech), true);
        List<CommandRefusal> refused = Refusals(sim);
        sim.Enqueue(Command.UseAbility(0, mine, SlotOf(LockedTech), At(sim, 10, 20)));
        sim.Enqueue(Command.UseAbility(1, theirs, SlotOf(LockedTech), At(sim, 35, 20)));
        TickOf(sim, mine, resolved: true);
        Assert.Equal(new[] { CommandRefusal.AbilityUnavailable }, refused);
        Assert.Equal(0, ReadyTick(sim, theirs, LockedTech));
        Assert.All(SummonTests.Summoned(w), h => Assert.Equal(0, u.Owner[h.Index]));
    }

    [Fact]
    public void TheViewRead_IsTrueWithoutARequirement_AndFalseForBadIds()
    {
        Simulation sim = Sim();
        World w = sim.World;
        Assert.True(w.IsAbilityUnlocked(0, D.FindAbility("telas_fire")));
        Assert.True(w.IsAbilityUnlocked(1, D.FindAbility(SummonWraiths)));
        Assert.False(w.IsAbilityUnlocked(0, -1));
        Assert.False(w.IsAbilityUnlocked(0, D.Abilities.Length));
        Assert.False(w.IsAbilityUnlocked(-1, D.FindAbility("telas_fire")));
        Assert.False(w.IsAbilityUnlocked(2, D.FindAbility("telas_fire")));
        // A common tech requirement reads the player's own research.
        GameData common = SummonedSlotScenes.DataWith(dir => dir.EditJson("factions/malazan/abilities.json", root =>
            root["abilities"]!.AsArray().Single(a => (string)a!["id"]! == "telas_fire")!["requires"] = new System.Text.Json.Nodes.JsonArray("age_ii")));
        var s2 = new Simulation(new SimConfig(1, 2, 16, 64) { Data = common }, LocalMovementTests.Flat(48));
        int telas = common.FindAbility("telas_fire");
        Assert.False(s2.World.IsAbilityUnlocked(0, telas));
        s2.World.Techs.Set(1, common.AgeTechs[0], true);
        Assert.False(s2.World.IsAbilityUnlocked(0, telas));
        Assert.True(s2.World.IsAbilityUnlocked(1, telas));
    }
}
