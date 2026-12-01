using System.Numerics;
using Rts.Sim.Commands;
using Rts.Sim.Data;
using Rts.Sim.Economy;
using Rts.Sim.Entities;
using Rts.Sim.Tests.Save;
using Xunit.Abstractions;
using static Rts.Sim.Tests.GatherMaps;
using static Rts.Sim.Tests.ResourceMaps;

namespace Rts.Sim.Tests;

/// <summary>
/// M6-S18 item A (BUG-1490, docs/01 2026-11-15 (c) item 2 and 2026-11-30 (b) (2); docs/02 "Queued orders (Shift)"; docs/03
/// "Implementation (M6-S18)"): a Gather that starts from the order queue with at least one order behind it makes exactly one
/// trip wherever the worker stands when it starts (walk to the node, fill up, walk back, deliver), then the queue goes on. The
/// rule rides one saved, hashed bit per unit (<see cref="UnitStore.QueuedGather"/>). Criteria 1-4 of the brief.
/// </summary>
public class GatherQueueTripTests(ITestOutputHelper output)
{
    // 48 x 24 flat map, one player: a Keep on cells 8-11 x 8-11; gold mine A at (18, 9); node B where the row puts it (far:
    // (28, 9); beside the Keep: (12, 9), flush on its east face); a third mine C at (28, 14) for the rows that need one.
    private const int KeepX = 8, KeepY = 8;

    private sealed class Scene
    {
        public required Simulation Sim;
        public required EntityHandle Worker, Keep, NodeA, NodeB;
        public EntityHandle NodeC;
        public int I => Worker.Index;
        public World W => Sim.World;
        public UnitStore U => Sim.World.Units;
        public int Carry => Sim.World.Data.CarryOf(U.TypeId[I]);
        public int Gathered => Sim.World.GatheredGold[0];
    }

    private static Scene Make(int bx = 28, int by = 9, int bAmount = 2500, bool nodeC = false, Vector2? workerAt = null)
    {
        Simulation sim = BuildMaps.NewSim(Flat(48, 24), units: 16, players: 1);
        World w = sim.World;
        EntityHandle a = Spawn(w, Mine, 18, 9, 2500);
        EntityHandle b = Spawn(w, Mine, bx, by, bAmount);
        EntityHandle c = nodeC ? Spawn(w, Mine, 28, 14, 2500) : default;
        EntityHandle worker = CombatScenes.Place(sim, 0, Laborer, workerAt ?? At(sim, 14, 9));
        EntityHandle keep = Building(sim, KeepX, KeepY);
        BuildMaps.Give(sim, 0, 1000, 1000);
        return new Scene { Sim = sim, Worker = worker, Keep = keep, NodeA = a, NodeB = b, NodeC = c };
    }

    private static Vector2 CellOf(Scene s, EntityHandle node)
    {
        int cell = s.W.Resources.Cell[node.Index], width = s.W.NavGrid.Width;
        return s.W.NavGrid.CellCenter(cell % width, cell / width);
    }

    private static Vector2 Target(Scene s) => At(s.Sim, 30, 21);

    private static void ApplyPending(Simulation sim)
    {
        while (sim.PendingCommandCount > 0) sim.Tick();
    }

    /// <summary>Puts the worker on node A's loop and ticks until it works there with part of a load.</summary>
    private static void WorkAtA(Scene s)
    {
        s.Sim.Enqueue(Command.Gather(0, s.Worker, CellOf(s, s.NodeA)));
        ApplyPending(s.Sim);
        for (int k = 0; k < 3000 && !(s.U.State[s.I] == UnitState.Gathering && s.U.Cargo[s.I] > 0); k++) s.Sim.Tick();
        Assert.True(s.U.State[s.I] == UnitState.Gathering && s.U.Cargo[s.I] > 0, "never worked at A");
    }

    private bool MoveStarted(Scene s) =>
        !EconomySystem.OnLoop(s.U, s.I) && s.U.QueueCount[s.I] == 0 && s.U.State[s.I] == UnitState.Moving
        && Vector2.Distance(s.U.Goal[s.I], Target(s)) < 0.01f;

