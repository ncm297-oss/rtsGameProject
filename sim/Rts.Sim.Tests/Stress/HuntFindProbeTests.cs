using System.Numerics;
using Rts.Sim.Ai;
using Rts.Sim.Combat;
using Rts.Sim.Data;
using Rts.Sim.Entities;
using Rts.Sim.Vision;
using Xunit.Abstractions;

namespace Rts.Sim.Tests.Stress;

/// <summary>
/// M8-7 A and B (probe only; docs/03 "Implementation (M8-7)"): the premises of the two "a winner finishes" cures M6-S17 ranked,
/// read from the same three matches <see cref="WinnerFinishTraceTests"/> plays (M1 Vathar Crossing 2v2 seed 1; M2 / M3 Pale
/// Hills seed 1, Hard in seat 0 / in seat 1), each to its end (bound 144,000), Release, the shipped data. The hooks only
/// read (<see cref="AiPlayer.ThoughtForTests"/>, the seat's <see cref="Blackboard"/> and view, the world between thinks), so
/// each match plays as it does without them.
/// <para>
/// <b>A (cure 2: a hunt looks again where it last found a building).</b> For every think of a seat that ends hunting: its
/// <see cref="Blackboard.HuntFindTick"/> and <see cref="Blackboard.HuntFindPoint"/> (or the defense's cut mark,
/// <see cref="MilitaryManager.WasCut"/>), and the distance from the find point to every enemy building standing (the
/// world's truth: the probe asks whether the point is right, not what the seat knows), with whether a unit of the seat
/// standing on the point would see it: within the unit's <c>sight</c> (the seat's live army types' least and greatest, from
/// the data) of the footprint and not on a higher level unless within the lip (<see cref="VisionSystem.UnitSeesBuilding"/>'s
/// distance and level rule; zones are not asked: neither map has one). Beside it, the cure's clock simulated on paper: from
/// the find, the first think with no fresh sighting at which more than <c>ai.huntMemory</c> has passed since the stamp
/// "fires" (the army would be sent to the find point) and moves the stamp to that think. Two alternative points are
/// measured alike: the last building target of any wave of the seat that has gone (razed or seen gone), and the live
/// enemies' start locations.
/// </para>
/// <para>
/// <b>B (cure 1: reinforce a wave once the enemy army is spent).</b> For every think of every computer seat: whether "a wave
/// is out (<see cref="Blackboard.WaveActive"/>; counted apart with and without a hunt), no enemy army unit seen for more
/// than <c>ai.huntMemory</c> (<see cref="Blackboard.EnemyArmyTick"/>, never counts as not seen), and an army unit that is
/// not a member and not casting exists" holds at the think's end, and how many such units (and their half-pop) it would
/// take in.
/// </para>
/// Asserts nothing about play: only that each seat's hook ran.
/// </summary>
[Trait("Category", "Soak")]
public class HuntFindProbeTests(ITestOutputHelper output)
{
    private const int Bound = 144_000;

    [Fact]
    public void M1_VatharCrossing2v2Seed1_Probe() =>
        Probe("M1: Vathar Crossing 2v2 (teams 1 / 2 / 1 / 2) seed 1", CriterionMatch.Build("vathar_crossing", 1, 4, new[] { 1, 2, 1, 2 }), 57_820);

    [Fact]
    public void M2_PaleHillsSeed1_HardSeat0_Probe() => Probe("M2: Pale Hills seed 1, Hard seat 0 v Normal", Tally("pale_hills", 1, 0), 56_760);

    [Fact]
    public void M3_PaleHillsSeed1_HardSeat1_Probe() => Probe("M3: Pale Hills seed 1, Normal seat 0 v Hard seat 1", Tally("pale_hills", 1, 1), 41_890);

    /// <summary>A Hard v Normal tally match as <see cref="WinnerFinishTraceTests"/> (and <see cref="HardVersusNormalTallyQaStressTests"/>) builds it.</summary>
    private static Simulation Tally(string map, ulong seed, int hardSeat)
    {
        GameData data = TestSim.Data;
        AiDifficulty a = hardSeat == 0 ? AiDifficulty.Hard : AiDifficulty.Normal, b = hardSeat == 0 ? AiDifficulty.Normal : AiDifficulty.Hard;
        int size = data.Maps[data.FindMap(map)].Size;
        PlayerSeat[] seats = { new(0, SeatController.Ai, a), new(1, SeatController.Ai, b) };
        return AiScenes.Generated(seats, seed, false, out _, data: data, configure: c => c with { MapId = map, Map = c.Map with { Width = size, Height = size } });
    }

