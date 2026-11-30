using System.Collections.Concurrent;
using System.Text.Json.Nodes;
using Rts.Sim.Ai;
using Rts.Sim.Data;
using Xunit.Abstractions;

namespace Rts.Sim.Tests.Content;

/// <summary>
/// D44 scope F: the first measurement of the Shadow computer player (a report, rule 48: only its preconditions and criterion 9
/// are asserted). The Shadow's <c>standard</c> on seat 0 against each faction's <c>standard</c> (the Shadow's own included) on
/// Vathar Crossing, Pale Hills and Raraku, seeds 1 and 2, Normal against Normal to 15:00; one Easy and one Hard match against
/// each faction (both seats at that difficulty; Vathar Crossing, seed 1); and three of the Normal matches played on to their
/// end or 72,000 ticks. The opponents play their <c>standard</c> because the copy keeps only that opening in their files (a
/// seat with one opening plays it); the Shadow's own file has one. Per match: Age II, the first wave's time and army pop,
/// units alive by type at 10:00 and 15:00, the most Hounds alive (every tick), Wraith-binding, Summon Wraiths casts resolved,
/// the seconds short of gold or wood (bank under 100 after 3:00) and starved (the AI's own state), the longest stretch the
/// Shadow seat sent no command while it held 100 gold and a worker, and the result.
/// </summary>
[Trait("Category", "Stress")]
public class ShadowShippedAiReportTests(ITestOutputHelper output)
{
    private const int Tps = SimConstants.TicksPerSecond;
    private const int Ten = 600 * Tps, Fifteen = 900 * Tps, Long = 72_000;

    private static readonly string[] Opponents = { "malazan", "whirlwind", "teblor", "shadow" };
    private static readonly string[] Maps = { "vathar_crossing", "pale_hills", "raraku" };

    /// <summary>The three Normal matches played on to the end: one each against the other three factions, one map each.</summary>
    private static readonly (string Opponent, string Map, ulong Seed)[] PlayedOut =
    {
        ("malazan", "vathar_crossing", 1), ("whirlwind", "pale_hills", 1), ("teblor", "raraku", 1),
    };

    internal sealed record Row(string Opponent, string Map, ulong Seed, AiDifficulty Difficulty, int Ticks, int AgeTwo, int FirstWave, double FirstWavePop,
        int Waves15, string Units10, string Units15, int MaxHounds, int MaxHoundsCounted, int Binding, int Casts, int WraithsMade, int GoldShort, int WoodShort,
        int Starved, int LongestIdle, string Result, double Army10, double Army15);

    /// <summary>The shipped data with every opponent's <c>ai.json</c> cut to its <c>standard</c> opening.</summary>
    internal static GameData StandardOnly() => AiScenes.DataWith(dir =>
    {
        foreach (string f in new[] { "malazan", "whirlwind", "teblor" })
            dir.EditJson($"factions/{f}/ai.json", root =>
            {
                JsonArray openings = root["openings"]!.AsArray();
                JsonNode keep = openings.Single(o => (string)o!["id"]! == "standard")!.DeepClone();
                openings.Clear();
                openings.Add(keep);
            });
    });

    private static readonly (string Key, string Short)[] Kinds =
    {
        ("shadow_thrall", "T"), ("shadow_edur_warrior", "W"), ("shadow_archer", "A"), ("shadow_aptorian_stalker", "S"),
        ("shadow_krisnan_sorcerer", "K"), ("shadow_hound", "H"), ("shadow_edur_ram", "R"), ("shadow_wraith", "Wr"),
    };

    private static string UnitsOf(World w, int p)
    {
        var u = w.Units;
        var n = new int[Kinds.Length];
        int[] types = Kinds.Select(k => w.Data.FindUnit(k.Key)).ToArray();
        for (int s = 0; s < u.Capacity; s++)
        {
            if (!u.Alive[s] || u.Owner[s] != p) continue;
            int k = Array.IndexOf(types, u.TypeId[s]);
            if (k >= 0) n[k]++;
        }
        return string.Join(" ", Kinds.Select((k, i) => $"{k.Short}{n[i]}"));
    }

    private static double ArmyPop(World w, int p)
    {
        var u = w.Units;
        int half = 0;
        for (int s = 0; s < u.Capacity; s++)
            if (u.Alive[s] && u.Owner[s] == p && w.Data.Units[u.TypeId[s]].Slot != UnitSlot.Worker) half += w.Data.Units[u.TypeId[s]].HalfPop;
        return half / 2.0;
    }

