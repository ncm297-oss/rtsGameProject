using System.Text.Json.Nodes;
using Rts.Sim.Ai;
using Rts.Sim.Commands;
using Rts.Sim.Data;
using Rts.Sim.Economy;
using Rts.Sim.Entities;
using Rts.Sim.ViewApi;
using Xunit.Abstractions;

namespace Rts.Sim.Tests.QA;

/// <summary>
/// QA, M6-SH4 (session 2026-11-29-0917, tier full), the forced reserve (BUG-1933's cure) attacked on the Producer's QA focus
/// (1)-(3): does it fire where it should not, can it hold a seat or a match, and which Builds still go under it. The scene is
/// the developer's (<see cref="ForcedReserveTests.Scene"/>: the flat map, a seat with nine workers, its hall, a small drop-off,
/// no army building, Age II) unless a row says otherwise. Every row also runs <see cref="HoldWatch"/>, QA's own invariant:
/// while the forced reserve is named, no Build other than the reserved step's own is paid from under it, except a drop-off
/// (the far expansion's, which the decision leaves unheld).
/// </summary>
public class M6SH4QaTests
{
    private readonly ITestOutputHelper _out;

    public M6SH4QaTests(ITestOutputHelper output) => _out = output;

    /// <summary>
    /// QA's invariant on one AI seat: at each Build the seat sends while <see cref="AiPlayer.ForcedReserve"/> is named and the
    /// Build is not the reserved step's own building, the bank left this think minus the Build's price stays at or above the
    /// reserve in each kind the Build uses; drop-off Builds (the far expansion's) are counted, not checked. Also: the forced
    /// reserve is only ever named while its "when" holds (a wave sent, a worker, no own army building).
    /// </summary>
    internal sealed class HoldWatch
    {
        public readonly List<string> Violations = new();
        public int ForcedThinks, HeldBuildsChecked, DropOffBuildsUnheld, LongestForcedRun, FirstForced = -1;
        private int _run;

        public HoldWatch(AiPlayer ai, Action<AiPlayer>? alsoThought = null, Action<Command>? alsoSent = null)
        {
            GameData d = ai.Data;
            ai.SentForTests = c =>
            {
                alsoSent?.Invoke(c);
                if (c.Kind != CommandKind.Build || !ai.ForcedReserve || ai.ReserveStep < 0) return;
                if ((uint)c.TypeId >= (uint)d.Buildings.Length) return;
                if (ai.Steps[ai.ReserveStep].Target == c.TypeId) return;
                BuildingDef b = d.Buildings[c.TypeId];
                if (b.DropOff) { DropOffBuildsUnheld++; return; }
                HeldBuildsChecked++;
                if (b.CostWood > 0 && ai.Wood - b.CostWood < ai.ReserveWood || b.CostGold > 0 && ai.Gold - b.CostGold < ai.ReserveGold)
                    Violations.Add($"tick {ai.Now}: {b.Key} ({b.CostGold}/{b.CostWood}) sent at {ai.Gold}/{ai.Wood} under the forced reserve {ai.ReserveGold}/{ai.ReserveWood} (step {ai.ReserveStep})");
            };
            ai.ThoughtForTests = a =>
            {
                alsoThought?.Invoke(a);
                if (!a.ForcedReserve) { _run = 0; return; }
                if (FirstForced < 0) FirstForced = a.Now;
                ForcedThinks++;
                LongestForcedRun = Math.Max(LongestForcedRun, ++_run);
                if (a.Board.WavesStarted <= 0) Violations.Add($"tick {a.Now}: forced with WavesStarted {a.Board.WavesStarted}");
                if (a.WorkerCount == 0) Violations.Add($"tick {a.Now}: forced with no worker");
                for (int k = 0; k < a.OwnBuildingCount; k++)
                    if (a.TrainsArmy[a.OwnBuildingTypes[k]]) Violations.Add($"tick {a.Now}: forced while it owns {d.Buildings[a.OwnBuildingTypes[k]].Key}");
            };
        }

        public string Text => $"forced thinks {ForcedThinks} (first {FirstForced}, longest run {LongestForcedRun}), held Builds checked {HeldBuildsChecked}, drop-offs unheld {DropOffBuildsUnheld}, violations {Violations.Count}";
    }

