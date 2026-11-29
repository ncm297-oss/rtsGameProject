using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Rts.Sim.Data;

/// <summary>Reads and validates every JSON definition under <c>game/data/</c> into a <see cref="GameData"/>.</summary>
/// <remarks>
/// Collects every problem instead of stopping at the first, so one run lists all broken data.
/// String ids become dense ints in a data-defined order (ordinal, or since M7-3 / M7-3b faction by faction in
/// <c>common/factions.json</c>'s order, ordinal within a faction), so ids never depend on file-system order.
/// Seconds become ticks and per-second rates become per-tick rates here; the sim never sees seconds.
/// <c>trainedAt</c> resolves to an own-faction building type id (M3-4); every <c>requires</c> entry resolves to a tech or
/// building type id (M3-6, kept as a string too); <c>attack.projectile</c> resolves to a <c>common/projectiles.json</c> id
/// (M4-2b, kept as a string too); <c>abilities</c> resolves to own-faction ability ids (M4-4a); <c>passives</c> to
/// <see cref="UnitPassive"/>s naming status ids and own-faction unit ids (M4-4b-3a); <c>model</c> stays an unresolved string until assets exist (docs/03 "Data format").
/// </remarks>
public static partial class DataLoader
{
    /// <summary>Loads <c>common/</c>, every <c>factions/&lt;id&gt;/</c> folder and (M6-S7) every <c>maps/*.json</c> under <paramref name="dataDir"/>.</summary>
    public static DataLoadResult LoadAll(string dataDir)
    {
        var c = new Checker(dataDir);
        if (!Directory.Exists(dataDir))
        {
            c.Error("", $"data directory '{dataDir}' does not exist");
            return new DataLoadResult(null, c.Errors);
        }

        DamageTableJson? tableJson = c.Read("common/damage_table.json", DataJsonContext.Default.DamageTableJson);
        DamageTable? table = tableJson == null ? null : BuildDamageTable(c, tableJson);
        RulesJson? rulesJson = c.Read("common/rules.json", DataJsonContext.Default.RulesJson);
        RulesDef? rules = rulesJson == null ? null : BuildRules(c, rulesJson);
        AiRulesDef? aiRules = rulesJson == null ? null : BuildAiRules(c, rulesJson.Ai, rules);
        ResourceFileJson? resourcesJson = c.Read("common/resources.json", DataJsonContext.Default.ResourceFileJson);
        ResourceDef[]? resources = resourcesJson == null ? null : BuildResources(c, resourcesJson);
        ProjectileFileJson? projectilesJson = c.Read("common/projectiles.json", DataJsonContext.Default.ProjectileFileJson);
        // M4-2b: a broken projectiles file is reported once, not again through every attack naming one of its ids.
        int errorsBeforeProjectiles = c.Errors.Count;
        ProjectileDef[]? projectiles = projectilesJson == null ? null : BuildProjectiles(c, projectilesJson);
        if (c.Errors.Count != errorsBeforeProjectiles) projectiles = null;
        // M4-4a: the status types; a broken file is reported once, not again through every applyStatus naming its ids.
        StatusFileJson? statusesJson = c.Read("common/statuses.json", DataJsonContext.Default.StatusFileJson);
        int errorsBeforeStatuses = c.Errors.Count;
        StatusDef[]? statuses = statusesJson == null ? null : BuildStatuses(c, statusesJson, table);
        if (c.Errors.Count != errorsBeforeStatuses) statuses = null;

        // M7-3: faction id = index in common/factions.json's order (append-only), not the folders' ordinal order.
        string[] folders = FactionOrder(c, dataDir);
        if (folders.Length == 0)
        {
            c.CurrentFile = "factions/";
            c.Error("", "no faction folders found");
        }

        // Pass 1: read files and collect unit ids; a repeated id is an error at its second definition.
        var factionJsons = new FactionJson?[folders.Length];
        var unitFiles = new UnitFileJson?[folders.Length];
        var firstFile = new Dictionary<string, string>(StringComparer.Ordinal); // load-time only
        var accepted = new List<(int Faction, int Index)>();
        for (int f = 0; f < folders.Length; f++)
        {
            factionJsons[f] = c.Read($"factions/{folders[f]}/faction.json", DataJsonContext.Default.FactionJson);
            UnitFileJson? file = unitFiles[f] = c.Read($"factions/{folders[f]}/units.json", DataJsonContext.Default.UnitFileJson);
            List<UnitJson?>? list = file == null ? null : c.Obj(file.Units, "units");
            for (int i = 0; list != null && i < list.Count; i++)
            {
                string id = c.Id(list[i]?.Id, $"units[{i}].id");
                if (id.Length == 0) continue;
                if (firstFile.TryGetValue(id, out string? first))
                    c.Error($"units[{i}].id", $"duplicate unit id '{id}' (first defined in {first})");
                else
                {
                    firstFile.Add(id, c.CurrentFile);
                    accepted.Add((f, i));
                }
            }
        }

        // M7-3: unit type ids faction by faction (the order file's), ordinal within each faction.
        KeyIndex unitKeys = new(FactionKeys(folders.Length, accepted, (f, i) => unitFiles[f]!.Units![i]!.Id!));

        // Pass 2: validate and convert each accepted unit, in file order so errors come out in file order.
        var units = new UnitDef[unitKeys.Length];
        foreach ((int f, int i) in accepted)
        {
            c.CurrentFile = $"factions/{folders[f]}/units.json";
            UnitJson u = unitFiles[f]!.Units![i]!;
            int id = unitKeys.IdOf(u.Id!);
            units[id] = BuildUnit(c, u, $"units[{i}]", id, f, rules, table, projectiles, statuses);
        }
        // BUG-0010: every faction fills the seven unit template slots, one unit each (docs/02 "Faction template"). M8-6: any
        // number of summoned rows beside them, outside the rule (skipped here as a broken entry is).
        for (int f = 0; f < folders.Length; f++)
        {
            if (unitFiles[f]?.Units == null) continue;
            c.CurrentFile = $"factions/{folders[f]}/units.json";
            CheckSlots(c, "units", "unit", DataLimits.SlotIds, accepted, f,
                k => units[unitKeys.IdOf(unitFiles[f]!.Units![k]!.Id!)] is { IsSummonedSlot: false } u ? ((int)u.Slot, u.Key) : (-1, ""));
        }

        var factions = new FactionDef[folders.Length];
        for (int f = 0; f < folders.Length; f++)
        {
            if (factionJsons[f] == null) continue;
            c.CurrentFile = $"factions/{folders[f]}/faction.json";
            var own = ImmutableArray.CreateBuilder<int>();
            for (int id = 0; id < units.Length; id++)
                if (units[id] != null && units[id].Faction == f) own.Add(id);
            factions[f] = BuildFaction(c, factionJsons[f]!, folders[f], f, own.ToImmutable(), statuses);
        }

        // M4-4b-3a: each unit's passives (they name statuses and own-faction unit types).
        ResolveUnitPassives(c, folders, unitFiles, accepted, unitKeys, units, statuses);

        // M4-4a: abilities (optional per faction), then each unit's list; a broken abilities file is reported once.
        int errorsBeforeAbilities = c.Errors.Count;
        AbilityDef[] abilities = BuildAbilities(c, folders, table, statuses, unitKeys, units, out AbilityFileJson?[] abilityFiles, out List<(int Faction, int Index)> acceptedAbilities);
        bool abilitiesClean = c.Errors.Count == errorsBeforeAbilities;
        if (abilitiesClean)
        {
            ResolveUnitAbilities(c, folders, unitFiles, accepted, unitKeys, units, abilities);
            CheckSummonedNamed(c, folders, unitFiles, accepted, unitKeys, units, abilities); // M8-6
        }

        int errorsBeforeBuildings = c.Errors.Count;
        BuildingDef[] buildings = BuildBuildings(c, folders, rules, table, projectiles, out BuildingFileJson?[] buildingFiles, out List<(int Faction, int Index)> acceptedBuildings);
        // A broken buildings file is reported once, not again through every unit naming one of its buildings.
        bool buildingsClean = c.Errors.Count == errorsBeforeBuildings;
        if (buildingsClean)
            ResolveTrainedAt(c, folders, unitFiles, accepted, unitKeys, units, buildings);

        // M3-5: techs. Cross-file references (a slot's building per faction, effect units and tags, every requires list)
        // are checked only when the files they point into were read whole, so a broken or missing file is one error.
        // Every unit entry accepted (read, a valid id, not a repeat), so the unit id set is complete.
        int unitEntries = 0;
        bool unitFilesOk = true;
        foreach (UnitFileJson? file in unitFiles)
        {
            unitFilesOk &= file?.Units != null;
            unitEntries += file?.Units?.Count ?? 0;
        }
        unitFilesOk &= unitEntries == accepted.Count;
        string[] unitTags = UnitTagsOf(units);
        var techs = new TechReader(c, folders, table, units, unitKeys, unitTags, buildings, statuses);
        TechDef[] techDefs = techs.Build(buildingsClean && unitFilesOk);
        int[] ageTechs = Array.Empty<int>();
        if (buildingsClean && unitFilesOk && techs.FilesOk)
        {
            techs.ResolveRequires(buildingFiles, acceptedBuildings, unitFiles, accepted);
            // M8-6 (Request 56 G7): each ability's requires, resolved exactly as a unit's; a broken abilities file is reported once.
            if (abilitiesClean) techs.ResolveAbilityRequires(abilities, abilityFiles, acceptedAbilities);
            ageTechs = techs.AgeTechs();
        }

        // M5-1: the AI data. Its ids are checked only when the files they point into loaded clean, so a broken units,
        // buildings or techs file is reported once, not again through every ai.json entry naming its ids.
        bool aiRefs = buildingsClean && unitFilesOk && techs.FilesOk && NoErrorIn(c, "/units.json", "/buildings.json", "/techs.json");
        AiDef[] ai = BuildAi(c, folders, aiRefs, unitKeys, units, buildings, techDefs);

        // M6-S7: the hand-made maps (optional folder), checked against the rules and the resource types only when those
        // files loaded clean, so a broken one is reported once, not again through every map's nodes.
        bool mapRefs = NoErrorIn(c, "common/rules.json", "common/resources.json");
        MapDef[] maps = BuildMaps(c, dataDir, mapRefs ? rules : null, mapRefs ? resources : null);

        if (c.Errors.Count > 0 || table == null || rules == null || aiRules == null || resources == null || projectiles == null || statuses == null)
            return new DataLoadResult(null, c.Errors);
        var data = new GameData
        {
            DamageTable = table,
            Rules = rules,
            Resources = ImmutableArray.Create(resources),
            Projectiles = ImmutableArray.Create(projectiles),
            Factions = ImmutableArray.Create(factions),
            Units = ImmutableArray.Create(units),
            Buildings = ImmutableArray.Create(buildings),
            Trains = TrainsPerBuilding(units, buildings.Length),
            Techs = ImmutableArray.Create(techDefs),
            Research = ResearchPerBuilding(techDefs, buildings),
            UnitTags = ImmutableArray.Create(unitTags),
            AgeTechs = ImmutableArray.Create(ageTechs),
            Statuses = ImmutableArray.Create(statuses),
            Abilities = ImmutableArray.Create(abilities),
            Ai = ImmutableArray.Create(ai),
            AiRules = aiRules!,
            Maps = ImmutableArray.Create(maps), // M6-S7
        };
        return new DataLoadResult(data, c.Errors);
    }

