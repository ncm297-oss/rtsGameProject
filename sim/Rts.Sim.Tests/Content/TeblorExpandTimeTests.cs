using System.Globalization;
using System.Text.RegularExpressions;
using Rts.Sim.Data;

namespace Rts.Sim.Tests.Content;

/// <summary>
/// D-H12 (BUG-1966): teblor.md's two undated sentences that give the expansion's times say what the shipped
/// <c>game/data/factions/teblor/ai.json</c> says. "Difficulty"'s paragraph names each difficulty's <c>expand</c> step time in
/// seconds ("due at 525 s on Normal ..., and at 480 s on Easy and Hard"); "Why the expansion waited"'s parenthesis names
/// each difficulty's expansion and Normal's Breakers Hall as clock times ("Normal's expansion is due at 8:45 and Normal's
/// Breakers Hall at 9:30; Easy's and Hard's expansions are due at 8:00"). The times are read from the loaded file: a
/// difficulty plays its <c>buildOrders</c> entry, or <c>buildOrder</c> when it has none.
/// </summary>
public class TeblorExpandTimeTests
{
    private const string Faction = "teblor";
    private const string BreakersHall = "teblor_breakers_hall";
    private const RegexOptions Opts = RegexOptions.CultureInvariant;

    /// <summary>The difficulties as the sentences name them, in <see cref="AiDifficulty"/> order.</summary>
    private static readonly string[] Names = { "Easy", "Normal", "Hard" };

    /// <summary>"at 525 s on Normal", "at 480 s on Easy and Hard".</summary>
    private static readonly Regex SecondsOn = new(@"\bat (?<t>\d+) s on (?<who>(?:Easy|Normal|Hard)(?: and (?:Easy|Normal|Hard))*)\b", Opts);

    /// <summary>"Normal's expansion is due at 8:45", "Easy's and Hard's expansions are due at 8:00", "Normal's Breakers Hall at 9:30".</summary>
    private static readonly Regex ClockOf = new(
        @"\b(?<who>(?:Easy|Normal|Hard)'s(?: and (?:Easy|Normal|Hard)'s)*) (?<what>expansions?|Breakers Hall) (?:(?:is|are) due )?at (?<m>\d+):(?<s>\d\d)\b", Opts);

    /// <summary>A step's due time in seconds, or -1 when the list has no such step; fails when it has more than one.</summary>
    private static int Due(System.Collections.Immutable.ImmutableArray<AiStep> order, Func<AiStep, bool> which, string what)
    {
        AiStep[] steps = order.Where(which).ToArray();
        Assert.True(steps.Length <= 1, $"teblor: {steps.Length} {what} steps in one list");
        if (steps.Length == 0) return -1;
        Assert.Equal(AiStepTrigger.Time, steps[0].Trigger);
        return steps[0].At / SimConstants.TicksPerSecond;
    }

    /// <summary>
    /// Each difficulty's expansion time and Breakers Hall time (seconds; -1 when its list has none), read from
    /// <paramref name="d"/>'s Teblor <c>ai.json</c>; every opening must agree, since the sentences speak of one plan.
    /// </summary>
    internal static (int[] Expand, int[] Hall) FileTimes(GameData d)
    {
        AiDef ai = d.Ai[d.FindFaction(Faction)];
        int[] expand = new int[Names.Length], hall = new int[Names.Length];
        for (int k = 0; k < Names.Length; k++)
        {
            int[] e = ai.Openings.Select(o => Due(Order(o, k), s => s.Action == AiStepAction.Expand, "expand")).Distinct().ToArray();
            int[] h = ai.Openings.Select(o => Due(Order(o, k), s => s.Action == AiStepAction.Build && s.TargetKey == BreakersHall, BreakersHall)).Distinct().ToArray();
            Assert.True(e.Length == 1 && h.Length == 1, $"teblor {Names[k]}: the openings' expansion or Breakers Hall times differ; the sentences speak of one plan");
            expand[k] = e[0];
            hall[k] = h[0];
        }
        return (expand, hall);
    }

