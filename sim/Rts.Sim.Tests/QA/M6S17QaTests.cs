using Rts.Sim.Ai;
using Rts.Sim.Data;
using Rts.Sim.Entities;
using Xunit.Abstractions;

namespace Rts.Sim.Tests.QA;

/// <summary>
/// QA, M6-S17 (session 2026-11-29-2217, tier full): an independent re-derivation of the developer's trace
/// (<see cref="Stress.WinnerFinishTraceTests"/>). No AI hook is installed: a seat's think is detected by its
/// <see cref="AiPlayer.Thinks"/> counter rising across a tick, and the think's bucket is read from its board after that tick
/// (the board is written only in a think). The army worth is summed over every tick, not only think ticks, so T0 here is
/// "the first think tick after the last tick at which the losing side's army worth exceeded a third of the winning side's".
/// The match runs with no hook, so its end tick and state hash also show that the developer's hooks change no play (the
/// developer's trace printed the same end hashes with its hooks installed). Soak: by name only, Release.
/// </summary>
[Trait("Category", "Soak")]
public class M6S17QaTests(ITestOutputHelper output)
{
    private const int Bound = 144_000;

    [Fact]
    public void M1_Probe() => Probe(CriterionMatch.Build("vathar_crossing", 1, 4, new[] { 1, 2, 1, 2 }), 82_398, 0x23FCC5DBE1AB0A89UL);

    [Fact]
    public void M2_Probe() => Probe(Tally("pale_hills", 1, 0), 105_094, 0x64256DA2A8241836UL);

    [Fact]
    public void M3_Probe() => Probe(Tally("pale_hills", 1, 1), 90_357, 0x4FF2B59C634CF8F7UL);

    private static Simulation Tally(string map, ulong seed, int hardSeat)
    {
        GameData data = TestSim.Data;
        AiDifficulty a = hardSeat == 0 ? AiDifficulty.Hard : AiDifficulty.Normal, b = hardSeat == 0 ? AiDifficulty.Normal : AiDifficulty.Hard;
        int size = data.Maps[data.FindMap(map)].Size;
        PlayerSeat[] seats = { new(0, SeatController.Ai, a), new(1, SeatController.Ai, b) };
        return AiScenes.Generated(seats, seed, false, out _, data: data, configure: c => c with { MapId = map, Map = c.Map with { Width = size, Height = size } });
    }

    private static int Worth(World w, int p)
    {
        int s = 0;
        for (int i = 0; i < w.Units.Capacity; i++)
            if (w.Units.Alive[i] && w.Units.Owner[i] == p && !w.Data.Units[w.Units.TypeId[i]].IsWorker) s += w.Data.Units[w.Units.TypeId[i]].UnitWorth;
        return s;
    }