    /// <summary>What a run saw: the deliveries (amounts, ticks), the tick the queued Move started, and the ticks the bit was set.</summary>
    private sealed record Trip(List<(int Tick, int Amount)> Deliveries, int MoveStartedAt, int BitTicks, int BitSetAt);

    /// <summary>Ticks until the queued Move has started (or <paramref name="max"/>), checking on every tick that the bit is only ever set on a loop with an order behind it.</summary>
    private Trip RunToTheMove(Scene s, int max = 6000)
    {
        var deliveries = new List<(int, int)>();
        int started = -1, bitTicks = 0, bitSetAt = -1;
        for (int k = 0; k < max && started < 0; k++)
        {
            int before = s.Gathered;
            s.Sim.Tick();
            if (s.Gathered != before) deliveries.Add((s.Sim.TickNumber, s.Gathered - before));
            if (s.U.QueuedGather[s.I])
            {
                bitTicks++;
                if (bitSetAt < 0) bitSetAt = s.Sim.TickNumber;
                Assert.True(EconomySystem.OnLoop(s.U, s.I) && s.U.QueueCount[s.I] > 0, $"tick {s.Sim.TickNumber}: the bit off a loop or with an empty queue");
            }
            if (MoveStarted(s)) started = s.Sim.TickNumber;
        }
        output.WriteLine($"deliveries {string.Join(", ", deliveries)}; the Move started at {started}; the bit set from {bitSetAt} for {bitTicks} ticks");
        return new Trip(deliveries, started, bitTicks, bitSetAt);
    }

    /// <summary>Queues "Gather <paramref name="node"/>, then Move" (Shift) on the worker and applies it.</summary>
    private static void QueueGatherThenMove(Scene s, EntityHandle node)
    {
        s.Sim.Enqueue(Command.Gather(0, s.Worker, CellOf(s, node), queued: true));
        s.Sim.Enqueue(Command.Move(0, s.Worker, Target(s), queued: true));
        ApplyPending(s.Sim);
    }

    private static bool InReachOf(Scene s, EntityHandle node)
    {
        ResourceDef def = s.W.Data.Resources[s.W.Resources.TypeId[node.Index]];
        return EconomySystem.InReach(s.W.NavGrid, s.U.Position[s.I], s.W.Resources.Cell[node.Index], def.FootprintWidth, def.FootprintHeight);
    }

    /// <summary>
    /// Criterion 1, the bug file's first start: the Gather on B pops at the Keep, out of reach of B (B far east), with nothing
    /// carried. One whole trip at B (a full load delivered), then the Move starts in the phase 7 of that delivery's tick. On
    /// the base the loop ended the tick after the pop and the Move started with one delivery (A's).
    /// </summary>
    [Fact]
    public void PoppedOutOfReach_WalkingOutEmpty_MakesOneTripAtB_ThenMoves()
    {
        Scene s = Make();
        WorkAtA(s);
        int bBefore = s.W.Resources.Remaining[s.NodeB.Index];
        QueueGatherThenMove(s, s.NodeB);
        Trip trip = RunToTheMove(s);
        Assert.Equal(2, trip.Deliveries.Count); // A's load, then B's
        Assert.All(trip.Deliveries, d => Assert.Equal(s.Carry, d.Amount));
        Assert.Equal(bBefore - s.Carry, s.W.Resources.Remaining[s.NodeB.Index]);
        Assert.Equal(trip.Deliveries[1].Tick, trip.MoveStartedAt);
        Assert.Equal(trip.Deliveries[0].Tick, trip.BitSetAt); // popped in the phase 7 of A's delivery tick
        Assert.False(s.U.QueuedGather[s.I]);
    }