    private static int Count(World w, int p, int type)
    {
        var u = w.Units;
        int n = 0;
        for (int s = 0; s < u.Capacity; s++) if (u.Alive[s] && u.Owner[s] == p && u.TypeId[s] == type) n++;
        return n;
    }

    /// <summary>The checks of criterion 9 every 20 ticks: positions on the map, hit points and banks sane, the Hounds within their limit.</summary>
    private static void Invariants(Simulation sim, int hound, string at)
    {
        World w = sim.World;
        var u = w.Units;
        float max = Math.Max(w.NavGrid.Width, w.NavGrid.Height) * Rts.Sim.Map.MapConstants.CellSize;
        for (int i = 0; i < u.Capacity; i++)
        {
            if (!u.Alive[i]) continue;
            System.Numerics.Vector2 v = u.Position[i];
            Assert.True(float.IsFinite(v.X) && float.IsFinite(v.Y) && v.X >= 0 && v.Y >= 0 && v.X <= max && v.Y <= max, $"{at}: unit {i} at {v}");
            Assert.True(u.Hp[i] >= 1 && u.Hp[i] <= w.Data.Units[u.TypeId[i]].Hp * 10, $"{at}: unit {i} hp {u.Hp[i]}");
        }
        for (int p = 0; p < w.Gold.Length; p++)
        {
            Assert.True(w.Gold[p] >= 0 && w.Wood[p] >= 0 && w.HalfPop[p] >= 0, $"{at}: player {p} {w.Gold[p]} / {w.Wood[p]}, half-pop {w.HalfPop[p]}");
            if (w.FactionOf(p) == w.Data.Units[hound].Faction)
                Assert.True(Count(w, p, hound) <= w.Data.Units[hound].MaxAlive, $"{at}: player {p} has {Count(w, p, hound)} Hounds");
        }
    }

    internal static Row Play(GameData d, string opponent, string map, ulong seed, AiDifficulty difficulty, int until)
    {
        Simulation sim = ShadowShippedDeterminismTests.Match(d, opponent, seed, map, difficulty);
        World w = sim.World;
        const int p = 0;
        AiPlayer ai = sim.AiOf(p)!;
        Assert.Equal(d.FindFaction("shadow"), w.FactionOf(p));
        Assert.Equal("standard", ai.Opening.Id);
        Assert.Equal("standard", sim.AiOf(1)!.Opening.Id);
        int hound = d.FindUnit("shadow_hound"), worker = d.FindUnit("shadow_thrall");
        int binding = d.FindTech("shadow_wraith_binding"), summon = d.FindAbility("summon_wraiths");
        int ageTwo = -1, firstWave = -1, waves15 = 0, maxHounds = 0, maxCounted = 0, casts = 0, made = 0, goldShort = 0, woodShort = 0, starved = 0;
        double firstPop = 0, army10 = 0, army15 = 0;
        string units10 = "-", units15 = "-";
        int lastSent = ai.CommandsSent, idleSince = 0, longestIdle = 0, over = -1;
        while (sim.TickNumber < until && !(over >= 0 && sim.TickNumber >= Fifteen))
        {
            sim.Tick();
            int now = sim.TickNumber;
            if (over < 0 && sim.MatchOver) over = now;
            if (ageTwo < 0 && w.Age(p) >= 2) ageTwo = now;
            if (firstWave < 0 && ai.Board.WavesStarted > 0) (firstWave, firstPop) = (ai.Board.WaveStartTick, ai.Board.WaveStartHalfPop / 2.0);
            int hounds = Count(w, p, hound);
            maxHounds = Math.Max(maxHounds, hounds);
            if (w.UnitLimit(p, hound, out int counted, out _)) maxCounted = Math.Max(maxCounted, counted);
            foreach (Rts.Sim.Abilities.AbilityEvent e in w.AbilityEvents)
                if (e.Owner == p && e.Ability == summon && e.Resolved && !e.Dropped) casts++;
            if (ai.CommandsSent != lastSent || w.Gold[p] < 100 || Count(w, p, worker) == 0 || w.IsDefeated(p)) (lastSent, idleSince) = (ai.CommandsSent, now);
            else longestIdle = Math.Max(longestIdle, now - idleSince);
            if (now == Ten) (units10, army10) = (UnitsOf(w, p), ArmyPop(w, p));
            if (now == Fifteen) (units15, army15, waves15) = (UnitsOf(w, p), ArmyPop(w, p), ai.Board.WavesStarted);
            if (now % Tps == 0 && now > 180 * Tps && !w.IsDefeated(p))
            {
                if (w.Gold[p] < 100) goldShort++;
                if (w.Wood[p] < 100) woodShort++;
                if (ai.Board.StarvedSince >= 0) starved++;
            }
            if (now % 20 == 0) Invariants(sim, hound, $"{opponent} {map} {seed} {difficulty} tick {now}");
        }
        made = casts * (d.Abilities[summon].Effects[0].Count);
        if (units15 == "-" && sim.TickNumber < Fifteen) (units15, army15) = (UnitsOf(w, p), ArmyPop(w, p));
        string result = over < 0 ? (sim.TickNumber >= until ? "running" : "?")
            : w.MatchDrawn ? $"draw {Clock(over)}"
            : w.IsDefeated(p) ? $"Shadow lost {Clock(over)}" : $"Shadow won {Clock(over)}";
        return new Row(opponent, map, seed, difficulty, sim.TickNumber, ageTwo, firstWave, firstPop, waves15, units10, units15, maxHounds, maxCounted,
            w.TechResearchedTick(p, binding), casts, made, goldShort, woodShort, starved, longestIdle, result, army10, army15);
    }