    private static void Thinks(Simulation sim, int n)
    {
        int think = sim.AiOf(0)!.ThinkTicks;
        for (int k = 0; k < n; k++)
            do sim.Tick(); while ((sim.TickNumber - 1) % think != 0);
    }

    private static string Builds(GameData d, List<(Command C, int Gold, int Wood)> sends) =>
        string.Join(", ", sends.Where(s => s.C.Kind == CommandKind.Build).Select(s => $"{d.Buildings[s.C.TypeId].Key}@{s.C.Tick} ({s.Gold}/{s.Wood})"));

    // ---------- (1) does it fire where it should not ----------

    private static readonly Lazy<GameData> s_requiresUnmet = new(() => ForcedReserveTests.Data("malazan", ForcedReserveTests.StandardOrder("malazan"),
        dir => dir.EditJson("factions/malazan/buildings.json", root =>
        {
            foreach (JsonNode? b in root["buildings"]!.AsArray())
                if ((string?)b!["id"] == "malazan_barracks") b["requires"] = new JsonArray("malazan_engineers_yard");
        })));

    /// <summary>
    /// QA focus (2), "its <c>requires</c> unmet": the Barracks needs an Engineers' Yard the seat lacks (a test copy), so the one
    /// army-building step of the list can't be placed whatever the bank: no forced reserve is named in 30 thinks and the
    /// house is bought at 50 wood as on the base.
    /// </summary>
    [Fact]
    public void ArmyStepWhoseRequiresIsUnmet_IsNeverNamed_TheHouseIsBoughtAsBefore()
    {
        GameData d = s_requiresUnmet.Value;
        Simulation sim = ForcedReserveTests.Scene(d, "malazan", waves: 1, gold: 200, wood: 0);
        AiPlayer ai = sim.AiOf(0)!;
        var sends = new List<(Command C, int Gold, int Wood)>();
        var watch = new HoldWatch(ai, alsoSent: c => sends.Add((c, ai.Gold, ai.Wood)));
        int billet = d.FindBuilding("malazan_billet");
        Thinks(sim, 30);
        while (!sends.Any(s => s.C.Kind == CommandKind.Build && s.C.TypeId == billet) && sim.TickNumber < 8_000) sim.Tick();
        _out.WriteLine(Builds(d, sends) + "; " + watch.Text);
        Assert.Empty(watch.Violations);
        Assert.Equal(0, watch.ForcedThinks);
        Assert.Contains(sends, s => s.C.Kind == CommandKind.Build && s.C.TypeId == billet && s.Wood < 200);
    }

    /// <summary>
    /// QA focus (2), the no-node guard: every tree on the map cut away, 100 wood banked, the map not pre-explored (so the seat
    /// remembers no far forest that is in fact gone). The Barracks' 150 wood can never be filled, so it is not named
    /// (<c>Fillable</c>), and the 50-wood house is bought from the bank at once.
    /// </summary>
    [Fact]
    public void NoWoodNodeKnown_TheArmyStepIsNotNamed_TheHouseIsBought()
    {
        GameData d = ForcedReserveTests.Standard("malazan");
        int f = d.FindFaction("malazan");
        PlayerSeat[] seats = { new(f, SeatController.Ai, AiDifficulty.Normal), new(1, SeatController.Human, AiDifficulty.Normal) };
        Simulation sim = AiScenes.Flat(seats, d, workers: 9, explored: false);
        World w = sim.World;
        Assert.True(w.Buildings.Spawn(0, StartBase.BuildingOfSlot(d, f, BuildingSlot.Camp), 36 * AiScenes.FlatSize + 16, out _));
        ProductionSystem.Researched(w, 0, d.FindTech("age_ii"));
        w.Ledger.Gold[0] = 200;
        w.Ledger.Wood[0] = 100;
        sim.AiOf(0)!.Board.WavesStarted = 1;
        int cut = 0;
        for (int i = 0; i < w.Resources.Capacity; i++)
        {
            EntityHandle h = w.Resources.HandleOf(i);
            if (!w.Resources.IsAlive(h) || d.Resources[w.Resources.TypeId[i]].Resource != ResourceKind.Wood) continue;
            w.Resources.Take(h, int.MaxValue);
            cut++;
        }
        Assert.True(cut > 0);
        AiPlayer ai = sim.AiOf(0)!;
        var sends = new List<(Command C, int Gold, int Wood)>();
        bool knowsWood = false;
        var watch = new HoldWatch(ai, a => knowsWood |= a.KnowsNode(ResourceKind.Wood), c => sends.Add((c, ai.Gold, ai.Wood)));
        Thinks(sim, 10);
        _out.WriteLine($"cut {cut} trees; " + Builds(d, sends) + "; " + watch.Text);
        Assert.False(knowsWood, "precondition: the seat still knows a wood node");
        Assert.Empty(watch.Violations);
        Assert.Equal(0, watch.ForcedThinks);
        Assert.Contains(sends, s => s.C.Kind == CommandKind.Build && s.C.TypeId == d.FindBuilding("malazan_billet"));
    }

