using System.Numerics;
using System.Text.Json.Nodes;
using Rts.Sim.Ai;
using Rts.Sim.Commands;
using Rts.Sim.Data;
using Rts.Sim.Entities;
using static Rts.Sim.Tests.SummonedSlotScenes;

namespace Rts.Sim.Tests;

/// <summary>
/// M8-6 criterion 4 (Request 56 G8, docs/01 2026-11-28 (f) (1)): the computer player casts a spawn-only summon (no radius) at
/// the caster when at least <c>ai.castMinTargets</c> (2) enemy units it sees stand within the caster type's data sight (the
/// Cadre Mage's 16 m; on it counts, as every "within" of the manager), and not with one fewer, with them just beyond its sight, with them inside it but
/// unseen (stealthed, beyond the Mage's 10 m detector), or with the ability's <c>requires</c> unmet (then it does once the
/// tech is in). Easy, Normal and Hard. The scene is <see cref="TeleportAiTests"/>' (quiet build orders, no wave, no scout,
/// an 8 m defend radius), with the Cadre Mage holding only the summon under test; the enemies stand still (combat off).
/// </summary>
public class SummonCastAiTests
{
    private static GameData Scene(string ability) => SummonedSlotScenes.DataWith(dir =>
    {
        foreach (string f in TestSim.ShippedFactions)
            dir.EditJson($"factions/{f}/ai.json", root =>
            {
                AiScenes.SetBuildOrder(AiScenes.Opening(root), AiScenes.BuildOrder(("time", 3600, "train", AiScenes.UnitKey(f, UnitSlot.Worker), 1)));
                AiScenes.Opening(root)["attack"] = new JsonObject { ["minArmyPop"] = 100, ["minArmyCost"] = 0 };
            });
        dir.EditJson("common/rules.json", r =>
        {
            JsonNode ai = r["ai"]!;
            ai["scoutAfter"] = 3600;
            ai["defendRadius"] = 8;
            ai["castMinTargets"] = 2;
        });
        dir.SetUnitField("malazan", MageKey, "abilities", $"[\"{ability}\"]");
    });

    private static readonly Lazy<GameData> s_open = new(() => Scene(SummonWraiths));
    private static readonly Lazy<GameData> s_locked = new(() => Scene(LockedTech));

    /// <summary>The scene's data with the Mage holding only the open summon (<see cref="M86CostTests"/> reads it).</summary>
    internal static GameData Open => s_open.Value;

    /// <summary>The scene's data with the Mage holding only the locked summon.</summary>
    internal static GameData Locked => s_locked.Value;

    /// <summary>
    /// The scene (see the type's summary) on <paramref name="d"/>, ticked to just after the seat's first think, the lone Mage
    /// at the rally and Whirlwind Raiders at <paramref name="enemies"/> (offsets from it), revealed to the seat for good.
    /// </summary>
    internal static Simulation Staged(GameData d, AiDifficulty difficulty, Vector2[] enemies)
    {
        PlayerSeat[] seats = { new(d.FindFaction("malazan"), SeatController.Ai, difficulty), new(d.FindFaction("whirlwind"), SeatController.Human, difficulty) };
        Simulation sim = AiScenes.Flat(seats, d, workers: 0);
        BuildMaps.SetTotals(sim, 0, 0, 0);
        AiPlayer ai = sim.AiOf(0)!;
        do sim.Tick(); while ((sim.TickNumber - 1) % ai.ThinkTicks != 0);
        Vector2 at = ai.Board.Rally;
        CombatScenes.Place(sim, 0, d.FindUnit(MageKey), at);
        foreach (Vector2 off in enemies) CombatScenes.Spot(sim, 0, CombatScenes.Place(sim, 1, d.FindUnit("whirlwind_raider"), at + off));
        return sim;
    }

    /// <summary>A Malazan AI seat with a lone Cadre Mage at its rally and the Whirlwind enemies placed by <paramref name="enemies"/> (offsets from the Mage); the seat's casts and the summoned units over <paramref name="ticks"/>.</summary>
    private static (int Casts, int Summoned) Run(GameData d, AiDifficulty difficulty, Vector2[] enemies, bool stealthed = false, int ticks = 600,
        Action<Simulation>? midway = null, bool spotted = false)
    {
        int mageType = d.FindUnit(MageKey);
        AbilityDef summon = d.Abilities[d.Units[mageType].Abilities[0]];
        Assert.Equal((AbilityKind.Summon, 0f), (summon.Kind, summon.Radius));
        PlayerSeat[] seats = { new(d.FindFaction("malazan"), SeatController.Ai, difficulty), new(d.FindFaction("whirlwind"), SeatController.Human, difficulty) };
        Simulation sim = AiScenes.Flat(seats, d, workers: 0);
        BuildMaps.SetTotals(sim, 0, 0, 0);
        AiPlayer ai = sim.AiOf(0)!;
        int think = ai.ThinkTicks;
        do sim.Tick(); while ((sim.TickNumber - 1) % think != 0);
        Assert.True(ai.Knobs.UseAbilities);
        Vector2 at = ai.Board.Rally;
        CombatScenes.Place(sim, 0, mageType, at);
        var placed = new List<EntityHandle>();
        foreach (Vector2 off in enemies) placed.Add(CombatScenes.Place(sim, 1, d.FindUnit("whirlwind_raider"), at + off));
        // Revealed to the seat for good, so a row about the reach is not about the fog's cell edge.
        if (spotted) foreach (EntityHandle h in placed) CombatScenes.Spot(sim, 0, h);
        if (stealthed)
        {
            int status = d.FindStatus("stealthed");
            foreach (EntityHandle h in placed) Abilities.StatusSystem.Apply(sim.World, h.Index, status, 0f, 100_000, 1);
        }
        int casts = 0;
        ai.SentForTests = c =>
        {
            if (c.Kind == CommandKind.UseAbility) casts++;
        };
        int summoned = 0;
        for (int t = 0; t < ticks; t++)
        {
            if (t == ticks / 2) midway?.Invoke(sim);
            sim.Tick();
            summoned = Math.Max(summoned, sim.World.Units.SummonedUnits);
            if (stealthed)
                foreach (EntityHandle h in placed) Assert.False(sim.World.Fog.CanSeeUnit(0, h.Index), "a stealthed enemy is seen");
        }
        return (casts, summoned);
    }

