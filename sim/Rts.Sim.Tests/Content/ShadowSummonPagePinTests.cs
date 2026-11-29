using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Rts.Sim.Data;

namespace Rts.Sim.Tests.Content;

/// <summary>
/// D43: shadow.md's Wraith and Summon Wraiths against the rules as built (M8-6, docs/03 "Implementation (M8-6)" and "For the
/// data track (M8-6)"). The load-and-compare row: the Wraith's <c>units.json</c> row written from the "Summoned unit" table and
/// Summon Wraiths' entry written from its "Abilities" bullet load through the real loader on <see cref="ShadowShapedCopy"/>
/// (a fourth, Shadow-shaped faction), and every number of the page's Wraith row and Summon Wraiths row equals the loaded
/// definition; the page's numbers are also docs/03's. The Summon Wraiths row passes the ability pin's every column on that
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
    /// or with what its own rows load as on <see cref="ShadowShapedCopy"/>; empty when the page, docs/03 and the loader agree.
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
        (JsonObject fields, List<string> fieldProblems) = ShadowSummonPage.SummonFields(shadow);
        problems.AddRange(fieldProblems.Select(p => "Summon Wraiths bullet: " + p));
        foreach (string key in new[] { "kind", "castTime", "cooldown", "autocast", "effects" })
            if (Scalar(fields[key]) != Scalar(abilityBlock[key]))
                problems.Add($"Summon Wraiths `{key}`: page {Scalar(fields[key])}, docs/03 {Scalar(abilityBlock[key])}");
        string tech = PageTables.NamedTable(shadow, "Techs", "shadow.md").Rows.Single()[0];
        if (Scalar(fields["requires"]) != new JsonArray(tech).ToJsonString())
            problems.Add($"Summon Wraiths `requires`: page {Scalar(fields["requires"])}, the Techs table's faction upgrade [\"{tech}\"]");
        if (fieldProblems.Count > 0) return problems;

        // The copy written from the page loads.
        DataLoadResult r = ShadowShapedCopy.Load(shadow, null, out _);
        if (!r.Ok)
        {
            problems.AddRange(r.Errors.Select(e => "load: " + e));
            return problems;
        }
        GameData d = r.Data!;
        UnitDef w = d.Units[d.FindUnit(ShadowSummonPage.WraithId)];
        AbilityDef a = d.Abilities[d.FindAbility(ShadowSummonPage.SummonId)];
        AbilityEffect spawn = a.Effects.Single();

        // Every number of the page's Wraith row equals the loaded unit.
        (string[] header, string[] cells) = ShadowSummonPage.WraithTableRow(shadow);
        string C(string column) => ShadowSummonPage.Cell(header, cells, column);
        void Same(string field, string page, string loaded)
        {
            if (page != loaded) problems.Add($"{field}: page {page}, loaded {loaded}");
        }
        double Num(string cell) => double.Parse(cell, CultureInfo.InvariantCulture);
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
        return problems;
    }

    /// <summary>Criterion 2: on the page as written the Wraith's and Summon Wraiths' rows load, and every number equals the loaded definition and docs/03.</summary>
    [Fact]
    public void TheWraithAndSummonWraiths_LoadAsThePageWritesThem_EveryNumberEqual()
    {
        List<string> problems = Problems(Page(), Docs03());
        Assert.True(problems.Count == 0, "shadow.md Wraith / Summon Wraiths:\n" + string.Join("\n", problems));
        // Not vacuous: the loaded rows are the ones the brief lists.
        GameData d = ShadowShapedCopy.Data();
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
    [InlineData("row", "Effect", "Spawn: 4 Wraiths beside the caster for 20 s, own units; needs Wraith-binding. No effect on buildings", "Summon Wraiths Effect count")]
    [InlineData("row", "Effect", "Spawn: 3 Wraiths beside the caster for 25 s, own units; needs Wraith-binding. No effect on buildings", "Summon Wraiths Effect lifetime")]
    [InlineData("row", "Cast", "1.5 s", "Summon Wraiths Cast")]
    [InlineData("row", "Cooldown", "55 s", "Summon Wraiths Cooldown")]
    [InlineData("bullet", "\"count\": 3", "\"count\": 4", "Summon Wraiths `effects`")]
    [InlineData("bullet", "\"lifetime\": 20", "\"lifetime\": 25", "Summon Wraiths `effects`")]
    [InlineData("bullet", "`castTime` 1.0", "`castTime` 1.5", "Summon Wraiths `castTime`")]
    [InlineData("bullet", "`cooldown` 50", "`cooldown` 55", "Summon Wraiths `cooldown`")]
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
    /// Criterion 4: on the copy that carries Summon Wraiths (and Shadow-step) on the K'risnan Sorcerer, shadow.md's own
    /// "Abilities" table passes <see cref="AbilityContentTests.Compare"/> in every column, the Effect cell's wording rules
    /// included ("Spawn", "own units", "No effect on buildings"), with no pending allowance.
    /// </summary>
    [Fact]
    public void TheAbilitiesTable_PassesTheAbilityPin_OnTheCopy_EveryColumn()
    {
        Assert.Empty(AbilityContentTests.PendingAbilities);
        GameData d = ShadowShapedCopy.Data();
        AbilityContentTests.Result r = AbilityContentTests.Compare(d, d.Abilities, ShadowShapedCopy.Faction, Page());
        Assert.True(r.Problems.Count == 0, string.Join("\n", r.Problems));
        Assert.Empty(r.Reports);
        // Not vacuous: both rows were compared (a dropped row is a problem), and the wording rules read the Effect cell.
        Assert.Equal(2, d.Abilities.Count(a => a.Faction == d.FindFaction(ShadowShapedCopy.Faction)));
        string[] lines = WithAbilitiesCell("Effect", "Spawn: 3 Wraiths beside the caster for 20 s; needs Wraith-binding");
        string[] named = AbilityContentTests.Compare(d, d.Abilities, ShadowShapedCopy.Faction, lines).Problems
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
