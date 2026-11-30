using System;
using Rts.Sim.Data;
using Rts.Sim.Economy;

namespace Rts.Sim.Ai;

/// <summary>
/// Walks the build order of the AI's picked <c>ai.json</c> opening (M5-8a) (M5-2, docs/03 "Implementation (M5-2)", the executor's semantics the data
/// track writes against). Every think, every step whose trigger has been reached and that is not complete is worked, in
/// file order, at most one command per step: steps run side by side.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>A step is due from the first think its trigger holds (<c>time</c>: the tick number reaches it; <c>workers</c>: the
/// player's live workers; <c>pop</c>: its population, half-pop) and stays due. BUG-1050: while the AI spends down
/// (<see cref="AiPlayer.SpendingDown"/>), the first <c>time</c> step not yet due comes due at that think, one a think. Its first command waits
/// <c>buildOrderSlack</c> after that (an <c>expand</c> also waits for <c>expandAfter</c>).</item>
/// <item><c>train</c>: <c>count</c> Train commands accepted over the step's life, one per think; <c>build</c>,
/// <c>research</c> and <c>expand</c>: complete on the first accepted command (a research also once the tech is researched or
/// queued by anyone). D15 C (M5-4f): a <c>build</c> step of the faction's House is complete, no command sent, once the
/// player's population cap is the hard cap (<c>popCap</c>). M8-4: likewise a <c>train</c> step whose type is at its
/// <c>maxAlive</c> (<see cref="AiPlayer.AtUnitLimit"/>).</item>
/// <item>A command is judged at the first think after it applied (<see cref="PendingOrder"/>); until then the step sends
/// nothing. A refused one is sent again at a later think (a refused Build's anchor gets a retry mark, so the site search moves
/// on); a step that can't act (no gold, no site, no building, no worker) simply waits (one whose site search found nothing
/// waits <see cref="NoSiteRetryThinks"/> thinks before it searches again, BUG-0791; one stopped before any search, its
/// requires unmet or the building store full, doesn't wait, BUG-0910). Never more than one command per step
/// per think, so a refusal is retried, not spammed.</item>
/// <item><c>build</c> searches round the player's Town Hall (a camp round the known tree nearest it); <c>expand</c> places a
/// Town Hall round the known gold mine nearest the player's hall with no own or seen hall within
/// <see cref="AiRulesDef.ExpandReachCells"/>, else waits.</item>
/// <item>M5-4d slice 2, <b>rebuilding</b> (docs/03 "Implementation (M5-4d slice 2)"): before the steps, a <c>build</c> step
/// done whose type the player now holds fewer of (sites included) than its done <c>build</c> steps of that type comes due
/// again, the newest such step a type a think (<see cref="ReopenLost"/>); and with no Town Hall and a worker alive the hall
/// comes first (<see cref="HallFirst"/>): no step is worked while it is sent, in flight or banked for.</item>
/// <item>M7-8 (Request 55, docs/03 "Implementation (M7-8)"): a step's two switches. <c>throughReserve</c> (train steps):
/// its Trains are paid from the whole bank, through an earlier step's reserve. <c>noReserve</c> (build / research /
/// expand steps): it is never the think's reserved step; the next reservable step in file order may be. Both off: as before.</item>
/// <item>M6-SH4 (BUG-1933, docs/01 2026-11-29 (b) (1)), the <b>forced reserve</b>: after the hall rule, a seat that has sent a
/// wave, has a worker and no own building (finished or a site) that trains an army unit names its first due army-building
/// <c>build</c> step the reserved step before any step is worked, whatever <see cref="AiPlayer.MayReserve"/> says
/// (<see cref="NameForcedReserve"/>); every other build step, the expand step and the economy's house then pay only above it.</item>
/// </list>
/// </remarks>
internal static class BuildOrderExecutor
{
    /// <summary>Works every due step once (see the type's remarks).</summary>
    internal static void Run(AiPlayer ai)
    {
        Blackboard board = ai.Board;
        var steps = ai.Steps; // M5-8a: the picked opening's; M7-9: its difficulty's list
        int slack = ai.Knobs.BuildOrderSlackTicks;
        if (Retrain(ai)) ai.ExecutorSent = true; // M6-SH2 (BUG-1465 (a)); M6-S14: the worker floor (BUG-1660)
        ReopenLost(ai); // M5-4d slice 2
        if (HallFirst(ai)) return;
        if (ai.ForcedReserveDue()) NameForcedReserve(ai); // M6-SH4 (BUG-1933): before any step is worked
        bool mayReserve = ai.MayReserve(); // BUG-1021 / BUG-1025: a wave-sized army, the base not defended
        bool pulled = false; // BUG-1050: a time step pulled due early this think
        for (int i = 0; i < steps.Length; i++)
        {
            if (board.StepDone[i]) continue;
            AiStep step = steps[i];
            if (board.StepDueTick[i] < 0)
            {
                bool early = false;
                if (!Triggered(ai, step))
                {
                    // BUG-1050: while the AI spends down, the first time step not yet due comes due now (one a think, file
                    // order): a big start buys the opening's timed steps sooner instead of waiting in the bank for the clock.
                    if (step.Trigger != AiStepTrigger.Time || pulled || !ai.SpendingDown) continue;
                    early = pulled = true;
                }
                board.StepDueTick[i] = step.Trigger == AiStepTrigger.Time && !early ? step.At : ai.Now;
            }
            if (ai.Now < board.StepDueTick[i] + slack) continue;
            if (step.Action == AiStepAction.Expand && ai.Now < ai.Knobs.ExpandAfterTicks) continue;

            ref PendingOrder pending = ref board.StepPending[i];
            if (pending.Kind != PendingKind.None)
            {
                if (ai.Now <= pending.AppliesAt) continue; // not applied yet
                Judge(ai, i, step, ref pending);
                if (board.StepDone[i]) continue;
            }
            if (step.Action == AiStepAction.Research && ai.TechResearchedOrQueued(step.Target))
            {
                board.StepDone[i] = true;
                continue;
            }
            // D15 option C (the owner, 2026-10-14): a house adds nothing at the hard cap, so its step is done unsent.
            if (step.Action == AiStepAction.Build && step.Target == ai.HouseType && ai.View.HalfPopCap >= ai.Data.Rules.HalfPopCap)
            {
                board.StepDone[i] = true;
                continue;
            }
            // M8-4 (Request 56 G4, D15 C's precedent): a train step whose type is at its maxAlive is done unsent, so it is
            // never due for ever (a step of 9 on a type limited to 7 ends at the limit).
            if (step.Action == AiStepAction.Train && ai.AtUnitLimit(step.Target))
            {
                board.StepDone[i] = true;
                continue;
            }
            // BUG-0791: a site search that found nothing is not run again for NoSiteRetryThinks thinks. In a crowded scene the
            // affordable step's search scanned the whole placement radius at every think (the storms fuzz's think, 0.5 to
            // 1.6 ms). A site freed meanwhile is taken at most that many thinks late.
            if (ai.Now < board.StepNoSiteUntil[i]) continue;
            // M5-4g: the first step from here on that only its cost holds back is the think's reserved step; the train
            // steps after it (and the production manager) spend only above its cost. M7-8 (Request 55): a noReserve step is
            // never named (the next reservable one may be), and a throughReserve train step spends from the whole bank.
            if (mayReserve && ai.ReserveStep < 0 && step.Action != AiStepAction.Train && !step.NoReserve && Reservable(ai, step, out int gold, out int wood)) ai.SetReserve(i, gold, wood);
            ai.NoSiteFound = false;
            // M6-SH4 (BUG-1933): under the forced reserve every other build step and the expand step pay only above it.
            bool holdBuild = ai.ForcedReserve && i != ai.ReserveStep;
            if (Act(ai, step, ref pending, ai.ReserveStep >= 0 && !step.ThroughReserve, holdBuild))
            {
                ai.ExecutorSent = true;
                if (ai.ForcedReserve && i == ai.ReserveStep) ai.ReleaseForcedReserve(); // paid: the rest of the think spends as before
            }
            else if (ai.NoSiteFound) board.StepNoSiteUntil[i] = ai.Now + NoSiteRetryThinks * ai.ThinkTicks;
        }
    }

