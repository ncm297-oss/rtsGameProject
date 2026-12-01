namespace Rts.Sim.Combat;

/// <summary>
/// M6-S18 (Request 61, BUG-1983): how a unit's last swing ended, kept per unit in <see cref="Entities.UnitStore.LastSwing"/>
/// for the view (an arm or a log drawn after a load). Written by <see cref="CombatSystem"/> where each case happens, overwritten
/// by the next swing, <see cref="None"/> for a fresh slot. Saved, not hashed (it changes no rule; docs/01 2026-11-30 (b) (2)).
/// </summary>
public enum SwingEnd : byte
{
    /// <summary>No swing has ended since the unit was spawned.</summary>
    None = 0,

    /// <summary>
    /// The windup ended before its release tick: the target lost or switched, a Stop, a new order (written on the tick the
    /// windup is dropped, with two or more of its ticks still to run).
    /// </summary>
    GivenUp = 1,

    /// <summary>
    /// The release tick came and nothing left: the target inside the minimum range, past range and grace, gone or out of
    /// sight on that tick, or a blow that does nothing (written on the release tick).
    /// </summary>
    ReleasedNothing = 2,

    /// <summary>A projectile left or a melee hit was dealt (written on the release tick, phase 10).</summary>
    Released = 3,
}