    private void Probe(Simulation sim, int expectedEnd, ulong expectedHash)
    {
        World w = sim.World;
        int n = w.Config.PlayerCount;
        var thinkLog = new List<(int Tick, int Seat, int Bucket, int Army, int Members, bool Active)>();
        var worth = new List<(int Tick, int[] W)>();
        var prevThinks = new int[n];
        var wavesAt = new List<(int Tick, int Seat, bool Hunt)>();
        var prevWaves = new int[n];
        var prevHunts = new int[n];
        while (!sim.MatchOver && sim.TickNumber < Bound)
        {
            int t = sim.TickNumber;
            sim.Tick();
            var ws = new int[n];
            for (int p = 0; p < n; p++) ws[p] = Worth(w, p);
            worth.Add((t, ws));
            for (int p = 0; p < n; p++)
            {
                if (sim.AiOf(p) is not AiPlayer ai || ai.Thinks == prevThinks[p]) continue;
                Assert.Equal(prevThinks[p] + 1, ai.Thinks);
                prevThinks[p] = ai.Thinks;
                Blackboard b = ai.Board;
                if (b.WavesStarted != prevWaves[p]) wavesAt.Add((t, p, false));
                if (b.HuntsStarted != prevHunts[p]) wavesAt.Add((t, p, true));
                prevWaves[p] = b.WavesStarted;
                prevHunts[p] = b.HuntsStarted;
                int army = 0, members = 0;
                bool engaged = false;
                for (int i = 0; i < w.Units.Capacity; i++)
                {
                    if (!w.Units.Alive[i] || w.Units.Owner[i] != p || w.Data.Units[w.Units.TypeId[i]].IsWorker) continue;
                    army++;
                    if (b.WaveActive && b.WaveGeneration[i] == w.Units.Generation[i] && b.WaveFlag[i] != MilitaryManager.ToRally)
                    {
                        members++;
                        if (w.Units.TargetIsBuilding[i] && w.Units.Target[i].Generation != 0) engaged = true;
                    }
                }
                int bucket;
                if (b.Defending) bucket = 1;
                else if (b.WaveActive && b.Hunting) bucket = 3;
                else if (b.WaveActive) bucket = engaged ? 21 : 22;
                else if (t < b.WaveCooldownUntil) bucket = 4;
                else if (b.KnownEnemyBuildings > 0) bucket = 5;
                else bucket = 6;
                thinkLog.Add((t, p, bucket, army, members, b.WaveActive));
            }
        }
        ulong hash = sim.StateHash();
        string winner = CriterionMatch.Winner(w);
        output.WriteLine($"end {sim.TickNumber}, over {sim.MatchOver}, winner {winner}, hash {hash:X16}");
        bool Wins(int p) => (w.Config.SeatOf(p).Team == 0 ? $"p{p}" : $"t{w.Config.SeatOf(p).Team}") == winner;
        int lastOver = -1;
        foreach (var (tick, ws) in worth)
        {
            int win = 0, lose = 0;
            for (int p = 0; p < n; p++)
                if (Wins(p)) win += ws[p];
                else lose += ws[p];
            if (3 * lose > win) lastOver = tick;
        }
        int t0 = thinkLog.Where(x => x.Tick > lastOver && Wins(x.Seat)).Select(x => x.Tick).DefaultIfEmpty(sim.TickNumber).Min();
        output.WriteLine($"last tick the loser's worth > a third of the winner's: {lastOver}; T0 (first winning think after it) {t0}");
        for (int p = 0; p < n; p++)
        {
            if (!Wins(p) || sim.AiOf(p) is not AiPlayer ai) continue;
            var after = thinkLog.Where(x => x.Seat == p && x.Tick >= t0).ToList();
            output.WriteLine($"seat {p}: thinks from T0 {after.Count} (total {ai.Thinks})");
            foreach (int k in new[] { 1, 21, 22, 3, 4, 5, 6 })
            {
                int c = after.Count(x => x.Bucket == k);
                output.WriteLine($"  bucket {k}: {c} ({(after.Count == 0 ? 0 : 100.0 * c / after.Count):0.0} %)");
            }
            var outThinks = after.Where(x => x.Active).ToList();
            if (outThinks.Count > 0)
                output.WriteLine($"  while a wave/hunt is out: army mean {outThinks.Average(x => x.Army):0.0}, members mean {outThinks.Average(x => x.Members):0.0}, non-members mean {outThinks.Average(x => x.Army - x.Members):0.0}");
            output.WriteLine($"  waves / hunts started at or after T0: {string.Join(", ", wavesAt.Where(x => x.Seat == p && x.Tick >= t0).Select(x => $"{(x.Hunt ? "hunt" : "wave")}@{x.Tick}"))}; the last before T0: {string.Join(", ", wavesAt.Where(x => x.Seat == p && x.Tick < t0).TakeLast(2).Select(x => $"{(x.Hunt ? "hunt" : "wave")}@{x.Tick}"))}");
        }
        Assert.True(sim.MatchOver);
        Assert.Equal(expectedEnd, sim.TickNumber);
        Assert.Equal(expectedHash, hash);
    }
}
