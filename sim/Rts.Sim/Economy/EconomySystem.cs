using System;
using System.Numerics;
using Rts.Sim.Commands;
using Rts.Sim.Data;
using Rts.Sim.Determinism;
using Rts.Sim.Entities;
using Rts.Sim.Map;
using Rts.Sim.Orders;

namespace Rts.Sim.Economy;

/// <summary>
/// Tick phase 4 (docs/03 "Economy implementation", M3-2): the worker gather / return loop with automatic
/// drop-off, plus the apply step of <see cref="CommandKind.Gather"/> and the dev command
/// <see cref="CommandKind.SpawnBuilding"/>.
/// </summary>
/// <remarks>
/// A worker is on a gather loop while <see cref="UnitStore.GatherNode"/> is set. It walks with the Move
/// machinery (state <see cref="UnitState.Moving"/>) to the nearest passable cell 4-adjacent to the node,
/// works while its center is within <see cref="EconomyConstants.Reach"/> of the footprint
/// (<see cref="UnitState.Gathering"/>), carries a full load to the nearest own finished drop-off by straight-line
/// distance, deposits into the player's total and goes back. Standing out of reach (behind other
/// workers, or after giving up) it walks again every <see cref="EconomyConstants.RetryTicks"/>. Only
/// exposed nodes (a passable cell 4-adjacent to the footprint) are gathered, so a forest is eaten from
/// the outside and felling never leaves a pocket (BUG-0075). Every search is a bounded scan in slot or
/// cell order: no allocation, no dictionaries.
/// </remarks>
public static class EconomySystem
{
    /// <summary>Phase 4: advances every live unit on a gather loop, in slot order.</summary>
    public static void Run(World world)
    {
        UnitStore u = world.Units;
        // M6-SH2 (BUG-1520): one scan a tick lists the drop-off sites, so the walking re-pick below costs nothing while none
        // is being built, and (BUG-1538) a loaded walker then tests the few sites, not every building slot.
        bool sites = ListDropOffSites(world) > 0;
        for (int i = 0; i < u.Capacity; i++)
        {
            if (u.Alive[i] && OnLoop(u, i)) Step(world, i, sites);
        }
    }

    /// <summary>True while unit <paramref name="i"/> has a gather order (a node handle; real handles never have generation 0).</summary>
    public static bool OnLoop(UnitStore units, int i) => units.GatherNode[i].Generation != 0;

    /// <summary>True if the unit's type fills the worker slot (only workers gather).</summary>
    internal static bool IsWorker(World world, int i) => world.Data.Units[world.Units.TypeId[i]].IsWorker;

    private static void Step(World world, int i, bool sites)
    {
        UnitStore u = world.Units;
        bool full = u.Cargo[i] >= world.Data.CarryOf(u.TypeId[i]); // M7-7: the worker's own carry, else the rules'
        if (u.QueueCount[i] > 0)
        {
            // M6-S18 (BUG-1490): a loop started from the queue with orders behind it makes exactly one trip wherever the
            // worker stood: no early end, and its node gone ends the trip instead of moving it to another node.
            if (u.QueuedGather[i])
            {
                if (!full && OneTripNodeGone(world, i)) return;
            }
            // M6-S11: orders Shift-queued behind the loop start once the trip in hand is done (see EndsForQueue).
            else if (EndsForQueue(world, i))
            {
                EndLoop(u, i);
                return;
            }
        }
        if (u.State[i] == UnitState.Moving)
        {
            // Walking a leg. A node gone while the worker walks to it is replaced now, not on arrival.
            if (!full && !world.Resources.IsAlive(u.GatherNode[i]))
            {
                if (Retarget(world, i)) WalkToNode(world, i);
                else EndLoop(u, i);
            }
            // M6-SH2 (BUG-1520): a load walking to a drop-off site (a save from before the rule) re-picks a finished one now.
            else if (full && sites && WalksToSite(world, i) && NearestDropOff(world, i) >= 0) StartReturn(world, i);
            return;
        }
        if (full)
        {
            if (InReachOfDropOff(world, i)) Deposit(world, i);
            else Wait(world, i, UnitState.Returning);
            return;
        }
        bool retargeted = false;
        if (!world.Resources.IsAlive(u.GatherNode[i]) || !IsExposed(world, u.GatherNode[i].Index))
        {
            if (!Retarget(world, i))
            {
                EndLoop(u, i);
                return;
            }
            retargeted = true;
        }
        if (InReachOfNode(world, i, u.GatherNode[i].Index)) Work(world, i);
        else if (retargeted) WalkToNode(world, i);
        else Wait(world, i, UnitState.Gathering);
    }

