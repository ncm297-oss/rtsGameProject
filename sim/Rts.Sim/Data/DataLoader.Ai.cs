using System;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace Rts.Sim.Data;

public static partial class DataLoader
{
    /// <summary>
    /// M5-1: reads every faction's <c>factions/&lt;id&gt;/ai.json</c> (required) into an <see cref="AiDef"/> per faction, in
    /// faction id order. Every difficulty of <see cref="DataLimits.AiDifficultyIds"/> must be there; build-order steps and
    /// compositions name ids of the faction's own (or, for a tech, a common one). <paramref name="refs"/> false skips the id
    /// checks (a units, buildings or techs file is already broken, and reported once). Every other error at once.
    /// </summary>
    private static AiDef[] BuildAi(Checker c, string[] folders, bool refs, KeyIndex unitKeys, UnitDef[] units, BuildingDef[] buildings, TechDef[] techs)
    {
        var buildingKeys = new string[buildings.Length];
        for (int b = 0; b < buildings.Length; b++) buildingKeys[b] = buildings[b].Key;
        var techKeys = new string[techs.Length];
        for (int t = 0; t < techs.Length; t++) techKeys[t] = techs[t].Key;
        var ids = new AiIds(unitKeys, units, new KeyIndex(buildingKeys), buildings, new KeyIndex(techKeys), techs, folders);

        var result = new AiDef[folders.Length];
        for (int f = 0; f < folders.Length; f++)
        {
            AiFileJson? json = c.Read($"factions/{folders[f]}/ai.json", DataJsonContext.Default.AiFileJson);
            if (json == null) continue;
            result[f] = BuildAiDef(c, json, f, refs ? ids : null);
        }
        return result;
    }

    /// <summary>The id tables a faction's <c>ai.json</c> resolves against (load time only).</summary>
    private sealed record AiIds(KeyIndex UnitKeys, UnitDef[] Units, KeyIndex BuildingKeys, BuildingDef[] Buildings, KeyIndex TechKeys,
        TechDef[] Techs, string[] Folders);

    private static AiDef BuildAiDef(Checker c, AiFileJson j, int faction, AiIds? ids)
    {
        var difficulties = ImmutableArray.CreateBuilder<AiDifficultyDef>(DataLimits.AiDifficultyIds.Length);
        AiDifficultiesJson? d = c.Obj(j.Difficulties, "difficulties");
        for (int k = 0; k < DataLimits.AiDifficultyIds.Length; k++)
        {
            AiDifficultyJson? one = d == null ? null : (AiDifficulty)k switch
            {
                AiDifficulty.Easy => d.Easy,
                AiDifficulty.Normal => d.Normal,
                _ => d.Hard,
            };
            string p = "difficulties." + DataLimits.AiDifficultyIds[k];
            if (d != null) c.Obj(one, p);
            difficulties.Add(one == null ? default : BuildAiDifficulty(c, one, p));
        }

        // M5-8a: the old top-level fields, one error each, so a stale file can't half-load.
        if (j.BuildOrder != null) c.Error("buildOrder", MovedIntoOpenings);
        if (j.Compositions != null) c.Error("compositions", MovedIntoOpenings);
        if (j.Attack != null) c.Error("attack", MovedIntoOpenings);

        AiRetreatJson? retreat = c.Obj(j.Retreat, "retreat");
        return new AiDef
        {
            Faction = faction,
            Difficulties = difficulties.MoveToImmutable(),
            Openings = BuildAiOpenings(c, j.Openings, faction, ids),
            RetreatHpFraction = retreat == null ? 0f : (float)Fraction(c, retreat.HpFraction, "retreat.hpFraction"),
            RetreatLossFraction = retreat == null ? 0f : (float)Fraction(c, retreat.LossFraction, "retreat.lossFraction"),
        };
    }

    private const string MovedIntoOpenings = "moved into openings[] (M5-8a): each opening holds its own buildOrder, compositions and attack";