    /// <summary>
    /// M6-SH4 (BUG-1933, docs/01 2026-11-29 (b) (1)): with <see cref="AiPlayer.ForcedReserveDue"/> true, names the think's
    /// reserved step before any step is worked, whatever <see cref="AiPlayer.MayReserve"/> says: the first step in file order
    /// that is due (its due tick plus the slack passed), not done, with no pending order, a <c>build</c> of a type that trains
    /// an army unit (<see cref="AiPlayer.TrainsArmy"/>), not <c>noReserve</c>, and that nothing but its cost holds back
    /// (<see cref="Reservable"/>'s tests). Unlike an ordinary reserve it is named also when the bank can pay it now: then the
    /// steps written before it pay only above its cost and it is paid when the loop reaches it (else an earlier cheap step
    /// would take the wood at exactly the think it could be paid, and again at every such think). None found: no reserve.
    /// </summary>
    private static void NameForcedReserve(AiPlayer ai)
    {
        Blackboard board = ai.Board;
        var steps = ai.Steps;
        int slack = ai.Knobs.BuildOrderSlackTicks;
        for (int i = 0; i < steps.Length; i++)
        {
            AiStep step = steps[i];
            if (board.StepDone[i] || step.Action != AiStepAction.Build || step.NoReserve) continue;
            if ((uint)step.Target >= (uint)ai.TrainsArmy.Length || !ai.TrainsArmy[step.Target]) continue;
            if (board.StepPending[i].Kind != PendingKind.None) continue;
            int due = board.StepDueTick[i];
            if (due < 0)
            {
                // Not reached by the loop yet: due only if its trigger holds (the loop sets the same tick this think).
                if (!Triggered(ai, step)) continue;
                due = step.Trigger == AiStepTrigger.Time ? step.At : ai.Now;
            }
            if (ai.Now < due + slack) continue;
            if (!Reservable(ai, step, out int gold, out int wood, evenIfAffordable: true)) continue;
            ai.SetForcedReserve(i, gold, wood);
            return;
        }
    }

