using System.Collections.Immutable;

namespace Rts.Sim.Data;

/// <summary>Schema limits the data loader enforces. These are rules of the format, not gameplay stats.</summary>
public static class DataLimits
{
    /// <summary>Smallest unit collision radius in meters (docs/02 "Template baseline stats").</summary>
    public const double MinUnitRadius = 0.4;

    /// <summary>Largest unit collision radius in meters: half a 2 m cell, one pathfinding size class (docs/02).</summary>
    public const double MaxUnitRadius = 1.0;

    /// <summary>
    /// M7-1: the smallest and the largest unit <c>scale</c> (the view's model size, docs/02 "Combat / Stats": a visual scale
    /// may be larger than the collision radius; the Teblor page: 1.5x). A rule of the format: a model half or three times
    /// its template size is still a readable unit.
    /// </summary>
    public const double MinUnitScale = 0.5, MaxUnitScale = 3.0;

    /// <summary>
    /// M7-2: the most units one queue item may spawn (<c>units.json</c> <c>spawnCount</c>, 1-8; the Teblor war-dog pack: 3).
    /// A rule of the format: a spawn finds this many free cells at once, so it bounds that search and its scratch.
    /// </summary>
    public const int MaxSpawnCount = 8;

    /// <summary>
    /// M8-4 (Request 56 G4): the largest per-type unit limit (<c>units.json</c> <c>maxAlive</c>, a whole number from the type's
    /// <c>spawnCount</c> to this; the Hound of Shadow: 7). A rule of the format: far above any designed limit, and it keeps a
    /// count plus a queue's worth of packs well inside an int.
    /// </summary>
    public const int MaxUnitMaxAlive = 1000;

    /// <summary>
    /// M7-1: the most HP per second a regeneration may add: <c>faction.json</c> <c>regen.hpPerSecond</c> and a
    /// <c>regenerating</c> status's magnitude. Far above any designed rate (docs/factions: 1-1.5 HP/s); bounds the
    /// fixed-point rate (<see cref="Combat.CombatConstants.RegenFixedOne"/>) well inside an int.
    /// </summary>
    public const double MaxRegenPerSecond = 100;

    /// <summary>
    /// M7-4: the largest <c>damageBonus</c> a frenzied-kind status may carry (4 = +400 %). A rule of the format: it bounds one
    /// hit at five times its attack, far above any designed bonus (docs/factions/teblor.md: +20 %).
    /// </summary>
    public const double MaxStatusDamageBonus = 4;

    /// <summary>
    /// M8-1: the longest <c>faction.json</c> <c>forestStealth.delay</c> in seconds. Far above any designed delay
    /// (docs/factions/shadow.md: 3 s, 5 s as the first balance fix); a delay past a minute is a stealth nobody sees.
    /// </summary>
    public const double MaxForestStealthDelay = 60;

    /// <summary>
    /// M6-S9: the largest <c>rules.json</c> <c>gatherOverlap</c> (the share of a gather pair's touching distance it may overlap).
    /// The largest value measured (docs/03 "Implementation (M6-S9)": 0 / 0.25 / 0.5 / 0.75); past it there is no evidence the
    /// loop still works. It also keeps the pair apart: at 0.75 a pair touches at a quarter of its radii sum and its pack limit
    /// (<c>MovementConstants.ShoveSpacing</c> of that) is still 0.1 m for two 0.4 m workers, while 1 would let centres coincide,
    /// where the push away has no direction. The owner asked for "a bit".
    /// </summary>
    public const double MaxGatherOverlap = 0.75;

    /// <summary>
    /// M6-S13: the longest <c>rules.json</c> <c>draw.afterSeconds</c> (one game day). A rule of the format, not a design number
    /// (docs/01 2026-11-25-1437: 300 s ships): far past any match, so a test can put the wait out of reach, and it still fits
    /// an int in ticks.
    /// </summary>
    public const double MaxDrawSeconds = 86_400;

    /// <summary>
    /// M7-3: the most factions <c>common/factions.json</c> may list (and so the most <c>factions/</c> folders). A rule of the
    /// format, not a design number: the setup screen lists every faction in one list and a load bounds its tables.
    /// </summary>
    public const int MaxFactions = 8;

