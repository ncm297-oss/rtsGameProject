using System;
using System.Numerics;
using Rts.Sim.Commands;
using Rts.Sim.Data;
using Rts.Sim.Entities;

namespace Rts.Sim.Ai;

/// <summary>
/// The AI's economy (M5-2, docs/03 "Implementation (M5-2)"): every idle worker is sent to gather, to gold while fewer than
/// <see cref="AiRulesDef.GoldShare"/> of the gathering workers are on gold, else to wood (the known node of that kind nearest
/// the worker; the other kind when none is known); and a house is placed when the population cap is within
/// <see cref="AiRulesDef.HouseHalfPopMargin"/> of the population (and below the rules' cap) and no house is under
/// construction or waiting to be judged. M5-4b: a worker sent fleeing by the defense is left alone until
/// <c>ai.defendFor</c> has passed since it fled, and while the threat holds no worker is sent to a node within
/// <c>ai.workerFleeRadius</c> of the defense point (BUG-0671). M5-H1 (BUG-0640): an own site no worker has as its build target for
/// <see cref="StalledThinks"/> thinks gets a worker sent to join it (a Build of its type at its anchor: the idle worker
/// nearest it, else the nearest gatherer), and such a stalled house site does not hold the house rule off. M5-H2 (BUG-0650):
/// after <see cref="MaxJoins"/> joins with no rise in the site's hit points (no worker ever got to work it) it is left
/// alone until they rise; M6-S16 C (BUG-1934): never a drop-off site while the seat has no finished drop-off, which it
/// keeps joining (one join a think at most, every <see cref="StalledThinks"/> thinks). M5-4g: the gold share is <see cref="AiPlayer.WantedGoldShare"/>, shifted by <c>ai.reserveShift</c>
/// toward the kind the build order's reserved step lacks. M6-S5 (BUG-1045): until the reach lifts (M6-S7, BUG-1047 / 1048:
/// the head ring round the hall seen, or the sweep ended with the scout alive: <see cref="AiPlayer.ReachLifted"/>), a node
/// beyond <c>ai.gatherReach</c> of every own finished drop-off counts as unknown (<see cref="AiPlayer.InGatherReach"/>);
/// after, the nearest known node is taken wherever it is.
/// </summary>
internal static class EconomyManager
{
    /// <summary><see cref="Blackboard.GatherKind"/>'s kinds (low bits): what the worker was last sent to gather.</summary>
    internal const byte Gold = 1, Wood = 2;

    /// <summary>Set on <see cref="Blackboard.GatherKind"/> for this think when the worker's last Gather was dropped (BUG-0570).</summary>
    private const byte Dropped = 0x80;

    /// <summary>
    /// Thinks an own site may go without a builder before a worker is sent to it (BUG-0640): a Build that just applied, or a
    /// worker sent and not yet counted, isn't taken for an abandoned site. Not a balance number: a guard.
    /// </summary>
    internal const int StalledThinks = 3;

    /// <summary>
    /// Joins sent to one site without its hit points rising before the AI stops sending workers to it (BUG-0650: a site no
    /// worker can reach). Not a balance number: a guard, like <see cref="MilitaryManager.MaxTries"/>.
    /// </summary>
    internal const int MaxJoins = 3;

    /// <summary>Resumes stalled sites, runs the house rule, then sends the idle workers to gather.</summary>
    internal static void Run(AiPlayer ai)
    {
        Sites(ai);
        House(ai);
        ClearSeenMarks(ai);
        Gatherers(ai);
    }

    /// <summary>
    /// M5-3 (BUG-0574): a marked node the player sees alive again (its <c>Remaining</c> is known only then) loses its mark: what
    /// it shows is the truth, so a mark that was wrong doesn't keep workers off it for good. Runs only while a mark is set.
    /// </summary>
    private static void ClearSeenMarks(AiPlayer ai)
    {
        Blackboard board = ai.Board;
        if (board.NodeMarks == 0) return;
        int[] marks = board.NodeDropped;
        for (int s = 0; s < marks.Length; s++)
        {
            if (marks[s] == 0 || !ai.View.TryGetResource(s, out SeenResource node) || node.Handle.Generation != marks[s] || node.Remaining < 0) continue;
            marks[s] = 0;
            board.NodeMarks--;
        }
    }

