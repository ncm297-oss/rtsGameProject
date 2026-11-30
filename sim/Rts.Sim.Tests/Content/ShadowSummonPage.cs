using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Rts.Sim.Tests.Content;

/// <summary>
/// D43: shadow.md's summoned unit and Summon Wraiths read as the files they will become. The Wraith's <c>units.json</c> row is
/// written from the "### Summoned unit" table (the numbers) plus docs/03 "For the data track (M8-6)"'s fields the page leaves
/// to the data track (<c>model</c>, <c>windup</c>, <c>radius</c>); Summon Wraiths' <c>abilities.json</c> entry from the
/// "- **Summon Wraiths:**" bullet under "## Abilities" (its field pairs, <c>requires</c> and its one effect); both take the
/// name and description of "Owner review". Used by <see cref="ShadowRosterCopy"/> (the forged fourth faction) and by
/// <see cref="ShadowSummonPagePinTests"/> (the load-and-compare row).
/// </summary>
internal static class ShadowSummonPage
{
    private const RegexOptions Opts = RegexOptions.CultureInvariant;

    /// <summary>The Wraith's id on the page and in docs/03.</summary>
    public const string WraithId = "shadow_wraith";

    /// <summary>Summon Wraiths' id on the page.</summary>
    public const string SummonId = "summon_wraiths";

    /// <summary>The page's "Summoned unit" heading.</summary>
    public const string SummonedHeading = "### Summoned unit";

    /// <summary>
    /// The first words of the paragraph under "Summoned unit" that writes the Wraith's row field by field ("The row as it will
    /// be written" until D44 shipped it).
    /// </summary>
    public const string RowAsWrittenStart = "The row as shipped";

    /// <summary>The first words of Summon Wraiths' row in the Schema gaps table.</summary>
    public const string GapsSummonStart = "| Summon Wraiths: ";

    /// <summary>docs/03, relative to the repo root.</summary>
    public const string Docs03 = "docs/03-technical-design.md";

    /// <summary>Melee on the pages is the word "melee"; the data writes 0.5 m edge to edge (docs/03 "Data format").</summary>
    public const double Melee = 0.5;

    /// <summary>"`castTime` 1.0", "`kind` `summon`", "`requires` `[...]`": a field and its value as the page writes them.</summary>
    private static readonly Regex FieldPair = new(@"`(?<k>[A-Za-z]+)` (?<v>`[^`]*`|-?\d+(?:\.\d+)?|true|false)(?![\w.])", Opts);

    /// <summary>"one effect `{ ... }`": the effect's JSON as the page writes it.</summary>
    private static readonly Regex OneEffect = new(@"\bone effect `(?<json>\{[^`]*\})`", Opts);

    /// <summary>The header and the Wraith's row of the "Summoned unit" table (backticks stripped); fails when absent.</summary>
    public static (string[] Header, string[] Row) WraithTableRow(string[] lines)
    {
        int h = PageTables.Heading(lines, SummonedHeading, "shadow.md");
        int t = h + 1;
        while (t < lines.Length && !lines[t].StartsWith('|') && !lines[t].StartsWith('#')) t++;
        Assert.True(t < lines.Length && lines[t].StartsWith('|'), "shadow.md \"Summoned unit\" has no table");
        string[] header = PageTables.Cells(lines[t]);
        string[]? row = PageTables.FirstTableRows(lines, t, stripBackticks: true).FirstOrDefault(r => r.Length == header.Length && r[Array.IndexOf(header, "Id")] == WraithId);
        Assert.True(row != null, $"shadow.md \"Summoned unit\" has no `{WraithId}` row of {header.Length} cells");
        return (header, row!);
    }

    /// <summary>One cell of the Wraith's row by column name; fails naming the column when the table lacks it.</summary>
    public static string Cell(string[] header, string[] row, string column)
    {
        int c = Array.IndexOf(header, column);
        Assert.True(c >= 0, $"shadow.md \"Summoned unit\": no '{column}' column");
        return row[c];
    }

    /// <summary>"20 s" -> 20; fails naming the cell when it is not "&lt;n&gt; s".</summary>
    public static double Seconds(string cell)
    {
        Match m = Regex.Match(cell, @"^(\d+(?:\.\d+)?) s$", Opts);
        Assert.True(m.Success, $"'{cell}' is not '<n> s'");
        return double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
    }

    private static double Num(string cell) => double.Parse(cell, CultureInfo.InvariantCulture);