    /// <summary>Largest value a decimal field (meters, rates, multipliers) may hold; checked before narrowing to float (BUG-0007).</summary>
    public const double MaxDecimal = 1_000_000;

    /// <summary>Largest value an integer field may hold, so derived values such as half-pop (2 x popCap) stay inside int (BUG-0007).</summary>
    public const int MaxInteger = 1_000_000;

    /// <summary>M6-S6: most <c>rules.json</c> <c>startingResources</c> presets (a setup list, not a catalogue).</summary>
    public const int MaxStartingResourcesPresets = 16;

    /// <summary>M6-S6: longest starting-resources preset id, so it fits one token of a replay header line (<c>Replay.IsToken</c>: 64).</summary>
    public const int MaxStartingResourcesIdLength = 64;

    /// <summary>Longest duration in seconds (one hour), so the conversion to ticks can't overflow int (BUG-0007).</summary>
    public const double MaxSeconds = 3600;

    /// <summary>
    /// Largest sight radius in meters, for units and buildings (M4-3a): the fog stamps a precomputed circle per distinct
    /// radius, so a radius is a memory and stamping cost. Far above any designed sight (docs/02: 10-24 m).
    /// </summary>
    public const double MaxSight = 64;

    /// <summary>Largest side of a resource node or building footprint in cells (docs/02: the largest footprint, a Town Hall, is 4 x 4).</summary>
    public const int MaxFootprint = 4;

    /// <summary>JSON spelling of each <see cref="ResourceKind"/>, indexed by the enum value (docs/02 "Economy").</summary>
    public static readonly ImmutableArray<string> ResourceKindIds = ImmutableArray.Create("gold", "wood");

    /// <summary>JSON spelling of each <see cref="UnitSlot"/>, indexed by the enum value (docs/02 "Faction template").</summary>
    public static readonly ImmutableArray<string> SlotIds =
        ImmutableArray.Create("worker", "line", "ranged", "shock", "caster", "siege", "unique");

    /// <summary>
    /// M8-6 (Request 56 G6): the JSON spelling of a unit row outside the seven template slots, a unit only a <c>spawn</c>
    /// effect makes (<see cref="UnitDef.SummonedSlot"/>). Not in <see cref="SlotIds"/>: the lists that name slots
    /// (<c>exceptSlots</c>, <c>ai.counters</c>) keep the seven template names.
    /// </summary>
    public const string SummonedSlotId = "summoned";

    /// <summary>JSON spelling of each <see cref="BuildingSlot"/>, indexed by the enum value (docs/02 "Buildings").</summary>
    public static readonly ImmutableArray<string> BuildingSlotIds = ImmutableArray.Create(
        "town_hall", "house", "camp", "infantry_hall", "ranged_hall", "shock_hall", "forge", "caster_hall", "siege_works", "watch_tower");

    /// <summary>JSON spelling of each <see cref="AttackTargets"/>, indexed by the enum value (<c>attack.targets</c>, M4-2a).</summary>
    public static readonly ImmutableArray<string> AttackTargetIds = ImmutableArray.Create("all", "units", "buildings");

    /// <summary>JSON spelling of each <see cref="ProjectileKind"/>, indexed by the enum value (<c>common/projectiles.json</c>, M4-2b).</summary>
    public static readonly ImmutableArray<string> ProjectileKindIds = ImmutableArray.Create("aimed", "lob");

    /// <summary>
    /// An aimed projectile's <c>hitTolerance</c> in meters when the file gives none (docs/02 "Projectiles": collision
    /// radius + 0.3 m). The schema's default, like <c>attack.targets</c>' <c>all</c>; the shipped file writes it out.
    /// </summary>
    public const double DefaultHitTolerance = 0.3;

    /// <summary>Largest <c>hitTolerance</c> in meters: a cell, so an "aimed" shot can't silently become a sure hit at any miss distance.</summary>
    public const double MaxHitTolerance = 2.0;

    /// <summary>
    /// Slowest projectile <c>speed</c> in m/s (BUG-0182): far below any real shot (docs/02: 12-25 m/s) but a step a float
    /// holds, so a typo like <c>1e-50</c> is an error rather than a shot that hovers for an hour.
    /// </summary>
    public const double MinProjectileSpeed = 1.0;

