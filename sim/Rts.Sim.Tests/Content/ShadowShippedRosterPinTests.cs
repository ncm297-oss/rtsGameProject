using Rts.Sim.Data;

namespace Rts.Sim.Tests.Content;

/// <summary>
/// D44, as D28 did for the Teblor (<see cref="TeblorRosterPinTests"/>): the Shadow roster as shipped, pinned to shadow.md where
/// no shared pin reads it. (1) The page's "Owner review (D44, shipped)" words table is every player-facing name and description
/// the Shadow files carry, character for character, both ways (each row is a file entry, and each Shadow faction, bonus, unit,
/// the summoned Wraith included, building, faction tech, ability and opening has exactly one row). (2) The Shadow's ids are
/// appended after every earlier faction's (docs/03 "Implementation (M7-3)"), so no id the other factions' saves and pins use
/// moves. (3) The page's shipped-numbers tables under "Owner review" name exactly the shipped ids.
/// </summary>
public class ShadowShippedRosterPinTests
{
    private const string Faction = "shadow";

    private static GameData Data => TestSim.Data;

    /// <summary>One Owner review row: the file cell as written ("`units.json`"), the id (null for "—"), the name, the description.</summary>
    private sealed record ReviewRow(string File, string? Id, string Name, string Description);

    private static List<ReviewRow> ReviewTable(string[] lines)
    {
        int h = PageTables.HeadingStartingWith(lines, "## Owner review");
        Assert.True(h >= 0, "shadow.md has no '## Owner review' section");
        var rows = new List<ReviewRow>();
        foreach (string[] c in PageTables.FirstTableRows(lines, h, stripBackticks: false))
        {
            Assert.True(c.Length == 4, $"shadow.md Owner review row '{string.Join(" | ", c)}': {c.Length} cells, expected 4");
            string id = c[1].Trim('`');
            rows.Add(new ReviewRow(c[0], id == "—" ? null : id, c[2], c[3]));
        }
        return rows;
    }

    /// <summary>Every player-facing (file cell, id, name, description) the Shadow files of <paramref name="d"/> carry, in file order.</summary>
    private static List<ReviewRow> FileEntries(GameData d)
    {
        int f = d.FindFaction(Faction);
        Assert.True(f >= 0, "the data has no Shadow");
        FactionDef fd = d.Factions[f];
        var rows = new List<ReviewRow>
        {
            new("`faction.json`", Faction, fd.DisplayName, fd.Description),
            new("`faction.json` bonus", null, fd.BonusDisplayName, fd.BonusDescription),
        };
        rows.AddRange(d.Units.Where(u => u.Faction == f).Select(u => new ReviewRow("`units.json`", u.Key, u.DisplayName, u.Description)));
        rows.AddRange(d.Buildings.Where(b => b.Faction == f).Select(b => new ReviewRow("`buildings.json`", b.Key, b.DisplayName, b.Description)));
        rows.AddRange(d.Techs.Where(t => t.Faction == f).Select(t => new ReviewRow("`techs.json`", t.Key, t.DisplayName, t.Description)));
        rows.AddRange(d.Abilities.Where(a => a.Faction == f).Select(a => new ReviewRow("`abilities.json`", a.Key, a.DisplayName, a.Description)));
        rows.AddRange(d.Statuses.Where(s => s.Key.StartsWith(Faction + "_", StringComparison.Ordinal))
            .Select(s => new ReviewRow("`statuses.json`", s.Key, s.DisplayName, s.Description)));
        rows.AddRange(d.Ai[f].Openings.Select(o => new ReviewRow("`ai.json` opening", o.Id, o.DisplayName, o.Description)));
        return rows;
    }

    /// <summary>Every way the Owner review table of <paramref name="lines"/> and the Shadow files of <paramref name="d"/> differ; empty when equal.</summary>
    internal static List<string> OwnerReviewProblems(GameData d, string[] lines)
    {
        var problems = new List<string>();
        List<ReviewRow> page = ReviewTable(lines);
        List<ReviewRow> files = FileEntries(d);
        foreach (ReviewRow e in files)
        {
            ReviewRow[] own = page.Where(r => r.File == e.File && r.Id == e.Id).ToArray();
            string what = $"{e.File} {e.Id ?? "—"}";
            if (own.Length != 1) { problems.Add($"shadow.md Owner review: {own.Length} rows for {what}, expected 1"); continue; }
            if (own[0].Name != e.Name) problems.Add($"shadow.md Owner review {what} name: page '{own[0].Name}' vs data '{e.Name}'");
            if (own[0].Description != e.Description) problems.Add($"shadow.md Owner review {what} description: page '{own[0].Description}' vs data '{e.Description}'");
        }
        foreach (ReviewRow r in page)
            if (!files.Any(e => e.File == r.File && e.Id == r.Id))
                problems.Add($"shadow.md Owner review: row {r.File} {r.Id ?? "—"} is no entry of the Shadow files");
        return problems;
    }

    [Fact]
    public void TheOwnerReviewTable_IsTheFilesWords_CharacterForCharacter_BothWays()
    {
        List<string> problems = OwnerReviewProblems(Data, PageTables.FactionLines(Faction));
        Assert.True(problems.Count == 0, string.Join("\n", problems));
        // Not vacuous: 1 faction + 1 bonus + 8 units (the Wraith too) + 10 buildings + 1 tech + 2 abilities + 1 opening.
        Assert.Equal(24, ReviewTable(PageTables.FactionLines(Faction)).Count);
    }

