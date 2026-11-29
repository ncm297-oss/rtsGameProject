using System.Text.Json.Nodes;
using Rts.Sim.Ai;
using Rts.Sim.Data;

namespace Rts.Sim.Tests.Content;

/// <summary>
/// D42 (BUG-1960, BUG-1961, BUG-1962): the shipped file is what was measured. Each difficulty's plan in the shipped
/// <c>teblor/ai.json</c> (Normal's <c>buildOrder</c>, <c>buildOrders.easy</c>, <c>buildOrders.hard</c>) is, step for step,
/// the candidate <see cref="D42TeblorPlanSearchReportTests.Shipped"/> names for it, built from that difficulty's D37 list by
/// its edits (<see cref="D42TeblorPlanSearchReportTests.Apply"/>), and its fixture
/// <c>Fixtures/teblor_standard_d42_{easy,normal,hard}.json</c> holds that list as a plain opening that loads, is the
/// measured candidate and keeps the tooltip true (<see cref="D37TeblorFixtureTests.Problems"/>, D38's check). The 64-seat
/// rows of the shipped file are <see cref="D38ShippedOrdersReportTests"/>, re-pointed at teblor.md's D42 table.
/// </summary>
public class D42TeblorFixtureTests
{
    /// <summary>The measured candidate a <paramref name="difficulty"/> seat ships (the opening the search played).</summary>
    internal static JsonObject Measured(AiDifficulty difficulty)
    {
        var c = D42TeblorPlanSearchReportTests.Candidates.Single(v => v.Name == D42TeblorPlanSearchReportTests.Shipped(difficulty));
        return D42TeblorPlanSearchReportTests.Apply(D42TeblorPlanSearchReportTests.Base(difficulty), c.Edits);
    }

    [Theory]
    [InlineData(AiDifficulty.Easy)]
    [InlineData(AiDifficulty.Normal)]
    [InlineData(AiDifficulty.Hard)]
    public void TheShippedList_IsTheMeasuredCandidate_StepForStep(AiDifficulty x)
    {
        string key = D42TeblorPlanSearchReportTests.Key(x);
        JsonArray shipped = D38TeblorOrders.ListOf(TeblorOpeningVariantsReportTests.Shipped(), key);
        JsonArray measured = Measured(x)["buildOrder"]!.AsArray();
        Assert.Equal(measured.Count, shipped.Count);
        for (int i = 0; i < measured.Count; i++)
            Assert.True(JsonNode.DeepEquals(measured[i], shipped[i]), $"{x} step {i + 1}: the file has {shipped[i]!.ToJsonString()}, the measured candidate {measured[i]!.ToJsonString()}");
        // And as the loader resolves it for a seat of that difficulty.
        AiOpening o = TestSim.Data.Ai[TestSim.Data.FindFaction("teblor")].Openings[0];
        Assert.True(TeblorOpeningVariantsReportTests.DataWith(Measured(x)).Ai[TestSim.Data.FindFaction("teblor")].Openings[0].BuildOrder.SequenceEqual(o.BuildOrderFor(x)),
            $"a {x} seat does not resolve the measured candidate's list");
    }

    [Theory]
    [InlineData("easy")]
    [InlineData("normal")]
    [InlineData("hard")]
    public void TheFixture_LoadsOnAShippedCopy_IsTheMeasuredCandidate_IsTheShippedList_AndItsTooltipIsTrue(string difficulty)
    {
        AiDifficulty x = D38TeblorOrders.Difficulty(difficulty);
        List<string> problems = D37TeblorFixtureTests.Problems(D38TeblorOrders.Fixture(difficulty), Measured(x), difficulty, shipped: true);
        Assert.True(problems.Count == 0, $"{difficulty} ({D42TeblorPlanSearchReportTests.Shipped(x)}): " + string.Join("; ", problems));
    }

    /// <summary>The shipped-is-measured check fails by name on a one-sided edit of the file's list (a time, a pop mark, a switch).</summary>
    [Fact]
    public void AnEditedList_IsNotTheMeasuredCandidate()
    {
        JsonObject Edited(string key, int step, Action<JsonObject> edit)
        {
            JsonObject o = TeblorOpeningVariantsReportTests.Shipped();
            edit(D38TeblorOrders.ListOf(o, key)[step]!.AsObject());
            return o;
        }
        bool Same(JsonObject o, AiDifficulty x) => JsonNode.DeepEquals(D38TeblorOrders.ListOf(o, D42TeblorPlanSearchReportTests.Key(x)), Measured(x)["buildOrder"]);
        foreach (AiDifficulty x in Enum.GetValues<AiDifficulty>()) Assert.True(Same(TeblorOpeningVariantsReportTests.Shipped(), x));
        Assert.False(Same(Edited("easy", 5, s => s["at"] = new JsonObject { ["pop"] = 11 }), AiDifficulty.Easy)); // D37's second Hut mark
        Assert.False(Same(Edited("normal", 23, s => s["at"] = new JsonObject { ["time"] = 480 }), AiDifficulty.Normal)); // D37's expand time
        Assert.False(Same(Edited("hard", 21, s => s.Remove("throughReserve")), AiDifficulty.Hard));
    }

    /// <summary>The three plans differ from D38's (each list moved) and from each other; the description, composition and wave are the shipped opening's, unchanged.</summary>
    [Fact]
    public void EachListMoved_TheRestOfTheOpeningDidNot()
    {
        JsonObject file = TeblorOpeningVariantsReportTests.Shipped();
        foreach (string key in D38TeblorOrders.Difficulties)
        {
            Assert.False(JsonNode.DeepEquals(D38TeblorOrders.ListOf(file, key), D37TeblorFixtureTests.Fixture(key)["buildOrder"]), $"{key}'s list is still D37's");
            foreach (string field in new[] { "id", "displayName", "description", "compositions", "attack" })
                Assert.True(JsonNode.DeepEquals(file[field], D37TeblorFixtureTests.Fixture(key)[field]), $"{field} changed");
        }
    }
}
