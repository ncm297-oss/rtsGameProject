using System.Numerics;
using Rts.Sim.Ai;
using Rts.Sim.Combat;
using Rts.Sim.Data;
using Rts.Sim.Economy;
using Rts.Sim.Entities;
using Xunit.Abstractions;

namespace Rts.Sim.Tests.Stress;

/// <summary>
/// M6-S17 A (trace only; docs/03 "Implementation (M6-S17)"): what a winning computer player's army does while it finishes a
/// beaten side (BUG-1974, BUG-1975). Three matches, each played to its end (bound 144,000), Release, the shipped data:
/// (M1) <c>CriterionMatch.Build("vathar_crossing", 1, 4, { 1, 2, 1, 2 })</c>; (M2) and (M3) Pale Hills seed 1, Hard in seat 0
/// and in seat 1, built as <see cref="HardVersusNormalTallyQaStressTests"/> builds its matches. The hooks only read
/// (<see cref="AiPlayer.ThoughtForTests"/>, the seat's <see cref="Blackboard"/>, the world between ticks), so each match ends
/// at the tick it ends at without them.
/// <para>
/// <b>T0</b>: the first think after which the losing side's army worth (gold + wood of its live non-worker units, the side
/// summed over its seats) never again exceeds one third of the winning side's. From T0 to the end every think of every
/// seat of the winning side goes in exactly one bucket, read from the seat's board at the think's end: (1) defending;
/// (2a) a wave on a building with at least one member engaged with a building (its target a building), (2b) a wave on a
/// building with none (walking, on its look point or fighting units); (3) hunting; (4) no wave, the cooldown running;
/// (5) no wave, the cooldown over, an enemy building known, the free army (alive, not casting: at a think's start no AI
/// order is pending, since every order applies the tick after it is sent) under the start threshold; (6) no wave, no enemy
/// building known, no hunt, with why; (7) anything else, named. Beside them: each wave's (and hunt's) start, members against
/// the seat's army, enemy buildings razed while it was out, ticks to the first member engaged with a building, its end by
/// cause (inferred at the think it ends: the defense's recall count rose; no member of the last think left; the members'
/// half-pop under <c>(1 - retreat.lossFraction)</c> of the start's; every member idle for <c>ai.waveCooldown</c>,
/// BUG-0598; the target gone and none known while defended; the match over); members dropped alive (by the defense's pull,
/// a units-only attacker at a building, a Hard wounded pull-back, else <see cref="MilitaryManager.MaxTries"/>); army units
/// outside the wave while one is out; the ticks between consecutive razed buildings of the losing side; what killed the
/// winner's units after T0 (friendly fire; else the victim's last attacker before the tick, else an enemy tower in reach, else
/// the killer's nearest unit); and every 2,000 ticks each seat's census. Asserts only that each match ends at today's tick and that
/// the buckets sum to the think count of every winning seat.
/// </para>
/// </summary>
[Trait("Category", "Soak")]
public class WinnerFinishTraceTests(ITestOutputHelper output)
{
    private const int Bound = 144_000, Every = 2_000;

    private static readonly string[] BucketNames =
    {
        "(1) defending", "(2a) wave, a member on a building", "(2b) wave, no member on a building", "(3) hunting",
        "(4) no wave, cooldown running", "(5) no wave, building known, free army under the threshold",
        "(6) no wave, no building known, no hunt", "(7) other",
    };

    [Fact]
    public void M1_VatharCrossing2v2Seed1_Trace() =>
        Trace("M1: Vathar Crossing 2v2 (teams 1 / 2 / 1 / 2) seed 1", CriterionMatch.Build("vathar_crossing", 1, 4, new[] { 1, 2, 1, 2 }), 82_398);

    [Fact]
    public void M2_PaleHillsSeed1_HardSeat0_Trace() => Trace("M2: Pale Hills seed 1, Hard seat 0 v Normal", Tally("pale_hills", 1, 0), 105_094);

    [Fact]
    public void M3_PaleHillsSeed1_HardSeat1_Trace() => Trace("M3: Pale Hills seed 1, Normal seat 0 v Hard seat 1", Tally("pale_hills", 1, 1), 90_357);

