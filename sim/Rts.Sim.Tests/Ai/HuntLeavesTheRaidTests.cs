using System.Numerics;
using System.Text.Json.Nodes;
using Rts.Sim.Ai;
using Rts.Sim.Data;
using Rts.Sim.Entities;
using Rts.Sim.Map;
using Rts.Sim.Tests.Save;
using Xunit.Abstractions;

namespace Rts.Sim.Tests;

/// <summary>
/// M6-S16 B criterion 2 (BUG-1932; docs/01 2026-11-28 (d) (3), docs/03 "Implementation (M6-S16)" B): while its army hunts, a
/// computer player does not take as the hunt's target an enemy soldier within <c>ai.defendRadius</c> of its hall; that one is
/// the base defense's. The scene is <see cref="HuntCutResumeTests"/>' (the free-start map, player 0 a Normal Malazan AI with
/// four Heavy Infantry hunting its match's second hunt, on a sweep leg; player 1 a human seat with only a far Town Hall;
/// combat off). On the base 4f479090 the raider by the Keep became the hunt's sighting and the hunt left its leg for home
/// (red); the guards (the unit just outside the radius, an enemy worker inside it, a seat with no hall, a seat not hunting)
/// were green there.
/// </summary>
public class HuntLeavesTheRaidTests
{
    private readonly ITestOutputHelper _out;

    public HuntLeavesTheRaidTests(ITestOutputHelper output) => _out = output;

    private static readonly Lazy<GameData> s_data = new(() => AiScenes.DataWith(dir =>
        dir.EditJson("factions/malazan/ai.json", root =>
        {
            foreach (JsonNode? o in root["openings"]!.AsArray())
            {
                AiScenes.SetBuildOrder(o, AiScenes.BuildOrder(("time", 3600, "train", "malazan_laborer", 1)));
                o["attack"] = new JsonObject { ["minArmyPop"] = 2, ["minArmyCost"] = 0 };
            }
        })));

    private static readonly StartLocation[] s_starts =
        { new(7 * 256 + 136, 0), new(240 * 256 + 128, 0), new(200 * 256 + 200, 0), new(200 * 256 + 40, 0) };

    private static void NextThink(Simulation sim)
    {
        int think = sim.AiOf(0)!.ThinkTicks;
        do sim.Tick(); while ((sim.TickNumber - 1) % think != 0);
    }

    private static Simulation Fresh()
    {
        Simulation sim = AiScenes.Flat(AiScenes.Seats(AiDifficulty.Normal, SeatController.Ai, SeatController.Human), s_data.Value,
            map: LocalMovementTests.Flat(256).WithStartLocations(s_starts));
        World w = sim.World;
        sim.AiOf(0)!.Board.WaveCooldownUntil = int.MaxValue;
        sim.Tick();
        for (int i = 0; i < w.Buildings.Capacity; i++)
            if (w.Buildings.Alive[i] && w.Buildings.Owner[i] == 1) Assert.True(w.Buildings.Free(new EntityHandle(i, w.Buildings.Generation[i])));
        for (int i = 0; i < w.Units.Capacity; i++)
            if (w.Units.Alive[i] && w.Units.Owner[i] == 1) w.Units.Free(new EntityHandle(i, w.Units.Generation[i]));
        Assert.True(w.Buildings.Spawn(1, s_data.Value.FindBuilding(AiScenes.BuildingKey("whirlwind", BuildingSlot.TownHall)), 120 * 256 + 90, out _));
        return sim;
    }

    /// <summary>The scene to a think where the hunt walks a sweep leg (as <see cref="HuntCutResumeTests"/>' up to its raid).</summary>
    internal static Simulation OnALeg(out int leg, out Vector2 target)
    {
        Simulation sim = Fresh();
        World w = sim.World;
        AiPlayer ai = sim.AiOf(0)!;
        int heavy = s_data.Value.FindUnit("malazan_heavy_infantry");
        for (int k = 0; k < 4; k++) CombatScenes.Place(sim, 0, heavy, w.NavGrid.CellCenter(70 + k % 2, 100 + k / 2));
        NextThink(sim);
        ai.Board.WavesStarted = 1;
        ai.Board.HuntsStarted = 1;
        ai.Board.WaveCooldownUntil = 0;
        NextThink(sim);
        Assert.True(ai.Board.Hunting, "no hunt began");
        while ((Array.IndexOf(ai.Board.HuntVisited, true) < 0 || ai.Board.HuntSweep < 0) && sim.TickNumber < 8_000) NextThink(sim);
        for (int k = 0; k < 10; k++) NextThink(sim);
        Assert.True(ai.Board.Hunting && ai.Board.HuntSweep >= 0, "the hunt is on no leg");
        leg = ai.Board.HuntSweep;
        target = ai.Board.WaveTargetPoint;
        return sim;
    }