    /// <summary>
    /// BUG-0010: faction <paramref name="faction"/>'s file lists exactly one entry per template slot. A file with no entries
    /// is one error at <paramref name="list"/>; a second entry in a slot is one error at its <c>slot</c>; a slot with none
    /// is one error at <paramref name="list"/>. Skipped when the file already has an error (a bad entry, a bad slot), so a
    /// broken entry is reported once.
    /// </summary>
    private static void CheckSlots(Checker c, string list, string what, ImmutableArray<string> slotIds, List<(int Faction, int Index)> accepted,
        int faction, Func<int, (int Slot, string Key)> entry)
    {
        foreach (DataError e in c.Errors)
            if (e.File == c.CurrentFile) return;
        var first = new string?[slotIds.Length];
        int count = 0;
        foreach ((int f, int i) in accepted)
        {
            if (f != faction) continue;
            (int slot, string key) = entry(i);
            if (slot < 0) continue;
            count++;
            if (first[slot] == null) first[slot] = key;
            else c.Error($"{list}[{i}].slot", $"slot '{slotIds[slot]}' is already filled by '{first[slot]}' (one {what} per template slot)");
        }
        if (count == 0)
        {
            c.Error(list, $"the faction has no {what}s (every faction fills the {slotIds.Length} template slots)");
            return;
        }
        for (int s = 0; s < slotIds.Length; s++)
            if (first[s] == null) c.Error(list, $"no {what} in slot '{slotIds[s]}' (every faction fills the {slotIds.Length} template slots)");
    }

    /// <summary>Every tag of every unit, ordinal order, de-duplicated (the ids tech effects' <c>tags</c> resolve to).</summary>
    private static string[] UnitTagsOf(UnitDef[] units)
    {
        var set = new SortedSet<string>(StringComparer.Ordinal); // load-time only
        foreach (UnitDef u in units)
            if (u != null) foreach (string t in u.Tags) set.Add(t);
        var tags = new string[set.Count];
        set.CopyTo(tags);
        return tags;
    }

    /// <summary>Per building type, the techs of its slot that are common or of its faction, ascending (techs are in id order).</summary>
    private static ImmutableArray<ImmutableArray<int>> ResearchPerBuilding(TechDef[] techs, BuildingDef[] buildings)
    {
        var result = ImmutableArray.CreateBuilder<ImmutableArray<int>>(buildings.Length);
        foreach (BuildingDef b in buildings)
        {
            var list = ImmutableArray.CreateBuilder<int>();
            foreach (TechDef t in techs)
                if (t.ResearchedAtSlot == b.Slot && (t.Faction < 0 || t.Faction == b.Faction)) list.Add(t.Id);
            result.Add(list.ToImmutable());
        }
        return result.MoveToImmutable();
    }

    /// <summary>
    /// M3-4: each unit's <c>trainedAt</c> must name a building of its own faction; it becomes
    /// <see cref="UnitDef.TrainedAtTypeId"/>. An unknown id and another faction's building are one error each, at the
    /// unit's <c>trainedAt</c> (a missing one was already reported).
    /// </summary>
    private static void ResolveTrainedAt(Checker c, string[] folders, UnitFileJson?[] unitFiles, List<(int Faction, int Index)> accepted,
        KeyIndex unitKeys, UnitDef[] units, BuildingDef[] buildings)
    {
        var table = new string[buildings.Length];
        for (int b = 0; b < buildings.Length; b++) table[b] = buildings[b].Key;
        var keys = new KeyIndex(table);
        foreach ((int f, int i) in accepted)
        {
            UnitDef u = units[unitKeys.IdOf(unitFiles[f]!.Units![i]!.Id!)];
            if (u == null || u.TrainedAt.Length == 0) continue;
            c.CurrentFile = $"factions/{folders[f]}/units.json";
            string path = $"units[{i}].trainedAt";
            int b = keys.IdOf(u.TrainedAt);
            if (b < 0)
                c.Error(path, $"unknown building '{u.TrainedAt}' (not in any buildings.json)");
            else if (buildings[b].Faction != u.Faction)
                c.Error(path, $"building '{u.TrainedAt}' belongs to faction '{folders[buildings[b].Faction]}', not '{folders[f]}'");
            else
                u.TrainedAtTypeId = b;
        }
    }

    /// <summary>Per building type, the unit ids that name it in <c>trainedAt</c>, ascending (units are in id order).</summary>
    private static ImmutableArray<ImmutableArray<int>> TrainsPerBuilding(UnitDef[] units, int buildingCount)
    {
        var lists = new ImmutableArray<int>.Builder[buildingCount];
        for (int b = 0; b < buildingCount; b++) lists[b] = ImmutableArray.CreateBuilder<int>();
        for (int id = 0; id < units.Length; id++)
            if ((uint)units[id].TrainedAtTypeId < (uint)buildingCount) lists[units[id].TrainedAtTypeId].Add(id);
        var result = ImmutableArray.CreateBuilder<ImmutableArray<int>>(buildingCount);
        for (int b = 0; b < buildingCount; b++) result.Add(lists[b].ToImmutable());
        return result.MoveToImmutable();
    }

    /// <summary>Converts a duration in seconds to whole ticks at <see cref="SimConstants.TicksPerSecond"/>, rounding to nearest.</summary>
    public static int SecondsToTicks(double seconds) =>
        (int)Math.Round(seconds * SimConstants.TicksPerSecond, MidpointRounding.AwayFromZero);

    /// <summary>Converts a population cost to half-pop units (1 → 2, 1.5 → 3); -1 if it is not a multiple of 0.5.</summary>
    public static int ToHalfPop(double pop)
    {
        double half = pop * 2;
        return half == Math.Floor(half) ? (int)half : -1;
    }

    private static DamageTable? BuildDamageTable(Checker c, DamageTableJson j)
    {
        string[] classKeys = c.Keys(c.Obj(j.ArmorClasses, "armorClasses"), "armorClasses", x => x?.Id, out string[] classNames, x => x?.DisplayName);
        string[] typeKeys = c.Keys(c.Obj(j.DamageTypes, "damageTypes"), "damageTypes", x => x?.Id, out string[] typeNames, x => x?.DisplayName);
        var ignores = new bool[typeKeys.Length];
        var mult = new float[typeKeys.Length * classKeys.Length];
        for (int i = 0; j.DamageTypes != null && i < j.DamageTypes.Count; i++)
        {
            DamageTypeJson? t = j.DamageTypes[i];
            int type = t?.Id == null ? -1 : Array.BinarySearch(typeKeys, t.Id, StringComparer.Ordinal);
            if (t == null || type < 0) continue;
            string p = $"damageTypes[{i}]";
            ignores[type] = t.IgnoresArmor ?? false;
            Dictionary<string, double>? m = c.Obj(t.Multipliers, p + ".multipliers");
            if (m == null) continue;
            foreach (string key in SortedKeys(m))
            {
                if (Array.BinarySearch(classKeys, key, StringComparer.Ordinal) < 0)
                    c.Error($"{p}.multipliers.{key}", $"unknown armor class '{key}'");
            }
            for (int a = 0; a < classKeys.Length; a++)
            {
                if (m.TryGetValue(classKeys[a], out double v))
                    mult[type * classKeys.Length + a] = (float)c.NonNeg(v, $"{p}.multipliers.{classKeys[a]}");
                else
                    c.Error($"{p}.multipliers", $"no multiplier for armor class '{classKeys[a]}'");
            }
        }
        return new DamageTable
        {
            ArmorClassKeys = ImmutableArray.Create(classKeys),
            ArmorClassNames = ImmutableArray.Create(classNames),
            DamageTypeKeys = ImmutableArray.Create(typeKeys),
            DamageTypeNames = ImmutableArray.Create(typeNames),
            IgnoresArmor = ImmutableArray.Create(ignores),
            Multipliers = ImmutableArray.Create(mult),
        };
    }

    private static RulesDef BuildRules(Checker c, RulesJson j)
    {
        RateJson? rate = c.Obj(j.GatherRate, "gatherRate");
        MinesJson? start = c.Obj(j.StartMines, "startMines");
        MinesJson? exp = c.Obj(j.ExpansionMines, "expansionMines");
        RepairJson? repair = c.Obj(j.Repair, "repair");
        StealthJson? stealth = c.Obj(j.Stealth, "stealth");
        return new RulesDef
        {
            StartingResources = BuildStartingResources(c, j.StartingResources),
            StartingWorkers = c.Int(j.StartingWorkers, "startingWorkers", 0),
            HalfPopCap = 2 * c.Int(j.PopCap, "popCap", 1),
            WorkerCarry = c.Int(j.WorkerCarry, "workerCarry", 1),
            GoldPerTick = (float)(c.Pos(rate?.Gold, "gatherRate.gold") / SimConstants.TicksPerSecond),
            WoodPerTick = (float)(c.Pos(rate?.Wood, "gatherRate.wood") / SimConstants.TicksPerSecond),
            StartMineCount = c.Int(start?.Count, "startMines.count", 0),
            StartMineGold = c.Int(start?.Gold, "startMines.gold", 1),
            ExpansionMineCount = c.Int(exp?.Count, "expansionMines.count", 0),
            ExpansionMineGold = c.Int(exp?.Gold, "expansionMines.gold", 1),
            TreeWood = c.Int(j.TreeWood, "treeWood", 1),
            NodeSearchRadius = (float)c.Pos(j.NodeSearchRadius, "nodeSearchRadius"),
            RepairRateFactor = repair == null ? 0f : Factor(c, repair.RateFactor, "repair.rateFactor"),
            RepairCostFactor = repair == null ? 0f : Factor(c, repair.CostFactor, "repair.costFactor"),
            BuildingSight = (float)c.Sight(j.BuildingSight, "buildingSight", "rules"),
            // M4-5: required; a missing object is one error.
            StealthProximity = stealth == null ? 0f : (float)c.Sight(stealth.Proximity, "stealth.proximity", "rules", "proximity"),
            RevealTicks = stealth == null ? 0 : c.Ticks(stealth.RevealSeconds, "stealth.revealSeconds", 1),
            GatherOverlap = GatherOverlap(c, j.GatherOverlap), // M6-S9
            DrawAfterTicks = DrawAfter(c, j.Draw), // M6-S13
        };
    }

