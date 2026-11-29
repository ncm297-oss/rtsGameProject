using System.Numerics;
using Rts.Sim.Ai;
using Rts.Sim.Combat;
using Rts.Sim.Commands;
using Rts.Sim.Data;
using Rts.Sim.Economy;
using Rts.Sim.Entities;
using static Rts.Sim.Tests.AbilityScenes;
using static Rts.Sim.Tests.CombatScenes;
using static Rts.Sim.Tests.SummonedSlotScenes;

namespace Rts.Sim.Tests;

/// <summary>
/// M8-6 criterion 2 (Request 56 G6): a summon of a <c>"slot": "summoned"</c> type on test data. The units appear, fight, take
/// their owner's techs, cost nothing, take no population and expire at their lifetime (all keyed on
/// <see cref="UnitStore.IsSummoned"/>, as for a summoned template unit); the Train command refuses the type
/// (<see cref="TrainError.NotTrainedHere"/>); a computer player that sees 20 of them leaves its counter memory unchanged,
/// and the same seat seeing 20 of a template type counts them, as today.
/// </summary>
public class SummonedSlotTests
{
    private static GameData D => SummonedSlotScenes.Data;

    private static Simulation Sim(bool combat = false, int units = 64) =>
        TestSim.Explored(new Simulation(new SimConfig(1, 2, units, 512) { Data = D, Combat = combat }, LocalMovementTests.Flat(48)));

    private static int Slot(string key) => TeleportScenes.Slot(D, Mage(D), key);

    [Fact]
    public void ThreeWraithsAppear_FreeAndWithoutPopulation_AndExpireAtTheirLifetime()
    {
        Simulation sim = Sim();
        World w = sim.World;
        UnitStore u = w.Units;
        Vector2 p = At(sim, 20, 20);
        EntityHandle mage = Place(sim, 0, Mage(D), p);
        sim.Tick();
        int halfPop = w.HalfPop[0], gold = w.Gold[0], wood = w.Wood[0], losses = w.Losses[0];
        sim.Enqueue(Command.UseAbility(0, mage, Slot(SummonWraiths), p));
        int resolve = TickOf(sim, mage, resolved: true);
        List<EntityHandle> wraiths = SummonTests.Summoned(w);
        Assert.Equal(3, wraiths.Count);
        foreach (EntityHandle h in wraiths)
        {
            Assert.Equal((0, WraithType(D)), (u.Owner[h.Index], u.TypeId[h.Index]));
            Assert.Equal(40, u.Hp[h.Index]);
            Assert.Equal(resolve + 400, u.ExpiresAtTick[h.Index]);
            Assert.True(u.IsSummoned(h.Index));
        }
        Assert.Equal((halfPop, gold, wood), (w.HalfPop[0], w.Gold[0], w.Wood[0]));
        while (sim.TickNumber <= resolve + 400) sim.Tick();
        Assert.All(wraiths, h => Assert.False(u.IsAlive(h)));
        Assert.Equal(0, u.SummonedUnits);
        Assert.Equal(losses, w.Losses[0]); // an expiry is no loss
        Assert.Equal(halfPop, w.HalfPop[0]);
    }

    [Fact]
    public void TheWraiths_TakeTheirOwnersTechs()
    {
        Simulation sim = Sim();
        World w = sim.World;
        UnitStore u = w.Units;
        w.Techs.Set(0, D.FindTech(Tech), true); // +10 hp for zz_test_wraith (its units list names it)
        EntityHandle mage = Place(sim, 0, Mage(D), At(sim, 20, 20));
        EntityHandle other = Place(sim, 1, Mage(D), At(sim, 35, 20)); // player 1 lacks the tech
        sim.Tick();
        sim.Enqueue(Command.UseAbility(0, mage, Slot(SummonWraiths), At(sim, 20, 20)));
        sim.Enqueue(Command.UseAbility(1, other, Slot(SummonWraiths), At(sim, 35, 20)));
        TickOf(sim, mage, resolved: true);
        List<EntityHandle> wraiths = SummonTests.Summoned(w);
        Assert.Equal(6, wraiths.Count);
        foreach (EntityHandle h in wraiths) Assert.Equal(u.Owner[h.Index] == 0 ? 50 : 40, u.Hp[h.Index]);
        Assert.Equal(10f, w.Techs.Bonus(0, WraithType(D), TechStat.Hp));
    }

    [Fact]
    public void TheWraiths_Fight()
    {
        Simulation sim = Sim(combat: true);
        World w = sim.World;
        UnitStore u = w.Units;
        Vector2 p = At(sim, 20, 20);
        EntityHandle mage = Place(sim, 0, Mage(D), p);
        u.Hold[mage.Index] = true;
        sim.Tick();
        sim.Enqueue(Command.UseAbility(0, mage, Slot(SummonWraiths), p));
        TickOf(sim, mage, resolved: true);
        EntityHandle foe = Place(sim, 1, Laborer, p + new Vector2(0f, 3f));
        u.Hold[foe.Index] = true;
        u.Hp[foe.Index] = 10_000;
        foreach (EntityHandle h in SummonTests.Summoned(w)) sim.Enqueue(Command.Attack(0, h, foe, false));
        int hp = u.Hp[foe.Index];
        RunUntil(sim, () => u.Hp[foe.Index] < hp, 200);
        Assert.True(u.Hp[foe.Index] < hp, "the wraiths never struck");
        Assert.Contains(SummonTests.Summoned(w), h => u.Target[h.Index] == foe);
    }