    private static void House(AiPlayer ai)
    {
        Blackboard board = ai.Board;
        if (ai.HouseType < 0) return;
        if (board.HousePending.Kind != PendingKind.None)
        {
            if (ai.Now <= board.HousePending.AppliesAt) return; // not applied yet
            if (!ai.BuildAccepted(board.HousePending)) board.MarkBad(board.HousePending.TypeId, board.HousePending.Cell);
            board.HousePending = default;
        }
        if (ai.HallReserved) return; // M5-4d slice 2: the hall rebuild is banked for and comes first
        PlayerView v = ai.View;
        if (v.HalfPopCap >= ai.Data.Rules.HalfPopCap || v.HalfPopCap - v.HalfPop > ai.Rules.HouseHalfPopMargin) return;
        for (int k = 0; k < ai.OwnBuildingCount; k++)
            if (ai.OwnBuildingSites[k] && ai.OwnBuildingTypes[k] == ai.HouseType && !Stalled(ai, ai.OwnBuildingSlots[k])) return; // one being built
        // M6-SH4 (BUG-1933): while the forced reserve is named the house pays only above it (the traced seat built five Billets
        // before its Barracks through this rule alone).
        BuildingDef house = ai.Data.Buildings[ai.HouseType];
        if (ai.ForcedReserve && !ai.CanAffordAboveReserve(house.CostGold, house.CostWood)) return;
        int centre = BuildOrderExecutor.HallCentre(ai);
        if (centre >= 0) ai.TryBuild(ai.HouseType, centre, ref board.HousePending);
    }

    /// <summary>
    /// BUG-0640: counts each own site's thinks with no builder (no own worker has it as its build target); one without for
    /// <see cref="StalledThinks"/> thinks gets a worker sent to join it, and its count restarts. One join a think at most.
    /// </summary>
    private static void Sites(AiPlayer ai)
    {
        Blackboard board = ai.Board;
        for (int k = 0; k < ai.WorkerCount; k++)
            if (ai.View.TryGetBuildTarget(ai.WorkerSlots[k], out EntityHandle target)) board.SiteBuiltAt[target.Index] = ai.Now;
        bool sent = false;
        for (int k = 0; k < ai.OwnBuildingCount; k++)
        {
            int slot = ai.OwnBuildingSlots[k];
            if (!ai.OwnBuildingSites[k] || !ai.View.TryGetBuilding(slot, out SeenBuilding site)) continue;
            if (board.SiteGeneration[slot] != site.Handle.Generation)
            {
                board.SiteGeneration[slot] = site.Handle.Generation;
                board.SiteStill[slot] = 0;
                board.SiteJoins[slot] = 0;
            }
            if (board.SiteBuiltAt[slot] == ai.Now) board.SiteStill[slot] = 0;
            else if (board.SiteStill[slot] < byte.MaxValue) board.SiteStill[slot]++;
            if (sent || board.SiteStill[slot] < StalledThinks) continue;
            if (site.Hp > board.SiteJoinHp[slot]) board.SiteJoins[slot] = 0; // worked since the last join
            // Nobody gets there: left alone until it is worked. M6-S16 C (BUG-1934, docs/01 2026-11-28 (d) (4)): except a
            // drop-off site while the seat has no finished drop-off: its last loaded worker otherwise waits beside it for good.
            if (board.SiteJoins[slot] >= MaxJoins && (ai.HasDropOff || !ai.Data.Buildings[site.TypeId].DropOff)) continue;
            int worker = ai.PickBuilder(ai.BuildingCentre(site.TypeId, site.Cell), out int generation);
            if (worker < 0) continue;
            if (!ai.Send(Command.Build(ai.Player, new EntityHandle(worker, generation), site.TypeId, ai.CellCentre(site.Cell)))) return;
            ai.MarkOrdered(worker, generation, 0);
            board.SiteStill[slot] = 0;
            if (board.SiteJoins[slot] < byte.MaxValue) board.SiteJoins[slot]++; // M6-S16 C: past MaxJoins it may count on
            board.SiteJoinHp[slot] = site.Hp;
            sent = true;
        }
    }

    /// <summary>Whether own site <paramref name="slot"/> has stood still for <see cref="StalledThinks"/> thinks (nobody builds it).</summary>
    private static bool Stalled(AiPlayer ai, int slot) => ai.Board.SiteStill[slot] >= StalledThinks;