    /// <summary>
    /// Criterion 1, the second start: B flush beside the Keep, so the Gather pops in reach of B. One whole trip at B, then the
    /// Move (the base did the same here, BUG-1490 case 2: QA's pin of it is re-stated to the rule); the bit holds from the pop
    /// to the delivery.
    /// </summary>
    [Fact]
    public void PoppedInReachOfB_MakesOneTripAtB_ThenMoves()
    {
        Scene s = Make(bx: 12, by: 9);
        WorkAtA(s);
        QueueGatherThenMove(s, s.NodeB);
        int popped = -1;
        bool inReachAtPop = false;
        var deliveries = new List<int>();
        for (int k = 0; k < 6000 && !MoveStarted(s); k++)
        {
            int before = s.Gathered;
            s.Sim.Tick();
            if (s.Gathered != before) deliveries.Add(s.Gathered - before);
            if (popped < 0 && s.U.GatherNode[s.I] == s.NodeB)
            {
                popped = s.Sim.TickNumber;
                inReachAtPop = InReachOf(s, s.NodeB);
                Assert.True(s.U.QueuedGather[s.I], "the popped Gather with a Move behind it does not carry the bit");
            }
        }
        Assert.True(popped > 0 && inReachAtPop, "the Gather did not pop in reach of B");
        Assert.True(MoveStarted(s));
        Assert.Equal(new[] { s.Carry, s.Carry }, deliveries);
        Assert.False(s.U.QueuedGather[s.I]);
    }

    /// <summary>
    /// Criterion 1, the third start: an Idle worker with nothing carried standing within <see cref="EconomyConstants.Reach"/>
    /// of B's footprint (far from the Keep) is given "Gather B, then Move" with Shift: the Gather pops in the phase 7 of the
    /// apply tick, in reach, with the Move behind it. One trip, then the Move.
    /// </summary>
    [Fact]
    public void PoppedEmptyWithinReachOfB_MakesOneTrip_ThenMoves()
    {
        // B at (28, 9) covers x 56-60 m, y 18-22 m: the worker stands 1 m left of its west face.
        Scene s = Make(workerAt: new Vector2(28 * 2f - 1f, 9 * 2f + 2f));
        Assert.True(InReachOf(s, s.NodeB), "precondition: within Reach of B");
        int bBefore = s.W.Resources.Remaining[s.NodeB.Index];
        QueueGatherThenMove(s, s.NodeB);
        Assert.True(s.U.QueuedGather[s.I] && s.U.GatherNode[s.I] == s.NodeB && s.U.Cargo[s.I] == 0);
        Trip trip = RunToTheMove(s);
        Assert.Single(trip.Deliveries);
        Assert.Equal(s.Carry, trip.Deliveries[0].Amount);
        Assert.Equal(bBefore - s.Carry, s.W.Resources.Remaining[s.NodeB.Index]);
        Assert.Equal(trip.Deliveries[0].Tick, trip.MoveStartedAt);
    }

    /// <summary>
    /// Criterion 2, the node runs out before the load is full: B holds half a load. The worker takes what is there, carries it
    /// to the Keep, delivers it and the Move starts; it is never moved to mine C beside B (the depleted-node rule is not run
    /// for the one trip).
    /// </summary>
    [Fact]
    public void TheNodeRunsOutMidFill_DeliversWhatItCarries_ThenMoves_NeverTakesAnotherNode()
    {
        Scene s = Make(bAmount: Math.Max(1, TestSim.Data.Rules.WorkerCarry / 2), nodeC: true);
        int half = s.W.Resources.Remaining[s.NodeB.Index];
        Assert.True(half < s.Carry);
        WorkAtA(s);
        int cBefore = s.W.Resources.Remaining[s.NodeC.Index];
        QueueGatherThenMove(s, s.NodeB);
        bool onC = false;
        var deliveries = new List<int>();
        for (int k = 0; k < 6000 && !MoveStarted(s); k++)
        {
            int before = s.Gathered;
            s.Sim.Tick();
            if (s.Gathered != before) deliveries.Add(s.Gathered - before);
            onC |= s.U.GatherNode[s.I] == s.NodeC;
        }
        Assert.True(MoveStarted(s));
        Assert.False(onC, "the worker was moved to node C");
        Assert.False(s.W.Resources.IsAlive(s.NodeB));
        Assert.Equal(new[] { s.Carry, half }, deliveries);
        Assert.Equal(cBefore, s.W.Resources.Remaining[s.NodeC.Index]);
    }