    private sealed record Standing(string Key, int Owner, bool Site, Vector2 Centre, float Distance, bool SeenLeast, bool SeenMost);

    private sealed class HuntThink
    {
        public int Tick, FindTick, Sweep, GoneTick = -1;
        public Vector2 FindPoint, GonePoint;
        public bool Cut, Fresh;
        public float SightLeast, SightMost;
        public List<Standing> Buildings = new();
        // The alternative point: the last building target of any wave of the seat seen gone (razed or seen gone).
        public float GoneNearest = float.MaxValue;
        public bool GoneSeen;
        // The enemies' start locations (live enemy seats): the nearest standing building to the nearest start.
        public float StartNearest = float.MaxValue;
    }

    private sealed class Find
    {
        public int Tick;
        public Vector2 Point;
        public string Key = "";
    }

    private sealed class Seat
    {
        public int Player, Calls, GoneTick = -1;
        public bool PrevFromHunt;
        public EntityHandle PrevTarget;
        public int PrevTargetType = -1, PrevTargetCell = -1;
        public Vector2 GonePoint;
        public readonly List<HuntThink> Hunts = new();
        public readonly List<Find> Finds = new();
        // B: per think where the condition holds: tick, hunting, free non-members, their half-pop, the army, members.
        public readonly List<(int Tick, bool Hunt, int Free, int Half, int Army, int Members, bool Never)> Reinforce = new();
        public int WaveThinks, HuntThinks, Thinks;
    }

    private void Probe(string name, Simulation sim, int t0)
    {
        World w = sim.World;
        GameData d = w.Data;
        int n = w.Config.PlayerCount;
        output.WriteLine(name);
        var seats = new Seat?[n];
        for (int p = 0; p < n; p++)
        {
            AiPlayer? ai = sim.AiOf(p);
            PlayerSeat cfg = w.Config.SeatOf(p);
            output.WriteLine($"  seat {p}: {d.Factions[w.FactionOf(p)].Key}, {cfg.Difficulty}, team {cfg.Team}, think every {ai?.ThinkTicks ?? 0} ticks; ai.huntMemory {ai?.Rules.HuntMemoryTicks ?? 0} ticks");
            if (ai == null) continue;
            var seat = new Seat { Player = p };
            seats[p] = seat;
            ai.ThoughtForTests = a => OnThink(w, a, seat);
        }
        while (!sim.MatchOver && sim.TickNumber < Bound) sim.Tick();
        string winner = CriterionMatch.Winner(w);
        output.WriteLine($"end: tick {sim.TickNumber}, over {sim.MatchOver}, winner {winner}, hash {sim.StateHash():X16}");

        for (int p = 0; p < n; p++)
        {
            Seat? seat = seats[p];
            if (seat == null) continue;
            AiPlayer ai = sim.AiOf(p)!;
            bool wins = Side(w, p) == winner;
            ReportA(ai, seat, wins);
            ReportB(ai, seat, wins, t0);
            Assert.True(seat.Calls > 0, $"seat {p}: the think hook never ran");
        }
    }

    private static string Side(World w, int p)
    {
        int team = w.Config.SeatOf(p).Team;
        return team == 0 ? $"p{p}" : $"t{team}";
    }