    /// <summary>
    /// M6-S13: <c>draw.afterSeconds</c> in ticks. The block left out (or written <c>null</c>) is no draw rule (0). In the block
    /// the field is required: missing, a JSON null, a value that isn't a number, zero or a negative, a value over
    /// <see cref="DataLimits.MaxDrawSeconds"/> and a value that rounds to 0 ticks are one error each, and read as 0.
    /// </summary>
    private static int DrawAfter(Checker c, DrawJson? j)
    {
        const string p = "draw.afterSeconds";
        if (j == null) return 0;
        NumberJson? s = j.AfterSeconds;
        if (s == null)
            c.Error(p, "missing required field (leave the whole draw block out for no draw rule)");
        else if (s.Token == JsonTokenType.Null)
            c.Error(p, "null is not a number (leave the whole draw block out for no draw rule)");
        else if (s.Token != JsonTokenType.Number)
            c.Error(p, "wrong type of value: expected a number");
        else if (!(s.Value > 0))
            c.Error(p, $"{s.Value} must be positive");
        else if (!(s.Value <= DataLimits.MaxDrawSeconds))
            c.Error(p, $"{s.Value} s is above the maximum {DataLimits.MaxDrawSeconds} s");
        else if (SecondsToTicks(s.Value) < 1)
            c.Error(p, $"{s.Value} s rounds to 0 ticks");
        else
            return SecondsToTicks(s.Value);
        return 0;
    }

    /// <summary>
    /// M6-S9: <c>gatherOverlap</c>, optional (absent = 0, off): a number from 0 to <see cref="DataLimits.MaxGatherOverlap"/>. A JSON
    /// null, a value that isn't a number, a negative and a value over the cap are one error each, and read as 0.
    /// </summary>
    private static float GatherOverlap(Checker c, NumberJson? j)
    {
        const string p = "gatherOverlap";
        if (j == null) return 0f;
        if (j.Token == JsonTokenType.Null)
            c.Error(p, "null is not a number (leave the field out for no overlap)");
        else if (j.Token != JsonTokenType.Number)
            c.Error(p, "wrong type of value: expected a number");
        else if (!(j.Value >= 0))
            c.Error(p, $"{j.Value} must not be negative");
        else if (!(j.Value <= DataLimits.MaxGatherOverlap))
            c.Error(p, $"{j.Value} is above the maximum {DataLimits.MaxGatherOverlap}");
        else
            return (float)j.Value;
        return 0f;
    }

    /// <summary>
    /// M6-S6: the <c>startingResources</c> presets in file order: each a unique snake_case id of at most
    /// <see cref="DataLimits.MaxStartingResourcesIdLength"/> characters, a display name, an optional description, gold and wood
    /// from 0 to <see cref="DataLimits.MaxInteger"/>, an optional <c>aiSpendAbove</c> in the same range (BUG-1050; left out: 0); at most <see cref="DataLimits.MaxStartingResourcesPresets"/> of them, one
    /// of them <see cref="StartingResourcesDef.StandardId"/>.
    /// </summary>
    private static ImmutableArray<StartingResourcesDef> BuildStartingResources(Checker c, List<StartingResourcesJson?>? list)
    {
        if (c.Obj(list, "startingResources") == null) return ImmutableArray<StartingResourcesDef>.Empty;
        if (list!.Count > DataLimits.MaxStartingResourcesPresets)
            c.Error("startingResources", $"{list.Count} presets, above the maximum {DataLimits.MaxStartingResourcesPresets}");
        var presets = ImmutableArray.CreateBuilder<StartingResourcesDef>(list.Count);
        var seen = new List<string>();
        for (int i = 0; i < list.Count; i++)
        {
            string p = $"startingResources[{i}]";
            StartingResourcesJson? r = c.Obj(list[i], p);
            if (r == null) continue;
            string id = c.Id(r.Id, p + ".id");
            if (id.Length > DataLimits.MaxStartingResourcesIdLength)
            {
                c.Error(p + ".id", $"id '{id}' is longer than {DataLimits.MaxStartingResourcesIdLength} characters");
                id = "";
            }
            else if (id.Length > 0 && seen.Contains(id))
            {
                c.Error(p + ".id", $"duplicate starting-resources id '{id}'");
                id = "";
            }
            if (id.Length > 0) seen.Add(id);
            presets.Add(new StartingResourcesDef
            {
                Key = id,
                DisplayName = c.Text(r.DisplayName, p + ".displayName"),
                Description = r.Description ?? "",
                Gold = c.Int(r.Gold, p + ".gold", 0),
                Wood = c.Int(r.Wood, p + ".wood", 0),
                AiSpendAbove = r.AiSpendAbove == null ? 0 : c.Int(r.AiSpendAbove, p + ".aiSpendAbove", 0),
            });
        }
        if (!seen.Contains(StartingResourcesDef.StandardId))
            c.Error("startingResources", $"no '{StartingResourcesDef.StandardId}' preset (every match without a pick, and every save or replay from before presets, plays it)");
        return presets.ToImmutable();
    }

    /// <summary>
    /// A fraction from 2^-16 to 1 (a missing <c>repair</c> object is one error, reported by the caller). Repair runs in
    /// 2^16 fixed point (<c>EconomyConstants.RepairFixedOne</c>), where a smaller factor rounds to 0: a repair that
    /// restores or costs nothing (BUG-0092).
    /// </summary>
    private static float Factor(Checker c, double? value, string path)
    {
        double f = c.Pos(value, path);
        if (f > 1)
        {
            c.Error(path, $"{f} is above the maximum 1");
            return 0f;
        }
        if (f > 0 && f < MinFactor)
        {
            c.Error(path, $"{f} is below the minimum 2^-16 ({MinFactor}), which rounds to 0 in repair's fixed point");
            return 0f;
        }
        return (float)f;
    }

    /// <summary>Smallest repair factor: one unit of <c>EconomyConstants.RepairFixedOne</c> (2^16).</summary>
    private const double MinFactor = 1.0 / Economy.EconomyConstants.RepairFixedOne;

    /// <summary>Resource node types, indexed by id in ordinal order of their string ids; a repeated id is an error at its second definition.</summary>
    private static ResourceDef[] BuildResources(Checker c, ResourceFileJson j)
    {
        List<ResourceJson?>? list = c.Obj(j.Resources, "resources");
        int errorsBefore = c.Errors.Count;
        var accepted = new List<int>();
        var keys = new List<string>();
        for (int i = 0; list != null && i < list.Count; i++)
        {
            string id = c.Id(list[i]?.Id, $"resources[{i}].id");
            if (id.Length == 0) continue;
            if (keys.Contains(id))
            {
                c.Error($"resources[{i}].id", $"duplicate resource id '{id}'");
                continue;
            }
            keys.Add(id);
            accepted.Add(i);
        }
        string[] sorted = keys.ToArray();
        Array.Sort(sorted, StringComparer.Ordinal);
        var defs = new ResourceDef[sorted.Length];
        foreach (int i in accepted)
        {
            ResourceJson r = list![i]!;
            string p = $"resources[{i}]";
            int id = Array.BinarySearch(sorted, r.Id!, StringComparer.Ordinal);
            string kindKey = c.Text(r.Resource, p + ".resource");
            int kind = DataLimits.ResourceKindIds.IndexOf(kindKey);
            if (kindKey.Length > 0 && kind < 0)
                c.Error(p + ".resource", $"unknown resource '{kindKey}' (expected one of {string.Join(", ", DataLimits.ResourceKindIds)})");
            FootprintJson? fp = c.Obj(r.Footprint, p + ".footprint");
            // A missing footprint is one error, not three.
            int fw = fp == null ? 0 : c.Side(fp.Width, p + ".footprint.width");
            int fh = fp == null ? 0 : c.Side(fp.Height, p + ".footprint.height");
            // The forest placer grows forests cell by cell (BUG-0074): a tree is one cell. (A bad side already erred.)
            if (kind == (int)ResourceKind.Wood && fw > 0 && fh > 0 && (fw != 1 || fh != 1))
                c.Error(p + ".footprint", $"a wood resource's footprint must be 1 x 1, not {fw} x {fh} (forests are placed cell by cell)");
            defs[id] = new ResourceDef
            {
                Id = id,
                Key = r.Id!,
                DisplayName = c.Text(r.DisplayName, p + ".displayName"),
                Description = c.Text(r.Description, p + ".description"),
                Resource = (ResourceKind)Math.Max(kind, 0),
                FootprintWidth = fw,
                FootprintHeight = fh,
            };
        }
        // One type per kind is required: with none, the placer would silently place nothing of it (BUG-0076). Checked only
        // on an otherwise clean list, so a broken entry is one error, not two.
        for (int k = 0; list != null && c.Errors.Count == errorsBefore && k < DataLimits.ResourceKindIds.Length; k++)
        {
            bool found = false;
            foreach (ResourceDef d in defs) found |= (int)d.Resource == k;
            if (!found) c.Error("resources", $"no '{DataLimits.ResourceKindIds[k]}' resource type (one per kind is required)");
        }
        return defs;
    }