    /// <summary>Criterion 2, the node gone on arrival with nothing carried: the queue goes on at once, nothing delivered, no other node taken.</summary>
    [Fact]
    public void TheNodeGoneOnArrival_NothingCarried_TheMoveStartsAtOnce()
    {
        Scene s = Make(nodeC: true);
        WorkAtA(s);
        QueueGatherThenMove(s, s.NodeB);
        UnitStore u = s.U;
        // Walk out until the worker is about to arrive (within 3 m of B's footprint), then take B away.
        for (int k = 0; k < 3000 && !(u.QueuedGather[s.I] && u.Cargo[s.I] == 0 && DistanceToB(s) < 3f); k++) s.Sim.Tick();
        Assert.True(u.QueuedGather[s.I] && u.State[s.I] == UnitState.Moving && DistanceToB(s) < 3f, "never walked out to B with the bit");
        int gathered = s.Gathered;
        s.W.Resources.Take(s.NodeB, int.MaxValue);
        Assert.False(s.W.Resources.IsAlive(s.NodeB));
        int removed = s.Sim.TickNumber;
        for (int k = 0; k < 3 && !MoveStarted(s); k++) s.Sim.Tick();
        Assert.True(MoveStarted(s), "the Move did not start at once");
        Assert.Equal(removed + 1, s.Sim.TickNumber);
        Assert.Equal(gathered, s.Gathered);
        Assert.False(u.QueuedGather[s.I]);
    }

    private static float DistanceToB(Scene s) =>
        DistanceToFootprint(s.W.NavGrid, s.U.Position[s.I], s.W.Resources.Cell[s.NodeB.Index], 2, 2);

    /// <summary>
    /// Criterion 2, no finished drop-off: the Keep is razed while the worker walks out on its one trip and a Keep site stands
    /// elsewhere. It fills up and waits with the load (M6-SH2), the queue waiting with it (on its loop, the Move still
    /// queued) for 400 ticks; once the site is finished it walks there, delivers, and the Move starts in the phase 7 of the
    /// delivery tick.
    /// </summary>
    [Fact]
    public void NoFinishedDropOff_TheQueueWaitsWithTheLoad_ThenGoesOnAtTheDelivery()
    {
        Scene s = Make();
        WorkAtA(s);
        QueueGatherThenMove(s, s.NodeB);
        UnitStore u = s.U;
        for (int k = 0; k < 3000 && !(u.QueuedGather[s.I] && u.Cargo[s.I] == 0); k++) s.Sim.Tick();
        Assert.True(u.QueuedGather[s.I]);
        BuildingStore b = s.W.Buildings;
        b.Damage(s.Keep, int.MaxValue);
        Assert.False(b.IsAlive(s.Keep));
        Assert.True(b.Spawn(0, Keep, 16 * s.W.NavGrid.Width + 36, out EntityHandle site, site: true));
        for (int k = 0; k < 3000 && u.Cargo[s.I] < s.Carry; k++) s.Sim.Tick();
        Assert.Equal(s.Carry, u.Cargo[s.I]);
        int gathered = s.Gathered;
        for (int k = 0; k < 400; k++)
        {
            s.Sim.Tick();
            Assert.True(EconomySystem.OnLoop(u, s.I) && u.QueuedGather[s.I], $"tick {s.Sim.TickNumber}: left the loop without a delivery");
            Assert.Equal(1, u.QueueCount[s.I]);
            Assert.Equal(s.Carry, u.Cargo[s.I]);
        }
        Assert.Equal(gathered, s.Gathered);
        b.SetWork(site.Index, b.WorkNeeded(b.TypeId[site.Index]));
        Assert.False(b.UnderConstruction[site.Index]);
        Trip trip = RunToTheMove(s);
        Assert.Single(trip.Deliveries);
        Assert.Equal(s.Carry, trip.Deliveries[0].Amount);
        Assert.Equal(trip.Deliveries[0].Tick, trip.MoveStartedAt);
    }

    public enum Clear { PlainMove, Stop, Death }

