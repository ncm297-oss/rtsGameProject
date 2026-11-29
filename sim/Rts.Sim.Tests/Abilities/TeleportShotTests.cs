using System.Numerics;
using Rts.Sim.Abilities;
using Rts.Sim.Combat;
using Rts.Sim.Commands;
using Rts.Sim.Data;
using Rts.Sim.Entities;
using Rts.Sim.Tests.Save;
using static Rts.Sim.Tests.TeleportScenes;

namespace Rts.Sim.Tests;

/// <summary>
/// M8-6 criterion 5 (BUG-1936, docs/01 2026-11-28 (f) (2)): from the tick a teleport moves a unit, every aimed shot in flight
/// at it is a shot whose target died in flight: its aim point never changes again, it lands on its landing tick at that
/// point, strikes nothing (no direct hit, no splash) and its impact is a miss, whether the unit was carried 10 m, snapped a
/// cell, or carried there and back. A unit the teleport left behind is still hit; a lob keeps its victim and explodes; a
/// tower's shot follows the rule; a save between the carry and the landing loads and lands the same. On
/// <see cref="TeleportScenes"/>' test data; shots are put in flight with exact flight times through the store's own spawn.
/// </summary>
public class TeleportShotTests
{
    private static GameData D => TeleportScenes.Data;

    private static int Bolt => D.FindProjectile("bolt");

    /// <summary>The scene: a flat 64-cell map with combat on, the Mage (player 0) at <c>c</c>, a Heavy Infantry 1.5 m east of it, a Catapult (siege: Shadow-step leaves it) 1.5 m west, all holding; a Crossbowman of player 1 far off, holding (the shots' owner).</summary>
    private sealed record Scene(Simulation Sim, Vector2 C, EntityHandle Mage, EntityHandle Victim, EntityHandle Left, EntityHandle Bow);

    private static Scene Make()
    {
        Simulation sim = Flat(size: 64, combat: true);
        UnitStore u = sim.World.Units;
        Vector2 c = CombatScenes.At(sim, 16, 16);
        EntityHandle mage = CombatScenes.Place(sim, 0, TeleportScenes.Mage(D), c);
        EntityHandle victim = CombatScenes.Place(sim, 0, Infantry(D), c + new Vector2(1.5f, 0f));
        EntityHandle left = CombatScenes.Place(sim, 0, Catapult(D), c + new Vector2(-1.5f, 0f));
        EntityHandle bow = CombatScenes.Place(sim, 1, D.FindUnit("malazan_crossbowman"), c + new Vector2(0f, 60f));
        foreach (EntityHandle h in new[] { mage, victim, left, bow }) u.Hold[h.Index] = true;
        sim.World.Spatial.Rebuild(u); // a teleport called before any tick gathers through the hash
        return new Scene(sim, c, mage, victim, left, bow);
    }

    /// <summary>
    /// An aimed shot of <paramref name="projectile"/> carrying <paramref name="attackerType"/>'s attack (a building type when
    /// <paramref name="fromBuilding"/>) at <paramref name="victim"/> where it stands, from due south, landing in exactly
    /// <paramref name="ticks"/> ticks. Returns its slot.
    /// </summary>
    private static int Shoot(Simulation sim, EntityHandle attacker, int attackerType, EntityHandle victim, int ticks, int projectile = -1, bool fromBuilding = false, int owner = 1)
    {
        ProjectileStore p = sim.World.Projectiles;
        ProjectileDef pd = D.Projectiles[projectile < 0 ? Bolt : projectile];
        Vector2 to = sim.World.Units.Position[victim.Index];
        Vector2 from = to + new Vector2(0f, -(pd.SpeedPerTick * ticks - 0.5f * pd.SpeedPerTick));
        int before = FirstFree(p);
        Assert.True(p.TrySpawn(from, to, pd.SpeedPerTick, pd.Id, owner, attackerType, attacker, victim, false, 0, fromBuilding));
        Assert.Equal(ticks, p.TicksLeft[before]);
        return before;
    }

    private static int FirstFree(ProjectileStore p)
    {
        for (int k = 0; k < p.Capacity; k++)
            if (!p.Alive[k]) return k;
        throw new InvalidOperationException("store full");
    }