    private static void Gatherers(AiPlayer ai)
    {
        Blackboard board = ai.Board;
        PlayerView v = ai.View;
        // Who gathers what now, from what each worker was last sent to (only workers still at it count).
        int gold = 0, wood = 0, idle = 0;
        for (int k = 0; k < ai.WorkerCount; k++)
        {
            int slot = ai.WorkerSlots[k];
            if (!v.TryGetUnit(slot, out SeenUnit u) || ai.OrderedNotApplied(slot, u.Handle.Generation) || ai.IsScout(slot, u.Handle.Generation)
                || ai.IsFleeing(slot, u.Handle.Generation)) continue;
            if (u.State == UnitState.Idle)
            {
                idle++;
                NoteDroppedGather(ai, slot, u.Handle.Generation);
                continue;
            }
            if (board.UnitGeneration[slot] != u.Handle.Generation) continue;
            NoteDroppedRebalance(ai, slot);
            board.GatherNode[slot] = default; // at work after its last order applied: judged once
            if (u.State is UnitState.Building) continue;
            if (board.GatherKind[slot] == Gold) gold++;
            else if (board.GatherKind[slot] == Wood) wood++;
        }
        if (idle == 0)
        {
            Rebalance(ai, gold, wood);
            return;
        }
        int total = gold + wood + idle;
        int wantGold = (int)MathF.Floor(ai.WantedGoldShare() * total + 0.5f); // M5-4g: toward what the reserve lacks
        // M5-4f: which nodes qualify (kind, not dropped, away from the defense point) doesn't depend on the worker, so a kind
        // with none for one worker has none for the rest this think: not searched again (a defended base whose known nodes
        // all lie by the point left every idle worker scanning every node twice a think).
        bool noGold = false, noWood = false;
        for (int k = 0; k < ai.WorkerCount && !(noGold && noWood); k++)
        {
            int slot = ai.WorkerSlots[k];
            if (!v.TryGetUnit(slot, out SeenUnit u) || u.State != UnitState.Idle || ai.OrderedNotApplied(slot, u.Handle.Generation) || ai.IsScout(slot, u.Handle.Generation)
                || ai.IsFleeing(slot, u.Handle.Generation)) continue;
            // A worker whose Gather was just dropped tries the other kind first (as with none of that kind known), so it
            // doesn't spend a think on each remembered node that is gone (BUG-0570).
            byte last = board.GatherKind[slot];
            byte kind = (last & Dropped) != 0 ? ((last & Wood) != 0 ? Gold : Wood) : gold < wantGold ? Gold : Wood;
            int nodeType = -1;
            EntityHandle nodeHandle = default;
            int node = (kind == Gold ? noGold : noWood) ? -1 : NearestNode(ai, kind, u, out nodeType, out nodeHandle);
            if (node < 0)
            {
                if (kind == Gold) noGold = true;
                else noWood = true;
                kind = kind == Gold ? Wood : Gold;
                node = (kind == Gold ? noGold : noWood) ? -1 : NearestNode(ai, kind, u, out nodeType, out nodeHandle);
                if (node < 0)
                {
                    if (kind == Gold) noGold = true;
                    else noWood = true;
                    continue;
                }
            }
            if (!ai.Send(Command.Gather(ai.Player, u.Handle, ai.NodeCentre(nodeType, node)))) return;
            ai.MarkOrdered(slot, u.Handle.Generation, kind, nodeHandle);
            if (kind == Gold) gold++;
            else wood++;
        }
    }

