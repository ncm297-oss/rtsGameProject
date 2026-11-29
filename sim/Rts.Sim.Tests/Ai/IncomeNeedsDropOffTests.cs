using System.Text.Json.Nodes;
using Rts.Sim.Ai;
using Rts.Sim.Commands;
using Rts.Sim.Data;
using Rts.Sim.Entities;
using Rts.Sim.Tests.Save;
using Rts.Sim.ViewApi;
using Xunit.Abstractions;

namespace Rts.Sim.Tests;

/// <summary>
/// M6-S16 A criterion 1 (BUG-1935; docs/01 2026-11-28 (d) (2), docs/03 "Implementation (M6-S16)" A): income needs somewhere
/// to deliver. An AI seat with no hall and no drop-off (and none being built), a bank one wood under its faction's small
/// drop-off (so M6-S15 A2 buys nothing), a gold mine it knows and its Laborers re-sent to it every think: its pick is short of
/// gold, and no gold can ever come home, so "can it ever pay" is now no and production trains the mix unit the bank pays
/// for; the seat with its one free army unit is starved. On the base 4f479090 the known mine (and the workers sent to it)
/// counted as income, so the seat waited for its pick for good: the first five rows were red there. The guards (a finished
/// drop-off, a drop-off site, 75 wood for the small drop-off) were green there.
/// </summary>
public class IncomeNeedsDropOffTests
{
    private readonly ITestOutputHelper _out;

    public IncomeNeedsDropOffTests(ITestOutputHelper output) => _out = output;

    /// <summary>Per shipped faction: the pick (short of gold in the scene's bank) and the mix unit the bank pays for, and the bank.</summary>
    private static (string Pick, string Pay, int Gold, int Wood) Shape(string faction) => faction switch
    {
        "malazan" => ("malazan_heavy_infantry", "malazan_crossbowman", 40, 74), // 54 / 20 and 36 / 45
        "whirlwind" => ("whirlwind_raider", "whirlwind_desert_archer", 40, 74), // 48 / 16 and 32 / 36
        _ => ("teblor_warrior", "teblor_javelin_thrower", 100, 74), // 120 / 30 and 70 / 50
    };

    private static GameData MixData(string faction)
    {
        (string pick, string pay, _, _) = Shape(faction);
        // The far house step of SpendWhatItHasTests' mix (no reserve), for every faction.
        string house = TestSim.Data.Buildings[StartBase.BuildingOfSlot(TestSim.Data, TestSim.Data.FindFaction(faction), BuildingSlot.House)].Key;
        return AiScenes.DataWithAi(faction, root =>
        {
            foreach (JsonNode? o in root["openings"]!.AsArray())
            {
                AiScenes.SetBuildOrder(o, AiScenes.BuildOrder(("time", 3600, "build", house, 0)));
                o!["compositions"] = new JsonArray(
                    new JsonObject { ["age"] = 1, ["units"] = new JsonObject { [pick] = 35, [pay] = 30 } },
                    new JsonObject { ["age"] = 2, ["units"] = new JsonObject { [pick] = 35, [pay] = 30 } });
            }
        });
    }

    private static readonly Lazy<GameData> s_malazan = new(() => MixData("malazan"));
    private static readonly Lazy<GameData> s_whirlwind = new(() => MixData("whirlwind"));
    private static readonly Lazy<GameData> s_teblor = new(() => MixData("teblor"));

    private static GameData Data(string faction) => faction switch { "malazan" => s_malazan.Value, "whirlwind" => s_whirlwind.Value, _ => s_teblor.Value };

