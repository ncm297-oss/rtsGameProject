using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Rts.Sim.Data;

namespace Rts.Sim.Tests.Content;

/// <summary>
/// D43: shadow.md's Wraith and Summon Wraiths against the rules as built (M8-6, docs/03 "Implementation (M8-6)" and "For the
/// data track (M8-6)"). The load-and-compare row: the Wraith's <c>units.json</c> row written from the "Summoned unit" table and
/// Summon Wraiths' entry written from its "Abilities" bullet are the shipped file entries field for field (D44; until D44 they
/// were loaded on <see cref="ShadowRosterCopy"/>, a fourth, Shadow-shaped faction), and every number of the page's Wraith row
/// and Summon Wraiths row equals the shipped definition; the page's numbers are also docs/03's. Since D-H12 (BUG-1968) it also reads every place that writes those
/// numbers again: "The row as it will be written" (each field pair and the inline <c>attack</c> block, held to the table row),
/// the Targets cell (against docs/03), "gone after 20 s", the bullet's "20 s is the spawn's lifetime", Summon Wraiths'
/// Schema gaps row and the two Owner review descriptions (held to the loaded definitions). The Summon Wraiths row passes the ability pin's every column on that
/// copy (criterion 4). And no undated section still calls a built rule missing (criterion 1's grep row).
/// </summary>
public class ShadowSummonPagePinTests
{
    private const RegexOptions Opts = RegexOptions.CultureInvariant;

    private static string[] Page() => PageTables.FactionLines("shadow");

    private static string[] Docs03() => PageTables.Lines(ShadowSummonPage.Docs03);

    private static string Scalar(JsonNode? n) => n switch
    {
        null => "(absent)",
        JsonValue v when v.TryGetValue(out double d) => d.ToString("R", CultureInfo.InvariantCulture),
        _ => n.ToJsonString(),
    };

    private static string Text(double v) => Math.Round(v, 4).ToString(CultureInfo.InvariantCulture);

    private static double Seconds(int ticks) => ticks / (double)SimConstants.TicksPerSecond;

    /// <summary>"Spawn: 3 Wraiths": the count the Effect cell states.</summary>
    private static readonly Regex CellCount = new(@"\bSpawn: (?<n>\d+) Wraiths\b", Opts);

    /// <summary>"for 20 s": the lifetime the Effect cell states.</summary>
    private static readonly Regex CellLifetime = new(@"\bfor (?<n>\d+(?:\.\d+)?) s\b", Opts);