    /// <summary>JSON spelling of each <see cref="TechStat"/>, indexed by the enum value (docs/03 "Data format", M3-5).</summary>
    public static readonly ImmutableArray<string> TechStatIds = ImmutableArray.Create("attack", "armor", "range", "hp", "abilityCooldown", "statusDuration");

    /// <summary>
    /// The common techs that advance a player's age, in order: researching entry k puts the player in Age k + 2 (docs/02
    /// "Ages": Age I at start, Age II researched). Each must exist in <c>common/techs.json</c>. A rule of the format.
    /// </summary>
    public static readonly ImmutableArray<string> AgeTechIds = ImmutableArray.Create("age_ii");

    /// <summary>Most abilities one unit type may list (M4-4a): the command card's ability row (docs/02 "Controls and camera").</summary>
    public const int MaxUnitAbilities = 4;

    /// <summary>
    /// Largest ability <c>radius</c> in meters (M4-4a): the resolve queries the spatial hash over the circle, so a radius is a
    /// per-cast cost. Far above any designed area (docs/factions: 3-3.5 m); a Producer default.
    /// </summary>
    public const double MaxAbilityRadius = 16;

    /// <summary>JSON spelling of each <see cref="StatusKind"/>, indexed by the enum value (<c>common/statuses.json</c>, M4-4a; stealthed / revealed M4-5; regenerating M7-1).</summary>
    public static readonly ImmutableArray<string> StatusKindIds = ImmutableArray.Create("damageOverTime", "slow", "blind", "frenzied", "stealthed", "revealed", "regenerating");

    /// <summary>JSON spelling of each supported <see cref="AbilityKind"/>, indexed by the enum value (M4-4a; selfAura M4-4b-3a; summon M4-4b-3b).</summary>
    public static readonly ImmutableArray<string> AbilityKindIds = ImmutableArray.Create("targetGround", "selfAura", "summon");

    /// <summary>
    /// Ability kinds of docs/02 the format knows but the sim doesn't run yet: refused as "not supported yet". <c>targetUnit</c>
    /// is deferred until a faction's data needs it (docs/01, 2026-10-10).
    /// </summary>
    public static readonly ImmutableArray<string> PlannedAbilityKindIds = ImmutableArray.Create("targetUnit");

    /// <summary>JSON spelling of each supported <see cref="AbilityEffectKind"/>, indexed by the enum value (M4-4a; createZone M4-4b-2; spawn M4-4b-3b; teleport M8-5).</summary>
    public static readonly ImmutableArray<string> AbilityEffectKindIds = ImmutableArray.Create("damage", "applyStatus", "createZone", "spawn", "teleport");

    /// <summary>
    /// Effect kinds of docs/02 the format knows but the sim doesn't run yet: refused as "not supported yet". Empty since M8-5
    /// (<c>teleport</c> is supported); kept so a future planned kind has its place.
    /// </summary>
    public static readonly ImmutableArray<string> PlannedAbilityEffectKindIds = ImmutableArray<string>.Empty;

    /// <summary>
    /// Most units one <c>spawn</c> effect may summon (M4-4b-3b): each is placed by a ring search round the caster, so a count
    /// is a per-cast cost. Far above any designed summon (docs/factions/shadow.md: 3 Wraiths); a Producer default.
    /// </summary>
    public const int MaxSummonCount = 8;

    /// <summary>JSON spelling of each <see cref="AbilityAffects"/>, indexed by the enum value (M4-4a).</summary>
    public static readonly ImmutableArray<string> AbilityAffectsIds = ImmutableArray.Create("enemy_units", "own_units", "all_units");

    /// <summary>Most passives one unit type may list (M4-4b-3a): one per trigger of <see cref="PassiveTriggerIds"/> (4 since M8-3's <c>nearbyOwn</c>).</summary>
    public const int MaxUnitPassives = 4;

    /// <summary>JSON spelling of each <see cref="PassiveTrigger"/>, indexed by the enum value (a unit's <c>passives[].trigger</c>, M4-4b-3a; <c>onHit</c> M7-2; <c>nearbyOwn</c> M8-3).</summary>
    public static readonly ImmutableArray<string> PassiveTriggerIds = ImmutableArray.Create("whenBelowHp", "onDeath", "onHit", "nearbyOwn");

