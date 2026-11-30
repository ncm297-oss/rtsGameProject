using Rts.Sim.Data;
using Rts.Sim.Save;

namespace Rts.Sim.Tests.Content;

/// <summary>
/// D44 criterion 6: the shipped Shadow under the computer player is deterministic on one machine. A Shadow AI seat against a
/// Malazan one (Normal, Vathar Crossing, seed 1), run twice to 12,000 ticks, gives the same state hash every 1,000 ticks; a
/// save taken at 6,000 and loaded plays on to the same hash at every later checkpoint as the run that was never saved. No
/// hash or save digest is written down (rule 73): the runs are compared with each other.
/// </summary>
public class ShadowShippedDeterminismTests
{
    private const int End = 12_000, Every = 1_000, SaveAt = 6_000;

    internal static Simulation Match(GameData d, string opponent, ulong seed, string map, AiDifficulty difficulty = AiDifficulty.Normal)
    {
        PlayerSeat[] seats =
        {
            new(d.FindFaction("shadow"), SeatController.Ai, difficulty),
            new(d.FindFaction(opponent), SeatController.Ai, difficulty),
        };
        int size = d.Maps[d.FindMap(map)].Size;
        return AiScenes.Generated(seats, seed, false, out _, data: d,
            configure: c => c with { MapId = map, Map = c.Map with { Width = size, Height = size } });
    }

    [Fact]
    public void AShadowAiAgainstAMalazanAi_TwoRunsAndASavedOne_HashTheSameEvery1000Ticks()
    {
        GameData d = TestSim.Data;
        Simulation a = Match(d, "malazan", 1, "vathar_crossing"), b = Match(d, "malazan", 1, "vathar_crossing");
        Assert.Equal(d.FindFaction("shadow"), a.World.FactionOf(0));
        Assert.Equal("standard", a.AiOf(0)!.Opening.Id);
        Simulation? c = null;
        int checkpoints = 0;
        while (a.TickNumber < End)
        {
            a.Tick();
            b.Tick();
            c?.Tick();
            if (a.TickNumber % Every != 0) continue;
            ulong hash = a.StateHash();
            Assert.True(hash == b.StateHash(), $"tick {a.TickNumber}: the twin runs differ");
            if (c != null) Assert.True(hash == c.StateHash(), $"tick {a.TickNumber}: the run loaded from the {SaveAt} save differs");
            checkpoints++;
            if (a.TickNumber != SaveAt) continue;
            using var stream = new MemoryStream();
            Assert.True(a.TrySave(stream, out SaveError saved), $"save at {SaveAt}: {saved}");
            stream.Position = 0;
            Assert.True(Simulation.TryLoad(d, stream, out c, out SaveError loaded), $"load of the {SaveAt} save: {loaded}");
            Assert.Equal(SaveAt, c!.TickNumber);
            Assert.True(hash == c.StateHash(), "the loaded save does not hash as the run it was taken from");
        }
        Assert.Equal(End / Every, checkpoints);

        // Not vacuous: the Shadow seat played (its army stands, or it fought), and both AIs sent commands.
        World w = a.World;
        int shadowUnits = 0;
        for (int i = 0; i < w.Units.Capacity; i++) if (w.Units.Alive[i] && w.Units.Owner[i] == 0) shadowUnits++;
        Assert.True(shadowUnits > 5 || w.IsDefeated(0) || a.AiOf(0)!.Board.WavesStarted > 0, $"the Shadow seat has {shadowUnits} units and never waved");
        Assert.True(a.AiOf(0)!.CommandsSent > 100 && a.AiOf(1)!.CommandsSent > 100);
    }
}
