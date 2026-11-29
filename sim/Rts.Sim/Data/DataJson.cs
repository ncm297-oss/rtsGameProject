using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Rts.Sim.Data;

// Raw JSON shapes, one class per object kind in game/data/. Every member is nullable so the loader,
// not the parser, reports a missing field (with its path) and keeps going. Only DataLoader sees these.

internal sealed class DamageTableJson
{
    public List<NamedJson?>? ArmorClasses { get; set; }
    public List<DamageTypeJson?>? DamageTypes { get; set; }
}

internal sealed class NamedJson
{
    public string? Id { get; set; }
    public string? DisplayName { get; set; }
}

internal sealed class DamageTypeJson
{
    public string? Id { get; set; }
    public string? DisplayName { get; set; }
    public bool? IgnoresArmor { get; set; }
    public Dictionary<string, double>? Multipliers { get; set; }
}

internal sealed class RulesJson
{
    public List<StartingResourcesJson?>? StartingResources { get; set; } // M6-S6
    public int? StartingWorkers { get; set; }
    public int? PopCap { get; set; }
    public int? WorkerCarry { get; set; }
    public RateJson? GatherRate { get; set; }
    public MinesJson? StartMines { get; set; }
    public MinesJson? ExpansionMines { get; set; }
    public int? TreeWood { get; set; }
    public double? NodeSearchRadius { get; set; }
    public RepairJson? Repair { get; set; }
    public double? BuildingSight { get; set; }
    public StealthJson? Stealth { get; set; }
    public AiRulesJson? Ai { get; set; }
    public NumberJson? GatherOverlap { get; set; } // M6-S9, optional: absent = 0; a JSON null is an error, so it is read as NumberJson
    public DrawJson? Draw { get; set; } // M6-S13, optional: absent (or a JSON null) = no draw rule
}

// M6-S13: rules.json "draw", the spent-match draw rule. afterSeconds is read raw so that a JSON null is one error.
internal sealed class DrawJson
{
    public NumberJson? AfterSeconds { get; set; }
}

/// <summary>
/// M6-S9: an optional number whose JSON <c>null</c> must be told apart from an absent field (a <c>double?</c> reads both as
/// null). Absent leaves the property null; any present value reads as one of these (<see cref="NumberJsonConverter"/>).
/// </summary>
[JsonConverter(typeof(NumberJsonConverter))]
internal sealed class NumberJson
{
    internal NumberJson(JsonTokenType token, double value)
    {
        Token = token;
        Value = value;
    }

    /// <summary>The JSON token the value was: <see cref="JsonTokenType.Number"/>, <see cref="JsonTokenType.Null"/>, or anything else (a string, an object, a list, true / false).</summary>
    internal JsonTokenType Token { get; }

    /// <summary>The number for a <see cref="JsonTokenType.Number"/> token (positive infinity when it does not fit a double); 0 otherwise.</summary>
    internal double Value { get; }
}

/// <summary>Reads any JSON value (null too: <see cref="HandleNull"/>) into a <see cref="NumberJson"/>, skipping a non-number's content; the loader reports the kind.</summary>
internal sealed class NumberJsonConverter : JsonConverter<NumberJson>
{
    public override bool HandleNull => true;

    public override NumberJson Read(ref Utf8JsonReader reader, System.Type typeToConvert, JsonSerializerOptions options)
    {
        JsonTokenType token = reader.TokenType;
        if (token == JsonTokenType.Number)
            return new NumberJson(token, reader.TryGetDouble(out double v) ? v : double.PositiveInfinity);
        reader.Skip();
        return new NumberJson(token, 0);
    }

    public override void Write(Utf8JsonWriter writer, NumberJson value, JsonSerializerOptions options)
    {
        if (value.Token == JsonTokenType.Number) writer.WriteNumberValue(value.Value);
        else writer.WriteNullValue();
    }
}

// M6-S6: one rules.json "startingResources" preset.
internal sealed class StartingResourcesJson
{
    public string? Id { get; set; }
    public string? DisplayName { get; set; }
    public string? Description { get; set; }
    public int? Gold { get; set; }
    public int? Wood { get; set; }
    public int? AiSpendAbove { get; set; } // BUG-1050, optional
}

