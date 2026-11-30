using System.Text.Json.Nodes;
using Rts.Sim.Data;
using Rts.Sim.Tests.Content;

namespace Rts.Sim.Tests.QA.Content;

/// <summary>
/// QA for D43 (session 2026-11-29-0917, QA light): the content rows made ready for a summoned row, run on forged copies built
/// by QA's own hand on top of <see cref="ShadowShapedCopy"/>: a faction with a second summoned row (listed first in its file),
/// a Shadow-shaped faction with no summoned row at all, and a Wraith with each of the six refused fields. Plus the
/// load-and-compare row's reach: a number of the page's "row as it will be written" paragraph changed on a page copy.
/// </summary>
public class D43QaTests
{
    private const string Units = "factions/shadow/units.json";
    private const string Abilities = "factions/shadow/abilities.json";
    private const string SecondId = "shadow_wraith_lesser";

    /// <summary>A second summoned row, put first in the file (before the template slots), named by a second spawn effect.</summary>
    private static void SecondSummoned(TestDataDir dir)
    {
        dir.EditJson(Units, root =>
        {
            JsonArray list = root["units"]!.AsArray();
            JsonObject wraith = list.Single(u => (string)u!["id"]! == ShadowSummonPage.WraithId)!.AsObject();
            JsonObject second = wraith.DeepClone().AsObject();
            second["id"] = SecondId;
            list.Insert(0, second);
        });
        dir.EditJson(Abilities, root =>
        {
            JsonObject summon = root["abilities"]!.AsArray().Single(a => (string)a!["id"]! == ShadowSummonPage.SummonId)!.AsObject();
            summon["effects"]!.AsArray().Add(new JsonObject { ["kind"] = "spawn", ["unit"] = SecondId, ["count"] = 1, ["lifetime"] = 20 });
        });
    }

    /// <summary>The Shadow-shaped faction with no summoned row: the Wraith and Summon Wraiths taken out (Wraith-binding stays, effects empty).</summary>
    private static void NoSummoned(TestDataDir dir)
    {
        dir.EditJson(Units, root =>
        {
            JsonArray list = root["units"]!.AsArray();
            list.Remove(list.Single(u => (string)u!["id"]! == ShadowSummonPage.WraithId));
            JsonObject sorcerer = list.Single(u => (string)u!["id"]! == ShadowShapedCopy.Sorcerer)!.AsObject();
            JsonArray abilities = sorcerer["abilities"]!.AsArray();
            abilities.Remove(abilities.Single(a => (string?)a == ShadowSummonPage.SummonId));
        });
        dir.EditJson(Abilities, root =>
        {
            JsonArray list = root["abilities"]!.AsArray();
            list.Remove(list.Single(a => (string)a!["id"]! == ShadowSummonPage.SummonId));
        });
    }

    private static void RunCsClasses(ContentScope scope)
    {
        using IDisposable _ = ContentScope.Use(scope);
        Assert.Contains(ShadowShapedCopy.Faction, ContentFactions.Keys);
        new UnitContentTests().A_EachFaction_HasSevenUnits_OnePerSlot_InSlotOrder();
        new BuildingContentTests().E_EveryUnitTrainsAtAnOwnFactionBuilding_OfTheMatchingSlot();
        new UnitRosterQaTests().EveryUnit_TrainsAtItsOwnFactionsHallForItsSlot();
        foreach (string faction in ContentFactions.Pages)
        {
            List<string> problems = PagePinReadinessTests.Problems(faction, PageTables.FactionLines(faction));
            Assert.True(problems.Count == 0, $"{faction}.md:\n" + string.Join("\n", problems));
        }
    }

    [Fact]
    public void ASecondSummonedRow_ListedFirst_CsClassesStayGreen()
    {
        ContentScope scope = ShadowShapedCopy.Scope(also: SecondSummoned);
        GameData d = scope.CopyData;
        int shadow = d.FindFaction(ShadowShapedCopy.Faction);
        Assert.Equal(2, d.Units.Count(u => u.Faction == shadow && u.IsSummonedSlot));
        RunCsClasses(scope);
        DR38ShadowPageQaTests.SummonRowPasses(dir => { ShadowShapedCopy.AddTo(dir); SecondSummoned(dir); });
    }