    /// <summary>
    /// Every way <paramref name="shadow"/> (shadow.md's lines) disagrees with docs/03's M8-6 blocks (<paramref name="docs03"/>)
    /// or with what its own rows load as on <see cref="ShadowRosterCopy"/>; empty when the page, docs/03 and the loader agree.
    /// Each problem names the field ("Wraith `hp`", "Summon Wraiths Cast", ...).
    /// </summary>
    internal static List<string> Problems(string[] shadow, string[] docs03)
    {
        var problems = new List<string>();
        (JsonObject unitBlock, JsonObject abilityBlock) = ShadowSummonPage.Docs03Blocks(docs03);

        // The page's numbers are docs/03's (the Wraith's row; Summon Wraiths' fields, the tech id aside: docs/03 leaves it to us).
        JsonObject row = ShadowSummonPage.WraithRow(shadow, docs03);
        foreach (string key in new[] { "slot", "hp", "armor", "armorClass", "speed", "sight" })
            if (Scalar(row[key]) != Scalar(unitBlock[key])) problems.Add($"Wraith `{key}`: page {Scalar(row[key])}, docs/03 {Scalar(unitBlock[key])}");
        foreach (string key in new[] { "value", "type", "cooldown", "range" })
            if (Scalar(row["attack"]![key]) != Scalar(unitBlock["attack"]![key]))
                problems.Add($"Wraith `attack.{key}`: page {Scalar(row["attack"]![key])}, docs/03 {Scalar(unitBlock["attack"]![key])}");
        // The Targets cell (BUG-1968): docs/03's block writes no `targets`, so the Wraith strikes "all".
        if (Targets(row["attack"]) != Targets(unitBlock["attack"]))
            problems.Add($"Wraith `attack.targets`: page {Targets(row["attack"])}, docs/03 {Targets(unitBlock["attack"])}");
        problems.AddRange(RowAsWrittenProblems(shadow, row));
        (JsonObject fields, List<string> fieldProblems) = ShadowSummonPage.SummonFields(shadow);
        problems.AddRange(fieldProblems.Select(p => "Summon Wraiths bullet: " + p));
        foreach (string key in new[] { "kind", "castTime", "cooldown", "autocast", "effects" })
            if (Scalar(fields[key]) != Scalar(abilityBlock[key]))
                problems.Add($"Summon Wraiths `{key}`: page {Scalar(fields[key])}, docs/03 {Scalar(abilityBlock[key])}");
        string tech = PageTables.NamedTable(shadow, "Techs", "shadow.md").Rows.Single()[0];
        if (Scalar(fields["requires"]) != new JsonArray(tech).ToJsonString())
            problems.Add($"Summon Wraiths `requires`: page {Scalar(fields["requires"])}, the Techs table's faction upgrade [\"{tech}\"]");
        if (fieldProblems.Count > 0) return problems;

        // D44: the shipped files hold both rows (D43 loaded them from the page into ShadowRosterCopy). The page's rows, as the
        // files would write them, equal the shipped file entries field for field; every number is then held to the loaded data.
        GameData d = TestSim.Data;
        int wi = d.FindUnit(ShadowSummonPage.WraithId), ai = d.FindAbility(ShadowSummonPage.SummonId);
        if (wi < 0 || ai < 0)
        {
            problems.Add($"the shipped data has no {(wi < 0 ? ShadowSummonPage.WraithId : ShadowSummonPage.SummonId)}");
            return problems;
        }
        problems.AddRange(FileProblems("Wraith file", row, ShippedEntry("units.json", "units", ShadowSummonPage.WraithId)));
        problems.AddRange(FileProblems("Summon Wraiths file", ShadowSummonPage.SummonEntry(shadow), ShippedEntry("abilities.json", "abilities", ShadowSummonPage.SummonId)));
        UnitDef w = d.Units[wi];
        AbilityDef a = d.Abilities[ai];
        AbilityEffect spawn = a.Effects.Single();

        // Every number of the page's Wraith row equals the loaded unit.
        (string[] header, string[] cells) = ShadowSummonPage.WraithTableRow(shadow);
        string C(string column) => ShadowSummonPage.Cell(header, cells, column);
        void Same(string field, string page, string loaded)
        {
            if (page != loaded) problems.Add($"{field}: page {page}, loaded {loaded}");
        }
        Same("Wraith HP", C("HP"), w.Hp.ToString(CultureInfo.InvariantCulture));
        Same("Wraith Armor", C("Armor"), w.Armor.ToString(CultureInfo.InvariantCulture));
        Same("Wraith Class", C("Class").ToLowerInvariant(), d.DamageTable.ArmorClassKeys[w.ArmorClass]);
        Same("Wraith Attack", C("Attack"), w.Attack.Value.ToString(CultureInfo.InvariantCulture));
        Same("Wraith Type", C("Type").ToLowerInvariant(), d.DamageTable.DamageTypeKeys[w.Attack.DamageType]);
        Same("Wraith CD", Text(Num(C("CD"))), Text(Seconds(w.Attack.CooldownTicks)));
        Same("Wraith Range", C("Range") == "melee" ? Text(ShadowSummonPage.Melee) : Text(Num(C("Range"))), Text(w.Attack.Range));
        Same("Wraith Targets", C("Targets"), DataLimits.AttackTargetIds[(int)w.Attack.Targets]);
        Same("Wraith Speed", Text(Num(C("Speed"))), Text(w.SpeedPerTick * SimConstants.TicksPerSecond));
        Same("Wraith Sight", Text(Num(C("Sight"))), Text(w.Sight));
        Same("Wraith Lifetime", Text(ShadowSummonPage.Seconds(C("Lifetime"))), Text(Seconds(spawn.LifetimeTicks)));
        Same("Wraith Summoned by", C("Summoned by"), a.DisplayName);
        if (!w.IsSummonedSlot || w.TrainedAt.Length != 0 || w.TrainTicks != 0 || w.HalfPop != 0 || w.CostGold + w.CostWood != 0 || w.MaxAlive != 0)
            problems.Add($"Wraith: loaded as slot {(int)w.Slot}, trainedAt '{w.TrainedAt}', train {w.TrainTicks}, half-pop {w.HalfPop}, cost {w.CostGold}/{w.CostWood}, maxAlive {w.MaxAlive}: not a summoned row");

        // Every number of the page's Summon Wraiths row equals the loaded ability.
        Func<string, string> cell = ShadowSummonPage.AbilitiesRow(shadow);
        Same("Summon Wraiths Cast", Text(ShadowSummonPage.Seconds(cell("Cast"))), Text(Seconds(a.CastTicks)));
        Same("Summon Wraiths Cooldown", Text(ShadowSummonPage.Seconds(cell("Cooldown"))), Text(Seconds(a.CooldownTicks)));
        string effect = cell("Effect");
        Match count = CellCount.Match(effect), life = CellLifetime.Match(effect);
        Same("Summon Wraiths Effect count", count.Success ? count.Groups["n"].Value : "(none)", spawn.Count.ToString(CultureInfo.InvariantCulture));
        Same("Summon Wraiths Effect lifetime", life.Success ? Text(Num(life.Groups["n"].Value)) : "(none)", Text(Seconds(spawn.LifetimeTicks)));
        Same("Summon Wraiths spawns", ShadowSummonPage.WraithId, d.Units[spawn.Unit].Key);
        Same("Summon Wraiths requires", tech, string.Join(", ", a.RequiresTechs.Select(t => d.Techs[t].Key)));

        // The other places that write the summon's numbers again (BUG-1968), each held to the loaded definitions.
        string lifetime = Text(Seconds(spawn.LifetimeTicks)), spawnCount = spawn.Count.ToString(CultureInfo.InvariantCulture);
        Match spawnLife = SpawnLifetime.Match(ShadowSummonPage.SummonBullet(shadow));
        Same("Summon Wraiths bullet lifetime", spawnLife.Success ? Text(Num(spawnLife.Groups["n"].Value)) : "(not read: no '<n> s is the spawn's `lifetime`')", lifetime);
        Match gone = GoneAfter.Match(FreeAndBrief(shadow));
        Same("Free and brief lifetime", gone.Success ? Text(Num(gone.Groups["n"].Value)) : "(not read: no 'gone after <n> s')", lifetime);
        string? gapsLine = shadow.FirstOrDefault(l => l.StartsWith(ShadowSummonPage.GapsSummonStart, StringComparison.Ordinal));
        Match gaps = gapsLine == null ? Match.Empty : GapsRow.Match(gapsLine);
        if (!gaps.Success) problems.Add($"Schema gaps Summon Wraiths row: not read (no '{ShadowSummonPage.GapsSummonStart}<n> units beside the caster for <n> s, <n> s cast, <n> s cooldown |')");
        else
        {
            Same("Schema gaps Summon Wraiths count", gaps.Groups["count"].Value, spawnCount);
            Same("Schema gaps Summon Wraiths lifetime", Text(Num(gaps.Groups["life"].Value)), lifetime);
            Same("Schema gaps Summon Wraiths cast", Text(Num(gaps.Groups["cast"].Value)), Text(Seconds(a.CastTicks)));
            Same("Schema gaps Summon Wraiths cooldown", Text(Num(gaps.Groups["cd"].Value)), Text(Seconds(a.CooldownTicks)));
        }
        foreach (string id in new[] { ShadowSummonPage.SummonId, ShadowSummonPage.WraithId })
        {
            (_, string description) = ShadowStepPagePinTests.OwnerReview(shadow, id);
            foreach (Match n in DescriptionNumber.Matches(description))
            {
                string unit = n.Groups["unit"].Value;
                if (unit.StartsWith(" Wraith", StringComparison.Ordinal)) Same($"Owner review {id} count", n.Groups["n"].Value, spawnCount);
                else if (unit.StartsWith(" second", StringComparison.Ordinal)) Same($"Owner review {id} lifetime", Text(Num(n.Groups["n"].Value)), lifetime);
                else problems.Add($"Owner review {id} unread number '{n.Groups["n"].Value}': neither '<n> Wraiths' (the spawn's count) nor '<n> seconds' (its lifetime)");
            }
        }
        return problems;
    }