    private static void OnThink(World w, AiPlayer a, Seat seat)
    {
        Blackboard b = a.Board;
        GameData d = a.Data;
        int p = a.Player, hunt = a.Rules.HuntMemoryTicks;
        seat.Calls++;
        seat.Thinks++;

        // The live army's sight (least, greatest) and B's count.
        float least = float.MaxValue, most = 0f;
        int free = 0, freeHalf = 0, members = 0;
        for (int k = 0; k < a.ArmyCount; k++)
        {
            int slot = a.ArmySlots[k];
            if (!a.View.TryGetUnit(slot, out SeenUnit u)) continue;
            UnitDef def = d.Units[u.TypeId];
            least = Math.Min(least, def.Sight);
            most = Math.Max(most, def.Sight);
            if (MilitaryManager.Member(a, slot, out _)) members++;
            else if (u.State != UnitState.Casting)
            {
                free++;
                freeHalf += def.HalfPop;
            }
        }
        if (least == float.MaxValue) least = 0f;

        // B: a wave out, no enemy army unit seen for ai.huntMemory, a free non-member army unit.
        if (b.WaveActive)
        {
            if (b.Hunting) seat.HuntThinks++;
            else seat.WaveThinks++;
            bool spent = b.EnemyArmyTick < 0 || a.Now - b.EnemyArmyTick > hunt;
            if (spent && free > 0) seat.Reinforce.Add((a.Now, b.Hunting, free, freeHalf, a.ArmyCount, members, b.EnemyArmyTick < 0));
        }

        // A: the hunt's find fields and the enemy buildings standing (the world's truth).
        if (b.WaveFromHunt && !seat.PrevFromHunt && b.WaveTargetType >= 0)
            seat.Finds.Add(new Find { Tick = a.Now, Point = a.BuildingCentre(b.WaveTargetType, b.WaveTargetCell), Key = d.Buildings[b.WaveTargetType].Key });
        seat.PrevFromHunt = b.WaveFromHunt;
        // The alternative: the last building target of any wave (a hunt's find or a wave of its own) that has gone since the last think.
        BuildingStore bs = w.Buildings;
        EntityHandle prev = seat.PrevTarget;
        if (prev.Generation != 0 && (!bs.Alive[prev.Index] || bs.Generation[prev.Index] != prev.Generation))
        {
            seat.GoneTick = a.Now;
            seat.GonePoint = a.BuildingCentre(seat.PrevTargetType, seat.PrevTargetCell);
        }
        bool onBuilding = b.WaveActive && !b.Hunting && b.WaveTargetType >= 0;
        seat.PrevTarget = onBuilding ? b.WaveTarget : default;
        seat.PrevTargetType = onBuilding ? b.WaveTargetType : -1;
        seat.PrevTargetCell = onBuilding ? b.WaveTargetCell : -1;
        if (!b.WaveActive || !b.Hunting) return;
        var th = new HuntThink
        {
            Tick = a.Now, FindTick = b.HuntFindTick, FindPoint = b.HuntFindPoint, Cut = MilitaryManager.WasCut(b), Sweep = b.HuntSweep,
            Fresh = b.EnemyUnitTick >= 0 && a.Now - b.EnemyUnitTick <= hunt, SightLeast = least, SightMost = most,
            GoneTick = seat.GoneTick, GonePoint = seat.GonePoint,
        };
        bool find = b.HuntFindTick >= 0 && !th.Cut;
        FogStore fog = w.Fog;
        bool Sees(int j, Vector2 from, float dist, float sight) =>
            dist <= sight && (!fog.MultiLevel || dist <= VisionConstants.LipRadius || fog.BuildingLevel(j) <= fog.LevelAt(from));
        for (int j = 0; j < bs.Capacity; j++)
        {
            if (!bs.Alive[j] || !w.IsEnemy(p, bs.Owner[j]) || w.IsDefeated(bs.Owner[j])) continue;
            if (find)
            {
                float dist = MathF.Sqrt(CombatSystem.BuildingDistanceSquared(w, j, th.FindPoint));
                th.Buildings.Add(new Standing(d.Buildings[bs.TypeId[j]].Key, bs.Owner[j], bs.UnderConstruction[j], CombatSystem.BuildingCentre(w, j),
                    dist, Sees(j, th.FindPoint, dist, least), Sees(j, th.FindPoint, dist, most)));
            }
            if (th.GoneTick >= 0)
            {
                float g = MathF.Sqrt(CombatSystem.BuildingDistanceSquared(w, j, th.GonePoint));
                th.GoneNearest = Math.Min(th.GoneNearest, g);
                th.GoneSeen |= Sees(j, th.GonePoint, g, least);
            }
            for (int k = 0; k < Math.Min(a.View.StartCount, w.Config.PlayerCount); k++)
            {
                if (!w.IsEnemy(p, k) || w.IsDefeated(k)) continue;
                Vector2 start = a.CellCentre(a.View.StartCell(k));
                th.StartNearest = Math.Min(th.StartNearest, MathF.Sqrt(CombatSystem.BuildingDistanceSquared(w, j, start)));
            }
        }
        seat.Hunts.Add(th);
    }

