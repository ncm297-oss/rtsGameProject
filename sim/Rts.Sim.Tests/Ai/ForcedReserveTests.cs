using System.Text.Json.Nodes;
using Rts.Sim.Ai;
using Rts.Sim.Commands;
using Rts.Sim.Data;
using Rts.Sim.Economy;
using Rts.Sim.Entities;
using Rts.Sim.ViewApi;
using Xunit.Abstractions;

namespace Rts.Sim.Tests;

/// <summary>
/// M6-SH4 A criterion 1 (BUG-1933; docs/01 2026-11-29 (b) (1), docs/03 "Implementation (M6-SH4)" A): a computer player that
/// has attacked, has workers and no building that trains soldiers saves for one. The scene (the flat map, a Normal AI seat
/// that has sent one wave, nine workers, its hall, a small drop-off, no army building, Age II, 200 gold and no wood, the build
/// order a house, the infantry hall, the forge and the watch tower, all due at once): the wood comes in a load at a time;
/// no other Build (the house step written first, the forge, the tower, the economy's own house) is sent while the bank is
/// under the infantry hall's price plus that build's, the hall's Build goes at the first think the bank can pay it, and then
/// the seat spends as before. The rows read only the command log, the bank and <see cref="AiPlayer.ReserveStep"/>, so the
/// file runs unchanged on the base 47efdca2: the cure rows are red there (the house is bought at 50 wood), the guards green.
/// The rows that read the new members are in <c>ForcedReserveSeamTests</c>.
/// </summary>
public class ForcedReserveTests
{
    private readonly ITestOutputHelper _out;

    public ForcedReserveTests(ITestOutputHelper output) => _out = output;

    internal static string Key(string faction, BuildingSlot slot) => AiScenes.BuildingKey(faction, slot);

    /// <summary>The shipped data with <paramref name="faction"/>'s every opening playing <paramref name="order"/>, Normal's slack 0; <paramref name="extra"/> edits more.</summary>
    internal static GameData Data(string faction, JsonArray order, Action<TestDataDir>? extra = null) => AiScenes.DataWith(dir =>
    {
        dir.EditJson($"factions/{faction}/ai.json", root =>
        {
            foreach (JsonNode? o in root["openings"]!.AsArray()) AiScenes.SetBuildOrder(o, order.DeepClone());
            root["difficulties"]!["normal"]!["buildOrderSlack"] = 0; // due from the first think
        });
        extra?.Invoke(dir);
    });

    /// <summary>The criterion's list: the house first (written before the army building), the infantry hall, the forge, the watch tower.</summary>
    internal static JsonArray StandardOrder(string f) => AiScenes.BuildOrder(
        ("time", 0, "build", Key(f, BuildingSlot.House), 0), ("time", 0, "build", Key(f, BuildingSlot.InfantryHall), 0),
        ("time", 0, "build", Key(f, BuildingSlot.Forge), 0), ("time", 0, "build", Key(f, BuildingSlot.WatchTower), 0));

    private static readonly Lazy<GameData> s_malazan = new(() => Data("malazan", StandardOrder("malazan")));
    private static readonly Lazy<GameData> s_whirlwind = new(() => Data("whirlwind", StandardOrder("whirlwind")));
    private static readonly Lazy<GameData> s_teblor = new(() => Data("teblor", StandardOrder("teblor")));

    internal static GameData Standard(string f) => f switch { "malazan" => s_malazan.Value, "whirlwind" => s_whirlwind.Value, _ => s_teblor.Value };

    /// <summary>The infantry hall alone: any house Build is the economy's own house rule's.</summary>
    private static readonly Lazy<GameData> s_hallOnly = new(() => Data("malazan", AiScenes.BuildOrder(("time", 0, "build", "malazan_barracks", 0))));

