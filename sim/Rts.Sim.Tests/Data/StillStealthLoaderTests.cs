using System.Text.Json.Nodes;
using Rts.Sim.Data;

namespace Rts.Sim.Tests;

/// <summary>
/// M8-2 criteria 1 and 2: <c>units.json</c> <c>stillStealth</c> loads (status, delay in ticks), JSON <c>null</c> reads as
/// absent, and the field enters <see cref="GameData.ContentHash"/> only when a file carries it: the shipped data's hash is
/// unchanged, a block moves it, and each field moves it again. The refusals are
/// <c>DataValidationTests.BrokenUnitStillStealth_YieldsExactlyOneError</c>.
/// M6-S18 (roster-ready, docs/01 2026-11-30 (b) (3)): every copy here is the pre-roster data (<see cref="PreRosterData"/>), so
/// "one unit only", "absent" and "the hash without the field" hold before and after the Shadow roster lands.
/// </summary>
public class StillStealthLoaderTests
{
    private static GameData With(string json, string faction = "malazan", string unit = "malazan_crossbowman") =>
        PreRosterData.DataWith(dir => dir.SetUnitField(faction, unit, "stillStealth", json));

    [Fact]
    public void TheField_Loads_StatusAndDelay_OnOneUnitOnly()
    {
        GameData d = With(StillScenes.Block(3));
        UnitDef bow = d.Units[d.FindUnit("malazan_crossbowman")];
        Assert.True(bow.HasStillStealth);
        Assert.Equal(d.FindStatus("stealthed"), bow.StillStealthStatus);
        Assert.Equal(60, bow.StillStealthDelayTicks);
        Assert.True(d.AnyStillStealth());
        foreach (UnitDef u in d.Units)
            if (u.Key != "malazan_crossbowman") Assert.Equal((-1, 0, false), (u.StillStealthStatus, u.StillStealthDelayTicks, u.HasStillStealth));

        Assert.Equal(100, With(StillScenes.Block(5)).Units[d.FindUnit("malazan_crossbowman")].StillStealthDelayTicks);
        Assert.Equal(1, With(StillScenes.Block(0.05)).Units[d.FindUnit("malazan_crossbowman")].StillStealthDelayTicks); // one tick, the shortest
        Assert.Equal(1200, With(StillScenes.Block(DataLimits.MaxForestStealthDelay)).Units[d.FindUnit("malazan_crossbowman")].StillStealthDelayTicks);
        // Generic: a unit of a faction without forestStealth, any slot.
        GameData w = With(StillScenes.Block(3), "whirlwind", "whirlwind_battering_ram");
        Assert.Equal(60, w.Units[w.FindUnit("whirlwind_battering_ram")].StillStealthDelayTicks);
    }

    [Fact]
    public void Null_ReadsAsAbsent()
    {
        GameData d = With("null");
        Assert.False(d.AnyStillStealth());
        Assert.Equal(PreRosterData.Data.ContentHash(), d.ContentHash());
    }

    [Fact]
    public void TheShippedData_HasNoField()
    {
        // M6-S18: said of the data before the roster; on the shipped data the field is only ever on a later faction's unit.
        Assert.False(PreRosterData.Data.AnyStillStealth());
        Assert.All(PreRosterData.Data.Units, u => Assert.Equal(-1, u.StillStealthStatus));
        Assert.All(TestSim.Data.Units, u => Assert.True(u.StillStealthStatus == -1 || u.Faction >= PreRosterData.Count, u.Key));
    }

    /// <summary>Absent: the hash is the shipped one; present: it moves, and each field (and the unit carrying it) moves it again.</summary>
    [Fact]
    public void TheHash_IsUnchangedWithoutTheField_MovesWithIt_AndWithEachField()
    {
        ulong shipped = TestSim.Data.ContentHash();
        // Criterion 2: the shipped data hashes as the golden's header says. Not a literal of its own (BUG-1580): the header is
        // the one pin of the shipped hash, which a data task moving the hash re-pins (with FactionOrderTests'
        // TheShippedContentHash_IsTheGoldenHeaders); M8-2 left it as it was, so the field's absence did not move the hash.
        string golden = File.ReadAllText(Path.Combine(TestDataDir.RepoRoot(), "sim", "Rts.Sim.Tests", "Replays", "cross_map_seed1.replay"));
        Assert.Contains("data-hash " + shipped.ToString("X16"), golden);
        Assert.Equal(shipped, AiScenes.DataWith(_ => { }).ContentHash());
        // M6-S18: from here "shipped" is the pre-roster data's hash (the shipped data's own until the roster lands).
        shipped = PreRosterData.Data.ContentHash();
        Assert.Equal(shipped, PreRosterData.DataWith(_ => { }).ContentHash());
        ulong block = With(StillScenes.Block(3)).ContentHash();
        Assert.NotEqual(shipped, block);
        var hashes = new List<ulong>
        {
            shipped, block,
            With(StillScenes.Block(5)).ContentHash(), // delay
            With(StillScenes.Block(3), "whirlwind", "whirlwind_desert_archer").ContentHash(), // on another unit
        };
        JsonObject row = new() { ["id"] = "zz_test_shade", ["displayName"] = "Test", ["description"] = "Test only.", ["kind"] = "stealthed" };
        GameData Shade(string status) => PreRosterData.DataWith(dir =>
        {
            dir.EditJson("common/statuses.json", r => r["statuses"]!.AsArray().Add(JsonNode.Parse(row.ToJsonString())));
            dir.SetUnitField("malazan", "malazan_crossbowman", "stillStealth", StillScenes.Block(3, status));
        });
        hashes.Add(Shade("stealthed").ContentHash());
        hashes.Add(Shade("zz_test_shade").ContentHash()); // status
        Assert.Equal(hashes.Count, hashes.Distinct().Count());
        Assert.Equal(block, With(StillScenes.Block(3)).ContentHash());
    }
}
