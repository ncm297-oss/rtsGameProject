using System;
using System.Numerics;
using Rts.Sim.Combat;
using Rts.Sim.Data;
using Rts.Sim.Entities;
using Rts.Sim.Map;

namespace Rts.Sim.Abilities;

/// <summary>
/// Teleports (M8-5, docs/03 "Implementation (M8-5)"): at the resolve of an ability whose only effect is
/// <see cref="AbilityEffectKind.Teleport"/> (phase 6), the caster and its owner's units round it move to the cast point in
/// that tick, keeping their formation.
/// </summary>
/// <remarks>
/// Carried: the caster (whatever its slot) and every live unit of the caster's owner (no ally's) whose centre is within the
/// ability's radius of the caster's position at the resolve and whose slot is not in <see cref="AbilityEffect.ExceptSlots"/>.
/// The caster wants the cast point, every other unit the cast point plus its offset from the caster. A wanted point on a
/// standable cell (on the map and passable: no cliff, building, resource or pocket) is landed on exactly; otherwise the unit
/// takes the centre of the nearest standable cell within <see cref="SearchRings"/> rings of the wanted cell (any level),
/// never a cell this cast already gave a snapped unit, or stays where it is. The caster goes first (if it cannot be placed
/// nothing moves), then the others by ascending slot. Orders are kept; the per-unit caches that assume a continuous walk
/// are reset (<see cref="Land"/>). M8-6 (BUG-1936): every aimed shot in flight at a unit that moved loses its victim and
/// misses (<see cref="ProjectileSystem.LoseMovedVictims"/>). No allocation: the carried list borrows <see cref="World.Neighbors"/>
/// (free in phase 6, and given back at the end of the resolve) and the given cells the flow-field builder's idle per-cell
/// scratch, as a summon does.
/// </remarks>
public static class TeleportSystem
{
    /// <summary>
    /// How far round its wanted cell a unit that cannot land exactly looks for a standable cell, in rings (ring 1: the 8
    /// cells next to it; 3 rings reach 6 m each way). A unit with none within that many rings stays behind. A rule of the
    /// mechanism (beside <see cref="SummonSystem.SearchRings"/>), not a stat.
    /// </summary>
    internal const int SearchRings = 3;

    // The spatial hash holds this tick's positions (phase 1, and any summon or teleport since rebuilds it); as the other
    // resolves do, the query reaches a little past the radius and the exact test decides.
    private const float QuerySlack = 0.5f;

    // A cell of the borrowed scratch this cast gave a snapped unit (the box is cleared to 0 before the first snap).
    private const int Given = 1;

    /// <summary>Whether <paramref name="a"/> is a teleport ability: the loader makes a teleport effect an ability's only effect.</summary>
    internal static bool IsTeleport(AbilityDef a) => a.Effects.Length == 1 && a.Effects[0].Kind == AbilityEffectKind.Teleport;

    /// <summary>
    /// The resolve of teleport <paramref name="a"/> cast by live unit slot <paramref name="caster"/> at <paramref name="point"/>
    /// (see the type's remarks). The spatial hash is rebuilt once when anything moved, so a later resolve this tick sees the
    /// units where they stand.
    /// </summary>
    internal static void Teleport(World world, int caster, AbilityDef a, Vector2 point)
    {
        UnitStore u = world.Units;
        GameData data = world.Data;
        int owner = u.Owner[caster];
        int except = a.Effects[0].ExceptSlots;
        Vector2 from = u.Position[caster];
        float r2 = a.Radius * a.Radius;

        int[] carried = world.Neighbors;
        int found = Math.Min(world.Spatial.QueryRadius(from, a.Radius + QuerySlack, carried), carried.Length);
        int n = 0;
        for (int e = 0; e < found; e++)
        {
            int j = carried[e];
            if (j == caster || !u.Alive[j] || u.Owner[j] != owner || Vector2.DistanceSquared(u.Position[j], from) > r2) continue;
            if ((except & (1 << (int)data.Units[u.TypeId[j]].Slot)) != 0) continue;
            carried[n++] = j;
        }
        // The hash lists by bucket; the rule's order is by slot.
        carried.AsSpan(0, n).Sort();

        bool boxCleared = false;
        if (!Place(world, caster, point, point, a.Radius, ref boxCleared)) return; // the caster can't be placed: nothing moves
        // M8-6 (BUG-1936): the units that moved stay listed (ascending, in place: entry k is read before it can be
        // overwritten), so one pass over the shots in flight below finds theirs. A unit left where it stood (no cell, or set
        // down exactly on its own place) has not moved and is not listed.
        int movedCaster = u.Position[caster] != from ? caster : -1;
        int moved = 0;
        for (int k = 0; k < n; k++)
        {
            int j = carried[k];
            Vector2 was = u.Position[j];
            if (Place(world, j, point + (was - from), point, a.Radius, ref boxCleared) && u.Position[j] != was) carried[moved++] = j;
        }
        ProjectileSystem.LoseMovedVictims(world, movedCaster, carried, moved);
        world.Spatial.Rebuild(u);
    }