    /// <summary>
    /// M6-SH2 (BUG-1465 (a), docs/02 "AI opponent"), since M6-S14 a floor (BUG-1660): a seat whose live workers and workers in
    /// a queue together are fewer than <c>ai.minWorkers</c> sends a Train of a worker type at a finished own building that
    /// trains it now (cost and requires as the view's <c>CanTrain</c> reads them; paid from the whole bank, the reserve aside:
    /// with too few workers nothing else can be bought for long), whatever its opening's steps say and whether or not it
    /// defends; one a think, so the queued ones count toward the floor at the next. With a worker alive or queued it also
    /// needs population room now for it and for every worker item queued and not started (M6-SH3, BUG-1857; a Train at the
    /// cap would wait paid in the queue); with none, M6-SH2's rule had no such test and has none. Worker types in data order. Its
    /// command rides <see cref="Blackboard.ProductionPending"/>, which nothing judges (no new saved state); the next think sees
    /// it in the queue. True when one was sent. With <c>minWorkers</c> 1 it is the M6-SH2 rule exactly (a worker only once
    /// none is alive or queued). Why: workers were trained only by the build order's <c>train</c> steps, so a seat whose workers
    /// all died after those were done sat on its gold for good (Raraku seed 1: 4,058 gold and a finished Keep, 42,000 ticks);
    /// and one cut down to a single worker never trained another while it lived (the Vathar Crossing four-seat trace: seat 2,
    /// one worker from 30,000 to the end, 876 gold at 60,000).
    /// </summary>
    internal static bool Retrain(AiPlayer ai)
    {
        bool[] worker = ai.IsWorkerType;
        int workers = ai.WorkerCount;
        for (int t = 0; t < worker.Length; t++)
            if (worker[t]) workers += ai.Queued[t];
        if (workers >= ai.Rules.MinWorkers) return false;
        for (int t = 0; t < worker.Length; t++)
        {
            if (!worker[t]) continue;
            // Above zero workers, only with room now: a Train accepted at the cap waits paid in the queue (BUG-1731), which
            // helps no seat that still has a worker. At zero it is M6-SH2's rule as it was (the only way back). M6-SH3
            // (BUG-1857): the room counts the worker items already queued that have not started (their population is reserved
            // only when they start), so a second Train behind a started one no longer reads the same room and over-queues.
            if (workers > 0 && ai.View.HalfPop + ai.WaitingWorkerHalfPop + ai.Data.Units[t].ItemHalfPop > ai.View.HalfPopCap) continue;
            if (ai.TryTrain(t, emptyQueueOnly: false, ref ai.Board.ProductionPending)) return true;
        }
        return false;
    }

