using System;
using System.Collections.Immutable;

namespace Rts.Sim.Data;

/// <summary>One unit type from <c>factions/&lt;id&gt;/units.json</c>, converted to sim units (ticks, half-pop).</summary>
public sealed class UnitDef
{
    internal UnitDef()
    {
    }

    /// <summary>Dense unit id (index into <see cref="GameData.Units"/>).</summary>
    public int Id { get; init; }
    /// <summary>String id, e.g. <c>malazan_crossbowman</c>.</summary>
    public required string Key { get; init; }
    /// <summary>Owning faction id.</summary>
    public int Faction { get; init; }
    /// <summary>Template slot, or (M8-6) <see cref="SummonedSlot"/> for a <c>"slot": "summoned"</c> row.</summary>
    public UnitSlot Slot { get; init; }
    /// <summary>True for the worker slot (<see cref="UnitSlot.Worker"/>): the one "is a worker" rule (gathering, building, combat's scan rule, the AI, the M6-S1 army value).</summary>
    public bool IsWorker => Slot == UnitSlot.Worker;

    /// <summary>
    /// M8-6 (Request 56 G6): the <see cref="Slot"/> of a <c>"slot": "summoned"</c> row (<see cref="DataLimits.SummonedSlotId"/>),
    /// one past the seven template slots. Deliberately not a member of <see cref="UnitSlot"/>: that enum is "the seven template
    /// slots" (its values index the seven-wide tables: the AI's counter memory, <c>ai.counters</c>, the <c>exceptSlots</c> bits),
    /// and every reader of a slot as an index guards against this value. A summoned-slot type is no worker and no siege.
    /// </summary>
    /// <remarks>A static property, not a <c>const</c>: a def type exposes no public field (<c>QA/DataLoaderQaTests.GameDataTypes_ExposeOnlyImmutableMembers</c>).</remarks>
    public static UnitSlot SummonedSlot => (UnitSlot)7;

