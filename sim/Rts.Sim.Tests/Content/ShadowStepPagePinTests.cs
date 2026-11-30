using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Rts.Sim.Abilities;
using Rts.Sim.Data;

namespace Rts.Sim.Tests.Content;

/// <summary>
/// D41: shadow.md's Shadow-step, written ahead of the roster, against the teleport rule as built (M8-5, docs/03
/// "Implementation (M8-5)" and "For the data track (M8-5)"). The page's field list is read from the page, compared field for
/// field with docs/03's block, and loaded through the real loader on a copy of the shipped data (before M8-5 the loader
/// refused the kind); the page's Abilities row and Owner review sentence pass the ability pins on that copy; the G5 row
/// reads "Built" as G1-G4 do; no line still calls the kind refused or planned; the snap's reach is the code's; and the
/// limit-reader paragraph names the two wordings the narrowed reader no longer reads (BUG-1964 item 3).
/// Rule 58: the copy's ability takes its own id (<see cref="CopyId"/>) and is appended to the Cadre Mage's list as the copy
/// has it, so a shipped <c>shadow_step</c> (the roster) never collides; when one ships it is compared with the page too.
/// </summary>
public class ShadowStepPagePinTests
{
    private const RegexOptions Opts = RegexOptions.CultureInvariant;

    /// <summary>The id the page's Shadow-step takes on the copy (never a shipped id).</summary>
    internal const string CopyId = "zz_page_shadow_step";

    /// <summary>The shipped id docs/03 gives the ability.</summary>
    internal const string ShippedId = "shadow_step";

    private const string Docs03 = "docs/03-technical-design.md";

    /// <summary>"`kind` `targetGround`", "`range` 12", "`autocast` false": a field and its value as the page writes them.</summary>
    private static readonly Regex FieldPair = new(@"`(?<k>[A-Za-z]+)` (?<v>`[^`]*`|-?\d+(?:\.\d+)?|true|false)(?![\w.])", Opts);

    /// <summary>"one effect `{ ... }`": the effect's JSON as the page writes it.</summary>
    private static readonly Regex OneEffect = new(@"\bone effect `(?<json>\{[^`]*\})`", Opts);

    // ---------- readers ----------

    /// <summary>The "- **Shadow-step:**" bullet under "## Abilities", its continuation lines joined; fails when absent.</summary>
    internal static string Bullet(string[] lines)
    {
        int h = PageTables.Heading(lines, "## Abilities", "shadow.md");
        for (int i = h + 1; i < lines.Length && !lines[i].StartsWith("## ", StringComparison.Ordinal); i++)
        {
            if (!lines[i].StartsWith("- **Shadow-step:**", StringComparison.Ordinal)) continue;
            string text = lines[i];
            for (int j = i + 1; j < lines.Length && lines[j].StartsWith("  ", StringComparison.Ordinal); j++) text += " " + lines[j].Trim();
            return text;
        }
        Assert.Fail("shadow.md \"Abilities\" has no '- **Shadow-step:**' bullet");
        return "";
    }

    /// <summary>
    /// The page's Shadow-step fields as a JSON object (the field pairs before "one effect", then <c>effects</c> as the one
    /// effect's JSON), or the problems reading them.
    /// </summary>
    internal static (JsonObject Fields, List<string> Problems) PageFields(string[] lines)
    {
        string bullet = Bullet(lines);
        var problems = new List<string>();
        var fields = new JsonObject();
        Match effect = OneEffect.Match(bullet);
        string head = effect.Success ? bullet[..effect.Index] : bullet;
        foreach (Match m in FieldPair.Matches(head))
        {
            string key = m.Groups["k"].Value, v = m.Groups["v"].Value;
            if (fields.ContainsKey(key)) { problems.Add($"field `{key}` written twice"); continue; }
            fields[key] = v.StartsWith('`') ? JsonValue.Create(v.Trim('`'))
                : v is "true" or "false" ? JsonValue.Create(v == "true")
                : JsonValue.Create(double.Parse(v, CultureInfo.InvariantCulture));
        }
        if (!effect.Success) problems.Add("no 'one effect `{ ... }`'");
        else
        {
            try { fields["effects"] = new JsonArray(JsonNode.Parse(effect.Groups["json"].Value)); }
            catch (System.Text.Json.JsonException e) { problems.Add($"the effect is not JSON: {e.Message}"); }
        }
        return (fields, problems);
    }