    /// <summary>
    /// M8-3: the largest <c>units.json</c> <c>attack.fromStealthBonus</c> (4 = +400 %), the bound of a status's
    /// <c>damageBonus</c> (<see cref="MaxStatusDamageBonus"/>). A rule of the format: far above any designed bonus
    /// (docs/factions/shadow.md: +50 %).
    /// </summary>
    public const double MaxFromStealthBonus = 4;

    /// <summary>
    /// M8-3: the largest <c>nearbyOwn</c> passive <c>damageBonus</c>, per counted unit (1 = +100 % each). A rule of the format:
    /// far above any designed step (docs/factions/shadow.md: +10 %); with <see cref="MaxPassiveStacks"/> it bounds the pack's
    /// factor at 9.
    /// </summary>
    public const double MaxPassiveDamageBonus = 1;

    /// <summary>
    /// M8-3: the largest <c>nearbyOwn</c> passive <c>maxStacks</c> (a whole number from 1). A rule of the format: far above any
    /// designed cap (docs/factions/shadow.md: 3); the count stops there, so it also bounds the per-hit scan's useful work.
    /// </summary>
    public const int MaxPassiveStacks = 8;

    /// <summary>
    /// Largest <c>onDeath</c> passive <c>radius</c> in meters (M4-4b-3a): a death queries the spatial hash over the circle, so a
    /// radius is a per-death cost. The largest sight; far above any designed aura (docs/factions: 6 m). A Producer default.
    /// </summary>
    public const double MaxPassiveRadius = 64;

    /// <summary>JSON key of each <see cref="AiDifficulty"/> under <c>ai.json</c> <c>difficulties</c>, indexed by the enum value (M5-1, docs/02 "AI opponent").</summary>
    public static readonly ImmutableArray<string> AiDifficultyIds = ImmutableArray.Create("easy", "normal", "hard");

    /// <summary>JSON key of each <see cref="AiStepTrigger"/> in a build-order step's <c>at</c>, indexed by the enum value (M5-1).</summary>
    public static readonly ImmutableArray<string> AiStepTriggerIds = ImmutableArray.Create("time", "workers", "pop");

    /// <summary>JSON spelling of each <see cref="AiStepAction"/> (a build-order step's <c>do</c>), indexed by the enum value (M5-1).</summary>
    public static readonly ImmutableArray<string> AiStepActionIds = ImmutableArray.Create("build", "train", "research", "expand");

    /// <summary>
    /// Most steps one <c>ai.json</c> <c>buildOrder</c> may hold (M5-1): the executor walks it every think, so a step is a
    /// per-think cost. Far above any written opening (docs/02: a dozen or two); a Producer default.
    /// </summary>
    public const int MaxAiBuildOrderSteps = 256;

    /// <summary>Largest <c>count</c> of one build-order step (M5-1): far above a population cap's worth of one unit; a Producer default.</summary>
    public const int MaxAiStepCount = 200;

    /// <summary>Largest difficulty <c>waveSizeMultiplier</c> (M5-1): a wave ten times the attack threshold; a Producer default.</summary>
    public const double MaxAiWaveSizeMultiplier = 10;

    /// <summary>M5-2: the largest <c>rules.json</c> <c>ai.placementSearchRadius</c> and <c>ai.expandHallReach</c>, meters (bounds a site search to 65 x 65 cells).</summary>
    public const double MaxAiSearchRadius = 64;

    /// <summary>M5-2: the largest <c>rules.json</c> <c>ai.buildingSpacing</c>, meters.</summary>
    public const double MaxAiSpacing = 8;

    /// <summary>M5-3: the most <c>rules.json</c> <c>ai.scoutReach</c> and <c>ai.rallyReach</c> may be, in meters.</summary>
    public const double MaxAiReach = 16;

    /// <summary>M5-3 (BUG-0593): the least and the most <c>rules.json</c> <c>ai.scoutGrid</c> may be, in meters (the least bounds the scout's waypoint list: 128 x 128 grid points, about 147 KB a seat, on the largest 1,024-cell map).</summary>
    public const double MinAiScoutGrid = 16, MaxAiScoutGrid = 256;

