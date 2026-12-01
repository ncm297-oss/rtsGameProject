using System.Collections.Concurrent;
using Rts.Sim.Ai;
using Rts.Sim.Data;
using Rts.Sim.Tests.Content;
using Xunit.Abstractions;

namespace Rts.Sim.Tests.QA.Content;

/// <summary>
/// QA for D44 focus (3), a Stress report run by name: (a) three of F's Normal matches re-played with the developer's
/// <see cref="ShadowShippedAiReportTests.Play"/> and printed for comparison with shadow.md's table; (b) the Shadow on Hard
/// against each faction on Vathar Crossing, seed 1, played to its end or 72,000 ticks, with QA's own stillness measure: the
/// longest stretch the Shadow seat sent no command while it was undefeated, held at least a Thrall's gold, and had a finished
/// Edur Longhall (so it could at least train a worker), which also catches a seat that lost every Thrall and stopped.
/// Asserts only what criterion 9 asks (no exception, a result) and that no seat sits still past 3,000 ticks.
/// </summary>
[Trait("Category", "Stress")]
public class D44ShadowAiQaStressTests(ITestOutputHelper output)
{
    private const int Long = 72_000, Fifteen = 900 * SimConstants.TicksPerSecond, Still = 3_000;

    [Fact]
    public void ThreeOfFsMatches_Replayed_ForComparisonWithThePage()
    {
        GameData d = ShadowShippedAiReportTests.StandardOnly();
        var jobs = new (string O, string M, ulong S, AiDifficulty D)[]
        {
            ("teblor", "vathar_crossing", 2, AiDifficulty.Normal),
            ("whirlwind", "raraku", 1, AiDifficulty.Normal),
            ("malazan", "vathar_crossing", 1, AiDifficulty.Easy),
        };
        var rows = new ShadowShippedAiReportTests.Row[jobs.Length];
        Parallel.For(0, jobs.Length, i => rows[i] = ShadowShippedAiReportTests.Play(d, jobs[i].O, jobs[i].M, jobs[i].S, jobs[i].D, Fifteen));
        foreach (var r in rows)
            output.WriteLine($"| {r.Opponent} | {r.Map} | {r.Seed} | {r.Difficulty} | {ShadowShippedAiReportTests.Clock(r.AgeTwo)} | {ShadowShippedAiReportTests.Clock(r.FirstWave)} ({r.FirstWavePop}) | {r.Waves15} | {r.Units10} | {r.Army10} | {r.Units15} | {r.Army15} | {r.MaxHounds} ({r.MaxHoundsCounted}) | {ShadowShippedAiReportTests.Clock(r.Binding)} | {r.Casts} ({r.WraithsMade}) | {r.GoldShort} / {r.WoodShort} | {r.Starved} | {r.LongestIdle} | {r.Result} |");
    }

    private sealed record HardRow(string Opponent, int Ticks, string Result, int LongestStill, int StillFrom, int ThrallsAtEnd, int GoldAtEnd, int WoodAtEnd, int HallsAtEnd, int MaxHounds, int Casts);

    private static HardRow PlayHard(GameData d, string opponent)
    {
        Simulation sim = ShadowShippedDeterminismTests.Match(d, opponent, 1, "vathar_crossing", AiDifficulty.Hard);
        World w = sim.World;
        AiPlayer ai = sim.AiOf(0)!;
        int thrall = d.FindUnit("shadow_thrall"), hall = d.FindBuilding("shadow_longhall"), hound = d.FindUnit("shadow_hound");
        int summon = d.FindAbility("summon_wraiths");
        int last = ai.CommandsSent, since = 0, longest = 0, from = -1, maxHounds = 0, casts = 0;
        while (sim.TickNumber < Long && !sim.MatchOver)
        {
            sim.Tick();
            int now = sim.TickNumber;
            int halls = 0;
            for (int k = 0; k < w.Buildings.Capacity; k++)
                if (w.Buildings.Alive[k] && w.Buildings.Owner[k] == 0 && w.Buildings.TypeId[k] == hall && !w.Buildings.UnderConstruction[k]) halls++;
            bool able = !w.IsDefeated(0) && halls > 0 && w.Gold[0] >= d.Units[thrall].CostGold;
            if (ai.CommandsSent != last || !able) (last, since) = (ai.CommandsSent, now);
            else if (now - since > longest) (longest, from) = (now - since, since);
            int h = 0;
            for (int i = 0; i < w.Units.Capacity; i++) if (w.Units.Alive[i] && w.Units.Owner[i] == 0 && w.Units.TypeId[i] == hound) h++;
            maxHounds = Math.Max(maxHounds, h);
            foreach (Rts.Sim.Abilities.AbilityEvent e in w.AbilityEvents)
                if (e.Owner == 0 && e.Ability == summon && e.Resolved && !e.Dropped) casts++;
        }
        int thralls = 0, hallsEnd = 0;
        for (int i = 0; i < w.Units.Capacity; i++) if (w.Units.Alive[i] && w.Units.Owner[i] == 0 && w.Units.TypeId[i] == thrall) thralls++;
        for (int k = 0; k < w.Buildings.Capacity; k++) if (w.Buildings.Alive[k] && w.Buildings.Owner[k] == 0 && w.Buildings.TypeId[k] == hall) hallsEnd++;
        string result = !sim.MatchOver ? "running at 72,000" : w.MatchDrawn ? $"draw {ShadowShippedAiReportTests.Clock(sim.TickNumber)}"
            : w.IsDefeated(0) ? $"Shadow lost {ShadowShippedAiReportTests.Clock(sim.TickNumber)}" : $"Shadow won {ShadowShippedAiReportTests.Clock(sim.TickNumber)}";
        return new HardRow(opponent, sim.TickNumber, result, longest, from, thralls, w.Gold[0], w.Wood[0], hallsEnd, maxHounds, casts);
    }

    [Fact]
    public void TheShadowOnHard_AgainstEachFaction_ToTheEnd_NeverSitsStill()
    {
        GameData d = ShadowShippedAiReportTests.StandardOnly();
        string[] opponents = { "malazan", "whirlwind", "teblor", "shadow" };
        var rows = new HardRow[opponents.Length];
        var errors = new ConcurrentQueue<string>();
        Parallel.For(0, opponents.Length, i =>
        {
            try { rows[i] = PlayHard(d, opponents[i]); }
            catch (Exception e) { errors.Enqueue($"{opponents[i]}: {e}"); }
        });
        foreach (HardRow r in rows.Where(r => r != null))
            output.WriteLine($"Hard vs {r.Opponent}: {r.Result} (tick {r.Ticks}); longest still {r.LongestStill} ticks from tick {r.StillFrom}; " +
                $"at the end {r.ThrallsAtEnd} Thralls, {r.HallsAtEnd} Longhalls, {r.GoldAtEnd} gold / {r.WoodAtEnd} wood; most Hounds {r.MaxHounds}; summon casts {r.Casts}");
        Assert.True(errors.IsEmpty, string.Join("\n", errors));
        Assert.All(rows, r => Assert.True(r.LongestStill <= Still, $"Hard vs {r.Opponent}: the Shadow seat sent nothing for {r.LongestStill} ticks from tick {r.StillFrom} while it could train"));
    }
}