    /// <summary>
    /// M6-S11 (docs/01 2026-11-15 (b) item 5): whether unit <paramref name="i"/>, on a loop with orders queued behind it, ends
    /// the loop now rather than go on with its trip: it has no trip left to finish (nothing carried and not in reach of its
    /// node: walking out, or waiting out of reach) or none it can finish (no own finished drop-off stands, M6-SH2: a site is
    /// none; the cargo is kept). Otherwise
    /// the trip runs as it would with no queue and <see cref="Deposit"/> ends the loop. Read from the queue, cargo and loop alone.
    /// </summary>
    private static bool EndsForQueue(World world, int i)
    {
        UnitStore u = world.Units;
        if (NearestDropOff(world, i) < 0) return true;
        if (u.Cargo[i] > 0) return false;
        EntityHandle node = u.GatherNode[i];
        return !world.Resources.IsAlive(node) || !InReachOfNode(world, i, node.Index);
    }

    /// <summary>
    /// M6-S18 (BUG-1490; docs/02 "Queued orders (Shift)"): the trip of a loop started from the queue with orders behind it
    /// (<see cref="UnitStore.QueuedGather"/>), not full, when its node is gone (walking: no longer alive; standing: also no
    /// longer exposed). It is not moved to another node: with nothing carried the loop ends at once (the queue goes on);
    /// carrying part of a load it takes that to the nearest finished drop-off (a walk already bound there goes on), delivers,
    /// and <see cref="Deposit"/> ends the loop; with no finished drop-off it waits with the load as a full worker does
    /// (M6-SH2). True when it handled the tick; false (node still there) to run the trip as usual.
    /// </summary>
    private static bool OneTripNodeGone(World world, int i)
    {
        UnitStore u = world.Units;
        EntityHandle node = u.GatherNode[i];
        bool walking = u.State[i] == UnitState.Moving;
        if (world.Resources.IsAlive(node) && (walking || IsExposed(world, node.Index))) return false;
        if (u.Cargo[i] == 0)
        {
            EndLoop(u, i);
            return true;
        }
        if (walking)
        {
            if (!InReachOfDropOff(world, u.Owner[i], u.Goal[i])) StartReturn(world, i);
        }
        else if (InReachOfDropOff(world, i)) Deposit(world, i);
        else if (u.State[i] == UnitState.Returning) Wait(world, i, UnitState.Returning);
        else StartReturn(world, i);
        return true;
    }

    /// <summary>One tick of work in reach: progress at the owner's rate (<see cref="World.GoldPerTickOf"/>); each whole unit is taken from the node into the cargo.</summary>
    private static void Work(World world, int i)
    {
        UnitStore u = world.Units;
        int carry = world.Data.CarryOf(u.TypeId[i]); // M7-7 (Request 48)
        EntityHandle node = u.GatherNode[i];
        if (u.State[i] != UnitState.Gathering)
        {
            Vector2 to = u.GatherSite[i] - u.Position[i];
            if (to != Vector2.Zero) u.Facing[i] = SimMath.Atan2(to.Y, to.X);
        }
        Stand(u, i, UnitState.Gathering);
        // M5-4c slice 2: the owner's rate, the data's x (1 + its seat's gather bonus): the data's itself at a bonus of 0.
        int owner = u.Owner[i];
        float progress = u.GatherProgress[i] + (u.CargoKind[i] == ResourceKind.Gold ? world.GoldPerTickOf[owner] : world.WoodPerTickOf[owner]);
        if (progress >= 1f)
        {
            int whole = progress >= int.MaxValue ? int.MaxValue : (int)progress;
            int taken = world.Resources.Take(node, Math.Min(whole, carry - u.Cargo[i]));
            u.Cargo[i] += taken;
            if (taken != 0) world.Ledger.AddCarried(owner, u.CargoKind[i], taken); // M6-S13; M6-SH3: wood too
            progress -= whole;
        }
        u.GatherProgress[i] = progress;
        if (u.Cargo[i] >= carry)
        {
            u.GatherProgress[i] = 0f;
            StartReturn(world, i);
        }
    }

