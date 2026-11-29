using System.Text.Json.Nodes;
using Rts.Sim.Data;

namespace Rts.Sim.Tests.Content;

/// <summary>
/// The three Teblor <c>standard</c> build orders the file ships through M7-9's <c>buildOrders</c> (docs/03 "For the data
/// track (M7-9)"): <c>buildOrder</c> is Normal's, <c>buildOrders.easy</c> and <c>buildOrders.hard</c> the other two, each the
/// <c>buildOrder</c> of its fixture step for step, switches included. The fixtures are the source; this class reads them, it
/// never retypes a step. D42 (BUG-1960 to 1962): the fixtures are <see cref="FixtureSet"/>'s,
/// <c>Fixtures/teblor_standard_d42_{easy,normal,hard}.json</c> (EH12, Nc and HST9H, measured by
/// <see cref="D42TeblorPlanSearchReportTests"/>); from D38 to D42 they were D37's (K9KC10S, M1RS, QRD1:
/// <c>Fixtures/teblor_standard_d37_*.json</c>, kept as records).
/// </summary>
internal static class D38TeblorOrders
{
    /// <summary>The task whose fixtures the file ships (named in every problem).</summary>
    internal const string FixtureSet = "D42";

    /// <summary>The difficulties with an entry in <c>buildOrders</c>, in difficulty order (Normal plays <c>buildOrder</c>).</summary>
    internal static readonly string[] Entries = { "easy", "hard" };

    /// <summary>The three difficulties' keys, in <see cref="AiDifficulty"/> order.</summary>
    internal static readonly string[] Difficulties = { "easy", "normal", "hard" };

    /// <summary>The shipped fixture whose <c>buildOrder</c> difficulty <paramref name="difficulty"/> plays (D42's; was D37's).</summary>
    internal static JsonObject Fixture(string difficulty) =>
        JsonNode.Parse(File.ReadAllText(Path.Combine(TestDataDir.RepoRoot(), "sim", "Rts.Sim.Tests", "Content", "Fixtures", $"teblor_standard_d42_{difficulty}.json")))!.AsObject();

    /// <summary>The list a <paramref name="difficulty"/> seat plays in the opening <paramref name="opening"/> (raw JSON): its <c>buildOrders</c> entry, else <c>buildOrder</c>.</summary>
    internal static JsonArray ListOf(JsonObject opening, string difficulty) =>
        (opening["buildOrders"]?[difficulty] ?? opening["buildOrder"])!.AsArray();

    /// <summary>The <see cref="AiDifficulty"/> of a key ("easy" -> Easy).</summary>
    internal static AiDifficulty Difficulty(string key) => (AiDifficulty)Array.IndexOf(Difficulties, key);

    /// <summary>
    /// Every way the opening <paramref name="shipped"/> (raw JSON) is not the shipped fixtures': <c>buildOrder</c> the Normal
    /// fixture's, <c>buildOrders</c> right after it with exactly the Easy and Hard fixtures' lists, and every other field each
    /// fixture's. Each problem names the list or field and the fixture.
    /// </summary>
    internal static List<string> Problems(JsonObject shipped)
    {
        var problems = new List<string>();
        if (!JsonNode.DeepEquals(shipped["buildOrder"], Fixture("normal")["buildOrder"])) problems.Add($"buildOrder differs from the {FixtureSet} normal fixture");
        JsonObject? lists = shipped["buildOrders"] as JsonObject;
        if (lists == null) problems.Add("no buildOrders field");
        else
        {
            string keys = string.Join(", ", lists.Select(kv => kv.Key));
            if (keys != string.Join(", ", Entries)) problems.Add($"buildOrders holds '{keys}', expected '{string.Join(", ", Entries)}'");
            foreach (string d in Entries)
                if (!JsonNode.DeepEquals(lists[d], Fixture(d)["buildOrder"])) problems.Add($"buildOrders.{d} differs from the {FixtureSet} {d} fixture");
        }
        string[] names = shipped.Select(kv => kv.Key).ToArray();
        int at = Array.IndexOf(names, "buildOrders");
        if (at >= 0 && (at == 0 || names[at - 1] != "buildOrder")) problems.Add("buildOrders is not placed right after buildOrder");
        foreach (string d in Difficulties)
        {
            JsonObject f = Fixture(d);
            foreach (var (field, value) in f)
                if (field != "buildOrder" && !JsonNode.DeepEquals(shipped[field], value)) problems.Add($"{field} differs from the {FixtureSet} {d} fixture's");
            if (shipped.Count != f.Count + 1) problems.Add($"the shipped opening has {shipped.Count} fields, the {FixtureSet} {d} fixture {f.Count} + buildOrders");
        }
        return problems.Distinct().ToList();
    }
}