// M5-2: rules.json "ai", the AI's generic tunables.
internal sealed class AiRulesJson
{
    public double? GoldShare { get; set; }
    public double? HouseWhenPopWithin { get; set; }
    public double? PlacementSearchRadius { get; set; }
    public double? BuildingSpacing { get; set; }
    public double? ExpandHallReach { get; set; }
    public double? ScoutAfter { get; set; } // M5-3
    public double? ScoutRadius { get; set; }
    public double? ScoutReach { get; set; }
    public double? ScoutGrid { get; set; } // M5-3, BUG-0593
    public double? RallyDistance { get; set; }
    public double? RallyReach { get; set; }
    public double? WaveCooldown { get; set; }
    public double? DefendRadius { get; set; } // M5-4b
    public double? DefendFor { get; set; }
    public double? WorkerFleeRadius { get; set; }
    public double? CastMinTargets { get; set; } // M5-4c
    public double? DefendRatio { get; set; } // M5-4f
    public double? DefendMinValue { get; set; }
    public double? RecallHallHp { get; set; }
    public double? ReserveShift { get; set; } // M5-4g
    public double? ReserveArmyShare { get; set; } // M5-4g (BUG-1021)
    public double? GatherReach { get; set; } // M6-S5 (BUG-1045)
    public double? ScoutReplacements { get; set; } // M6-SH1 (BUG-1052)
    public double? SpendDownQueue { get; set; } // M6-SH1 (BUG-1051)
    public double? HuntMemory { get; set; } // M5-4d
    public double? FocusReach { get; set; } // M5-4c slice 2
    public double? CounterMemory { get; set; } // M5-9a
    public double? StarvedWaveAfter { get; set; } // M5-9a round 2 (BUG-1153)
    public double? StarvedMinArmy { get; set; } // M5-9a round 2
    public double? FarExpandReach { get; set; } // M5-9b (BUG-1068 (a))
    public double? MinWorkers { get; set; } // M6-S14 (BUG-1660)
    public Dictionary<string, List<string?>?>? Counters { get; set; } // M5-9a: enemy slot -> own slots that counter it
}

internal sealed class StealthJson
{
    public double? Proximity { get; set; }
    public double? RevealSeconds { get; set; }
}

internal sealed class RepairJson
{
    public double? RateFactor { get; set; }
    public double? CostFactor { get; set; }
}

internal sealed class RateJson
{
    public double? Gold { get; set; }
    public double? Wood { get; set; }
}

internal sealed class MinesJson
{
    public int? Count { get; set; }
    public int? Gold { get; set; }
}

/// <summary>M7-3: <c>common/factions.json</c>, the faction order (faction id = index in <c>order</c>; new factions append).</summary>
internal sealed class FactionOrderJson
{
    public List<string?>? Order { get; set; }
}

internal sealed class FactionJson
{
    public string? Id { get; set; }
    public string? DisplayName { get; set; }
    public string? Description { get; set; }
    public TextJson? Bonus { get; set; }
    public ResourceNamesJson? Resources { get; set; }
    public PaletteJson? Palette { get; set; }
    public RegenJson? Regen { get; set; } // M7-1, optional
    public ForestStealthJson? ForestStealth { get; set; } // M8-1, optional
}

// M7-1: faction.json "regen", the faction's regeneration (both fields required when the object is present).
internal sealed class RegenJson
{
    public double? HpPerSecond { get; set; }
    public double? Delay { get; set; }
}

// M8-1: faction.json "forestStealth", the Shadow page's "Children of Shadow" as a generic bonus: status and delay
// required, exceptSlots optional (none excepted when absent).
internal sealed class ForestStealthJson
{
    public string? Status { get; set; }
    public double? Delay { get; set; }
    public List<string?>? ExceptSlots { get; set; }
}

internal sealed class TextJson
{
    public string? DisplayName { get; set; }
    public string? Description { get; set; }
}