    /// <summary>
    /// A full load: walk to the player's nearest finished drop-off (straight line, chosen now). None finished but one being
    /// built (M6-SH2, BUG-1520): stand where it is, cargo kept, and look again every <see cref="EconomyConstants.RetryTicks"/>
    /// (<see cref="Wait"/>), so it delivers once the site is finished. None at all → Idle, cargo kept.
    /// </summary>
    private static void StartReturn(World world, int i)
    {
        UnitStore u = world.Units;
        if (InReachOfDropOff(world, i))
        {
            Stand(u, i, UnitState.Returning); // deposits next tick
            return;
        }
        int b = NearestDropOff(world, i);
        if (b < 0)
        {
            if (OwnsDropOffSite(world, u.Owner[i])) Stand(u, i, UnitState.Returning);
            else EndLoop(u, i);
            return;
        }
        BuildingDef def = world.Data.Buildings[world.Buildings.TypeId[b]];
        if (!WalkToFootprint(world, i, world.Buildings.Cell[b], def.FootprintWidth, def.FootprintHeight)) Stand(u, i, UnitState.Returning);
    }

    private static void Deposit(World world, int i)
    {
        UnitStore u = world.Units;
        // M6-S1: the delivery is the only gathered-resources count (refunds and starting totals add to the total only).
        world.Ledger.Deliver(u.Owner[i], u.CargoKind[i], u.Cargo[i]);
        if (u.Cargo[i] != 0) world.Ledger.AddCarried(u.Owner[i], u.CargoKind[i], -u.Cargo[i]); // M6-S13; M6-SH3: wood too
        u.Cargo[i] = 0;
        // M6-S11: the trip is done; with orders queued it does not walk out again: the loop ends and phase 7 starts them.
        if (u.QueueCount[i] > 0)
        {
            EndLoop(u, i);
            return;
        }
        // Back to the same node if it still stands exposed, else the depleted-node rule.
        EntityHandle node = u.GatherNode[i];
        if (!world.Resources.IsAlive(node) || !IsExposed(world, node.Index))
        {
            if (!Retarget(world, i))
            {
                EndLoop(u, i);
                return;
            }
        }
        if (InReachOfNode(world, i, u.GatherNode[i].Index)) Stand(u, i, UnitState.Gathering);
        else WalkToNode(world, i);
    }

    /// <summary>Standing out of reach on a leg: count up, and walk the leg again every <see cref="EconomyConstants.RetryTicks"/>.</summary>
    private static void Wait(World world, int i, UnitState state)
    {
        UnitStore u = world.Units;
        if (u.State[i] != state)
        {
            // Just arrived or gave up (Idle), or shoved out of reach while working.
            u.State[i] = state;
            u.StuckTicks[i] = 0;
            return;
        }
        if (++u.StuckTicks[i] < EconomyConstants.RetryTicks) return;
        u.StuckTicks[i] = 0;
        if (state == UnitState.Returning) StartReturn(world, i);
        else WalkToNode(world, i);
    }

    /// <summary>Stands the worker in <paramref name="state"/>: still, its count for <see cref="Wait"/> at 0.</summary>
    internal static void Stand(UnitStore u, int i, UnitState state)
    {
        u.State[i] = state;
        u.Velocity[i] = Vector2.Zero;
        u.StuckTicks[i] = 0;
        u.BestRemaining[i] = float.PositiveInfinity;
    }

    /// <summary>The loop ends: Idle and goal-less like a Stop, cargo kept.</summary>
    private static void EndLoop(UnitStore u, int i)
    {
        Stand(u, i, UnitState.Idle);
        u.GoalCell[i] = -1;
        u.WalkBack[i] = UnitStore.WalkBackNone;
        u.GatherNode[i] = default;
        u.QueuedGather[i] = false; // M6-S18: the one trip, if it was one, is over
    }

    private static void WalkToNode(World world, int i)
    {
        UnitStore u = world.Units;
        int n = u.GatherNode[i].Index;
        ResourceDef def = world.Data.Resources[world.Resources.TypeId[n]];
        if (!WalkToFootprint(world, i, world.Resources.Cell[n], def.FootprintWidth, def.FootprintHeight)) EndLoop(u, i);
    }