    /// <summary>
    /// M5-4d slice 2: one pass over the steps counts, per building type, the <c>build</c> steps done and the newest of them;
    /// one over the census counts the player's buildings of each type (sites included, what the fog grants of its own). A
    /// type held fewer times than its done steps lost one: its newest done step becomes due again now (<c>StepDone</c> false,
    /// one accepted command fewer, due at this think less the slack, so it acts at once; the site search, the reserve and
    /// <see cref="NoSiteRetryThinks"/> as for any step). One step a type a think: a second loss reopens the next one at the next
    /// think. A House step at the hard cap stays done (D15 C), and since M5-H6 (BUG-1116) one whose house the population
    /// doesn't need yet too (the economy's house test: within <c>ai.houseWhenPopWithin</c> of the cap). An <c>expand</c> step is never reopened (a lost expansion is
    /// not rebuilt yet). Why the newest: the file's earlier steps came first for a reason, so the last one built is the
    /// least needed of them, and a reopened step later in the file never holds an earlier one's reserve.
    /// </summary>
    internal static void ReopenLost(AiPlayer ai)
    {
        Blackboard board = ai.Board;
        var steps = ai.Steps; // M7-9
        int[] done = ai.DoneOfType, newest = ai.NewestDoneStep, held = ai.HeldOfType;
        int types = ai.Data.Buildings.Length;
        Array.Clear(done);
        bool any = false;
        for (int i = 0; i < steps.Length; i++)
        {
            AiStep step = steps[i];
            if (!board.StepDone[i] || step.Action != AiStepAction.Build || (uint)step.Target >= (uint)types) continue;
            done[step.Target]++;
            newest[step.Target] = i;
            any = true;
        }
        if (!any) return;
        Array.Clear(held);
        for (int k = 0; k < ai.OwnBuildingCount; k++) held[ai.OwnBuildingTypes[k]]++;
        // M5-H6 (BUG-1116): a lost house is built again only when the economy's own house rule would want one now (below the
        // hard cap, the population within ai.houseWhenPopWithin of the cap). A beaten seat with a few workers and ten tents
        // reopened a House step at every loss (115 tents in one match), each a fresh target that kept the hunt off its last
        // units; a house that adds nothing is not built (D15 C's intent).
        bool houseWanted = ai.View.HalfPopCap < ai.Data.Rules.HalfPopCap && ai.View.HalfPopCap - ai.View.HalfPop <= ai.Rules.HouseHalfPopMargin;
        for (int t = 0; t < types; t++)
        {
            if (done[t] <= held[t] || t == ai.HouseType && !houseWanted) continue;
            int i = newest[t];
            board.StepDone[i] = false;
            board.StepQueued[i] = Math.Max(0, board.StepQueued[i] - 1);
            board.StepDueTick[i] = Math.Max(0, ai.Now - ai.Knobs.BuildOrderSlackTicks); // no slack: due now
            board.StepPending[i] = default;
        }
        // Scratch: left empty between thinks, so a loaded seat equals the saved one with nothing stored (the AIST layout is unchanged).
        Array.Clear(done);
        Array.Clear(newest);
        Array.Clear(held);
    }