    /// <summary>M6-S5 (BUG-1045): the most <c>rules.json</c> <c>ai.gatherReach</c> may be, in meters (a quarter of the largest 1,024-cell map's side; a developer default).</summary>
    public const double MaxAiGatherReach = 512;

    /// <summary>M5-4b: the least and the most <c>rules.json</c> <c>ai.defendRadius</c> may be, in meters (a Producer default).</summary>
    public const double MinAiDefendRadius = 8, MaxAiDefendRadius = 256;

    /// <summary>M5-4b: the most <c>rules.json</c> <c>ai.defendFor</c> may be, in seconds (a Producer default).</summary>
    public const double MaxAiDefendSeconds = 600;

    /// <summary>M5-4c: the most <c>rules.json</c> <c>ai.castMinTargets</c> may be (a Producer default).</summary>
    public const int MaxAiCastMinTargets = 50;

    /// <summary>M6-SH1 (BUG-1052): the most <c>rules.json</c> <c>ai.scoutReplacements</c> may be (the brief's range).</summary>
    public const int MaxAiScoutReplacements = 8;

    /// <summary>M6-SH1 (BUG-1051): the most <c>rules.json</c> <c>ai.spendDownQueue</c> may be (the brief's range; a queue holds more).</summary>
    public const int MaxAiSpendDownQueue = 5;

    /// <summary>M5-4f: the least and the most <c>rules.json</c> <c>ai.defendRatio</c> may be (the brief's range).</summary>
    public const double MinAiDefendRatio = 0.5, MaxAiDefendRatio = 10;

    /// <summary>M5-4f: the most <c>rules.json</c> <c>ai.defendMinValue</c> may be, gold + wood (the brief's range).</summary>
    public const double MaxAiDefendMinValue = 5000;

    /// <summary>M5-9a round 2 (BUG-1153): the most <c>rules.json</c> <c>ai.starvedWaveAfter</c> may be, in seconds (the brief's range).</summary>
    public const double MaxAiStarvedWaveSeconds = 600;

    /// <summary>M5-9a round 2: the most <c>rules.json</c> <c>ai.starvedMinArmy</c> may be (the brief's range).</summary>
    public const int MaxAiStarvedMinArmy = 50;

    /// <summary>
    /// M6-S14 (BUG-1660): the most <c>rules.json</c> <c>ai.minWorkers</c> may be (a developer default: half of the shipped 100
    /// population cap; a floor above it would keep a seat training workers while its army waits).
    /// </summary>
    public const int MaxAiMinWorkers = 50;

    /// <summary>M5-9b (BUG-1068 (a)): the most <c>rules.json</c> <c>ai.farExpandReach</c> may be, in meters (the brief's range; 0 turns the rule off).</summary>
    public const double MaxAiFarExpandReach = 512;

    /// <summary>M5-8a: the most named openings one <c>ai.json</c> <c>openings</c> may hold (the brief's 8).</summary>
    public const int MaxAiOpenings = 8;

    /// <summary>M5-8a: the longest an opening's <c>displayName</c> may be, in characters (player-facing: a stats line).</summary>
    public const int MaxAiOpeningNameLength = 40;

    /// <summary>M5-8a: the longest an opening's optional <c>description</c> may be, in characters.</summary>
    public const int MaxAiOpeningDescriptionLength = 200;

    /// <summary>M6-S7: the sides a hand-made map may have, in cells (docs/02 "Map and terrain": 128 for 2 players, 256 for 4).</summary>
    public static readonly ImmutableArray<int> MapSizes = ImmutableArray.Create(128, 256);

    /// <summary>M6-S7: the fewest and the most start locations a hand-made map may have (docs/02: 2-4 players).</summary>
    public const int MinMapPlayers = 2, MaxMapPlayers = 4;

    /// <summary>M6-S7: the longest a map id may be, in characters (one replay header token and one save string).</summary>
    public const int MaxMapIdLength = 64;

    /// <summary>M6-S7: a hand-made map ramp's <c>up</c> values, in <see cref="MapDirection"/> order.</summary>
    public static readonly ImmutableArray<string> MapDirectionIds = ImmutableArray.Create("north", "south", "east", "west");

    /// <summary>M6-S7: the most maps <c>game/data/maps/</c> may hold.</summary>
    public const int MaxMaps = 64;
}