    /// <summary>docs/03's "For the data track (M8-5)" JSON block (<paramref name="docLines"/>: the doc's lines).</summary>
    internal static JsonObject Docs03Block(string[] docLines)
    {
        int h = Array.FindIndex(docLines, l => l.StartsWith("**For the data track (M8-5).**", StringComparison.Ordinal));
        Assert.True(h >= 0, $"{Docs03} has no '**For the data track (M8-5).**' paragraph");
        int open = Array.FindIndex(docLines, h, l => l.Trim() == "```json");
        int close = Array.FindIndex(docLines, open + 1, l => l.Trim() == "```");
        Assert.True(open > h && close > open, $"{Docs03} \"For the data track (M8-5)\" has no ```json block");
        return JsonNode.Parse(string.Join("\n", docLines[(open + 1)..close]))!.AsObject();
    }

    /// <summary>The Owner review row of <paramref name="id"/>: (name, description); fails when absent.</summary>
    internal static (string Name, string Description) OwnerReview(string[] lines, string id)
    {
        int h = PageTables.HeadingStartingWith(lines, "## Owner review");
        Assert.True(h >= 0, "shadow.md has no '## Owner review' section");
        string[]? row = PageTables.FirstTableRows(lines, h, stripBackticks: true).FirstOrDefault(r => r.Length > 3 && r[1] == id);
        Assert.True(row != null, $"shadow.md Owner review has no `{id}` row");
        return (row![2], row[3]);
    }

    private static string Scalar(JsonNode? n) => n switch
    {
        null => "(absent)",
        JsonValue v when v.TryGetValue(out double d) => d.ToString("R", CultureInfo.InvariantCulture),
        _ => n.ToJsonString(),
    };

    /// <summary>
    /// <paramref name="page"/> against docs/03's <paramref name="block"/>, field for field, both ways (the block's id and the
    /// two player-facing words aside: those are the Owner review's); each difference named.
    /// </summary>
    internal static List<string> FieldDifferences(JsonObject page, JsonObject block)
    {
        var problems = new List<string>();
        string[] words = { "id", "displayName", "description" };
        foreach ((string key, JsonNode? want) in block)
        {
            if (words.Contains(key)) continue;
            if (!page.ContainsKey(key)) { problems.Add($"`{key}`: the page has none, docs/03 {Scalar(want)}"); continue; }
            string got = key == "effects" ? page[key]!.ToJsonString() : Scalar(page[key]);
            string exp = key == "effects" ? want!.ToJsonString() : Scalar(want);
            if (got != exp) problems.Add($"`{key}`: page {got}, docs/03 {exp}");
        }
        foreach ((string key, JsonNode? got) in page)
            if (!block.ContainsKey(key)) problems.Add($"`{key}`: the page writes {Scalar(got)}, docs/03 has no such field");
        return problems;
    }

    /// <summary>The page's Shadow-step as a whole abilities.json entry on the copy: its fields, the Owner review's words, <see cref="CopyId"/>.</summary>
    internal static JsonObject CopyEntry(string[] lines)
    {
        (JsonObject fields, List<string> problems) = PageFields(lines);
        Assert.True(problems.Count == 0, "shadow.md Shadow-step fields: " + string.Join("; ", problems));
        (string name, string description) = OwnerReview(lines, ShippedId);
        var entry = new JsonObject { ["id"] = CopyId, ["displayName"] = name, ["description"] = description };
        foreach ((string key, JsonNode? v) in fields) entry[key] = v!.DeepClone();
        return entry;
    }

    /// <summary>The shipped data with the page's Shadow-step added to the Malazan file and the Cadre Mage's list, loaded by the real loader.</summary>
    internal static DataLoadResult LoadWithPageEntry(string[] lines)
    {
        JsonObject entry = CopyEntry(lines);
        using TestDataDir dir = TestDataDir.CopyOfShipped();
        dir.EditJson("factions/malazan/abilities.json", root => root["abilities"]!.AsArray().Add(entry));
        TeleportScenes.Append(dir, "malazan", "malazan_cadre_mage", CopyId);
        return DataLoader.LoadAll(dir.Path);
    }