    // ---------- (2) can it hold a seat ----------

    /// <summary>
    /// QA focus (2), "the hall razed while the reserve stands (who wins: the hall)": the forced reserve is named for three
    /// thinks, then the Keep is razed and the bank set to 400 / 400. At the next think the Keep's Build is the first Build
    /// and the forced reserve is not named (HallFirst returned first); once the Keep site stands the Barracks follows (by
    /// 8,000 ticks), with the invariant held throughout.
    /// </summary>
    [Fact]
    public void HallRazedUnderTheForcedReserve_TheHallComesFirst_ThenTheArmyBuilding()
    {
        GameData d = ForcedReserveTests.Standard("malazan");
        Simulation sim = ForcedReserveTests.Scene(d, "malazan", waves: 1, gold: 200, wood: 0);
        AiPlayer ai = sim.AiOf(0)!;
        var sends = new List<(Command C, int Gold, int Wood)>();
        var forcedAt = new List<(int Tick, bool Forced, bool Hall)>();
        var watch = new HoldWatch(ai, a => forcedAt.Add((a.Now, a.ForcedReserve, a.HallReserved)), c => sends.Add((c, ai.Gold, ai.Wood)));
        Thinks(sim, 3);
        Assert.True(forcedAt[^1].Forced, "precondition: the forced reserve was named");
        int keep = d.FindBuilding("malazan_garrison_keep"), barracks = d.FindBuilding("malazan_barracks");
        ForcedReserveTests.FreeOwn(sim, keep);
        sim.World.Ledger.Gold[0] = 400;
        sim.World.Ledger.Wood[0] = 400;
        int razedAt = sim.TickNumber, firstThinkAfter = forcedAt.Count;
        while (!sends.Any(s => s.C.Kind == CommandKind.Build && s.C.TypeId == barracks) && sim.TickNumber < 8_000) sim.Tick();
        _out.WriteLine($"razed at {razedAt}; " + Builds(d, sends) + "; " + watch.Text);
        Assert.Empty(watch.Violations);
        Assert.False(forcedAt[firstThinkAfter].Forced, "the forced reserve was named at the think after the hall fell");
        (Command C, int Gold, int Wood) firstAfter = sends.First(s => s.C.Kind == CommandKind.Build && s.C.Tick > razedAt);
        Assert.Equal(keep, firstAfter.C.TypeId);
        Assert.Contains(sends, s => s.C.Kind == CommandKind.Build && s.C.TypeId == barracks && s.C.Tick > firstAfter.C.Tick);
    }

    private static readonly Lazy<GameData> s_twoArmySteps = new(() => ForcedReserveTests.Data("malazan", AiScenes.BuildOrder(
        ("time", 0, "build", "malazan_barracks", 0), ("time", 0, "build", "malazan_crossbow_range", 0), ("time", 0, "build", "malazan_billet", 0))));