    /// <summary>
    /// The scene: <paramref name="faction"/> seat 0 (Normal AI) on the flat map with nine workers (the hall's 10 pop within
    /// <c>ai.houseWhenPopWithin</c>, so the house rule wants a house), its hall, a finished small drop-off by the forest, Age II
    /// granted, <paramref name="waves"/> waves sent, the bank set. Player 1 a human of the other faction.
    /// </summary>
    internal static Simulation Scene(GameData data, string faction, int waves, int gold, int wood, bool depot = true)
    {
        int f = data.FindFaction(faction);
        PlayerSeat[] seats = { new(f, SeatController.Ai, AiDifficulty.Normal), new(f == 0 ? 1 : 0, SeatController.Human, AiDifficulty.Normal) };
        Simulation sim = AiScenes.Flat(seats, data, workers: 9);
        World w = sim.World;
        if (depot) Assert.True(w.Buildings.Spawn(0, StartBase.BuildingOfSlot(data, f, BuildingSlot.Camp), 36 * AiScenes.FlatSize + 16, out _));
        ProductionSystem.Researched(w, 0, data.FindTech("age_ii"));
        w.Ledger.Gold[0] = gold;
        w.Ledger.Wood[0] = wood;
        sim.AiOf(0)!.Board.WavesStarted = waves;
        return sim;
    }

    /// <summary>One command sent, with what was left this think before it was paid.</summary>
    internal readonly record struct Sent(Command C, int Gold, int Wood);

    /// <summary>A think: its tick and the bank at its start.</summary>
    internal readonly record struct Thought(int Tick, int Gold, int Wood, int ReserveStep);

    internal static (List<Sent> Sends, List<Thought> Thinks) Record(Simulation sim)
    {
        AiPlayer ai = sim.AiOf(0)!;
        var sends = new List<Sent>();
        var thinks = new List<Thought>();
        ai.SentForTests = c => sends.Add(new Sent(c, ai.Gold, ai.Wood));
        ai.ThoughtForTests = a => thinks.Add(new Thought(a.Now, a.View.Gold, a.View.Wood, a.ReserveStep));
        return (sends, thinks);
    }

    internal static string Builds(GameData d, List<Sent> sends) => string.Join(", ", sends.Where(s => s.C.Kind is CommandKind.Build or CommandKind.Train).Select(s =>
        $"{s.C.Kind}:{(s.C.Kind == CommandKind.Train ? d.Units[s.C.TypeId].Key : d.Buildings[s.C.TypeId].Key)}@{s.C.Tick} ({s.Gold}/{s.Wood})"));

    /// <summary>Ticks <paramref name="sim"/> until <paramref name="until"/> holds, at most <paramref name="max"/> ticks.</summary>
    private static void RunUntil(Simulation sim, Func<bool> until, int max)
    {
        for (int t = 0; t < max && !until(); t++) sim.Tick();
    }

    /// <summary>
    /// Criterion 1, per shipped faction on shipped prices (red on the base 47efdca2: the house step and the house rule pay at
    /// 50 wood): nothing else is built while the bank is under the infantry hall's price plus that build's; the hall's Build
    /// goes at the first think whose bank pays it; within 2,000 ticks after it another Build is sent (it spends as before).
    /// </summary>
    [Theory]
    [InlineData("malazan")]
    [InlineData("whirlwind")]
    [InlineData("teblor")]
    public void AttackedNoArmyBuilding_HoldsTheWood_BuildsTheArmyBuildingAtTheFirstThinkThatPays_ThenSpends(string faction)
    {
        GameData d = Standard(faction);
        Simulation sim = Scene(d, faction, waves: 1, gold: 200, wood: 0);
        int f = d.FindFaction(faction), hallType = StartBase.BuildingOfSlot(d, f, BuildingSlot.InfantryHall);
        BuildingDef hall = d.Buildings[hallType];
        (List<Sent> sends, List<Thought> thinks) = Record(sim);
        int hallAt = -1;
        RunUntil(sim, () =>
        {
            if (hallAt < 0 && sends.Any(s => s.C.Kind == CommandKind.Build && s.C.TypeId == hallType)) hallAt = sim.TickNumber;
            return hallAt >= 0 && sim.TickNumber > hallAt + 2_000;
        }, 12_000);
        _out.WriteLine($"{faction}: {Builds(d, sends)}");
        Sent hallSend = sends.FirstOrDefault(s => s.C.Kind == CommandKind.Build && s.C.TypeId == hallType);
        Assert.True(hallSend.C.Kind == CommandKind.Build, $"{faction}: no Build of {hall.Key} in 12,000 ticks");
        foreach (Sent s in sends.Where(s => s.C.Kind == CommandKind.Build && s.C.Tick < hallSend.C.Tick))
        {
            BuildingDef b = d.Buildings[s.C.TypeId];
            Assert.True(b.CostWood == 0 || s.Wood - b.CostWood >= hall.CostWood, $"{faction}: {b.Key} at {s.C.Tick} paid at {s.Gold}/{s.Wood}, under {hall.Key}'s {hall.CostWood} wood plus its {b.CostWood}");
            Assert.True(b.CostGold == 0 || s.Gold - b.CostGold >= hall.CostGold, $"{faction}: {b.Key} at {s.C.Tick} paid at {s.Gold}/{s.Wood}, under {hall.Key}'s gold plus its");
        }
        Thought payable = thinks.First(t => t.Gold >= hall.CostGold && t.Wood >= hall.CostWood);
        _out.WriteLine($"{faction}: first think that pays {hall.Key}: {payable.Tick} ({payable.Gold}/{payable.Wood}); its Build applies at {hallSend.C.Tick}");
        Assert.Equal(payable.Tick + 1, hallSend.C.Tick);
        Assert.Contains(sends, s => s.C.Kind == CommandKind.Build && s.C.Tick > hallSend.C.Tick && s.C.TypeId != hallType);
    }