    /// <summary>
    /// M5-8a: <c>openings</c>, 1 to <see cref="DataLimits.MaxAiOpenings"/> entries in file order: a snake_case <c>id</c> unique
    /// in the file, a <c>displayName</c> (1 to <see cref="DataLimits.MaxAiOpeningNameLength"/> characters), an optional
    /// <c>description</c> (at most <see cref="DataLimits.MaxAiOpeningDescriptionLength"/>), and a build order, compositions and
    /// attack thresholds under the M5-1 rules, reported at <c>openings[i]...</c>. M7-9: an optional per-difficulty
    /// <c>buildOrders</c> (<see cref="BuildAiBuildOrders"/>).
    /// </summary>
    private static ImmutableArray<AiOpening> BuildAiOpenings(Checker c, List<AiOpeningJson?>? list, int faction, AiIds? ids)
    {
        if (c.Obj(list, "openings") == null) return ImmutableArray<AiOpening>.Empty;
        if (list!.Count == 0)
        {
            c.Error("openings", "no openings (at least one)");
            return ImmutableArray<AiOpening>.Empty;
        }
        if (list.Count > DataLimits.MaxAiOpenings)
        {
            // One error, not one per opening: a runaway file is reported once.
            c.Error("openings", $"{list.Count} openings is above the maximum {DataLimits.MaxAiOpenings}");
            return ImmutableArray<AiOpening>.Empty;
        }
        var result = ImmutableArray.CreateBuilder<AiOpening>(list.Count);
        var seen = new string[list.Count]; // load-time only; at most 8, a linear scan
        for (int i = 0; i < list.Count; i++)
        {
            string p = $"openings[{i}]";
            AiOpeningJson? o = c.Obj(list[i], p);
            if (o == null) continue;
            string id = c.Id(o.Id, p + ".id");
            seen[i] = id;
            for (int k = 0; k < i && id.Length > 0; k++)
                if (seen[k] == id)
                {
                    c.Error(p + ".id", $"duplicate id '{id}' (also openings[{k}])");
                    break;
                }
            string name = c.Text(o.DisplayName, p + ".displayName");
            if (name.Length > DataLimits.MaxAiOpeningNameLength)
                c.Error(p + ".displayName", $"{name.Length} characters is above the maximum {DataLimits.MaxAiOpeningNameLength}");
            string description = o.Description ?? "";
            if (description.Length > DataLimits.MaxAiOpeningDescriptionLength)
                c.Error(p + ".description", $"{description.Length} characters is above the maximum {DataLimits.MaxAiOpeningDescriptionLength}");
            AiAttackJson? attack = c.Obj(o.Attack, p + ".attack");
            result.Add(new AiOpening
            {
                Id = id,
                DisplayName = name,
                Description = description,
                BuildOrder = BuildAiSteps(c, o.BuildOrder, faction, ids, p + ".buildOrder", id),
                BuildOrders = BuildAiBuildOrders(c, o, faction, ids, p + ".buildOrders", id), // M7-9
                Compositions = BuildAiCompositions(c, o.Compositions, faction, ids, p + ".compositions"),
                AttackMinHalfPop = attack == null ? 0 : HalfPopField(c, attack.MinArmyPop, p + ".attack.minArmyPop"),
                AttackMinCost = attack == null ? 0 : c.Int(attack.MinArmyCost, p + ".attack.minArmyCost", 0),
                ReserveArmyShare = attack == null ? null : OptionalFraction(c, attack.ReserveArmyShare, p + ".attack.reserveArmyShare"), // M7-6
            });
        }
        return result.ToImmutable();
    }

    /// <summary>
    /// M7-9 (Request 59, docs/03 "Implementation (M7-9)"): an opening's optional <c>buildOrders</c> at <paramref name="path"/>,
    /// one entry per difficulty id that has its own build order, each under <see cref="BuildAiSteps"/>' rules at
    /// <c>buildOrders.&lt;difficulty&gt;</c> (an empty list for a difficulty without one). Left out: empty (every difficulty
    /// plays <c>buildOrder</c>). The field
    /// <c>null</c> or <c>{}</c>, an entry <c>null</c> or <c>[]</c>, and an entry for every difficulty (then <c>buildOrder</c>
    /// could never be played) are one error each; a <c>null</c> / <c>[]</c> entry does not count as an entry (BUG-1770). The
    /// keys are read in difficulty order, never in the file's.
    /// </summary>
    private static ImmutableArray<ImmutableArray<AiStep>> BuildAiBuildOrders(Checker c, AiOpeningJson o, int faction, AiIds? ids, string path, string opening)
    {
        var none = ImmutableArray<ImmutableArray<AiStep>>.Empty;
        if (!o.HasBuildOrders) return none;
        AiBuildOrdersJson? j = o.BuildOrders;
        if (j == null)
        {
            c.Error(path, "null is not a set of build orders (leave the field out for every difficulty to play buildOrder)");
            return none;
        }
        int n = DataLimits.AiDifficultyIds.Length;
        var lists = new ImmutableArray<AiStep>[n]; // load time only; an empty entry is "no entry"
        // M8-4 (BUG-1770): keys written and entries that hold steps are counted apart, so a null / [] entry is its own error
        // only: "no entries" is a field with no key, and ruling (a) counts only entries that hold steps.
        int keys = 0, entries = 0;
        for (int k = 0; k < n; k++)
        {
            (bool has, List<AiStepJson?>? list) = (AiDifficulty)k switch
            {
                AiDifficulty.Easy => (j.HasEasy, j.Easy),
                AiDifficulty.Normal => (j.HasNormal, j.Normal),
                _ => (j.HasHard, j.Hard),
            };
            if (!has) continue;
            keys++;
            string id = DataLimits.AiDifficultyIds[k];
            string p = path + "." + id;
            if (list == null)
                c.Error(p, $"null is not a build order (leave the key out for a {id} seat to play buildOrder)");
            else if (list.Count == 0)
                c.Error(p, $"the build order has no steps (at least one; leave the key out for a {id} seat to play buildOrder)");
            else
            {
                entries++;
                lists[k] = BuildAiSteps(c, list, faction, ids, p, opening);
            }
        }
        if (keys == 0)
            c.Error(path, "no entries (at least one difficulty; leave the field out for every difficulty to play buildOrder)");
        else if (entries == n)
            c.Error(path, "an entry for every difficulty: buildOrder could never be played (write one of them as buildOrder)");
        for (int k = 0; k < n; k++)
            if (lists[k].IsDefault) lists[k] = ImmutableArray<AiStep>.Empty;
        return ImmutableArray.Create(lists);
    }