    /// <summary>
    /// Walks unit <paramref name="i"/> (Move machinery, a fresh order) to a stand point beside the footprint. The cell is
    /// the passable cell 4-adjacent to the footprint, or (M5-H3, BUG-0790) one of its four diagonal corner cells, with the
    /// least distance from the worker to its center plus <c>CellSize</c> for every other unit standing in it (spatial
    /// hash) unless it is the cell the worker stands in and one of its stand points is free (BUG-0790), ties to the lower
    /// cell index: workers spread
    /// round a crowded mine. In that cell the worker takes one of <see cref="EconomyConstants.StandPointsPerCell"/> stand
    /// points along the shared edge (BUG-0146): the edge's middle and <see cref="EconomyConstants.StandPointSpacing"/>
    /// walker radii to either side, each <see cref="EconomyConstants.GoalInset"/> outside the edge (a corner cell has one,
    /// <c>GoalInset</c> out from the footprint's corner on both axes); the one with the fewest other units on it (center
    /// within the walker's radius), then the nearest, then the middle first. So several workers stand side by side at a
    /// node open on one side, and one that waited out of reach takes a free point on its next retry. False if no such
    /// cell is passable.
    /// </summary>
    internal static bool WalkToFootprint(World world, int i, int anchor, int fw, int fh)
    {
        NavGrid g = world.NavGrid;
        UnitStore u = world.Units;
        Vector2 pos = u.Position[i];
        int w = g.Width, x0 = anchor % w, y0 = anchor / w;
        int best = -1;
        float bestScore = float.PositiveInfinity;
        int ownCell = g.WorldToCell(pos, out int ox, out int oy) ? oy * w + ox : -1;
        for (int k = 0; k < 2 * (fw + fh) + 4; k++)
        {
            FaceCell(x0, y0, fw, fh, k, out int x, out int y);
            if (!g.IsPassable(x, y)) continue;
            int cell = y * w + x;
            // BUG-0790: the worker's own cell, crowded but with a stand point still free, costs no more than an empty one.
            // Counted by units alone, a worker whose own cell had a free point 1.6 m away was sent to the next cell, behind
            // the queue there, and stood out of reach on every retry. Only its own cell: waived for every cell, a free point
            // behind a crowd drew walkers into it and four workers gridlocked a one-sided tree for 5,238 ticks (seed 21).
            int crowd = CellCrowd(world, i, x, y);
            if (crowd > 0 && cell == ownCell && FreeStandPoint(world, i, x, y, x0, y0, fw, fh)) crowd = 0;
            float score = Vector2.Distance(pos, g.CellCenter(x, y)) + crowd * MapConstants.CellSize;
            if (score < bestScore || (score == bestScore && cell < best))
            {
                best = cell;
                bestScore = score;
            }
        }
        if (best < 0) return false;
        OrderSystem.Walk(world, i, best, StandPoint(world, i, best % w, best / w, x0, y0, fw, fh));
        return true;
    }

    /// <summary>
    /// The stand point unit <paramref name="i"/> takes in ring cell (bx, by) of the footprint at (x0, y0): of the cell's
    /// <see cref="EconomyConstants.StandPointsPerCell"/> points along the shared edge, the one with the fewest other
    /// units on it, then the nearest to the worker, ties to the middle (tried first), then the lower side.
    /// </summary>
    private static Vector2 StandPoint(World world, int i, int bx, int by, int x0, int y0, int fw, int fh)
    {
        UnitStore u = world.Units;
        Vector2 pos = u.Position[i], best = default;
        int bestCrowd = int.MaxValue;
        float bestDistance = float.PositiveInfinity;
        for (int p = 0; p < EconomyConstants.StandPointsPerCell; p++)
        {
            Vector2 point = StandPointAt(world, i, bx, by, x0, y0, fw, fh, p);
            int crowd = PointCrowd(world, i, point);
            if (crowd > bestCrowd) continue;
            float distance = Vector2.Distance(pos, point);
            if (crowd < bestCrowd || distance < bestDistance)
            {
                best = point;
                bestCrowd = crowd;
                bestDistance = distance;
            }
        }
        return best;
    }

