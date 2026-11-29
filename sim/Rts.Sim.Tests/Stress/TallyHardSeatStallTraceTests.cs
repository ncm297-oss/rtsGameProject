using Rts.Sim.Ai;
using Rts.Sim.Commands;
using Rts.Sim.Data;
using Rts.Sim.Economy;
using Rts.Sim.Entities;
using Rts.Sim.Tests.Draw;
using Xunit.Abstractions;

namespace Rts.Sim.Tests.Stress;

/// <summary>
/// M6-S16 D (BUG-1933, trace only; docs/03 "Implementation (M6-S16)" D): the Hard v Normal tally match on Pale Hills seed 3
/// with the Hard seat 0 (seed 6 is the same match), built as <see cref="DrawStalledRowsReportTests"/>' tally rows build it,
/// to 72,000 ticks. Modelled on <see cref="PaleHillsStallTraceTests"/>: the hooks only read. From the tick seat 0 loses its last
/// finished building that trains a non-worker unit (after having had one), at seat 0's think every
/// 600 ticks (and at the end): its bank, its workers by state (and each worker's state, load and build target), its own
/// buildings and sites, <see cref="BuildOrderExecutor.HallFirst"/>'s answer read from what it leaves (a hall known, the
/// hall Build in flight or sent this think, the hall's reserve, the small drop-off) and why, the reserve
/// (<see cref="AiPlayer.HallReserved"/>, <see cref="AiPlayer.ReserveStep"/>, its gold / wood), the build order's steps not
/// done (due tick, pending, no-site wait), and what the seat sent since the last line, by kind and target. Then a timeline
/// of every change of seat 0's executor key (hall answer, reserve, first open step), the first 400. No pass / fail on the
/// match ending. M6-SH4 (criterion 3): run to 144,000 (was 72,000) on the tree after the forced reserve (A), and it prints the
/// first think the forced reserve names a step, the first Build of an army building sent after the loss and the tick one
/// stands finished again, and seat 0's army at 72,000.
/// </summary>
[Trait("Category", "Stress")]
public class TallyHardSeatStallTraceTests(ITestOutputHelper output)
{
    private const int Bound = 144_000, Every = 600, Seat = 0; // M6-SH4: was 72,000

    [Fact]
    public void PaleHillsSeed3_HardSeat0_Trace()
    {
        PlayerSeat[] seats = { new(0, SeatController.Ai, AiDifficulty.Hard), new(1, SeatController.Ai, AiDifficulty.Normal) };
        int size = TestSim.Data.Maps[TestSim.Data.FindMap("pale_hills")].Size;
        Simulation sim = AiScenes.Generated(seats, 3UL, false, out _, configure: c => c with { MapId = "pale_hills", Map = c.Map with { Width = size, Height = size } });
        World w = sim.World;
        GameData d = w.Data;
        AiPlayer ai = sim.AiOf(Seat)!;
        output.WriteLine($"seat 0: faction {d.Factions[w.FactionOf(0)].Key}, opening {ai.Opening.Id} (Hard); seat 1: {d.Factions[w.FactionOf(1)].Key}, opening {sim.AiOf(1)!.Opening.Id} (Normal)");
        var sent = new List<string>();
        int from = -1, named = -1, placed = -1, finished = -1, armyAt72 = -1;
        bool had = false;
        ai.SentForTests = c =>
        {
            if (from < 0) return;
            if (placed < 0 && c.Kind == CommandKind.Build && TrainsArmyType(d, c.TypeId)) placed = c.Tick;
            string what = c.Kind switch
            {
                CommandKind.Build => $"Build {d.Buildings[c.TypeId].Key}",
                CommandKind.Train => $"Train {d.Units[c.TypeId].Key}",
                CommandKind.Research => $"Research {c.TypeId}",
                _ => c.Kind.ToString(),
            };
            sent.Add(what);
        };
        var timeline = new List<string>();
        string lastKey = "", think = "";
        ai.ThoughtForTests = a =>
        {
            if (from < 0) return;
            if (named < 0 && a.ForcedReserve) named = a.Now;
            think = ThinkLine(a);
            string key = Key(a);
            if (key == lastKey || timeline.Count >= 400) return;
            lastKey = key;
            timeline.Add($"{a.Now}: {key}");
        };
        while (!sim.MatchOver && sim.TickNumber < Bound)
        {
            sim.Tick();
            if (from < 0 && ArmyProducers(w, Seat) > 0) had = true;
            else if (from < 0 && had && ArmyProducers(w, Seat) == 0)
            {
                from = sim.TickNumber;
                output.WriteLine($"seat 0 loses its last finished building that trains a non-worker unit at tick {from}");
            }
            if (from >= 0 && finished < 0 && placed >= 0 && ArmyProducers(w, Seat) > 0) finished = sim.TickNumber;
            if (sim.TickNumber == 72_000) armyAt72 = ArmyHalfPop(w, Seat);
            if (from >= 0 && (sim.TickNumber - from) % Every == 1) Line(sim, sent, think);
        }
        Line(sim, sent, think);
        output.WriteLine("");
        output.WriteLine($"M6-SH4: forced reserve first named at think {named}; first army-building Build after the loss applies at {placed}; one finished again at {finished}; seat 0 army at 72,000 {(armyAt72 < 0 ? "(not reached)" : $"{armyAt72 / 2.0} pop")}");
        output.WriteLine($"end: tick {sim.TickNumber}, over {sim.MatchOver}, drawn {w.MatchDrawn}, spent {w.MatchSpent}, hash {sim.StateHash():X16}");
        for (int p = 0; p < 2; p++) output.WriteLine($"  seat {p}: {DrawReachScan.Line(w, p)}; World.CanStillTrain {w.CanStillTrain(p)}");
        output.WriteLine("");
        output.WriteLine("Timeline (every change of seat 0's executor key at its thinks, first 400):");
        foreach (string l in timeline) output.WriteLine(l);
        Assert.True(sim.TickNumber > 0);
    }

