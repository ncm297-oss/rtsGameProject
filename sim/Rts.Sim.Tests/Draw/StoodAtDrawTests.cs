using System.Collections.Immutable;
using System.Numerics;
using Rts.Sim.Commands;
using Rts.Sim.Data;
using Rts.Sim.Entities;
using Rts.Sim.Map;
using Rts.Sim.Replays;
using Rts.Sim.Save;
using Rts.Sim.Tests.Save;
using Rts.Sim.ViewApi;
using Xunit.Abstractions;

namespace Rts.Sim.Tests.Draw;

/// <summary>
/// M6-S18 item B (Request 60, BUG-1790; docs/03 "Implementation (M6-S18)"): on the tick a match is drawn the sim records,
/// for every seat, whether it stood (had built and was not defeated then): <see cref="World.StoodAtDraw"/>. Saved with the
/// <c>DRAW</c> part, not hashed. Criterion 5: three- and four-seat matches (teams too) drawn while a seat is already out, a seat
/// that falls after the draw, a seat that first builds after it; live, after a save taken after the fall, and at the end of
/// playing the recording back. Every scene is built by commands on an open generated map, so a recorder sees all of it.
/// </summary>
public class StoodAtDrawTests(ITestOutputHelper output)
{
    private static GameData Data => DrawScenes.ShortBroke;

    /// <summary>The roles a seat plays in a scene.</summary>
    private enum Role
    {
        /// <summary>A unit-producing hall and three soldiers at the west side: stands at the draw and to the end.</summary>
        Holds,
        /// <summary>A house and one soldier far east (no producer, no worker): stands at the draw, then walks into the holders and falls.</summary>
        FallsAfter,
        /// <summary>A house alone: out on tick 1 (built, nothing that keeps it in), before the draw.</summary>
        OutBefore,
        /// <summary>Nothing until after the draw, then a house: never stood.</summary>
        BuildsAfter,
    }

    private sealed class Scene
    {
        public required Simulation Sim;
        public required ReplayRecorder Recorder;
        public required Role[] Roles;
        public int FallerSoldier = -1;
    }

    /// <summary>An open 64-cell generated map (no plateau, forest or mine), every seat human with the broke preset, recorded.</summary>
    private static Scene Make(Role[] roles, int[]? teams)
    {
        var seats = new PlayerSeat[roles.Length];
        for (int p = 0; p < roles.Length; p++) seats[p] = new PlayerSeat(p % 2, SeatController.Human, AiDifficulty.Normal, teams?[p] ?? 0);
        var config = new SimConfig(7, roles.Length, 64, 1024)
        {
            Data = Data,
            Map = MapGenParams.Default with { Width = 64, Height = 64, Level1Plateaus = 0, Level2Plateaus = 0, Forests = 0, GoldMines = 0, StartLocations = 0 },
            Seats = seats.ToImmutableArray(),
            StartingResources = DrawScenes.BrokePreset,
        };
        var sim = new Simulation(config);
        var recorder = new ReplayRecorder(sim, checkpointInterval: 10, commandCapacity: 1024);
        World w = sim.World;
        for (int p = 0; p < roles.Length; p++)
        {
            int faction = w.FactionOf(p);
            int line = StartBase.UnitOfSlot(w.Data, faction, UnitSlot.Line);
            switch (roles[p])
            {
                case Role.Holds:
                    sim.Enqueue(Command.SpawnBuilding(p, StartBase.BuildingOfSlot(w.Data, faction, BuildingSlot.InfantryHall), Cell(sim, 8, 8 + 16 * p)));
                    for (int k = 0; k < 3; k++) sim.Enqueue(Command.SpawnUnit(p, line, Cell(sim, 8 + k, 14 + 16 * p)));
                    break;
                case Role.FallsAfter:
                    sim.Enqueue(Command.SpawnBuilding(p, StartBase.BuildingOfSlot(w.Data, faction, BuildingSlot.House), Cell(sim, 50, 8)));
                    sim.Enqueue(Command.SpawnUnit(p, line, Cell(sim, 52, 14)));
                    break;
                case Role.OutBefore:
                    sim.Enqueue(Command.SpawnBuilding(p, StartBase.BuildingOfSlot(w.Data, faction, BuildingSlot.House), Cell(sim, 50, 50)));
                    break;
            }
        }
        return new Scene { Sim = sim, Recorder = recorder, Roles = roles };
    }

    private static Vector2 Cell(Simulation sim, int x, int y) => sim.World.NavGrid.CellCenter(x, y);