    /// <summary>
    /// The bug's shape for <paramref name="faction"/>: the flat map unexplored, every gold mine emptied but one by seat 0's
    /// base, the producers of the pick and of the payable unit and two houses for room, the hall freed (no drop-off left), one
    /// held live unit of the payable type (so the pick is the other), the bank set. For Malazan this is exactly
    /// <see cref="SpendWhatItHasTests.Scene"/>'s <c>keepGold: true, noHall: true</c>.
    /// </summary>
    internal static Simulation Scene(string faction, out List<Command> log, int? wood = null)
    {
        GameData data = Data(faction);
        (string pick, string pay, int gold, int bankWood) = Shape(faction);
        if (faction == "malazan") return SpendWhatItHasTests.Scene(data, gold, wood ?? bankWood, out log, keepGold: true, noHall: true);
        int f = data.FindFaction(faction);
        PlayerSeat[] seats = { new(f, SeatController.Ai, AiDifficulty.Normal), new(f == 0 ? 1 : 0, SeatController.Human, AiDifficulty.Normal) };
        Simulation sim = AiScenes.Flat(seats, data, explored: false);
        World w = sim.World;
        bool kept = false;
        for (int i = 0; i < w.Resources.Capacity; i++)
        {
            if (!w.Resources.Alive[i] || data.Resources[w.Resources.TypeId[i]].Resource != ResourceKind.Gold) continue;
            if (!kept && w.Resources.Cell[i] % AiScenes.FlatSize < 32)
            {
                kept = true;
                continue;
            }
            w.Resources.Take(w.Resources.HandleOf(i), int.MaxValue);
        }
        UnitDef pickDef = data.Units[data.FindUnit(pick)], payDef = data.Units[data.FindUnit(pay)];
        Assert.True(w.Buildings.Spawn(0, pickDef.TrainedAtTypeId, 40 * AiScenes.FlatSize + 4, out _));
        Assert.True(w.Buildings.Spawn(0, payDef.TrainedAtTypeId, 46 * AiScenes.FlatSize + 4, out _));
        int house = StartBase.BuildingOfSlot(data, f, BuildingSlot.House), hall = StartBase.BuildingOfSlot(data, f, BuildingSlot.TownHall);
        Assert.True(w.Buildings.Spawn(0, house, 52 * AiScenes.FlatSize + 4, out _));
        Assert.True(w.Buildings.Spawn(0, house, 56 * AiScenes.FlatSize + 4, out _));
        for (int k = 0; k < w.Buildings.Capacity; k++)
            if (w.Buildings.Alive[k] && w.Buildings.Owner[k] == 0 && w.Buildings.TypeId[k] == hall) Assert.True(w.Buildings.Free(w.Buildings.HandleOf(k)));
        w.Units.Hold[CombatScenes.Place(sim, 0, payDef.Id, w.NavGrid.CellCenter(16, 26)).Index] = true;
        w.Ledger.Gold[0] = gold;
        w.Ledger.Wood[0] = wood ?? bankWood;
        log = AiScenes.Log(sim, 0);
        return sim;
    }

    private static void Thinks(Simulation sim, int n)
    {
        int think = sim.AiOf(0)!.ThinkTicks;
        for (int k = 0; k < n; k++)
            do sim.Tick(); while ((sim.TickNumber - 1) % think != 0);
    }

    private static string Sent(GameData d, List<Command> log) => string.Join(", ", log.Where(c => c.Kind is CommandKind.Train or CommandKind.Build).Select(c =>
        $"{c.Kind}:{(c.Kind == CommandKind.Train ? d.Units[c.TypeId].Key : d.Buildings[c.TypeId].Key)}@{c.Tick}"));

    private static int SmallDropOff(GameData d, int faction)
    {
        BuildingDef? best = null;
        foreach (BuildingDef b in d.Buildings)
            if (b.Faction == faction && b.DropOff && (best == null || b.CostGold < best.CostGold || b.CostGold == best.CostGold && b.CostWood < best.CostWood)) best = b;
        return best!.Id;
    }

    /// <summary>
    /// The bug's scene (and the same shape for a Whirlwind and a Teblor seat on shipped prices): the Train of the payable mix
    /// unit is sent within two thinks, the pick is not trained, and the seat's gatherers were sent to the mine (the "worker at
    /// it" term the gate covers).
    /// </summary>
    [Theory]
    [InlineData("malazan")]
    [InlineData("whirlwind")]
    [InlineData("teblor")]
    public void NoDropOffAndNoneItCanPay_AKnownMine_TrainsThePayableMixUnitWithinTwoThinks(string faction)
    {
        Simulation sim = Scene(faction, out List<Command> log);
        GameData d = sim.World.Data;
        (string pick, string pay, _, _) = Shape(faction);
        int pickId = d.FindUnit(pick), payId = d.FindUnit(pay), firstPick = -2;
        bool never = false;
        sim.AiOf(0)!.ThoughtForTests = a =>
        {
            if (firstPick != -2) return;
            firstPick = ProductionManager.Pick(a);
            never = a.PickNeverPayable();
        };
        Thinks(sim, 2);
        _out.WriteLine($"{faction}: first pick {(firstPick >= 0 ? d.Units[firstPick].Key : firstPick.ToString())}, never payable {never}; {Sent(d, log)}");
        Assert.Equal(pickId, firstPick);
        Assert.Equal(0, sim.World.Ledger.FinishedDropOffs[0]);
        Assert.Contains(log, c => c.Kind == CommandKind.Train && c.TypeId == payId);
        Assert.DoesNotContain(log, c => c.Kind == CommandKind.Train && c.TypeId == pickId);
    }