internal sealed class ResourceNamesJson
{
    public TextJson? Gold { get; set; }
    public TextJson? Wood { get; set; }
}

internal sealed class PaletteJson
{
    public string? Primary { get; set; }
    public string? Secondary { get; set; }
    public string? Accent { get; set; }
}

internal sealed class UnitFileJson
{
    public List<UnitJson?>? Units { get; set; }
}

internal sealed class UnitJson
{
    public string? Id { get; set; }
    public string? DisplayName { get; set; }
    public string? Description { get; set; }
    public string? Slot { get; set; }
    public string? Model { get; set; }
    public int? Hp { get; set; }
    public int? Armor { get; set; }
    public string? ArmorClass { get; set; }
    public AttackJson? Attack { get; set; }
    public double? Speed { get; set; }
    public double? Sight { get; set; }
    public double? Radius { get; set; }
    public CostJson? Cost { get; set; }
    public double? Pop { get; set; }
    public double? TrainTime { get; set; }
    public string? TrainedAt { get; set; }
    public List<string?>? Requires { get; set; }
    public List<string?>? Tags { get; set; }
    public List<string?>? Abilities { get; set; }
    public List<PassiveJson?>? Passives { get; set; }
    public double? Detector { get; set; }
    public double? Scale { get; set; } // M7-1, optional
    public double? SpawnCount { get; set; } // M7-2, optional; read as a number so 1.5 is refused by name, not as a parse error
    public RawValue? Carry { get; set; } // M7-7 (Request 48): optional, a worker's own load; a JSON null is an error, not "absent"
    public StillStealthJson? StillStealth { get; set; } // M8-2, optional; JSON null reads as absent
    public RawValue? MaxAlive { get; set; } // M8-4 (Request 56 G4): optional, read raw so null and a string are errors by name
}

// M8-2: units.json "stillStealth", the Shadow Archer's stand-still stealth as a generic unit field: status and delay both
// required when the object is there.
internal sealed class StillStealthJson
{
    public string? Status { get; set; }
    public double? Delay { get; set; }
}

internal sealed class PassiveJson
{
    public string? Trigger { get; set; }
    public double? HpFraction { get; set; }
    public string? Status { get; set; }
    public double? Magnitude { get; set; }
    public double? Duration { get; set; }
    public double? Radius { get; set; }
    public List<string?>? Units { get; set; }
    public double? DamageBonus { get; set; } // M8-3: nearbyOwn only
    public double? MaxStacks { get; set; } // M8-3: nearbyOwn only; read as a number so 1.5 is refused by name
}

internal sealed class AttackJson
{
    public int? Value { get; set; }
    public string? Type { get; set; }
    public double? Cooldown { get; set; }
    public double? Range { get; set; }
    public double? MinRange { get; set; }
    public double? Windup { get; set; }
    public double? Splash { get; set; }
    public bool? FriendlyFire { get; set; }
    public string? Projectile { get; set; }
    public string? Targets { get; set; }
    public Dictionary<string, double>? BonusVs { get; set; }
    public double? FromStealthBonus { get; set; } // M8-3, a unit's only; JSON null reads as absent
}

internal sealed class CostJson
{
    public int? Gold { get; set; }
    public int? Wood { get; set; }
}

internal sealed class ResourceFileJson
{
    public List<ResourceJson?>? Resources { get; set; }
}

internal sealed class ResourceJson
{
    public string? Id { get; set; }
    public string? DisplayName { get; set; }
    public string? Description { get; set; }
    public string? Resource { get; set; }
    public FootprintJson? Footprint { get; set; }
}

internal sealed class ProjectileFileJson
{
    public List<ProjectileJson?>? Projectiles { get; set; }
}

internal sealed class ProjectileJson
{
    public string? Id { get; set; }
    public string? Kind { get; set; }
    public double? Speed { get; set; }
    public double? HitTolerance { get; set; }
    public double? LeadSpeed { get; set; }
}

internal sealed class FootprintJson
{
    public int? Width { get; set; }
    public int? Height { get; set; }
}

internal sealed class BuildingFileJson
{
    public List<BuildingJson?>? Buildings { get; set; }
}