    private void ReportA(AiPlayer a, Seat seat, bool wins)
    {
        int hunt = a.Rules.HuntMemoryTicks;
        var hs = seat.Hunts;
        output.WriteLine("");
        output.WriteLine($"A: SEAT {seat.Player} ({(wins ? "wins" : "loses")}): hunting thinks {hs.Count}: with a find {hs.Count(h => h.FindTick >= 0 && !h.Cut)}, cut mark {hs.Count(h => h.Cut)}, no find (-1) {hs.Count(h => h.FindTick < 0)}; with a fresh sighting {hs.Count(h => h.Fresh)}");
        output.WriteLine($"  hunt finds (a hunt turned into a wave on a building): {seat.Finds.Count}: [{string.Join(", ", seat.Finds.Select(f => $"{f.Tick} {f.Key}@({f.Point.X:0},{f.Point.Y:0})"))}]");
        if (hs.Count == 0) return;
        // Segments: consecutive hunting thinks (no think out of the hunt between them) with the same find fields.
        var segs = new List<List<HuntThink>>();
        int step = a.ThinkTicks;
        foreach (HuntThink h in hs)
        {
            List<HuntThink>? last = segs.Count > 0 ? segs[^1] : null;
            if (last != null && last[^1].Tick + step == h.Tick && last[^1].FindTick == h.FindTick && last[^1].FindPoint == h.FindPoint) last.Add(h);
            else segs.Add(new List<HuntThink> { h });
        }
        output.WriteLine($"  hunting segments (consecutive thinks, the same find fields): {segs.Count}; those of 50 thinks or more:");
        output.WriteLine("    first-last (thinks): find tick, find point | age at the first / last think | standing enemy buildings first / last | nearest standing to the find point (m) at the first / last | thinks a building stands within sight (least / greatest) | the paper cure's fires | first fire with one within sight | next real find after the segment");
        foreach (var seg in segs)
        {
            if (seg.Count < 50) continue;
            HuntThink f = seg[0], l = seg[^1];
            string kind = f.Cut ? "CUT" : f.FindTick < 0 ? "none" : $"{f.FindTick} ({f.FindPoint.X:0},{f.FindPoint.Y:0})";
            string Near(HuntThink h) => h.Buildings.Count == 0 ? "-" : $"{h.Buildings.Min(x => x.Distance):0.0}";
            int inLeast = seg.Count(h => h.Buildings.Any(x => x.SeenLeast)), inMost = seg.Count(h => h.Buildings.Any(x => x.SeenMost));
            // The paper cure: from the stamp (the find), a think with no fresh sighting more than huntMemory after it fires and moves it.
            var fires = new List<int>();
            int firstSeen = -1;
            if (f.FindTick >= 0 && !f.Cut)
            {
                int stamp = f.FindTick;
                foreach (HuntThink h in seg)
                {
                    if (h.Fresh || h.Tick - stamp <= hunt) continue;
                    fires.Add(h.Tick);
                    stamp = h.Tick;
                    if (firstSeen < 0 && h.Buildings.Any(x => x.SeenLeast)) firstSeen = h.Tick;
                }
            }
            Find? next = seat.Finds.FirstOrDefault(x => x.Tick > l.Tick);
            string nextText = next == null ? "none" : $"{next.Tick} {next.Key}@({next.Point.X:0},{next.Point.Y:0}), {(f.FindTick >= 0 && !f.Cut ? $"{Vector2.Distance(next.Point, f.FindPoint):0.0} m from the find point" : "-")}";
            string firesText = fires.Count == 0 ? "none" : fires.Count <= 6 ? string.Join(", ", fires) : $"{fires.Count}: {string.Join(", ", fires.Take(6))}, ...";
            output.WriteLine($"    {f.Tick}-{l.Tick} ({seg.Count}): {kind} | {(f.FindTick < 0 ? "-" : (f.Tick - f.FindTick).ToString())} / {(l.FindTick < 0 ? "-" : (l.Tick - l.FindTick).ToString())} | {f.Buildings.Count} / {l.Buildings.Count} | {Near(f)} / {Near(l)} | {inLeast} / {inMost} | {firesText} | {(firstSeen < 0 ? "never" : firstSeen.ToString())} | {nextText}");
            output.WriteLine($"      sight least {f.SightLeast} m, greatest {f.SightMost} m; first think with a building within the least sight: {seg.FirstOrDefault(h => h.Buildings.Any(x => x.SeenLeast))?.Tick.ToString() ?? "never"}; within 30 / 60 m: {seg.FirstOrDefault(h => h.Buildings.Any(x => x.Distance <= 30f))?.Tick.ToString() ?? "never"} / {seg.FirstOrDefault(h => h.Buildings.Any(x => x.Distance <= 60f))?.Tick.ToString() ?? "never"}");
            // The alternative point (the last wave target seen gone) on the same paper clock, re-armed when the point changes.
            var goneFires = new List<int>();
            int goneFirstSeen = -1, goneStamp = -1, goneTick = -2;
            foreach (HuntThink h in seg)
            {
                if (h.GoneTick < 0) continue;
                if (h.GoneTick != goneTick)
                {
                    goneTick = h.GoneTick;
                    goneStamp = h.GoneTick;
                }
                if (h.Fresh || h.Tick - goneStamp <= hunt) continue;
                goneFires.Add(h.Tick);
                goneStamp = h.Tick;
                if (goneFirstSeen < 0 && h.GoneSeen) goneFirstSeen = h.Tick;
            }
            string G(HuntThink h) => h.GoneTick < 0 ? "none" : $"{h.GoneTick} ({h.GonePoint.X:0},{h.GonePoint.Y:0}) nearest standing {(h.GoneNearest == float.MaxValue ? "-" : $"{h.GoneNearest:0.0}")} m";
            string S(HuntThink h) => h.StartNearest == float.MaxValue ? "-" : $"{h.StartNearest:0.0}";
            output.WriteLine($"      alternative, the last wave target seen gone: first {G(f)}; last {G(l)}; thinks one stands within the least sight of it {seg.Count(h => h.GoneSeen)}; paper fires {(goneFires.Count == 0 ? "none" : $"{goneFires.Count}, the first {goneFires[0]}")}; first fire with one within sight {(goneFirstSeen < 0 ? "never" : goneFirstSeen.ToString())}");
            output.WriteLine($"      the live enemies' start locations: nearest standing building to one, at the first / last think {S(f)} / {S(l)} m");
            if (l.Buildings.Count > 0)
                output.WriteLine($"      standing at the last think, nearest first: {string.Join(" ", l.Buildings.OrderBy(x => x.Distance).Take(16).Select(x => $"{x.Key}{(x.Site ? "(site)" : "")}@({x.Centre.X:0},{x.Centre.Y:0}) {x.Distance:0.0}m{(x.SeenLeast ? " SEEN" : x.SeenMost ? " seen-by-the-farthest" : "")}"))}");
        }
    }

