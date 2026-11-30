using System.Text.Json.Nodes;
using Rts.Sim.Data;

namespace Rts.Sim.Tests.Content;

/// <summary>
/// D44: the shipped files as they were before the Shadow landed: <c>factions/shadow/</c> removed and <c>"shadow"</c> taken out of
/// <c>common/factions.json</c>'s order. For the content rows that rebuild an older tree's data from today's shipped files (a
/// hash-history row: D32's, D33's, D34's, D38's data), as <see cref="Draw.DrawScenes.TakeOutDraw"/> takes the draw block back out
/// (rule 58: a row that rebuilds the past must not carry the present's new faction). Rule 90: the data track's helper this
/// session; the sim track's is <c>PreRosterData</c>.
/// </summary>
internal static class ShadowShippedOff
{
    /// <summary>Takes the Shadow out of the data copy in <paramref name="dir"/> (nothing when it has none).</summary>
    internal static void Remove(TestDataDir dir)
    {
        string folder = dir.FullPath("factions/shadow");
        if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        dir.EditJson("common/factions.json", root =>
        {
            JsonArray order = root["order"]!.AsArray();
            for (int i = order.Count - 1; i >= 0; i--)
                if ((string?)order[i] == "shadow") order.RemoveAt(i);
        });
    }

    /// <summary>The shipped data without the Shadow: D42's data, the tree before D44 (cached).</summary>
    internal static GameData Data => s_data.Value;

    private static readonly Lazy<GameData> s_data = new(() => AiScenes.DataWith(Remove));

    /// <summary>
    /// <see cref="Draw.DrawScenes.TeblorOpeningBeforeDraw"/> on the shipped files without the Shadow: a pre-M6-S13 Teblor
    /// fixture's data (the draw block out, the worker floor at 1, <paramref name="opening"/> as the Teblor's first opening).
    /// </summary>
    internal static GameData TeblorOpeningBeforeDraw(JsonObject opening) => Draw.DrawScenes.DataWith(null, dir =>
    {
        Remove(dir);
        Draw.DrawScenes.BeforeWorkerFloor(dir);
        dir.EditJson("factions/teblor/ai.json", root => root["openings"]![0] = JsonNode.Parse(opening.ToJsonString()));
    });
}
