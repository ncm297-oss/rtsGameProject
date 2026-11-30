using System.Buffers.Binary;
using System.Numerics;
using Rts.Sim.Combat;
using Rts.Sim.Commands;
using Rts.Sim.Economy;
using Rts.Sim.Entities;
using Rts.Sim.Save;
using Rts.Sim.Tests.Draw;
using Xunit.Abstractions;
using static Rts.Sim.Tests.GatherMaps;
using static Rts.Sim.Tests.ResourceMaps;

namespace Rts.Sim.Tests.Save;

/// <summary>
/// M6-S18 item D (the format step 11 -> 12; <see cref="Format11SaveBytesTests"/> is the model; docs/03 "Implementation
/// (M6-S18)"): format 12 is format 11 byte for byte but for the unit store's riders' part (<c>RIDR</c>, between the statuses
/// and <c>REGN</c>, written exactly when a slot holds a value: the tag, then <see cref="UnitStore.QueuedGather"/> and
/// <see cref="UnitStore.LastSwing"/>, a byte per slot each behind their length) and, in a drawn match's <c>DRAW</c> part, the
/// seats that stood at the draw (an int32 after the drawn flag). <see cref="WithoutRiders"/> cuts exactly those bytes;
/// <see cref="AsFormat11"/> also writes version 11. A format-11 save is refused <see cref="SaveError.FormatVersionMismatch"/>;
/// each new value is read defensively (criterion 8). No save digest and no data hash is pinned here (rule 73).
/// </summary>
public class Format12SaveBytesTests(ITestOutputHelper output)
{
    /// <summary>The bytes of the riders' part for <paramref name="capacity"/> unit slots: the tag and two length-prefixed byte arrays.</summary>
    internal static int RidersBytes(int capacity) => 4 + 2 * (4 + capacity);

    /// <summary>Offset of the riders' tag (asserted present): the <c>RIDR</c> whose two arrays are the same length and whose part ends at <c>REGN</c>.</summary>
    internal static int RidersAt(byte[] save)
    {
        int at = RidersAtOrNone(save);
        Assert.True(at > 0, "no RIDR part before REGN");
        return at;
    }

    /// <summary>As <see cref="RidersAt"/>, or -1 for a save with no riders' part (no slot held a value).</summary>
    internal static int RidersAtOrNone(byte[] save)
    {
        for (int at = save.AsSpan().IndexOf("RIDR"u8); at >= 0;)
        {
            int n = BinaryPrimitives.ReadInt32LittleEndian(save.AsSpan(at + 4));
            if (n > 0 && at + RidersBytes(n) + 4 <= save.Length && BinaryPrimitives.ReadInt32LittleEndian(save.AsSpan(at + 8 + n)) == n
                && save.AsSpan(at + RidersBytes(n), 4).SequenceEqual("REGN"u8)) return at;
            int next = save.AsSpan(at + 1).IndexOf("RIDR"u8);
            at = next < 0 ? -1 : at + 1 + next;
        }
        return -1;
    }

    /// <summary>
    /// <paramref name="save"/> without the M6-S18 bytes (the riders' part; a drawn match's stood seats), its length fixed, its
    /// version left as written (<see cref="SaveFormat.CurrentVersion"/>, so the format-10 chains of <see cref="PreMapFixtures"/>
    /// run on it) and its checksum recomputed: the layout the format-11 writer laid out.
    /// </summary>
    internal static byte[] WithoutRiders(byte[] save)
    {
        int ridr = RidersAtOrNone(save);
        var cuts = new List<(int At, int Length)>();
        int draw = DrawSaveReplayTests.DrawAt(save);
        if (draw > 0 && save[draw + 8] == 1) cuts.Add((draw + 9, 4)); // the stood seats after a drawn flag
        if (ridr > 0) cuts.Add((ridr, RidersBytes(BinaryPrimitives.ReadInt32LittleEndian(save.AsSpan(ridr + 4)))));
        var image = new List<byte>(save.Length);
        int from = 0;
        foreach ((int at, int length) in cuts)
        {
            image.AddRange(save.AsSpan(from, at - from).ToArray());
            from = at + length;
        }
        image.AddRange(save.AsSpan(from).ToArray());
        byte[] bytes = image.ToArray();
        BinaryPrimitives.WriteInt64LittleEndian(bytes.AsSpan(SaveFormat.LengthOffset), bytes.Length);
        return SaveBytes.Rechecksum(bytes);
    }