    [Fact]
    public void AShadowShapedFaction_WithNoSummonedRow_CsClassesStayGreen()
    {
        ContentScope scope = ShadowShapedCopy.Scope(also: NoSummoned);
        GameData d = scope.CopyData;
        int shadow = d.FindFaction(ShadowShapedCopy.Faction);
        Assert.Equal(0, d.Units.Count(u => u.IsSummonedSlot));
        Assert.Equal(7, d.Units.Count(u => u.Faction == shadow));
        RunCsClasses(scope);
        // With no summon_wraiths anywhere, the DR38 probe forges its own on Teblor under the page's id.
        DR38ShadowPageQaTests.SummonRowPasses(dir => { ShadowShapedCopy.AddTo(dir); NoSummoned(dir); });
    }

    /// <summary>
    /// The page's "whatever its value (`[]` too)": each refused field on the Wraith, with an empty or zero value, is a load
    /// error at <c>units[i].&lt;field&gt;</c> of the Shadow file, so a forged copy with one never reaches the content rows.
    /// </summary>
    [Theory]
    [InlineData("trainedAt", "\"shadow_shadow_kennels\"")]
    [InlineData("cost", "{ \"gold\": 0, \"wood\": 0 }")]
    [InlineData("pop", "0")]
    [InlineData("trainTime", "1")]
    [InlineData("requires", "[]")]
    [InlineData("maxAlive", "1")]
    [InlineData("maxAlive", "null")]
    public void AWraithWithARefusedField_DoesNotLoad_NamingThePath(string field, string rawJson)
    {
        int index = -1;
        DataLoadResult r = ShadowShapedCopy.Load(null, dir =>
        {
            dir.SetUnitField(ShadowShapedCopy.Faction, ShadowSummonPage.WraithId, field, rawJson);
            JsonArray list = JsonNode.Parse(File.ReadAllText(dir.FullPath(Units)))!["units"]!.AsArray();
            index = list.Select((u, i) => (u, i)).Single(x => (string)x.u!["id"]! == ShadowSummonPage.WraithId).i;
        }, out _);
        Assert.False(r.Ok);
        string[] errors = r.Errors.Select(e => e.ToString()).ToArray();
        Assert.True(errors.Any(e => e.Contains($"units[{index}].{field}", StringComparison.Ordinal) && e.Contains("summoned", StringComparison.Ordinal)),
            string.Join("\n", errors));
    }

    /// <summary>
    /// The page's "The row as it will be written" paragraph (under "Summoned unit") writes the Wraith's numbers a second time,
    /// as the JSON fields the roster task will copy. A number changed there should be named by the load-and-compare row as a
    /// number changed in the table is. It is not: <see cref="ShadowSummonPage.WraithRow"/> reads the table only.
    /// </summary>
    [Theory(Skip = "BUG-1968 (open, S3): the load-and-compare row does not read the 'row as it will be written' paragraph")]
    [InlineData("`hp` 40", "`hp` 45")]
    [InlineData("\"value\": 8", "\"value\": 9")]
    [InlineData("`speed` 4.5", "`speed` 5.0")]
    [InlineData("`sight` 12", "`sight` 14")]
    [InlineData("\"cooldown\": 1.5", "\"cooldown\": 2.0")]
    public void ANumberChangedInTheRowAsItWillBeWritten_IsNamed(string find, string replace) =>
        Assert.NotEmpty(ShadowSummonPagePinTests.Problems(WithProse(find, replace), PageTables.Lines(ShadowSummonPage.Docs03)));

    /// <summary>The probe for BUG-1968 is live in the other direction: the page as written gives no problem.</summary>
    [Fact]
    public void TheRowAsItWillBeWritten_ProbeHasItsText() =>
        Assert.Equal(5, new[] { "`hp` 40", "\"value\": 8", "`speed` 4.5", "`sight` 12", "\"cooldown\": 1.5" }.Count(f => ProseLine(Page(), f) >= 0));

    private static string[] Page() => PageTables.FactionLines("shadow");

    private static int ProseLine(string[] lines, string find)
    {
        int h = Array.IndexOf(lines, ShadowSummonPage.SummonedHeading);
        int start = Array.FindIndex(lines, h, l => l.StartsWith("The row as it will be written", StringComparison.Ordinal));
        if (start < 0) return -1;
        for (int i = start; i < lines.Length && lines[i].Length > 0; i++)
            if (lines[i].Contains(find, StringComparison.Ordinal)) return i;
        return -1;
    }

    private static string[] WithProse(string find, string replace)
    {
        string[] lines = Page();
        int i = ProseLine(lines, find);
        Assert.True(i >= 0, $"no '{find}' in the paragraph");
        lines[i] = lines[i].Replace(find, replace, StringComparison.Ordinal);
        return lines;
    }
}