    /// <summary>
    /// QA focus (2), "two army-building steps due": the Barracks then the Crossbow Range. The Barracks is the step named; once
    /// its Build is sent no think names the forced reserve again (its site stands, so the rule's "when" no longer holds): the
    /// Range is never the forced step, and the seat is not taxed twice.
    /// </summary>
    [Fact]
    public void TwoArmyStepsDue_TheFirstIsNamed_AndNoneAfterItsBuild()
    {
        GameData d = s_twoArmySteps.Value;
        Simulation sim = ForcedReserveTests.Scene(d, "malazan", waves: 1, gold: 200, wood: 0);
        AiPlayer ai = sim.AiOf(0)!;
        var sends = new List<(Command C, int Gold, int Wood)>();
        var thinks = new List<(int Tick, bool Forced, int Step)>();
        var watch = new HoldWatch(ai, a => thinks.Add((a.Now, a.ForcedReserve, a.ReserveStep)), c => sends.Add((c, ai.Gold, ai.Wood)));
        int barracks = d.FindBuilding("malazan_barracks");
        int sentAt = -1;
        while (sim.TickNumber < 12_000 && (sentAt < 0 || sim.TickNumber < sentAt + 2_000))
        {
            sim.Tick();
            if (sentAt < 0 && sends.Any(s => s.C.Kind == CommandKind.Build && s.C.TypeId == barracks)) sentAt = sim.TickNumber;
        }
        _out.WriteLine(Builds(d, sends) + "; " + watch.Text);
        Assert.True(sentAt > 0, "no Barracks Build in 12,000 ticks");
        Assert.Empty(watch.Violations);
        Assert.All(thinks.Where(t => t.Forced), t => Assert.Equal(0, t.Step));
        Assert.DoesNotContain(thinks, t => t.Forced && t.Tick >= sentAt);
    }

    /// <summary>
    /// QA focus (2), "a seat with one worker that dies": the seat's workers all but one are removed, no gold (no Laborer
    /// retrained): the forced reserve is named; the last worker removed, the next twenty thinks name no reserve at all.
    /// </summary>
    [Fact]
    public void TheLastWorkerDies_TheForcedReserveLetsGo()
    {
        GameData d = ForcedReserveTests.Standard("malazan");
        Simulation sim = ForcedReserveTests.Scene(d, "malazan", waves: 1, gold: 0, wood: 0);
        World w = sim.World;
        var mine = new List<EntityHandle>();
        for (int i = 0; i < w.Units.Capacity; i++)
            if (w.Units.Alive[i] && w.Units.Owner[i] == 0) mine.Add(new EntityHandle(i, w.Units.Generation[i]));
        for (int k = 1; k < mine.Count; k++) w.Units.Free(mine[k]);
        AiPlayer ai = sim.AiOf(0)!;
        var thinks = new List<(int Tick, bool Forced, int Step, int Workers)>();
        var watch = new HoldWatch(ai, a => thinks.Add((a.Now, a.ForcedReserve, a.ReserveStep, a.WorkerCount)));
        Thinks(sim, 2);
        Assert.True(thinks[^1].Forced && thinks[^1].Workers == 1, $"precondition: forced with one worker ({thinks[^1]})");
        w.Units.Free(mine[0]);
        int from = thinks.Count;
        Thinks(sim, 20);
        _out.WriteLine(watch.Text);
        Assert.Empty(watch.Violations);
        Assert.All(thinks.Skip(from), t => Assert.False(t.Forced || t.Step >= 0, $"tick {t.Tick}: forced {t.Forced}, step {t.Step}"));
    }

