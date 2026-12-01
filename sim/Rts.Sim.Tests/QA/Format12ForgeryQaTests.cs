using System.Buffers.Binary;
using Rts.Sim.Combat;
using Rts.Sim.Data;
using Rts.Sim.Entities;
using Rts.Sim.Save;
using Rts.Sim.Tests.Draw;
using Rts.Sim.Tests.Save;
using Xunit.Abstractions;

namespace Rts.Sim.Tests.QA;

/// <summary>
/// QA M6-S18 item D: the format 12 bytes forged. Every bit of the riders' part (<c>RIDR</c>: its tag, both lengths, every
/// queued-gather byte and every swing-end byte) and of a drawn part's stood-seat mask flipped one at a time: the loader either
/// refuses it with a <see cref="SaveError"/> or loads a state it then saves back to exactly the forged bytes and ticks on
/// without throwing; never an exception. Every out-of-range swing end (4 to 255) on a live slot and every value on a free
/// slot refused. Save, load, save byte for byte in a fight, a drawn match and mid-trip, with a tick between.
/// </summary>
public class Format12ForgeryQaTests(ITestOutputHelper output)
{
    private static (int Refused, int Accepted) FlipEveryBit(GameData data, byte[] save, int from, int length, string what, ITestOutputHelper output)
    {
        int refused = 0, accepted = 0;
        var errors = new Dictionary<SaveError, int>();
        for (int at = from; at < from + length; at++)
        for (int bit = 0; bit < 8; bit++)
        {
            byte[] forged = (byte[])save.Clone();
            forged[at] ^= (byte)(1 << bit);
            forged = SaveBytes.Rechecksum(forged);
            SaveError e;
            try
            {
                e = SaveTestRun.TryLoad(data, forged);
            }
            catch (Exception ex)
            {
                throw new Xunit.Sdk.XunitException($"{what}: byte {at - from} bit {bit}: the loader threw {ex.GetType().Name}: {ex.Message}");
            }
            errors[e] = errors.GetValueOrDefault(e) + 1;
            if (e != SaveError.None)
            {
                refused++;
                continue;
            }
            accepted++;
            Simulation loaded = SaveTestRun.Load(data, forged);
            Assert.Equal(forged, SaveTestRun.Save(loaded));
            for (int t = 0; t < 5; t++) loaded.Tick();
        }
        output.WriteLine($"{what}: {length} bytes, {refused} flips refused, {accepted} accepted ({string.Join(", ", errors.Select(kv => $"{kv.Key} {kv.Value}"))})");
        return (refused, accepted);
    }

    /// <summary>Every bit of a mid-trip save's riders' part, one at a time (a queued trip and a swing end set).</summary>
    [Fact]
    public void EveryBitOfTheRidersPart_Flipped_IsRefusedOrLoadsConsistently()
    {
        Simulation sim = Format12SaveBytesTests.TripScene(out EntityHandle worker);
        sim.World.Units.LastSwing[worker.Index] = SwingEnd.Released;
        byte[] save = SaveTestRun.Save(sim);
        int at = Format12SaveBytesTests.RidersAt(save);
        int length = Format12SaveBytesTests.RidersBytes(sim.World.Units.Capacity);
        (int refused, _) = FlipEveryBit(TestSim.Data, save, at, length, "RIDR", output);
        Assert.True(refused > 0);
    }

    /// <summary>Every bit of a drawn match's stood-seat mask (two seats, and three seats in two teams), one at a time.</summary>
    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public void EveryBitOfTheStoodSeats_Flipped_IsRefusedOrLoadsConsistently(int players)
    {
        Simulation sim = players == 2 ? DrawScenes.Spent(DrawScenes.Short) : DrawScenes.Spent(DrawScenes.Short, players: 3, teams: new[] { 1, 1, 2 });
        DrawScenes.RunToEnd(sim, 2 * DrawScenes.ShortTicks);
        Assert.True(sim.World.MatchDrawn);
        byte[] save = SaveTestRun.Save(sim);
        int mask = DrawSaveReplayTests.DrawAt(save) + 9;
        (int refused, int accepted) = FlipEveryBit(DrawScenes.Short, save, mask, 4, $"stood seats ({players} seats)", output);
        // Every seat stood here: a flip past the player count is refused; clearing a seat is refused unless two sides still
        // stand (three seats in two teams: clearing seat 0 or 1 leaves a mask no reader can tell from a true one).
        Assert.True(refused >= 32 - players, $"only {refused} of 32 flips refused");
        output.WriteLine($"accepted flips: {accepted}");
    }