    private static System.Collections.Immutable.ImmutableArray<AiStep> Order(AiOpening o, int k) =>
        !o.BuildOrders.IsDefaultOrEmpty && k < o.BuildOrders.Length && !o.BuildOrders[k].IsDefaultOrEmpty ? o.BuildOrders[k] : o.BuildOrder;

    /// <summary>The paragraph (lines joined to the next blank line) whose first line starts with <paramref name="start"/>, or null.</summary>
    private static string? Paragraph(string[] lines, Func<string, bool> start)
    {
        int s = Array.FindIndex(lines, l => start(l));
        if (s < 0) return null;
        while (s > 0 && lines[s - 1].Length > 0 && !lines[s - 1].StartsWith('#') && !lines[s - 1].StartsWith('|')) s--;
        string text = lines[s];
        for (int i = s + 1; i < lines.Length && lines[i].Length > 0 && !lines[i].StartsWith('|'); i++) text += " " + lines[i].Trim();
        return text;
    }

    private static int[] Who(string who) =>
        Names.Select((n, k) => (n, k)).Where(x => Regex.IsMatch(who, $@"\b{x.n}\b", Opts)).Select(x => x.k).ToArray();

    private static string Clock(int seconds) => seconds < 0 ? "(none)" : $"{seconds / 60}:{seconds % 60:00}";

    /// <summary>
    /// Every way the two sentences of <paramref name="teblor"/> (teblor.md's lines) disagree with <paramref name="expand"/>
    /// and <paramref name="hall"/> (seconds by difficulty): a time that differs, or a difficulty's expansion (or Normal's
    /// Breakers Hall) not stated, or stated twice. Each problem names the sentence, the difficulty and both times.
    /// </summary>
    internal static List<string> Problems(string[] teblor, int[] expand, int[] hall)
    {
        var problems = new List<string>();

        // "Difficulty": the paragraph above the table, the "**expands after**" sentence.
        string? diff = Paragraph(teblor, l => l.Contains("**expands after**", StringComparison.Ordinal));
        if (diff == null) problems.Add("Difficulty: no '**expands after**' paragraph");
        else
        {
            var seen = new int[Names.Length];
            foreach (Match m in SecondsOn.Matches(diff))
                foreach (int k in Who(m.Groups["who"].Value))
                {
                    seen[k]++;
                    int t = int.Parse(m.Groups["t"].Value, CultureInfo.InvariantCulture);
                    if (t != expand[k]) problems.Add($"Difficulty {Names[k]} expand: the sentence {t} s, the file {expand[k]} s");
                }
            for (int k = 0; k < Names.Length; k++)
                if (seen[k] != 1) problems.Add($"Difficulty {Names[k]} expand: stated {seen[k]} times ('at <n> s on {Names[k]}'), the file {expand[k]} s");
        }

        // "Why the expansion waited": its parenthesis on today's times.
        string? why = Paragraph(teblor, l => l.StartsWith("**Why the expansion waited", StringComparison.Ordinal));
        if (why == null) problems.Add("Why the expansion waited: no paragraph");
        else
        {
            var seenExpand = new int[Names.Length];
            var seenHall = new int[Names.Length];
            foreach (Match m in ClockOf.Matches(why))
            {
                bool isHall = m.Groups["what"].Value == "Breakers Hall";
                int t = int.Parse(m.Groups["m"].Value, CultureInfo.InvariantCulture) * 60 + int.Parse(m.Groups["s"].Value, CultureInfo.InvariantCulture);
                foreach (int k in Who(m.Groups["who"].Value))
                {
                    int file = isHall ? hall[k] : expand[k];
                    (isHall ? seenHall : seenExpand)[k]++;
                    if (t != file) problems.Add($"Why the expansion waited {Names[k]} {(isHall ? "Breakers Hall" : "expand")}: the sentence {Clock(t)}, the file {Clock(file)}");
                }
            }
            for (int k = 0; k < Names.Length; k++)
                if (seenExpand[k] != 1) problems.Add($"Why the expansion waited {Names[k]} expand: stated {seenExpand[k]} times, the file {Clock(expand[k])}");
            int normal = Array.IndexOf(Names, "Normal");
            if (seenHall[normal] != 1) problems.Add($"Why the expansion waited Normal Breakers Hall: stated {seenHall[normal]} times, the file {Clock(hall[normal])}");
        }
        return problems;
    }