    private static AiDifficultyDef BuildAiDifficulty(Checker c, AiDifficultyJson j, string p)
    {
        double wave = c.Pos(j.WaveSizeMultiplier, p + ".waveSizeMultiplier");
        if (wave > DataLimits.MaxAiWaveSizeMultiplier)
        {
            c.Error(p + ".waveSizeMultiplier", $"{wave} is above the maximum {DataLimits.MaxAiWaveSizeMultiplier}");
            wave = 0;
        }
        return new AiDifficultyDef
        {
            ThinkTicks = c.Ticks(j.ThinkInterval, p + ".thinkInterval", 1),
            BuildOrderSlackTicks = c.Ticks(j.BuildOrderSlack, p + ".buildOrderSlack", 0),
            WaveSizeMultiplier = (float)wave,
            GatherBonus = (float)Fraction(c, j.GatherBonus, p + ".gatherBonus"),
            FocusFire = Flag(c, j.FocusFire, p + ".focusFire"),
            PullBackWounded = Flag(c, j.PullBackWounded, p + ".pullBackWounded"),
            UseAbilities = Flag(c, j.UseAbilities, p + ".useAbilities"),
            ExpandAfterTicks = c.Ticks(j.ExpandAfter, p + ".expandAfter", 0),
            CounterStrength = (float)Fraction(c, j.CounterStrength, p + ".counterStrength"), // M5-9a
        };
    }

    /// <summary>
    /// A build order at <paramref name="path"/> (M5-8a: <c>openings[i].buildOrder</c>) of opening <paramref name="opening"/>.
    /// M7-8 (Request 55): a step's optional <c>throughReserve</c> (a train step's only) and <c>noReserve</c> (a build, research
    /// or expand step's only); either on another action, at any value, is one error at its own path naming the opening and
    /// the step. Absent (or JSON <c>null</c>) and <c>false</c> load the same step.
    /// </summary>
    private static ImmutableArray<AiStep> BuildAiSteps(Checker c, List<AiStepJson?>? list, int faction, AiIds? ids, string path, string opening)
    {
        if (c.Obj(list, path) == null) return ImmutableArray<AiStep>.Empty;
        if (list!.Count == 0)
        {
            c.Error(path, "the build order has no steps (at least one)");
            return ImmutableArray<AiStep>.Empty;
        }
        if (list.Count > DataLimits.MaxAiBuildOrderSteps)
        {
            // One error, not one per step past the limit: a runaway file is reported once.
            c.Error(path, $"{list.Count} steps is above the maximum {DataLimits.MaxAiBuildOrderSteps}");
            return ImmutableArray<AiStep>.Empty;
        }
        var steps = ImmutableArray.CreateBuilder<AiStep>(list.Count);
        var first = new Dictionary<(AiStepTrigger, int, AiStepAction, string), int>(); // load-time only
        for (int i = 0; i < list.Count; i++)
        {
            string p = $"{path}[{i}]";
            AiStepJson? s = c.Obj(list[i], p);
            if (s == null) continue;
            int errors = c.Errors.Count;
            (AiStepTrigger trigger, int at) = AiAt(c, s.At, p + ".at");
            AiStepAction action = AiAction(c, s.Do, p + ".do", out bool actionOk);
            int target = -1;
            string key = "";
            int count = 1;
            if (actionOk)
            {
                if (action == AiStepAction.Expand)
                {
                    if (s.Id != null) c.Error(p + ".id", "an expand step names no id");
                }
                else
                {
                    key = c.Id(s.Id, p + ".id");
                    if (key.Length > 0 && ids != null) target = AiTarget(c, ids, action, key, faction, p + ".id");
                }
                if (action == AiStepAction.Research)
                {
                    if (s.Count != null) c.Error(p + ".count", "a research step takes no count (a tech is researched once)");
                }
                else if (s.Count != null)
                {
                    if (s.Count < 1 || s.Count > DataLimits.MaxAiStepCount)
                        c.Error(p + ".count", $"{s.Count} is outside 1-{DataLimits.MaxAiStepCount}");
                    else count = s.Count.Value;
                }
                // M7-8 (Request 55): each switch belongs to its actions alone.
                string what = DataLimits.AiStepActionIds[(int)action];
                string step = action == AiStepAction.Expand ? $"opening '{opening}' step {i} (expand)" : $"opening '{opening}' step {i} ({what} {s.Id})";
                if (s.ThroughReserve != null && action != AiStepAction.Train)
                    c.Error(p + ".throughReserve", $"{step}: throughReserve is for a train step only (a {what} step is paid from the whole bank already)");
                if (s.NoReserve != null && action == AiStepAction.Train)
                    c.Error(p + ".noReserve", $"{step}: noReserve is for a build, research or expand step only (a train step is never the reserved step)");
            }
            if (c.Errors.Count != errors) continue;
            if (first.TryGetValue((trigger, at, action, key), out int earlier))
            {
                c.Error(p, $"the same step as {path}[{earlier}] (same at, do and id): merge them into one count");
                continue;
            }
            first.Add((trigger, at, action, key), i);
            steps.Add(new AiStep
            {
                Trigger = trigger, At = at, Action = action, Target = target, TargetKey = key, Count = count,
                ThroughReserve = s.ThroughReserve == true, NoReserve = s.NoReserve == true, // M7-8
            });
        }
        return steps.ToImmutable();
    }