    /// <summary>
    /// <paramref name="lines"/> with the one line of the "## Abilities" section holding <paramref name="find"/> edited; fails
    /// unless exactly one does (the Schema gaps rows quote the same fields).
    /// </summary>
    private static string[] Edited(string[] lines, string find, string replace)
    {
        int h = PageTables.Heading(lines, "## Abilities", "shadow.md");
        int end = Array.FindIndex(lines, h + 1, l => l.StartsWith("## ", StringComparison.Ordinal));
        int[] hits = Enumerable.Range(h, end - h).Where(i => lines[i].Contains(find, StringComparison.Ordinal)).ToArray();
        Assert.True(hits.Length == 1, $"shadow.md \"Abilities\" has '{find}' on {hits.Length} lines, expected 1");
        string[] edited = (string[])lines.Clone();
        edited[hits[0]] = lines[hits[0]].Replace(find, replace, StringComparison.Ordinal);
        return edited;
    }

    // ---------- criterion 1: the fields ----------

    /// <summary>The page's field list equals docs/03 "For the data track (M8-5)" field for field, and its words the block's.</summary>
    [Fact]
    public void ThePagesShadowStepFields_AreDocs03s_FieldForField()
    {
        string[] lines = PageTables.FactionLines("shadow");
        JsonObject block = Docs03Block(PageTables.Lines(Docs03));
        (JsonObject fields, List<string> problems) = PageFields(lines);
        problems.AddRange(FieldDifferences(fields, block));
        (string name, string description) = OwnerReview(lines, (string)block["id"]!);
        if (name != (string)block["displayName"]!) problems.Add($"Owner review name '{name}', docs/03 '{block["displayName"]}'");
        if (description != (string)block["description"]!) problems.Add($"Owner review description '{description}', docs/03 '{block["description"]}'");
        Assert.True(problems.Count == 0, "shadow.md Shadow-step against docs/03:\n" + string.Join("\n", problems));
    }

    /// <summary>
    /// The page's fields, with the Owner review's name and description, load through the real loader on a copy of the shipped
    /// data as one teleport ability excepting siege (the excepted slots read as M8-5's own test teleport reads "siege"). A
    /// shipped <c>shadow_step</c>, once the roster lands, must load as the same ability.
    /// </summary>
    [Fact]
    public void ThePagesShadowStepFields_LoadThroughTheRealLoader()
    {
        DataLoadResult r = LoadWithPageEntry(PageTables.FactionLines("shadow"));
        Assert.True(r.Ok, "the page's Shadow-step does not load:\n" + string.Join("\n", r.Errors));
        GameData d = r.Data!;
        AbilityDef a = d.Abilities[d.FindAbility(CopyId)];
        Assert.Equal((AbilityKind.TargetGround, 12f, 4f, SimConstants.TicksPerSecond, 40 * SimConstants.TicksPerSecond, 0, AbilityAffects.OwnUnits),
            (a.Kind, a.Range, a.Radius, a.CastTicks, a.CooldownTicks, a.DurationTicks, a.Affects));
        AbilityEffect e = Assert.Single(a.Effects);
        Assert.Equal(AbilityEffectKind.Teleport, e.Kind);
        Assert.True(TeleportSystem.IsTeleport(a));
        GameData model = TeleportScenes.Data;
        Assert.Equal(model.Abilities[model.FindAbility(TeleportScenes.Step)].Effects[0].ExceptSlots, e.ExceptSlots);
        Assert.Contains(a.Id, d.Units[d.FindUnit("malazan_cadre_mage")].Abilities);

        int shipped = TestSim.Data.FindAbility(ShippedId);
        if (shipped >= 0)
        {
            AbilityDef s = TestSim.Data.Abilities[shipped];
            Assert.Equal((a.DisplayName, a.Description, a.Kind, a.Range, a.Radius, a.CastTicks, a.CooldownTicks, a.DurationTicks, a.Affects),
                (s.DisplayName, s.Description, s.Kind, s.Range, s.Radius, s.CastTicks, s.CooldownTicks, s.DurationTicks, s.Affects));
            Assert.Equal((e.Kind, e.ExceptSlots), (s.Effects.Single().Kind, s.Effects.Single().ExceptSlots));
        }
    }

