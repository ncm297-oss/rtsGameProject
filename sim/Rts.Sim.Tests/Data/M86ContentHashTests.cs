using System.Text.Json.Nodes;
using Rts.Sim.Data;

namespace Rts.Sim.Tests;

/// <summary>
/// M8-6 criterion 8, in the model of <c>MaxAliveLoaderTests.TheHash_*</c>: the shipped data hashes as the golden replay's
/// header says (read from the file, never a literal: rules 49 / 73, so the row follows the data track's hash move), and as a
/// copy whose abilities carry an empty <c>requires</c>; an ability <c>requires</c> moves the hash (and again with another id),
/// and so does a <c>"slot": "summoned"</c> row. Rule 58: rows are looked up by id and replaced, so shipped data that already
/// carries them changes nothing here.
/// </summary>
public class M86ContentHashTests
{
    private static ulong GoldenHeaderHash()
    {
        string golden = File.ReadAllText(Path.Combine(TestDataDir.RepoRoot(), "sim", "Rts.Sim.Tests", "Replays", "cross_map_seed1.replay"));
        const string Key = "data-hash ";
        int at = golden.IndexOf(Key, StringComparison.Ordinal);
        Assert.True(at >= 0, "no data-hash in the golden header");
        return Convert.ToUInt64(golden.Substring(at + Key.Length, 16), 16);
    }

    /// <summary>Sets <c>requires</c> on every Malazan ability to <paramref name="json"/> (null: removed).</summary>
    private static void AllRequires(TestDataDir dir, string? json) => dir.EditJson("factions/malazan/abilities.json", root =>
    {
        foreach (JsonNode? a in root["abilities"]!.AsArray())
        {
            if (json == null) a!.AsObject().Remove("requires");
            else a!["requires"] = JsonNode.Parse(json);
        }
    });

    private static void TelasRequires(TestDataDir dir, string json) => dir.EditJson("factions/malazan/abilities.json", root =>
        root["abilities"]!.AsArray().Single(a => (string)a!["id"]! == "telas_fire")!["requires"] = JsonNode.Parse(json));

    [Fact]
    public void TheHash_IsTheGoldensWithoutTheNewFields_AndMovesWithEach()
    {
        ulong shipped = TestSim.Data.ContentHash();
        Assert.Equal(GoldenHeaderHash(), shipped);
        Assert.Equal(shipped, AiScenes.DataWith(dir => AllRequires(dir, null)).ContentHash());
        Assert.Equal(shipped, AiScenes.DataWith(dir => AllRequires(dir, "[]")).ContentHash()); // an empty list is no requirement

        ulong tech = AiScenes.DataWith(dir => { AllRequires(dir, null); TelasRequires(dir, "[\"moranth_supply\"]"); }).ContentHash();
        ulong common = AiScenes.DataWith(dir => { AllRequires(dir, null); TelasRequires(dir, "[\"age_ii\"]"); }).ContentHash();
        ulong building = AiScenes.DataWith(dir => { AllRequires(dir, null); TelasRequires(dir, "[\"malazan_cadre_tower\"]"); }).ContentHash();

        // A summon of a template unit, then the same with a summoned row it names instead: the row moves the hash.
        ulong templateSummon = AiScenes.DataWith(dir => SummonedSlotScenes.PutAbility(dir, "malazan",
            SummonedSlotScenes.Summon("zz_test_hash_summon", "malazan_heavy_infantry", 2, 5, 0.5, 5))).ContentHash();
        ulong summonedRow = AiScenes.DataWith(dir =>
        {
            SummonedSlotScenes.PutUnit(dir, "malazan", SummonedSlotScenes.WraithRow());
            SummonedSlotScenes.PutAbility(dir, "malazan", SummonedSlotScenes.Summon("zz_test_hash_summon", SummonedSlotScenes.Wraith, 2, 5, 0.5, 5));
        }).ContentHash();

        var all = new List<ulong> { shipped, tech, common, building, templateSummon, summonedRow };
        Assert.Equal(all.Count, all.Distinct().Count());
        // Deterministic: the same copy hashes the same.
        Assert.Equal(tech, AiScenes.DataWith(dir => { AllRequires(dir, null); TelasRequires(dir, "[\"moranth_supply\"]"); }).ContentHash());
    }
}
