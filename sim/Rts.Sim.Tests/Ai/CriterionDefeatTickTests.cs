using Rts.Sim.Commands;
using Rts.Sim.Data;
using Rts.Sim.Entities;

namespace Rts.Sim.Tests;

/// <summary>
/// M6-S17 C (BUG-1976): the criterion harness's check (e) (<see cref="CriterionMatch.Play"/>) and a command that applies on the
/// tick its own seat is defeated. A seat's think runs at the start of a tick and the defeat check after phase 11, so the
/// orders a seat sent at its last think apply the tick after and are refused as <c>PlayerDefeated</c>: the sim's rule, not an
/// AI error (Vathar Crossing 2v2 seed 2 stopped on it at 27,261). The same refusal on any later tick (a defeated seat that
/// still sends) is still an error. The flat scene, three human seats (a free-for-all, so the match goes on once seat 1 is
/// out); the test sends seat 1's Stop between ticks as a seat's think would, and puts seat 1 out by freeing everything of
/// its between two ticks (<see cref="CommandRefusalSeamTests"/>' way).
/// </summary>
public class CriterionDefeatTickTests
{
    private const int OutAt = 10;

    /// <summary>
    /// Plays the scene through <see cref="CriterionMatch.Play"/> with every check on: seat 1 sends a Stop between every two
    /// ticks while it is in, everything of its is freed after tick <see cref="OutAt"/> - 1 (so the defeat check of the next
    /// tick puts it out), and with <paramref name="late"/> it sends one more Stop after its defeat.
    /// </summary>
    private static CriterionMatch.Result Play(bool late)
    {
        Simulation sim = AiScenes.Flat(AiScenes.Seats(AiDifficulty.Normal, SeatController.Human, SeatController.Human, SeatController.Human), units: 64, commands: 256, explored: false);
        World w = sim.World;
        EntityHandle unit = default;
        for (int i = 0; i < w.Units.Capacity && unit.Generation == 0; i++)
            if (w.Units.Alive[i] && w.Units.Owner[i] == 1) unit = new EntityHandle(i, w.Units.Generation[i]);
        Assert.NotEqual(0, unit.Generation);
        bool sentLate = false;
        CriterionMatch.Result r = CriterionMatch.Play(sim, OutAt + 6, checks: true, onTick: s =>
        {
            World sw = s.World;
            if (!sw.IsDefeated(1)) s.Enqueue(Command.Stop(1, unit));
            else if (late && !sentLate)
            {
                s.Enqueue(Command.Stop(1, unit));
                sentLate = true;
            }
            if (s.TickNumber != OutAt) return;
            for (int i = 0; i < sw.Units.Capacity; i++)
                if (sw.Units.Alive[i] && sw.Units.Owner[i] == 1) sw.Units.Free(new EntityHandle(i, sw.Units.Generation[i]));
            for (int k = 0; k < sw.Buildings.Capacity; k++)
                if (sw.Buildings.Alive[k] && sw.Buildings.Owner[k] == 1) Assert.True(sw.Buildings.Free(sw.Buildings.HandleOf(k)));
        });
        Assert.True(w.IsDefeated(1), $"seat 1 not out: end {r.EndTick}, error {r.Error}");
        Assert.False(w.MatchOver);
        Assert.Equal(OutAt + 1, r.DefeatedAt[1]);
        return r;
    }

    /// <summary>The Stop sent before the defeat check and applied on the defeat tick is refused, and the match goes on with no error (red before the fix).</summary>
    [Fact]
    public void ACommandApplyingOnItsSeatsDefeatTick_RefusedAsPlayerDefeated_IsNoError()
    {
        CriterionMatch.Result r = Play(late: false);
        Assert.Null(r.Error);
        Assert.Equal(1, r.Refusals.GetValueOrDefault("Stop:PlayerDefeated"));
        Assert.Equal(OutAt + 6, r.EndTick);
    }

    /// <summary>The same refusal for a command a seat sent after its defeat (it applies a tick later) is still an error.</summary>
    [Fact]
    public void TheSameRefusal_OnAnyOtherTick_IsStillAnError()
    {
        CriterionMatch.Result r = Play(late: true);
        Assert.NotNull(r.Error);
        Assert.Contains($"tick {OutAt + 2}: player 1's Stop refused as Stop:PlayerDefeated, a kind not documented", r.Error);
        Assert.Equal(2, r.Refusals.GetValueOrDefault("Stop:PlayerDefeated"));
    }

    /// <summary>The predicate itself: only <c>PlayerDefeated</c>, only on the seat's own recorded defeat tick, never for a seat not out.</summary>
    [Fact]
    public void OnItsDefeatTick_OnlyThatRefusal_OnlyThatTick_OnlyThatSeat()
    {
        int[] at = { 0, 11, 0 };
        var c = Command.Stop(1, new EntityHandle(3, 1));
        c.Tick = 11;
        Assert.True(CriterionMatch.OnItsDefeatTick(c, CommandRefusal.PlayerDefeated, at));
        Assert.False(CriterionMatch.OnItsDefeatTick(c, CommandRefusal.UnitGone, at));
        c.Tick = 12;
        Assert.False(CriterionMatch.OnItsDefeatTick(c, CommandRefusal.PlayerDefeated, at));
        var other = Command.Stop(2, new EntityHandle(3, 1));
        other.Tick = 11;
        Assert.False(CriterionMatch.OnItsDefeatTick(other, CommandRefusal.PlayerDefeated, at));
    }
}