    /// <summary>
    /// M6-S17 C (BUG-1976): the 2v2 seed the criterion row's seed search stopped on, played with every check on to its end
    /// (bound 144,000): where it ends now that a command applying on its own seat's defeat tick is documented.
    /// </summary>
    [Fact]
    public void Bug1976_VatharCrossing2v2Seed2_EveryCheckOn_Ends()
    {
        CriterionMatch.Result r = CriterionMatch.Play(CriterionMatch.Build("vathar_crossing", 2, 4, new[] { 1, 2, 1, 2 }), Bound, checks: true, line: output.WriteLine);
        output.WriteLine($"Vathar Crossing 2v2 seed 2, every check on: over {r.Over} at {r.EndTick}, winner {r.Winner}, defeated at [{string.Join(", ", r.DefeatedAt)}], waves {r.Waves}, hunts {r.Hunts}, error {r.Error ?? "none"}");
        output.WriteLine($"  refusals: {r.RefusalText}; longest streak {r.LongestStreak} {r.LongestStreakAt}");
        Assert.Null(r.Error);
        Assert.True(r.Over);
    }

    /// <summary>A Hard v Normal tally match as <see cref="HardVersusNormalTallyQaStressTests"/> builds it.</summary>
    private static Simulation Tally(string map, ulong seed, int hardSeat)
    {
        GameData data = TestSim.Data;
        AiDifficulty a = hardSeat == 0 ? AiDifficulty.Hard : AiDifficulty.Normal, b = hardSeat == 0 ? AiDifficulty.Normal : AiDifficulty.Hard;
        int size = data.Maps[data.FindMap(map)].Size;
        PlayerSeat[] seats = { new(0, SeatController.Ai, a), new(1, SeatController.Ai, b) };
        return AiScenes.Generated(seats, seed, false, out _, data: data, configure: c => c with { MapId = map, Map = c.Map with { Width = size, Height = size } });
    }

    private sealed class Think
    {
        public int Tick, Bucket, FreeHalf, FreeWorth, FreeCount, ArmyHalf, ArmyWorth, ArmyCount, Members, NonMembers, Sweep = -1, SightAge = -1;
        public Vector2 Target;
        public string Why = "";
    }

    private sealed class Episode
    {
        public int Start, End = -1, MembersAtStart, ArmyAtStart, MemberHalfAtStart, ArmyHalfAtStart, FirstEngaged = -1, ToHunt, ToBuilding;
        public bool Hunt;
        public string Cause = "still out at the end";
    }

    private sealed class SeatTrack
    {
        public int Player, PrevWaves, PrevHunts, PrevRecalls, PrevPulls, PrevStartHalf;
        public bool PrevActive, PrevHunting;
        public List<(int Slot, int Generation, int Half, bool FightsOn)> PrevMembers = new();
        public Episode? Open;
        public readonly List<Episode> Episodes = new();
        public readonly List<Think> Thinks = new();
        public readonly List<(int Tick, string Why)> Drops = new();
        public readonly List<(int Tick, bool Hunt)> Starts = new();
    }