    private static bool TrainsArmyType(GameData d, int type)
    {
        foreach (UnitDef u in d.Units)
            if (u.TrainedAtTypeId == type && !u.IsWorker && !u.IsSummonedSlot) return true;
        return false;
    }

    private static int ArmyHalfPop(World w, int p)
    {
        int half = 0;
        for (int s = 0; s < w.Units.Capacity; s++)
            if (w.Units.Alive[s] && w.Units.Owner[s] == p && !EconomySystem.IsWorker(w, s)) half += w.Data.Units[w.Units.TypeId[s]].HalfPop;
        return half;
    }

    /// <summary>Finished buildings of <paramref name="p"/> whose type trains a non-worker unit of any faction.</summary>
    private static int ArmyProducers(World w, int p)
    {
        GameData d = w.Data;
        var b = w.Buildings;
        int n = 0;
        for (int s = 0; s < b.Capacity; s++)
        {
            if (!b.Alive[s] || b.Owner[s] != p || b.UnderConstruction[s]) continue;
            foreach (UnitDef u in d.Units)
                if (u.TrainedAtTypeId == b.TypeId[s] && !u.IsWorker) { n++; break; }
        }
        return n;
    }

    /// <summary>HallFirst's answer, read from what it leaves at the think's end, with why.</summary>
    private static string HallAnswer(AiPlayer a, out string why)
    {
        GameData d = a.Data;
        PendingOrder hp = a.Board.HousePending;
        if (a.TownHallCell >= 0) { why = "a hall (finished or a site) is known"; return "false"; }
        if (a.WorkerCount == 0) { why = "no worker"; return "false"; }
        if (hp.Kind == PendingKind.Build && hp.TypeId == a.TownHallType) { why = $"the hall Build is sent / in flight (applies {hp.AppliesAt}, cell {hp.Cell})"; return "true"; }
        if (hp.Kind == PendingKind.Build && d.Buildings[hp.TypeId].DropOff) { why = $"the small drop-off {d.Buildings[hp.TypeId].Key} is sent / in flight"; return "true"; }
        if (a.HallReserved) { why = $"banking for the hall ({a.ReserveGold} / {a.ReserveWood})"; return "true"; }
        BuildingDef hall = d.Buildings[a.TownHallType];
        bool afford = a.Gold >= hall.CostGold && a.Wood >= hall.CostWood;
        bool gold = a.Gold >= hall.CostGold || a.KnowsNode(ResourceKind.Gold), wood = a.Wood >= hall.CostWood || a.KnowsNode(ResourceKind.Wood);
        why = $"no hall Build, no reserve: affords {afford}, fillable gold {gold} wood {wood} (no site, not placeable, or a kind it lacks with no node)";
        return "false";
    }

    private static string Key(AiPlayer a)
    {
        string answer = HallAnswer(a, out string why);
        return $"hallFirst {answer} ({why}); reserve {(a.HallReserved ? "hall" : a.ReserveStep >= 0 ? $"step {a.ReserveStep}" : "none")} {a.ReserveGold}/{a.ReserveWood}; first open step {FirstOpen(a)}";
    }

    private static string FirstOpen(AiPlayer a)
    {
        var steps = a.Steps;
        for (int i = 0; i < steps.Length; i++)
            if (!a.Board.StepDone[i]) return Step(a, i);
        return "none";
    }