    /// <summary>A step's <c>at</c>: exactly one of <c>time</c> (s, to ticks), <c>workers</c> (a count) or <c>pop</c> (to half-pop).</summary>
    private static (AiStepTrigger Trigger, int At) AiAt(Checker c, AiAtJson? at, string p)
    {
        if (c.Obj(at, p) == null) return (AiStepTrigger.Time, 0);
        int set = (at!.Time != null ? 1 : 0) + (at.Workers != null ? 1 : 0) + (at.Pop != null ? 1 : 0);
        if (set != 1)
        {
            c.Error(p, $"set exactly one of {string.Join(", ", DataLimits.AiStepTriggerIds)} ({set} set)");
            return (AiStepTrigger.Time, 0);
        }
        if (at.Time != null) return (AiStepTrigger.Time, c.Ticks(at.Time, p + ".time", 0));
        if (at.Workers != null) return (AiStepTrigger.Workers, c.Int(at.Workers, p + ".workers", 0));
        return (AiStepTrigger.Pop, HalfPopField(c, at.Pop, p + ".pop"));
    }

    private static AiStepAction AiAction(Checker c, string? value, string p, out bool ok)
    {
        ok = false;
        string s = c.Text(value, p);
        if (s.Length == 0) return AiStepAction.Build;
        int k = DataLimits.AiStepActionIds.IndexOf(s);
        if (k < 0)
        {
            c.Error(p, $"unknown action '{s}' (expected one of {string.Join(", ", DataLimits.AiStepActionIds)})");
            return AiStepAction.Build;
        }
        ok = true;
        return (AiStepAction)k;
    }

    /// <summary>The type id a step's <c>id</c> names for <paramref name="action"/>: a building or unit of the faction, or a common or own tech; -1 after one error.</summary>
    private static int AiTarget(Checker c, AiIds ids, AiStepAction action, string key, int faction, string p)
    {
        string own = ids.Folders[faction];
        switch (action)
        {
            case AiStepAction.Build:
            {
                int b = ids.BuildingKeys.IdOf(key);
                if (b < 0) c.Error(p, $"unknown building '{key}' (not in any buildings.json)");
                else if (ids.Buildings[b].Faction != faction)
                    c.Error(p, $"building '{key}' belongs to faction '{ids.Folders[ids.Buildings[b].Faction]}', not '{own}'");
                else return b;
                return -1;
            }
            case AiStepAction.Train:
                return AiUnit(c, ids, key, faction, p);
            default:
            {
                int t = ids.TechKeys.IdOf(key);
                if (t < 0) c.Error(p, $"unknown tech '{key}' (not in any techs.json)");
                else if (ids.Techs[t].Faction >= 0 && ids.Techs[t].Faction != faction)
                    c.Error(p, $"tech '{key}' belongs to faction '{ids.Folders[ids.Techs[t].Faction]}', not '{own}'");
                else return t;
                return -1;
            }
        }
    }