    /// <summary>
    /// M5-4d slice 2: with no Town Hall (finished or a site) and a worker alive, a Build of the faction's Town Hall comes
    /// before any step: at the last hall's anchor (<see cref="AiPlayer.LostHallCell"/>) when the player may place it there,
    /// else by the usual ring search round that anchor's centre (round the player's first building, or its workers'
    /// centroid, with no anchor remembered). Its command waits to be judged in <see cref="Blackboard.HousePending"/> (one
    /// base Build at a time, judged as the economy judges a house: a refused anchor gets a retry mark, but the lost hall's
    /// own anchor gets one excused retry first while the query still allows it, <see cref="HallRetry"/>). True (the steps
    /// wait this think) while it is sent, in flight, or held back only by its cost or by no worker free to build it this
    /// think: then its cost is the think's reserve (<see cref="AiPlayer.HallReserved"/>), so production spends
    /// only above it and the gatherers lean to what it lacks. False when there is nothing to rebuild or it can't be built
    /// for another reason (no site found, its requires, the building store full, a kind it lacks with no node to fill it):
    /// the steps go on rather than wait for good, and it is tried again at the next think.
    /// </summary>
    internal static bool HallFirst(AiPlayer ai)
    {
        if (ai.TownHallCell >= 0 || ai.WorkerCount == 0 || ai.TownHallType < 0) return false;
        Blackboard board = ai.Board;
        ref PendingOrder pending = ref board.HousePending;
        bool excused = false;
        if (pending.Kind != PendingKind.None)
        {
            if (ai.Now <= pending.AppliesAt) return pending.TypeId == ai.TownHallType; // in flight (a house Build: steps go on)
            if (!ai.BuildAccepted(pending))
            {
                // M5-H5 (BUG-1118 item 1, BUG-1148): a hall Build at the lost hall's own anchor that the anchor still takes as
                // far as the player can tell gets one excused retry there with no retry mark: its site may have been razed
                // before this judge (then the old spot is rebuilt, not a cell off it). A refusal the query can't see (a unit
                // in the way, hidden or not, or the never-seal rule) refuses the retry too, and that one is marked, so the
                // next search moves off the spot rather than send the same Build every think.
                excused = pending.TypeId == ai.TownHallType && pending.Cell == ai.LostHallCell && pending.Slot != HallRetry
                    && ai.View.CanPlace(pending.TypeId, pending.Cell, out _);
                if (!excused) board.MarkBad(pending.TypeId, pending.Cell);
            }
            pending = default;
        }
        int lost = ai.LostHallCell, centre = RebuildCentre(ai, lost);
        if (centre < 0) return false;
        BuildingDef d = ai.Data.Buildings[ai.TownHallType];
        if (!ai.CanAfford(d.CostGold, d.CostWood) && SmallDropOff(ai, centre, ref pending)) return true; // M6-S15 A2
        ai.NoSiteFound = false;
        if (ai.TryBuild(ai.TownHallType, centre, lost, ref pending))
        {
            if (excused && pending.Cell == lost) pending.Slot = HallRetry; // saved with the pending order: no new field
            ai.ExecutorSent = true;
            return true;
        }
        if (ai.NoSiteFound || !PlaceableButForCost(ai, ai.TownHallType) || !Fillable(ai, d.CostGold, d.CostWood)) return false;
        ai.SetHallReserve(d.CostGold, d.CostWood); // short of its cost, or no builder free this think
        return true;
    }

    /// <summary>
    /// M6-S15 A2 (docs/01 2026-11-27-1857 (3), the computer player's side of BUG-1893's clause): a seat that rebuilds its hall
    /// (so it has no hall, finished or a site), cannot pay for the hall now, and has no finished drop-off and none being built
    /// builds the cheapest drop-off type of its faction it can pay for now (gold, then wood, then data order), placed round
    /// the known node it may gather nearest <paramref name="centre"/> (the rebuild centre; round the centre with none known),
    /// from the whole bank: the hall's reserve, named after this, does not hold it. Its Build rides
    /// <see cref="Blackboard.HousePending"/> as the hall's does (one base Build at a time; judged at the next think, when its
    /// site already counts as one being built). True when it was sent. Before it, the seat banked for the hall for good
    /// while its gatherers had nowhere to deliver (docs/03 "Implementation (M6-S15)" A2).
    /// </summary>
    private static bool SmallDropOff(AiPlayer ai, int centre, ref PendingOrder pending)
    {
        if (ai.HasDropOff) return false;
        GameData data = ai.Data;
        for (int k = 0; k < ai.OwnBuildingCount; k++)
            if (ai.OwnBuildingSites[k] && data.Buildings[ai.OwnBuildingTypes[k]].DropOff) return false;
        int pick = -1;
        for (int t = 0; t < data.Buildings.Length; t++)
        {
            BuildingDef b = data.Buildings[t];
            if (b.Faction != ai.Faction || !b.DropOff || !ai.CanAfford(b.CostGold, b.CostWood)) continue;
            BuildingDef best = pick >= 0 ? data.Buildings[pick] : b;
            if (pick < 0 || b.CostGold < best.CostGold || b.CostGold == best.CostGold && b.CostWood < best.CostWood) pick = t;
        }
        if (pick < 0) return false;
        int gold = NearestNode(ai, ResourceKind.Gold, centre, -1, skipDropped: true), wood = NearestNode(ai, ResourceKind.Wood, centre, -1, skipDropped: true);
        int at = gold < 0 || wood >= 0 && CellDistance(ai, wood, centre) < CellDistance(ai, gold, centre) ? wood : gold;
        ai.NoSiteFound = false;
        if (!ai.TryBuild(pick, at >= 0 ? at : centre, ref pending)) return false;
        ai.ExecutorSent = true;
        return true;
    }

