using System.Numerics;
using Rts.Sim.Commands;
using Rts.Sim.Data;
using Rts.Sim.Economy;
using Rts.Sim.Entities;
using Rts.Sim.Orders;
using Rts.Sim.Tests.Save;
using Xunit.Abstractions;
using static Rts.Sim.Tests.ResourceMaps;

namespace Rts.Sim.Tests.QA;

/// <summary>
/// QA M6-S18 (BUG-1490, docs/02 "Queued orders (Shift)"): attacks on "a queued Gather with orders behind it makes exactly one
/// trip". The Gather at every place in a queue of 8; queued behind a running loop at every tick of a trip; every faction's
/// worker in the data (the Teblor carry more; on a roster tree the Shadow's too); <c>gatherOverlap</c> off and shipped; two
/// workers on one node, the other emptying it mid-trip; a save, load and save at every tick of a trip against an
/// uninterrupted twin. On every tick: the bit only on a loop with an order behind it, the one-trip worker never on another
/// node, cargo within carry.
/// </summary>
public class GatherQueueTripQaTests(ITestOutputHelper output)
{
    private const int KeepX = 8, KeepY = 8;

    public static IEnumerable<object[]> Workers()
    {
        GameData d = TestSim.Data;
        for (int t = 0; t < d.Units.Length; t++)
            if (d.Units[t].IsWorker)
            {
                yield return new object[] { d.Units[t].Key, false };
                yield return new object[] { d.Units[t].Key, true };
            }
    }

    private sealed class Scene
    {
        public required Simulation Sim;
        public required EntityHandle Worker, NodeA, NodeB, NodeC;
        public int I => Worker.Index;
        public World W => Sim.World;
        public UnitStore U => Sim.World.Units;
        public int Carry => W.Data.CarryOf(U.TypeId[I]);
        public int Gathered => W.GatheredGold[0];
        public int Left(EntityHandle n) => W.Resources.IsAlive(n) ? W.Resources.Remaining[n.Index] : 0;
    }

    private static GameData DataFor(bool overlapOff) => overlapOff ? GatherOverlapScenes.Off : TestSim.Data;

    private static Scene Make(string workerId, bool overlapOff, int bAmount = 2500, int bx = 28, int by = 9, int units = 16, ulong seed = 5)
    {
        GameData data = DataFor(overlapOff);
        var sim = new Simulation(new SimConfig(seed, 1, units, 256) { Data = data }, Flat(48, 24));
        World w = sim.World;
        EntityHandle a = Spawn(w, Mine, 18, 9, 2500);
        EntityHandle b = Spawn(w, Mine, bx, by, bAmount);
        EntityHandle c = Spawn(w, Mine, 28, 15, 2500);
        EntityHandle worker = CombatScenes.Place(sim, 0, data.FindUnit(workerId), GatherMaps.At(sim, 14, 9));
        GatherMaps.Building(sim, KeepX, KeepY);
        BuildMaps.Give(sim, 0, 1000, 1000);
        return new Scene { Sim = sim, Worker = worker, NodeA = a, NodeB = b, NodeC = c };
    }

    private static Vector2 CellOf(Scene s, EntityHandle node)
    {
        int cell = s.W.Resources.Cell[node.Index], width = s.W.NavGrid.Width;
        return s.W.NavGrid.CellCenter(cell % width, cell / width);
    }

    private static Vector2 Point(Scene s, int k) => GatherMaps.At(s.Sim, 6 + 5 * (k % 7), k % 2 == 0 ? 19 : 21);

    private static void Apply(Simulation sim)
    {
        while (sim.PendingCommandCount > 0) sim.Tick();
    }

    /// <summary>The per-tick invariants; <paramref name="oneTripNode"/> the node the one trip may stand on (default: none checked).</summary>
    private static void Invariants(Scene s, EntityHandle oneTripNode, string at)
    {
        UnitStore u = s.U;
        for (int i = 0; i < u.Capacity; i++)
        {
            if (!u.Alive[i]) continue;
            Assert.True(float.IsFinite(u.Position[i].X) && float.IsFinite(u.Position[i].Y), $"{at}: slot {i} position not finite");
            Assert.InRange(u.Cargo[i], 0, s.W.Data.CarryOf(u.TypeId[i]));
            if (u.QueuedGather[i])
            {
                Assert.True(EconomySystem.OnLoop(u, i) && u.QueueCount[i] > 0, $"{at}: slot {i} carries the bit off a loop or with an empty queue");
                if (i == s.I && oneTripNode.Generation != 0)
                    Assert.True(u.GatherNode[i] == oneTripNode, $"{at}: the one-trip worker moved to another node");
            }
        }
    }