    /// <summary>
    /// Stand point <paramref name="p"/> of ring cell (bx, by) for unit <paramref name="i"/>: on the shared edge's middle,
    /// <see cref="EconomyConstants.GoalInset"/> outside it, then <see cref="EconomyConstants.StandPointSpacing"/> walker radii
    /// to the lower side (p = 1) and the upper (p = 2), kept inside the cell. A diagonal corner cell has one point for every p.
    /// </summary>
    private static Vector2 StandPointAt(World world, int i, int bx, int by, int x0, int y0, int fw, int fh, int p)
    {
        const float cs = MapConstants.CellSize, inset = EconomyConstants.GoalInset;
        bool vertical = bx < x0 || bx >= x0 + fw; // the cell shares a vertical edge (left or right of the footprint)
        if (vertical && (by < y0 || by >= y0 + fh))
        {
            // A diagonal corner cell (BUG-0790): one point, GoalInset out from the footprint's corner along both axes.
            return new Vector2(bx < x0 ? x0 * cs - inset : (x0 + fw) * cs + inset, by < y0 ? y0 * cs - inset : (y0 + fh) * cs + inset);
        }
        Vector2 middle = world.NavGrid.CellCenter(bx, by);
        if (bx < x0) middle.X = x0 * cs - inset;
        else if (bx >= x0 + fw) middle.X = (x0 + fw) * cs + inset;
        else if (by < y0) middle.Y = y0 * cs - inset;
        else middle.Y = (y0 + fh) * cs + inset;
        // The outer points stay inside the cell, so the goal point is always in the goal cell.
        float gap = MathF.Min(EconomyConstants.StandPointSpacing * world.Units.Radius[i], cs * 0.5f - inset);
        Vector2 along = vertical ? new Vector2(0f, gap) : new Vector2(gap, 0f);
        return middle + along * (p == 0 ? 0f : p == 1 ? -1f : 1f);
    }

    /// <summary>Whether some stand point of ring cell (bx, by) has nobody on it (<see cref="PointCrowd"/> 0), BUG-0790.</summary>
    private static bool FreeStandPoint(World world, int i, int bx, int by, int x0, int y0, int fw, int fh)
    {
        for (int p = 0; p < EconomyConstants.StandPointsPerCell; p++)
            if (PointCrowd(world, i, StandPointAt(world, i, bx, by, x0, y0, fw, fh, p)) == 0) return true;
        return false;
    }

    /// <summary>Live units other than <paramref name="i"/> whose center lies in cell (x, y), from the spatial hash (rebuilt after this tick's commands).</summary>
    private static int CellCrowd(World world, int i, int x, int y)
    {
        const float cs = MapConstants.CellSize;
        var min = new Vector2(x * cs, y * cs);
        var max = new Vector2((x + 1) * cs, (y + 1) * cs);
        int[] near = world.Neighbors; // movement's scratch: free in phases 1 to 7
        int count = world.Spatial.QueryRect(min, max, near), crowd = 0;
        UnitStore u = world.Units;
        for (int k = 0; k < count; k++)
        {
            int j = near[k];
            if (j == i) continue;
            Vector2 p = u.Position[j];
            if (p.X >= min.X && p.X < max.X && p.Y >= min.Y && p.Y < max.Y) crowd++;
        }
        return crowd;
    }

    /// <summary>Live units other than <paramref name="i"/> standing on <paramref name="point"/> (center within i's radius of it), from the spatial hash.</summary>
    private static int PointCrowd(World world, int i, Vector2 point)
    {
        int[] near = world.Neighbors;
        int count = world.Spatial.QueryRadius(point, world.Units.Radius[i], near), crowd = 0;
        for (int k = 0; k < count; k++)
        {
            if (near[k] != i) crowd++;
        }
        return crowd;
    }

    /// <summary>
    /// Cell <paramref name="k"/> of the cells a footprint walk may stand in: the <c>2 (fw + fh)</c> 4-adjacent ring cells
    /// (<see cref="RingCell"/>), then the four diagonal corner cells in <see cref="RingCell"/>'s terms: above-left,
    /// above-right, below-left, below-right (lower y first; BUG-0790: a worker stood in a corner cell out of reach while the
    /// corner's own spot in reach stayed free, since no stand point was ever offered there).
    /// </summary>
    private static void FaceCell(int x0, int y0, int fw, int fh, int k, out int x, out int y)
    {
        int ring = 2 * (fw + fh);
        if (k < ring)
        {
            RingCell(x0, y0, fw, fh, k, out x, out y);
            return;
        }
        k -= ring;
        x = (k & 1) == 0 ? x0 - 1 : x0 + fw;
        y = k < 2 ? y0 - 1 : y0 + fh;
    }

    /// <summary>The <paramref name="k"/>-th cell (0 to 2 (w + h) - 1) 4-adjacent to the footprint: the row above, the row below, the column left, the column right.</summary>
    private static void RingCell(int x0, int y0, int fw, int fh, int k, out int x, out int y)
    {
        if (k < fw) { x = x0 + k; y = y0 - 1; return; }
        k -= fw;
        if (k < fw) { x = x0 + k; y = y0 + fh; return; }
        k -= fw;
        if (k < fh) { x = x0 - 1; y = y0 + k; return; }
        x = x0 + fw;
        y = y0 + k - fh;
    }