    private static long CellDistance(AiPlayer ai, int a, int b)
    {
        int w = ai.View.MapWidth;
        long dx = a % w - b % w, dy = a / w - b / w;
        return dx * dx + dy * dy;
    }

    /// <summary>
    /// M5-H5 (BUG-1148): <see cref="PendingOrder.Slot"/> of a hall Build that is the excused retry at the lost hall's anchor
    /// (a Build's <c>Slot</c> is otherwise unused, 0): refused again, it gets the retry mark.
    /// </summary>
    private const int HallRetry = 1;

    /// <summary>M5-4d slice 2: the cell the hall rebuild searches round: the lost hall's centre, else <see cref="HallCentre"/>, else the workers' centroid's cell.</summary>
    private static int RebuildCentre(AiPlayer ai, int lost)
    {
        BuildingDef d = ai.Data.Buildings[ai.TownHallType];
        if (lost >= 0) return ai.CentreCellOf(d.FootprintWidth, d.FootprintHeight, lost);
        int hall = HallCentre(ai);
        if (hall >= 0) return hall;
        float x = 0f, y = 0f;
        int n = 0;
        for (int k = 0; k < ai.WorkerCount; k++)
        {
            if (!ai.View.TryGetUnit(ai.WorkerSlots[k], out SeenUnit u)) continue;
            x += u.Position.X;
            y += u.Position.Y;
            n++;
        }
        if (n == 0) return -1;
        int w = ai.View.MapWidth, h = ai.View.MapHeight;
        int cx = Math.Clamp((int)(x / n / Map.MapConstants.CellSize), 0, w - 1), cy = Math.Clamp((int)(y / n / Map.MapConstants.CellSize), 0, h - 1);
        return cy * w + cx;
    }

    /// <summary>Thinks a build or expand step waits after its site search found no anchor before it searches again (BUG-0791).</summary>
    internal const int NoSiteRetryThinks = 5;

    /// <summary>Whether <paramref name="step"/>'s trigger holds now.</summary>
    private static bool Triggered(AiPlayer ai, in AiStep step) => step.Trigger switch
    {
        AiStepTrigger.Time => ai.Now >= step.At,
        AiStepTrigger.Workers => ai.WorkerCount >= step.At,
        _ => ai.View.HalfPop >= step.At,
    };

    /// <summary>Judges step <paramref name="i"/>'s applied command: accepted counts (and may complete the step); a refused Build marks its anchor.</summary>
    private static void Judge(AiPlayer ai, int i, in AiStep step, ref PendingOrder pending)
    {
        Blackboard board = ai.Board;
        bool accepted = pending.Kind switch
        {
            PendingKind.Build => ai.BuildAccepted(pending),
            PendingKind.Train => ai.TrainAccepted(pending),
            _ => ai.TechResearchedOrQueued(pending.TypeId),
        };
        if (!accepted && pending.Kind == PendingKind.Build) board.MarkBad(pending.TypeId, pending.Cell);
        pending = default;
        if (!accepted) return;
        board.StepQueued[i]++;
        if (step.Action != AiStepAction.Train || board.StepQueued[i] >= step.Count) board.StepDone[i] = true;
    }