internal sealed class BuildingJson
{
    public string? Id { get; set; }
    public string? DisplayName { get; set; }
    public string? Description { get; set; }
    public string? Slot { get; set; }
    public FootprintJson? Footprint { get; set; }
    public int? Hp { get; set; }
    public int? Armor { get; set; }
    public CostJson? Cost { get; set; }
    public double? BuildTime { get; set; }
    public double? PopProvided { get; set; }
    public bool? DropOff { get; set; }
    public List<string?>? Requires { get; set; }
    public double? Sight { get; set; }
    public AttackJson? Attack { get; set; }
    public double? Detector { get; set; }
    public double? Scale { get; set; } // M7-4, optional
}

internal sealed class TechFileJson
{
    public List<TechJson?>? Techs { get; set; }
}

internal sealed class TechJson
{
    public string? Id { get; set; }
    public string? DisplayName { get; set; }
    public string? Description { get; set; }
    public string? ResearchedAt { get; set; }
    public CostJson? Cost { get; set; }
    public double? ResearchTime { get; set; }
    public List<string?>? Requires { get; set; }
    public RequiresAnyOfJson? RequiresAnyOf { get; set; }
    public List<TechEffectJson?>? Effects { get; set; }
}

internal sealed class RequiresAnyOfJson
{
    public int? Count { get; set; }
    public List<string?>? Of { get; set; }
}

internal sealed class TechEffectJson
{
    public string? Stat { get; set; }
    public double? Amount { get; set; }
    public AppliesToJson? AppliesTo { get; set; }
    public List<string?>? Statuses { get; set; } // M7-4: a statusDuration effect's statuses
}

internal sealed class AppliesToJson
{
    public string? AttackType { get; set; }
    public List<string?>? Tags { get; set; }
    public List<string?>? Units { get; set; }
    public bool? Siege { get; set; }
}

internal sealed class StatusFileJson
{
    public List<StatusJson?>? Statuses { get; set; }
}

internal sealed class StatusJson
{
    public string? Id { get; set; }
    public string? DisplayName { get; set; }
    public string? Description { get; set; }
    public string? Kind { get; set; }
    public string? DamageType { get; set; }
    public double? Sight { get; set; }
    public double? Reach { get; set; }
    public double? DamageBonus { get; set; } // M7-4, frenzied kind only
    public StatusOnEndJson? OnEnd { get; set; } // M7-4, optional
}

/// <summary>M7-4: a status row's <c>onEnd</c>, the status applied when an entry of the row runs out.</summary>
internal sealed class StatusOnEndJson
{
    public string? Status { get; set; }
    public double? Magnitude { get; set; }
    public double? Duration { get; set; }
}

internal sealed class AbilityFileJson
{
    public List<AbilityJson?>? Abilities { get; set; }
}

internal sealed class AbilityJson
{
    public string? Id { get; set; }
    public string? DisplayName { get; set; }
    public string? Description { get; set; }
    public string? Kind { get; set; }
    public double? Range { get; set; }
    public double? Radius { get; set; }
    public double? CastTime { get; set; }
    public double? Cooldown { get; set; }
    public double? Duration { get; set; }
    public string? Affects { get; set; }
    public bool? Autocast { get; set; }
    public List<AbilityEffectJson?>? Effects { get; set; }
    public List<string?>? Requires { get; set; } // M8-6 (Request 56 G7): optional, techs and own buildings, as a unit's
}

internal sealed class AbilityEffectJson
{
    public string? Kind { get; set; }
    public string? Type { get; set; }
    public int? Amount { get; set; }
    public string? Status { get; set; }
    public double? Magnitude { get; set; }
    public double? Duration { get; set; }
    public bool? Buildings { get; set; }
    public double? FriendlyFire { get; set; }
    public bool? BlocksVision { get; set; }
    public List<ZoneStatusJson?>? Statuses { get; set; }
    public string? Unit { get; set; }
    public double? Count { get; set; }
    public double? Lifetime { get; set; }
    public List<string?>? ExceptSlots { get; set; } // M8-5: a teleport's slots left behind
}