    private static float Sight(GameData d) => d.Units[d.FindUnit(MageKey)].Sight;

    /// <summary>Two enemies, 0.5 m apart, at <paramref name="distance"/> m from the Mage along +x.</summary>
    private static Vector2[] Pair(float distance) => new[] { new Vector2(distance, -0.5f), new Vector2(distance, 0.5f) };

    [Theory]
    [InlineData(AiDifficulty.Easy)]
    [InlineData(AiDifficulty.Normal)]
    [InlineData(AiDifficulty.Hard)]
    public void CastsWithCastMinTargetsSeenWithinSight_AndNotWithOneFewer(AiDifficulty difficulty)
    {
        GameData d = s_open.Value;
        Assert.Equal(2, d.AiRules.CastMinTargets);
        (int casts, int summoned) = Run(d, difficulty, Pair(Sight(d) - 4f));
        Assert.True(casts > 0, "never cast with two enemies seen inside its sight");
        Assert.Equal(3, summoned);
        (int fewer, int none) = Run(d, difficulty, new[] { new Vector2(Sight(d) - 4f, 0f) });
        Assert.Equal((0, 0), (fewer, none));
    }

    /// <summary>The reach is the caster type's sight: just inside casts, just beyond does not, the enemies seen both times (revealed).</summary>
    [Theory]
    [InlineData(AiDifficulty.Easy)]
    [InlineData(AiDifficulty.Normal)]
    [InlineData(AiDifficulty.Hard)]
    public void TheReach_IsTheCastersSight_InsideCasts_JustBeyondDoesNot(AiDifficulty difficulty)
    {
        GameData d = s_open.Value;
        float sight = Sight(d);
        Vector2[] inside = { new(sight - 0.25f, 0f), new(0f, sight - 0.25f) };
        Vector2[] beyond = { new(sight + 0.25f, 0f), new(0f, sight + 0.25f) };
        Assert.True(Run(d, difficulty, inside, spotted: true).Casts > 0, "never cast with the pair just inside its sight");
        Assert.Equal(0, Run(d, difficulty, beyond, spotted: true).Casts);
    }

    /// <summary>Inside its sight but unseen (stealthed, beyond the Mage's 10 m detector and the proximity rule): no cast.</summary>
    [Theory]
    [InlineData(AiDifficulty.Easy)]
    [InlineData(AiDifficulty.Normal)]
    [InlineData(AiDifficulty.Hard)]
    public void EnemiesItCannotSee_DoNotCount(AiDifficulty difficulty)
    {
        GameData d = s_open.Value;
        Assert.True(d.Units[d.FindUnit(MageKey)].Detector < Sight(d) - 2f);
        (int casts, int summoned) = Run(d, difficulty, Pair(Sight(d) - 2f), stealthed: true);
        Assert.Equal((0, 0), (casts, summoned));
    }

    /// <summary>The requirement comes first: unmet, no cast; the tech in halfway, it casts.</summary>
    [Theory]
    [InlineData(AiDifficulty.Easy)]
    [InlineData(AiDifficulty.Normal)]
    [InlineData(AiDifficulty.Hard)]
    public void AnUnmetRequirement_IsNotSent_UntilTheTechIsIn(AiDifficulty difficulty)
    {
        GameData d = s_locked.Value;
        Assert.Equal(0, Run(d, difficulty, Pair(Sight(d) - 4f), ticks: 1200).Casts);
        int sentAfter = -1;
        (int casts, int summoned) = Run(d, difficulty, Pair(Sight(d) - 4f), ticks: 1200, midway: sim =>
        {
            sim.World.Techs.Set(0, d.FindTech(Tech), true);
            sentAfter = sim.TickNumber;
        });
        Assert.True(sentAfter > 0);
        Assert.True(casts > 0, "never cast once the tech was in");
        Assert.Equal(2, summoned);
    }
}