    /// <summary>Criterion 2: a plain (not Shift) order, a Stop and the worker's death each clear the bit; a unit spawned into the slot starts without it.</summary>
    [Theory]
    [InlineData(Clear.PlainMove)]
    [InlineData(Clear.Stop)]
    [InlineData(Clear.Death)]
    public void APlainOrder_AStop_OrADeath_ClearsTheBit(Clear how)
    {
        Scene s = Make();
        WorkAtA(s);
        QueueGatherThenMove(s, s.NodeB);
        UnitStore u = s.U;
        for (int k = 0; k < 3000 && !u.QueuedGather[s.I]; k++) s.Sim.Tick();
        for (int k = 0; k < 20; k++) s.Sim.Tick(); // well into the walk out
        Assert.True(u.QueuedGather[s.I] && EconomySystem.OnLoop(u, s.I));
        switch (how)
        {
            case Clear.PlainMove:
                s.Sim.Enqueue(Command.Move(0, s.Worker, At(s.Sim, 4, 20)));
                ApplyPending(s.Sim);
                Assert.Equal(UnitState.Moving, u.State[s.I]);
                break;
            case Clear.Stop:
                s.Sim.Enqueue(Command.Stop(0, s.Worker));
                ApplyPending(s.Sim);
                Assert.Equal(UnitState.Idle, u.State[s.I]);
                break;
            case Clear.Death:
                u.Free(s.Worker);
                Assert.False(u.Alive[s.I]);
                Assert.False(u.QueuedGather[s.I]);
                EntityHandle again = CombatScenes.Place(s.Sim, 0, Laborer, At(s.Sim, 14, 9));
                Assert.Equal(s.I, again.Index);
                break;
        }
        Assert.False(u.QueuedGather[s.I]);
        Assert.Equal(0, u.QueueCount[s.I]);
        Assert.False(EconomySystem.OnLoop(u, s.I));
    }

    /// <summary>Criterion 2: a Gather that is last in the queue loops as today (no bit): two or more loads from B, still on B's loop.</summary>
    [Fact]
    public void AGatherLastInTheQueue_LoopsAsBefore()
    {
        Scene s = Make();
        WorkAtA(s);
        s.Sim.Enqueue(Command.Gather(0, s.Worker, CellOf(s, s.NodeB), queued: true));
        ApplyPending(s.Sim);
        int bBefore = s.W.Resources.Remaining[s.NodeB.Index];
        for (int k = 0; k < 4000; k++)
        {
            s.Sim.Tick();
            Assert.False(s.U.QueuedGather[s.I], $"tick {s.Sim.TickNumber}: the last Gather carries the bit");
        }
        Assert.True(EconomySystem.OnLoop(s.U, s.I));
        Assert.Equal(s.NodeB, s.U.GatherNode[s.I]);
        Assert.True(bBefore - s.W.Resources.Remaining[s.NodeB.Index] >= 2 * s.Carry, "fewer than two loads from B");
    }

    /// <summary>Criterion 2: two queued Gathers in a row then a Move: one trip at B, one at C, then the Move (A's load, B's, C's).</summary>
    [Fact]
    public void TwoQueuedGathersInARow_MakeOneTripEach_ThenTheMove()
    {
        Scene s = Make(nodeC: true);
        WorkAtA(s);
        int b0 = s.W.Resources.Remaining[s.NodeB.Index], c0 = s.W.Resources.Remaining[s.NodeC.Index];
        s.Sim.Enqueue(Command.Gather(0, s.Worker, CellOf(s, s.NodeB), queued: true));
        s.Sim.Enqueue(Command.Gather(0, s.Worker, CellOf(s, s.NodeC), queued: true));
        s.Sim.Enqueue(Command.Move(0, s.Worker, Target(s), queued: true));
        ApplyPending(s.Sim);
        Trip trip = RunToTheMove(s);
        Assert.Equal(3, trip.Deliveries.Count);
        Assert.All(trip.Deliveries, d => Assert.Equal(s.Carry, d.Amount));
        Assert.Equal(b0 - s.Carry, s.W.Resources.Remaining[s.NodeB.Index]);
        Assert.Equal(c0 - s.Carry, s.W.Resources.Remaining[s.NodeC.Index]);
        Assert.Equal(trip.Deliveries[2].Tick, trip.MoveStartedAt);
    }