    [Fact]
    public void TheTrainCommand_RefusesTheType_AtEveryBuilding()
    {
        Simulation sim = Sim();
        World w = sim.World;
        int wraith = WraithType(D);
        int malazan = D.FindFaction("malazan");
        var slots = new List<int>();
        var inside = new List<Vector2>();
        int x = 2;
        foreach (BuildingDef b in D.Buildings.Where(b => b.Faction == malazan))
        {
            slots.Add(TowerTests.PlaceBuilding(sim, 0, b.Id, x, 2).Index);
            inside.Add(w.NavGrid.CellCenter(x, 2));
            x += b.FootprintWidth + 1;
        }
        w.Techs.Set(0, D.FindTech(Tech), true);
        w.Techs.Set(0, D.AgeTechs[0], true);
        foreach (int s in slots)
        {
            Assert.False(w.CanTrain(0, s, wraith, out TrainError why));
            Assert.Equal(TrainError.NotTrainedHere, why);
        }
        int gold = w.Gold[0], wood = w.Wood[0];
        var refused = new List<int>();
        sim.RefusedForTests = (c, why, detail) =>
        {
            if (c.Kind == CommandKind.Train) refused.Add(detail);
        };
        foreach (Vector2 at in inside) sim.Enqueue(Command.Train(0, at, wraith));
        for (int t = 0; t < 5; t++) sim.Tick();
        Assert.Equal(Enumerable.Repeat((int)TrainError.NotTrainedHere, slots.Count), refused);
        foreach (int s in slots) Assert.Equal(0, w.Buildings.QueueCount[s]);
        Assert.Equal((gold, wood), (w.Gold[0], w.Wood[0]));
    }

    /// <summary>
    /// The draw rule's "can still train" leaves a summoned-slot type out: a broke seat with a worker and a barracks but no gold,
    /// wood or anything left to gather cannot train, as on shipped data (red before M8-6's fix: the Wraith's zero cost made
    /// every Malazan seat "always able to train", so a passive match with it could never draw).
    /// </summary>
    [Fact]
    public void CanStillTrain_LeavesTheSummonedTypeOut()
    {
        foreach (GameData d in new[] { TestSim.Data, D })
        {
            var sim = new Simulation(new SimConfig(1, 2, 16, 64) { Data = d }, LocalMovementTests.Flat(48));
            Place(sim, 0, d.FindUnit("malazan_laborer"), At(sim, 10, 10));
            TowerTests.PlaceBuilding(sim, 0, d.FindBuilding("malazan_barracks"), 20, 20);
            BuildMaps.SetTotals(sim, 0, 0, 0);
            Assert.False(sim.World.CanStillTrain(0), d == D ? "test data" : "shipped data");
            BuildMaps.SetTotals(sim, 0, 1000, 1000);
            Assert.True(sim.World.CanStillTrain(0));
        }
    }

    /// <summary>The counter memory: 20 enemy Wraiths seen leave it as it was; 20 enemy Heavy Infantry (line) are counted, as today.</summary>
    [Theory]
    [InlineData(AiDifficulty.Easy)]
    [InlineData(AiDifficulty.Normal)]
    [InlineData(AiDifficulty.Hard)]
    public void AnAiSeat_Seeing20SummonedSlotUnits_KeepsItsCounterMemory_AndCounts20TemplateUnits(AiDifficulty difficulty)
    {
        (int[] count, int[] tick) Seen(string key)
        {
            PlayerSeat[] seats = { new(D.FindFaction("whirlwind"), SeatController.Ai, difficulty), new(D.FindFaction("malazan"), SeatController.Human, difficulty) };
            Simulation sim = AiScenes.Flat(seats, D);
            AiPlayer ai = sim.AiOf(0)!;
            int think = ai.ThinkTicks;
            do sim.Tick(); while ((sim.TickNumber - 1) % think != 0);
            int[] before = (int[])ai.Board.SeenSlotCount.Clone();
            Assert.All(before, c => Assert.Equal(0, c));
            Vector2 far = new(84f, 12f);
            for (int k = 0; k < 20; k++)
            {
                EntityHandle h = Place(sim, 1, D.FindUnit(key), far + new Vector2(1.2f * (k % 5), 1.2f * (k / 5)));
                sim.World.Fog.Reveal(h, 0, sim.TickNumber + think);
            }
            do sim.Tick(); while ((sim.TickNumber - 1) % think != 0);
            return ((int[])ai.Board.SeenSlotCount.Clone(), (int[])ai.Board.SeenSlotTick.Clone());
        }

        (int[] wraithCount, int[] wraithTick) = Seen(Wraith);
        Assert.All(wraithCount, c => Assert.Equal(0, c));
        Assert.All(wraithTick, t => Assert.Equal(0, t));
        Assert.Equal(Blackboard.SlotCount, wraithCount.Length);

        (int[] lineCount, _) = Seen(HeavyKey);
        Assert.Equal(20, lineCount[(int)UnitSlot.Line]);
        Assert.Equal(20, lineCount.Sum());
    }
}