    /// <summary>
    /// Criterion 1: the economy's own house waits (red on the base): the list is the infantry hall alone, the population within
    /// the house rule's margin, so every house Build is the rule's; none is sent while the bank is under 150 + 50 wood, and
    /// the Barracks goes first.
    /// </summary>
    [Fact]
    public void TheEconomysOwnHouse_Waits()
    {
        GameData d = s_hallOnly.Value;
        Simulation sim = Scene(d, "malazan", waves: 1, gold: 200, wood: 0);
        int barracks = d.FindBuilding("malazan_barracks"), billet = d.FindBuilding("malazan_billet");
        (List<Sent> sends, _) = Record(sim);
        RunUntil(sim, () => sends.Any(s => s.C.Kind == CommandKind.Build && s.C.TypeId == barracks), 12_000);
        _out.WriteLine(Builds(d, sends));
        AiPlayer ai = sim.AiOf(0)!;
        Assert.True(ai.View.HalfPopCap - ai.View.HalfPop <= ai.Rules.HouseHalfPopMargin, "precondition: the house rule wants a house");
        Assert.Contains(sends, s => s.C.Kind == CommandKind.Build && s.C.TypeId == barracks);
        Assert.DoesNotContain(sends, s => s.C.Kind == CommandKind.Build && s.C.TypeId == billet && s.Wood < 200);
    }

    // ---------- guards, green on the base ----------

    /// <summary>Guard: the same seat with no wave sent (<c>WavesStarted</c> 0) buys its house at 50 wood as before.</summary>
    [Fact]
    public void Guard_NoWaveSent_BuysTheHouseAsBefore()
    {
        GameData d = s_malazan.Value;
        Simulation sim = Scene(d, "malazan", waves: 0, gold: 200, wood: 0);
        int billet = d.FindBuilding("malazan_billet");
        (List<Sent> sends, _) = Record(sim);
        RunUntil(sim, () => sends.Any(s => s.C.Kind == CommandKind.Build && s.C.TypeId == billet), 8_000);
        _out.WriteLine(Builds(d, sends));
        Assert.Contains(sends, s => s.C.Kind == CommandKind.Build && s.C.TypeId == billet && s.Wood < 200);
    }

    /// <summary>Guard: a seat with an army-building site is not forced: the house is bought at 50 wood.</summary>
    [Fact]
    public void Guard_AnArmyBuildingSite_IsNotForced()
    {
        GameData d = s_malazan.Value;
        Simulation sim = Scene(d, "malazan", waves: 1, gold: 200, wood: 0);
        Assert.True(sim.World.Buildings.Spawn(0, d.FindBuilding("malazan_crossbow_range"), 46 * AiScenes.FlatSize + 4, out _, site: true));
        int billet = d.FindBuilding("malazan_billet");
        (List<Sent> sends, _) = Record(sim);
        RunUntil(sim, () => sends.Any(s => s.C.Kind == CommandKind.Build && s.C.TypeId == billet), 8_000);
        _out.WriteLine(Builds(d, sends));
        Assert.Contains(sends, s => s.C.Kind == CommandKind.Build && s.C.TypeId == billet && s.Wood < 200);
    }