    private static string[] Page() => PageTables.FactionLines(Faction);

    [Fact]
    public void TheTwoSentences_GiveTheShippedExpandTimes()
    {
        (int[] expand, int[] hall) = FileTimes(TestSim.Data);
        List<string> problems = Problems(Page(), expand, hall);
        Assert.True(problems.Count == 0, "teblor.md:\n" + string.Join("\n", problems));
        // Not vacuous: every difficulty's list has its expansion, and Normal's its Breakers Hall.
        Assert.All(expand, t => Assert.True(t > 0));
        Assert.True(hall[Array.IndexOf(Names, "Normal")] > 0);
    }

    /// <summary>The row is live on a page copy: each time changed once in either sentence is named by difficulty.</summary>
    [Theory]
    [InlineData("at 525 s on Normal", "at 480 s on Normal", "Difficulty Normal expand")]
    [InlineData("at 480 s on Easy and Hard", "at 300 s on Easy and Hard", "Difficulty Easy expand")]
    [InlineData("at 480 s on Easy and Hard", "at 480 s on Easy", "Difficulty Hard expand")]
    [InlineData("Normal's expansion is due at\n8:45", "Normal's expansion is due at\n8:00", "Why the expansion waited Normal expand")]
    [InlineData("Normal's Breakers Hall at 9:30", "Normal's Breakers Hall at 9:00", "Why the expansion waited Normal Breakers Hall")]
    [InlineData("Easy's and Hard's expansions are due at 8:00", "Easy's and Hard's expansions are due at 8:45", "Why the expansion waited Hard expand")]
    [InlineData("Easy's and Hard's expansions", "Hard's expansions", "Why the expansion waited Easy expand")]
    public void ATimeChangedOnAPageCopy_IsNamed(string find, string replace, string named)
    {
        (int[] expand, int[] hall) = FileTimes(TestSim.Data);
        string text = string.Join("\n", Page());
        Assert.True(text.Split(find).Length == 2, $"teblor.md has '{find}' {text.Split(find).Length - 1} times, expected once");
        string[] edited = text.Replace(find, replace, StringComparison.Ordinal).Split('\n');
        List<string> problems = Problems(edited, expand, hall);
        Assert.True(problems.Any(p => p.StartsWith(named, StringComparison.Ordinal)), $"expected '{named} ...', got:\n{string.Join("\n", problems)}");
    }

    /// <summary>
    /// The other way: the unchanged page against the file's times with one moved (the shipped expand time and the sentence
    /// disagree), each named. The times are the loaded file's, shifted by 15 s, so no time is a literal here.
    /// </summary>
    [Theory]
    [InlineData("Normal", false, "Difficulty Normal expand")]
    [InlineData("Easy", false, "Difficulty Easy expand")]
    [InlineData("Hard", false, "Why the expansion waited Hard expand")]
    [InlineData("Normal", true, "Why the expansion waited Normal Breakers Hall")]
    public void AShippedTimeMoved_TheUnchangedPageIsNamed(string difficulty, bool moveHall, string named)
    {
        (int[] expand, int[] hall) = FileTimes(TestSim.Data);
        int k = Array.IndexOf(Names, difficulty);
        if (moveHall) hall[k] += 15;
        else expand[k] += 15;
        List<string> problems = Problems(Page(), expand, hall);
        Assert.True(problems.Any(p => p.StartsWith(named, StringComparison.Ordinal)), $"expected '{named} ...', got:\n{string.Join("\n", problems)}");
    }
}