    /// <summary>
    /// Criterion 3: the one trip of the first start, saved at every tick from the queue's apply to the Move's start, each save
    /// loaded and continued: state hash at every later tick equal to the uninterrupted run, the same deliveries, and the Move
    /// started on the same tick. Save, load, save is byte for byte.
    /// </summary>
    [Fact]
    public void ASaveAtEveryTickOfTheTrip_LoadedAndContinued_EqualsTheUninterruptedRun()
    {
        Scene s = Make();
        WorkAtA(s);
        QueueGatherThenMove(s, s.NodeB);
        int start = s.Sim.TickNumber;
        var saves = new List<byte[]>();
        var hashes = new List<ulong>();
        var gathered = new List<int>();
        int started = -1;
        for (int k = 0; k < 6000; k++)
        {
            saves.Add(SaveTestRun.Save(s.Sim));
            s.Sim.Tick();
            hashes.Add(s.Sim.StateHash());
            gathered.Add(s.Gathered);
            if (started < 0 && MoveStarted(s)) started = s.Sim.TickNumber;
            if (started >= 0 && s.Sim.TickNumber >= started + 20) break;
        }
        Assert.True(started > 0);
        int end = s.Sim.TickNumber;
        int withBit = 0;
        for (int k = 0; k < saves.Count; k++)
        {
            Simulation loaded = SaveTestRun.Load(TestSim.Data, saves[k]);
            if (loaded.World.Units.QueuedGather[s.I]) withBit++;
            if (k % 25 == 0) Assert.Equal(saves[k], SaveTestRun.Save(loaded));
            for (int t = start + k; t < end; t++)
            {
                loaded.Tick();
                int at = t - start;
                Assert.True(hashes[at] == loaded.StateHash(), $"saved at tick {start + k}: diverged at tick {loaded.TickNumber}");
                Assert.Equal(gathered[at], loaded.World.GatheredGold[0]);
            }
        }
        output.WriteLine($"{saves.Count} saves from tick {start} to {end}, {withBit} with the bit set; the Move started at {started}");
        Assert.True(withBit > 50, $"only {withBit} saves were taken with the bit set");
    }

    /// <summary>
    /// Criterion 4: the bit is in the state hash and only when set: setting it on a unit moves the hash, clearing it gives the
    /// hash back (a unit without it hashes as before the field: the pinned matches and the golden replay are unedited).
    /// </summary>
    [Fact]
    public void TheBit_MovesTheHashWhenSet_AndAWorldWithoutItHashesAsBefore()
    {
        Scene s = Make();
        WorkAtA(s);
        ulong before = s.Sim.StateHash();
        s.U.QueuedGather[s.I] = true;
        ulong set = s.Sim.StateHash();
        s.U.QueuedGather[s.I] = false;
        Assert.NotEqual(before, set);
        Assert.Equal(before, s.Sim.StateHash());
    }

    /// <summary>
    /// Determinism: the M6-S11 order stream (Gathers queued mid-queue among every other kind) on two sims of the same seed,
    /// 4,000 ticks: equal hashes every tick, and the bit was set on some worker for many ticks (the rule ran).
    /// </summary>
    [Fact]
    public void AQueuedGatherMatch_TwoRuns_HashAlike_AndTheBitRuns()
    {
        GatherQueueScene a = GatherQueueScene.Create(18), b = GatherQueueScene.Create(18);
        int bitTicks = 0;
        for (int t = 0; t < 4000; t++)
        {
            a.Issue(t);
            b.Issue(t);
            a.Sim.Tick();
            b.Sim.Tick();
            Assert.True(a.Sim.StateHash() == b.Sim.StateHash(), $"diverged at tick {a.Sim.TickNumber}");
            UnitStore u = a.Sim.World.Units;
            for (int i = 0; i < u.Capacity; i++)
                if (u.Alive[i] && u.QueuedGather[i]) bitTicks++;
        }
        output.WriteLine($"worker-ticks with the bit: {bitTicks}");
        Assert.True(bitTicks > 100, $"the bit was set for only {bitTicks} worker-ticks");
    }
}