    /// <summary>Guard: a seat with no worker names no reserve (twenty thinks).</summary>
    [Fact]
    public void Guard_NoWorker_NoReserve()
    {
        GameData d = s_malazan.Value;
        Simulation sim = Scene(d, "malazan", waves: 1, gold: 0, wood: 100); // no gold: the worker floor trains no Laborer
        World w = sim.World;
        for (int i = 0; i < w.Units.Capacity; i++)
            if (w.Units.Alive[i] && w.Units.Owner[i] == 0) w.Units.Free(new EntityHandle(i, w.Units.Generation[i]));
        (List<Sent> sends, List<Thought> thinks) = Record(sim);
        for (int t = 0; t < 20 * sim.AiOf(0)!.ThinkTicks; t++) sim.Tick();
        _out.WriteLine(Builds(d, sends));
        Assert.All(thinks, t => Assert.Equal(-1, t.ReserveStep));
    }

    /// <summary>Guard: a <c>noReserve</c> army-building step is never the reserved step (the next one is: <c>ForcedReserveSeamTests</c>).</summary>
    [Fact]
    public void Guard_ANoReserveArmyBuildingStep_IsNeverNamed()
    {
        GameData d = NoReserveData.Value;
        Simulation sim = Scene(d, "malazan", waves: 1, gold: 200, wood: 0);
        (_, List<Thought> thinks) = Record(sim);
        for (int t = 0; t < 20 * sim.AiOf(0)!.ThinkTicks; t++) sim.Tick();
        Assert.All(thinks, t => Assert.NotEqual(1, t.ReserveStep));
    }

    /// <summary>
    /// Guard: a <c>throughReserve</c> train step spends through the reserve: the Barracks priced 100 gold / 150 wood in a test
    /// copy (so the reserve holds gold), a Laborer train step marked <c>throughReserve</c>, 120 gold: the Laborer is trained.
    /// </summary>
    [Fact]
    public void Guard_AThroughReserveTrainStep_SpendsThroughIt()
    {
        GameData d = GoldBarracks(throughReserve: true).Value;
        Simulation sim = Scene(d, "malazan", waves: 1, gold: 120, wood: 0);
        (List<Sent> sends, _) = Record(sim);
        for (int t = 0; t < 3 * sim.AiOf(0)!.ThinkTicks; t++) sim.Tick();
        _out.WriteLine(Builds(d, sends));
        Assert.Contains(sends, s => s.C.Kind == CommandKind.Train && s.C.TypeId == d.FindUnit("malazan_laborer"));
    }

    /// <summary>Guard: with no hall the hall comes first (<c>HallFirst</c>): the first Build is the Keep, and no Barracks Build at that think.</summary>
    [Fact]
    public void Guard_NoHall_TheHallComesFirst()
    {
        GameData d = s_malazan.Value;
        Simulation sim = Scene(d, "malazan", waves: 1, gold: 400, wood: 400);
        FreeOwn(sim, d.FindBuilding("malazan_garrison_keep"));
        (List<Sent> sends, _) = Record(sim);
        for (int t = 0; t < 3 * sim.AiOf(0)!.ThinkTicks; t++) sim.Tick();
        _out.WriteLine(Builds(d, sends));
        Sent first = sends.First(s => s.C.Kind == CommandKind.Build);
        Assert.Equal(d.FindBuilding("malazan_garrison_keep"), first.C.TypeId);
        Assert.DoesNotContain(sends, s => s.C.Kind == CommandKind.Build && s.C.Tick == first.C.Tick && s.C.TypeId == d.FindBuilding("malazan_barracks"));
    }

    /// <summary>Guard: a seat with no finished drop-off still builds its small drop-off (M6-S15 A2) under the rule: no Keep, no Depot, 0 / 80: the Depot first.</summary>
    [Fact]
    public void Guard_NoDropOff_StillBuildsTheSmallDropOff()
    {
        GameData d = s_malazan.Value;
        Simulation sim = Scene(d, "malazan", waves: 1, gold: 0, wood: 80, depot: false);
        FreeOwn(sim, d.FindBuilding("malazan_garrison_keep"));
        (List<Sent> sends, _) = Record(sim);
        for (int t = 0; t < 3 * sim.AiOf(0)!.ThinkTicks; t++) sim.Tick();
        _out.WriteLine(Builds(d, sends));
        Assert.Equal(d.FindBuilding("malazan_depot"), sends.First(s => s.C.Kind == CommandKind.Build).C.TypeId);
    }