    private void Trace(string name, Simulation sim, int expectedEnd)
    {
        World w = sim.World;
        GameData d = w.Data;
        int n = w.Config.PlayerCount;
        output.WriteLine(name);
        var tracks = new SeatTrack?[n];
        for (int p = 0; p < n; p++)
        {
            AiPlayer? ai = sim.AiOf(p);
            PlayerSeat seat = w.Config.SeatOf(p);
            output.WriteLine($"  seat {p}: {d.Factions[w.FactionOf(p)].Key}, {seat.Difficulty}, team {seat.Team}, opening {ai?.Opening.Id ?? "-"}, think every {ai?.ThinkTicks ?? 0} ticks; wave threshold {(ai == null ? "-" : $"{ai.Opening.AttackMinHalfPop * ai.Knobs.WaveSizeMultiplier / 2.0} pop / {ai.Opening.AttackMinCost * ai.Knobs.WaveSizeMultiplier} worth")}");
            if (ai == null) continue;
            var track = new SeatTrack { Player = p };
            tracks[p] = track;
            ai.ThoughtForTests = a => OnThink(w, a, track);
        }
        var samples = new List<(int Tick, int[] Worth)>();
        var razes = new List<(int Tick, int Victim, int Killer, int Type)>();
        var unitDeaths = new List<(int Tick, int Victim, int Killer, string By)>();
        var lastAttacker = new EntityHandle[w.Units.Capacity];
        while (!sim.MatchOver && sim.TickNumber < Bound)
        {
            int t = sim.TickNumber;
            bool thinks = false;
            for (int p = 0; p < n; p++)
                if (sim.AiOf(p) is AiPlayer ai && !w.IsDefeated(p) && t % ai.ThinkTicks == 0) thinks = true;
            if (thinks)
            {
                var worth = new int[n];
                for (int p = 0; p < n; p++) worth[p] = ArmyWorth(w, p);
                samples.Add((t, worth));
            }
            Array.Copy(w.Units.LastAttacker, lastAttacker, lastAttacker.Length);
            sim.Tick();
            foreach (DeathEvent e in w.Deaths)
            {
                if (e.IsBuilding)
                {
                    if (!e.Collapsed) razes.Add((sim.TickNumber, e.VictimOwner, e.KillerOwner, e.VictimType));
                }
                else if (!e.Expired) unitDeaths.Add((sim.TickNumber, e.VictimOwner, e.KillerOwner, KilledBy(w, e, lastAttacker)));
            }
            for (int p = 0; p < n; p++)
            {
                SeatTrack? track = tracks[p];
                if (track?.Open is Episode ep && ep.FirstEngaged < 0 && Engaged(w, sim.AiOf(p)!, p)) ep.FirstEngaged = sim.TickNumber;
            }
            if (sim.TickNumber % Every == 0) Census(sim, tracks);
        }
        Census(sim, tracks);
        string winner = CriterionMatch.Winner(w);
        output.WriteLine($"end: tick {sim.TickNumber}, over {sim.MatchOver}, winner {winner}, drawn {w.MatchDrawn}, hash {sim.StateHash():X16}");
        bool Wins(int p) => Side(w, p) == winner;

        // T0: the first think after the last one at which the losing side's army worth exceeded a third of the winning side's.
        int last = -1;
        for (int i = 0; i < samples.Count; i++)
        {
            int win = 0, lose = 0;
            for (int p = 0; p < n; p++)
                if (Wins(p)) win += samples[i].Worth[p];
                else lose += samples[i].Worth[p];
            if (3 * lose > win) last = i;
        }
        int t0 = last + 1 < samples.Count ? samples[last + 1].Tick : sim.TickNumber;
        int lastTick = last >= 0 ? samples[last].Tick : -1;
        output.WriteLine($"T0 = {t0} (the last think the losing side's army worth exceeded a third of the winning side's: {(lastTick < 0 ? "none" : lastTick.ToString())}); from T0 to the end {sim.TickNumber - t0} ticks");
        foreach (var s in samples)
            if (s.Tick == lastTick || s.Tick == t0)
                output.WriteLine($"  at {s.Tick}: army worth by seat [{string.Join(", ", s.Worth)}]");

        for (int p = 0; p < n; p++)
        {
            SeatTrack? track = tracks[p];
            if (!Wins(p) || track == null) continue;
            AiPlayer ai = sim.AiOf(p)!;
            var lost = razes.Where(r => w.IsEnemy(p, r.Victim)).Select(r => r.Tick).ToList();
            Report(w, ai, track, t0, sim.TickNumber, lost);
            // The buckets sum to the think count: the seat's own think counter, less the thinks before T0.
            int before = 0, counted = 0;
            var buckets = new int[BucketNames.Length];
            foreach (Think th in track.Thinks)
            {
                if (th.Tick < t0) before++;
                else
                {
                    buckets[th.Bucket]++;
                    counted++;
                }
            }
            Assert.Equal(ai.Thinks - before, buckets.Sum());
            Assert.Equal(counted, buckets.Sum());
        }

        // The losing side's buildings razed after T0, and the ticks between them.
        var razed = razes.Where(r => r.Tick >= t0 && !Wins(r.Victim)).Select(r => r.Tick).ToList();
        output.WriteLine($"losing side's buildings razed after T0: {razed.Count} (by the winning side {razes.Count(r => r.Tick >= t0 && !Wins(r.Victim) && r.Killer >= 0 && Wins(r.Killer))}); at [{string.Join(", ", razed)}]");
        if (razed.Count > 0)
        {
            var gaps = new List<int> { razed[0] - t0 };
            for (int i = 1; i < razed.Count; i++) gaps.Add(razed[i] - razed[i - 1]);
            gaps.Add(sim.TickNumber - razed[^1]);
            var sorted = gaps.OrderBy(x => x).ToList();
            output.WriteLine($"  ticks between consecutive razes (T0 to the first and the last to the end included, {gaps.Count} gaps): least {sorted[0]}, median {sorted[sorted.Count / 2]}, most {sorted[^1]}; the gaps in order [{string.Join(", ", gaps)}]");
        }
        var killers = unitDeaths.Where(u => u.Tick >= t0 && Wins(u.Victim)).GroupBy(u => u.By).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal);
        output.WriteLine($"the winning side's units killed after T0: {unitDeaths.Count(u => u.Tick >= t0 && Wins(u.Victim))}: {string.Join(", ", killers.Select(g => $"{g.Key} {g.Count()}"))}");
        output.WriteLine($"the losing side's units killed after T0: {unitDeaths.Count(u => u.Tick >= t0 && !Wins(u.Victim))}");