    /// <summary>
    /// M8-6: whether the row is <c>"slot": "summoned"</c>: outside the one-per-slot rule, never trained (no <c>trainedAt</c>,
    /// cost, pop or train time; the Train command refuses it as <see cref="Economy.TrainError.NotTrainedHere"/>), made only by a
    /// <c>spawn</c> effect. What a summoned unit is in play (free, no population, expiry, the defeat and draw rules) is keyed
    /// on <see cref="Entities.UnitStore.IsSummoned"/>, not on this.
    /// </summary>
    public bool IsSummonedSlot => Slot == SummonedSlot;
    /// <summary>Player-facing name.</summary>
    public required string DisplayName { get; init; }
    /// <summary>Player-facing tooltip text.</summary>
    public required string Description { get; init; }
    /// <summary>Model path under assets, unresolved until M2/M6.</summary>
    public required string Model { get; init; }
    /// <summary>Maximum hit points.</summary>
    public int Hp { get; init; }
    /// <summary>Flat armor.</summary>
    public int Armor { get; init; }
    /// <summary>Armor class id into <see cref="DamageTable"/>.</summary>
    public int ArmorClass { get; init; }
    /// <summary>The unit's attack.</summary>
    public required AttackDef Attack { get; init; }
    /// <summary>Movement speed in meters per tick.</summary>
    public float SpeedPerTick { get; init; }
    /// <summary>Sight radius in meters.</summary>
    public float Sight { get; init; }
    /// <summary>Collision radius in meters.</summary>
    public float Radius { get; init; }
    /// <summary>Gold cost.</summary>
    public int CostGold { get; init; }
    /// <summary>Wood cost.</summary>
    public int CostWood { get; init; }
    /// <summary>Population cost in half-pop units (pop 1 = 2, pop 1.5 = 3).</summary>
    public int HalfPop { get; init; }
    /// <summary>Ticks to train.</summary>
    public int TrainTicks { get; init; }
    /// <summary>String id of the building type that trains it (<c>trainedAt</c>).</summary>
    public required string TrainedAt { get; init; }
    /// <summary>Building type id (index into <see cref="GameData.Buildings"/>) of <see cref="TrainedAt"/>, resolved at load (M3-4): an own-faction building; -1 in hand-built data.</summary>
    /// <remarks>Set once by the loader after the buildings are read; never written afterwards.</remarks>
    public int TrainedAtTypeId { get; internal set; } = -1;
    /// <summary>Building / tech ids required to train it, as written: each names one (checked at load, M3-5). Kept for tools; the sim reads <see cref="RequiresTechs"/> / <see cref="RequiresBuildings"/>.</summary>
    public required ImmutableArray<string> Requires { get; init; }
    /// <summary><see cref="Requires"/>' tech ids, resolved at load (M3-6), ascending: each must be researched to queue the unit.</summary>
    /// <remarks>Set once by the loader; never written afterwards. Empty in hand-built data.</remarks>
    public ImmutableArray<int> RequiresTechs { get; internal set; } = ImmutableArray<int>.Empty;
    /// <summary><see cref="Requires"/>' building type ids, resolved at load (M3-6), ascending: the player needs an own finished building of each type.</summary>
    /// <remarks>Set once by the loader; never written afterwards. Empty in hand-built data.</remarks>
    public ImmutableArray<int> RequiresBuildings { get; internal set; } = ImmutableArray<int>.Empty;
    /// <summary>Free-form tags used by bonuses and targeting (e.g. <c>infantry</c>).</summary>
    public required ImmutableArray<string> Tags { get; init; }
    /// <summary>
    /// Ability ids (index into <see cref="GameData.Abilities"/>) of the unit's <c>abilities</c> list, in file order (M4-4a):
    /// own-faction abilities, at most <see cref="DataLimits.MaxUnitAbilities"/>, no repeats. A <c>UseAbility</c> names one by
    /// its index in this list.
    /// </summary>
    /// <remarks>Set once by the loader; never written afterwards. Empty in hand-built data and for a unit without abilities.</remarks>
    public ImmutableArray<int> Abilities { get; internal set; } = ImmutableArray<int>.Empty;
    /// <summary>
    /// The unit's <c>passives</c> in file order (M4-4b-3a): at most <see cref="DataLimits.MaxUnitPassives"/>, one per trigger.
    /// Data, so never hashed as state; <see cref="GameData.ContentHash"/> covers it.
    /// </summary>
    /// <remarks>Set once by the loader, with <see cref="BelowHpPassive"/>, <see cref="DeathPassive"/> and <see cref="HitPassive"/>; never written afterwards. Empty in hand-built data.</remarks>
    public ImmutableArray<UnitPassive> Passives { get; internal set; } = ImmutableArray<UnitPassive>.Empty;
    /// <summary>The index in <see cref="Passives"/> of its <see cref="PassiveTrigger.WhenBelowHp"/> passive, or -1 (the per-type flag phase 5 reads, M4-4b-3a).</summary>
    public int BelowHpPassive { get; internal set; } = -1;
    /// <summary>The index in <see cref="Passives"/> of its <see cref="PassiveTrigger.OnDeath"/> passive, or -1 (the per-type flag the death path reads, M4-4b-3a).</summary>
    public int DeathPassive { get; internal set; } = -1;
    /// <summary>The index in <see cref="Passives"/> of its <see cref="PassiveTrigger.OnHit"/> passive, or -1 (the per-type flag a landed hit reads, M7-2).</summary>
    public int HitPassive { get; internal set; } = -1;
    /// <summary>
    /// M8-3: the index in <see cref="Passives"/> of its <see cref="PassiveTrigger.NearbyOwn"/> passive, or -1 (the per-type flag
    /// a hit's damage factor reads, <c>Combat.HitFactor</c>). In <see cref="GameData.ContentHash"/> only when set.
    /// </summary>
    public int NearbyPassive { get; internal set; } = -1;
    /// <summary>
    /// Detection radius in meters (M4-5: <c>detector</c>, optional, docs/02 "Stealth and detection": casters 10 m); above 0
    /// and at most <see cref="DataLimits.MaxSight"/>; 0 for none.
    /// </summary>
    public float Detector { get; init; }
    /// <summary>
    /// The view's model scale (M7-1: <c>scale</c>, optional, default 1; <see cref="DataLimits.MinUnitScale"/> to
    /// <see cref="DataLimits.MaxUnitScale"/>). Presentation only: the sim never reads it (collision is <see cref="Radius"/>);
    /// in <see cref="GameData.ContentHash"/>.
    /// </summary>
    public float Scale { get; init; } = 1f;
    /// <summary>
    /// How many units one queue item of this type spawns (M7-2: <c>spawnCount</c>, optional, default 1, 1 to
    /// <see cref="DataLimits.MaxSpawnCount"/>; the Teblor war-dog pack: 3). <see cref="CostGold"/> / <see cref="CostWood"/>
    /// and <see cref="TrainTicks"/> are the item's; <see cref="HalfPop"/> is each unit's (<see cref="ItemHalfPop"/> the item's).
    /// In <see cref="GameData.ContentHash"/> only when above 1.
    /// </summary>
    public int SpawnCount { get; init; } = 1;
    /// <summary>
    /// M8-4 (Request 56 G4): the most units of this type a player may have, its live units plus those its queued items will
    /// spawn (<c>maxAlive</c>, optional, <see cref="SpawnCount"/> to <see cref="DataLimits.MaxUnitMaxAlive"/>; the Hound of
    /// Shadow: 7); 0 without the field (no limit). It gates training only (<see cref="Economy.TrainError.LimitReached"/>). In
    /// <see cref="GameData.ContentHash"/> only when set.
    /// </summary>
    public int MaxAlive { get; init; }
    /// <summary>
    /// M7-7 (Request 48): resources this worker carries a trip (<c>carry</c>, optional, a whole number 1 to
    /// <see cref="DataLimits.MaxInteger"/>, a worker's only); 0 when the file leaves it out, and <c>rules.json</c>
    /// <c>workerCarry</c> applies (<see cref="GameData.CarryOf"/>). In <see cref="GameData.ContentHash"/> only when set.
    /// </summary>
    public int Carry { get; init; }
    /// <summary>
    /// M8-2: the status id (index into <see cref="GameData.Statuses"/>, a status of kind <c>stealthed</c>) the unit's
    /// stand-still stealth holds (<c>stillStealth.status</c>); -1 without the field. In <see cref="GameData.ContentHash"/> only when set.
    /// </summary>
    public int StillStealthStatus { get; init; } = -1;
    /// <summary>M8-2: ticks the unit must go without moving, without its attack landing (or cast resolving) and without losing hit points before it is hidden (<c>stillStealth.delay</c>); 0 without the field.</summary>
    public int StillStealthDelayTicks { get; init; }
    /// <summary>M8-2: whether the type carries <c>stillStealth</c> (<see cref="Abilities.StillStealthSystem"/>).</summary>
    public bool HasStillStealth => StillStealthStatus >= 0;
    /// <summary>The half-pop one queue item of this type reserves when it starts: <see cref="HalfPop"/> x <see cref="SpawnCount"/> (M7-2).</summary>
    public int ItemHalfPop => HalfPop * SpawnCount;
    /// <summary>
    /// M7-3 (BUG-1168): one unit's share of the item's gold, <see cref="CostGold"/> / <see cref="SpawnCount"/>, the remainder
    /// dropped (a 120-gold pack of 3: 40 a dog; a 20-wood pack of 3: 6 a unit). What every per-unit worth reads (the AI's
    /// army and defense sums, the army-value sample); what is paid is still <see cref="CostGold"/>, per item.
    /// </summary>
    public int UnitCostGold => CostGold / Math.Max(1, SpawnCount);
    /// <summary>M7-3 (BUG-1168): one unit's share of the item's wood, <see cref="CostWood"/> / <see cref="SpawnCount"/> (as <see cref="UnitCostGold"/>).</summary>
    public int UnitCostWood => CostWood / Math.Max(1, SpawnCount);
    /// <summary>M7-3: <see cref="UnitCostGold"/> + <see cref="UnitCostWood"/>, a unit's worth in every per-unit sum.</summary>
    public int UnitWorth => UnitCostGold + UnitCostWood;
}