    /// <summary>Ticks until slot <paramref name="k"/> lands; asserts its aim point never moves on the way; returns the landing's impact.</summary>
    private static ProjectileImpact LandOf(Simulation sim, int k, Vector2 aimed)
    {
        ProjectileStore p = sim.World.Projectiles;
        int type = p.ProjectileTypeId[k];
        for (int t = 0; t < 100; t++)
        {
            sim.Tick();
            if (p.Alive[k])
            {
                Assert.Equal(aimed, p.Target[k]);
                continue;
            }
            foreach (ProjectileImpact impact in sim.World.Impacts)
                if (impact.Position == aimed && impact.ProjectileTypeId == type) return impact;
            throw new Xunit.Sdk.XunitException("landed with no impact at its aim point");
        }
        throw new Xunit.Sdk.XunitException("never landed");
    }

    private static AbilityDef Ability(string key) => D.Abilities[D.FindAbility(key)];

    [Theory]
    [InlineData(2)]
    [InlineData(10)]
    public void ABolt_With2Or10TicksLeft_AtAUnitCarried10m_LandsWhereAimed_AndMisses(int left)
    {
        Scene s = Make();
        World w = s.Sim.World;
        UnitStore u = w.Units;
        int k = Shoot(s.Sim, s.Bow, w.Data.Units[u.TypeId[s.Bow.Index]].Id, s.Victim, left);
        Vector2 aimed = w.Projectiles.Target[k];
        int hp = u.Hp[s.Victim.Index];
        TeleportSystem.Teleport(w, s.Mage.Index, Ability(Step), s.C + new Vector2(-10f, 0f));
        Assert.True(Vector2.Distance(u.Position[s.Victim.Index], s.C + new Vector2(-8.5f, 0f)) < 1e-4f, "not carried");
        Assert.False(u.IsAlive(w.Projectiles.Victim[k]));
        Assert.Equal(s.Victim.Index, w.Projectiles.Victim[k].Index);
        ProjectileImpact impact = LandOf(s.Sim, k, aimed);
        Assert.False(impact.Hit);
        Assert.Equal(aimed, impact.Position);
        Assert.Equal(hp, u.Hp[s.Victim.Index]);
    }

    /// <summary>A unit whose wanted point is blocked snaps to a free cell: it moved, so its shot misses too.</summary>
    [Fact]
    public void AUnitSnappedACell_LosesItsShot()
    {
        Scene s = Make();
        World w = s.Sim.World;
        UnitStore u = w.Units;
        // A tree where the Infantry would land (cast point + 1.5 m east): it snaps.
        Vector2 point = s.C + new Vector2(0f, 10f);
        Assert.True(w.NavGrid.WorldToCell(point + new Vector2(1.5f, 0f), out int tx, out int ty));
        Assert.True(w.Resources.Spawn(D.FindResource("tree"), ty * w.NavGrid.Width + tx, 100, out _));
        int k = Shoot(s.Sim, s.Bow, u.TypeId[s.Bow.Index], s.Victim, 6);
        Vector2 aimed = w.Projectiles.Target[k];
        int hp = u.Hp[s.Victim.Index];
        TeleportSystem.Teleport(w, s.Mage.Index, Ability(Step), point);
        Assert.False(Standable(w, point + new Vector2(1.5f, 0f)));
        Assert.True(Vector2.Distance(u.Position[s.Victim.Index], point + new Vector2(1.5f, 0f)) > 0.01f, "it did not snap");
        Assert.True(Vector2.Distance(u.Position[s.Victim.Index], aimed) > 5f);
        Assert.False(LandOf(s.Sim, k, aimed).Hit);
        Assert.Equal(hp, u.Hp[s.Victim.Index]);
    }

    /// <summary>Carried away and back onto the very point the shot was aimed at: still a miss (never re-led, never struck).</summary>
    [Fact]
    public void AUnitCarriedThereAndBack_OntoTheAimPoint_IsStillMissed()
    {
        Scene s = Make();
        World w = s.Sim.World;
        UnitStore u = w.Units;
        int k = Shoot(s.Sim, s.Bow, u.TypeId[s.Bow.Index], s.Victim, 8);
        Vector2 aimed = w.Projectiles.Target[k];
        int hp = u.Hp[s.Victim.Index];
        TeleportSystem.Teleport(w, s.Mage.Index, Ability(All), s.C + new Vector2(0f, 10f));
        s.Sim.Tick();
        Assert.Equal(aimed, w.Projectiles.Target[k]);
        TeleportSystem.Teleport(w, s.Mage.Index, Ability(All), s.C); // back: the Infantry stands on its old place again
        Assert.True(Vector2.Distance(u.Position[s.Victim.Index], aimed) < 1e-4f);
        ProjectileImpact impact = LandOf(s.Sim, k, aimed);
        Assert.False(impact.Hit);
        Assert.Equal(hp, u.Hp[s.Victim.Index]);
    }