    private static int AiUnit(Checker c, AiIds ids, string key, int faction, string p)
    {
        int u = ids.UnitKeys.IdOf(key);
        if (u < 0) c.Error(p, $"unknown unit '{key}' (not in any units.json)");
        else if (ids.Units[u].Faction != faction)
            c.Error(p, $"unit '{key}' belongs to faction '{ids.Folders[ids.Units[u].Faction]}', not '{ids.Folders[faction]}'");
        // M8-6 (Request 56 G6): a summoned unit is never trained, so neither a train step nor an army mix may name it.
        else if (ids.Units[u].IsSummonedSlot)
            c.Error(p, $"unit '{key}' is a '{DataLimits.SummonedSlotId}' unit: it is never trained (only a spawn effect makes it)");
        else return u;
        return -1;
    }

    /// <summary>One composition per age (Age I, then one per <see cref="DataLimits.AgeTechIds"/> entry), each a non-empty map of own unit ids to weights above 0.</summary>
    private static ImmutableArray<AiComposition> BuildAiCompositions(Checker c, List<AiCompositionJson?>? list, int faction, AiIds? ids, string path)
    {
        int ages = 1 + DataLimits.AgeTechIds.Length;
        var byAge = new AiComposition?[ages];
        bool badAge = false; // an entry's age already reported: a missing age then is that same mistake, not a second one
        if (c.Obj(list, path) == null) return ImmutableArray<AiComposition>.Empty;
        for (int i = 0; i < list!.Count; i++)
        {
            string p = $"{path}[{i}]";
            AiCompositionJson? e = c.Obj(list[i], p);
            if (e == null) continue;
            int age = c.Int(e.Age, p + ".age", 1);
            if (e.Age != null && age > ages)
            {
                c.Error(p + ".age", $"{age} is above the last age, {ages}");
                age = 0;
            }
            badAge |= age < 1;
            Dictionary<string, double>? map = c.Obj(e.Units, p + ".units");
            if (map != null && map.Count == 0) c.Error(p + ".units", "no units (at least one)");
            var unitIds = new List<int>(map?.Count ?? 0);
            var weights = new List<float>(map?.Count ?? 0);
            foreach (string key in map == null ? new List<string>() : SortedKeys(map))
            {
                string kp = $"{p}.units.{key}";
                double w = c.Pos(map![key], kp);
                if (!Checker.IsId(key))
                {
                    c.Error(kp, $"id '{key}' is not snake_case");
                    continue;
                }
                // BUG-0541 item 1 / BUG-0573 item 2: a weight the float can't hold (1e-50) would divide by 0 in the production manager.
                if (w > 0 && (float)w == 0f)
                {
                    c.Error(kp, $"weight {w} rounds to 0");
                    continue;
                }
                int u = ids == null ? -1 : AiUnit(c, ids, key, faction, kp);
                if (u < 0 || w <= 0) continue;
                unitIds.Add(u);
                weights.Add((float)w);
            }
            if (age < 1) continue;
            if (byAge[age - 1] != null)
            {
                c.Error(p + ".age", $"a second composition for Age {age} (one per age)");
                badAge = true;
                continue;
            }
            // SortedKeys gives ordinal key order, which is unit id order: the ids come out ascending.
            byAge[age - 1] = new AiComposition { Age = age, Units = ImmutableArray.CreateRange(unitIds), Weights = ImmutableArray.CreateRange(weights) };
        }
        var result = ImmutableArray.CreateBuilder<AiComposition>(ages);
        for (int a = 0; a < ages; a++)
        {
            if (byAge[a] == null && !badAge) c.Error(path, $"no composition for Age {a + 1} (one per age, 1-{ages})");
            result.Add(byAge[a] ?? new AiComposition { Age = a + 1, Units = ImmutableArray<int>.Empty, Weights = ImmutableArray<float>.Empty });
        }
        return result.MoveToImmutable();
    }

    /// <summary>True when no error so far is in a file whose path ends with one of <paramref name="suffixes"/>.</summary>
    private static bool NoErrorIn(Checker c, params string[] suffixes)
    {
        foreach (DataError e in c.Errors)
            foreach (string suffix in suffixes)
                if (e.File.EndsWith(suffix, StringComparison.Ordinal)) return false;
        return true;
    }