    /// <summary>
    /// Puts unit slot <paramref name="i"/> on <paramref name="wanted"/> if it is standable, else on the nearest free
    /// standable cell's centre within <see cref="SearchRings"/> (<see cref="Snap"/>); false (the unit untouched) for none.
    /// </summary>
    private static bool Place(World world, int i, Vector2 wanted, Vector2 point, float radius, ref bool boxCleared)
    {
        NavGrid g = world.NavGrid;
        if (g.WorldToCell(wanted, out int x, out int y) && g.IsPassable(x, y))
        {
            Land(world, i, wanted);
            return true;
        }
        int[] given = world.FlowFields.BuildScratch;
        if (!boxCleared)
        {
            ClearBox(g, given, point, radius);
            boxCleared = true;
        }
        int cell = Snap(g, wanted, given);
        if (cell < 0) return false;
        given[cell] = Given;
        Land(world, i, g.CellCenter(cell % g.Width, cell / g.Width));
        return true;
    }

    /// <summary>
    /// Clears the borrowed scratch over every cell a snap of this cast may read: the wanted points lie within
    /// <paramref name="radius"/> of <paramref name="point"/> (an offset from the caster is at most the radius), and a snap
    /// reads <see cref="SearchRings"/> rings round a wanted cell. One more cell each way covers the float edge.
    /// </summary>
    private static void ClearBox(NavGrid g, int[] given, Vector2 point, float radius)
    {
        int half = (int)MathF.Ceiling(radius / MapConstants.CellSize) + SearchRings + 1;
        int cx = (int)MathF.Floor(point.X / MapConstants.CellSize), cy = (int)MathF.Floor(point.Y / MapConstants.CellSize);
        int x0 = Math.Max(0, cx - half), x1 = Math.Min(g.Width - 1, cx + half);
        int y0 = Math.Max(0, cy - half), y1 = Math.Min(g.Height - 1, cy + half);
        if (x0 > x1) return;
        for (int y = y0; y <= y1; y++) Array.Clear(given, y * g.Width + x0, x1 - x0 + 1);
    }

    /// <summary>
    /// The nearest standable cell (index <c>y * Width + x</c>) to <paramref name="wanted"/> that this cast gave no snapped unit,
    /// ring by ring round the wanted cell (which may lie off the map) out to <see cref="SearchRings"/>; -1 for none. Within a
    /// ring the cell whose centre is nearest the wanted point wins, ties to the lower cell index (the ring is read in index
    /// order: rows top to bottom, x ascending). Any height level: the spell crosses cliffs.
    /// </summary>
    internal static int Snap(NavGrid g, Vector2 wanted, int[] given)
    {
        int wx = (int)MathF.Floor(wanted.X / MapConstants.CellSize), wy = (int)MathF.Floor(wanted.Y / MapConstants.CellSize);
        for (int r = 1; r <= SearchRings; r++)
        {
            int best = -1;
            float bestD2 = float.PositiveInfinity;
            for (int y = wy - r; y <= wy + r; y++)
            {
                if (y == wy - r || y == wy + r)
                {
                    for (int x = wx - r; x <= wx + r; x++) Consider(g, given, x, y, wanted, ref best, ref bestD2);
                }
                else
                {
                    Consider(g, given, wx - r, y, wanted, ref best, ref bestD2);
                    Consider(g, given, wx + r, y, wanted, ref best, ref bestD2);
                }
            }
            if (best >= 0) return best;
        }
        return -1;
    }

    private static void Consider(NavGrid g, int[] given, int x, int y, Vector2 wanted, ref int best, ref float bestD2)
    {
        if (!g.IsPassable(x, y)) return; // off the map too
        int c = y * g.Width + x;
        if (given[c] == Given) return;
        float d2 = Vector2.DistanceSquared(wanted, g.CellCenter(x, y));
        if (d2 >= bestD2) return;
        best = c;
        bestD2 = d2;
    }

    /// <summary>
    /// Unit slot <paramref name="i"/> stands at <paramref name="at"/> from now: <see cref="UnitStore.Position"/> and
    /// <see cref="UnitStore.PrevPosition"/> both (so a view draws no slide across the map), facing and orders kept. Reset, as
    /// they measure a walk that the jump broke: the stuck count and progress mark (<see cref="UnitStore.StuckTicks"/>,
    /// <see cref="UnitStore.BestRemaining"/>), the flank memory (<see cref="UnitStore.Flank"/>); for a unit not walking, the
    /// arrived anchor (<see cref="UnitStore.GoalCell"/>) and a pending walk-back (spent, so it never walks back to the old
    /// place); a chase's progress marks (<see cref="CombatSystem.RestartChase"/>); a retaliation's anchor moves with the unit.
    /// </summary>
    private static void Land(World world, int i, Vector2 at)
    {
        UnitStore u = world.Units;
        Vector2 delta = at - u.Position[i];
        u.Position[i] = at;
        u.PrevPosition[i] = at;
        u.StuckTicks[i] = 0;
        u.BestRemaining[i] = float.PositiveInfinity;
        u.Flank[i] = 0;
        if (u.State[i] != UnitState.Moving)
        {
            u.GoalCell[i] = -1;
            if (u.WalkBack[i] >= UnitStore.WalkBackPending) u.WalkBack[i] = UnitStore.WalkBackUsed;
        }
        if (u.Mode[i] is CombatMode.Retaliate or CombatMode.Returning) u.AnchorPosition[i] += delta;
        CombatSystem.RestartChase(world, i);
    }
}