    private static readonly Lazy<GameData> s_ordinary = new(() => Data("malazan",
        AiScenes.BuildOrder(("time", 0, "build", "malazan_crossbow_range", 0), ("time", 0, "build", "malazan_billet", 0)),
        dir => dir.EditJson("factions/malazan/ai.json", root =>
        {
            foreach (JsonNode? o in root["openings"]!.AsArray()) o!["attack"] = new JsonObject { ["minArmyPop"] = 1, ["minArmyCost"] = 0 };
        })));

    /// <summary>
    /// Guard: an ordinary reserve (a Barracks standing, a Heavy Infantry for the gate, so <c>MayReserve</c> names the Crossbow
    /// Range) still lets a build step pay from the whole bank: 0 / 60, the Billet is built at the first think.
    /// </summary>
    [Fact]
    public void Guard_AnOrdinaryReserve_LetsBuildStepsPayFromTheWholeBank()
    {
        GameData d = s_ordinary.Value;
        Simulation sim = Scene(d, "malazan", waves: 1, gold: 0, wood: 60);
        World w = sim.World;
        Assert.True(w.Buildings.Spawn(0, d.FindBuilding("malazan_barracks"), 40 * AiScenes.FlatSize + 4, out _));
        w.Units.Hold[CombatScenes.Place(sim, 0, d.FindUnit("malazan_heavy_infantry"), w.NavGrid.CellCenter(14, 26)).Index] = true;
        (List<Sent> sends, List<Thought> thinks) = Record(sim);
        for (int t = 0; t < 2 * sim.AiOf(0)!.ThinkTicks; t++) sim.Tick();
        _out.WriteLine(Builds(d, sends));
        Assert.Equal(0, thinks[0].ReserveStep);
        Assert.Contains(sends, s => s.C.Kind == CommandKind.Build && s.C.TypeId == d.FindBuilding("malazan_billet") && s.C.Tick == thinks[0].Tick + 1);
    }

    /// <summary>The house, the Barracks marked <c>noReserve</c>, the Crossbow Range: the Range is the step named.</summary>
    internal static readonly Lazy<GameData> NoReserveData = new(() =>
    {
        JsonArray order = AiScenes.BuildOrder(("time", 0, "build", "malazan_billet", 0), ("time", 0, "build", "malazan_barracks", 0),
            ("time", 0, "build", "malazan_crossbow_range", 0));
        order[1]!["noReserve"] = true;
        return Data("malazan", order);
    });

    private static readonly Lazy<GameData> s_goldThrough = new(() => MakeGoldBarracks(true));
    private static readonly Lazy<GameData> s_goldHeld = new(() => MakeGoldBarracks(false));

    /// <summary>A Laborer train step (with or without <c>throughReserve</c>) then the Barracks, priced 100 gold / 150 wood in the test copy so the reserve holds gold.</summary>
    internal static Lazy<GameData> GoldBarracks(bool throughReserve) => throughReserve ? s_goldThrough : s_goldHeld;

    private static GameData MakeGoldBarracks(bool through)
    {
        JsonArray order = AiScenes.BuildOrder(("time", 0, "train", "malazan_laborer", 1), ("time", 0, "build", "malazan_barracks", 0));
        if (through) order[0]!["throughReserve"] = true;
        return Data("malazan", order, dir => PriceBarracks(dir, 100, 150));
    }

    internal static void PriceBarracks(TestDataDir dir, int gold, int wood) => dir.EditJson("factions/malazan/buildings.json", root =>
    {
        foreach (JsonNode? b in root["buildings"]!.AsArray())
            if ((string?)b!["id"] == "malazan_barracks") b["cost"] = new JsonObject { ["gold"] = gold, ["wood"] = wood };
    });

    internal static void FreeOwn(Simulation sim, int type)
    {
        World w = sim.World;
        for (int k = 0; k < w.Buildings.Capacity; k++)
            if (w.Buildings.Alive[k] && w.Buildings.Owner[k] == 0 && w.Buildings.TypeId[k] == type) Assert.True(w.Buildings.Free(w.Buildings.HandleOf(k)));
    }
}