    /// <summary>
    /// The Gather on B at every place 0-7 of an 8-order Shift queue (the rest Moves), given to an idle worker: placed before the
    /// last, exactly one full load leaves B and the queue runs to its end; placed last, it loops (two or more loads).
    /// </summary>
    [Theory]
    [MemberData(nameof(Workers))]
    public void TheGather_AtEveryPlaceInAQueueOfEight_MakesOneTrip_OrLoopsWhenLast(string workerId, bool overlapOff)
    {
        Assert.Equal(8, OrderConstants.QueueCapacity);
        for (int place = 0; place < 8; place++)
        {
            Scene s = Make(workerId, overlapOff);
            int bBefore = s.Left(s.NodeB), goldBefore = s.Gathered;
            for (int k = 0; k < 8; k++)
                s.Sim.Enqueue(k == place ? Command.Gather(0, s.Worker, CellOf(s, s.NodeB), queued: true) : Command.Move(0, s.Worker, Point(s, k), queued: true));
            Apply(s.Sim);
            Vector2 last = Point(s, 7);
            int ticks = 0;
            bool done = false;
            for (; ticks < 12000 && !done; ticks++)
            {
                s.Sim.Tick();
                Invariants(s, s.NodeB, $"{workerId} place {place} tick {s.Sim.TickNumber}");
                if (place < 7)
                    done = s.U.QueueCount[s.I] == 0 && !EconomySystem.OnLoop(s.U, s.I) && s.U.State[s.I] == UnitState.Idle
                        && Vector2.Distance(s.U.Position[s.I], last) < 3f;
                else done = bBefore - s.Left(s.NodeB) >= 3 * s.Carry;
            }
            output.WriteLine($"{workerId} overlapOff={overlapOff} place {place}: {ticks} ticks, B gave {bBefore - s.Left(s.NodeB)}, gathered {s.Gathered - goldBefore}, carry {s.Carry}");
            Assert.True(done, $"{workerId} place {place}: the queue never ran out ({ticks} ticks, queue {s.U.QueueCount[s.I]}, state {s.U.State[s.I]})");
            if (place < 7)
            {
                Assert.Equal(s.Carry, bBefore - s.Left(s.NodeB));
                Assert.Equal(s.Carry, s.Gathered - goldBefore);
                Assert.False(s.U.QueuedGather[s.I]);
            }
            else Assert.True(EconomySystem.OnLoop(s.U, s.I), "the last Gather stopped looping");
        }
    }