    /// <summary>
    /// Every faction's <c>buildings.json</c> (required, M3-2): ids unique across factions (a repeat is an
    /// error at its second definition), indexed faction by faction in faction order, ordinal within a faction (M7-3).
    /// </summary>
    private static BuildingDef[] BuildBuildings(Checker c, string[] folders, RulesDef? rules, DamageTable? table, ProjectileDef[]? projectiles, out BuildingFileJson?[] files, out List<(int Faction, int Index)> accepted)
    {
        files = new BuildingFileJson?[folders.Length];
        var firstFile = new Dictionary<string, string>(StringComparer.Ordinal); // load-time only
        accepted = new List<(int Faction, int Index)>();
        for (int f = 0; f < folders.Length; f++)
        {
            BuildingFileJson? file = files[f] = c.Read($"factions/{folders[f]}/buildings.json", DataJsonContext.Default.BuildingFileJson);
            List<BuildingJson?>? list = file == null ? null : c.Obj(file.Buildings, "buildings");
            for (int i = 0; list != null && i < list.Count; i++)
            {
                string id = c.Id(list[i]?.Id, $"buildings[{i}].id");
                if (id.Length == 0) continue;
                if (firstFile.TryGetValue(id, out string? first))
                    c.Error($"buildings[{i}].id", $"duplicate building id '{id}' (first defined in {first})");
                else
                {
                    firstFile.Add(id, c.CurrentFile);
                    accepted.Add((f, i));
                }
            }
        }

        // Copies of the out parameters, which the lambdas below can't capture.
        List<(int Faction, int Index)> acceptedList = accepted;
        BuildingFileJson?[] fileList = files;
        // M7-3: building type ids faction by faction (the order file's), ordinal within each faction.
        KeyIndex keys = new(FactionKeys(folders.Length, accepted, (f, i) => fileList[f]!.Buildings![i]!.Id!));
        var defs = new BuildingDef[keys.Length];
        foreach ((int f, int i) in accepted)
        {
            c.CurrentFile = $"factions/{folders[f]}/buildings.json";
            BuildingJson b = files[f]!.Buildings![i]!;
            string p = $"buildings[{i}]";
            int id = keys.IdOf(b.Id!);
            string slotKey = c.Text(b.Slot, p + ".slot");
            int slot = DataLimits.BuildingSlotIds.IndexOf(slotKey);
            if (slotKey.Length > 0 && slot < 0)
                c.Error(p + ".slot", $"unknown slot '{slotKey}' (expected one of {string.Join(", ", DataLimits.BuildingSlotIds)})");
            FootprintJson? fp = c.Obj(b.Footprint, p + ".footprint");
            CostJson? cost = c.Obj(b.Cost, p + ".cost");
            double pop = c.NonNeg(b.PopProvided, p + ".popProvided");
            int halfPop = ToHalfPop(pop);
            if (halfPop < 0) c.Error(p + ".popProvided", $"pop {pop} is not a multiple of 0.5");
            if (b.DropOff == null) c.Error(p + ".dropOff", "missing required field");
            // M7-4: the view's model scale, optional (1 when absent), the unit scale's range and rule (M7-1).
            double scale = b.Scale ?? 1.0;
            if (!(scale >= DataLimits.MinUnitScale && scale <= DataLimits.MaxUnitScale))
            {
                c.Error(p + ".scale", $"{b.Id}: scale {scale} is outside {DataLimits.MinUnitScale}-{DataLimits.MaxUnitScale}");
                scale = 1.0;
            }
            defs[id] = new BuildingDef
            {
                Id = id,
                Key = b.Id!,
                Faction = f,
                Slot = (BuildingSlot)Math.Max(slot, 0),
                DisplayName = c.Text(b.DisplayName, p + ".displayName"),
                Description = c.Text(b.Description, p + ".description"),
                // A missing footprint is one error, not three.
                FootprintWidth = fp == null ? 0 : c.Side(fp.Width, p + ".footprint.width"),
                FootprintHeight = fp == null ? 0 : c.Side(fp.Height, p + ".footprint.height"),
                Hp = c.Int(b.Hp, p + ".hp", 1),
                Armor = c.Int(b.Armor, p + ".armor", 0),
                // A missing cost is one error, like a missing footprint (BUG-0079).
                CostGold = cost == null ? 0 : c.Int(cost.Gold, p + ".cost.gold", 0),
                CostWood = cost == null ? 0 : c.Int(cost.Wood, p + ".cost.wood", 0),
                BuildTicks = c.Ticks(b.BuildTime, p + ".buildTime", 1),
                HalfPopProvided = Math.Max(halfPop, 0),
                DropOff = b.DropOff ?? false,
                Requires = c.Ids(b.Requires, p + ".requires"),
                // M4-3a: optional; absent takes the rules' default (0 when rules.json failed, which is reported already).
                Sight = b.Sight == null ? rules?.BuildingSight ?? 0f : (float)c.Sight(b.Sight, p + ".sight", b.Id!),
                // M4-3b: optional; a building without them never shoots and detects nothing.
                Attack = b.Attack == null ? null : BuildBuildingAttack(c, b.Attack, p + ".attack", b.Id!, table, projectiles),
                Detector = b.Detector == null ? 0f : (float)c.Sight(b.Detector, p + ".detector", b.Id!, "detector"),
                Scale = (float)scale,
            };
        }
        // BUG-0010: every faction fills the ten building template slots, one building each (docs/02 "Buildings").
        for (int f = 0; f < folders.Length; f++)
        {
            if (fileList[f]?.Buildings == null) continue;
            c.CurrentFile = $"factions/{folders[f]}/buildings.json";
            CheckSlots(c, "buildings", "building", DataLimits.BuildingSlotIds, acceptedList, f,
                k => defs[keys.IdOf(fileList[f]!.Buildings![k]!.Id!)] is { } d ? ((int)d.Slot, d.Key) : (-1, ""));
        }
        return defs;
    }

    private static FactionDef BuildFaction(Checker c, FactionJson j, string folder, int id, ImmutableArray<int> units, StatusDef[]? statuses)
    {
        string key = c.Id(j.Id, "id");
        if (key.Length > 0 && key != folder)
            c.Error("id", $"faction id '{key}' does not match its folder name '{folder}'");
        TextJson? bonus = c.Obj(j.Bonus, "bonus");
        ResourceNamesJson? res = c.Obj(j.Resources, "resources");
        PaletteJson? pal = c.Obj(j.Palette, "palette");
        // M7-1: the optional regeneration modifier (docs/03 "Data format": dynamic bonuses are faction modifiers).
        int regenPerTick = 0, regenDelay = 0;
        if (j.Regen != null)
        {
            regenPerTick = RegenRate(c, j.Regen.HpPerSecond, "regen.hpPerSecond");
            regenDelay = c.Ticks(j.Regen.Delay, "regen.delay", 0);
        }
        // M8-1: the optional forest stealth (docs/factions/shadow.md "Children of Shadow").
        int forestStatus = -1, forestDelay = 0, forestExcept = 0;
        if (j.ForestStealth != null) ForestStealth(c, j.ForestStealth, statuses, out forestStatus, out forestDelay, out forestExcept);
        return new FactionDef
        {
            Id = id,
            Key = folder,
            DisplayName = c.Text(j.DisplayName, "displayName"),
            Description = c.Text(j.Description, "description"),
            BonusDisplayName = c.Text(bonus?.DisplayName, "bonus.displayName"),
            BonusDescription = c.Text(bonus?.Description, "bonus.description"),
            GoldName = c.Text(res?.Gold?.DisplayName, "resources.gold.displayName"),
            WoodName = c.Text(res?.Wood?.DisplayName, "resources.wood.displayName"),
            PrimaryColor = c.Color(pal?.Primary, "palette.primary"),
            SecondaryColor = c.Color(pal?.Secondary, "palette.secondary"),
            AccentColor = c.Color(pal?.Accent, "palette.accent"),
            Units = units,
            RegenPerTick = regenPerTick,
            RegenDelayTicks = regenDelay,
            ForestStealthStatus = forestStatus,
            ForestStealthDelayTicks = forestDelay,
            ForestStealthExceptSlots = forestExcept,
        };
    }

    /// <summary>
    /// M8-1: <c>faction.json</c> <c>forestStealth { status, delay, exceptSlots }</c>. <c>status</c> (required) names a status
    /// of kind <c>stealthed</c>; <c>delay</c> (required) is seconds, at least a tick once converted and at most
    /// <see cref="DataLimits.MaxForestStealthDelay"/>; <c>exceptSlots</c> (optional) lists unit slot names
    /// (<see cref="DataLimits.SlotIds"/>), each once. One error per bad field, at its path; a broken <c>statuses.json</c> is
    /// reported there, not again here. Absent fields come out as no bonus (-1, 0, 0) only when the load fails anyway.
    /// </summary>
    private static void ForestStealth(Checker c, ForestStealthJson j, StatusDef[]? statuses, out int status, out int delayTicks, out int exceptMask)
    {
        status = -1;
        delayTicks = 0;
        exceptMask = 0;
        const string p = "forestStealth";
        if (j.Status == null) c.Error(p + ".status", "missing required field");
        else if (statuses != null)
        {
            int found = -1;
            for (int s = 0; s < statuses.Length; s++)
                if (string.Equals(statuses[s].Key, j.Status, StringComparison.Ordinal)) found = s;
            if (found < 0)
                c.Error(p + ".status", $"unknown status '{j.Status}' (not in common/statuses.json)");
            else if (statuses[found].Kind != StatusKind.Stealthed)
                c.Error(p + ".status", $"status '{j.Status}' is of kind '{DataLimits.StatusKindIds[(int)statuses[found].Kind]}', not 'stealthed' (forest stealth hides the unit)");
            else status = found;
        }
        if (j.Delay is double d && d > DataLimits.MaxForestStealthDelay)
            c.Error(p + ".delay", $"{d} s is above the maximum {DataLimits.MaxForestStealthDelay} s");
        else delayTicks = c.Ticks(j.Delay, p + ".delay", 1);
        exceptMask = SlotMask(c, j.ExceptSlots, p + ".exceptSlots");
    }