    private void ReportB(AiPlayer a, Seat seat, bool wins, int t0)
    {
        var r = seat.Reinforce;
        output.WriteLine($"B: SEAT {seat.Player} ({(wins ? "wins" : "loses")}): thinks {seat.Thinks}; with a wave out {seat.WaveThinks}, a hunt out {seat.HuntThinks}");
        foreach (bool huntToo in new[] { false, true })
        {
            var rows = r.Where(x => huntToo || !x.Hunt).ToList();
            string label = huntToo ? "a wave or a hunt out" : "a wave out (not a hunt)";
            if (rows.Count == 0)
            {
                output.WriteLine($"  {label}: the condition never holds");
                continue;
            }
            int runs = 0;
            for (int i = 0; i < rows.Count; i++)
                if (i == 0 || rows[i].Tick != rows[i - 1].Tick + a.ThinkTicks) runs++;
            var first = rows[0];
            output.WriteLine($"  {label}: holds on {rows.Count} thinks in {runs} runs, first {first.Tick}, last {rows[^1].Tick}; units it would take in: at the first {first.Free} ({first.Half / 2.0} pop; army {first.Army}, members {first.Members}), mean {rows.Average(x => x.Free):0.0} ({rows.Average(x => x.Half) / 2.0:0.0} pop), most {rows.Max(x => x.Free)}; mean army {rows.Average(x => x.Army):0.0}, members {rows.Average(x => x.Members):0.0}");
            int start = 0;
            for (int i = 1; i <= rows.Count; i++)
            {
                if (i < rows.Count && rows[i].Tick == rows[i - 1].Tick + a.ThinkTicks) continue;
                var run = rows.GetRange(start, i - start);
                output.WriteLine($"    run {run[0].Tick}-{run[^1].Tick} ({run.Count} thinks{(run.Any(x => x.Hunt) ? $", {run.Count(x => x.Hunt)} hunting" : "")}{(run.Any(x => x.Never) ? $", {run.Count(x => x.Never)} with no enemy army unit ever seen" : "")}): at its first think {run[0].Free} free non-members ({run[0].Half / 2.0} pop) beside {run[0].Members} members of an army of {run[0].Army}; mean {run.Average(x => x.Free):0.0}, most {run.Max(x => x.Free)}");
                start = i;
            }
            int fromT0 = rows.Count(x => x.Tick >= t0);
            output.WriteLine($"    from M6-S17's T0 {t0}: {fromT0} thinks{(fromT0 > 0 ? $", the first {rows.First(x => x.Tick >= t0).Tick}" : "")}");
        }
    }
}