    private static string Targets(JsonNode? attack) => attack?["targets"] is JsonNode t ? Scalar(t) : Scalar(JsonValue.Create("all"));

    /// <summary>The shipped Shadow file's entry <paramref name="id"/> of list <paramref name="list"/>, or null.</summary>
    private static JsonObject? ShippedEntry(string file, string list, string id) =>
        JsonNode.Parse(File.ReadAllText(Path.Combine(TestDataDir.Shipped, "factions", "shadow", file)))![list]!.AsArray()
            .FirstOrDefault(n => (string?)n!["id"] == id)?.AsObject();

    /// <summary>
    /// D44: <paramref name="page"/> (an entry as the page writes it) against the shipped file's <paramref name="file"/>, field for
    /// field both ways, nested objects by their JSON (numbers compared as numbers: 1.0 is 1).
    /// </summary>
    private static List<string> FileProblems(string what, JsonObject page, JsonObject? file)
    {
        var problems = new List<string>();
        if (file == null) { problems.Add($"{what}: the shipped file has no entry"); return problems; }
        foreach (string key in page.Select(kv => kv.Key).Union(file.Select(kv => kv.Key)))
        {
            string p = Canon(page[key]), f = Canon(file[key]);
            if (p != f) problems.Add($"{what} `{key}`: page {p}, file {f}");
        }
        return problems;
    }