    /// <summary>The pin is live both ways: a word changed on the page, a row dropped, and a word changed in a copy of the files are each named.</summary>
    [Theory]
    [InlineData("page", "No more than 7 can live at once.", "No more than 7 may live at once.", "shadow.md Owner review `units.json` shadow_hound description: page")]
    [InlineData("page", "| Hearth-house |", "| Hearth House |", "shadow.md Owner review `buildings.json` shadow_hearth_house name: page")]
    [InlineData("drop", "| `abilities.json` | `summon_wraiths` |", "", "shadow.md Owner review: 0 rows for `abilities.json` summon_wraiths, expected 1")]
    [InlineData("file", "Summons 3 Wraiths beside the caster.", "Summons 3 Wraiths beside its caster.", "shadow.md Owner review `abilities.json` summon_wraiths description: page")]
    public void AChangedWord_OnEitherSide_IsNamed(string side, string find, string replace, string want)
    {
        string[] lines = PageTables.FactionLines(Faction);
        GameData d = Data;
        if (side == "file")
            d = AiScenes.DataWith(dir => dir.EditJson("factions/shadow/abilities.json", root =>
            {
                var a = root["abilities"]!.AsArray().Single(x => (string)x!["id"]! == "summon_wraiths")!.AsObject();
                string text = (string)a["description"]!;
                Assert.Contains(find, text, StringComparison.Ordinal);
                a["description"] = text.Replace(find, replace, StringComparison.Ordinal);
            }));
        else
        {
            int i = Array.FindIndex(lines, l => l.StartsWith("| `", StringComparison.Ordinal) && l.Contains(find, StringComparison.Ordinal));
            Assert.True(i >= 0, $"no Owner review row with '{find}'");
            lines = side == "drop" ? lines.Where((_, k) => k != i).ToArray() : lines.Select((l, k) => k == i ? l.Replace(find, replace, StringComparison.Ordinal) : l).ToArray();
        }
        List<string> problems = OwnerReviewProblems(d, lines);
        Assert.True(problems.Any(p => p.StartsWith(want, StringComparison.Ordinal)), $"expected '{want}', got:\n" + string.Join("\n", problems));
    }

    /// <summary>
    /// M7-3b's promise for an appended faction (docs/03 "Implementation (M7-3)"): every Shadow id comes after every earlier
    /// faction's, so the Shadow tech is 10, its abilities 4 and 5, its units 21-28 and its buildings 30-39 (each in key order).
    /// </summary>
    [Fact]
    public void TheShadowIds_AreAppended_AfterEveryEarlierId()
    {
        Assert.Equal(new[] { "malazan", "whirlwind", "teblor", Faction }, ContentFactions.Keys);
        int f = Data.FindFaction(Faction);
        Assert.Equal(3, f);
        Assert.Equal(10, Data.FindTech("shadow_wraith_binding"));
        Assert.Equal((4, 5), (Data.FindAbility("shadow_step"), Data.FindAbility("summon_wraiths")));
        Assert.Equal((11, 6), (Data.Techs.Length, Data.Abilities.Length));
        Assert.Equal(Enumerable.Range(21, 8), Data.Units.Where(u => u.Faction == f).Select(u => u.Id));
        Assert.Equal(Enumerable.Range(30, 10), Data.Buildings.Where(b => b.Faction == f).Select(b => b.Id));
        Assert.All(Data.Units.Take(21), u => Assert.True(u.Faction < f));
        Assert.All(Data.Buildings.Take(30), b => Assert.True(b.Faction < f));
    }

    /// <summary>
    /// The shipped-numbers tables under "Owner review (D44, shipped)" (H): the units table names every Shadow unit, the
    /// buildings table every Shadow building, the last table the tech, both abilities and the faction, each once.
    /// </summary>
    [Fact]
    public void TheShippedNumbersTables_NameEveryShippedId_Once()
    {
        string[] lines = PageTables.FactionLines(Faction);
        int h = PageTables.HeadingStartingWith(lines, "## Owner review");
        List<List<string>> tables = PageTables.TablesInSection(lines, h);
        Assert.True(tables.Count >= 4, $"shadow.md Owner review has {tables.Count} tables, expected the words table and three of numbers");
        // In the page's order (the files'); compared sorted, since the loader numbers a faction's ids in key order.
        string[] Ids(List<string> table) => table.Skip(2).Select(l => PageTables.Cells(l, stripBackticks: true)[0]).OrderBy(k => k, StringComparer.Ordinal).ToArray();
        string[] Sorted(IEnumerable<string> keys) => keys.OrderBy(k => k, StringComparer.Ordinal).ToArray();
        int f = Data.FindFaction(Faction);
        Assert.Equal(Sorted(Data.Units.Where(u => u.Faction == f).Select(u => u.Key)), Ids(tables[1]));
        Assert.Equal(Sorted(Data.Buildings.Where(b => b.Faction == f).Select(b => b.Key)), Ids(tables[2]));
        Assert.Equal(Sorted(Data.Techs.Where(t => t.Faction == f).Select(t => t.Key).Concat(Data.Abilities.Where(a => a.Faction == f).Select(a => a.Key)).Append("faction")), Ids(tables[3]));
    }
}