    /// <summary>
    /// M5-4g: whether a due <c>build</c> / <c>research</c> / <c>expand</c> step (<paramref name="gold"/> / <paramref name="wood"/>
    /// its cost) can't be paid from what is left this think while nothing but its cost holds it back as far as the
    /// type's rules tell: a build's requires met (<see cref="PlayerView.CanPlaceAnywhere"/> refusing on the cost at most) with
    /// somewhere to search round; an expand's free mine known; a research's requires met at a finished own building
    /// that researches it (a full queue is a wait, not a block). A step its rules hold back would keep the purse banked
    /// for nothing, and take the reserve from the steps after it.
    /// </summary>
    private static bool Reservable(AiPlayer ai, in AiStep step, out int gold, out int wood, bool evenIfAffordable = false)
    {
        gold = wood = 0;
        GameData d = ai.Data;
        switch (step.Action)
        {
            case AiStepAction.Research:
                if ((uint)step.Target >= (uint)d.Techs.Length) return false;
                (gold, wood) = (d.Techs[step.Target].CostGold, d.Techs[step.Target].CostWood);
                return !ai.CanAfford(gold, wood) && Fillable(ai, gold, wood) && ResearchableSomewhere(ai, step.Target);
            case AiStepAction.Build:
                if ((uint)step.Target >= (uint)d.Buildings.Length) return false;
                (gold, wood) = (d.Buildings[step.Target].CostGold, d.Buildings[step.Target].CostWood);
                // M6-SH4: the forced reserve asks the same tests but names a step the bank can pay too (NameForcedReserve).
                return (evenIfAffordable || !ai.CanAfford(gold, wood)) && Fillable(ai, gold, wood) && PlaceableButForCost(ai, step.Target) && BuildCentre(ai, step.Target) >= 0;
            case AiStepAction.Expand:
                if (ai.TownHallType < 0) return false;
                (gold, wood) = (d.Buildings[ai.TownHallType].CostGold, d.Buildings[ai.TownHallType].CostWood);
                return !ai.CanAfford(gold, wood) && Fillable(ai, gold, wood) && PlaceableButForCost(ai, ai.TownHallType) && ExpansionMine(ai) >= 0;
            default:
                return false;
        }
    }

    /// <summary>
    /// BUG-1023: whether gathering could fill the purse up to the cost: each kind the purse is short of has a node the
    /// gatherers could be sent to (<see cref="AiPlayer.KnowsNode"/>). A step short of a kind no gatherer can reach would bank
    /// its other kind for nothing (Hard seed 2: 150 gold held for 8 minutes for a building with no wood in reach).
    /// </summary>
    private static bool Fillable(AiPlayer ai, int gold, int wood) =>
        (ai.Gold >= gold || ai.KnowsNode(ResourceKind.Gold)) && (ai.Wood >= wood || ai.KnowsNode(ResourceKind.Wood));

    /// <summary>M5-4g: whether only the cost (of the player's whole bank, the view's) can stop a building of <paramref name="type"/> anywhere.</summary>
    private static bool PlaceableButForCost(AiPlayer ai, int type) =>
        ai.View.CanPlaceAnywhere(type, out PlacementError why) || why == PlacementError.CannotAfford;

    /// <summary>M5-4g: whether a finished own building may research <paramref name="tech"/> but for its cost or a full queue.</summary>
    private static bool ResearchableSomewhere(AiPlayer ai, int tech)
    {
        for (int k = 0; k < ai.OwnBuildingCount; k++)
        {
            if (ai.OwnBuildingSites[k]) continue;
            if (ai.View.CanResearch(ai.OwnBuildingSlots[k], tech, out ResearchError why)
                || why is ResearchError.CannotAfford or ResearchError.QueueFull) return true;
        }
        return false;
    }

    /// <summary>
    /// Sends the step's next command, if it can now; true when one was sent. M5-4g: a train step after the reserved one spends
    /// only above the reserve (<paramref name="aboveReserve"/>). M6-SH4 (BUG-1933): with <paramref name="holdBuild"/> (the
    /// forced reserve named, this step not its step) a build or expand step too.
    /// </summary>
    private static bool Act(AiPlayer ai, in AiStep step, ref PendingOrder pending, bool aboveReserve, bool holdBuild)
    {
        GameData d = ai.Data;
        switch (step.Action)
        {
            case AiStepAction.Train:
                return ai.TryTrain(step.Target, emptyQueueOnly: false, ref pending, aboveReserve);
            case AiStepAction.Research:
                return ai.TryResearch(step.Target, ref pending);
            case AiStepAction.Build:
                if (holdBuild && (uint)step.Target < (uint)d.Buildings.Length
                    && !ai.CanAffordAboveReserve(d.Buildings[step.Target].CostGold, d.Buildings[step.Target].CostWood)) return false;
                return ai.TryBuild(step.Target, BuildCentre(ai, step.Target), ref pending);
            default:
                if (holdBuild && ai.TownHallType >= 0
                    && !ai.CanAffordAboveReserve(d.Buildings[ai.TownHallType].CostGold, d.Buildings[ai.TownHallType].CostWood)) return false;
                int mine = ExpansionMine(ai);
                return mine >= 0 && ai.TryBuild(ai.TownHallType, mine, ref pending);
        }
    }