internal sealed class ZoneStatusJson
{
    public string? Status { get; set; }
    public double? Magnitude { get; set; }
    public double? Duration { get; set; }
}

// M5-1: factions/<id>/ai.json (docs/03 "AI architecture", "For the data track (M5-1)").

internal sealed class AiFileJson
{
    public AiDifficultiesJson? Difficulties { get; set; }
    public List<AiOpeningJson?>? Openings { get; set; }
    public AiRetreatJson? Retreat { get; set; }

    // M5-8a: the pre-openings top-level fields, read as any JSON only to refuse them with one clear error each ("moved into
    // openings[]") instead of the unknown-field error, so a stale file can't half-load. BUG-0940: as Present, so a field
    // set to null is seen too (a JsonElement? reads a JSON null as absent).
    public Present? BuildOrder { get; set; }
    public Present? Compositions { get; set; }
    public Present? Attack { get; set; }
}

/// <summary>BUG-0940: a field whose presence alone matters: any value, null included, reads as <see cref="Instance"/>.</summary>
[JsonConverter(typeof(PresentConverter))]
internal sealed class Present
{
    internal static readonly Present Instance = new();
}

/// <summary>Reads any JSON value (null too: <see cref="HandleNull"/>) as <see cref="Present.Instance"/>, skipping its content.</summary>
internal sealed class PresentConverter : JsonConverter<Present>
{
    public override bool HandleNull => true;

    public override Present Read(ref Utf8JsonReader reader, System.Type typeToConvert, JsonSerializerOptions options)
    {
        reader.Skip();
        return Present.Instance;
    }

    public override void Write(Utf8JsonWriter writer, Present value, JsonSerializerOptions options) => writer.WriteNullValue();
}

internal sealed class AiOpeningJson
{
    public string? Id { get; set; }
    public string? DisplayName { get; set; }
    public string? Description { get; set; }
    public List<AiStepJson?>? BuildOrder { get; set; }
    public List<AiCompositionJson?>? Compositions { get; set; }
    public AiAttackJson? Attack { get; set; }

    // M7-9 (Request 59): optional; a JSON null is an error, not "absent". The deserializer calls the setter for a JSON null
    // too (and never for a missing key), so the flag tells the two apart.
    private AiBuildOrdersJson? _buildOrders;

    public AiBuildOrdersJson? BuildOrders
    {
        get => _buildOrders;
        set
        {
            _buildOrders = value;
            HasBuildOrders = true;
        }
    }

    [JsonIgnore]
    public bool HasBuildOrders { get; private set; }
}

/// <summary>
/// M7-9 (Request 59): an opening's <c>buildOrders</c>, one optional step list per difficulty id. Each setter marks its key
/// present (a JSON <c>null</c> calls it too), so the loader tells a key written <c>null</c> (an error) from one left out
/// ("no entry"). An unknown key is the deserializer's unknown-property error, as everywhere.
/// </summary>
internal sealed class AiBuildOrdersJson
{
    private List<AiStepJson?>? _easy, _normal, _hard;

    public List<AiStepJson?>? Easy
    {
        get => _easy;
        set
        {
            _easy = value;
            HasEasy = true;
        }
    }

    public List<AiStepJson?>? Normal
    {
        get => _normal;
        set
        {
            _normal = value;
            HasNormal = true;
        }
    }

    public List<AiStepJson?>? Hard
    {
        get => _hard;
        set
        {
            _hard = value;
            HasHard = true;
        }
    }

    [JsonIgnore]
    public bool HasEasy { get; private set; }

    [JsonIgnore]
    public bool HasNormal { get; private set; }

    [JsonIgnore]
    public bool HasHard { get; private set; }
}

internal sealed class AiDifficultiesJson
{
    public AiDifficultyJson? Easy { get; set; }
    public AiDifficultyJson? Normal { get; set; }
    public AiDifficultyJson? Hard { get; set; }
}