    /// <summary>
    /// A worker looping on A gets Shift "Gather B, Move" on every tick of one trip (walking out, working, walking back, the
    /// delivery tick): it finishes the trip in hand (at most one more load from A), makes exactly one full trip at B, then the
    /// Move starts; never two loads from B, never C.
    /// </summary>
    [Theory]
    [Trait("Category", "Stress")] // every tick x every worker x overlap: minutes in Debug; run in Release with the Stress category
    [MemberData(nameof(Workers))]
    public void QueuedBehindALoop_AtEveryTickOfATrip_OneTripAtB_ThenTheMove(string workerId, bool overlapOff)
    {
        // Measure one trip: the ticks between two deliveries at A.
        Scene probe = Make(workerId, overlapOff);
        probe.Sim.Enqueue(Command.Gather(0, probe.Worker, CellOf(probe, probe.NodeA)));
        Apply(probe.Sim);
        var deliveries = new List<int>();
        for (int k = 0; k < 6000 && deliveries.Count < 3; k++)
        {
            int g = probe.Gathered;
            probe.Sim.Tick();
            if (probe.Gathered != g) deliveries.Add(probe.Sim.TickNumber);
        }
        Assert.Equal(3, deliveries.Count);
        int first = deliveries[0], trip = deliveries[1] - deliveries[0];
        int worst = 0;
        for (int offset = 0; offset <= trip; offset++)
        {
            Scene s = Make(workerId, overlapOff);
            s.Sim.Enqueue(Command.Gather(0, s.Worker, CellOf(s, s.NodeA)));
            Apply(s.Sim);
            while (s.Sim.TickNumber < first + offset) s.Sim.Tick();
            int aBefore = s.Left(s.NodeA), bBefore = s.Left(s.NodeB), cBefore = s.Left(s.NodeC);
            Vector2 target = Point(s, 3);
            s.Sim.Enqueue(Command.Gather(0, s.Worker, CellOf(s, s.NodeB), queued: true));
            s.Sim.Enqueue(Command.Move(0, s.Worker, target, queued: true));
            int started = -1;
            for (int k = 0; k < 8000 && started < 0; k++)
            {
                s.Sim.Tick();
                Invariants(s, s.NodeB, $"{workerId} offset {offset} tick {s.Sim.TickNumber}");
                if (s.U.QueueCount[s.I] == 0 && !EconomySystem.OnLoop(s.U, s.I) && s.U.State[s.I] == UnitState.Moving
                    && Vector2.Distance(s.U.Goal[s.I], target) < 0.01f) started = k;
            }
            Assert.True(started >= 0, $"{workerId} offset {offset}: the Move never started");
            worst = Math.Max(worst, started);
            Assert.True(aBefore - s.Left(s.NodeA) <= s.Carry, $"{workerId} offset {offset}: more than the trip in hand from A ({aBefore - s.Left(s.NodeA)})");
            Assert.Equal(s.Carry, bBefore - s.Left(s.NodeB));
            Assert.Equal(cBefore, s.Left(s.NodeC));
            Assert.False(s.U.QueuedGather[s.I]);
        }
        output.WriteLine($"{workerId} overlapOff={overlapOff}: trip {trip} ticks, every offset 0..{trip} one trip at B; slowest Move start {worst} ticks after the order");
    }

    /// <summary>
    /// A save, a load and a save again at every tick of the one trip (from before the pop to past the Move), each continued
    /// on the loaded copy, against an uninterrupted twin: hash equal on every tick, the save bytes of the copy equal the
    /// original's, the bit and the swing ends equal.
    /// </summary>
    [Theory]
    [Trait("Category", "Stress")] // every tick x every worker x overlap: minutes in Debug; run in Release with the Stress category
    [MemberData(nameof(Workers))]
    public void ASaveLoadSave_AtEveryTickOfTheTrip_FollowsTheTwin(string workerId, bool overlapOff)
    {
        GameData data = DataFor(overlapOff);
        Scene live = Make(workerId, overlapOff), chain = Make(workerId, overlapOff);
        foreach (Scene s in new[] { live, chain })
        {
            s.Sim.Enqueue(Command.Gather(0, s.Worker, CellOf(s, s.NodeA)));
            Apply(s.Sim);
            for (int k = 0; k < 40; k++) s.Sim.Tick();
            s.Sim.Enqueue(Command.Gather(0, s.Worker, CellOf(s, s.NodeB), queued: true));
            s.Sim.Enqueue(Command.Move(0, s.Worker, Point(s, 2), queued: true));
        }
        Simulation c = chain.Sim;
        int bitTicks = 0;
        for (int k = 0; k < 1500; k++)
        {
            byte[] bytes = SaveTestRun.Save(c);
            Simulation loaded = SaveTestRun.Load(data, bytes);
            Assert.Equal(bytes, SaveTestRun.Save(loaded));
            c = loaded;
            live.Sim.Tick();
            c.Tick();
            Assert.Equal(live.Sim.StateHash(), c.StateHash());
            Assert.Equal(live.U.QueuedGather, c.World.Units.QueuedGather);
            if (live.U.QueuedGather[live.I]) bitTicks++;
        }
        output.WriteLine($"{workerId} overlapOff={overlapOff}: 1500 save-load-save ticks, the bit set on {bitTicks}");
        Assert.True(bitTicks > 0, "the chain never held the bit");
        Assert.Equal(live.Gathered, c.World.GatheredGold[0]);
    }

