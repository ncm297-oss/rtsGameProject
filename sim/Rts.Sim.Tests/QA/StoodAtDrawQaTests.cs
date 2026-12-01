using Rts.Sim.Entities;
using Rts.Sim.Save;
using Rts.Sim.Tests.Draw;
using Rts.Sim.Tests.Save;

namespace Rts.Sim.Tests.QA;

/// <summary>
/// QA M6-S18 item B (Request 60): <see cref="World.StoodAtDraw"/> at its edges. A seat that never built reads false beside two
/// that stood; every seat reads false on every tick before the draw (the clock running); a player id outside the match (negative,
/// the player count, 16, 31, 32, the int extremes) reads false and never throws; the same after a save and load.
/// </summary>
public class StoodAtDrawQaTests
{
    private static readonly int[] OutOfRange = { -1, 3, 15, 16, 31, 32, 33, 63, 64, int.MaxValue, int.MinValue };

    [Fact]
    public void ASeatThatNeverBuilt_ReadsFalse_AndNoSeatStandsBeforeTheDraw()
    {
        Simulation sim = DrawScenes.Empty(DrawScenes.Short, 3);
        for (int p = 0; p < 2; p++)
        {
            (int x, int y) = DrawScenes.Corner(sim, p);
            DrawScenes.Building(sim, p, x, y);
            EntityHandle h = DrawScenes.Unit(sim, p, x, y + 5);
            sim.World.Units.Hold[h.Index] = true;
        }
        DrawScenes.Broke(sim);
        int ticks = 0;
        while (!sim.World.MatchDrawn && ticks++ < 4 * DrawScenes.ShortTicks)
        {
            for (int p = 0; p < 3; p++) Assert.False(sim.World.StoodAtDraw(p), $"tick {sim.TickNumber}: seat {p} stood before the draw");
            sim.Tick();
        }
        Assert.True(sim.World.MatchDrawn, "never drawn");
        Assert.True(sim.World.StoodAtDraw(0) && sim.World.StoodAtDraw(1));
        Assert.False(sim.World.StoodAtDraw(2));
        foreach (int p in OutOfRange) Assert.False(sim.World.StoodAtDraw(p), $"player {p}");
        Simulation loaded = SaveTestRun.Load(DrawScenes.Short, SaveTestRun.Save(sim));
        Assert.True(loaded.World.StoodAtDraw(0) && loaded.World.StoodAtDraw(1));
        Assert.False(loaded.World.StoodAtDraw(2));
        foreach (int p in OutOfRange) Assert.False(loaded.World.StoodAtDraw(p), $"loaded, player {p}");
    }
}