    /// <summary>
    /// The two reads are live: an edit of the page's field list is either a docs/03 difference naming the field, or a load
    /// error at the field's path, or both.
    /// </summary>
    [Theory]
    [InlineData("`range` 12", "`range` 14", "`range`: page 14, docs/03 12", null)]
    [InlineData("`affects` `own_units`", "`affects` `enemy_units`", "`affects`: page \"enemy_units\", docs/03 \"own_units\"", ".affects")]
    [InlineData("\"exceptSlots\": [\"siege\"]", "\"exceptSlots\": [\"siege\", \"siege\"]", "`effects`: page", ".exceptSlots[1]")]
    [InlineData("`autocast` false, ", "", "`autocast`: the page has none", null)]
    public void AnEditedFieldList_IsNamed(string find, string replace, string difference, string? errorPathTail)
    {
        string[] lines = PageTables.FactionLines("shadow");
        Assert.Empty(FieldDifferences(PageFields(lines).Fields, Docs03Block(PageTables.Lines(Docs03))));
        string[] edited = Edited(lines, find, replace);
        List<string> differences = FieldDifferences(PageFields(edited).Fields, Docs03Block(PageTables.Lines(Docs03)));
        Assert.True(differences.Any(p => p.StartsWith(difference, StringComparison.Ordinal)), $"expected '{difference}', got:\n{string.Join("\n", differences)}");
        DataLoadResult r = LoadWithPageEntry(edited);
        if (errorPathTail == null) Assert.True(r.Ok, string.Join("\n", r.Errors));
        else Assert.True(!r.Ok && r.Errors.Any(x => x.Path.EndsWith(errorPathTail, StringComparison.Ordinal)),
            $"expected an error at ...{errorPathTail}, got:\n{string.Join("\n", r.Errors)}");
    }

    // ---------- criterion 4: the row and the words through the ability pins ----------

    /// <summary>
    /// On the copy (the page's Shadow-step on the Cadre Mage), the page's Abilities row, with the Cadre Mage named, passes
    /// <see cref="AbilityContentTests.Compare"/> (kind, range, radius, cast, cooldown, duration, who, buildings, the effect
    /// kind), and the Owner review description passes <see cref="AbilityContentTests.DescriptionProblems"/> (each number in
    /// its role). So the roster's row lands green.
    /// </summary>
    [Fact]
    public void TheShadowStepRow_AndDescription_PassTheAbilityPins_OnTheCopy()
    {
        string[] shadow = PageTables.FactionLines("shadow");
        DataLoadResult r = LoadWithPageEntry(shadow);
        Assert.True(r.Ok, string.Join("\n", r.Errors));
        GameData d = r.Data!;
        string row = shadow.Single(l => l.StartsWith("| Shadow-step |", StringComparison.Ordinal)).Replace("K'risnan Sorcerer", "Cadre Mage", StringComparison.Ordinal);
        List<string> malazan = PageTables.FactionLines("malazan").ToList();
        int telas = malazan.FindIndex(l => l.StartsWith("| Telas Fire |", StringComparison.Ordinal));
        Assert.True(telas >= 0);
        malazan.Insert(telas + 1, row);
        AbilityContentTests.Result compared = AbilityContentTests.Compare(d, d.Abilities, "malazan", malazan.ToArray());
        string[] mine = compared.Problems.Where(p => p.Contains("'Shadow-step'", StringComparison.Ordinal)).ToArray();
        Assert.True(mine.Length == 0, string.Join("\n", mine));

        AbilityDef a = d.Abilities[d.FindAbility(CopyId)];
        List<string> words = AbilityContentTests.DescriptionProblems(d, new[] { a }, d.Statuses);
        Assert.True(words.Count == 0, string.Join("\n", words));
    }

    // ---------- criterion 2: the G5 row and no "refused" left ----------

    /// <summary>
    /// "**Built (M8-n, yyyy-mm-dd):** the field|trigger is on `main` (docs/03 "Implementation (M8-n)"); shipped by D44
    /// (yyyy-mm-dd) in the Shadow's files.": a built gap's shape since D44 (before: "..., on test data only; no shipped unit
    /// carries it.").
    /// </summary>
    private static readonly Regex BuiltCell = new(
        @"^\*\*Built \(M8-(?<m>\d+), \d{4}-\d{2}-\d{2}\):\*\* the (?:field|trigger|effect) is on `main` \(docs/03 ""Implementation \(M8-\k<m>\)""\); shipped by D44 \(\d{4}-\d{2}-\d{2}\) in the Shadow's files\. Before M8-\k<m>[ ,]",
        Opts);