    /// <summary>
    /// A list of unit slot names (<see cref="DataLimits.SlotIds"/>) at <paramref name="path"/> as a bit per <see cref="UnitSlot"/>:
    /// M8-1's <c>forestStealth.exceptSlots</c>, M8-5's teleport <c>exceptSlots</c>. One error per bad entry at
    /// <c>path[i]</c> (null, unknown, <c>"summoned"</c> (M8-6: not a template slot), or listed twice); 0 for an absent list.
    /// </summary>
    private static int SlotMask(Checker c, List<string?>? list, string path)
    {
        int mask = 0;
        if (list == null) return mask;
        for (int i = 0; i < list.Count; i++)
        {
            string at = $"{path}[{i}]";
            string? key = list[i];
            int slot = key == null ? -1 : DataLimits.SlotIds.IndexOf(key);
            if (key == null) c.Error(at, "missing required field");
            // M8-6: the list keeps the seven template names (a summoned unit is never forest-hidden, and a teleport carries it).
            else if (key == DataLimits.SummonedSlotId)
                c.Error(at, $"'{key}' is not a template slot: this list names only {string.Join(", ", DataLimits.SlotIds)}");
            else if (slot < 0) c.Error(at, $"unknown slot '{key}' (expected one of {string.Join(", ", DataLimits.SlotIds)})");
            else if ((mask & (1 << slot)) != 0) c.Error(at, $"slot '{key}' is listed twice");
            else mask |= 1 << slot;
        }
        return mask;
    }

    /// <summary>
    /// M7-1: a regeneration rate in HP per second (<c>regen.hpPerSecond</c>) as fixed-point units a tick: required, above 0,
    /// at most <see cref="DataLimits.MaxRegenPerSecond"/>, and at least one unit a tick once converted
    /// (<see cref="RegenPerTick"/>); 0 after reporting otherwise.
    /// </summary>
    private static int RegenRate(Checker c, double? hpPerSecond, string path)
    {
        int errorsBefore = c.Errors.Count;
        double v = c.Pos(hpPerSecond, path);
        if (c.Errors.Count > errorsBefore) return 0;
        if (v > DataLimits.MaxRegenPerSecond)
        {
            c.Error(path, $"{v} HP/s is above the maximum {DataLimits.MaxRegenPerSecond} HP/s");
            return 0;
        }
        if (!IsOnRegenStep(v))
        {
            c.Error(path, OffRegenStep(v));
            return 0;
        }
        int perTick = RegenPerTick(v);
        if (perTick < 1) c.Error(path, $"{v} HP/s rounds to 0 (the step is {RegenStep} HP/s)");
        return perTick;
    }

    /// <summary>M7-H1 (BUG-1166): the regeneration step in HP per second, one fixed-point unit a tick (0.05 HP/s).</summary>
    internal static double RegenStep => 1.0 * SimConstants.TicksPerSecond / Combat.CombatConstants.RegenFixedOne;

    /// <summary>
    /// M7-H1 (BUG-1166, Producer ruling: refuse, as <c>pop</c> does): whether <paramref name="hpPerSecond"/> is a whole number of
    /// <see cref="RegenStep"/>s. Off the step a rate was rounded silently, and a status magnitude (a float) rounded differently
    /// from the same faction rate (a double) at the half-steps; on it both convert alike. The tolerance only absorbs the
    /// decimal-to-binary error of a written step value (7.7 x 20 is 154.00000000000003), far below any written difference.
    /// </summary>
    internal static bool IsOnRegenStep(double hpPerSecond)
    {
        double units = hpPerSecond * Combat.CombatConstants.RegenFixedOne / SimConstants.TicksPerSecond;
        return Math.Abs(units - Math.Round(units)) < 1e-9;
    }

    /// <summary>The load error for a rate off <see cref="RegenStep"/>, naming the value and the step.</summary>
    internal static string OffRegenStep(double hpPerSecond) =>
        $"{hpPerSecond} HP/s is not a multiple of {RegenStep} HP/s (the regeneration step)";

    /// <summary>
    /// M7-1: HP per second as regeneration units a tick, <c>round(hpPerSecond x RegenFixedOne / TicksPerSecond)</c> (half away
    /// from zero): 1 → 20, 1.5 → 30 (<see cref="Combat.CombatConstants.RegenFixedOne"/>).
    /// </summary>
    public static int RegenPerTick(double hpPerSecond) =>
        (int)Math.Round(hpPerSecond * Combat.CombatConstants.RegenFixedOne / SimConstants.TicksPerSecond, MidpointRounding.AwayFromZero);

    private static UnitDef BuildUnit(Checker c, UnitJson u, string p, int id, int faction, RulesDef? rules, DamageTable? table, ProjectileDef[]? projectiles,
        StatusDef[]? statuses)
    {
        string slotKey = c.Text(u.Slot, p + ".slot");
        int slot = DataLimits.SlotIds.IndexOf(slotKey);
        // M8-6 (Request 56 G6): a summoned row, outside the seven template slots (SummonedRefused checks its fields).
        bool summoned = slotKey == DataLimits.SummonedSlotId;
        if (summoned) slot = (int)UnitDef.SummonedSlot;
        else if (slotKey.Length > 0 && slot < 0)
            c.Error(p + ".slot", $"unknown slot '{slotKey}' (expected one of {string.Join(", ", DataLimits.SlotIds)}, or '{DataLimits.SummonedSlotId}')");

        double radius = c.Pos(u.Radius, p + ".radius");
        if (radius > 0 && (radius <DataLimits.MinUnitRadius || radius > DataLimits.MaxUnitRadius))
            c.Error(p + ".radius", $"radius {radius} is outside {DataLimits.MinUnitRadius}-{DataLimits.MaxUnitRadius} m");

        if (summoned) SummonedRefused(c, u, p);
        double pop = summoned ? 0 : c.NonNeg(u.Pop, p + ".pop");
        int halfPop = ToHalfPop(pop);
        if (halfPop < 0) c.Error(p + ".pop", $"pop {pop} is not a multiple of 0.5");

        CostJson? cost = summoned ? null : c.Obj(u.Cost, p + ".cost");
        // M7-1: the view's model scale, optional (1 when absent).
        double scale = u.Scale ?? 1.0;
        if (!(scale >= DataLimits.MinUnitScale && scale <= DataLimits.MaxUnitScale))
        {
            c.Error(p + ".scale", $"{u.Id}: scale {scale} is outside {DataLimits.MinUnitScale}-{DataLimits.MaxUnitScale}");
            scale = 1.0;
        }
        // M7-2: how many units one queue item spawns, optional (1 when absent), a whole number 1-8.
        int spawnCount = 1;
        if (u.SpawnCount is double n)
        {
            if (n >= 1 && n <= DataLimits.MaxSpawnCount && n == Math.Floor(n)) spawnCount = (int)n;
            else c.Error(p + ".spawnCount", $"{u.Id}: spawnCount {n} is not a whole number 1-{DataLimits.MaxSpawnCount}");
        }
        // M7-3 (BUG-1167): an item whose population is above the hard cap can never start (ProductionSystem waits for
        // room), so it would wedge its building's queue for the match. Checked once rules.json is read.
        if (rules != null && rules.HalfPopCap > 0 && halfPop > 0 && (long)halfPop * spawnCount > rules.HalfPopCap) // a broken popCap is reported once
        {
            string itemPop = (halfPop * (long)spawnCount / 2.0).ToString(CultureInfo.InvariantCulture), cap = (rules.HalfPopCap / 2).ToString(CultureInfo.InvariantCulture);
            if (u.SpawnCount != null)
                c.Error(p + ".spawnCount", $"{u.Id}: one queue item is spawnCount {spawnCount} x pop {pop.ToString(CultureInfo.InvariantCulture)} = {itemPop} pop, above rules.popCap {cap}: it could never start");
            else
                c.Error(p + ".pop", $"{u.Id}: pop {itemPop} is above rules.popCap {cap}: it could never start");
        }
        // M8-2: the optional stand-still stealth (docs/factions/shadow.md "Unit notes", the Shadow Archer).
        int stillStatus = -1, stillDelay = 0;
        if (u.StillStealth != null) StillStealth(c, u.StillStealth, p, u.Id, statuses, out stillStatus, out stillDelay);
        return new UnitDef
        {
            Id = id,
            Key = u.Id!,
            Faction = faction,
            Slot = (UnitSlot)Math.Max(slot, 0),
            DisplayName = c.Text(u.DisplayName, p + ".displayName"),
            Description = c.Text(u.Description, p + ".description"),
            Model = c.Text(u.Model, p + ".model"),
            Hp = c.Int(u.Hp, p + ".hp", 1),
            Armor = c.Int(u.Armor, p + ".armor", 0),
            ArmorClass = c.Ref(table?.ArmorClassKeys, u.ArmorClass, p + ".armorClass", "armor class"),
            Attack = BuildAttack(c, c.Obj(u.Attack, p + ".attack"), p + ".attack", table, projectiles, u.Id ?? ""),
            SpeedPerTick = (float)(c.Pos(u.Speed, p + ".speed") / SimConstants.TicksPerSecond),
            Sight = (float)c.Sight(u.Sight, p + ".sight", u.Id!),
            Radius = (float)radius,
            // M8-6: a summoned row has none of the training fields (each written one is refused above): 0, "" and empty.
            CostGold = summoned ? 0 : c.Int(cost?.Gold, p + ".cost.gold", 0),
            CostWood = summoned ? 0 : c.Int(cost?.Wood, p + ".cost.wood", 0),
            HalfPop = Math.Max(halfPop, 0),
            TrainTicks = summoned ? 0 : c.Ticks(u.TrainTime, p + ".trainTime", 1),
            TrainedAt = summoned ? "" : c.Text(u.TrainedAt, p + ".trainedAt"),
            Requires = summoned ? ImmutableArray<string>.Empty : c.Ids(u.Requires, p + ".requires"),
            Tags = c.Ids(u.Tags, p + ".tags"),
            // M4-5: optional; a unit without one detects only by proximity.
            Detector = u.Detector == null ? 0f : (float)c.Sight(u.Detector, p + ".detector", u.Id!, "detector"),
            Scale = (float)scale,
            SpawnCount = spawnCount,
            Carry = OptionalCarry(c, u.Carry, p + ".carry", slot == (int)UnitSlot.Worker, u.Id),
            MaxAlive = summoned ? 0 : OptionalMaxAlive(c, u.MaxAlive, p + ".maxAlive", spawnCount, u.Id), // M8-4
            StillStealthStatus = stillStatus,
            StillStealthDelayTicks = stillDelay,
        };
    }

