using Rts.Sim.Ai;
using Rts.Sim.Commands;
using Rts.Sim.Tests.QA;
using Rts.Sim.Tests.Save;
using Xunit.Abstractions;

namespace Rts.Sim.Tests.Stress;

/// <summary>
/// QA, M6-SH4 (session 2026-11-29-0917, tier full): the forced reserve (BUG-1933's cure) on shipped matches. Every AI seat
/// of each match runs <see cref="M6SH4QaTests.HoldWatch"/> (no Build paid from under a named forced reserve but its own step's
/// and a drop-off; the reserve only named while its "when" holds) and a census of the known gap the decision leaves (a seat
/// that has lost every army building it had while it keeps a worker and has sent no wave: it plays as the base). A save
/// taken between naming and paying is loaded in a second process (a child <c>dotnet test</c>) and must follow the run.
/// </summary>
[Trait("Category", "Stress")]
public class M6SH4ForcedReserveQaStressTests(ITestOutputHelper output)
{
    private const int Bound = 72_000;
    private const string Variable = "RTS_QA_M6SH4_SAVE_CHILD", Marker = "M6SH4-SAVE ";

    /// <summary>Per seat: the watch and the gap census (first think at which a seat that had an army building has none, no wave sent, a worker).</summary>
    private sealed class Seat
    {
        public M6SH4QaTests.HoldWatch Watch = null!;
        public bool HadArmy;
        public int GapAt = -1, ArmyBuilds;
    }

    private static bool OwnsArmy(AiPlayer a)
    {
        for (int k = 0; k < a.OwnBuildingCount; k++)
            if (a.TrainsArmy[a.OwnBuildingTypes[k]]) return true;
        return false;
    }

    private static Seat[] Watch(Simulation sim)
    {
        int n = sim.World.Config.PlayerCount;
        var seats = new Seat[n];
        for (int p = 0; p < n; p++)
        {
            AiPlayer? ai = sim.AiOf(p);
            if (ai == null) continue;
            var s = new Seat();
            seats[p] = s;
            s.Watch = new M6SH4QaTests.HoldWatch(ai, a =>
            {
                bool army = OwnsArmy(a);
                if (army) s.HadArmy = true;
                else if (s.HadArmy && s.GapAt < 0 && a.Board.WavesStarted == 0 && a.WorkerCount > 0) s.GapAt = a.Now;
            }, c => { if (c.Kind == CommandKind.Build && (uint)c.TypeId < (uint)ai.TrainsArmy.Length && ai.TrainsArmy[c.TypeId] && ai.ForcedReserve) s.ArmyBuilds++; });
        }
        return seats;
    }

    /// <summary>
    /// The three maps' two-seat seeds 1-8 (Normal v Normal, <see cref="CriterionMatch.Build"/>), to the end or 72,000: QA's
    /// invariant holds on every seat; printed per match: end, per seat the forced thinks, the longest run of forced thinks,
    /// the army Builds sent under it, and the gap census (QA focus (1): how often a seat is razed to its workers before its
    /// first wave).
    /// </summary>
    [Theory]
    [InlineData("vathar_crossing")]
    [InlineData("raraku")]
    [InlineData("pale_hills")]
    public void TwoSeats_Seeds1To8_TheForcedReserveHoldsOnlyWhatItShould_AndTheGapIsCounted(string map)
    {
        int gaps = 0, forcedSeats = 0;
        var bad = new List<string>();
        for (ulong seed = 1; seed <= 8; seed++)
        {
            Simulation sim = CriterionMatch.Build(map, seed);
            Seat[] seats = Watch(sim);
            while (sim.TickNumber < Bound && !sim.MatchOver) sim.Tick();
            var line = new System.Text.StringBuilder($"{map} seed {seed}: {(sim.MatchOver ? $"over at {sim.TickNumber}, {CriterionMatch.Winner(sim.World)}" : $"open at {sim.TickNumber}")}");
            for (int p = 0; p < seats.Length; p++)
            {
                Seat s = seats[p];
                line.Append($" | seat {p}: {s.Watch.Text}, army Builds under it {s.ArmyBuilds}, gap {(s.GapAt < 0 ? "none" : s.GapAt.ToString())}");
                if (s.GapAt >= 0) gaps++;
                if (s.Watch.ForcedThinks > 0) forcedSeats++;
                bad.AddRange(s.Watch.Violations.Select(v => $"{map} seed {seed} seat {p}: {v}"));
            }
            output.WriteLine(line.ToString());
        }
        output.WriteLine($"{map}: seats forced {forcedSeats} of 16; seats in the gap (razed to workers before a wave) {gaps} of 16");
        Assert.True(bad.Count == 0, string.Join(Environment.NewLine, bad.Take(20)));
    }