    /// <summary>
    /// M5-3: with no idle worker, one gatherer a think moves to the other kind while the split is off
    /// <see cref="AiRulesDef.GoldShare"/> (more than <c>round(goldShare x gatherers)</c> on gold, or fewer) and a node of the
    /// other kind is known: of those at work on the kind with too many (Gathering, not carrying a load home), the one carrying
    /// the least (M5-H1, BUG-0594: the other kind's Gather drops the load), slot order on ties. M6-S12 (BUG-1531): it goes to
    /// the known node of the other kind nearest its nearest own finished drop-off (<see cref="NearestDropOff"/>; nearest the
    /// worker with none finished), the same filters as an idle worker's pick. Without it a base whose workers all went to gold before its scout found a forest never gathers wood (no worker is ever
    /// idle again once the cap stops training).
    /// </summary>
    private static void Rebalance(AiPlayer ai, int gold, int wood)
    {
        int want = (int)MathF.Floor(ai.WantedGoldShare() * (gold + wood) + 0.5f); // M5-4g
        if (gold == want) return;
        byte from = gold > want ? Gold : Wood, to = gold > want ? Wood : Gold;
        Blackboard board = ai.Board;
        // BUG-0594: the one carrying the least (slot order on ties), since a Gather of the other kind drops its load.
        int pick = -1, least = int.MaxValue;
        SeenUnit picked = default;
        for (int k = 0; k < ai.WorkerCount && least > 0; k++)
        {
            int slot = ai.WorkerSlots[k];
            if (!ai.View.TryGetUnit(slot, out SeenUnit u) || u.State != UnitState.Gathering || board.UnitGeneration[slot] != u.Handle.Generation
                || board.GatherKind[slot] != from || ai.OrderedNotApplied(slot, u.Handle.Generation) || ai.IsScout(slot, u.Handle.Generation)
                || ai.IsFleeing(slot, u.Handle.Generation)) continue;
            ai.View.TryGetCargo(slot, out int load, out _);
            if (load >= least) continue;
            (pick, least, picked) = (slot, load, u);
        }
        if (pick < 0) return;
        // M6-S12 (BUG-1531, docs/01 2026-11-16): the node is measured from the drop-off the worker delivers to, not from where it
        // stands: a wood gatherer at a forest 117 m out was sent to the mine 61 m from it and 174 m from the hall.
        int node = NearestNode(ai, to, NearestDropOff(ai, picked.Position), out int nodeType, out EntityHandle nodeHandle);
        if (node < 0 || !ai.Send(Command.Gather(ai.Player, picked.Handle, ai.NodeCentre(nodeType, node)))) return;
        ai.MarkOrdered(pick, picked.Handle.Generation, to, nodeHandle);
    }

    /// <summary>
    /// BUG-0570: an idle worker whose last AI command was a Gather that has applied, to a node the player doesn't see (no
    /// <c>Remaining</c>), had it dropped: the node is gone (a Gather to a live node never leaves the worker Idle out of the
    /// node's sight). The node is marked so no worker is sent there again; the player's memory forgets it once it sees the
    /// ground. A node in sight is never marked: what it shows is the truth. The worker is flagged to try the other kind first.
    /// M5-3 (BUG-0574): not judged (and not marked) while the player has no finished drop-off, or (M6-SH3, BUG-1852: only when
    /// it had none at the last think) the worker carries a full load of the kind it was sent to: such a Gather goes to a
    /// drop-off first and ends at once with none, the node aside.
    /// </summary>
    private static void NoteDroppedGather(AiPlayer ai, int slot, int generation)
    {
        Blackboard board = ai.Board;
        if (board.UnitGeneration[slot] != generation) return;
        board.GatherKind[slot] &= unchecked((byte)~Dropped);
        EntityHandle node = board.GatherNode[slot];
        if (node.Generation == 0) return;
        board.GatherNode[slot] = default; // judged once
        // M6-SH3 (BUG-1852): a worker carrying a full load of the kind is judged too when a finished drop-off stood at the think
        // that sent the Gather and stands now. With one, a Gather that applied sends the load home (Moving or Returning at the
        // next think, never Idle), so an Idle loaded worker had its Gather refused: the node is gone. Exempt, such a worker (Idle
        // with a full load, Raraku seed 3) was sent to the same gone node every think from 33,800 on. With no drop-off at the
        // last think the load went nowhere and the Gather ended at once, the node aside (BUG-0574): still not judged.
        if (!ai.HasDropOff || !ai.HadDropOff && FullLoad(ai, slot, board.GatherKind[slot])) return;
        if (!ai.View.TryGetResource(node.Index, out SeenResource seen) || seen.Handle != node || seen.Remaining >= 0) return;
        if (board.NodeDropped[node.Index] == 0) board.NodeMarks++;
        board.NodeDropped[node.Index] = node.Generation;
        board.GatherKind[slot] |= Dropped;
    }

    /// <summary>
    /// BUG-1151: a worker at work (not Idle) whose last AI Gather has applied. A Gather that applies sets the worker's cargo kind
    /// to its node's at once (<see cref="EconomySystem.StartGather"/>), so one still carrying the other kind had it dropped: the
    /// rebalance's Gather to a remembered node that is gone, which leaves the worker on its old node, so it never goes Idle for
    /// <see cref="NoteDroppedGather"/> to judge. The node is marked as that rule marks one (out of sight, the handle sent), and
    /// the worker counts as what it still gathers. Without it the rebalance sent a gatherer to the same gone mine every think
    /// (Pale Hills seed 2, player 1, from tick 26,261).
    /// </summary>
    private static void NoteDroppedRebalance(AiPlayer ai, int slot)
    {
        Blackboard board = ai.Board;
        EntityHandle node = board.GatherNode[slot];
        byte sent = (byte)(board.GatherKind[slot] & (Gold | Wood));
        if (node.Generation == 0 || sent == 0 || !ai.View.TryGetCargo(slot, out _, out ResourceKind carried)) return;
        if (carried == (sent == Gold ? ResourceKind.Gold : ResourceKind.Wood)) return; // it applied
        board.GatherKind[slot] = carried == ResourceKind.Gold ? Gold : Wood;
        if (!ai.View.TryGetResource(node.Index, out SeenResource seen) || seen.Handle != node || seen.Remaining >= 0) return;
        if (board.NodeDropped[node.Index] == 0) board.NodeMarks++;
        board.NodeDropped[node.Index] = node.Generation;
    }