    /// <summary>True if node slot <paramref name="n"/> has a passable cell 4-adjacent to its footprint (the exposure rule, BUG-0075).</summary>
    internal static bool IsExposed(World world, int n)
    {
        NavGrid g = world.NavGrid;
        ResourceDef def = world.Data.Resources[world.Resources.TypeId[n]];
        int anchor = world.Resources.Cell[n], x0 = anchor % g.Width, y0 = anchor / g.Width;
        for (int k = 0; k < 2 * (def.FootprintWidth + def.FootprintHeight); k++)
        {
            RingCell(x0, y0, def.FootprintWidth, def.FootprintHeight, k, out int x, out int y);
            if (g.IsPassable(x, y)) return true;
        }
        return false;
    }

    /// <summary>Distance (m) from <paramref name="p"/> to the footprint rectangle at <paramref name="anchor"/> is at most <see cref="EconomyConstants.Reach"/>.</summary>
    internal static bool InReach(NavGrid g, Vector2 p, int anchor, int fw, int fh)
    {
        const float cs = MapConstants.CellSize;
        float x0 = anchor % g.Width * cs, y0 = anchor / g.Width * cs;
        float dx = MathF.Max(MathF.Max(x0 - p.X, p.X - (x0 + fw * cs)), 0f);
        float dy = MathF.Max(MathF.Max(y0 - p.Y, p.Y - (y0 + fh * cs)), 0f);
        return dx * dx + dy * dy <= EconomyConstants.Reach * EconomyConstants.Reach;
    }

    private static bool InReachOfNode(World world, int i, int n)
    {
        ResourceDef def = world.Data.Resources[world.Resources.TypeId[n]];
        return InReach(world.NavGrid, world.Units.Position[i], world.Resources.Cell[n], def.FootprintWidth, def.FootprintHeight);
    }

    /// <summary>Whether unit <paramref name="i"/> stands in reach of one of its player's finished drop-offs (M6-SH2, BUG-1520: a site is none).</summary>
    private static bool InReachOfDropOff(World world, int i) => InReachOfDropOff(world, world.Units.Owner[i], world.Units.Position[i]);

    /// <summary>Whether <paramref name="p"/> is in reach of a finished drop-off of <paramref name="owner"/>'s.</summary>
    private static bool InReachOfDropOff(World world, int owner, Vector2 p)
    {
        BuildingStore b = world.Buildings;
        for (int k = 0; k < b.Capacity; k++)
        {
            if (!b.Alive[k] || b.Owner[k] != owner || b.UnderConstruction[k]) continue;
            BuildingDef def = world.Data.Buildings[b.TypeId[k]];
            if (def.DropOff && InReach(world.NavGrid, p, b.Cell[k], def.FootprintWidth, def.FootprintHeight)) return true;
        }
        return false;
    }

    /// <summary>
    /// M6-SH2 (BUG-1520): whether unit <paramref name="i"/>'s walk ends in reach of an own drop-off site and of no finished
    /// drop-off: a return leg begun before sites stopped being drop-offs (a save from before the rule).
    /// </summary>
    private static bool WalksToSite(World world, int i)
    {
        int owner = world.Units.Owner[i];
        Vector2 goal = world.Units.Goal[i];
        return InReachOfListedSite(world, owner, goal) && !InReachOfDropOff(world, owner, goal);
    }

    /// <summary>Whether <paramref name="p"/> is in reach of one of <paramref name="owner"/>'s drop-off sites this tick (<see cref="World.DropOffSites"/>).</summary>
    private static bool InReachOfListedSite(World world, int owner, Vector2 p)
    {
        BuildingStore b = world.Buildings;
        for (int k = 0; k < world.DropOffSiteCount; k++)
        {
            int s = world.DropOffSites[k];
            if (b.Owner[s] != owner) continue;
            BuildingDef def = world.Data.Buildings[b.TypeId[s]];
            if (InReach(world.NavGrid, p, b.Cell[s], def.FootprintWidth, def.FootprintHeight)) return true;
        }
        return false;
    }