    /// <summary>Every swing end byte value from 4 to 255 on a live slot, and 1 to 255 on a free slot, refused Malformed.</summary>
    [Fact]
    public void EveryOutOfRangeSwingEnd_AndAnyOnAFreeSlot_IsRefused()
    {
        Simulation sim = Format12SaveBytesTests.TripScene(out EntityHandle worker);
        UnitStore u = sim.World.Units;
        int free = -1;
        for (int i = 0; i < u.Capacity && free < 0; i++) if (!u.Alive[i]) free = i;
        Assert.True(free >= 0);
        byte[] save = SaveTestRun.Save(sim);
        int swing = Format12SaveBytesTests.RidersAt(save) + 12 + u.Capacity;
        for (int v = 0; v < 256; v++)
        {
            byte[] live = (byte[])save.Clone();
            live[swing + worker.Index] = (byte)v;
            SaveError e = SaveTestRun.TryLoad(TestSim.Data, SaveBytes.Rechecksum(live));
            Assert.Equal(v <= (int)SwingEnd.Released ? SaveError.None : SaveError.Malformed, e);
            byte[] dead = (byte[])save.Clone();
            dead[swing + free] = (byte)v;
            Assert.Equal(v == 0 ? SaveError.None : SaveError.Malformed, SaveTestRun.TryLoad(TestSim.Data, SaveBytes.Rechecksum(dead)));
        }
        // And the queued-gather byte: 0 / 1 only (1 is this worker's own), every other value refused.
        int bit = Format12SaveBytesTests.RidersAt(save) + 8;
        for (int v = 2; v < 256; v++)
        {
            byte[] f = (byte[])save.Clone();
            f[bit + worker.Index] = (byte)v;
            Assert.Equal(SaveError.Malformed, SaveTestRun.TryLoad(TestSim.Data, SaveBytes.Rechecksum(f)));
        }
    }

    /// <summary>Save, load, save is byte for byte, and again after a tick on both, in a fight (swing ends written), a drawn match and mid-trip.</summary>
    [Fact]
    public void SaveLoadSave_IsByteIdentical_InAFight_ADrawnMatch_AndMidTrip()
    {
        Simulation fight = SwingEndQaTests.Brawl(11, out _);
        for (int t = 0; t < 260; t++) fight.Tick();
        Simulation drawn = DrawScenes.Spent(DrawScenes.Short, players: 3, teams: new[] { 1, 1, 2 });
        DrawScenes.RunToEnd(drawn, 2 * DrawScenes.ShortTicks);
        Simulation trip = Format12SaveBytesTests.TripScene(out _);
        foreach ((string name, Simulation sim, GameData data) in new[] { ("fight", fight, TestSim.Data), ("drawn", drawn, DrawScenes.Short), ("trip", trip, TestSim.Data) })
        {
            byte[] a = SaveTestRun.Save(sim);
            Simulation loaded = SaveTestRun.Load(data, a);
            Assert.Equal(a, SaveTestRun.Save(loaded));
            sim.Tick();
            loaded.Tick();
            Assert.Equal(SaveTestRun.Save(sim), SaveTestRun.Save(loaded));
            SaveTestRun.AssertSameState(sim, loaded, name);
            output.WriteLine($"{name}: {a.Length} bytes, riders part {(Format12SaveBytesTests.RidersAtOrNone(a) > 0 ? "present" : "absent")}");
        }
        Assert.True(Format12SaveBytesTests.RidersAtOrNone(SaveTestRun.Save(fight)) > 0, "the fight wrote no swing end");
    }
}