    /// <summary>
    /// BUG-1974's match (Vathar Crossing seed 1, 2v2 1 / 2 / 1 / 2), run to 100,000 with QA's invariant on every seat: printed
    /// per seat at 72,000 and at the end, whether the forced reserve is named, its workers, units, buildings and bank, so the
    /// report can say what holds the match open (the forced reserve starving a seat, or the winner not finishing it).
    /// </summary>
    [Fact]
    public void Bug1974_TheTwoVersusTwoSeed1_WhatHoldsItOpen()
    {
        Simulation sim = CriterionMatch.Build("vathar_crossing", 1, 4, new[] { 1, 2, 1, 2 });
        Seat[] seats = Watch(sim);
        var forcedNow = new bool[4];
        for (int p = 0; p < 4; p++)
        {
            int seat = p;
            Action<AiPlayer>? prev = sim.AiOf(p)!.ThoughtForTests;
            sim.AiOf(p)!.ThoughtForTests = a => { prev?.Invoke(a); forcedNow[seat] = a.ForcedReserve; };
        }
        void Print(string when)
        {
            World w = sim.World;
            for (int p = 0; p < 4; p++)
            {
                int units = 0, workers = 0, buildings = 0;
                for (int i = 0; i < w.Units.Capacity; i++)
                    if (w.Units.Alive[i] && w.Units.Owner[i] == p) { units++; if (w.Config.Data!.Units[w.Units.TypeId[i]].IsWorker) workers++; }
                for (int k = 0; k < w.Buildings.Capacity; k++)
                    if (w.Buildings.Alive[k] && w.Buildings.Owner[k] == p) buildings++;
                AiPlayer a = sim.AiOf(p)!;
                output.WriteLine($"{when} tick {sim.TickNumber} seat {p}: defeated {w.IsDefeated(p)}, units {units} (workers {workers}), buildings {buildings}, bank {w.Ledger.Gold[p]}/{w.Ledger.Wood[p]}, waves {a.Board.WavesStarted}, forced now {forcedNow[p]}, {seats[p].Watch.Text}, army Builds under it {seats[p].ArmyBuilds}");
            }
        }
        while (sim.TickNumber < 100_000 && !sim.MatchOver)
        {
            sim.Tick();
            if (sim.TickNumber == Bound) Print("at the bound");
        }
        Print(sim.MatchOver ? "over" : "open");
        var bad = new List<string>();
        for (int p = 0; p < 4; p++) bad.AddRange(seats[p].Watch.Violations.Select(v => $"seat {p}: {v}"));
        Assert.True(bad.Count == 0, string.Join(Environment.NewLine, bad.Take(20)));
    }

    private static string Follow(Simulation sim)
    {
        int firstArmyBuild = -1;
        for (int p = 0; p < sim.World.Config.PlayerCount; p++)
        {
            AiPlayer ai = sim.AiOf(p)!;
            ai.SentForTests = c =>
            {
                if (firstArmyBuild < 0 && c.Kind == CommandKind.Build && ai.TrainsArmy[c.TypeId]) firstArmyBuild = c.Tick;
            };
        }
        while (sim.TickNumber < Bound && !sim.MatchOver) sim.Tick();
        return $"first army Build after the save at {firstArmyBuild}; over {sim.MatchOver} at {sim.TickNumber}; end hash {sim.StateHash():X16}";
    }

    /// <summary>
    /// QA focus (2), "a save in another process between naming and paying": Pale Hills seed 1 (two seats), saved at the first
    /// tick between thinks (think tick + 7) after a think whose forced reserve was named and before that seat's army Build;
    /// the bytes loaded in a child process follow to the same first army Build, end tick and end hash as this process.
    /// </summary>
    [Fact]
    public void PaleHillsSeed1_SavedUnderTheForcedReserve_LoadedInAChildProcess_FollowsTheRun()
    {
        string? path = Environment.GetEnvironmentVariable(Variable);
        if (path != null)
        {
            Simulation child = SaveTestRun.Load(TestSim.Data, File.ReadAllBytes(path));
            output.WriteLine(Marker + Follow(child));
            return;
        }
        Simulation sim = CriterionMatch.Build("pale_hills", 1);
        int forcedSeat = -1, forcedAt = -1;
        for (int p = 0; p < 2; p++)
        {
            int seat = p;
            sim.AiOf(p)!.ThoughtForTests = a => { if (forcedAt < 0 && a.ForcedReserve) (forcedAt, forcedSeat) = (a.Now, seat); };
        }
        while (sim.TickNumber < Bound && !sim.MatchOver)
        {
            sim.Tick();
            if (forcedAt >= 0 && sim.TickNumber % sim.AiOf(forcedSeat)!.ThinkTicks == 7) break;
        }
        Assert.True(forcedAt >= 0, "no seat named the forced reserve");
        for (int p = 0; p < 2; p++) sim.AiOf(p)!.ThoughtForTests = null;
        byte[] bytes = SaveTestRun.Save(sim);
        int savedAt = sim.TickNumber;
        string file = Path.Combine(Path.GetTempPath(), $"rts-qa-m6sh4-{Environment.ProcessId}.sav");
        File.WriteAllBytes(file, bytes);
        try
        {
            string mine = Follow(sim);
            output.WriteLine($"forced at {forcedAt} (seat {forcedSeat}), saved at {savedAt} ({bytes.Length} bytes); this process: {mine}");
            string child = MapFileTests.RunChild(typeof(M6SH4ForcedReserveQaStressTests), nameof(PaleHillsSeed1_SavedUnderTheForcedReserve_LoadedInAChildProcess_FollowsTheRun),
                Variable, Marker, seconds: 900, value: file);
            output.WriteLine($"the child: {child}");
            Assert.Equal(mine, child);
            Assert.DoesNotContain("at -1;", mine); // the army Build came after the save
        }
        finally
        {
            File.Delete(file);
        }
    }
}