    /// <summary>A splash shot (the Mage's magic bolt, 1.5 m splash) at a carried unit lands at its aim point with no splash: the Catapult left beside that point takes nothing.</summary>
    [Fact]
    public void ASplashShot_AtACarriedUnit_SplashesNothing()
    {
        Scene s = Make();
        World w = s.Sim.World;
        UnitStore u = w.Units;
        int mage = TeleportScenes.Mage(D);
        Assert.True(D.Units[mage].Attack.Splash >= 1.5f);
        // Aimed at the Infantry; the Catapult stands 1 m from that point (moved there; siege is left behind).
        u.Position[s.Left.Index] = u.Position[s.Victim.Index] + new Vector2(0f, 1f);
        u.PrevPosition[s.Left.Index] = u.Position[s.Left.Index];
        w.Spatial.Rebuild(u);
        int k = Shoot(s.Sim, s.Bow, mage, s.Victim, 6, D.FindProjectile("magic_bolt"));
        Vector2 aimed = w.Projectiles.Target[k];
        int hpVictim = u.Hp[s.Victim.Index], hpLeft = u.Hp[s.Left.Index];
        TeleportSystem.Teleport(w, s.Mage.Index, Ability(Step), s.C + new Vector2(-10f, 0f));
        Assert.True(Vector2.Distance(u.Position[s.Left.Index], aimed) <= 1.01f, "the Catapult was carried");
        ProjectileImpact impact = LandOf(s.Sim, k, aimed);
        Assert.False(impact.Hit);
        Assert.Equal((hpVictim, hpLeft), (u.Hp[s.Victim.Index], u.Hp[s.Left.Index]));
    }

    /// <summary>The same splash shot at the Catapult the teleport left behind lands on it and splashes as before.</summary>
    [Fact]
    public void AUnitTheTeleportLeftBehind_IsStillHit()
    {
        Scene s = Make();
        World w = s.Sim.World;
        UnitStore u = w.Units;
        int k = Shoot(s.Sim, s.Bow, u.TypeId[s.Bow.Index], s.Left, 6);
        EntityHandle aimedAt = w.Projectiles.Victim[k];
        int hp = u.Hp[s.Left.Index];
        TeleportSystem.Teleport(w, s.Mage.Index, Ability(Step), s.C + new Vector2(-10f, 0f));
        Assert.Equal(aimedAt, w.Projectiles.Victim[k]); // kept
        ProjectileImpact impact = LandOf(s.Sim, k, w.Projectiles.Target[k]);
        Assert.True(impact.Hit);
        Assert.True(u.Hp[s.Left.Index] < hp);
    }

    /// <summary>A cast onto the caster's own place sets everyone down where they stood: nobody moved, so every shot keeps its victim and hits.</summary>
    [Fact]
    public void ACastOntoTheCastersOwnPlace_KeepsEveryShot()
    {
        Scene s = Make();
        World w = s.Sim.World;
        UnitStore u = w.Units;
        int atVictim = Shoot(s.Sim, s.Bow, u.TypeId[s.Bow.Index], s.Victim, 6);
        int atCaster = Shoot(s.Sim, s.Bow, u.TypeId[s.Bow.Index], s.Mage, 6);
        EntityHandle v1 = w.Projectiles.Victim[atVictim], v2 = w.Projectiles.Victim[atCaster];
        int hp = u.Hp[s.Victim.Index];
        TeleportSystem.Teleport(w, s.Mage.Index, Ability(Step), u.Position[s.Mage.Index]);
        Assert.Equal((v1, v2), (w.Projectiles.Victim[atVictim], w.Projectiles.Victim[atCaster]));
        Assert.True(LandOf(s.Sim, atVictim, w.Projectiles.Target[atVictim]).Hit);
        Assert.True(u.Hp[s.Victim.Index] < hp);
    }