    private static (int X, int Y) HallCell(AiPlayer ai) => ((int)(ai.HallPoint.X / MapConstants.CellSize), (int)(ai.HallPoint.Y / MapConstants.CellSize));

    /// <summary>Places one of player 1's <paramref name="unitKey"/> at (<paramref name="x"/>, <paramref name="y"/>), with a Billet of player 0 beside it so it is in sight of the seat's buildings.</summary>
    private static EntityHandle Raider(Simulation sim, string unitKey, int x, int y, bool billet)
    {
        World w = sim.World;
        if (billet) Assert.True(w.Buildings.Spawn(0, s_data.Value.FindBuilding("malazan_billet"), (y + 2) * w.NavGrid.Width + x - 1, out _), $"billet by ({x}, {y})");
        return CombatScenes.Place(sim, 1, s_data.Value.FindUnit(unitKey), w.NavGrid.CellCenter(x, y));
    }

    private static bool AnyDefender(Simulation sim)
    {
        World w = sim.World;
        AiPlayer ai = sim.AiOf(0)!;
        for (int i = 0; i < w.Units.Capacity; i++)
            if (w.Units.Alive[i] && w.Units.Owner[i] == 0 && ai.Board.DefenderGeneration[i] == w.Units.Generation[i]) return true;
        return false;
    }

    private string State(AiPlayer ai) =>
        $"hunting {ai.Board.Hunting} sweep {ai.Board.HuntSweep} target {ai.Board.WaveTargetPoint} sighting {ai.Board.EnemyUnitPoint}@{ai.Board.EnemyUnitTick} defending {ai.Board.Defending} all {ai.Board.DefendAll} intruders {ai.IntruderCount} hall {ai.HasHall} {ai.HallPoint}";

    /// <summary>
    /// Red on the base: an enemy army unit (a Raider) inside the defend radius, in sight of the Keep: after two thinks the hunt is
    /// still on its leg (the leg's sweep point and target), and the defense has answered (defending, a defender picked).
    /// </summary>
    [Fact]
    public void ARaiderInsideTheDefendRadius_TheHuntKeepsItsLeg_TheDefenseAnswers()
    {
        Simulation sim = OnALeg(out int leg, out Vector2 target);
        AiPlayer ai = sim.AiOf(0)!;
        (int hx, int hy) = HallCell(ai);
        EntityHandle r = Raider(sim, "whirlwind_raider", hx, hy + 4, billet: false);
        Assert.True(Vector2.Distance(sim.World.Units.Position[r.Index], ai.HallPoint) < ai.Rules.DefendRadius);
        NextThink(sim);
        NextThink(sim);
        _out.WriteLine($"leg {leg} target {target}; {State(ai)}");
        Assert.True(ai.Board.Hunting, "the hunt ended");
        Assert.Equal(leg, ai.Board.HuntSweep);
        Assert.Equal(target, ai.Board.WaveTargetPoint);
        Assert.True(ai.Board.Defending, "the defense did not answer");
        Assert.True(ai.IntruderCount > 0);
        Assert.True(AnyDefender(sim), "no defender picked");
    }