    /// <summary>
    /// QA focus (2), "the seat at its population cap with the house held back": ten workers on a 10-pop hall, no gold, wood
    /// a load at a time. The Barracks is built first (no Billet under 150 + 50 wood before it) and the house still follows
    /// within 6,000 ticks of it: the cap does not lock the seat.
    /// </summary>
    [Fact]
    public void AtThePopulationCap_TheHouseWaitsForTheArmyBuilding_ThenFollows()
    {
        GameData d = ForcedReserveTests.Standard("malazan");
        Simulation sim = ForcedReserveTests.Scene(d, "malazan", waves: 1, gold: 0, wood: 0);
        World w = sim.World;
        CombatScenes.Place(sim, 0, d.FindUnit("malazan_laborer"), w.NavGrid.CellCenter(12, 38));
        AiPlayer ai = sim.AiOf(0)!;
        var sends = new List<(Command C, int Gold, int Wood)>();
        bool atCap = false;
        var watch = new HoldWatch(ai, a => atCap |= a.View.HalfPop >= a.View.HalfPopCap, c => sends.Add((c, ai.Gold, ai.Wood)));
        int barracks = d.FindBuilding("malazan_barracks"), billet = d.FindBuilding("malazan_billet");
        int barracksAt = -1;
        while (sim.TickNumber < 20_000 && (barracksAt < 0 || !sends.Any(s => s.C.Kind == CommandKind.Build && s.C.TypeId == billet && s.C.Tick > barracksAt)))
        {
            sim.Tick();
            if (barracksAt < 0 && sends.Any(s => s.C.Kind == CommandKind.Build && s.C.TypeId == barracks)) barracksAt = sim.TickNumber;
        }
        _out.WriteLine(Builds(d, sends) + "; " + watch.Text);
        Assert.True(atCap, "precondition: the seat stood at its cap");
        Assert.Empty(watch.Violations);
        Assert.True(barracksAt > 0, "no Barracks Build in 20,000 ticks");
        Assert.DoesNotContain(sends, s => s.C.Kind == CommandKind.Build && s.C.TypeId == billet && s.C.Tick < barracksAt && s.Wood < 200);
        (Command C, int Gold, int Wood) house = sends.FirstOrDefault(s => s.C.Kind == CommandKind.Build && s.C.TypeId == billet && s.C.Tick > barracksAt);
        Assert.True(house.C.Kind == CommandKind.Build && house.C.Tick - barracksAt <= 6_000, $"no house within 6,000 ticks of the Barracks ({barracksAt})");
    }

    /// <summary>The Teblor seat of <see cref="ForcedReserveTests.Scene"/> at <paramref name="difficulty"/>, on the shipped data and its shipped lists.</summary>
    private static Simulation TeblorScene(AiDifficulty difficulty)
    {
        GameData data = TestSim.Data;
        int f = data.FindFaction("teblor");
        PlayerSeat[] seats = { new(f, SeatController.Ai, difficulty), new(0, SeatController.Human, AiDifficulty.Normal) };
        Simulation sim = AiScenes.Flat(seats, data, workers: 9);
        World w = sim.World;
        Assert.True(w.Buildings.Spawn(0, StartBase.BuildingOfSlot(data, f, BuildingSlot.Camp), 36 * AiScenes.FlatSize + 16, out _));
        ProductionSystem.Researched(w, 0, data.FindTech("age_ii"));
        w.Ledger.Gold[0] = 200;
        w.Ledger.Wood[0] = 0;
        sim.AiOf(0)!.Board.WavesStarted = 1;
        return sim;
    }

    /// <summary>
    /// QA focus (2), "a Teblor seat whose list carries <c>throughReserve</c> / <c>buildOrders</c> per difficulty (Easy, Normal and
    /// Hard each)": the shipped Teblor lists, unedited. The forced reserve is named (an army building of the list), QA's
    /// invariant holds, and an army building's Build is sent within 12,000 ticks.
    /// </summary>
    [Theory]
    [InlineData(AiDifficulty.Easy)]
    [InlineData(AiDifficulty.Normal)]
    [InlineData(AiDifficulty.Hard)]
    public void TeblorShippedLists_EachDifficulty_NamesAnArmyBuilding_AndBuildsIt(AiDifficulty difficulty)
    {
        Simulation sim = TeblorScene(difficulty);
        GameData d = TestSim.Data;
        AiPlayer ai = sim.AiOf(0)!;
        var sends = new List<(Command C, int Gold, int Wood)>();
        var named = new HashSet<string>();
        var watch = new HoldWatch(ai, a => { if (a.ForcedReserve) named.Add(d.Buildings[a.Steps[a.ReserveStep].Target].Key); }, c => sends.Add((c, ai.Gold, ai.Wood)));
        int armyAt = -1;
        while (sim.TickNumber < 12_000 && armyAt < 0)
        {
            sim.Tick();
            foreach ((Command C, int Gold, int Wood) s in sends)
                if (s.C.Kind == CommandKind.Build && ai.TrainsArmy[s.C.TypeId]) { armyAt = s.C.Tick; break; }
        }
        _out.WriteLine($"{difficulty}: named {string.Join("/", named.OrderBy(k => k, StringComparer.Ordinal))}; army Build at {armyAt}; {Builds(d, sends)}; {watch.Text}");
        Assert.Empty(watch.Violations);
        Assert.True(watch.ForcedThinks > 0, "the forced reserve was never named");
        Assert.True(armyAt > 0, "no army building's Build in 12,000 ticks");
    }

