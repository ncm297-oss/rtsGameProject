using System.Buffers.Binary;
using System.Collections.Immutable;
using System.Numerics;
using Rts.Sim.Data;
using Rts.Sim.Save;
using Rts.Sim.Tests.Save;

namespace Rts.Sim.Tests;

/// <summary>
/// M8-5 criterion 11 (the kept differential row; <c>StillStealthSaveBytesTests</c> is the model): M8-5 adds no save part and
/// moves no save format (still <see cref="SaveFormat.CurrentVersion"/> 11), so a save made on data that carries a teleport
/// ability nobody fields is byte for byte the save made on the shipped data, once the header's data hash is put back. Checked
/// on a 300-tick brawl and on a computer-player match (Malazan v Whirlwind, Normal, 3,000 ticks: the computer player's
/// ability pass runs over its casters every think, the M8-5 guard among it). The teleport is the Teblor's (the last faction
/// in the order, so no other ability's id moves) and listed on the Teblor Shaman, which neither scene fields. In session the
/// shipped-data saves of both scenes were also compared with the base 6db9701e's: SHA-256 equal (docs/03 "Implementation (M8-5)").
/// M6-S18 (roster-ready): "the shipped save" is the save on the data before the roster (<see cref="PreRosterData"/>), and the
/// teleport is added to that data, so the row holds whether or not the shipped data carries the Shadow roster's teleport.
/// The format is 12 since M6-S18 (its own fields); M8-5 still adds no part.
/// </summary>
public class TeleportSaveBytesTests
{
    private static readonly Lazy<GameData> s_with = new(() => PreRosterData.DataWith(dir =>
    {
        dir.EditJson("factions/teblor/abilities.json", root => root["abilities"]!.AsArray().Add(TeleportScenes.Ability(TeleportScenes.Teblor, 12, 4, 1.0, 40)));
        TeleportScenes.Append(dir, "teblor", "teblor_shaman", TeleportScenes.Teblor);
    }));

    /// <summary>The 300-tick brawl of <c>StillStealthSaveBytesTests</c> (12 a side, a Laborer aside), saved after its last tick.</summary>
    internal static byte[] BrawlSave(GameData data)
    {
        var sim = new Simulation(new SimConfig(5, 2, 96, 800) { Data = data }, LocalMovementTests.Flat(48));
        CombatScenes.Place(sim, 0, data.FindUnit("malazan_laborer"), CombatScenes.At(sim, 11, 10));
        CombatScenes.FlatBrawl(sim, 12, new Vector2(24f, 24f), 12f);
        for (int t = 0; t < 300; t++) sim.Tick();
        return SaveTestRun.Save(sim);
    }

    /// <summary>Malazan (Normal, computer) against Whirlwind (Normal, computer) on the generated map of seed 7, 3,000 ticks, saved.</summary>
    internal static byte[] AiMatchSave(GameData data)
    {
        var seats = ImmutableArray.Create(
            new PlayerSeat(data.FindFaction("malazan"), SeatController.Ai, AiDifficulty.Normal),
            new PlayerSeat(data.FindFaction("whirlwind"), SeatController.Ai, AiDifficulty.Normal));
        var sim = new Simulation(new SimConfig(7, 2, 400, 1024) { Data = data, Seats = seats });
        for (int t = 0; t < 3000; t++) sim.Tick();
        return SaveTestRun.Save(sim);
    }

    /// <summary><paramref name="bytes"/> with the header's data hash set to <paramref name="dataHash"/> and the checksum fixed.</summary>
    private static byte[] WithDataHash(byte[] bytes, ulong dataHash)
    {
        byte[] copy = (byte[])bytes.Clone();
        BinaryPrimitives.WriteUInt64LittleEndian(copy.AsSpan(SaveBytes.HeaderOffsets(copy).DataHash), dataHash);
        return SaveBytes.Rechecksum(copy);
    }

    private static void AssertOnlyTheDataHashDiffers(byte[] shipped, byte[] with)
    {
        GameData d = PreRosterData.Data, w = s_with.Value;
        Assert.NotEqual(d.ContentHash(), w.ContentHash());
        Assert.Equal(d.Abilities.Length + 1, w.Abilities.Length);
        for (int a = 0; a < d.Abilities.Length; a++) Assert.Equal(d.Abilities[a].Key, w.Abilities[a].Key); // no shipped id moved
        Assert.Equal(d.ContentHash(), BinaryPrimitives.ReadUInt64LittleEndian(shipped.AsSpan(SaveBytes.HeaderOffsets(shipped).DataHash)));
        Assert.Equal(w.ContentHash(), BinaryPrimitives.ReadUInt64LittleEndian(with.AsSpan(SaveBytes.HeaderOffsets(with).DataHash)));
        Assert.Equal(shipped.Length, with.Length);
        Assert.Equal(shipped, WithDataHash(with, d.ContentHash()));
    }

    /// <summary>M8-5 took no format step (11 was M6-S14's); M6-S18 took the one to 12 for its own fields (was: <c>TheSaveFormat_IsStill11</c>).</summary>
    [Fact]
    public void TheSaveFormat_Is12_M85AddedNoStep()
    {
        Assert.Equal(12, SaveFormat.CurrentVersion);
    }

    [Fact]
    public void ABrawlSave_OnDataWithAnUnfieldedTeleport_IsTheShippedSave()
    {
        AssertOnlyTheDataHashDiffers(BrawlSave(PreRosterData.Data), BrawlSave(s_with.Value));
    }

    [Fact]
    public void AComputerPlayerMatchSave_OnDataWithAnUnfieldedTeleport_IsTheShippedSave()
    {
        AssertOnlyTheDataHashDiffers(AiMatchSave(PreRosterData.Data), AiMatchSave(s_with.Value));
    }
}