    /// <summary>
    /// M6-SH4 D (docs/01 2026-11-28 (e) (1) Q4: what M6-S16's re-staging of <c>HuntSweepRound2LegQaTests</c> lost): a hunting
    /// seat <b>with</b> its base (Keep, defend radius), on the 256 m map, interrupted by a sighting outside its defend radius:
    /// a Raider put 11 m from the hunting army's centroid on the side away from the hall (more than 48 m from the hall, in the
    /// army's 14 m sight). Within two thinks the hunt follows it (off its leg, <c>HuntSweep</c> -1, the target the Raider's
    /// point; the defense not called); the Raider is then removed, and once the sighting is reached and forgotten the hunt
    /// comes back to the leg it left (the same sweep point), with the base still standing.
    /// </summary>
    [Fact]
    public void AHuntWithItsBase_InterruptedBySightingOutsideTheRadius_FollowsIt_AndComesBackToItsLeg()
    {
        Simulation sim = OnALeg(out int leg, out Vector2 legTarget);
        World w = sim.World;
        AiPlayer ai = sim.AiOf(0)!;
        Vector2 sum = Vector2.Zero;
        for (int k = 0; k < ai.ArmyCount; k++) sum += w.Units.Position[ai.ArmySlots[k]];
        Vector2 army = sum / ai.ArmyCount, away = Vector2.Normalize(army - ai.HallPoint);
        Vector2 at = army + away * 11f;
        int cx = (int)(at.X / MapConstants.CellSize), cy = (int)(at.Y / MapConstants.CellSize);
        EntityHandle r = Raider(sim, "whirlwind_raider", cx, cy, billet: false);
        Vector2 raider = w.Units.Position[r.Index];
        _out.WriteLine($"leg {leg} target {legTarget}; army {army}, hall {ai.HallPoint}; raider {raider} ({Vector2.Distance(raider, ai.HallPoint):0.0} m from the hall, {Vector2.Distance(raider, army):0.0} m from the army)");
        Assert.True(Vector2.Distance(raider, ai.HallPoint) > ai.Rules.DefendRadius, "precondition: the sighting is outside the defend radius");
        Assert.True(ai.HasHall, "precondition: the seat has its base");
        NextThink(sim);
        NextThink(sim);
        _out.WriteLine($"after two thinks: {State(ai)}");
        Assert.True(ai.Board.Hunting);
        Assert.Equal(-1, ai.Board.HuntSweep);
        Assert.Equal(raider, ai.Board.WaveTargetPoint);
        Assert.False(ai.Board.Defending, "the defense answered a unit outside its radius");
        w.Units.Free(r);
        int back = -1;
        for (int k = 0; k < 400 && back < 0; k++)
        {
            NextThink(sim);
            if (ai.Board.HuntSweep >= 0) back = sim.TickNumber;
        }
        _out.WriteLine($"back on a leg at {back}: {State(ai)}");
        Assert.True(back > 0, "the hunt never came back to a leg");
        Assert.Equal(leg, ai.Board.HuntSweep);
        Assert.Equal(legTarget, ai.Board.WaveTargetPoint);
        Assert.True(ai.HasHall);
    }

    /// <summary>Guard (green on the base): the same Raider just outside the radius (beside a Billet, so seen) is followed.</summary>
    [Fact]
    public void Guard_TheRaiderJustOutsideTheRadius_IsFollowed()
    {
        Simulation sim = OnALeg(out _, out _);
        AiPlayer ai = sim.AiOf(0)!;
        (int hx, int hy) = HallCell(ai);
        int cells = (int)MathF.Ceiling(ai.Rules.DefendRadius / MapConstants.CellSize) + 2;
        EntityHandle r = Raider(sim, "whirlwind_raider", hx, hy + cells, billet: true);
        Vector2 at = sim.World.Units.Position[r.Index];
        Assert.True(Vector2.Distance(at, ai.HallPoint) > ai.Rules.DefendRadius);
        NextThink(sim);
        NextThink(sim);
        _out.WriteLine($"raider at {at}; {State(ai)}");
        Assert.Equal(-1, ai.Board.HuntSweep);
        Assert.True(Vector2.Distance(ai.Board.EnemyUnitPoint, at) < 1f);
        Assert.True(Vector2.Distance(ai.Board.WaveTargetPoint, at) < 1f);
        Assert.False(ai.Board.Defending);
    }

    /// <summary>Guard (green on the base): an enemy worker inside the radius is followed (a match is won only when every enemy unit is dead).</summary>
    [Fact]
    public void Guard_AnEnemyWorkerInsideTheRadius_IsFollowed()
    {
        Simulation sim = OnALeg(out _, out _);
        AiPlayer ai = sim.AiOf(0)!;
        (int hx, int hy) = HallCell(ai);
        EntityHandle r = Raider(sim, "whirlwind_camp_follower", hx, hy + 4, billet: false);
        Vector2 at = sim.World.Units.Position[r.Index];
        NextThink(sim);
        NextThink(sim);
        _out.WriteLine($"worker at {at}; {State(ai)}");
        Assert.Equal(-1, ai.Board.HuntSweep);
        Assert.True(Vector2.Distance(ai.Board.WaveTargetPoint, at) < 1f);
    }