    /// <summary>
    /// M5-2: <c>rules.json</c> <c>ai</c> (required): <c>goldShare</c> a fraction 0-1; <c>houseWhenPopWithin</c> pop, 0 or more, a
    /// multiple of 0.5, at most the pop cap; <c>placementSearchRadius</c> and <c>expandHallReach</c> m, above 0, at most
    /// <see cref="DataLimits.MaxAiSearchRadius"/>; <c>buildingSpacing</c> m, 0 to <see cref="DataLimits.MaxAiSpacing"/>. Meters go
    /// to whole cells, rounded up. M5-3: <c>scoutAfter</c> and <c>waveCooldown</c> s (0-3,600, to ticks); <c>scoutRadius</c> and
    /// <c>rallyDistance</c> m (1-64), <c>scoutReach</c> and <c>rallyReach</c> m (1-16), <c>scoutGrid</c> m (16-256, BUG-0593), kept in meters. M5-4b: <c>defendRadius</c> m (8-256), <c>defendFor</c> s (0-600, to
    /// ticks), <c>workerFleeRadius</c> m (1-64). M5-4c: <c>castMinTargets</c> a whole number 1-50. M5-4f: <c>defendRatio</c> 0.5-10,
    /// <c>defendMinValue</c> gold + wood 0-5,000, <c>recallHallHp</c> a fraction 0-1. M5-4g: <c>reserveShift</c> and <c>reserveArmyShare</c> fractions 0-1. M6-S5: <c>gatherReach</c> m (1-<see cref="DataLimits.MaxAiGatherReach"/>, BUG-1045). M6-SH1: <c>scoutReplacements</c> a whole number 0-8 (BUG-1052), <c>spendDownQueue</c> a whole number 1-5 (BUG-1051). M5-4d: <c>huntMemory</c> s (0-3,600, to ticks). M5-4c slice 2: <c>focusReach</c> m (1-64). M5-9a: <c>counterMemory</c> s (above 0, to ticks), <c>counters</c> (see <see cref="CounterMasks"/>); round 2 (BUG-1153): <c>starvedWaveAfter</c> s (0-600, to ticks; 0 turns the starved wave off), <c>starvedMinArmy</c> a whole number 1-50. M5-9b (BUG-1068 (a)): <c>farExpandReach</c> m (0-512, kept in meters; 0 turns the far expansion off). M6-S14 (BUG-1660): <c>minWorkers</c> a whole number 1-<see cref="DataLimits.MaxAiMinWorkers"/>. A refused <c>popCap</c> is reported once: the cap rule is skipped then.
    /// </summary>
    private static AiRulesDef BuildAiRules(Checker c, AiRulesJson? j, RulesDef? rules)
    {
        j = c.Obj(j, "ai");
        if (j == null) return new AiRulesDef();
        double within = c.NonNeg(j.HouseWhenPopWithin, "ai.houseWhenPopWithin");
        int halfPop = 0;
        if (within * 2 != Math.Floor(within * 2)) c.Error("ai.houseWhenPopWithin", $"{within} is not a multiple of 0.5");
        else if (rules != null && rules.HalfPopCap > 0 && within * 2 > rules.HalfPopCap) c.Error("ai.houseWhenPopWithin", $"{within} is above the population cap {rules.HalfPopCap / 2}");
        else halfPop = (int)(within * 2);
        return new AiRulesDef
        {
            GoldShare = (float)Fraction(c, j.GoldShare, "ai.goldShare"),
            HouseHalfPopMargin = halfPop,
            PlacementSearchCells = Cells(Distance(c, j.PlacementSearchRadius, "ai.placementSearchRadius", DataLimits.MaxAiSearchRadius, positive: true)),
            SpacingCells = Cells(Distance(c, j.BuildingSpacing, "ai.buildingSpacing", DataLimits.MaxAiSpacing, positive: false)),
            ExpandReachCells = Cells(Distance(c, j.ExpandHallReach, "ai.expandHallReach", DataLimits.MaxAiSearchRadius, positive: true)),
            ScoutAfterTicks = c.Ticks(j.ScoutAfter, "ai.scoutAfter", 0),
            ScoutRadius = Meters(c, j.ScoutRadius, "ai.scoutRadius", DataLimits.MaxAiSearchRadius),
            ScoutReach = Meters(c, j.ScoutReach, "ai.scoutReach", DataLimits.MaxAiReach),
            ScoutGrid = Meters(c, j.ScoutGrid, "ai.scoutGrid", DataLimits.MaxAiScoutGrid, DataLimits.MinAiScoutGrid),
            RallyDistance = Meters(c, j.RallyDistance, "ai.rallyDistance", DataLimits.MaxAiSearchRadius),
            RallyReach = Meters(c, j.RallyReach, "ai.rallyReach", DataLimits.MaxAiReach),
            WaveCooldownTicks = c.Ticks(j.WaveCooldown, "ai.waveCooldown", 0),
            DefendRadius = Meters(c, j.DefendRadius, "ai.defendRadius", DataLimits.MaxAiDefendRadius, DataLimits.MinAiDefendRadius),
            DefendForTicks = TicksUpTo(c, j.DefendFor, "ai.defendFor", DataLimits.MaxAiDefendSeconds),
            WorkerFleeRadius = Meters(c, j.WorkerFleeRadius, "ai.workerFleeRadius", DataLimits.MaxAiSearchRadius),
            CastMinTargets = WholeNumber(c, j.CastMinTargets, "ai.castMinTargets", 1, DataLimits.MaxAiCastMinTargets),
            DefendRatio = (float)InRange(c, j.DefendRatio, "ai.defendRatio", DataLimits.MinAiDefendRatio, DataLimits.MaxAiDefendRatio),
            DefendMinValue = (float)InRange(c, j.DefendMinValue, "ai.defendMinValue", 0, DataLimits.MaxAiDefendMinValue),
            RecallHallHp = (float)Fraction(c, j.RecallHallHp, "ai.recallHallHp"),
            ReserveShift = (float)Fraction(c, j.ReserveShift, "ai.reserveShift"), // M5-4g
            ReserveArmyShare = (float)Fraction(c, j.ReserveArmyShare, "ai.reserveArmyShare"), // M5-4g, BUG-1021
            GatherReach = Meters(c, j.GatherReach, "ai.gatherReach", DataLimits.MaxAiGatherReach), // M6-S5, BUG-1045
            ScoutReplacements = WholeNumber(c, j.ScoutReplacements, "ai.scoutReplacements", 0, DataLimits.MaxAiScoutReplacements), // M6-SH1, BUG-1052
            SpendDownQueue = WholeNumber(c, j.SpendDownQueue, "ai.spendDownQueue", 1, DataLimits.MaxAiSpendDownQueue), // M6-SH1, BUG-1051
            HuntMemoryTicks = c.Ticks(j.HuntMemory, "ai.huntMemory", 0), // M5-4d
            FocusReach = Meters(c, j.FocusReach, "ai.focusReach", DataLimits.MaxAiSearchRadius), // M5-4c slice 2
            CounterMemoryTicks = c.Ticks(j.CounterMemory, "ai.counterMemory", 1), // M5-9a
            StarvedWaveAfterTicks = OffOrTicksUpTo(c, j.StarvedWaveAfter, "ai.starvedWaveAfter", DataLimits.MaxAiStarvedWaveSeconds), // M5-9a round 2
            StarvedMinArmy = WholeNumber(c, j.StarvedMinArmy, "ai.starvedMinArmy", 1, DataLimits.MaxAiStarvedMinArmy), // M5-9a round 2
            FarExpandReach = Meters(c, j.FarExpandReach, "ai.farExpandReach", DataLimits.MaxAiFarExpandReach, min: 0), // M5-9b
            MinWorkers = WholeNumber(c, j.MinWorkers, "ai.minWorkers", 1, DataLimits.MaxAiMinWorkers), // M6-S14, BUG-1660
            CounterMasks = CounterMasks(c, j.Counters), // M5-9a
        };
    }