    /// <summary>Ticks to the draw; then the faller's soldier walks into the holders and dies, and a late seat builds a house.</summary>
    private void PlayPastTheDraw(Scene s, out int drawTick, out bool[] stoodAtDraw)
    {
        Simulation sim = s.Sim;
        World w = sim.World;
        for (int t = 0; t < 10 * DrawScenes.ShortTicks && !w.MatchDrawn; t++)
        {
            sim.Tick();
            if (w.MatchDrawn) break;
            for (int p = 0; p < s.Roles.Length; p++)
                Assert.False(w.StoodAtDraw(p), $"tick {sim.TickNumber}: seat {p} reads stood before the draw");
        }
        Assert.True(w.MatchDrawn, "no draw");
        drawTick = sim.TickNumber;
        stoodAtDraw = new bool[s.Roles.Length];
        for (int p = 0; p < s.Roles.Length; p++)
        {
            stoodAtDraw[p] = w.StoodAtDraw(p);
            Assert.Equal(s.Roles[p] is Role.Holds or Role.FallsAfter, stoodAtDraw[p]);
            if (s.Roles[p] == Role.OutBefore) Assert.True(w.IsDefeated(p), $"seat {p} was not out before the draw");
        }
        // After the draw: the faller's soldier walks to the holders' soldiers (they take it on and kill it); a late seat builds.
        UnitStore u = w.Units;
        for (int p = 0; p < s.Roles.Length; p++)
        {
            if (s.Roles[p] == Role.FallsAfter)
                for (int i = 0; i < u.Capacity; i++)
                    if (u.Alive[i] && u.Owner[i] == p) sim.Enqueue(Command.Move(p, new EntityHandle(i, u.Generation[i]), Cell(sim, 9, 14)));
            if (s.Roles[p] == Role.BuildsAfter)
                sim.Enqueue(Command.SpawnBuilding(p, StartBase.BuildingOfSlot(w.Data, w.FactionOf(p), BuildingSlot.House), Cell(sim, 30, 50)));
        }
        int faller = Array.IndexOf(s.Roles, Role.FallsAfter);
        for (int t = 0; t < 3000 && !w.IsDefeated(faller); t++) sim.Tick();
        Assert.True(w.IsDefeated(faller), "the faller never fell");
        for (int t = 0; t < 20; t++) sim.Tick();
        output.WriteLine($"drawn at tick {drawTick}; seat {faller} fell after it, by tick {sim.TickNumber}");
        Assert.True(w.MatchDrawn);
        for (int p = 0; p < s.Roles.Length; p++)
        {
            Assert.Equal(stoodAtDraw[p], w.StoodAtDraw(p));
            if (s.Roles[p] == Role.BuildsAfter) Assert.True(w.EverBuilt(p), "the late seat never built");
        }
    }

    public static TheoryData<int[], int[]?> Matches() => new()
    {
        // Three seats, free for all: 0 holds, 1 falls after the draw, 2 is out before it.
        { new[] { (int)Role.Holds, (int)Role.FallsAfter, (int)Role.OutBefore }, null },
        // Four seats in two teams (1 and 2): 0 holds (team 1), 1 falls after (team 2), 2 out before (team 1), 3 builds after (team 2).
        { new[] { (int)Role.Holds, (int)Role.FallsAfter, (int)Role.OutBefore, (int)Role.BuildsAfter }, new[] { 1, 2, 1, 2 } },
        // Four seats, free for all, two holders: 0 and 2 hold, 1 falls after, 3 out before.
        { new[] { (int)Role.Holds, (int)Role.FallsAfter, (int)Role.Holds, (int)Role.OutBefore }, null },
    };

    /// <summary>
    /// Criterion 5: the accessor names exactly the seats that stood on the draw tick (live); a seat that falls after the draw
    /// still reads "stood"; a seat out before it, or first building after it, reads false. The same answer after loading a
    /// save taken after the fall (and on through 50 more ticks), and at the end of playing the recording back.
    /// </summary>
    [Theory]
    [MemberData(nameof(Matches))]
    public void TheSeatsThatStoodAtTheDraw_LiveAfterALoadAndInPlayback(int[] roles, int[]? teams)
    {
        Scene s = Make(roles.Select(r => (Role)r).ToArray(), teams);
        PlayPastTheDraw(s, out int drawTick, out bool[] stood);
        Simulation sim = s.Sim;
        // A save taken after the fall.
        byte[] bytes = SaveTestRun.Save(sim);
        Simulation loaded = SaveTestRun.Load(Data, bytes);
        Assert.Equal(bytes, SaveTestRun.Save(loaded));
        for (int p = 0; p < roles.Length; p++) Assert.Equal(stood[p], loaded.World.StoodAtDraw(p));
        for (int t = 0; t < 50; t++)
        {
            sim.Tick();
            loaded.Tick();
            Assert.Equal(sim.StateHash(), loaded.StateHash());
        }
        for (int p = 0; p < roles.Length; p++) Assert.Equal(stood[p], loaded.World.StoodAtDraw(p));
        // Played back from the recording, to its end (past the fall).
        Replay replay = s.Recorder.ToReplay();
        Simulation played = PlayBack(replay, Data);
        Assert.Equal(sim.TickNumber, played.TickNumber);
        Assert.Equal(sim.StateHash(), played.StateHash());
        Assert.True(played.World.MatchDrawn);
        for (int p = 0; p < roles.Length; p++) Assert.Equal(stood[p], played.World.StoodAtDraw(p));
        Assert.True(ReplayPlayer.Run(replay, Data).Ok);
        output.WriteLine($"stood at the draw (tick {drawTick}): {string.Join(" ", stood.Select((x, p) => $"p{p}={x}"))}");
    }