    /// <summary>
    /// M8-6 (Request 56 G6): a <c>"slot": "summoned"</c> row is never trained, so each training field it carries
    /// (<c>trainedAt</c>, <c>cost</c>, <c>pop</c>, <c>trainTime</c>, <c>requires</c>, <c>maxAlive</c>) is one error at its path
    /// naming the unit, whatever its value (an empty list and a JSON <c>null</c> <c>maxAlive</c> included; a JSON <c>null</c>
    /// elsewhere reads as absent, as for every optional field).
    /// </summary>
    private static void SummonedRefused(Checker c, UnitJson u, string p)
    {
        void Refuse(bool present, string field)
        {
            if (present) c.Error($"{p}.{field}", $"{u.Id}: a '{DataLimits.SummonedSlotId}' unit has no {field} (it is never trained: only a spawn effect makes it)");
        }
        Refuse(u.TrainedAt != null, "trainedAt");
        Refuse(u.Cost != null, "cost");
        Refuse(u.Pop != null, "pop");
        Refuse(u.TrainTime != null, "trainTime");
        Refuse(u.Requires != null, "requires");
        Refuse(u.MaxAlive != null, "maxAlive");
    }

    /// <summary>
    /// M8-6 (Request 56 G6): every <c>"slot": "summoned"</c> row must be named by a <c>spawn</c> effect of an ability of its own
    /// faction (a spawn naming another faction's unit is refused where it is written); a row none names could never appear,
    /// one error at its <c>slot</c> naming it. Run only when the abilities loaded clean, so a broken abilities file is
    /// reported once.
    /// </summary>
    private static void CheckSummonedNamed(Checker c, string[] folders, UnitFileJson?[] unitFiles, List<(int Faction, int Index)> accepted,
        KeyIndex unitKeys, UnitDef[] units, AbilityDef[] abilities)
    {
        foreach ((int f, int i) in accepted)
        {
            UnitDef u = units[unitKeys.IdOf(unitFiles[f]!.Units![i]!.Id!)];
            if (u == null || !u.IsSummonedSlot) continue;
            bool named = false;
            foreach (AbilityDef a in abilities)
            {
                if (a == null || a.Faction != u.Faction) continue;
                foreach (AbilityEffect fx in a.Effects) named |= fx.Kind == AbilityEffectKind.Spawn && fx.Unit == u.Id;
            }
            if (named) continue;
            c.CurrentFile = $"factions/{folders[f]}/units.json";
            c.Error($"units[{i}].slot", $"{u.Key}: no spawn effect of faction '{folders[f]}' names this '{DataLimits.SummonedSlotId}' unit, so it could never appear");
        }
    }

    /// <summary>
    /// M8-2: <c>units.json</c> <c>stillStealth { status, delay }</c>, as <c>forestStealth</c>'s two fields: <c>status</c>
    /// (required) names a status of kind <c>stealthed</c>; <c>delay</c> (required) is seconds, at least a tick once converted
    /// and at most <see cref="DataLimits.MaxForestStealthDelay"/> (the forest's bound). One error per bad field at its path,
    /// the message naming the unit; a broken <c>statuses.json</c> is reported there, not again here. -1 / 0 after an error.
    /// </summary>
    private static void StillStealth(Checker c, StillStealthJson j, string p, string? unit, StatusDef[]? statuses, out int status, out int delayTicks)
    {
        status = -1;
        delayTicks = 0;
        p += ".stillStealth";
        if (j.Status == null) c.Error(p + ".status", $"{unit}: missing required field");
        else if (statuses != null)
        {
            int found = -1;
            for (int s = 0; s < statuses.Length; s++)
                if (string.Equals(statuses[s].Key, j.Status, StringComparison.Ordinal)) found = s;
            if (found < 0)
                c.Error(p + ".status", $"{unit}: unknown status '{j.Status}' (not in common/statuses.json)");
            else if (statuses[found].Kind != StatusKind.Stealthed)
                c.Error(p + ".status", $"{unit}: status '{j.Status}' is of kind '{DataLimits.StatusKindIds[(int)statuses[found].Kind]}', not 'stealthed' (stand-still stealth hides the unit)");
            else status = found;
        }
        if (j.Delay is not double d) c.Error(p + ".delay", $"{unit}: missing required field");
        else if (!(d > 0)) c.Error(p + ".delay", $"{unit}: delay {d} s must be positive");
        else if (d > DataLimits.MaxForestStealthDelay) c.Error(p + ".delay", $"{unit}: delay {d} s is above the maximum {DataLimits.MaxForestStealthDelay} s");
        else
        {
            int ticks = SecondsToTicks(d);
            if (ticks < 1) c.Error(p + ".delay", $"{unit}: delay {d} s rounds to {ticks} ticks");
            else delayTicks = ticks;
        }
    }

    /// <summary>
    /// M8-4 (Request 56 G4): a unit type's limit, optional: a whole number from 1 to <see cref="DataLimits.MaxUnitMaxAlive"/>,
    /// not below the type's <paramref name="spawnCount"/> (a pack bigger than the limit could never be trained); 0 (no limit)
    /// when absent or refused. A JSON null, a string, a fraction, zero, a negative, a value above the bound or below the
    /// spawn count is one error at <paramref name="path"/> naming the unit.
    /// </summary>
    private static int OptionalMaxAlive(Checker c, RawValue? raw, string path, int spawnCount, string? id)
    {
        if (raw == null) return 0;
        if (raw.Token == System.Text.Json.JsonTokenType.Null)
        {
            c.Error(path, $"{id}: null is not a maxAlive (leave the field out for no limit)");
            return 0;
        }
        if (raw.Number is not double value)
        {
            c.Error(path, $"{id}: wrong type of value for maxAlive: expected a whole number 1-{DataLimits.MaxUnitMaxAlive}");
            return 0;
        }
        if (!(value >= 1 && value <= DataLimits.MaxUnitMaxAlive && value == Math.Floor(value)))
        {
            c.Error(path, $"{id}: maxAlive {value.ToString(CultureInfo.InvariantCulture)} is not a whole number 1-{DataLimits.MaxUnitMaxAlive}");
            return 0;
        }
        if (value < spawnCount)
        {
            c.Error(path, $"{id}: maxAlive {value.ToString(CultureInfo.InvariantCulture)} is below spawnCount {spawnCount}: one queue item could never be trained");
            return 0;
        }
        return (int)value;
    }

    /// <summary>
    /// M7-7 (Request 48): a worker's own load a trip, optional: a whole number 1 to <see cref="DataLimits.MaxInteger"/> (the
    /// range of <c>rules.json</c> <c>workerCarry</c>); 0 (none: the rules' value) when absent or refused. A JSON null, a string, a fraction, a value
    /// outside the range, or the field on a unit that is not a worker (only workers gather) is one error at <paramref name="path"/>.
    /// </summary>
    private static int OptionalCarry(Checker c, RawValue? raw, string path, bool worker, string? id)
    {
        if (raw == null) return 0;
        if (raw.Token == System.Text.Json.JsonTokenType.Null)
        {
            c.Error(path, "null is not a carry (leave the field out to use rules.workerCarry)");
            return 0;
        }
        if (raw.Number is not double value)
        {
            c.Error(path, $"wrong type of value: expected a whole number 1-{DataLimits.MaxInteger}");
            return 0;
        }
        if (!(value >= 1 && value <= DataLimits.MaxInteger && value == Math.Floor(value)))
        {
            c.Error(path, $"{id}: carry {value.ToString(CultureInfo.InvariantCulture)} is not a whole number 1-{DataLimits.MaxInteger}");
            return 0;
        }
        if (!worker)
        {
            c.Error(path, $"{id}: only a worker carries resources (its slot is not 'worker')");
            return 0;
        }
        return (int)value;
    }

    /// <summary>
    /// A unit's or (<paramref name="unit"/> null) a building's <c>attack</c>. M8-3: a unit's optional <c>fromStealthBonus</c>
    /// (absent or JSON null: none) is above 0 and at most <see cref="DataLimits.MaxFromStealthBonus"/>, one error at its path
    /// naming the unit otherwise; a building's is refused by <see cref="BuildBuildingAttack"/> and not read here.
    /// </summary>
    private static AttackDef BuildAttack(Checker c, AttackJson? a, string p, DamageTable? table, ProjectileDef[]? projectiles, string? unit)
    {
        double fromStealth = 0;
        if (unit != null && a?.FromStealthBonus is double fs)
        {
            string fp = p + ".fromStealthBonus";
            if (!(fs > 0)) c.Error(fp, $"{unit}: fromStealthBonus {fs.ToString(CultureInfo.InvariantCulture)} must be above 0 (leave the field out for none)");
            else if (fs > DataLimits.MaxFromStealthBonus) c.Error(fp, $"{unit}: fromStealthBonus {fs.ToString(CultureInfo.InvariantCulture)} is above the maximum {DataLimits.MaxFromStealthBonus}");
            else fromStealth = fs;
        }
        int classCount = table?.ArmorClassCount ?? 0;
        var bonus = new float[classCount];
        Array.Fill(bonus, 1f);
        if (a?.BonusVs != null)
        {
            foreach (string key in SortedKeys(a.BonusVs))
            {
                int ac = c.Ref(table?.ArmorClassKeys, key, $"{p}.bonusVs.{key}", "armor class");
                double v = c.Pos(a.BonusVs[key], $"{p}.bonusVs.{key}");
                if (ac >= 0) bonus[ac] = (float)v;
            }
        }
        double splash = c.NonNeg(a?.Splash ?? 0, p + ".splash");
        int projectile = ProjectileOf(c, a?.Projectile, p + ".projectile", projectiles);
        // A lob always explodes, and its explosion is the attack's splash (docs/02 "Projectiles"): without one it would do nothing.
        if (projectile >= 0 && projectiles![projectile].Kind == ProjectileKind.Lob && splash <= 0)
            c.Error(p + ".splash", $"projectile '{a!.Projectile}' is a lob, which always explodes: the attack needs a splash radius above 0");
        return new AttackDef
        {
            Value = c.Int(a?.Value, p + ".value", 0),
            DamageType = c.Ref(table?.DamageTypeKeys, a?.Type, p + ".type", "damage type"),
            CooldownTicks = c.Ticks(a?.Cooldown, p + ".cooldown", 1),
            WindupTicks = c.Ticks(a?.Windup, p + ".windup", 0),
            Range = (float)c.NonNeg(a?.Range, p + ".range"),
            MinRange = (float)c.NonNeg(a?.MinRange ?? 0, p + ".minRange"),
            Splash = (float)splash,
            FriendlyFire = a?.FriendlyFire ?? false,
            Projectile = a?.Projectile,
            ProjectileTypeId = projectile,
            Targets = AttackTargetsOf(c, a?.Targets, p + ".targets"),
            BonusVs = ImmutableArray.Create(bonus),
            FromStealthBonus = (float)fromStealth,
        };
    }