    internal static string Clock(int tick) => tick < 0 ? "never" : $"{tick / Tps / 60}:{tick / Tps % 60:00}";

    [Fact]
    public void TheShadowComputerPlayer_FirstMeasurement()
    {
        GameData d = StandardOnly();
        var jobs = new List<(string O, string M, ulong S, AiDifficulty D, int Until)>();
        foreach (string o in Opponents)
            foreach (string m in Maps)
                foreach (ulong s in new ulong[] { 1, 2 })
                    jobs.Add((o, m, s, AiDifficulty.Normal, PlayedOut.Contains((o, m, s)) ? Long : Fifteen));
        foreach (AiDifficulty diff in new[] { AiDifficulty.Easy, AiDifficulty.Hard })
            foreach (string o in Opponents) jobs.Add((o, "vathar_crossing", 1, diff, Fifteen));
        var rows = new Row[jobs.Count];
        var errors = new ConcurrentQueue<string>();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        Parallel.For(0, jobs.Count, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) }, i =>
        {
            var j = jobs[i];
            try { rows[i] = Play(d, j.O, j.M, j.S, j.D, j.Until); }
            catch (Exception e) { errors.Enqueue($"{j.O} {j.M} {j.S} {j.D}: {e}"); }
        });
        output.WriteLine($"D44: {jobs.Count} matches in {clock.Elapsed.TotalSeconds:0} s; Shadow standard on seat 0, the opponent's standard on seat 1.");
        output.WriteLine("| Opp. | Map | Seed | Diff. | Age II | 1st wave (army pop) | Waves by 15:00 | Units 10:00 | Army 10:00 | Units 15:00 | Army 15:00 | Most Hounds alive (counted) | Wraith-binding | Summon casts (Wraiths) | Gold / wood short (s) | Starved (s) | Longest idle (ticks) | Result |");
        output.WriteLine("| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |");
        foreach (Row r in rows.Where(r => r != null))
            output.WriteLine($"| {r.Opponent} | {r.Map} | {r.Seed} | {r.Difficulty} | {Clock(r.AgeTwo)} | {Clock(r.FirstWave)} ({r.FirstWavePop}) | {r.Waves15} | {r.Units10} | {r.Army10} | {r.Units15} | {r.Army15} | {r.MaxHounds} ({r.MaxHoundsCounted}) | {Clock(r.Binding)} | {r.Casts} ({r.WraithsMade}) | {r.GoldShort} / {r.WoodShort} | {r.Starved} | {r.LongestIdle} | {r.Result} |");
        Assert.True(errors.IsEmpty, string.Join("\n", errors));
        int limit = d.Units[d.FindUnit("shadow_hound")].MaxAlive;
        Assert.All(rows, r => Assert.True(r.MaxHounds <= limit && r.MaxHoundsCounted <= limit, $"{r.Opponent} {r.Map} {r.Seed}: {r.MaxHounds} Hounds"));
        // Criterion 9: every match still running or properly ended at its last tick.
        Assert.All(rows, r => Assert.True(r.Result != "?", $"{r.Opponent} {r.Map} {r.Seed} {r.Difficulty} stopped at {r.Ticks} without a result"));
    }
}
