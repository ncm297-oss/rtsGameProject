using System.Numerics;
using System.Text.Json.Nodes;
using Rts.Sim.Commands;
using Rts.Sim.Data;
using Rts.Sim.Entities;

namespace Rts.Sim.Tests;

/// <summary>
/// M8-5 criterion 8 (docs/01 2026-11-28 (b) (f)): the computer player never casts an ability that holds a teleport effect
/// until its own cast rule exists (Request 56 G12). <c>Ai/AbilityManager</c>'s guard; red without it (the ground rule aims a
/// target-ground ability at a clump of enemies, and a teleport is one). Shipped data has no teleport, so the guard is
/// unreachable there. The scene is <see cref="AbilityManagerTests"/>' (quiet build orders, no wave, no scout, the minimum
/// defense radius) with the Cadre Mage holding only the test Shadow-step.
/// </summary>
public class TeleportAiTests
{
    private static readonly Lazy<GameData> s_data = new(() => TeleportScenes.DataWith(dir =>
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
        dir.SetUnitField("malazan", "malazan_cadre_mage", "abilities", $"[\"{TeleportScenes.Step}\"]");
    }));

    [Theory]
    [InlineData(AiDifficulty.Normal)]
    [InlineData(AiDifficulty.Hard)]
    public void AnAiSeat_NeverCastsATeleport_WithEnemiesClumpedInRange_In2400Ticks(AiDifficulty difficulty)
    {
        GameData d = s_data.Value;
        int mageType = d.FindUnit("malazan_cadre_mage");
        Assert.True(TeleportScenes.Slot(d, mageType, TeleportScenes.Step) == 0 && d.Units[mageType].Abilities.Length == 1);
        PlayerSeat[] seats = { new(d.FindFaction("malazan"), SeatController.Ai, difficulty), new(d.FindFaction("whirlwind"), SeatController.Human, difficulty) };
        Simulation sim = AiScenes.Flat(seats, d, workers: 0);
        BuildMaps.SetTotals(sim, 0, 0, 0);
        int think = sim.AiOf(0)!.ThinkTicks;
        do sim.Tick(); while ((sim.TickNumber - 1) % think != 0);
        Assert.True(sim.AiOf(0)!.Knobs.UseAbilities);
        Vector2 rally = sim.AiOf(0)!.Board.Rally;
        EntityHandle mage = CombatScenes.Place(sim, 0, mageType, rally);
        AbilityDef step = d.Abilities[d.FindAbility(TeleportScenes.Step)];
        // Five Raiders 1 m apart, 9 m off: inside range + radius, a clump the ground rule would aim at.
        for (int k = 0; k < 5; k++)
            CombatScenes.Spot(sim, 0, CombatScenes.Place(sim, 1, d.FindUnit("whirlwind_raider"), rally + new Vector2(9f, k - 2f)));
        Assert.True(9f + 2f < step.Range + step.Radius);
        int casts = 0;
        sim.AiOf(0)!.SentForTests = c =>
        {
            if (c.Kind == CommandKind.UseAbility) casts++;
        };
        for (int t = 0; t < 2400; t++) sim.Tick();
        Assert.Equal(0, casts);
        Assert.Equal(0, sim.World.Units.AbilityReadyTick[mage.Index * DataLimits.MaxUnitAbilities]);
        Assert.True(sim.World.Units.IsAlive(mage));
    }
}