    /// <summary>
    /// Guard (green on the base): a seat with no hall (<see cref="AiPlayer.HasHall"/> false: every building of its razed
    /// mid-hunt, its bank empty so no site is placed again) has no defend radius and follows a sighting where its hall stood
    /// (seen by a held Heavy Infantry left there).
    /// </summary>
    [Fact]
    public void Guard_ASeatWithNoHall_FollowsASightingAnywhere()
    {
        Simulation sim = OnALeg(out _, out _);
        World w = sim.World;
        AiPlayer ai = sim.AiOf(0)!;
        (int hx, int hy) = HallCell(ai);
        for (int k = 0; k < w.Buildings.Capacity; k++)
            if (w.Buildings.Alive[k] && w.Buildings.Owner[k] == 0) Assert.True(w.Buildings.Free(w.Buildings.HandleOf(k)));
        w.Ledger.Gold[0] = 0;
        w.Ledger.Wood[0] = 0;
        w.Units.Hold[CombatScenes.Place(sim, 0, w.Data.FindUnit("malazan_heavy_infantry"), w.NavGrid.CellCenter(hx + 2, hy + 4)).Index] = true;
        NextThink(sim);
        Assert.False(ai.HasHall);
        EntityHandle r = Raider(sim, "whirlwind_raider", hx, hy + 4, billet: false);
        Vector2 at = w.Units.Position[r.Index];
        NextThink(sim);
        NextThink(sim);
        _out.WriteLine($"raider at {at}; {State(ai)}");
        Assert.True(ai.Board.Hunting);
        Assert.Equal(-1, ai.Board.HuntSweep);
        Assert.True(Vector2.Distance(ai.Board.WaveTargetPoint, at) < 1f);
    }

    /// <summary>Guard (green on the base): a seat that is not hunting records the intruder as its sighting, as today.</summary>
    [Fact]
    public void Guard_ASeatNotHunting_RecordsTheIntruderAsItsSighting()
    {
        Simulation sim = Fresh();
        AiPlayer ai = sim.AiOf(0)!;
        NextThink(sim);
        Assert.False(ai.Board.Hunting);
        (int hx, int hy) = HallCell(ai);
        EntityHandle r = Raider(sim, "whirlwind_raider", hx, hy + 4, billet: false);
        Vector2 at = sim.World.Units.Position[r.Index];
        NextThink(sim);
        _out.WriteLine($"raider at {at}; {State(ai)}");
        Assert.Equal(sim.TickNumber - 1, ai.Board.EnemyUnitTick);
        Assert.True(Vector2.Distance(ai.Board.EnemyUnitPoint, at) < 1f);
        Assert.True(ai.Board.Defending);
    }

    /// <summary>Guard (green on the base): a raid that outweighs the answer still recalls the hunt and marks it cut (M6-S15 D; <see cref="HuntCutResumeTests"/> holds the resume).</summary>
    [Fact]
    public void Guard_ARaidThatOutweighsTheAnswer_StillRecallsTheHunt()
    {
        HuntCutResumeTests.Cut c = HuntCutResumeTests.ToTheCut();
        AiPlayer ai = c.Sim.AiOf(0)!;
        Assert.False(ai.Board.Hunting);
        Assert.True(ai.Board.DefendAll);
        Assert.True(MilitaryManager.WasCut(ai.Board));
    }

    /// <summary>The twin (the raid scene twice, hash-equal for 2,000 ticks) and a save between two thinks of the new behaviour that loads equal and plays the same 1,000 ticks.</summary>
    [Fact]
    public void Twin_AndASaveBetweenTwoThinks_FollowTheRun()
    {
        Simulation a = OnALeg(out int leg, out _), b = OnALeg(out _, out _);
        Assert.Equal(a.StateHash(), b.StateHash());
        foreach (Simulation s in new[] { a, b })
        {
            (int hx, int hy) = HallCell(s.AiOf(0)!);
            Raider(s, "whirlwind_raider", hx, hy + 4, billet: false);
        }
        NextThink(a);
        NextThink(b);
        Assert.Equal(leg, a.AiOf(0)!.Board.HuntSweep);
        a.Tick();
        b.Tick();
        byte[] bytes = SaveTestRun.Save(a);
        Simulation load = SaveTestRun.Load(s_data.Value, bytes);
        Assert.Equal(bytes, SaveTestRun.Save(load));
        SaveTestRun.AssertSameState(a, load, "between two thinks of the raid");
        for (int t = 0; t < 2000; t++)
        {
            a.Tick();
            b.Tick();
            if (t < 1000) load.Tick();
            Assert.True(a.StateHash() == b.StateHash(), $"twins diverged at tick {a.TickNumber}");
            if (t < 1000) Assert.True(a.StateHash() == load.StateHash(), $"the load diverged at tick {a.TickNumber}");
        }
    }
}