internal sealed class AiDifficultyJson
{
    public double? ThinkInterval { get; set; }
    public double? BuildOrderSlack { get; set; }
    public double? WaveSizeMultiplier { get; set; }
    public double? GatherBonus { get; set; }
    public bool? FocusFire { get; set; }
    public bool? PullBackWounded { get; set; }
    public bool? UseAbilities { get; set; }
    public double? ExpandAfter { get; set; }
    public double? CounterStrength { get; set; } // M5-9a
}

internal sealed class AiStepJson
{
    public AiAtJson? At { get; set; }
    public string? Do { get; set; }
    public string? Id { get; set; }
    public int? Count { get; set; }
    public bool? ThroughReserve { get; set; } // M7-8 (Request 55): a train step's only; JSON null reads as absent
    public bool? NoReserve { get; set; } // M7-8 (Request 55): a build / research / expand step's only; JSON null reads as absent
}

internal sealed class AiAtJson
{
    public double? Time { get; set; }
    public int? Workers { get; set; }
    public double? Pop { get; set; }
}

internal sealed class AiCompositionJson
{
    public int? Age { get; set; }
    public Dictionary<string, double>? Units { get; set; }
}

internal sealed class AiAttackJson
{
    public double? MinArmyPop { get; set; }
    public int? MinArmyCost { get; set; }
    public RawValue? ReserveArmyShare { get; set; } // M7-6 (Request 52): optional; a JSON null is an error, not "absent"
}

/// <summary>
/// M7-6: an optional field read raw, so the loader tells a JSON <c>null</c> (an error) and a string from a number and reports
/// each once at the field's own path. Absent leaves the property null; any value, null included, is an instance.
/// </summary>
[JsonConverter(typeof(RawValueConverter))]
internal sealed class RawValue
{
    /// <summary>The value's first token (<see cref="JsonTokenType.Null"/>, <see cref="JsonTokenType.String"/>, a number ...).</summary>
    public JsonTokenType Token { get; init; }

    /// <summary>The number, for a number token (NaN for one beyond a double's range); null for any other token.</summary>
    public double? Number { get; init; }
}

/// <summary>Reads any JSON value (null too: <see cref="HandleNull"/>) as a <see cref="RawValue"/>, skipping its content.</summary>
internal sealed class RawValueConverter : JsonConverter<RawValue>
{
    public override bool HandleNull => true;

    public override RawValue Read(ref Utf8JsonReader reader, System.Type typeToConvert, JsonSerializerOptions options)
    {
        JsonTokenType token = reader.TokenType;
        double? number = token != JsonTokenType.Number ? null : reader.TryGetDouble(out double d) && double.IsFinite(d) ? d : double.NaN;
        reader.Skip();
        return new RawValue { Token = token, Number = number };
    }

    public override void Write(Utf8JsonWriter writer, RawValue value, JsonSerializerOptions options) => writer.WriteNullValue();
}

internal sealed class AiRetreatJson
{
    public double? HpFraction { get; set; }
    public double? LossFraction { get; set; }
}

// M6-S7: one hand-made map, game/data/maps/<file>.json.
internal sealed class MapJson
{
    public string? Id { get; set; }
    public string? DisplayName { get; set; }
    public string? Description { get; set; }
    public int? Players { get; set; }
    public int? Size { get; set; }
    public List<string?>? Terrain { get; set; }
    public List<MapRampJson?>? Ramps { get; set; } // optional: a map without ramps has no level above 0 that a unit can reach
    public List<MapCellJson?>? Starts { get; set; }
    public List<MapMineJson?>? Mines { get; set; }
    public List<MapForestJson?>? Forests { get; set; }
}

internal sealed class MapRampJson
{
    public int? X { get; set; }
    public int? Y { get; set; }
    public int? Width { get; set; }
    public int? Height { get; set; }
    public string? Up { get; set; }
}

internal sealed class MapCellJson
{
    public int? X { get; set; }
    public int? Y { get; set; }
}

internal sealed class MapMineJson
{
    public int? X { get; set; }
    public int? Y { get; set; }
    public int? Gold { get; set; }
}

internal sealed class MapForestJson
{
    public int? X { get; set; }
    public int? Y { get; set; }
    public List<string?>? Rows { get; set; }
}