    /// <summary>
    /// The G5 row reads as G1-G4 do: "Built (M8-5, date)", docs/03's implementation named, test data only, what was so before;
    /// its wanted field cites docs/03 "For the data track (M8-5)" and quotes the page's effect. The mechanic row names the
    /// effect and "(M8-5; gap G5, built)", and the section's header lists the re-read.
    /// </summary>
    [Fact]
    public void TheG5Row_ReadsBuilt_AsG1ToG4Do()
    {
        string[] lines = PageTables.FactionLines("shadow");
        int h = PageTables.Heading(lines, "## Schema gaps (D-R38)", "shadow.md");
        List<List<string>> tables = PageTables.TablesInSection(lines, h);
        Assert.Equal(2, tables.Count);
        string[][] gaps = tables[1].Skip(2).Select(l => PageTables.Cells(l)).ToArray();
        var problems = new List<string>();
        foreach (string gap in new[] { "G1", "G2", "G3", "G4", "G5" })
        {
            string[]? g = gaps.FirstOrDefault(r => r[0] == gap);
            if (g == null) { problems.Add($"no {gap} row"); continue; }
            Match m = BuiltCell.Match(g[2]);
            if (!m.Success) problems.Add($"{gap} 'Why no field holds it' does not read '**Built (M8-n, date):** the field is on `main` (docs/03 \"Implementation (M8-n)\"); shipped by D44 (date) in the Shadow's files. Before M8-n ...': '{g[2]}'");
            else if (gap == "G5" && m.Groups["m"].Value != "5") problems.Add($"G5 is built by M8-{m.Groups["m"].Value}, expected M8-5");
        }
        string[] g5 = gaps.Single(r => r[0] == "G5");
        if (!g5[3].Contains("(docs/03 \"For the data track (M8-5)\")", StringComparison.Ordinal)) problems.Add("G5 field wanted does not cite docs/03 \"For the data track (M8-5)\"");
        string effect = OneEffect.Match(Bullet(lines)).Groups["json"].Value;
        if (effect.Length == 0 || !g5[3].Contains($"`{effect}`", StringComparison.Ordinal)) problems.Add($"G5 field wanted does not quote the Abilities bullet's effect `{effect}`");

        string[] mechanic = tables[0].Skip(2).Select(l => PageTables.Cells(l)).Single(r => r[0].StartsWith("Shadow-step:", StringComparison.Ordinal));
        if (!mechanic[2].Contains("`teleport`", StringComparison.Ordinal) || !mechanic[2].EndsWith("(M8-5; gap G5, built)", StringComparison.Ordinal))
            problems.Add($"the Shadow-step mechanic row's 'Today' does not name `teleport` and end '(M8-5; gap G5, built)': '{mechanic[2]}'");
        string header = string.Join(" ", lines[(h + 1)..(h + 4)]);
        if (!header.Contains("G5 re-read 2026-11-28 by D41: built by M8-5", StringComparison.Ordinal)) problems.Add("the section's header does not list 'G5 re-read 2026-11-28 by D41: built by M8-5'");
        if (!header.Contains("G1-G8 shipped 2026-11-30 by D44", StringComparison.Ordinal)) problems.Add("the section's header does not list 'G1-G8 shipped 2026-11-30 by D44'");
        Assert.True(problems.Count == 0, "shadow.md Schema gaps:\n" + string.Join("\n", problems));
    }

    /// <summary>Present-tense wordings that call the kind refused, planned or unsupported.</summary>
    private static readonly Regex StillRefused = new(
        @"not supported yet|PlannedAbilityEffectKindIds|\bis planned\b|\bis refused\b|\brefuses\b|\bplanned, refused\b",
        Opts | RegexOptions.IgnoreCase);