    /// <summary><see cref="WithoutRiders"/> with the version set to 11: the bytes the format-11 writer wrote for the same state.</summary>
    internal static byte[] AsFormat11(byte[] save)
    {
        byte[] bytes = WithoutRiders(save);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(SaveFormat.MagicLength), 11);
        return SaveBytes.Rechecksum(bytes);
    }

    /// <summary>Criterion 8: every save is format 12; the version constants all name it; a map save and an AI save too.</summary>
    [Fact]
    public void CurrentVersion_Is12_ForEverySave()
    {
        Assert.Equal(12, SaveFormat.CurrentVersion);
        Assert.Equal(12, SaveFormat.OldestReadVersion);
        Assert.Equal((12, 12, 12), (SaveFormat.HuntMaplessVersion, SaveFormat.MapVersion, SaveFormat.MaplessVersion));
        foreach (bool ai in new[] { false, true })
            Assert.Equal(12, BitConverter.ToInt32(SaveBytes.Small(ai), SaveFormat.MagicLength));
        Assert.Equal(12, BitConverter.ToInt32(SaveTestRun.Save(new Simulation(TestSim.Config(7, 2, 64, 64) with { MapId = "raraku" })), SaveFormat.MagicLength));
        Simulation drawn = DrawScenes.Spent(DrawScenes.Short);
        DrawScenes.RunToEnd(drawn, 2 * DrawScenes.ShortTicks);
        Assert.Equal(12, BitConverter.ToInt32(SaveTestRun.Save(drawn), SaveFormat.MagicLength));
    }

    /// <summary>
    /// Criterion 8: a save of format 11 is refused <see cref="SaveError.FormatVersionMismatch"/>: the format-11 image of a save
    /// made here (<see cref="AsFormat11"/>: the bytes the M6-S17 build wrote for it) and a format-12 save with only its
    /// version set to 11 (rule 73: relabelled, never a stored digest): human, AI, a swing ended and a queued trip, a drawn
    /// match. A save with no new value is the format-11 image but for the version ("zero is free"); a drawn part's image
    /// relabelled back to 12 is refused (the reader takes the next word for the stood seats).
    /// </summary>
    [Fact]
    public void AFormat11Save_IsRefused_FormatVersionMismatch()
    {
        Simulation drawn = DrawScenes.Spent(DrawScenes.Short);
        DrawScenes.RunToEnd(drawn, 2 * DrawScenes.ShortTicks);
        Simulation swung = TripScene(out EntityHandle w0);
        swung.World.Units.LastSwing[w0.Index] = SwingEnd.GivenUp;
        var saves = new List<(string Name, byte[] Bytes, Rts.Sim.Data.GameData Data, bool New)>
        {
            ("human", SaveBytes.Small(false), TestSim.Data, false),
            ("AI", SaveBytes.Small(true), TestSim.Data, false),
            ("a queued trip and a swing end", SaveTestRun.Save(swung), TestSim.Data, true),
            ("drawn", SaveTestRun.Save(drawn), DrawScenes.Short, true),
        };
        foreach ((string name, byte[] save, Rts.Sim.Data.GameData data, bool hasNew) in saves)
        {
            Assert.Equal(SaveError.None, SaveTestRun.TryLoad(data, save));
            byte[] image = AsFormat11(save);
            Assert.Equal(SaveError.FormatVersionMismatch, SaveTestRun.TryLoad(data, image));
            byte[] relabelled = (byte[])save.Clone();
            BinaryPrimitives.WriteInt32LittleEndian(relabelled.AsSpan(SaveFormat.MagicLength), 11);
            Assert.Equal(SaveError.FormatVersionMismatch, SaveTestRun.TryLoad(data, SaveBytes.Rechecksum(relabelled)));
            Assert.Equal(hasNew, image.Length < save.Length);
            if (!hasNew) Assert.Equal(SaveBytes.Rechecksum(relabelled), image); // format 11's bytes but for the number
            output.WriteLine($"{name}: {save.Length} bytes, the format-11 image {image.Length}");
        }
        byte[] back = AsFormat11(saves[3].Bytes);
        BinaryPrimitives.WriteInt32LittleEndian(back.AsSpan(SaveFormat.MagicLength), 12);
        Assert.Equal(SaveError.Malformed, SaveTestRun.TryLoad(DrawScenes.Short, SaveBytes.Rechecksum(back)));
    }

    /// <summary>
    /// The layout: the riders' part sits right after the statuses and right before <c>REGN</c>, holds every slot's bit and
    /// swing end as the store has them, and a drawn match's <c>DRAW</c> part ends with the stood seats; the cut is exactly
    /// those bytes (criterion 8's "format 11 plus").
    /// </summary>
    [Fact]
    public void TheRidersPart_HoldsTheStoresArrays_BeforeRegn_AndADrawnPartEndsWithTheStoodSeats()
    {
        Simulation sim = TripScene(out EntityHandle worker);
        UnitStore u = sim.World.Units;
        Assert.True(u.QueuedGather[worker.Index]);
        u.LastSwing[worker.Index] = SwingEnd.ReleasedNothing; // a test write, so a non-zero byte stands in the array
        byte[] save = SaveTestRun.Save(sim);
        int at = RidersAt(save), n = u.Capacity;
        Assert.Equal(n, BinaryPrimitives.ReadInt32LittleEndian(save.AsSpan(at + 4)));
        for (int i = 0; i < n; i++)
        {
            Assert.Equal(u.QueuedGather[i] ? 1 : 0, save[at + 8 + i]);
            Assert.Equal((byte)u.LastSwing[i], save[at + 12 + n + i]);
        }
        Assert.Equal(save.Length - RidersBytes(n), WithoutRiders(save).Length);

        Simulation drawn = DrawScenes.Spent(DrawScenes.Short);
        DrawScenes.RunToEnd(drawn, 2 * DrawScenes.ShortTicks);
        byte[] d = SaveTestRun.Save(drawn);
        int draw = DrawSaveReplayTests.DrawAt(d);
        Assert.Equal(1, d[draw + 8]);
        Assert.Equal(0b11, BinaryPrimitives.ReadInt32LittleEndian(d.AsSpan(draw + 9)));
        Assert.True(d.AsSpan(draw + 13, 4).SequenceEqual("RNGS"u8), "the stood seats do not end the DRAW part");
        Assert.Equal(-1, RidersAtOrNone(d)); // soldiers that never swung: no riders' part ("zero is free")
        Assert.Equal(d.Length - 4, WithoutRiders(d).Length);
        // A running clock's part has no stood seats.
        Simulation running = DrawScenes.Spent(DrawScenes.Short);
        for (int t = 0; t < 10; t++) running.Tick();
        byte[] r = SaveTestRun.Save(running);
        int rd = DrawSaveReplayTests.DrawAt(r);
        Assert.True(r.AsSpan(rd + 9, 4).SequenceEqual("RNGS"u8));
    }

    /// <summary>Criterion 8: a save with all three set (a queued trip, every swing end, a draw), loaded and saved again, is byte for byte the same.</summary>
    [Fact]
    public void ASaveWithEveryNewValue_LoadedAndSavedAgain_IsByteIdentical()
    {
        Simulation trip = TripScene(out EntityHandle worker);
        trip.World.Units.LastSwing[worker.Index] = SwingEnd.Released;
        byte[] a = SaveTestRun.Save(trip);
        Simulation loaded = SaveTestRun.Load(TestSim.Data, a);
        Assert.True(loaded.World.Units.QueuedGather[worker.Index]);
        Assert.Equal(SwingEnd.Released, loaded.World.Units.LastSwing[worker.Index]);
        Assert.Equal(a, SaveTestRun.Save(loaded));
        Assert.Equal(trip.StateHash(), loaded.StateHash());

        Simulation drawn = DrawScenes.Spent(DrawScenes.Short, players: 3, teams: new[] { 1, 1, 2 });
        DrawScenes.RunToEnd(drawn, 2 * DrawScenes.ShortTicks);
        Assert.True(drawn.World.MatchDrawn);
        byte[] d = SaveTestRun.Save(drawn);
        Simulation dl = SaveTestRun.Load(DrawScenes.Short, d);
        Assert.Equal(d, SaveTestRun.Save(dl));
        for (int p = 0; p < 3; p++) Assert.True(dl.World.StoodAtDraw(p));
    }

    public static TheoryData<string> Forgeries() => new()
    {
        "swing end 4", "queued-gather byte 2", "queued-gather bit off a loop", "queued-gather bit with an empty queue",
        "queued-gather bit on a free slot", "swing end on a free slot", "no RIDR tag", "an empty RIDR part",
        "stood seat at the player count", "stood seat far beyond", "no seat stood", "a stood seat that never built", "stood seats of one side",
    };

    /// <summary>Criterion 8 (D): each forged value is refused <see cref="SaveError.Malformed"/>, never trusted (as the <c>AForgedSave_*</c> rows do for other parts).</summary>
    [Theory]
    [MemberData(nameof(Forgeries))]
    public void AForgedSave_ANewValue_IsRefused(string forgery)
    {
        byte[] bytes;
        Rts.Sim.Data.GameData data = TestSim.Data;
        if (forgery.StartsWith("stood", StringComparison.Ordinal) || forgery.StartsWith("no seat", StringComparison.Ordinal) || forgery.StartsWith("a stood", StringComparison.Ordinal))
        {
            data = DrawScenes.Short;
            Simulation sim = forgery switch
            {
                "a stood seat that never built" => ThreeSeatsOneNeverBuilt(),
                "stood seats of one side" => DrawScenes.Spent(DrawScenes.Short, players: 3, teams: new[] { 1, 1, 2 }),
                _ => DrawScenes.Spent(DrawScenes.Short),
            };
            DrawScenes.RunToEnd(sim, 2 * DrawScenes.ShortTicks);
            Assert.True(sim.World.MatchDrawn);
            bytes = SaveTestRun.Save(sim);
            int mask = DrawSaveReplayTests.DrawAt(bytes) + 9;
            int players = sim.World.Config.PlayerCount;
            int value = forgery switch
            {
                "stood seat at the player count" => BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(mask)) | 1 << players,
                "stood seat far beyond" => 1 << 31,
                "no seat stood" => 0,
                "a stood seat that never built" => 0b111,
                _ => 0b011, // seats 0 and 1, both of team 1
            };
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(mask), value);
        }
        else
        {
            Simulation sim = TripScene(out EntityHandle worker);
            UnitStore u = sim.World.Units;
            CombatScenes.Place(sim, 0, Laborer, At(sim, 4, 20)); // an idle worker, on no loop
            int idle = -1, free = -1;
            for (int i = 0; i < u.Capacity; i++)
            {
                if (u.Alive[i] && i != worker.Index && !EconomySystem.OnLoop(u, i) && idle < 0) idle = i;
                if (!u.Alive[i] && free < 0) free = i;
            }
            Assert.True(idle >= 0 && free >= 0);
            bytes = SaveTestRun.Save(sim);
            int at = RidersAt(bytes), n = u.Capacity;
            int bit = at + 8, swing = at + 12 + n;
            switch (forgery)
            {
                case "swing end 4": bytes[swing + worker.Index] = 4; break;
                case "queued-gather byte 2": bytes[bit + worker.Index] = 2; break;
                case "queued-gather bit off a loop": bytes[bit + idle] = 1; break;
                case "queued-gather bit with an empty queue":
                    // A worker on a plain loop with nothing queued: the bit there is set by no rule.
                    bytes = EmptyQueueOnALoop(out int slot);
                    bytes[RidersAt(bytes) + 8 + slot] = 1;
                    break;
                case "queued-gather bit on a free slot": bytes[bit + free] = 1; break;
                case "swing end on a free slot": bytes[swing + free] = (byte)SwingEnd.GivenUp; break;
                case "no RIDR tag": bytes[at] = (byte)'X'; break;
                case "an empty RIDR part":
                    // The part is written only when a slot holds a value; one holding nothing is forged.
                    for (int i = 0; i < n; i++)
                    {
                        bytes[bit + i] = 0;
                        bytes[swing + i] = 0;
                    }
                    break;
            }
        }
        SaveError e = SaveTestRun.TryLoad(data, SaveBytes.Rechecksum(bytes));
        output.WriteLine($"{forgery}: {e}");
        Assert.Equal(SaveError.Malformed, e);
    }

    /// <summary>Three seats on the short-draw data: seats 0 and 1 a hall and soldiers (as <see cref="DrawScenes.Spent"/>), seat 2 nothing at all.</summary>
    private static Simulation ThreeSeatsOneNeverBuilt()
    {
        Simulation sim = DrawScenes.Empty(DrawScenes.Short, 3);
        for (int p = 0; p < 2; p++)
        {
            (int x, int y) = DrawScenes.Corner(sim, p);
            DrawScenes.Building(sim, p, x, y);
            EntityHandle h = DrawScenes.Unit(sim, p, x, y + 5);
            sim.World.Units.Hold[h.Index] = true;
        }
        DrawScenes.Broke(sim);
        return sim;
    }

    /// <summary>A worker on its one trip (the bit set: "Gather B, then Move" popped behind a loop at A), between ticks.</summary>
    internal static Simulation TripScene(out EntityHandle worker)
    {
        Simulation sim = BuildMaps.NewSim(Flat(48, 24), units: 16, players: 1);
        World w = sim.World;
        EntityHandle a = Spawn(w, Mine, 18, 9, 2500);
        EntityHandle b = Spawn(w, Mine, 28, 9, 2500);
        worker = CombatScenes.Place(sim, 0, Laborer, At(sim, 14, 9));
        Building(sim, 8, 8);
        EntityHandle h = worker;
        sim.Enqueue(Command.Gather(0, h, At(sim, 18, 9)));
        sim.Enqueue(Command.Gather(0, h, At(sim, 28, 9), queued: true));
        sim.Enqueue(Command.Move(0, h, At(sim, 30, 21), queued: true));
        CombatScenes.RunUntil(sim, () => w.Units.QueuedGather[h.Index] && w.Units.State[h.Index] == UnitState.Moving, 3000);
        Assert.True(w.Units.QueuedGather[h.Index], "the trip never started");
        Assert.Equal(b, w.Units.GatherNode[h.Index]);
        _ = a;
        return sim;
    }

    /// <summary>A save of a worker on a plain gather loop with an empty queue (no bit), and its slot.</summary>
    private static byte[] EmptyQueueOnALoop(out int slot)
    {
        Simulation sim = BuildMaps.NewSim(Flat(48, 24), units: 16, players: 1);
        Spawn(sim.World, Mine, 18, 9, 2500);
        EntityHandle worker = CombatScenes.Place(sim, 0, Laborer, At(sim, 14, 9));
        Building(sim, 8, 8);
        sim.Enqueue(Command.Gather(0, worker, At(sim, 18, 9)));
        for (int t = 0; t < 20; t++) sim.Tick();
        Assert.True(EconomySystem.OnLoop(sim.World.Units, worker.Index) && sim.World.Units.QueueCount[worker.Index] == 0);
        slot = worker.Index;
        sim.World.Units.LastSwing[slot] = SwingEnd.Released; // so the save has a riders' part to forge the bit into
        return SaveTestRun.Save(sim);
    }

    /// <summary>
    /// Criterion 7: the swing's end and the seats that stood at a draw are saved, not hashed: written straight into a world,
    /// neither moves the state hash. docs/01 2026-11-30 (b) (2): they change no rule, so (as the match statistics) they are kept
    /// out of the hash, which would otherwise move the end hash of every pinned match with a fight or a draw.
    /// </summary>
    [Fact]
    public void TheSwingEnd_AndTheStoodSeats_AreNotInTheStateHash()
    {
        // docs/01 2026-11-30 (b) (2): saved, not hashed.
        Simulation sim = DrawScenes.Spent(DrawScenes.Short);
        DrawScenes.RunToEnd(sim, 2 * DrawScenes.ShortTicks);
        ulong before = sim.StateHash();
        UnitStore u = sim.World.Units;
        for (int i = 0; i < u.Capacity; i++)
            if (u.Alive[i]) u.LastSwing[i] = (SwingEnd)(1 + i % 3);
        Assert.Equal(before, sim.StateHash());
        Assert.True(sim.World.StoodAtDraw(0) && sim.World.StoodAtDraw(1));
        sim.World.SetStoodAtDrawForTests(0);
        Assert.False(sim.World.StoodAtDraw(0) || sim.World.StoodAtDraw(1));
        Assert.Equal(before, sim.StateHash());
        sim.World.SetStoodAtDrawForTests(0b11);
        Assert.Equal(before, sim.StateHash());
        // And the save does carry the swing ends (so a load gives the view the same answer).
        Simulation loaded = SaveTestRun.Load(DrawScenes.Short, SaveTestRun.Save(sim));
        Assert.Equal(u.LastSwing, loaded.World.Units.LastSwing);
        Assert.True(loaded.World.StoodAtDraw(0) && loaded.World.StoodAtDraw(1));
        Assert.Equal(before, loaded.StateHash());
    }
}