    /// <summary>docs/03's "For the data track (M8-6)" JSON blocks: the Wraith's unit row and Summon Wraiths' entry.</summary>
    public static (JsonObject Unit, JsonObject Ability) Docs03Blocks(string[] docLines)
    {
        int h = Array.FindIndex(docLines, l => l.StartsWith("**For the data track (M8-6).**", StringComparison.Ordinal));
        Assert.True(h >= 0, $"{Docs03} has no '**For the data track (M8-6).**' paragraph");
        JsonObject Block(int from, out int closeAt)
        {
            int open = Array.FindIndex(docLines, from, l => l.Trim() == "```json");
            int close = Array.FindIndex(docLines, open + 1, l => l.Trim() == "```");
            Assert.True(open > from && close > open, $"{Docs03} \"For the data track (M8-6)\" lacks a ```json block");
            closeAt = close;
            return JsonNode.Parse(string.Join("\n", docLines[(open + 1)..close]))!.AsObject();
        }
        JsonObject unit = Block(h, out int end);
        JsonObject ability = Block(end + 1, out _);
        return (unit, ability);
    }

    /// <summary>
    /// The Wraith's <c>units.json</c> row as the roster will write it: the table's numbers, docs/03's <c>model</c>,
    /// <c>windup</c> and <c>radius</c>, the Owner review's words, no training field.
    /// </summary>
    public static JsonObject WraithRow(string[] lines, string[] docLines)
    {
        (string[] header, string[] row) = WraithTableRow(lines);
        string C(string column) => Cell(header, row, column);
        JsonObject block = Docs03Blocks(docLines).Unit;
        (string name, string description) = ShadowStepPagePinTests.OwnerReview(lines, WraithId);
        var attack = new JsonObject
        {
            ["value"] = Num(C("Attack")),
            ["type"] = C("Type").ToLowerInvariant(),
            ["cooldown"] = Num(C("CD")),
            ["range"] = C("Range") == "melee" ? Melee : Num(C("Range")),
            ["windup"] = block["attack"]!["windup"]!.DeepClone(),
        };
        if (C("Targets") != "all") attack["targets"] = C("Targets");
        return new JsonObject
        {
            ["id"] = C("Id"), ["displayName"] = name, ["description"] = description, ["slot"] = "summoned",
            ["model"] = block["model"]!.DeepClone(),
            ["hp"] = Num(C("HP")), ["armor"] = Num(C("Armor")), ["armorClass"] = C("Class").ToLowerInvariant(),
            ["attack"] = attack,
            ["speed"] = Num(C("Speed")), ["sight"] = Num(C("Sight")), ["radius"] = block["radius"]!.DeepClone(),
            ["tags"] = new JsonArray("infantry"),
        };
    }

    /// <summary>
    /// The "The row as shipped" paragraph under "Summoned unit", its lines joined (to the blank line), or null when
    /// the page has none.
    /// </summary>
    public static string? RowAsWrittenText(string[] lines)
    {
        int h = Array.IndexOf(lines, SummonedHeading);
        if (h < 0) return null;
        int s = Array.FindIndex(lines, h, l => l.StartsWith(RowAsWrittenStart, StringComparison.Ordinal));
        if (s < 0) return null;
        string text = lines[s];
        for (int i = s + 1; i < lines.Length && lines[i].Length > 0; i++) text += " " + lines[i].Trim();
        return text;
    }

    /// <summary>
    /// The paragraph's field pairs as a JSON object (BUG-1968): "`hp` 40" a number, "`armorClass` `light`" a string, and
    /// the inline "`attack` `{ ... }`" parsed as JSON; problems name a value that does not parse. The first pair of a key wins.
    /// </summary>
    public static (JsonObject Fields, List<string> Problems) RowAsWrittenFields(string text)
    {
        var fields = new JsonObject();
        var problems = new List<string>();
        foreach (Match m in FieldPair.Matches(text))
        {
            string key = m.Groups["k"].Value, v = m.Groups["v"].Value;
            if (fields.ContainsKey(key)) continue;
            string inner = v.Trim('`');
            try
            {
                fields[key] = v.StartsWith('`')
                    ? (inner.StartsWith('{') || inner.StartsWith('[') ? JsonNode.Parse(inner) : JsonValue.Create(inner))
                    : v is "true" or "false" ? JsonValue.Create(v == "true")
                    : JsonValue.Create(double.Parse(v, CultureInfo.InvariantCulture));
            }
            catch (System.Text.Json.JsonException e) { problems.Add($"`{key}` is not JSON: {e.Message}"); }
        }
        return (fields, problems);
    }