        Assert.True(sim.MatchOver, $"{name}: no end by {Bound}");
        Assert.Equal(expectedEnd, sim.TickNumber);
    }

    private static string Side(World w, int p)
    {
        int team = w.Config.SeatOf(p).Team;
        return team == 0 ? $"p{p}" : $"t{team}";
    }

    private static int ArmyWorth(World w, int p)
    {
        int worth = 0;
        UnitStore u = w.Units;
        for (int s = 0; s < u.Capacity; s++)
            if (u.Alive[s] && u.Owner[s] == p && !EconomySystem.IsWorker(w, s)) worth += w.Data.Units[u.TypeId[s]].UnitWorth;
        return worth;
    }

    /// <summary>Whether a live member of seat <paramref name="p"/>'s wave is engaged with a building (its target a building).</summary>
    private static bool Engaged(World w, AiPlayer ai, int p)
    {
        Blackboard b = ai.Board;
        if (!b.WaveActive) return false;
        UnitStore u = w.Units;
        for (int s = 0; s < u.Capacity; s++)
            if (u.Alive[s] && u.Owner[s] == p && b.WaveGeneration[s] == u.Generation[s] && u.TargetIsBuilding[s] && u.Target[s].Generation != 0) return true;
        return false;
    }

    /// <summary>What killed a unit: friendly fire (the killer not an enemy), else its last attacker before the tick (a unit of the killer), else a killer's tower in reach, else the killer's nearest unit.</summary>
    private static string KilledBy(World w, in DeathEvent e, EntityHandle[] lastAttacker)
    {
        if (e.KillerOwner < 0) return "no killer";
        if (!w.IsEnemy(e.KillerOwner, e.VictimOwner)) return "friendly fire (own or an ally's splash)";
        GameData d = w.Data;
        UnitStore u = w.Units;
        EntityHandle la = lastAttacker[e.Victim.Index];
        if (la.Generation != 0 && u.Owner[la.Index] == e.KillerOwner) return $"unit {d.Units[u.TypeId[la.Index]].Key}";
        BuildingStore b = w.Buildings;
        for (int k = 0; k < b.Capacity; k++)
        {
            if (!b.Alive[k] || b.Owner[k] != e.KillerOwner || b.UnderConstruction[k]) continue;
            BuildingDef def = d.Buildings[b.TypeId[k]];
            if (def.Attack == null) continue;
            float reach = def.Attack.Range + Math.Max(def.FootprintWidth, def.FootprintHeight) * Map.MapConstants.CellSize + 2f;
            if (Vector2.DistanceSquared(CombatSystem.BuildingCentre(w, k), e.Position) <= reach * reach) return $"tower {def.Key}";
        }
        int best = -1;
        float least = float.MaxValue;
        for (int s = 0; s < u.Capacity; s++)
        {
            if (!u.Alive[s] || u.Owner[s] != e.KillerOwner) continue;
            float dd = Vector2.DistanceSquared(u.Position[s], e.Position);
            if (dd < least)
            {
                least = dd;
                best = s;
            }
        }
        return best < 0 ? "unknown" : $"unit {d.Units[u.TypeId[best]].Key} (nearest)";
    }

    /// <summary>The think hook: the episode bookkeeping, the dropped members and the think's bucket (all from the seat's board and view).</summary>
    private static void OnThink(World w, AiPlayer a, SeatTrack track)
    {
        Blackboard b = a.Board;
        GameData d = a.Data;
        var members = new List<(int Slot, int Generation, int Half, bool FightsOn)>();
        int armyHalf = 0, armyWorth = 0, freeHalf = 0, freeWorth = 0, freeCount = 0, memberHalf = 0;
        for (int k = 0; k < a.ArmyCount; k++)
        {
            int slot = a.ArmySlots[k];
            if (!a.View.TryGetUnit(slot, out SeenUnit u)) continue;
            UnitDef def = d.Units[u.TypeId];
            armyHalf += def.HalfPop;
            armyWorth += def.UnitWorth;
            if (u.State != UnitState.Casting)
            {
                freeHalf += def.HalfPop;
                freeWorth += def.UnitWorth;
                freeCount++;
            }
            if (MilitaryManager.Member(a, slot, out _))
            {
                members.Add((slot, u.Handle.Generation, def.HalfPop, (b.WaveFlag[slot] & MilitaryManager.FightsOn) != 0));
                memberHalf += def.HalfPop;
            }
        }
        bool active = b.WaveActive;
        if (track.PrevActive && !active && track.Open != null)
        {
            Episode ep = track.Open;
            ep.End = a.Now;
            if (b.WaveRecalls > track.PrevRecalls) ep.Cause = "ended by the defense";
            else if (a.View.MatchOver) ep.Cause = "the match over";
            else
            {
                // As MilitaryManager.Wave counts: a Hard seat's wounded members not fighting on are pulled back first (no loss).
                int live = 0, half = 0, start = track.PrevStartHalf;
                foreach (var m in track.PrevMembers)
                    if (a.View.TryGetUnit(m.Slot, out SeenUnit u) && u.Handle.Generation == m.Generation)
                    {
                        if (!m.FightsOn && MilitaryManager.Wounded(a, u))
                        {
                            start -= m.Half;
                            continue;
                        }
                        live++;
                        half += m.Half;
                    }
                if (live == 0) ep.Cause = "no member left";
                else if (half < (1f - a.Def.RetreatLossFraction) * start) ep.Cause = "lost retreat.lossFraction";
                else if (a.Now - b.WaveBusyTick > a.Rules.WaveCooldownTicks) ep.Cause = "idle for a cooldown (BUG-0598)";
                else if (b.Defending) ep.Cause = "target gone and none known (defended)";
                else ep.Cause = $"other (members {live}, half {half} of start {track.PrevStartHalf}, busy {b.WaveBusyTick})";
            }
            track.Open = null;
        }
        else if (track.PrevActive && active && track.Open != null)
        {
            if (b.Hunting && !track.PrevHunting) track.Open.ToHunt++;
            if (!b.Hunting && track.PrevHunting) track.Open.ToBuilding++;
            int pulls = b.WavePulls - track.PrevPulls;
            foreach (var m in track.PrevMembers)
            {
                if (members.Exists(x => x.Slot == m.Slot && x.Generation == m.Generation)) continue;
                if (!a.View.TryGetUnit(m.Slot, out SeenUnit u) || u.Handle.Generation != m.Generation) continue; // died: not a drop
                UnitDef def = d.Units[u.TypeId];
                string why;
                if (pulls > 0)
                {
                    pulls--;
                    why = "pulled by the defense";
                }
                else if (def.Attack.Targets == AttackTargets.Units) why = "units-only attacker (BUG-0591)";
                else if (MilitaryManager.Wounded(a, u)) why = "wounded, pulled back (Hard)";
                else why = "MaxTries: could not get there (BUG-0595/0596)";
                track.Drops.Add((a.Now, why));
            }
        }
        if (!track.PrevActive && active)
        {
            var ep = new Episode
            {
                Start = a.Now, Hunt = b.Hunting, MembersAtStart = members.Count, ArmyAtStart = a.ArmyCount,
                MemberHalfAtStart = memberHalf, ArmyHalfAtStart = armyHalf,
            };
            track.Episodes.Add(ep);
            track.Open = ep;
            track.Starts.Add((a.Now, b.Hunting));
        }

        var th = new Think
        {
            Tick = a.Now, FreeHalf = freeHalf, FreeWorth = freeWorth, FreeCount = freeCount, ArmyHalf = armyHalf, ArmyWorth = armyWorth,
            ArmyCount = a.ArmyCount, Members = members.Count, NonMembers = active ? a.ArmyCount - members.Count : 0,
            Sweep = b.HuntSweep, SightAge = b.EnemyUnitTick < 0 ? -1 : a.Now - b.EnemyUnitTick, Target = b.WaveTargetPoint,
        };
        float scale = a.Knobs.WaveSizeMultiplier;
        float minHalf = a.Opening.AttackMinHalfPop * scale, minCost = a.Opening.AttackMinCost * scale;
        bool starved = a.StarvedWaveDue;
        if (b.Defending) th.Bucket = 0;
        else if (active && !b.Hunting) th.Bucket = Engaged(w, a, a.Player) ? 1 : 2;
        else if (active) th.Bucket = 3;
        else if (a.Now < b.WaveCooldownUntil) th.Bucket = 4;
        else if (b.KnownEnemyBuildings > 0)
        {
            if (freeCount == 0 || !starved && (freeHalf < minHalf || freeWorth < minCost)) th.Bucket = 5;
            else
            {
                th.Bucket = 7;
                th.Why = "a building known, the free army at the threshold, no wave";
            }
        }
        else
        {
            th.Bucket = 6;
            if (b.WavesStarted == 0 && !starved) th.Why = "no wave sent before";
            else if (a.View.MatchOver) th.Why = "the match over";
            else if (freeCount == 0) th.Why = "no free army unit";
            else
            {
                th.Bucket = 7;
                th.Why = "no building known, a hunt allowed, none started";
            }
        }
        track.Thinks.Add(th);
        track.PrevActive = active;
        track.PrevHunting = b.Hunting;
        track.PrevWaves = b.WavesStarted;
        track.PrevHunts = b.HuntsStarted;
        track.PrevRecalls = b.WaveRecalls;
        track.PrevPulls = b.WavePulls;
        track.PrevStartHalf = b.WaveStartHalfPop;
        track.PrevMembers = members;
    }

    private void Report(World w, AiPlayer a, SeatTrack track, int t0, int end, List<int> razedEnemy)
    {
        int p = a.Player;
        var after = track.Thinks.Where(th => th.Tick >= t0).ToList();
        float scale = a.Knobs.WaveSizeMultiplier;
        output.WriteLine("");
        output.WriteLine($"WINNING SEAT {p} ({w.Config.SeatOf(p).Difficulty}): {after.Count} thinks from T0 {t0} to {end}; waves started (whole match) {a.Board.WavesStarted}, hunts {a.Board.HuntsStarted}, defenses {a.Board.Defenses}, wave recalls {a.Board.WaveRecalls}, pulls {a.Board.WavePulls}");
        for (int k = 0; k < BucketNames.Length; k++)
        {
            int c = after.Count(th => th.Bucket == k);
            output.WriteLine($"  {BucketNames[k],-62} {c,5}  {(after.Count == 0 ? 0 : 100.0 * c / after.Count),5:0.0}%");
        }
        var five = after.Where(th => th.Bucket == 5).ToList();
        if (five.Count > 0)
            output.WriteLine($"  (5) the free army against the threshold ({a.Opening.AttackMinHalfPop * scale / 2.0} pop, {a.Opening.AttackMinCost * scale} worth): free pop mean {five.Average(th => th.FreeHalf) / 2.0:0.0} (least {five.Min(th => th.FreeHalf) / 2.0}, most {five.Max(th => th.FreeHalf) / 2.0}), free worth mean {five.Average(th => th.FreeWorth):0} (least {five.Min(th => th.FreeWorth)}, most {five.Max(th => th.FreeWorth)}); the whole army pop mean {five.Average(th => th.ArmyHalf) / 2.0:0.0}, units mean {five.Average(th => th.ArmyCount):0.0}");
        foreach (var g in after.Where(th => th.Bucket >= 6).GroupBy(th => $"{BucketNames[th.Bucket]}: {th.Why}").OrderBy(g => g.Key, StringComparer.Ordinal))
            output.WriteLine($"  {g.Key}: {g.Count()} (first {g.Min(th => th.Tick)}, last {g.Max(th => th.Tick)})");
        var hunts = after.Where(th => th.Bucket == 3).ToList();
        if (hunts.Count > 0)
        {
            int sighting = hunts.Count(th => th.Sweep < 0), changes = 0;
            for (int i = 1; i < hunts.Count; i++)
                if (hunts[i].Target != hunts[i - 1].Target) changes++;
            output.WriteLine($"  (3) hunting: following a sighting {sighting}, sweeping {hunts.Count - sighting}; the target moved {changes} times; distinct sweep points aimed at {hunts.Where(th => th.Sweep >= 0).Select(th => th.Sweep).Distinct().Count()}");
        }
        var out_ = after.Where(th => th.Bucket is 1 or 2 or 3).ToList();
        if (out_.Count > 0)
            output.WriteLine($"  army units not members while a wave or hunt is out: mean {out_.Average(th => th.NonMembers):0.0} of a mean army of {out_.Average(th => th.ArmyCount):0.0} (most {out_.Max(th => th.NonMembers)}); members mean {out_.Average(th => th.Members):0.0}");
        int wavesAfter = track.Starts.Count(s => s.Tick >= t0 && !s.Hunt), huntsAfter = track.Starts.Count(s => s.Tick >= t0 && s.Hunt);
        int toHunt = track.Episodes.Where(e => e.End < 0 || e.End >= t0).Sum(e => e.ToHunt);
        output.WriteLine($"  from T0: waves started {wavesAfter}, hunts started {huntsAfter} (+ {toHunt} waves turned into hunts)");
        foreach (var g in track.Drops.Where(x => x.Tick >= t0).GroupBy(x => x.Why).OrderBy(g => g.Key, StringComparer.Ordinal))
            output.WriteLine($"  members dropped alive after T0: {g.Key} {g.Count()}");
        var ends = track.Episodes.Where(e => e.End >= t0 || e.End < 0 && e.Start <= end).GroupBy(e => e.Cause).OrderBy(g => g.Key, StringComparer.Ordinal);
        output.WriteLine($"  wave / hunt ends after T0 by cause: {string.Join("; ", ends.Select(g => $"{g.Key} {g.Count()}"))}");
        output.WriteLine("  waves and hunts out at or after T0 (start-end: kind, members / army at the start (pop), ticks to the first member engaged with a building, enemy buildings razed while out (by anyone), times it turned into a hunt / a hunt found a building, end cause):");
        foreach (Episode e in track.Episodes.Where(e => e.End < 0 || e.End >= t0))
        {
            int stop = e.End < 0 ? end : e.End, razed = razedEnemy.Count(t => t > e.Start && t <= stop);
            output.WriteLine($"    {e.Start}-{stop}: {(e.Hunt ? "hunt" : "wave")}, {e.MembersAtStart} / {e.ArmyAtStart} ({e.MemberHalfAtStart / 2.0} / {e.ArmyHalfAtStart / 2.0} pop), first on a building {(e.FirstEngaged < 0 ? "never" : $"+{e.FirstEngaged - e.Start}")}, razed {razed}, {e.ToHunt} / {e.ToBuilding}, {e.Cause}");
        }
    }

    private void Census(Simulation sim, SeatTrack?[] tracks)
    {
        World w = sim.World;
        GameData d = w.Data;
        int n = w.Config.PlayerCount;
        var parts = new List<string>();
        for (int p = 0; p < n; p++)
        {
            int buildings = 0, towers = 0, sites = 0, workers = 0, army = 0;
            BuildingStore b = w.Buildings;
            for (int k = 0; k < b.Capacity; k++)
            {
                if (!b.Alive[k] || b.Owner[k] != p) continue;
                if (b.UnderConstruction[k]) sites++;
                else if (d.Buildings[b.TypeId[k]].Attack != null) towers++;
                else buildings++;
            }
            UnitStore u = w.Units;
            for (int s = 0; s < u.Capacity; s++)
                if (u.Alive[s] && u.Owner[s] == p)
                {
                    if (EconomySystem.IsWorker(w, s)) workers++;
                    else army++;
                }
            string known = "";
            if (sim.AiOf(p) is AiPlayer ai && tracks[p] != null)
            {
                int alive = 0;
                for (int k = 0; k < b.Capacity; k++)
                    if (b.Alive[k] && w.IsEnemy(p, b.Owner[k]) && !w.IsDefeated(b.Owner[k])) alive++;
                known = $", knows {ai.Board.KnownEnemyBuildings} of {alive} enemy buildings";
            }
            if (sim.AiOf(p) is AiPlayer h && h.Board.WaveActive && h.Board.Hunting && tracks[p] != null)
            {
                Blackboard hb = h.Board;
                int members = 0;
                Vector2 sum = Vector2.Zero;
                for (int s = 0; s < u.Capacity; s++)
                    if (u.Alive[s] && u.Owner[s] == p && hb.WaveGeneration[s] == u.Generation[s])
                    {
                        members++;
                        sum += u.Position[s];
                    }
                int visited = 0;
                foreach (bool v in hb.HuntVisited) if (v) visited++;
                known += $", HUNT: sweep {hb.HuntSweep} pass {hb.HuntPass} ring {hb.HuntRing}, target ({hb.WaveTargetPoint.X:0},{hb.WaveTargetPoint.Y:0}), {members} members at ({(members == 0 ? 0 : sum.X / members):0},{(members == 0 ? 0 : sum.Y / members):0}), visited {visited} / {hb.HuntVisited.Length}, sighting {(hb.EnemyUnitTick < 0 ? "none" : $"({hb.EnemyUnitPoint.X:0},{hb.EnemyUnitPoint.Y:0}) at {hb.EnemyUnitTick}")}";
            }
            if (buildings + towers + sites is > 0 and <= 25)
            {
                var at = new List<string>();
                for (int k = 0; k < b.Capacity; k++)
                    if (b.Alive[k] && b.Owner[k] == p)
                    {
                        Vector2 c = CombatSystem.BuildingCentre(w, k);
                        at.Add($"{d.Buildings[b.TypeId[k]].Key}@({c.X:0},{c.Y:0})");
                    }
                known += $", at [{string.Join(" ", at)}]";
            }
            parts.Add($"p{p}{(w.IsDefeated(p) ? " OUT" : "")}: units {army} + {workers} workers, army worth {ArmyWorth(w, p)}, buildings {buildings} + {towers} towers + {sites} sites, bank {w.Gold[p]} / {w.Wood[p]}, pop {w.HalfPop[p] / 2.0} / {w.HalfPopCap[p] / 2.0}{known}");
        }
        output.WriteLine($"CENSUS {sim.TickNumber}: {string.Join("; ", parts)}");
    }
}