    // ---------- (3) which Builds still go under it ----------

    private static readonly Lazy<GameData> s_expandFirst = new(() => ForcedReserveTests.Data("malazan",
        AiScenes.BuildOrder(("time", 0, "expand", null, 0), ("time", 0, "build", "malazan_barracks", 0)),
        dir =>
        {
            ForcedReserveTests.PriceBarracks(dir, 0, 400);
            dir.EditJson("factions/malazan/ai.json", root => root["difficulties"]!["normal"]!["expandAfter"] = 0);
        }));

    private static Simulation ExpandScene(GameData data)
    {
        int f = data.FindFaction("malazan");
        PlayerSeat[] seats = { new(f, SeatController.Ai, AiDifficulty.Normal), new(1, SeatController.Human, AiDifficulty.Normal) };
        Simulation sim = AiScenes.Flat(seats, data, workers: 9, expansionMine: true);
        World w = sim.World;
        Assert.True(w.Buildings.Spawn(0, StartBase.BuildingOfSlot(data, f, BuildingSlot.Camp), 36 * AiScenes.FlatSize + 16, out _));
        ProductionSystem.Researched(w, 0, data.FindTech("age_ii"));
        w.Ledger.Gold[0] = 1_000;
        w.Ledger.Wood[0] = 0;
        sim.AiOf(0)!.Board.WavesStarted = 1;
        return sim;
    }

    /// <summary>
    /// QA focus (3), the <c>expand</c> step under the forced reserve: the expand step written first, then the Barracks (priced
    /// 0 / 400 in a test copy so the Keep's 275 wood comes due first). With the rule off (the base's path) the expansion Keep
    /// is sent before the Barracks; with it on, the Barracks goes first and no Keep is sent under 400 + 275 wood before it.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheExpandStep_PaysOnlyAboveTheForcedReserve(bool ruleOn)
    {
        GameData d = s_expandFirst.Value;
        Simulation sim = ExpandScene(d);
        AiPlayer ai = sim.AiOf(0)!;
        ai.ForcedReserveOffForTests = !ruleOn;
        var sends = new List<(Command C, int Gold, int Wood)>();
        var watch = new HoldWatch(ai, alsoSent: c => sends.Add((c, ai.Gold, ai.Wood)));
        int keep = d.FindBuilding("malazan_garrison_keep"), barracks = d.FindBuilding("malazan_barracks");
        while (sim.TickNumber < 20_000 && !(sends.Any(s => s.C.Kind == CommandKind.Build && s.C.TypeId == keep) && sends.Any(s => s.C.Kind == CommandKind.Build && s.C.TypeId == barracks)))
            sim.Tick();
        _out.WriteLine($"rule {(ruleOn ? "on" : "off")}: " + Builds(d, sends) + "; " + watch.Text);
        Assert.Empty(watch.Violations);
        int keepAt = sends.FirstOrDefault(s => s.C.Kind == CommandKind.Build && s.C.TypeId == keep).C.Tick;
        int barracksAt = sends.FirstOrDefault(s => s.C.Kind == CommandKind.Build && s.C.TypeId == barracks).C.Tick;
        Assert.True(keepAt > 0 && barracksAt > 0, $"keep {keepAt}, barracks {barracksAt}");
        if (ruleOn) Assert.True(barracksAt < keepAt, $"the Keep ({keepAt}) went before the Barracks ({barracksAt})");
        else Assert.True(keepAt < barracksAt, $"precondition (rule off): the Keep ({keepAt}) did not go before the Barracks ({barracksAt})");
    }
}