    /// <summary>
    /// Criterion 5, the seat that falls on the draw tick itself: it cannot. On the tick the clock would reach the wait, seat 2
    /// falls (its hall razed and its soldiers freed between ticks): the fall sets the clock back to 0 (a defeat and a death
    /// both do), so the match is not drawn on that tick; it is drawn a full wait later, and seat 2 reads false.
    /// </summary>
    [Fact]
    public void ASeatThatFallsOnTheTickTheDrawWouldCome_StopsTheClock_AndReadsFalse()
    {
        Simulation sim = DrawScenes.Spent(DrawScenes.Short, players: 3);
        World w = sim.World;
        while (w.DrawClock < w.DrawWaitTicks - 1) sim.Tick();
        UnitStore u = w.Units;
        for (int i = 0; i < u.Capacity; i++)
            if (u.Alive[i] && u.Owner[i] == 2) u.Free(new EntityHandle(i, u.Generation[i]));
        BuildingStore b = w.Buildings;
        for (int k = 0; k < b.Capacity; k++)
            if (b.Alive[k] && b.Owner[k] == 2) b.Damage(b.HandleOf(k), int.MaxValue);
        w.RecountDraw();
        sim.Tick();
        Assert.True(w.IsDefeated(2));
        Assert.False(w.MatchDrawn);
        Assert.Equal(0, w.DrawClock);
        for (int p = 0; p < 3; p++) Assert.False(w.StoodAtDraw(p));
        int ran = DrawScenes.RunToEnd(sim, 2 * w.DrawWaitTicks);
        Assert.True(w.MatchDrawn);
        Assert.Equal(w.DrawWaitTicks, ran);
        Assert.True(w.StoodAtDraw(0) && w.StoodAtDraw(1));
        Assert.False(w.StoodAtDraw(2));
        Assert.False(w.StoodAtDraw(3)); // no such seat
        Assert.False(w.StoodAtDraw(-1));
    }

    /// <summary>The accessor reads false for every seat while the match is not drawn, through a running clock and on data without the rule.</summary>
    [Fact]
    public void BeforeTheDraw_AndWithoutTheRule_NoSeatStood()
    {
        Simulation sim = DrawScenes.Spent(DrawScenes.Short);
        for (int t = 0; t < DrawScenes.ShortTicks / 2; t++) sim.Tick();
        Assert.True(sim.World.DrawClock > 0);
        Assert.False(sim.World.StoodAtDraw(0) || sim.World.StoodAtDraw(1));
        Simulation off = DrawScenes.Spent(DrawScenes.Off);
        for (int t = 0; t < 3 * DrawScenes.ShortTicks; t++) off.Tick();
        Assert.False(off.World.MatchDrawn);
        Assert.False(off.World.StoodAtDraw(0) || off.World.StoodAtDraw(1));
    }

    /// <summary>Plays <paramref name="replay"/> on a fresh sim built as <see cref="ReplayPlayer"/> builds it, checking every checkpoint and calling <paramref name="onTick"/> after each tick; returns the sim at the recording's end.</summary>
    internal static Simulation PlayBack(Replay replay, GameData data, Action<Simulation>? onTick = null)
    {
        var seats = ImmutableArray.CreateBuilder<PlayerSeat>(replay.Seats.Length);
        foreach (ReplaySeat seat in replay.Seats) seats.Add(new PlayerSeat(data.FindFaction(seat.Faction), SeatController.Human, seat.Difficulty, seat.Team));
        var config = new SimConfig(replay.Seed, replay.PlayerCount, replay.UnitCapacity, replay.CommandCapacity)
        {
            Data = data,
            Map = replay.Map,
            ResourceCapacity = replay.ResourceCapacity,
            Combat = replay.Combat,
            Seats = seats.MoveToImmutable(),
            StartingResources = replay.StartingResources,
            MapId = replay.MapId,
        };
        var sim = new Simulation(config);
        var recorder = new ReplayRecorder(sim, replay.CheckpointInterval, replay.TickCount, replay.Commands.Length);
        int next = 0, compared = 0;
        while (true)
        {
            while (next < replay.Commands.Length && replay.Commands[next].Tick == sim.TickNumber + 1) sim.Enqueue(replay.Commands[next++]);
            if (sim.TickNumber == replay.TickCount) break;
            sim.Tick();
            onTick?.Invoke(sim);
            if (recorder.CheckpointCount > compared)
            {
                Assert.Equal(replay.Checkpoints[compared], recorder.CheckpointAt(compared));
                compared++;
            }
        }
        return sim;
    }
}