    /// <summary>
    /// Two workers on B: one loops on it, the other is queued "Gather B, Move" from the Keep; B holds 1 to 3 loads, the second
    /// worker's order lands at several ticks. The queued worker never stands on another node, takes at most a load from B, and
    /// its Move starts. Then the same with B razed under it while it walks out (nothing carried: the Move at once).
    /// </summary>
    [Theory]
    [MemberData(nameof(Workers))]
    public void TwoWorkersOnOneNode_TheOtherEmptiesItMidTrip_TheQueueGoesOn(string workerId, bool overlapOff)
    {
        GameData data = DataFor(overlapOff);
        int laborer = data.FindUnit("malazan_laborer");
        int carry = data.CarryOf(data.FindUnit(workerId));
        int runs = 0, partial = 0, empty = 0;
        for (int amount = 1; amount <= 3 * carry; amount += Math.Max(1, carry / 3))
        for (int delay = 0; delay < 120; delay += 17)
        {
            Scene s = Make(workerId, overlapOff, bAmount: amount);
            EntityHandle other = CombatScenes.Place(s.Sim, 0, laborer, GatherMaps.At(s.Sim, 26, 12));
            s.Sim.Enqueue(Command.Gather(0, other, CellOf(s, s.NodeB)));
            Apply(s.Sim);
            for (int k = 0; k < delay; k++) s.Sim.Tick();
            if (!s.W.Resources.IsAlive(s.NodeB)) continue;
            int goldBefore = s.Gathered;
            Vector2 target = Point(s, 5);
            s.Sim.Enqueue(Command.Gather(0, s.Worker, CellOf(s, s.NodeB), queued: true));
            s.Sim.Enqueue(Command.Move(0, s.Worker, target, queued: true));
            int started = -1, maxCargo = 0;
            for (int k = 0; k < 8000 && started < 0; k++)
            {
                s.Sim.Tick();
                Invariants(s, s.NodeB, $"{workerId} amount {amount} delay {delay} tick {s.Sim.TickNumber}");
                maxCargo = Math.Max(maxCargo, s.U.Cargo[s.I]);
                if (s.U.QueueCount[s.I] == 0 && !EconomySystem.OnLoop(s.U, s.I) && s.U.State[s.I] == UnitState.Moving
                    && Vector2.Distance(s.U.Goal[s.I], target) < 0.01f) started = k;
            }
            Assert.True(started >= 0, $"{workerId} amount {amount} delay {delay}: the Move never started (state {s.U.State[s.I]}, cargo {s.U.Cargo[s.I]}, bit {s.U.QueuedGather[s.I]})");
            Assert.Equal(0, s.U.Cargo[s.I]); // what it took was delivered before it went on
            runs++;
            if (maxCargo == 0) empty++;
            else if (maxCargo < carry) partial++;
        }
        output.WriteLine($"{workerId} overlapOff={overlapOff}: {runs} runs, {partial} with a part load, {empty} with nothing carried");
        Assert.True(runs > 0);
    }

    /// <summary>The node razed (its last unit taken by hand) on every tick of the walk out: nothing carried, so the Move starts at once (within a tick or two), the worker never goes to C.</summary>
    [Theory]
    [MemberData(nameof(Workers))]
    public void TheNodeGone_OnEveryTickOfTheWalkOut_TheMoveStartsAtOnce(string workerId, bool overlapOff)
    {
        for (int at = 1; at < 200; at += 3)
        {
            Scene s = Make(workerId, overlapOff);
            int cBefore = s.Left(s.NodeC);
            Vector2 target = Point(s, 4);
            s.Sim.Enqueue(Command.Gather(0, s.Worker, CellOf(s, s.NodeB), queued: true));
            s.Sim.Enqueue(Command.Move(0, s.Worker, target, queued: true));
            Apply(s.Sim);
            int k = 0;
            for (; k < at && s.U.Cargo[s.I] == 0 && s.U.State[s.I] == UnitState.Moving; k++) s.Sim.Tick();
            if (s.U.Cargo[s.I] != 0 || !s.U.QueuedGather[s.I]) continue;
            s.W.Resources.Take(s.NodeB, int.MaxValue);
            int started = -1;
            for (int j = 0; j < 50 && started < 0; j++)
            {
                s.Sim.Tick();
                Invariants(s, default, $"{workerId} at {at}");
                if (!EconomySystem.OnLoop(s.U, s.I) && s.U.QueueCount[s.I] == 0 && Vector2.Distance(s.U.Goal[s.I], target) < 0.01f) started = j;
            }
            Assert.True(started >= 0 && started <= 1, $"{workerId} at {at}: the Move started {started} ticks after the node went");
            Assert.Equal(cBefore, s.Left(s.NodeC));
        }
    }
}
