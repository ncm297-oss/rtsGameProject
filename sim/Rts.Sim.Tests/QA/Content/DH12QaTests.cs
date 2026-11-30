using Rts.Sim.Tests.Content;

namespace Rts.Sim.Tests.QA.Content;

/// <summary>
/// QA for D-H12 (session 2026-11-29-2217, QA light). BUG-1968's reach, probed by QA's own hand on whole-page copies of
/// shadow.md (each edit found by a text that occurs once on the page, not by the developer's region reader): every number
/// of "The row as it will be written" and of the family the bug lists, changed once, must give the load-and-compare row a
/// problem, including the ones the developer's rows do not list and decimal values. An edit that keeps every number's value
/// must give none. And BUG-1966's neighbourhood: the Easy build order's "Why" cells that quote Normal's times.
/// </summary>
public class DH12QaTests
{
    private static string[] Shadow() => PageTables.FactionLines("shadow");

    private static string[] Docs03() => PageTables.Lines(ShadowSummonPage.Docs03);

    private static string[] Edited(string find, string replace)
    {
        string text = string.Join("\n", Shadow());
        int n = text.Split(find).Length - 1;
        Assert.True(n == 1, $"shadow.md has '{find}' {n} times, expected once");
        return text.Replace(find, replace, StringComparison.Ordinal).Split('\n');
    }

    [Fact]
    public void ThePageAsShipped_GivesNoProblem() => Assert.Empty(ShadowSummonPagePinTests.Problems(Shadow(), Docs03()));

    /// <summary>A number changed once anywhere it is written for the Wraith or Summon Wraiths is named.</summary>
    [Theory]
    // The paragraph, every number (values the developer's rows do not use).
    [InlineData("`hp` 40", "`hp` 41")]
    [InlineData("0, `armorClass` `light`", "2, `armorClass` `light`")]
    [InlineData("\"value\": 8,", "\"value\": 80,")]
    [InlineData("\"cooldown\": 1.5,", "\"cooldown\": 1.25,")]
    [InlineData("\"range\": 0.5,", "\"range\": 0.75,")]
    [InlineData("\"windup\": 0.3 }", "\"windup\": 0.35 }")]
    [InlineData("`speed` 4.5", "`speed` 4.25")]
    [InlineData("`sight` 12", "`sight` 120")]
    [InlineData("`sight` 12, `radius` 0.4,", "`sight` 12, `radius` 0.45,")]
    [InlineData("0.5 m edge to edge", "1.5 m edge to edge")]
    [InlineData("The 20 s lifetime", "The 20.5 s lifetime")]
    [InlineData("The 20 s lifetime", "The 2 s lifetime")]
    // "Free and brief".
    [InlineData("gone after 20 s", "gone after 20.5 s")]
    [InlineData("gone after 20 s", "gone after 200 s")]
    // The Schema gaps row: count, lifetime, cast, cooldown.
    [InlineData("Summon Wraiths: 3 units", "Summon Wraiths: 30 units")]
    [InlineData("3 units beside the caster for 20 s,", "3 units beside the caster for 20.5 s,")]
    [InlineData("1.0 s cast, 50 s cooldown", "1.05 s cast, 50 s cooldown")]
    [InlineData("1.0 s cast, 50 s cooldown", "1.0 s cast, 50.5 s cooldown")]
    [InlineData("1.0 s cast, 50 s cooldown", "1.0 s cast, 5 s cooldown")]
    // The Abilities row and bullet, decimals.
    [InlineData("| 1.0 s | 50 s | — | Spawn: 3", "| 1.0 s | 50.5 s | — | Spawn: 3")]
    [InlineData("| Spawn: 3 Wraiths beside the caster for 20 s", "| Spawn: 3 Wraiths beside the caster for 20.5 s")]
    [InlineData("`castTime` 1.0,\n  `cooldown` 50,", "`castTime` 1.0,\n  `cooldown` 50.5,")]
    // The Summoned unit table's Lifetime.
    [InlineData("| 4.5 | 12 | 20 s | Summon Wraiths |", "| 4.5 | 12 | 20.5 s | Summon Wraiths |")]
    // Owner review: the Wraith's description, a lifetime and an unread number; Summon Wraiths', a count and a lifetime.
    [InlineData("A spirit bound to fight for 20 seconds.", "A spirit bound to fight for 2 seconds.")]
    [InlineData("A spirit bound to fight for 20 seconds.", "A spirit bound to fight for 20.5 seconds.")]
    [InlineData("takes no population", "takes 1 population")]
    [InlineData("Summons 3 Wraiths beside", "Summons 13 Wraiths beside")]
    [InlineData("They fight for 20 seconds, then fade.", "They fight for 20.5 seconds, then fade.")]
    public void ANumberChangedOnAWholePageCopy_IsNamed(string find, string replace)
    {
        List<string> problems = ShadowSummonPagePinTests.Problems(Edited(find, replace), Docs03());
        Assert.True(problems.Count > 0, $"'{find}' -> '{replace}': no problem named");
    }

    /// <summary>An edit that keeps every value gives no problem (the reader compares values, not text).</summary>
    [Theory]
    [InlineData("`speed` 4.5", "`speed` 4.50")]
    [InlineData("1.0 s cast, 50 s cooldown", "1 s cast, 50 s cooldown")]
    public void AnEditKeepingTheValue_GivesNoProblem(string find, string replace) =>
        Assert.Empty(ShadowSummonPagePinTests.Problems(Edited(find, replace), Docs03()));

    /// <summary>
    /// BUG-1990 (QA focus 3): the Easy build order's "Why" cells quote Normal's times for the Carver and the Shamans'
    /// Circle; the shipped Normal list (<c>buildOrder</c>) has them at other times since D42. Read from the loaded file.
    /// </summary>
    [Theory(Skip = "BUG-1990 (open, S3): teblor.md's Easy table still quotes Normal's pre-D42 Carver (10:00) and Circle (9:00) times")]
    [InlineData("teblor_bloodwood_carver")]
    [InlineData("teblor_shamans_circle")]
    public void TheEasyTablesQuoteOfNormalsTime_IsTheShippedNormalTime(string building)
    {
        var d = TestSim.Data;
        var ai = d.Ai[d.FindFaction("teblor")];
        var step = Assert.Single(ai.Openings[0].BuildOrder, s => s.Action == Rts.Sim.Data.AiStepAction.Build && s.TargetKey == building);
        int seconds = step.At / SimConstants.TicksPerSecond;
        string clock = $"{seconds / 60}:{seconds % 60:00}";
        string[] lines = PageTables.FactionLines("teblor");
        int easy = Array.FindIndex(lines, l => l.StartsWith("**Easy's build order", StringComparison.Ordinal));
        Assert.True(easy >= 0);
        int row = Array.FindIndex(lines, easy, l => l.StartsWith("|", StringComparison.Ordinal) && l.Contains($"`{building}`", StringComparison.Ordinal));
        Assert.True(row >= 0);
        var m = System.Text.RegularExpressions.Regex.Match(lines[row], @"Normal's (\d+:\d\d)");
        Assert.True(m.Success, lines[row]);
        Assert.Equal(clock, m.Groups[1].Value);
    }
}