    /// <summary>Whether own worker <paramref name="slot"/> carries a full load of <paramref name="kind"/> (1 gold, 2 wood).</summary>
    private static bool FullLoad(AiPlayer ai, int slot, byte kind)
    {
        if (!ai.View.TryGetCargo(slot, out int amount, out ResourceKind carried) || !ai.View.TryGetUnit(slot, out SeenUnit u)) return false;
        return amount >= ai.Data.CarryOf(u.TypeId) && carried == (kind == Gold ? ResourceKind.Gold : ResourceKind.Wood);
    }

    /// <summary>
    /// The anchor cell of the known node of <paramref name="kind"/> nearest worker <paramref name="u"/> (slot order on ties),
    /// skipping nodes a Gather was dropped at and, until the reach lifts, nodes beyond <c>ai.gatherReach</c> of every own
    /// drop-off (M6-S5, BUG-1045; M6-S7 when it lifts: <see cref="AiPlayer.InGatherReach"/>); -1 for none.
    /// </summary>
    private static int NearestNode(AiPlayer ai, byte kind, in SeenUnit u, out int nodeType, out EntityHandle handle) =>
        NearestNode(ai, kind, u.Position, out nodeType, out handle);

    /// <summary>
    /// M6-S12 (BUG-1531): the centre of the own finished drop-off nearest <paramref name="at"/> (centre to centre, the first in
    /// building order on ties), the one a worker standing there delivers to; <paramref name="at"/> itself with none finished.
    /// One pass over the own buildings; allocates nothing.
    /// </summary>
    internal static Vector2 NearestDropOff(AiPlayer ai, Vector2 at)
    {
        Vector2 best = at;
        float bestDistance = float.MaxValue;
        for (int k = 0; k < ai.OwnBuildingCount; k++)
        {
            if (ai.OwnBuildingSites[k] || !ai.Data.Buildings[ai.OwnBuildingTypes[k]].DropOff) continue;
            Vector2 centre = ai.BuildingCentre(ai.OwnBuildingTypes[k], ai.OwnBuildingCells[k]);
            float d = Vector2.DistanceSquared(centre, at);
            if (d >= bestDistance) continue;
            bestDistance = d;
            best = centre;
        }
        return best;
    }

    /// <summary>See <see cref="NearestNode(AiPlayer, byte, in SeenUnit, out int, out EntityHandle)"/>: measured from <paramref name="from"/>.</summary>
    private static int NearestNode(AiPlayer ai, byte kind, Vector2 from, out int nodeType, out EntityHandle handle)
    {
        ResourceKind want = kind == Gold ? ResourceKind.Gold : ResourceKind.Wood;
        int best = -1, s = -1;
        nodeType = -1;
        handle = default;
        float bestDistance = float.MaxValue;
        // BUG-0671: while the base is defended, no worker is sent to a node within the flee radius of the defense point.
        float flee = ai.Board.Defending ? ai.Rules.WorkerFleeRadius * ai.Rules.WorkerFleeRadius : -1f;
        while (ai.View.NextResource(ref s, out SeenResource node))
        {
            if (ai.Data.Resources[node.TypeId].Resource != want || ai.Board.NodeDropped[s] == node.Handle.Generation) continue;
            Vector2 centre = ai.NodeCentre(node.TypeId, node.Cell);
            if (Vector2.DistanceSquared(centre, ai.Board.DefensePoint) <= flee) continue;
            if (!ai.InGatherReach(centre)) continue; // M6-S5 (BUG-1045): too far from home while the reach holds: unknown
            float d = Vector2.DistanceSquared(centre, from);
            if (d >= bestDistance) continue;
            best = node.Cell;
            bestDistance = d;
            nodeType = node.TypeId;
            handle = node.Handle;
        }
        return best;
    }
}