    /// <summary>A shot at the caster itself loses it too; a lob at a carried unit keeps its victim and explodes where it was thrown.</summary>
    [Fact]
    public void TheCastersShotIsLost_ALobKeepsItsVictim()
    {
        Scene s = Make();
        World w = s.Sim.World;
        UnitStore u = w.Units;
        int atCaster = Shoot(s.Sim, s.Bow, u.TypeId[s.Bow.Index], s.Mage, 6);
        int lob = Shoot(s.Sim, s.Bow, Catapult(D), s.Victim, 6, D.FindProjectile("catapult_stone"));
        EntityHandle lobVictim = w.Projectiles.Victim[lob];
        TeleportSystem.Teleport(w, s.Mage.Index, Ability(Step), s.C + new Vector2(-10f, 0f));
        Assert.False(u.IsAlive(w.Projectiles.Victim[atCaster]));
        Assert.Equal(lobVictim, w.Projectiles.Victim[lob]);
        Assert.False(LandOf(s.Sim, atCaster, w.Projectiles.Target[atCaster]).Hit);
    }

    /// <summary>A tower's aimed shot follows the same rule.</summary>
    [Fact]
    public void ATowersShot_AtACarriedUnit_Misses()
    {
        Scene s = Make();
        World w = s.Sim.World;
        UnitStore u = w.Units;
        int towerType = D.FindBuilding("malazan_watchtower");
        EntityHandle tower = TowerTests.PlaceBuilding(s.Sim, 1, towerType, 40, 40);
        int k = Shoot(s.Sim, tower, towerType, s.Victim, 6, fromBuilding: true);
        Vector2 aimed = w.Projectiles.Target[k];
        int hp = u.Hp[s.Victim.Index];
        TeleportSystem.Teleport(w, s.Mage.Index, Ability(Step), s.C + new Vector2(-10f, 0f));
        Assert.False(u.IsAlive(w.Projectiles.Victim[k]));
        Assert.False(LandOf(s.Sim, k, aimed).Hit);
        Assert.Equal(hp, u.Hp[s.Victim.Index]);
    }

    /// <summary>
    /// Through the real cast (the Mage's Shadow-step, resolving in phase 6): a save taken between the carry and the landing
    /// loads with the same state and lands the same, hash-equal to the run after every tick, and the bolt misses in both.
    /// </summary>
    [Fact]
    public void ASaveBetweenTheCarryAndTheLanding_LoadsAndLandsTheSame()
    {
        Scene s = Make();
        World w = s.Sim.World;
        UnitStore u = w.Units;
        s.Sim.Tick();
        s.Sim.Enqueue(Command.UseAbility(0, s.Mage, Slot(D, TeleportScenes.Mage(D), Step), s.C + new Vector2(-10f, 0f)));
        AbilityScenes.TickOf(s.Sim, s.Mage, resolved: false);
        int castTicks = Ability(Step).CastTicks;
        int k = Shoot(s.Sim, s.Bow, u.TypeId[s.Bow.Index], s.Victim, castTicks + 6);
        Vector2 aimed = w.Projectiles.Target[k];
        AbilityScenes.TickOf(s.Sim, s.Mage, resolved: true);
        Assert.True(w.Projectiles.Alive[k]);
        Assert.False(u.IsAlive(w.Projectiles.Victim[k]));
        byte[] bytes = SaveTestRun.Save(s.Sim);
        Simulation loaded = SaveTestRun.Load(D, bytes);
        Assert.Equal(s.Sim.StateHash(), loaded.StateHash());
        int hp = u.Hp[s.Victim.Index];
        for (int t = 0; t < 20; t++)
        {
            s.Sim.Tick();
            loaded.Tick();
            Assert.Equal(s.Sim.StateHash(), loaded.StateHash());
        }
        Assert.False(w.Projectiles.Alive[k]);
        Assert.False(loaded.World.Projectiles.Alive[k]);
        Assert.Equal(hp, u.Hp[s.Victim.Index]);
        Assert.Equal(hp, loaded.World.Units.Hp[s.Victim.Index]);
        Assert.NotEqual(aimed, u.Position[s.Victim.Index]);
    }
}