    /// <summary>Whether <paramref name="owner"/> has a drop-off under construction.</summary>
    private static bool OwnsDropOffSite(World world, int owner)
    {
        BuildingStore b = world.Buildings;
        for (int k = 0; k < b.Capacity; k++)
            if (b.Alive[k] && b.UnderConstruction[k] && b.Owner[k] == owner && world.Data.Buildings[b.TypeId[k]].DropOff) return true;
        return false;
    }

    /// <summary>Lists every player's drop-off sites in <see cref="World.DropOffSites"/> (slot order) and returns their count.</summary>
    private static int ListDropOffSites(World world)
    {
        BuildingStore b = world.Buildings;
        int n = 0;
        for (int k = 0; k < b.Capacity; k++)
            if (b.Alive[k] && b.UnderConstruction[k] && world.Data.Buildings[b.TypeId[k]].DropOff) world.DropOffSites[n++] = k;
        world.DropOffSiteCount = n;
        return n;
    }

    /// <summary>Slot of the player's finished drop-off whose footprint center is nearest unit <paramref name="i"/> (ties to the lower slot), or -1 (M6-SH2, BUG-1520: a site is none).</summary>
    private static int NearestDropOff(World world, int i)
    {
        BuildingStore b = world.Buildings;
        int owner = world.Units.Owner[i], best = -1;
        float bestD2 = float.PositiveInfinity;
        for (int k = 0; k < b.Capacity; k++)
        {
            if (!b.Alive[k] || b.Owner[k] != owner || b.UnderConstruction[k]) continue;
            BuildingDef def = world.Data.Buildings[b.TypeId[k]];
            if (!def.DropOff) continue;
            float d2 = Vector2.DistanceSquared(world.Units.Position[i], Center(world.NavGrid, b.Cell[k], def.FootprintWidth, def.FootprintHeight));
            if (d2 < bestD2)
            {
                best = k;
                bestD2 = d2;
            }
        }
        return best;
    }

    /// <summary>Center (m) of the footprint at <paramref name="anchor"/>.</summary>
    internal static Vector2 Center(NavGrid g, int anchor, int fw, int fh) =>
        new((anchor % g.Width + fw * 0.5f) * MapConstants.CellSize, (anchor / g.Width + fh * 0.5f) * MapConstants.CellSize);

    /// <summary>The depleted-node rule: the nearest exposed node of the loop's kind within <c>nodeSearchRadius</c> of the old node's center becomes the loop's node.</summary>
    private static bool Retarget(World world, int i)
    {
        UnitStore u = world.Units;
        int n = NearestExposedNode(world, u.GatherSite[i], (int)u.CargoKind[i]);
        if (n < 0) return false;
        SetNode(world, i, n);
        return true;
    }

    private static void SetNode(World world, int i, int n)
    {
        ResourceStore r = world.Resources;
        ResourceDef def = world.Data.Resources[r.TypeId[n]];
        world.Units.GatherNode[i] = r.HandleOf(n);
        world.Units.GatherSite[i] = Center(world.NavGrid, r.Cell[n], def.FootprintWidth, def.FootprintHeight);
    }

    /// <summary>Slot of the live exposed node (of <paramref name="kind"/>, or any kind for -1) whose center is nearest <paramref name="from"/> and within <c>nodeSearchRadius</c>, ties to the lower slot; -1 if none.</summary>
    private static int NearestExposedNode(World world, Vector2 from, int kind)
    {
        ResourceStore r = world.Resources;
        float radius = world.Data.Rules.NodeSearchRadius, bestD2 = radius * radius;
        int best = -1;
        for (int n = 0; n < r.Capacity; n++)
        {
            if (!r.Alive[n]) continue;
            ResourceDef def = world.Data.Resources[r.TypeId[n]];
            if (kind >= 0 && (int)def.Resource != kind) continue;
            float d2 = Vector2.DistanceSquared(from, Center(world.NavGrid, r.Cell[n], def.FootprintWidth, def.FootprintHeight));
            if (d2 > bestD2 || (d2 == bestD2 && best >= 0) || !IsExposed(world, n)) continue;
            best = n;
            bestD2 = d2;
        }
        return best;
    }