    /// <summary>The seat in that shape with <c>ai.starvedMinArmy</c> free army units (its one Crossbowman, held) is starved: the stamp is set at the first think.</summary>
    [Theory]
    [InlineData("malazan")]
    [InlineData("whirlwind")]
    [InlineData("teblor")]
    public void NoDropOffAndNoneItCanPay_AKnownMine_WithItsFreeArmy_IsStarved(string faction)
    {
        Simulation sim = Scene(faction, out _);
        AiPlayer ai = sim.AiOf(0)!;
        Assert.True(ai.Rules.StarvedMinArmy <= 1, "precondition: the scene's one army unit meets ai.starvedMinArmy");
        int stamp = -2, army = -1;
        ai.ThoughtForTests = a =>
        {
            if (stamp != -2) return;
            stamp = a.Board.StarvedSince;
            army = a.ArmyCount;
        };
        Thinks(sim, 1);
        _out.WriteLine($"{faction}: starved since {stamp}, army {army}");
        Assert.True(army >= ai.Rules.StarvedMinArmy);
        Assert.True(stamp >= 0, $"{faction}: not starved at the first think");
    }

    /// <summary>Guard (green on the base): the same seat with a finished drop-off of its own (a Depot) knows the mine as income and waits for its pick as today.</summary>
    [Fact]
    public void Guard_AFinishedDropOff_WaitsAsToday()
    {
        Simulation sim = Scene("malazan", out List<Command> log);
        World w = sim.World;
        Assert.True(w.Buildings.Spawn(0, w.Data.FindBuilding("malazan_depot"), 30 * AiScenes.FlatSize + 30, out _));
        Thinks(sim, 4);
        _out.WriteLine(Sent(w.Data, log));
        Assert.DoesNotContain(log, c => c.Kind == CommandKind.Train);
        Assert.Equal(-1, sim.AiOf(0)!.Board.StarvedSince);
    }

    /// <summary>Guard (green on the base): with a drop-off site of its own standing (somewhere to deliver once it is built), it waits for its pick as today.</summary>
    [Fact]
    public void Guard_ADropOffSite_WaitsAsToday()
    {
        Simulation sim = Scene("malazan", out List<Command> log);
        World w = sim.World;
        Assert.True(w.Buildings.Spawn(0, w.Data.FindBuilding("malazan_depot"), 30 * AiScenes.FlatSize + 30, out _, site: true));
        Thinks(sim, 4);
        _out.WriteLine(Sent(w.Data, log));
        Assert.DoesNotContain(log, c => c.Kind == CommandKind.Train);
        Assert.Equal(-1, sim.AiOf(0)!.Board.StarvedSince);
    }

    /// <summary>Guard (green on the base): with 75 wood (the Depot's price) it builds the small drop-off first, as M6-S15 A2 has it.</summary>
    [Fact]
    public void Guard_WoodForTheSmallDropOff_BuildsItAsA2()
    {
        Simulation sim = Scene("malazan", out List<Command> log, wood: 75);
        GameData d = sim.World.Data;
        Thinks(sim, 2);
        _out.WriteLine(Sent(d, log));
        Command first = log.First(c => c.Kind is CommandKind.Build or CommandKind.Train);
        Assert.Equal(CommandKind.Build, first.Kind);
        Assert.Equal(SmallDropOff(d, d.FindFaction("malazan")), first.TypeId);
    }

    /// <summary>The determinism twin: the bug's scene twice, hash-equal every tick for 2,000 ticks.</summary>
    [Fact]
    public void Twin_SameHashes()
    {
        Simulation a = Scene("malazan", out _), b = Scene("malazan", out _);
        for (int t = 0; t < 2000; t++)
        {
            a.Tick();
            b.Tick();
            Assert.True(a.StateHash() == b.StateHash(), $"twins diverged at tick {a.TickNumber}");
        }
    }

    /// <summary>A save between two thinks of the new behaviour (after the Train) loads to the same state and plays the same 1,000 ticks.</summary>
    [Fact]
    public void ASaveBetweenTwoThinks_FollowsTheRun()
    {
        Simulation a = Scene("malazan", out List<Command> log);
        Thinks(a, 2);
        Assert.Contains(log, c => c.Kind == CommandKind.Train);
        a.Tick();
        Simulation load = SaveTestRun.Load(s_malazan.Value, SaveTestRun.Save(a));
        SaveTestRun.AssertSameState(a, load, "between two thinks");
        for (int t = 0; t < 1000; t++)
        {
            a.Tick();
            load.Tick();
            Assert.True(a.StateHash() == load.StateHash(), $"the load diverged at tick {a.TickNumber}");
        }
    }
}