    /// <summary>
    /// M5-9a: <c>ai.counters</c> (required): an object with one key per unit slot (<see cref="DataLimits.SlotIds"/>), the enemy
    /// slot seen, whose value is the list of own slots that counter it (an empty list is fine); every key and listed name a
    /// slot id, no name twice in a list. Returned as one bit mask per enemy slot (<see cref="AiRulesDef.CounterMasks"/>); all 0
    /// after an error. Load time only.
    /// </summary>
    private static ImmutableArray<byte> CounterMasks(Checker c, Dictionary<string, List<string?>?>? map)
    {
        var masks = new byte[DataLimits.SlotIds.Length];
        if (c.Obj(map, "ai.counters") == null) return ImmutableArray.Create(masks);
        int errors = c.Errors.Count;
        var keys = new List<string>(map!.Keys);
        keys.Sort(StringComparer.Ordinal); // errors in a fixed order, not the dictionary's
        foreach (string key in keys)
        {
            string p = "ai.counters." + key;
            int enemy = DataLimits.SlotIds.IndexOf(key);
            if (enemy < 0)
            {
                c.Error(p, $"unknown slot '{key}' (expected one of {string.Join(", ", DataLimits.SlotIds)})");
                continue;
            }
            List<string?>? list = c.Obj(map[key], p);
            if (list == null) continue;
            for (int i = 0; i < list.Count; i++)
            {
                string name = c.Text(list[i], $"{p}[{i}]");
                if (name.Length == 0) continue;
                int own = DataLimits.SlotIds.IndexOf(name);
                if (own < 0) c.Error($"{p}[{i}]", $"unknown slot '{name}' (expected one of {string.Join(", ", DataLimits.SlotIds)})");
                else if ((masks[enemy] & (1 << own)) != 0) c.Error($"{p}[{i}]", $"duplicate slot '{name}'");
                else masks[enemy] |= (byte)(1 << own);
            }
        }
        foreach (string slot in DataLimits.SlotIds)
            if (!map.ContainsKey(slot)) c.Error("ai.counters", $"no entry for slot '{slot}' (every slot is a key; an empty list is fine)");
        if (c.Errors.Count != errors) Array.Clear(masks);
        return ImmutableArray.Create(masks);
    }

    /// <summary>M5-4f: a required number, <paramref name="min"/> to <paramref name="max"/> inclusive; 0 when refused.</summary>
    private static double InRange(Checker c, double? value, string path, double min, double max)
    {
        if (value == null) c.Error(path, "missing required field");
        else if (!(value >= min && value <= max)) c.Error(path, $"{value} is outside {min}-{max}");
        else return value.Value;
        return 0;
    }