    /// <summary>No line of the page that speaks of the teleport or Shadow-step still calls it refused, planned or unsupported.</summary>
    [Fact]
    public void NoLine_SaysTheTeleportIsRefusedOrPlanned()
    {
        string[] lines = PageTables.FactionLines("shadow");
        string[] bad = lines.Select((l, i) => (l, i))
            .Where(x => (x.l.Contains("teleport", StringComparison.OrdinalIgnoreCase) || x.l.Contains("Shadow-step", StringComparison.Ordinal)) && StillRefused.IsMatch(x.l))
            .Select(x => $"line {x.i + 1}: '{StillRefused.Match(x.l).Value}' in {x.l}").ToArray();
        Assert.True(bad.Length == 0, "shadow.md:\n" + string.Join("\n", bad));
    }

    // ---------- criterion 3: the plain words ----------

    /// <summary>
    /// The paragraph "Shadow-step as built" under "## Abilities" names the snap's reach as the code has it
    /// (<see cref="TeleportSystem.SearchRings"/> rings of 2 m cells), the computer player's guard until G12's rule (M8-5), and
    /// BUG-1936 as built (D43: M8-6 D, a shot in flight at a carried unit misses), no longer "Decided, not built"; and
    /// BUG-1965's two wording gaps are closed: the others aim at the cast point plus their offset when the caster snaps, and
    /// the blocked spots include the map's border cells and closed pockets (<c>NavGrid.IsPassable</c>).
    /// </summary>
    [Fact]
    public void TheRuleAsBuilt_NamesTheSnapsReach_G12sGuard_AndTheShotsThatMiss()
    {
        string[] lines = PageTables.FactionLines("shadow");
        int h = PageTables.Heading(lines, "## Abilities", "shadow.md");
        int end = Array.FindIndex(lines, h + 1, l => l.StartsWith("## ", StringComparison.Ordinal));
        string section = string.Join(" ", lines[h..end].Select(l => l.Trim())).Replace("**", "");
        int rings = TeleportSystem.SearchRings;
        float metres = rings * Rts.Sim.Map.MapConstants.CellSize;
        var problems = new List<string>();
        foreach (string phrase in new[]
        {
            "Shadow-step as built",
            $"within {rings} rings of cells ({metres.ToString(CultureInfo.InvariantCulture)} m each way)",
            "skips a teleport ability (M8-5's guard in `AbilityManager`) until G12's own cast rule exists",
            "Shots in flight miss (built by M8-6",
            "BUG-1936",
            "keeps its course, lands at the point it was aimed at and strikes nothing",
            "is still hit",
            "the others still aim at the target point plus their offsets, not at where the caster landed",
            "a closed pocket, the map's border cells, off the map",
        })
            if (!section.Contains(phrase, StringComparison.Ordinal)) problems.Add($"no '{phrase}'");
        foreach (string gone in new[] { "Decided, not built", "never casts it" })
            if (section.Contains(gone, StringComparison.Ordinal)) problems.Add($"still '{gone}'");
        Assert.True(problems.Count == 0, "shadow.md \"Abilities\":\n" + string.Join("\n", problems));
    }

    // ---------- criterion 5: BUG-1964 item 3 ----------

    /// <summary>
    /// BUG-1964 item 3: the page's limit-reader paragraph quotes the two wordings the narrowed reader (D40) no longer reads,
    /// and the reader indeed reads no limit in either when the noun is not the unit's own name (it does on the Hound itself,
    /// whose own name "Hounds" is).
    /// </summary>
    [Theory]
    [InlineData("No more than 7 Hounds are alive at once.")]
    [InlineData("At most 7 Hounds living at once.")]
    public void TheLimitParagraph_NamesAWordingTheReaderNoLongerReads(string wording)
    {
        string[] lines = PageTables.FactionLines("shadow");
        int h = PageTables.HeadingStartingWith(lines, "## Owner review");
        Assert.True(h >= 0);
        int table = Array.FindIndex(lines, h, l => l.StartsWith('|'));
        string intro = string.Join(" ", lines[h..table].Select(l => l.Trim()));
        Assert.Contains($"\"{wording}\"", intro, StringComparison.Ordinal);
        Assert.Contains("BUG-1964", intro, StringComparison.Ordinal);
        Assert.Empty(UnitLimitText.Stated(wording));
        Assert.Empty(UnitLimitText.Stated(wording, "War-dog"));
        Assert.Equal(new[] { 7 }, UnitLimitText.Stated(wording, "Hound of Shadow").Select(s => s.Limit));
    }
}
