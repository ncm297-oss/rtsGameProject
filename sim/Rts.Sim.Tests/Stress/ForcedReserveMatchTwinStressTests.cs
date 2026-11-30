using Rts.Sim.Ai;
using Xunit.Abstractions;

namespace Rts.Sim.Tests.Stress;

/// <summary>
/// M6-SH4 A criterion 2 (BUG-1933): three shipped two-seat matches (the criterion rows' Vathar Crossing seed 1, Raraku seed 3,
/// Pale Hills seed 1; Normal v Normal, <see cref="CriterionMatch.Build"/>) played twice in lockstep, once as shipped and once
/// with the forced reserve switched off on every seat (<see cref="AiPlayer.ForcedReserveOffForTests"/>: the seat then runs the
/// base's code path exactly), hash-equal every tick up to the first think at which a seat meets the rule's "when"
/// (<see cref="AiPlayer.ForcedReserveDue"/>); printed per match, or "never", and then the two end ticks and hashes must be
/// equal. The base's own end ticks (docs/03 "Implementation (M6-SH4)", the per-item table) are printed beside for the reader.
/// </summary>
[Trait("Category", "Stress")]
public class ForcedReserveMatchTwinStressTests(ITestOutputHelper output)
{
    private const int Bound = 72_000;

    [Theory]
    [InlineData("vathar_crossing", 1UL)]
    [InlineData("raraku", 3UL)]
    [InlineData("pale_hills", 1UL)]
    public void TwoSeats_HashEqualToTheRuleOff_UntilTheRuleFirstHolds(string map, ulong seed)
    {
        Simulation on = CriterionMatch.Build(map, seed), off = CriterionMatch.Build(map, seed);
        int when = -1, seatAt = -1;
        for (int p = 0; p < on.World.Config.PlayerCount; p++)
        {
            AiPlayer? a = on.AiOf(p);
            if (a == null) continue;
            int seat = p;
            a.ThoughtForTests = x =>
            {
                if (when < 0 && x.ForcedReserveDue()) (when, seatAt) = (x.Now, seat);
            };
            off.AiOf(p)!.ForcedReserveOffForTests = true;
        }
        int compared = 0;
        while (on.TickNumber < Bound && !(on.MatchOver && off.MatchOver))
        {
            on.Tick();
            off.Tick();
            if (when >= 0 && on.TickNumber > when) break;
            Assert.True(on.StateHash() == off.StateHash(), $"{map} seed {seed}: parted from the rule-off twin at tick {on.TickNumber} before the rule held");
            compared = on.TickNumber;
        }
        output.WriteLine($"{map} seed {seed}: the rule first holds at {(when < 0 ? "never" : $"think {when} (seat {seatAt})")}; hash-equal to the rule-off twin through tick {compared}; "
            + (when < 0 ? $"end {(on.MatchOver ? "over" : "open")} at {on.TickNumber}, hash {on.StateHash():X16} (rule off: {off.TickNumber}, {off.StateHash():X16})" : ""));
        if (when < 0)
        {
            Assert.Equal(off.TickNumber, on.TickNumber);
            Assert.Equal(off.StateHash(), on.StateHash());
        }
    }
}