    /// <summary>
    /// The node a Gather at <paramref name="target"/> works: the node covering that cell if it is exposed; if it
    /// isn't, the nearest exposed node of its kind from its center; on a cell without a node, the nearest
    /// exposed node of either kind from the target. All within <c>nodeSearchRadius</c>; -1 if none.
    /// </summary>
    internal static int ResolveNode(World world, Vector2 target)
    {
        NavGrid g = world.NavGrid;
        if (!g.WorldToCell(target, out int x, out int y)) return -1;
        if ((g.FlagsAt(x, y) & NavFlags.Resource) == 0) return NearestExposedNode(world, target, -1);
        ResourceStore r = world.Resources;
        for (int n = 0; n < r.Capacity; n++)
        {
            if (!r.Alive[n]) continue;
            ResourceDef def = world.Data.Resources[r.TypeId[n]];
            int ax = r.Cell[n] % g.Width, ay = r.Cell[n] / g.Width;
            if (x < ax || y < ay || x >= ax + def.FootprintWidth || y >= ay + def.FootprintHeight) continue;
            if (IsExposed(world, n)) return n;
            return NearestExposedNode(world, Center(g, r.Cell[n], def.FootprintWidth, def.FootprintHeight), (int)def.Resource);
        }
        return -1;
    }

    /// <summary>
    /// Starts unit <paramref name="i"/>'s gather loop on node slot <paramref name="n"/> (a resolved Gather):
    /// cargo of the other kind is discarded; a full load goes to a drop-off first; in reach it works at once,
    /// else it walks.
    /// </summary>
    internal static void StartGather(World world, int i, int n)
    {
        UnitStore u = world.Units;
        ResourceKind kind = world.Data.Resources[world.Resources.TypeId[n]].Resource;
        if (u.CargoKind[i] != kind)
        {
            if (u.Cargo[i] != 0) world.Ledger.AddCarried(u.Owner[i], u.CargoKind[i], -u.Cargo[i]); // M6-S13; M6-SH3: wood too
            u.Cargo[i] = 0; // AoE II rule: a load of the other resource is dropped (docs/03 "Implementation (M3-2)")
            u.GatherProgress[i] = 0f;
            u.CargoKind[i] = kind;
        }
        SetNode(world, i, n);
        u.Hold[i] = false;
        u.BuildTarget[i] = default; // a Gather ends building or repairing (M3-3)
        u.WalkBack[i] = UnitStore.WalkBackNone;
        if (u.Cargo[i] >= world.Data.CarryOf(u.TypeId[i])) StartReturn(world, i);
        else if (InReachOfNode(world, i, n))
        {
            Stand(u, i, UnitState.Gathering);
            u.GoalCell[i] = -1;
        }
        else WalkToNode(world, i);
    }

    /// <summary>
    /// Applies <see cref="CommandKind.SpawnBuilding"/> (dev / tests): a building of <see cref="Command.TypeId"/>
    /// for the player with its anchor (lowest x, y) cell at <see cref="Command.Position"/>. Dropped for an
    /// unknown type, a full store, a footprint that isn't open ground (<see cref="BuildingStore.Fits"/>), a
    /// footprint that would seal ground off (the M3-3 never-seal rule, BUG-0078), or a live unit whose center
    /// lies in the footprint. No faction or cost check: a dev command.
    /// </summary>
    internal static CommandRefusal ApplySpawnBuilding(World world, in Command command)
    {
        NavGrid g = world.NavGrid;
        if ((uint)command.TypeId >= (uint)world.Data.Buildings.Length) return CommandRefusal.SpawnRefused;
        if (!g.WorldToCell(command.Position, out int x, out int y)) return CommandRefusal.SpawnRefused;
        int anchor = y * g.Width + x;
        if (!world.Buildings.Fits(command.TypeId, anchor)) return CommandRefusal.SpawnRefused;
        BuildingDef def = world.Data.Buildings[command.TypeId];
        if (!world.Seal.KeepsConnected(x, y, def.FootprintWidth, def.FootprintHeight)) return CommandRefusal.SpawnRefused;
        const float cs = MapConstants.CellSize;
        float x0 = x * cs, y0 = y * cs, x1 = (x + def.FootprintWidth) * cs, y1 = (y + def.FootprintHeight) * cs;
        UnitStore u = world.Units;
        for (int i = 0; i < u.Capacity; i++)
        {
            if (!u.Alive[i]) continue;
            Vector2 p = u.Position[i];
            if (p.X >= x0 && p.X < x1 && p.Y >= y0 && p.Y < y1) return CommandRefusal.SpawnRefused;
        }
        return world.Buildings.Spawn(command.Player, command.TypeId, anchor, out _) ? CommandRefusal.None : CommandRefusal.SpawnRefused;
    }
}