    /// <summary>
    /// A building's <c>attack</c> (M4-3b): the unit attack object (<see cref="BuildAttack"/>), plus what a building that
    /// shoots needs: a value of at least 1, a range above 0, an aimed projectile (a building fires from its footprint, so
    /// it has no melee blow and lobs nothing), and targets other than <c>buildings</c> (a building shoots only units; absent,
    /// <c>all</c> and <c>units</c> all mean units). Each refusal is one error at its field, naming the building.
    /// </summary>
    private static AttackDef BuildBuildingAttack(Checker c, AttackJson a, string p, string owner, DamageTable? table, ProjectileDef[]? projectiles)
    {
        int errorsBefore = c.Errors.Count;
        AttackDef def = BuildAttack(c, a, p, table, projectiles, unit: null);
        if (a.Value != null && def.Value == 0 && c.Errors.Count == errorsBefore)
            c.Error(p + ".value", $"{owner}: a building's attack needs a value of at least 1");
        if (a.Range != null && def.Range == 0f && c.Errors.Count == errorsBefore)
            c.Error(p + ".range", $"{owner}: a building's attack needs a range above 0 m");
        if (a.Projectile == null)
            c.Error(p + ".projectile", $"{owner}: a building's attack needs an aimed projectile (it fires from its footprint)");
        else if (def.ProjectileTypeId >= 0 && projectiles![def.ProjectileTypeId].Kind != ProjectileKind.Aimed)
            c.Error(p + ".projectile", $"{owner}: projectile '{a.Projectile}' is a lob; a building's attack fires an aimed projectile");
        if (def.Targets == AttackTargets.Buildings)
            c.Error(p + ".targets", $"{owner}: a building's attack shoots units only (targets 'buildings' is not allowed)");
        // M8-3: a building is never stealthed, so a first-shot bonus on its attack could never apply (checked last, so the
        // value and range checks above still see only BuildAttack's own errors).
        if (a.FromStealthBonus != null)
            c.Error(p + ".fromStealthBonus", $"{owner}: a building's attack may not carry fromStealthBonus (a building is never stealthed)");
        return def;
    }

    /// <summary>
    /// <c>attack.projectile</c> (M4-2b): absent is none (-1); otherwise it must name a <c>common/projectiles.json</c> id. When
    /// that file failed to load (<paramref name="projectiles"/> null) nothing is checked: its own error says why.
    /// </summary>
    private static int ProjectileOf(Checker c, string? value, string path, ProjectileDef[]? projectiles)
    {
        if (value == null || projectiles == null) return -1;
        for (int k = 0; k < projectiles.Length; k++)
            if (string.Equals(projectiles[k].Key, value, StringComparison.Ordinal)) return k;
        c.Error(path, $"unknown projectile '{value}' (not in common/projectiles.json)");
        return -1;
    }

    /// <summary>
    /// <c>common/projectiles.json</c> (M4-2b): ids unique (a repeat is an error at its second definition), indexed in ordinal
    /// order; <c>kind</c> one of <see cref="DataLimits.ProjectileKindIds"/>; <c>speed</c> (m/s) positive, stored per tick;
    /// <c>hitTolerance</c> (m) on an aimed kind only, 0 to <see cref="DataLimits.MaxHitTolerance"/>, default
    /// <see cref="DataLimits.DefaultHitTolerance"/>; on a lob it is an error (a lob never tests a hit). <c>speed</c> is at
    /// least <see cref="DataLimits.MinProjectileSpeed"/> (BUG-0182). <c>leadSpeed</c> (m/s, BUG-0183) on an aimed kind only,
    /// not negative, default 0 (no lead), stored per tick; on a lob it is an error (a lob is ground-targeted).
    /// </summary>
    private static ProjectileDef[] BuildProjectiles(Checker c, ProjectileFileJson j)
    {
        List<ProjectileJson?>? list = c.Obj(j.Projectiles, "projectiles");
        var accepted = new List<int>();
        var keys = new List<string>();
        for (int i = 0; list != null && i < list.Count; i++)
        {
            string id = c.Id(list[i]?.Id, $"projectiles[{i}].id");
            if (id.Length == 0) continue;
            if (keys.Contains(id))
            {
                c.Error($"projectiles[{i}].id", $"duplicate projectile id '{id}'");
                continue;
            }
            keys.Add(id);
            accepted.Add(i);
        }
        string[] sorted = keys.ToArray();
        Array.Sort(sorted, StringComparer.Ordinal);
        var defs = new ProjectileDef[sorted.Length];
        foreach (int i in accepted)
        {
            ProjectileJson x = list![i]!;
            string p = $"projectiles[{i}]";
            int id = Array.BinarySearch(sorted, x.Id!, StringComparer.Ordinal);
            string kindKey = c.Text(x.Kind, p + ".kind");
            int kind = DataLimits.ProjectileKindIds.IndexOf(kindKey);
            if (kindKey.Length > 0 && kind < 0)
                c.Error(p + ".kind", $"unknown kind '{kindKey}' (expected one of {string.Join(", ", DataLimits.ProjectileKindIds)})");
            double tolerance = 0, lead = 0;
            if (kind == (int)ProjectileKind.Lob && x.LeadSpeed != null)
                c.Error(p + ".leadSpeed", "a lob is ground-targeted at where its target is: it never leads");
            else if (kind == (int)ProjectileKind.Aimed && x.LeadSpeed != null)
                lead = c.NonNeg(x.LeadSpeed, p + ".leadSpeed");
            if (kind == (int)ProjectileKind.Lob && x.HitTolerance != null)
                c.Error(p + ".hitTolerance", "a lob always explodes at its impact point: it has no hit tolerance");
            else if (kind == (int)ProjectileKind.Aimed)
            {
                tolerance = c.NonNeg(x.HitTolerance ?? DataLimits.DefaultHitTolerance, p + ".hitTolerance");
                if (tolerance > DataLimits.MaxHitTolerance)
                {
                    c.Error(p + ".hitTolerance", $"{tolerance} is above the maximum {DataLimits.MaxHitTolerance} m");
                    tolerance = 0;
                }
            }
            double speed = c.Pos(x.Speed, p + ".speed");
            if (speed > 0 && speed < DataLimits.MinProjectileSpeed)
            {
                c.Error(p + ".speed", $"{speed} is below the minimum {DataLimits.MinProjectileSpeed} m/s");
                speed = 0;
            }
            defs[id] = new ProjectileDef
            {
                Id = id,
                Key = x.Id!,
                Kind = (ProjectileKind)Math.Max(kind, 0),
                SpeedPerTick = (float)(speed / SimConstants.TicksPerSecond),
                HitTolerance = (float)tolerance,
                LeadSpeedPerTick = (float)(lead / SimConstants.TicksPerSecond),
            };
        }
        return defs;
    }

    /// <summary><c>attack.targets</c> (M4-2a): <c>all</c> when absent; anything but the <see cref="DataLimits.AttackTargetIds"/> spellings is an error.</summary>
    private static AttackTargets AttackTargetsOf(Checker c, string? value, string path)
    {
        if (value == null) return AttackTargets.All;
        int k = DataLimits.AttackTargetIds.IndexOf(value);
        if (k >= 0) return (AttackTargets)k;
        c.Error(path, $"unknown targets '{value}' (expected one of {string.Join(", ", DataLimits.AttackTargetIds)})");
        return AttackTargets.All;
    }

    // Dictionary enumeration order is unspecified; sort so errors and results never depend on it.
    private static List<string> SortedKeys(Dictionary<string, double> d)
    {
        var keys = new List<string>(d.Keys);
        keys.Sort(StringComparer.Ordinal);
        return keys;
    }

    /// <summary>Error collector plus the field readers that report a missing or out-of-range value and keep going.</summary>
    private sealed class Checker
    {
        private readonly string _dir;

        public Checker(string dir) => _dir = dir;

        public List<DataError> Errors { get; } = new();
        public string CurrentFile { get; set; } = "";

        public void Error(string path, string message) => Errors.Add(new DataError(CurrentFile, path, message));

        /// <summary>Whether <paramref name="relPath"/> exists under the data directory (an optional file, M4-4a).</summary>
        public bool Exists(string relPath) => File.Exists(Path.Combine(_dir, relPath));

        private static ReadOnlySpan<byte> Utf8Bom => new byte[] { 0xEF, 0xBB, 0xBF };

        public T? Read<T>(string relPath, JsonTypeInfo<T> info) where T : class
        {
            CurrentFile = relPath;
            string full = Path.Combine(_dir, relPath);
            if (!File.Exists(full))
            {
                Error("", "required file is missing");
                return null;
            }
            try
            {
                byte[] bytes = File.ReadAllBytes(full);
                // A UTF-8 byte order mark is allowed (as the stream reader allowed it); the span readers don't skip it.
                ReadOnlySpan<byte> json = bytes.AsSpan();
                if (json.StartsWith(Utf8Bom)) json = json[Utf8Bom.Length..];
                ReportDuplicateKeys(json);
                T? value = JsonSerializer.Deserialize(json, info);
                if (value == null) Error("$", "file holds null instead of an object");
                return value;
            }
            catch (JsonException e)
            {
                string where = e.LineNumber is long line ? $"line {line + 1}, byte {e.BytePositionInLine + 1}" : "unknown position";
                string? expected = ExpectedKind(e.Message);
                // BUG-0113: a well-formed file with a value of the wrong type names what the field wants, not a CLR type.
                Error(e.Path ?? "$", expected != null ? $"wrong type of value at {where}: expected {expected}" : $"malformed JSON at {where}: {e.Message}");
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Error("", $"cannot read file: {e.Message}");
            }
            return null;
        }