    private static string Step(AiPlayer a, int i)
    {
        GameData d = a.Data;
        AiStep s = a.Steps[i];
        string target = s.Action switch
        {
            AiStepAction.Train => (uint)s.Target < (uint)d.Units.Length ? d.Units[s.Target].Key : s.Target.ToString(),
            AiStepAction.Build => (uint)s.Target < (uint)d.Buildings.Length ? d.Buildings[s.Target].Key : s.Target.ToString(),
            AiStepAction.Research => (uint)s.Target < (uint)d.Techs.Length ? d.Techs[s.Target].Key : s.Target.ToString(),
            _ => "hall",
        };
        PendingOrder p = a.Board.StepPending[i];
        return $"#{i} {s.Action} {target} x{s.Count} due {a.Board.StepDueTick[i]} queued {a.Board.StepQueued[i]}{(p.Kind != PendingKind.None ? $" pending {p.Kind}@{p.AppliesAt}" : "")}{(a.Board.StepNoSiteUntil[i] > a.Now ? $" no site until {a.Board.StepNoSiteUntil[i]}" : "")}";
    }

    private static string ThinkLine(AiPlayer a)
    {
        string answer = HallAnswer(a, out string why);
        var open = new List<string>();
        for (int i = 0; i < a.Steps.Length && open.Count < 6; i++)
            if (!a.Board.StepDone[i]) open.Add(Step(a, i));
        return $"think {a.Now}: HallFirst {answer} ({why}); TownHallCell {a.TownHallCell}, lost hall cell {a.LostHallCell}; HallReserved {a.HallReserved}, ReserveStep {a.ReserveStep}{(a.ForcedReserve ? " (forced)" : "")}, reserve {a.ReserveGold}/{a.ReserveWood}; "
            + $"executor sent {a.ExecutorSent}; has drop-off {a.HasDropOff}, defending {a.Board.Defending}, may reserve {a.MayReserve()}; open steps [{string.Join("; ", open)}]";
    }

    private void Line(Simulation sim, List<string> sent, string think)
    {
        World w = sim.World;
        GameData d = w.Data;
        var states = new SortedDictionary<string, int>(StringComparer.Ordinal);
        var workers = new List<string>();
        var u = w.Units;
        int army = 0;
        for (int s = 0; s < u.Capacity; s++)
        {
            if (!u.Alive[s] || u.Owner[s] != Seat) continue;
            if (!EconomySystem.IsWorker(w, s))
            {
                army++;
                continue;
            }
            string st = u.State[s].ToString();
            states[st] = states.TryGetValue(st, out int n) ? n + 1 : 1;
            EntityHandle bt = u.BuildTarget[s];
            workers.Add($"#{s} {st} {u.Cargo[s]} {u.CargoKind[s]}{(bt.Generation != 0 ? $" builds {d.Buildings[w.Buildings.TypeId[bt.Index]].Key}" : "")} at ({u.Position[s].X:0},{u.Position[s].Y:0})");
        }
        var b = w.Buildings;
        var own = new List<string>();
        for (int s = 0; s < b.Capacity; s++)
            if (b.Alive[s] && b.Owner[s] == Seat)
                own.Add($"{d.Buildings[b.TypeId[s]].Key}{(b.UnderConstruction[s] ? $"(site {b.Hp[s]} hp)" : b.QueueCount[s] > 0 ? $"(q{b.QueueCount[s]})" : "")}");
        var sentCounts = sent.GroupBy(x => x).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => $"{g.Key} x{g.Count()}");
        output.WriteLine($"TRACE {sim.TickNumber}: seat 0 bank {w.Gold[Seat]} / {w.Wood[Seat]}; pop {w.HalfPop[Seat] / 2.0}/{w.HalfPopCap[Seat] / 2.0}; army {army}; "
            + $"workers {workers.Count} [{string.Join(", ", states.Select(kv => $"{kv.Key} {kv.Value}"))}]; producers {w.ProductionBuildings(Seat)} (army {ArmyProducers(w, Seat)}); "
            + $"buildings [{string.Join(", ", own)}]; seat 1 bank {w.Gold[1]} / {w.Wood[1]} units {w.LiveUnits(1)} workers {w.Ledger.LiveWorkers[1]} producers {w.ProductionBuildings(1)}; map gold {w.Resources.GoldLeft}");
        output.WriteLine($"TRACE   {think}");
        output.WriteLine($"TRACE   workers: {string.Join("; ", workers)}");
        output.WriteLine($"TRACE   sent since the last line: {(sent.Count == 0 ? "nothing" : string.Join(", ", sentCounts))}");
        sent.Clear();
    }
}