    /// <summary>Where a build step searches: round the player's Town Hall; a camp round the known tree nearest it.</summary>
    private static int BuildCentre(AiPlayer ai, int type)
    {
        int hall = HallCentre(ai);
        if (hall < 0 || type != ai.CampType) return hall;
        return NearestNode(ai, ResourceKind.Wood, hall, -1);
    }

    /// <summary>The cell the player's Town Hall is centred on (its first building when it has no hall); -1 with none.</summary>
    internal static int HallCentre(AiPlayer ai)
    {
        if (ai.TownHallCell >= 0)
        {
            BuildingDef d = ai.Data.Buildings[ai.TownHallType];
            return ai.CentreCellOf(d.FootprintWidth, d.FootprintHeight, ai.TownHallCell);
        }
        if (ai.OwnBuildingCount == 0) return -1;
        BuildingDef b = ai.Data.Buildings[ai.OwnBuildingTypes[0]];
        return ai.CentreCellOf(b.FootprintWidth, b.FootprintHeight, ai.OwnBuildingCells[0]);
    }

    /// <summary>
    /// The anchor cell of the known node of <paramref name="kind"/> nearest <paramref name="fromCell"/> (squared cell distance,
    /// slot order on ties); with <paramref name="clearOfHalls"/> &gt;= 0 only one with no own or seen Town Hall within that many
    /// cells; with <paramref name="skipDropped"/> not one the gatherers marked dropped (<c>Board.NodeDropped</c>, as
    /// <see cref="AiPlayer.KnowsNode"/> reads it). -1 for none.
    /// </summary>
    internal static int NearestNode(AiPlayer ai, ResourceKind kind, int fromCell, int clearOfHalls, bool skipDropped = false)
    {
        int w = ai.View.MapWidth, fx = fromCell % w, fy = fromCell / w;
        int best = -1;
        long bestDistance = long.MaxValue;
        int s = -1;
        while (ai.View.NextResource(ref s, out SeenResource node))
        {
            if (ai.Data.Resources[node.TypeId].Resource != kind) continue;
            if (skipDropped && ai.Board.NodeDropped[s] == node.Handle.Generation) continue;
            long dx = node.Cell % w - fx, dy = node.Cell / w - fy, d = dx * dx + dy * dy;
            if (d >= bestDistance) continue;
            if (clearOfHalls >= 0 && HallNear(ai, node.Cell, clearOfHalls)) continue;
            best = node.Cell;
            bestDistance = d;
        }
        return best;
    }

    /// <summary>
    /// The known gold mine an expand step builds by: the nearest the player's hall with no own or seen hall within reach and
    /// not marked dropped by its gatherers (BUG-1023 item 3: a mine they found gone was still reserved for and built by);
    /// -1 for none.
    /// </summary>
    internal static int ExpansionMine(AiPlayer ai)
    {
        if (ai.TownHallType < 0) return -1;
        int hall = HallCentre(ai);
        return hall < 0 ? -1 : NearestNode(ai, ResourceKind.Gold, hall, ai.Rules.ExpandReachCells, skipDropped: true);
    }

    /// <summary>Whether an own Town Hall, or an enemy one the player sees or remembers, stands within <paramref name="reach"/> cells (Chebyshev, anchor to anchor) of <paramref name="cell"/>.</summary>
    internal static bool HallNear(AiPlayer ai, int cell, int reach)
    {
        int w = ai.View.MapWidth, x = cell % w, y = cell / w;
        for (int k = 0; k < ai.OwnBuildingCount; k++)
            if (ai.Data.Buildings[ai.OwnBuildingTypes[k]].Slot == BuildingSlot.TownHall && Near(ai.OwnBuildingCells[k], x, y, reach, w)) return true;
        int s = -1;
        while (ai.View.NextBuilding(ref s, out SeenBuilding b))
            if (b.Owner != ai.Player && ai.Data.Buildings[b.TypeId].Slot == BuildingSlot.TownHall && Near(b.Cell, x, y, reach, w)) return true;
        s = -1;
        while (ai.View.NextGhost(ref s, out Vision.BuildingGhost g))
            if (ai.Data.Buildings[g.TypeId].Slot == BuildingSlot.TownHall && Near(g.Cell, x, y, reach, w)) return true;
        return false;
    }

    private static bool Near(int cell, int x, int y, int reach, int w) => Math.Abs(cell % w - x) <= reach && Math.Abs(cell / w - y) <= reach;
}