    /// <summary>The "- **Summon Wraiths:**" bullet under "## Abilities", its continuation lines joined; fails when absent.</summary>
    public static string SummonBullet(string[] lines)
    {
        int h = PageTables.Heading(lines, "## Abilities", "shadow.md");
        for (int i = h + 1; i < lines.Length && !lines[i].StartsWith("## ", StringComparison.Ordinal); i++)
        {
            if (!lines[i].StartsWith("- **Summon Wraiths:**", StringComparison.Ordinal)) continue;
            string text = lines[i];
            for (int j = i + 1; j < lines.Length && lines[j].StartsWith("  ", StringComparison.Ordinal); j++) text += " " + lines[j].Trim();
            return text;
        }
        Assert.Fail("shadow.md \"Abilities\" has no '- **Summon Wraiths:**' bullet");
        return "";
    }

    /// <summary>
    /// The bullet's fields as a JSON object: the field pairs before "one effect" (a <c>`[...]`</c> value read as JSON, so
    /// <c>requires</c> is a list), then <c>effects</c> as the one effect, then the pairs after it; problems name what is missing.
    /// </summary>
    public static (JsonObject Fields, List<string> Problems) SummonFields(string[] lines)
    {
        string bullet = SummonBullet(lines);
        var problems = new List<string>();
        var fields = new JsonObject();
        Match effect = OneEffect.Match(bullet);
        string text = effect.Success ? bullet[..effect.Index] + " " + bullet[(effect.Index + effect.Length)..] : bullet;
        // The prose after the field list ("The requirement as built ...") quotes no field pair, so the whole bullet is read.
        foreach (Match m in FieldPair.Matches(text))
        {
            string key = m.Groups["k"].Value, v = m.Groups["v"].Value;
            if (fields.ContainsKey(key)) continue; // "`requires` is read as ..." in the prose names no value
            JsonNode? node = v.StartsWith('`')
                ? (v.Trim('`').StartsWith('[') ? JsonNode.Parse(v.Trim('`')) : JsonValue.Create(v.Trim('`')))
                : v is "true" or "false" ? JsonValue.Create(v == "true")
                : JsonValue.Create(double.Parse(v, CultureInfo.InvariantCulture));
            fields[key] = node;
        }
        if (!effect.Success) problems.Add("no 'one effect `{ ... }`'");
        else
        {
            try { fields["effects"] = new JsonArray(JsonNode.Parse(effect.Groups["json"].Value)); }
            catch (System.Text.Json.JsonException e) { problems.Add($"the effect is not JSON: {e.Message}"); }
        }
        foreach (string key in new[] { "kind", "castTime", "cooldown", "requires" })
            if (!fields.ContainsKey(key)) problems.Add($"no `{key}`");
        return (fields, problems);
    }

    /// <summary>Summon Wraiths as a whole <c>abilities.json</c> entry: the bullet's fields and the Owner review's words, id <see cref="SummonId"/>.</summary>
    public static JsonObject SummonEntry(string[] lines)
    {
        (JsonObject fields, List<string> problems) = SummonFields(lines);
        Assert.True(problems.Count == 0, "shadow.md Summon Wraiths fields: " + string.Join("; ", problems));
        (string name, string description) = ShadowStepPagePinTests.OwnerReview(lines, SummonId);
        var entry = new JsonObject { ["id"] = SummonId, ["displayName"] = name, ["description"] = description };
        foreach ((string key, JsonNode? v) in fields) entry[key] = v!.DeepClone();
        return entry;
    }

    /// <summary>The page's Summon Wraiths row of the "Abilities" table, as cells by column name.</summary>
    public static Func<string, string> AbilitiesRow(string[] lines)
    {
        (string[] header, List<string[]> rows) = PageTables.NamedTable(lines, "Abilities", "shadow.md");
        string[]? row = rows.FirstOrDefault(r => r[0] == "Summon Wraiths");
        Assert.True(row != null, "shadow.md \"Abilities\" has no Summon Wraiths row");
        return column =>
        {
            int c = Array.IndexOf(header, column);
            Assert.True(c >= 0, $"shadow.md \"Abilities\": no '{column}' column");
            return row![c];
        };
    }
}
