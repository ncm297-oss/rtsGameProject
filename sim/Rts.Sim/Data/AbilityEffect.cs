using System.Collections.Immutable;

namespace Rts.Sim.Data;

/// <summary>One entry of an ability's <c>effects</c> (M4-4a), converted to sim units; the fields a kind doesn't use are -1 / 0.</summary>
public readonly record struct AbilityEffect
{
    /// <summary>What it does.</summary>
    public AbilityEffectKind Kind { get; init; }
    /// <summary>Damage: the damage type id; -1 otherwise.</summary>
    public int DamageType { get; init; }
    /// <summary>Damage: the attack value of the hit (at least 1); 0 otherwise.</summary>
    public int Amount { get; init; }
    /// <summary>ApplyStatus: the status id; -1 otherwise.</summary>
    public int Status { get; init; }
    /// <summary>ApplyStatus: damage per second (a whole number, at least 1) for damage over time, the fraction 0-1 (exclusive) for a slow; 0 otherwise.</summary>
    public float Magnitude { get; init; }
    /// <summary>ApplyStatus: how long the status lasts, in ticks (at least 1); 0 otherwise.</summary>
    public int DurationTicks { get; init; }
    /// <summary>Damage (M4-4b-1): other players' buildings whose footprint is within the radius take the hit too, as structure.</summary>
    public bool Buildings { get; init; }
    /// <summary>Damage (M4-4b-1): the fraction 0-1 of its hit the caster's own units in the radius take (the caster too; never own buildings); 0 for none.</summary>
    public float FriendlyFire { get; init; }
    /// <summary>CreateZone (M4-4b-2): the zone hides its cells from the other players' units outside it; false otherwise.</summary>
    public bool BlocksVision { get; init; }
    /// <summary>CreateZone (M4-4b-2): the statuses the zone applies to the units inside every tick, in file order; empty otherwise.</summary>
    public ImmutableArray<ZoneStatus> ZoneStatuses { get; init; }
    /// <summary>Spawn (M4-4b-3b): the unit type id summoned (the ability's own faction); -1 otherwise.</summary>
    public int Unit { get; init; }
    /// <summary>Spawn (M4-4b-3b): how many units, 1 to <see cref="DataLimits.MaxSummonCount"/>; 0 otherwise.</summary>
    public int Count { get; init; }
    /// <summary>Spawn (M4-4b-3b): ticks from the resolve until the summoned units are taken away (at least 1); 0 otherwise.</summary>
    public int LifetimeTicks { get; init; }
    /// <summary>Teleport (M8-5): the unit slots the teleport leaves behind (<c>exceptSlots</c>; never the caster), bit <c>1 &lt;&lt; (int)</c><see cref="UnitSlot"/> each; 0 otherwise.</summary>
    public int ExceptSlots { get; init; }
}