    /// <summary>M5-4c: a required whole number, <paramref name="min"/> to <paramref name="max"/> inclusive; 0 when refused.</summary>
    private static int WholeNumber(Checker c, double? value, string path, int min, int max)
    {
        if (value == null) c.Error(path, "missing required field");
        else if (!(value >= min && value <= max) || value != Math.Floor(value.Value)) c.Error(path, $"{value} is not a whole number in {min}-{max}");
        else return (int)value.Value;
        return 0;
    }

    /// <summary>
    /// M5-9a round 2 (BUG-1155): <see cref="TicksUpTo"/> for a knob whose 0 means off: a positive value that rounds to 0 ticks
    /// is refused, so "almost at once" never turns the rule off silently (0 itself stays valid).
    /// </summary>
    private static int OffOrTicksUpTo(Checker c, double? seconds, string path, double maxSeconds)
    {
        int errors = c.Errors.Count;
        int ticks = TicksUpTo(c, seconds, path, maxSeconds);
        if (c.Errors.Count == errors && ticks == 0 && seconds > 0)
            c.Error(path, $"{seconds} s rounds to 0 ticks (0 turns the rule off; use 0 for off or at least one tick)");
        return ticks;
    }

    /// <summary>M5-4b: a required time in seconds, 0 to <paramref name="maxSeconds"/>, to ticks; 0 when refused.</summary>
    private static int TicksUpTo(Checker c, double? seconds, string path, double maxSeconds)
    {
        if (seconds > maxSeconds)
        {
            c.Error(path, $"{seconds} s is above the maximum {maxSeconds} s");
            return 0;
        }
        return c.Ticks(seconds, path, 0);
    }

    /// <summary>M5-3: a required distance in meters, <paramref name="min"/> (1 by default) to <paramref name="max"/> inclusive; 0 when refused.</summary>
    private static float Meters(Checker c, double? value, string path, double max, double min = 1)
    {
        if (value == null) c.Error(path, "missing required field");
        else if (!(value >= min && value <= max)) c.Error(path, $"{value} m is outside {min}-{max} m");
        else return (float)value.Value;
        return 0f;
    }

    /// <summary>A required distance in meters: above 0 (or 0 or more), at most <paramref name="max"/>; 0 when refused.</summary>
    private static double Distance(Checker c, double? value, string path, double max, bool positive)
    {
        double d = positive ? c.Pos(value, path) : c.NonNeg(value, path);
        if (d > max)
        {
            c.Error(path, $"{d} m is above the maximum {max} m");
            return 0;
        }
        return d;
    }

    /// <summary>Meters to whole map cells, rounded up.</summary>
    private static int Cells(double meters) => (int)Math.Ceiling(meters / Map.MapConstants.CellSize);

    /// <summary>A required fraction, 0 to 1 inclusive.</summary>
    private static double Fraction(Checker c, double? value, string path)
    {
        if (value == null) c.Error(path, "missing required field");
        else if (!(value >= 0 && value <= 1)) c.Error(path, $"{value} is outside 0-1");
        else return value.Value;
        return 0;
    }

    /// <summary>
    /// M7-6 (Request 52): an optional fraction, 0 to 1 inclusive, checked as <see cref="Fraction"/>; null when absent or
    /// refused. A JSON null or any non-number is one error at <paramref name="path"/> (leaving the field out is how a file
    /// says "the rules' value").
    /// </summary>
    private static float? OptionalFraction(Checker c, RawValue? raw, string path)
    {
        if (raw == null) return null;
        if (raw.Token == System.Text.Json.JsonTokenType.Null)
        {
            c.Error(path, "null is not a fraction (leave the field out to use the rules' value)");
            return null;
        }
        if (raw.Number is not double value)
        {
            c.Error(path, "wrong type of value: expected a number 0-1");
            return null;
        }
        if (!(value >= 0 && value <= 1))
        {
            Fraction(c, value, path); // the same "outside 0-1" error as rules.json's fraction
            return null;
        }
        return (float)value;
    }

    /// <summary>A required true / false.</summary>
    private static bool Flag(Checker c, bool? value, string path)
    {
        if (value == null) c.Error(path, "missing required field");
        return value ?? false;
    }

    /// <summary>A required population, 0 or more and a multiple of 0.5, in half-pop.</summary>
    private static int HalfPopField(Checker c, double? value, string path)
    {
        int errors = c.Errors.Count;
        double pop = c.NonNeg(value, path);
        if (c.Errors.Count != errors) return 0;
        int half = ToHalfPop(pop);
        if (half < 0) c.Error(path, $"{pop} is not a multiple of 0.5");
        return Math.Max(half, 0);
    }
}