    /// <summary>A JSON value with every number written as <see cref="Scalar"/> writes it, so "1.0" and "1" agree.</summary>
    private static string Canon(JsonNode? n) => n switch
    {
        null => "(absent)",
        JsonObject o => "{" + string.Join(",", o.OrderBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => kv.Key + ":" + Canon(kv.Value))) + "}",
        JsonArray a => "[" + string.Join(",", a.Select(Canon)) + "]",
        _ => Scalar(n),
    };

    private static double Num(string text) => double.Parse(text, CultureInfo.InvariantCulture);

    /// <summary>"melee is 0.5 m edge to edge" in the "row as it will be written" paragraph.</summary>
    private static readonly Regex MeleeIs = new(@"\bmelee is (?<n>\d+(?:\.\d+)?) m edge to edge\b", Opts);

    /// <summary>"The 20 s lifetime is not on the unit" in the same paragraph.</summary>
    private static readonly Regex LifetimeIs = new(@"\bThe (?<n>\d+(?:\.\d+)?) s lifetime\b", Opts);

    /// <summary>"20 s is the spawn's `lifetime`" in the Summon Wraiths bullet.</summary>
    private static readonly Regex SpawnLifetime = new(@"\b(?<n>\d+(?:\.\d+)?) s is the spawn's `lifetime`", Opts);

    /// <summary>"gone after 20 s" in the "Free and brief" bullet.</summary>
    private static readonly Regex GoneAfter = new(@"\bgone after (?<n>\d+(?:\.\d+)?) s\b", Opts);

    /// <summary>Summon Wraiths' Schema gaps row: "3 units beside the caster for 20 s, 1.0 s cast, 50 s cooldown".</summary>
    private static readonly Regex GapsRow = new(
        @"^\| Summon Wraiths: (?<count>\d+) units beside the caster for (?<life>\d+(?:\.\d+)?) s, (?<cast>\d+(?:\.\d+)?) s cast, (?<cd>\d+(?:\.\d+)?) s cooldown \|", Opts);

    /// <summary>A number in an Owner review description, with " Wraiths" or " seconds" after it when it has one.</summary>
    private static readonly Regex DescriptionNumber = new(@"(?<![\w.])(?<n>\d+(?:\.\d+)?)(?!\w|\.\d)(?<unit> Wraiths?\b| seconds?\b)?", Opts);

    /// <summary>The "- **Free and brief:**" bullet under "Summoned unit", its continuation lines joined; empty when absent.</summary>
    private static string FreeAndBrief(string[] lines)
    {
        int b = Array.FindIndex(lines, l => l.StartsWith("- **Free and brief:**", StringComparison.Ordinal));
        if (b < 0) return "";
        string text = lines[b];
        for (int j = b + 1; j < lines.Length && lines[j].StartsWith("  ", StringComparison.Ordinal); j++) text += " " + lines[j].Trim();
        return text;
    }

    /// <summary>
    /// BUG-1968: the "row as it will be written" paragraph against the row the table and docs/03 give (<paramref name="row"/>,
    /// from <see cref="ShadowSummonPage.WraithRow"/>): each of its field pairs and each field of its inline <c>attack</c>
    /// block, its "melee is 0.5 m" against the data format's melee, and its "20 s lifetime" against the table's Lifetime.
    /// </summary>
    private static List<string> RowAsWrittenProblems(string[] shadow, JsonObject row)
    {
        var problems = new List<string>();
        string? text = ShadowSummonPage.RowAsWrittenText(shadow);
        if (text == null)
        {
            problems.Add($"Wraith as written: no '{ShadowSummonPage.RowAsWrittenStart}' paragraph under \"Summoned unit\"");
            return problems;
        }
        (JsonObject fields, List<string> parse) = ShadowSummonPage.RowAsWrittenFields(text);
        problems.AddRange(parse.Select(p => "Wraith as written " + p));
        var keys = new List<string> { "id", "slot", "hp", "armor", "armorClass", "attack", "speed", "sight", "radius" };
        foreach ((string key, _) in fields)
            if (!keys.Contains(key)) keys.Add(key);
        foreach (string key in keys)
        {
            if (key != "attack")
            {
                if (Scalar(fields[key]) != Scalar(row[key])) problems.Add($"Wraith as written `{key}`: paragraph {Scalar(fields[key])}, the table row {Scalar(row[key])}");
                continue;
            }
            if (fields["attack"] is not JsonObject attack)
            {
                problems.Add($"Wraith as written `attack`: paragraph {Scalar(fields["attack"])}, not a `{{ ... }}` block");
                continue;
            }
            JsonObject rowAttack = row["attack"]!.AsObject();
            var attackKeys = new List<string> { "value", "type", "cooldown", "range", "windup", "targets" };
            foreach ((string k, _) in attack)
                if (!attackKeys.Contains(k)) attackKeys.Add(k);
            foreach (string k in attackKeys)
            {
                string page = k == "targets" ? Targets(attack) : Scalar(attack[k]);
                string table = k == "targets" ? Targets(rowAttack) : Scalar(rowAttack[k]);
                if (page != table) problems.Add($"Wraith as written `attack.{k}`: paragraph {page}, the table row {table}");
            }
        }
        Match melee = MeleeIs.Match(text);
        if (!melee.Success) problems.Add("Wraith as written melee: not read (no 'melee is <n> m edge to edge')");
        else if (Text(Num(melee.Groups["n"].Value)) != Text(ShadowSummonPage.Melee))
            problems.Add($"Wraith as written melee: paragraph {melee.Groups["n"].Value} m, the data format's melee {Text(ShadowSummonPage.Melee)} m");
        Match life = LifetimeIs.Match(text);
        (string[] header, string[] cells) = ShadowSummonPage.WraithTableRow(shadow);
        string tableLife = Text(ShadowSummonPage.Seconds(ShadowSummonPage.Cell(header, cells, "Lifetime")));
        if (!life.Success) problems.Add("Wraith as written lifetime: not read (no 'The <n> s lifetime')");
        else if (Text(Num(life.Groups["n"].Value)) != tableLife)
            problems.Add($"Wraith as written lifetime: paragraph {life.Groups["n"].Value} s, the table's Lifetime {tableLife} s");
        return problems;
    }

    /// <summary>
    /// Criterion 2: the Wraith's and Summon Wraiths' rows as the page writes them are the shipped file entries (D44; D43 loaded
    /// them into a copy), and every number equals the loaded definition and docs/03.
    /// </summary>
    [Fact]
    public void TheWraithAndSummonWraiths_LoadAsThePageWritesThem_EveryNumberEqual()
    {
        List<string> problems = Problems(Page(), Docs03());
        Assert.True(problems.Count == 0, "shadow.md Wraith / Summon Wraiths:\n" + string.Join("\n", problems));
        // Not vacuous: the shipped rows are the ones the brief lists.
        GameData d = TestSim.Data;
        UnitDef w = d.Units[d.FindUnit(ShadowSummonPage.WraithId)];
        AbilityDef a = d.Abilities[d.FindAbility(ShadowSummonPage.SummonId)];
        int s = SimConstants.TicksPerSecond;
        Assert.Equal((40, 0, "light", 8, "magic", 30, 0.5f, 12f), (w.Hp, w.Armor, d.DamageTable.ArmorClassKeys[w.ArmorClass], w.Attack.Value,
            d.DamageTable.DamageTypeKeys[w.Attack.DamageType], w.Attack.CooldownTicks, w.Attack.Range, w.Sight));
        Assert.Equal(4.5f, w.SpeedPerTick * s, 4);
        Assert.Equal((3, 20 * s, s, 50 * s), (a.Effects[0].Count, a.Effects[0].LifetimeTicks, a.CastTicks, a.CooldownTicks));
    }

    /// <summary>Shadow.md with <paramref name="column"/> of the Wraith's "Summoned unit" row set to <paramref name="value"/>.</summary>
    private static string[] WithWraithCell(string column, string value)
    {
        string[] lines = Page();
        int h = Array.IndexOf(lines, ShadowSummonPage.SummonedHeading);
        int t = Array.FindIndex(lines, h, l => l.StartsWith('|'));
        int col = Array.IndexOf(PageTables.Cells(lines[t]), column);
        int i = Array.FindIndex(lines, t, l => l.StartsWith("| Wraith |", StringComparison.Ordinal));
        Assert.True(col >= 0 && i > t, $"no '{column}' column or no Wraith row");
        string[] cells = PageTables.Cells(lines[i]);
        cells[col] = value;
        lines[i] = "| " + string.Join(" | ", cells) + " |";
        return lines;
    }

    /// <summary>Shadow.md with <paramref name="column"/> of the "Abilities" Summon Wraiths row set to <paramref name="value"/>.</summary>
    private static string[] WithAbilitiesCell(string column, string value)
    {
        string[] lines = Page();
        int h = Array.IndexOf(lines, "## Abilities");
        int t = Array.FindIndex(lines, h, l => l.StartsWith('|'));
        int col = Array.IndexOf(PageTables.Cells(lines[t]), column);
        int i = Array.FindIndex(lines, t, l => l.StartsWith("| Summon Wraiths |", StringComparison.Ordinal));
        Assert.True(col >= 0 && i > t, $"no '{column}' column or no Summon Wraiths row");
        string[] cells = PageTables.Cells(lines[i]);
        cells[col] = value;
        lines[i] = "| " + string.Join(" | ", cells) + " |";
        return lines;
    }

    /// <summary>Shadow.md with <paramref name="find"/> replaced on the one line of the Summon Wraiths bullet that holds it.</summary>
    private static string[] WithBulletText(string find, string replace)
    {
        string[] lines = Page();
        int b = Array.FindIndex(lines, l => l.StartsWith("- **Summon Wraiths:**", StringComparison.Ordinal));
        int end = b + 1;
        while (end < lines.Length && lines[end].StartsWith("  ", StringComparison.Ordinal)) end++;
        int[] hits = Enumerable.Range(b, end - b).Where(i => lines[i].Contains(find, StringComparison.Ordinal)).ToArray();
        Assert.True(hits.Length == 1, $"the Summon Wraiths bullet has '{find}' on {hits.Length} lines, expected 1");
        lines[hits[0]] = lines[hits[0]].Replace(find, replace, StringComparison.Ordinal);
        return lines;
    }

    /// <summary>
    /// Criterion 2: the row is live. Each number the brief lists, changed once on a copy of the page, is named (the row's
    /// field, or a load error when the change makes the row unloadable): the Wraith's hp 40, armor 0, light, attack 8 magic,
    /// cooldown 1.5, melee, speed 4.5, sight 12, lifetime 20 s; Summon Wraiths' count 3, cast 1.0 s, cooldown 50 s, each in
    /// every place the page writes it.
    /// </summary>
    [Theory]
    [InlineData("wraith", "HP", "45", "Wraith `hp`")]
    [InlineData("wraith", "Armor", "1", "Wraith `armor`")]
    [InlineData("wraith", "Class", "Heavy", "Wraith `armorClass`")]
    [InlineData("wraith", "Attack", "9", "Wraith `attack.value`")]
    [InlineData("wraith", "Type", "Melee", "Wraith `attack.type`")]
    [InlineData("wraith", "CD", "2.0", "Wraith `attack.cooldown`")]
    [InlineData("wraith", "Range", "1", "Wraith `attack.range`")]
    [InlineData("wraith", "Speed", "5.0", "Wraith `speed`")]
    [InlineData("wraith", "Sight", "14", "Wraith `sight`")]
    [InlineData("wraith", "Lifetime", "25 s", "Wraith Lifetime")]
    [InlineData("wraith", "Targets", "ground", "Wraith `attack.targets`")]
    [InlineData("row", "Effect", "Spawn: 4 Wraiths beside the caster for 20 s, own units; needs Wraith-binding. No effect on buildings", "Summon Wraiths Effect count")]
    [InlineData("row", "Effect", "Spawn: 3 Wraiths beside the caster for 25 s, own units; needs Wraith-binding. No effect on buildings", "Summon Wraiths Effect lifetime")]
    [InlineData("row", "Cast", "1.5 s", "Summon Wraiths Cast")]
    [InlineData("row", "Cooldown", "55 s", "Summon Wraiths Cooldown")]
    [InlineData("bullet", "\"count\": 3", "\"count\": 4", "Summon Wraiths `effects`")]
    [InlineData("bullet", "\"lifetime\": 20", "\"lifetime\": 25", "Summon Wraiths `effects`")]
    [InlineData("bullet", "`castTime` 1.0", "`castTime` 1.5", "Summon Wraiths `castTime`")]
    [InlineData("bullet", "`cooldown` 50", "`cooldown` 55", "Summon Wraiths `cooldown`")]
    [InlineData("bullet", "20 s is the spawn's", "25 s is the spawn's", "Summon Wraiths bullet lifetime")]
    public void ANumberChangedOnThePage_IsNamed(string where, string what, string value, string named)
    {
        Assert.Empty(Problems(Page(), Docs03()));
        string[] edited = where switch
        {
            "wraith" => WithWraithCell(what, value),
            "row" => WithAbilitiesCell(what, value),
            _ => WithBulletText(what, value),
        };
        List<string> problems = Problems(edited, Docs03());
        Assert.True(problems.Any(p => p.StartsWith(named, StringComparison.Ordinal)), $"expected a problem '{named} ...', got:\n{string.Join("\n", problems)}");
    }

    /// <summary>
    /// The lines of one place on the page that writes the Wraith's or Summon Wraiths' numbers again (BUG-1968): "paragraph"
    /// is "The row as it will be written" under "Summoned unit" (to its blank line); "free" the "Free and brief" bullet;
    /// "gaps" the Schema gaps row of Summon Wraiths; "review-summon" and "review-wraith" the two Owner review rows.
    /// </summary>
    private static (int From, int To) Region(string[] lines, string region)
    {
        int Start(Func<string, bool> first)
        {
            int i = Array.FindIndex(lines, l => first(l));
            Assert.True(i >= 0, $"shadow.md has no '{region}' place");
            return i;
        }
        switch (region)
        {
            case "paragraph":
            {
                int h = Array.IndexOf(lines, ShadowSummonPage.SummonedHeading);
                int s = Array.FindIndex(lines, h, l => l.StartsWith(ShadowSummonPage.RowAsWrittenStart, StringComparison.Ordinal));
                Assert.True(h >= 0 && s > h, $"shadow.md \"Summoned unit\" has no '{ShadowSummonPage.RowAsWrittenStart}' paragraph");
                int e = s;
                while (e + 1 < lines.Length && lines[e + 1].Length > 0) e++;
                return (s, e);
            }
            case "free":
            {
                int s = Start(l => l.StartsWith("- **Free and brief:**", StringComparison.Ordinal));
                int e = s;
                while (e + 1 < lines.Length && lines[e + 1].StartsWith("  ", StringComparison.Ordinal)) e++;
                return (s, e);
            }
            case "gaps": { int s = Start(l => l.StartsWith(ShadowSummonPage.GapsSummonStart, StringComparison.Ordinal)); return (s, s); }
            case "review-summon": { int s = Start(l => l.StartsWith($"| `abilities.json` | `{ShadowSummonPage.SummonId}` |", StringComparison.Ordinal)); return (s, s); }
            default: { int s = Start(l => l.StartsWith($"| `units.json` | `{ShadowSummonPage.WraithId}` |", StringComparison.Ordinal)); return (s, s); }
        }
    }

    /// <summary>Shadow.md with <paramref name="find"/> replaced on the one line of <paramref name="region"/> that holds it.</summary>
    private static string[] WithRegionText(string region, string find, string replace)
    {
        string[] lines = Page();
        (int from, int to) = Region(lines, region);
        int[] hits = Enumerable.Range(from, to - from + 1).Where(i => lines[i].Contains(find, StringComparison.Ordinal)).ToArray();
        Assert.True(hits.Length == 1, $"'{region}' has '{find}' on {hits.Length} lines, expected 1");
        Assert.True(lines[hits[0]].Split(find).Length == 2, $"'{region}' has '{find}' more than once on its line");
        lines[hits[0]] = lines[hits[0]].Replace(find, replace, StringComparison.Ordinal);
        return lines;
    }

    /// <summary>
    /// BUG-1968: every number the page writes a second time about the Wraith and Summon Wraiths, changed once on a copy of
    /// the page, is named: each field of "The row as it will be written" (held to the table row and docs/03), its "melee is
    /// 0.5 m" and its "20 s lifetime"; "gone after 20 s"; the Schema gaps row's count, lifetime, cast and cooldown; the
    /// Owner review descriptions' count and seconds (held to the loaded definitions).
    /// </summary>
    [Theory]
    [InlineData("paragraph", "`id` `shadow_wraith`", "`id` `shadow_wraith_two`", "Wraith as written `id`")]
    [InlineData("paragraph", "`slot` `summoned`", "`slot` `line`", "Wraith as written `slot`")]
    [InlineData("paragraph", "`hp` 40", "`hp` 45", "Wraith as written `hp`")]
    [InlineData("paragraph", "0, `armorClass`", "1, `armorClass`", "Wraith as written `armor`")]
    [InlineData("paragraph", "`armorClass` `light`", "`armorClass` `heavy`", "Wraith as written `armorClass`")]
    [InlineData("paragraph", "\"value\": 8", "\"value\": 9", "Wraith as written `attack.value`")]
    [InlineData("paragraph", "\"type\": \"magic\"", "\"type\": \"melee\"", "Wraith as written `attack.type`")]
    [InlineData("paragraph", "\"cooldown\": 1.5", "\"cooldown\": 2.0", "Wraith as written `attack.cooldown`")]
    [InlineData("paragraph", "\"range\": 0.5", "\"range\": 1", "Wraith as written `attack.range`")]
    [InlineData("paragraph", "\"windup\": 0.3", "\"windup\": 0.4", "Wraith as written `attack.windup`")]
    [InlineData("paragraph", "\"windup\": 0.3 }", "\"windup\": 0.3, \"targets\": \"ground\" }", "Wraith as written `attack.targets`")]
    [InlineData("paragraph", "`speed` 4.5", "`speed` 5.0", "Wraith as written `speed`")]
    [InlineData("paragraph", "`sight` 12", "`sight` 14", "Wraith as written `sight`")]
    [InlineData("paragraph", "`radius` 0.4", "`radius` 0.5", "Wraith as written `radius`")]
    [InlineData("paragraph", "melee is", "melee is not", "Wraith as written melee")]
    [InlineData("paragraph", "0.5 m edge to edge", "0.6 m edge to edge", "Wraith as written melee")]
    [InlineData("paragraph", "The 20 s lifetime", "The 25 s lifetime", "Wraith as written lifetime")]
    [InlineData("free", "gone after 20 s", "gone after 25 s", "Free and brief lifetime")]
    [InlineData("gaps", "3 units", "4 units", "Schema gaps Summon Wraiths count")]
    [InlineData("gaps", "for 20 s", "for 25 s", "Schema gaps Summon Wraiths lifetime")]
    [InlineData("gaps", "1.0 s cast", "1.5 s cast", "Schema gaps Summon Wraiths cast")]
    [InlineData("gaps", "50 s cooldown", "55 s cooldown", "Schema gaps Summon Wraiths cooldown")]
    [InlineData("review-summon", "Summons 3 Wraiths", "Summons 4 Wraiths", "Owner review summon_wraiths count")]
    [InlineData("review-summon", "for 20 seconds", "for 25 seconds", "Owner review summon_wraiths lifetime")]
    [InlineData("review-summon", "They fight", "The 2 of them fight", "Owner review summon_wraiths unread")]
    [InlineData("review-wraith", "for 20 seconds", "for 25 seconds", "Owner review shadow_wraith lifetime")]
    public void ANumberWrittenAgainOnThePage_IsNamed(string region, string find, string replace, string named)
    {
        Assert.Empty(Problems(Page(), Docs03()));
        List<string> problems = Problems(WithRegionText(region, find, replace), Docs03());
        Assert.True(problems.Any(p => p.StartsWith(named, StringComparison.Ordinal)), $"expected a problem '{named} ...', got:\n{string.Join("\n", problems)}");
    }

    /// <summary>
    /// Criterion 4: on the shipped files (D44; D43 ran it on <see cref="ShadowRosterCopy"/>), which carry Summon Wraiths and
    /// Shadow-step on the K'risnan Sorcerer, shadow.md's own "Abilities" table passes <see cref="AbilityContentTests.Compare"/>
    /// in every column, the Effect cell's wording rules included ("Spawn", "own units", "No effect on buildings"), with no
    /// pending allowance.
    /// </summary>
    [Fact]
    public void TheAbilitiesTable_PassesTheAbilityPin_OnTheShippedFiles_EveryColumn()
    {
        Assert.Empty(AbilityContentTests.PendingAbilities);
        GameData d = TestSim.Data;
        AbilityContentTests.Result r = AbilityContentTests.Compare(d, d.Abilities, ShadowRosterCopy.Faction, Page());
        Assert.True(r.Problems.Count == 0, string.Join("\n", r.Problems));
        Assert.Empty(r.Reports);
        // Not vacuous: both rows were compared (a dropped row is a problem), and the wording rules read the Effect cell.
        Assert.Equal(2, d.Abilities.Count(a => a.Faction == d.FindFaction(ShadowRosterCopy.Faction)));
        string[] lines = WithAbilitiesCell("Effect", "Spawn: 3 Wraiths beside the caster for 20 s; needs Wraith-binding");
        string[] named = AbilityContentTests.Compare(d, d.Abilities, ShadowRosterCopy.Faction, lines).Problems
            .Where(p => p.Contains("'Summon Wraiths' Effect", StringComparison.Ordinal)).ToArray();
        Assert.Contains(named, p => p.Contains("'Summon Wraiths' Effect affects", StringComparison.Ordinal));
        Assert.Contains(named, p => p.Contains("'Summon Wraiths' Effect buildings", StringComparison.Ordinal));
    }

    // ---------- criterion 1: no undated sentence still calls a built rule missing ----------

    /// <summary>The four wordings that called a built rule missing (D43 criterion 1).</summary>
    internal static readonly Regex StillMissing = new(@"has no row yet|never cast|Decided, not built|knows? no teleport", Opts | RegexOptions.IgnoreCase);

    /// <summary>A "## " heading with a date in it: a dated record ("Questions for the Producer (D41, 2026-11-28)").</summary>
    private static readonly Regex Dated = new(@"\d{4}-\d{2}-\d{2}", Opts);

    /// <summary>Every line outside a dated "## " section that holds one of <see cref="StillMissing"/>' wordings, as "line N: '...'".</summary>
    internal static List<string> UndatedMissing(string[] lines)
    {
        var bad = new List<string>();
        bool dated = false;
        for (int i = 0; i < lines.Length; i++)
        {
            if (lines[i].StartsWith("## ", StringComparison.Ordinal)) dated = Dated.IsMatch(lines[i]);
            if (dated) continue;
            Match m = StillMissing.Match(lines[i]);
            if (m.Success) bad.Add($"line {i + 1}: '{m.Value}' in {lines[i]}");
        }
        return bad;
    }

    [Fact]
    public void NoUndatedSentence_StillSaysABuiltRuleIsMissing()
    {
        List<string> bad = UndatedMissing(Page());
        Assert.True(bad.Count == 0, "shadow.md:\n" + string.Join("\n", bad));
    }

    /// <summary>The grep is live: each wording put back into an undated section is named; the dated D41 record that quotes one is skipped.</summary>
    [Theory]
    [InlineData("has no row yet")]
    [InlineData("never cast")]
    [InlineData("Decided, not built")]
    [InlineData("know no teleport")]
    public void TheGrep_NamesEachWording_OutsideTheDatedRecords(string wording)
    {
        string[] lines = Page();
        int dated = Array.FindIndex(lines, l => l.StartsWith("## Questions for the Producer (D41, 2026-11-28)", StringComparison.Ordinal));
        Assert.True(dated >= 0 && lines.Skip(dated).Any(l => l.Contains("know no teleport", StringComparison.Ordinal)), "the D41 record no longer quotes 'know no teleport'");
        int abilities = Array.IndexOf(lines, "## Abilities");
        lines[abilities + 1] = $"The Wraith {wording}.";
        Assert.Contains(UndatedMissing(lines), p => p.StartsWith($"line {abilities + 2}:", StringComparison.Ordinal));
    }
}