        /// <summary>
        /// What a field wants, in an author's words, when <paramref name="message"/> is System.Text.Json's "could not be
        /// converted to" error (a value of the wrong type in a well-formed file); null for any other error (a syntax error).
        /// </summary>
        private static string? ExpectedKind(string message)
        {
            const string Marker = "could not be converted to ";
            int at = message.IndexOf(Marker, StringComparison.Ordinal);
            if (at < 0) return null;
            string type = message[(at + Marker.Length)..];
            int end = type.IndexOf(". Path:", StringComparison.Ordinal);
            if (end >= 0) type = type[..end];
            // The containers first (BUG-0242): their names carry their element types ("Dictionary`2[System.String,System.Double]"),
            // which the scalar tests below would match. A wrong value inside one names the element's own type.
            if (type.Contains("Dictionary`2", StringComparison.Ordinal)) return "an object";
            if (type.Contains("List`1", StringComparison.Ordinal) || type.EndsWith("[]", StringComparison.Ordinal)) return "a list";
            if (type.Contains("System.Int32", StringComparison.Ordinal) || type.Contains("System.Int64", StringComparison.Ordinal)) return "a whole number";
            if (type.Contains("System.Double", StringComparison.Ordinal) || type.Contains("System.Single", StringComparison.Ordinal)) return "a number";
            if (type.Contains("System.Boolean", StringComparison.Ordinal)) return "true or false";
            if (type == "System.String") return "a string";
            return "an object";
        }

        /// <summary>
        /// BUG-0008: System.Text.Json keeps the last of two equal keys in one object without a word, so a copy-paste
        /// leftover silently wins. One <see cref="Utf8JsonReader"/> pass over the file (linear in its size, load time only)
        /// reports each repeated key once, at its path. A file that isn't well-formed JSON reports nothing here: the
        /// deserializer reports it, once.
        /// </summary>
        private void ReportDuplicateKeys(ReadOnlySpan<byte> json)
        {
            var found = new List<(string Path, string Key)>();
            var frames = new List<KeyFrame>();
            try
            {
                var reader = new Utf8JsonReader(json);
                while (reader.Read())
                {
                    switch (reader.TokenType)
                    {
                        case JsonTokenType.StartObject:
                        case JsonTokenType.StartArray:
                            NextValue(frames);
                            frames.Add(new KeyFrame(reader.TokenType == JsonTokenType.StartObject));
                            break;
                        case JsonTokenType.EndObject:
                        case JsonTokenType.EndArray:
                            frames.RemoveAt(frames.Count - 1);
                            break;
                        case JsonTokenType.PropertyName:
                            KeyFrame top = frames[^1];
                            top.Property = reader.GetString()!;
                            if (!top.Names!.Add(top.Property)) found.Add((KeyPath(frames), top.Property));
                            break;
                        default:
                            NextValue(frames);
                            break;
                    }
                }
            }
            catch (Exception e) when (e is JsonException or InvalidOperationException) // malformed, or text that isn't UTF-8
            {
                return;
            }
            foreach ((string path, string key) in found)
                Error(path, $"duplicate key '{key}' (JSON would keep only the last one silently)");
        }

        /// <summary>A value starts inside the innermost container: an array moves to its next index.</summary>
        private static void NextValue(List<KeyFrame> frames)
        {
            if (frames.Count > 0 && frames[^1].Names == null) frames[^1].Index++;
        }

        /// <summary>The field path of the current property, in the loader's style (<c>units[2].attack.bonusVs.heavy</c>).</summary>
        private static string KeyPath(List<KeyFrame> frames)
        {
            var sb = new System.Text.StringBuilder();
            foreach (KeyFrame f in frames)
            {
                if (f.Names == null) sb.Append('[').Append(f.Index).Append(']');
                else
                {
                    if (sb.Length > 0) sb.Append('.');
                    sb.Append(f.Property);
                }
            }
            return sb.ToString();
        }

        /// <summary>One open JSON object (the keys seen so far, the current one) or array (the current index).</summary>
        private sealed class KeyFrame
        {
            public KeyFrame(bool isObject)
            {
                if (isObject) Names = new HashSet<string>(StringComparer.Ordinal); // load-time only
            }

            public HashSet<string>? Names { get; }
            public string Property { get; set; } = "";
            public int Index { get; set; } = -1;
        }

        public T? Obj<T>(T? value, string path) where T : class
        {
            if (value == null) Error(path, "missing required field");
            return value;
        }

        public string Text(string? value, string path)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                Error(path, "missing required text");
                return "";
            }
            return value;
        }

        /// <summary>A required snake_case id; returns "" (after reporting) when absent or malformed.</summary>
        public string Id(string? value, string path)
        {
            string s = Text(value, path);
            for (int i = 0; i < s.Length; i++)
            {
                char ch = s[i];
                bool ok = (ch >= 'a' && ch <= 'z') || (i > 0 && ((ch >= '0' && ch <= '9') || ch == '_'));
                if (!ok)
                {
                    Error(path, $"id '{s}' is not snake_case");
                    return "";
                }
            }
            return s;
        }

        /// <summary>True for a non-blank snake_case id (what <see cref="Id"/> accepts), reporting nothing.</summary>
        public static bool IsId(string? s)
        {
            if (string.IsNullOrWhiteSpace(s)) return false;
            for (int i = 0; i < s.Length; i++)
            {
                char ch = s[i];
                if (!((ch >= 'a' && ch <= 'z') || (i > 0 && ((ch >= '0' && ch <= '9') || ch == '_')))) return false;
            }
            return true;
        }

        /// <summary>An optional list of ids (absent means empty); every entry must pass <see cref="Id"/> (BUG-0009).</summary>
        public ImmutableArray<string> Ids(List<string?>? values, string path)
        {
            if (values == null) return ImmutableArray<string>.Empty;
            var ids = ImmutableArray.CreateBuilder<string>(values.Count);
            for (int i = 0; i < values.Count; i++)
            {
                string id = Id(values[i], $"{path}[{i}]");
                if (id.Length > 0) ids.Add(id);
            }
            return ids.ToImmutable();
        }

        // The numeric readers return 0 for a rejected value, so a caller's follow-up checks
        // (radius range, half-pop, tick rounding) never report the same field twice, and an
        // out-of-range double never narrows to float Infinity or a wrapped int (BUG-0007).

        public int Int(int? value, string path, int min)
        {
            if (value == null) Error(path, "missing required field");
            else if (value < min) Error(path, $"{value} is below the minimum {min}");
            else if (value > DataLimits.MaxInteger) Error(path, $"{value} is above the maximum {DataLimits.MaxInteger}");
            else return value.Value;
            return 0;
        }

        /// <summary>A footprint side in cells, 1 to <see cref="DataLimits.MaxFootprint"/>.</summary>
        public int Side(int? value, string path)
        {
            if (value == null) Error(path, "missing required field");
            else if (value < 1 || value > DataLimits.MaxFootprint) Error(path, $"{value} is outside 1-{DataLimits.MaxFootprint} cells");
            else return value.Value;
            return 0;
        }

        public double Pos(double? value, string path)
        {
            if (value == null) Error(path, "missing required field");
            else if (!(value > 0)) Error(path, $"{value} must be positive");
            else if (!(value <= DataLimits.MaxDecimal)) Error(path, $"{value} is above the maximum {DataLimits.MaxDecimal}");
            else return value.Value;
            return 0;
        }

        /// <summary>
        /// A sight radius in meters (M4-3a): required, above 0 and at most <see cref="DataLimits.MaxSight"/>. The message
        /// names <paramref name="owner"/> (the unit or building id, or <c>rules</c>) as well as the path's field.
        /// </summary>
        public double Sight(double? value, string path, string owner, string what = "sight")
        {
            if (value == null) Error(path, $"{owner}: missing required field");
            else if (!(value > 0)) Error(path, $"{owner}: {what} {value} must be positive");
            else if (!(value <= DataLimits.MaxSight)) Error(path, $"{owner}: {what} {value} m is above the maximum {DataLimits.MaxSight} m");
            else return value.Value;
            return 0;
        }

        public double NonNeg(double? value, string path)
        {
            if (value == null) Error(path, "missing required field");
            else if (!(value >= 0)) Error(path, $"{value} must not be negative");
            else if (!(value <= DataLimits.MaxDecimal)) Error(path, $"{value} is above the maximum {DataLimits.MaxDecimal}");
            else return value.Value;
            return 0;
        }

        public int Ticks(double? seconds, string path, int minTicks)
        {
            int errorsBefore = Errors.Count;
            double s = minTicks > 0 ? Pos(seconds, path) : NonNeg(seconds, path);
            if (Errors.Count > errorsBefore) return 0;
            if (s > DataLimits.MaxSeconds)
            {
                Error(path, $"{s} s is above the maximum {DataLimits.MaxSeconds} s");
                return 0;
            }
            int ticks = SecondsToTicks(s);
            if (ticks < minTicks) Error(path, $"{s} s rounds to {ticks} ticks");
            return ticks;
        }

        /// <summary>Index of <paramref name="value"/> in a sorted key array; -1 (after reporting) if unknown.</summary>
        public int Ref(ImmutableArray<string>? keys, string? value, string path, string what)
        {
            if (value == null)
            {
                Error(path, "missing required field");
                return -1;
            }
            if (keys == null) return -1; // its table failed to load; that error is already reported
            int i = ImmutableArray.BinarySearch(keys.Value, value, StringComparer.Ordinal);
            if (i < 0) Error(path, $"unknown {what} '{value}' (not in common/damage_table.json)");
            return i;
        }

        public uint Color(string? hex, string path)
        {
            string s = Text(hex, path);
            if (s.Length == 0) return 0;
            if (s.Length == 7 && s[0] == '#' &&
                uint.TryParse(s.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out uint rgb))
                return rgb;
            Error(path, $"'{s}' is not a #RRGGBB color");
            return 0;
        }

        /// <summary>Sorted, de-duplicated ids of a list of named entries, with display names in the same order.</summary>
        public string[] Keys<T>(List<T?>? items, string path, Func<T?, string?> id, out string[] names, Func<T?, string?> name)
            where T : class
        {
            var pairs = new SortedDictionary<string, string>(StringComparer.Ordinal); // load-time only
            for (int i = 0; items != null && i < items.Count; i++)
            {
                string key = Id(id(items[i]), $"{path}[{i}].id");
                string display = Text(name(items[i]), $"{path}[{i}].displayName");
                if (key.Length == 0) continue;
                if (!pairs.TryAdd(key, display)) Error($"{path}[{i}].id", $"duplicate id '{key}'");
            }
            var keys = new string[pairs.Count];
            names = new string[pairs.Count];
            pairs.Keys.CopyTo(keys, 0);
            pairs.Values.CopyTo(names, 0);
            return keys;
        }
    }
}
