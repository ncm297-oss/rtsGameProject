using System;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace Rts.Sim.Data;

// M4-4a: common/statuses.json, factions/<id>/abilities.json, and each unit's abilities list (docs/03 "Data format").
public static partial class DataLoader
{
    /// <summary>
    /// <c>common/statuses.json</c> (M4-4a): ids unique (a repeat is an error at its second definition), indexed in ordinal
    /// order; <c>kind</c> one of <see cref="DataLimits.StatusKindIds"/>; <c>damageType</c> required on a damage-over-time
    /// status and refused on any other kind; M4-4b-2: <c>sight</c> and <c>reach</c> (m, above 0, at most
    /// <see cref="DataLimits.MaxSight"/>) required on a blind status and refused on any other kind. M4-5: at most one
    /// <c>revealed</c> status (the one an attack or cast from stealth applies), refused at the second; M4-H3 (BUG-0481): and
    /// exactly one when any status is <c>stealthed</c>, refused at <c>statuses</c> (else an attack from stealth never reveals).
    /// M7-4: <c>damageBonus</c> (above 0, at most <see cref="DataLimits.MaxStatusDamageBonus"/>) on a frenzied status only, and
    /// <c>onEnd</c> on any row (<see cref="ResolveOnEnds"/>).
    /// </summary>
    private static StatusDef[] BuildStatuses(Checker c, StatusFileJson j, DamageTable? table)
    {
        List<StatusJson?>? list = c.Obj(j.Statuses, "statuses");
        int[] accepted = AcceptIds(c, list, "statuses", x => x?.Id, out string[] sorted);
        var defs = new StatusDef[sorted.Length];
        string? revealed = null, stealthed = null;
        foreach (int i in accepted)
        {
            StatusJson x = list![i]!;
            string p = $"statuses[{i}]";
            int id = Array.BinarySearch(sorted, x.Id!, StringComparer.Ordinal);
            int kind = KindOf(c, x.Kind, p + ".kind", DataLimits.StatusKindIds, ImmutableArray<string>.Empty);
            if (kind == (int)StatusKind.Revealed)
            {
                if (revealed != null) c.Error(p + ".kind", $"status '{x.Id}': '{revealed}' is already the revealed status (an attack or cast from stealth applies the one)");
                else revealed = x.Id;
            }
            else if (kind == (int)StatusKind.Stealthed) stealthed ??= x.Id;
            int damageType = -1;
            if (kind == (int)StatusKind.DamageOverTime)
                damageType = c.Ref(table?.DamageTypeKeys, x.DamageType, p + ".damageType", "damage type");
            else if (kind >= 0 && x.DamageType != null)
                c.Error(p + ".damageType", $"status '{x.Id}': only a damageOverTime status has a damage type");
            double sight = 0, reach = 0;
            if (kind == (int)StatusKind.Blind)
            {
                sight = c.Sight(x.Sight, p + ".sight", $"status '{x.Id}'");
                reach = c.Sight(x.Reach, p + ".reach", $"status '{x.Id}'", "reach");
            }
            else if (kind >= 0)
            {
                if (x.Sight != null) c.Error(p + ".sight", $"status '{x.Id}': only a blind status has a sight");
                if (x.Reach != null) c.Error(p + ".reach", $"status '{x.Id}': only a blind status has a reach");
            }
            // M7-4: the extra damage of a frenzied-kind status (Blood-oil Frenzy's +20 %), optional.
            double damageBonus = 0;
            if (x.DamageBonus is double bonus)
            {
                if (kind >= 0 && kind != (int)StatusKind.Frenzied)
                    c.Error(p + ".damageBonus", $"status '{x.Id}': only a frenzied status has a damage bonus");
                else if (!(bonus > 0 && bonus <= DataLimits.MaxStatusDamageBonus))
                    c.Error(p + ".damageBonus", $"status '{x.Id}': damageBonus {bonus} is outside 0-{DataLimits.MaxStatusDamageBonus} (above 0; 0.2 = +20 % damage)");
                else damageBonus = bonus;
            }
            defs[id] = new StatusDef
            {
                Id = id,
                Key = x.Id!,
                DisplayName = c.Text(x.DisplayName, p + ".displayName"),
                Description = c.Text(x.Description, p + ".description"),
                Kind = (StatusKind)Math.Max(kind, 0),
                DamageType = damageType,
                Sight = (float)sight,
                Reach = (float)reach,
                DamageBonus = (float)damageBonus,
            };
        }
        if (stealthed != null && revealed == null)
            c.Error("statuses", $"status '{stealthed}' is stealthed but no status has kind 'revealed' (the one an attack or cast from stealth applies)");
        ResolveOnEnds(c, list!, accepted, sorted, defs);
        // M7-1: the state hash's number of each status (StatusDef.StateHashId): the M4 kinds first, then the newer ones.
        int next = 0;
        for (int pass = 0; pass < 2; pass++)
            foreach (StatusDef? d in defs)
                if (d != null && (d.Kind > StatusKind.Revealed ? 1 : 0) == pass) d.StateHashId = next++;
        return defs;
    }

    /// <summary>
    /// M7-4: each row's optional <c>onEnd {status, magnitude, duration}</c>, once every row is read (it names another row).
    /// Checked as an <c>applyStatus</c> entry for the named status's kind (<see cref="StatusEntry"/>), plus two rules, each one
    /// error at <c>statuses[i].onEnd.status</c>: it may not name its own row, nor a row with an <c>onEnd</c> of its own (no
    /// chains: one entry's end applies one status, which ends quietly).
    /// </summary>
    private static void ResolveOnEnds(Checker c, List<StatusJson?>? list, int[] accepted, string[] sorted, StatusDef[] defs)
    {
        var hasOnEnd = new bool[defs.Length];
        foreach (int i in accepted)
            if (list![i]!.OnEnd != null) hasOnEnd[Array.BinarySearch(sorted, list[i]!.Id!, StringComparer.Ordinal)] = true;
        foreach (int i in accepted)
        {
            StatusJson x = list![i]!;
            if (x.OnEnd == null) continue;
            string q = $"statuses[{i}].onEnd";
            StatusOnEndJson e = x.OnEnd;
            if (e.Status == x.Id)
            {
                c.Error(q + ".status", $"status '{x.Id}': onEnd names the status itself (an entry's end would start it again for ever)");
                continue;
            }
            int errors = c.Errors.Count;
            StatusEntry(c, e.Status, e.Magnitude, e.Duration, q, defs, sorted, out int status, out float magnitude, out int ticks);
            if (status >= 0 && hasOnEnd[status])
            {
                c.Error(q + ".status", $"status '{x.Id}': onEnd names '{e.Status}', which has an onEnd of its own (no chains)");
                continue;
            }
            if (c.Errors.Count != errors || status < 0) continue;
            StatusDef d = defs[Array.BinarySearch(sorted, x.Id!, StringComparer.Ordinal)];
            d.OnEndStatus = status;
            d.OnEndMagnitude = magnitude;
            d.OnEndTicks = ticks;
        }
    }

    /// <summary>
    /// Every faction's <c>abilities.json</c> (M4-4a; optional: a faction without one has no abilities). Ids unique across
    /// factions (a repeat is an error at its second definition). M7-3b (BUG-1171): indexed faction by faction in faction
    /// order, ordinal within a faction (<see cref="FactionKeys"/>), so a faction appended to the order moves no shipped
    /// ability id. When
    /// <paramref name="statuses"/> is null (its file failed) <c>applyStatus</c> ids aren't checked: that file's error says why.
    /// M4-4b-3b: a <c>spawn</c> effect names a unit of <paramref name="unitKeys"/> (<paramref name="units"/>, null where a
    /// unit failed) of the ability's own faction.
    /// </summary>
    private static AbilityDef[] BuildAbilities(Checker c, string[] folders, DamageTable? table, StatusDef[]? statuses, KeyIndex unitKeys, UnitDef[] units,
        out AbilityFileJson?[] files, out List<(int Faction, int Index)> accepted)
    {
        // M8-6: the files and accepted entries go back out, for each ability's requires (resolved once the techs are read).
        var fileList = new AbilityFileJson?[folders.Length];
        var firstFile = new Dictionary<string, string>(StringComparer.Ordinal); // load-time only
        var acceptedList = new List<(int Faction, int Index)>();
        files = fileList;
        accepted = acceptedList;
        for (int f = 0; f < folders.Length; f++)
        {
            string rel = $"factions/{folders[f]}/abilities.json";
            if (!c.Exists(rel)) continue;
            AbilityFileJson? file = fileList[f] = c.Read(rel, DataJsonContext.Default.AbilityFileJson);
            List<AbilityJson?>? list = file == null ? null : c.Obj(file.Abilities, "abilities");
            for (int i = 0; list != null && i < list.Count; i++)
            {
                string id = c.Id(list[i]?.Id, $"abilities[{i}].id");
                if (id.Length == 0) continue;
                if (firstFile.TryGetValue(id, out string? first))
                    c.Error($"abilities[{i}].id", $"duplicate ability id '{id}' (first defined in {first})");
                else
                {
                    firstFile.Add(id, c.CurrentFile);
                    acceptedList.Add((f, i));
                }
            }
        }
        var keys = new KeyIndex(FactionKeys(folders.Length, acceptedList, (f, i) => fileList[f]!.Abilities![i]!.Id!));
        string[]? statusKeys = null;
        if (statuses != null)
        {
            statusKeys = new string[statuses.Length];
            for (int s = 0; s < statuses.Length; s++) statusKeys[s] = statuses[s].Key;
        }
        var defs = new AbilityDef[keys.Length];
        foreach ((int f, int i) in acceptedList)
        {
            c.CurrentFile = $"factions/{folders[f]}/abilities.json";
            AbilityJson a = fileList[f]!.Abilities![i]!;
            int id = keys.IdOf(a.Id!);
            defs[id] = BuildAbility(c, a, $"abilities[{i}]", id, f, table, statuses, statusKeys, new UnitRefs(folders, unitKeys, units));
        }
        return defs;
    }

    /// <summary>What a <c>spawn</c> effect's <c>unit</c> is checked against (M4-4b-3b): the faction folders, the unit id table and their defs.</summary>
    private readonly record struct UnitRefs(string[] Folders, KeyIndex Keys, UnitDef[] Units);

    private static AbilityDef BuildAbility(Checker c, AbilityJson a, string p, int id, int faction, DamageTable? table, StatusDef[]? statuses, string[]? statusKeys,
        UnitRefs unitRefs)
    {
        int kind = KindOf(c, a.Kind, p + ".kind", DataLimits.AbilityKindIds, DataLimits.PlannedAbilityKindIds);
        // M4-4b-3a: a self / aura ability has no target, so no range: any `range` on it is refused (0 included). M4-4b-3b: nor
        // has a summon (it resolves round the caster).
        double range = 0;
        if (kind == (int)AbilityKind.SelfAura || kind == (int)AbilityKind.Summon)
        {
            if (a.Range != null) c.Error(p + ".range", $"ability '{a.Id}': a {DataLimits.AbilityKindIds[kind]} ability has no range (its effects land around the caster)");
        }
        else range = c.Pos(a.Range, p + ".range");
        if (range > DataLimits.MaxSight)
        {
            c.Error(p + ".range", $"ability '{a.Id}': range {range} m is above the maximum {DataLimits.MaxSight} m (the largest sight)");
            range = 0;
        }
        // M4-4b-3b: a summon's radius is optional (0 when absent; required below when it has an effect that lands on units,
        // refused when it has none: BUG-0452).
        double radius = kind == (int)AbilityKind.Summon && a.Radius == null ? 0 : c.Pos(a.Radius, p + ".radius");
        if (radius > DataLimits.MaxAbilityRadius)
        {
            c.Error(p + ".radius", $"ability '{a.Id}': radius {radius} m is above the maximum {DataLimits.MaxAbilityRadius} m");
            radius = 0;
        }
        if (a.Autocast == true) c.Error(p + ".autocast", $"ability '{a.Id}': autocast is not supported yet");
        List<AbilityEffectJson?>? list = c.Obj(a.Effects, p + ".effects");
        // BUG-0452: a summon whose effects are all spawns reads no `affects`: optional there (own_units when absent).
        int affects = kind == (int)AbilityKind.Summon && a.Affects == null && OnlySpawns(list) ? (int)AbilityAffects.OwnUnits
            : KindOf(c, a.Affects, p + ".affects", DataLimits.AbilityAffectsIds, ImmutableArray<string>.Empty);
        if (list != null && list.Count == 0) c.Error(p + ".effects", $"ability '{a.Id}' has no effects");
        var effects = ImmutableArray.CreateBuilder<AbilityEffect>(list?.Count ?? 0);
        bool hitsBuildings = false, spawns = false, landsOnUnits = false;
        int zoneEffect = -1, teleport = -1;
        for (int e = 0; list != null && e < list.Count; e++)
        {
            string q = $"{p}.effects[{e}]";
            AbilityEffectJson? x = c.Obj(list[e], q);
            if (x == null) continue;
            AbilityEffect fx = BuildEffect(c, x, q, a.Id, kind, faction, affects, table, statuses, statusKeys, unitRefs);
            hitsBuildings |= fx.Buildings;
            if (fx.Kind == AbilityEffectKind.Spawn) spawns = true;
            else landsOnUnits = true;
            if (fx.Kind == AbilityEffectKind.Teleport && teleport < 0) teleport = e;
            if (fx.Kind == AbilityEffectKind.CreateZone)
            {
                // M4-4b-2: one zone per cast (its lifetime is the ability's one duration).
                if (zoneEffect >= 0) c.Error(q + ".kind", $"ability '{a.Id}' already leaves a zone (effects[{zoneEffect}]); an ability leaves at most one");
                else zoneEffect = effects.Count;
            }
            effects.Add(fx);
        }
        if (kind == (int)AbilityKind.Summon)
        {
            // M4-4b-3b: a summon is for its spawn effects; any other effect lands within its radius, which it must then give.
            if (list != null && list.Count > 0 && !spawns)
                c.Error(p + ".effects", $"ability '{a.Id}': a summon ability needs at least one 'spawn' effect");
            if (landsOnUnits && a.Radius == null)
                c.Error(p + ".radius", $"ability '{a.Id}': missing required field (a summon's other effects land within its radius)");
            // BUG-0452: the spawns are placed round the caster's cell whatever the radius, so one on a spawn-only summon misleads.
            if (spawns && !landsOnUnits && a.Radius != null)
                c.Error(p + ".radius", $"ability '{a.Id}': a summon with spawn effects only has no radius (its units appear beside the caster)");
        }
        // M8-5: a teleport moves the caster owner's own units and is the ability's only effect (Producer decision: one rule
        // per slice; a teleport beside another effect is "not supported yet").
        if (teleport >= 0)
        {
            if (affects >= 0 && affects != (int)AbilityAffects.OwnUnits)
                c.Error(p + ".affects", $"ability '{a.Id}' has a 'teleport' effect (effects[{teleport}]), which moves only the caster's own units: affects must be 'own_units', not '{DataLimits.AbilityAffectsIds[affects]}'");
            if (list!.Count > 1)
                c.Error(p + ".effects", $"ability '{a.Id}': a 'teleport' effect (effects[{teleport}]) with any other effect on one ability is not supported yet (a teleport is an ability's only effect)");
        }
        // M4-4b-2: the zone lasts the ability's duration, so a zone ability must give one (at least a tick).
        int durationTicks;
        if (zoneEffect >= 0 && a.Duration == null)
        {
            c.Error(p + ".duration", $"ability '{a.Id}' leaves a zone: missing required field (the zone's lifetime, s)");
            durationTicks = 0;
        }
        else durationTicks = a.Duration == null ? 0 : c.Ticks(a.Duration, p + ".duration", zoneEffect >= 0 ? 1 : 0);
        return new AbilityDef
        {
            Id = id,
            Key = a.Id!,
            Faction = faction,
            DisplayName = c.Text(a.DisplayName, p + ".displayName"),
            Description = c.Text(a.Description, p + ".description"),
            Kind = (AbilityKind)Math.Max(kind, 0),
            Range = (float)range,
            Radius = (float)radius,
            CastTicks = c.Ticks(a.CastTime, p + ".castTime", 0),
            CooldownTicks = c.Ticks(a.Cooldown, p + ".cooldown", 1),
            DurationTicks = durationTicks,
            Affects = (AbilityAffects)Math.Max(affects, 0),
            Effects = effects.ToImmutable(),
            HitsBuildings = hitsBuildings,
            ZoneEffect = zoneEffect,
            // M8-6 (Request 56 G7): optional, each entry a snake_case id here; resolved to techs and own buildings with the techs.
            Requires = c.Ids(a.Requires, p + ".requires"),
        };
    }

    /// <summary>
    /// One effect (M4-4a): <c>damage {type, amount, buildings?, friendlyFire?}</c> (amount a whole number, at least 1;
    /// M4-4b-1: <c>buildings</c> true reaches other players' buildings, not with <c>own_units</c>; <c>friendlyFire</c> 0-1, above
    /// 0 only with <c>enemy_units</c>) or <c>applyStatus {status,
    /// magnitude, duration}</c> (a damage-over-time status takes a whole magnitude of at least 1, damage per second; a slow
    /// one a fraction above 0 and below 1; duration seconds, at least a tick, and for damage over time a whole number of seconds,
    /// at least 1, M4-4b-1). M4-4b-2: <c>createZone {blocksVision?, statuses}</c> (<see cref="BuildZone"/>). A field the kind
    /// doesn't use is an error.
    /// </summary>
    private static AbilityEffect BuildEffect(Checker c, AbilityEffectJson x, string q, string? ability, int abilityKind, int faction, int affects, DamageTable? table,
        StatusDef[]? statuses, string[]? statusKeys, UnitRefs unitRefs)
    {
        int kind = KindOf(c, x.Kind, q + ".kind", DataLimits.AbilityEffectKindIds, DataLimits.PlannedAbilityEffectKindIds);
        if (kind < 0) return new AbilityEffect { Kind = AbilityEffectKind.Damage, DamageType = -1, Status = -1, ZoneStatuses = ImmutableArray<ZoneStatus>.Empty, Unit = -1 };
        string name = DataLimits.AbilityEffectKindIds[kind];
        // M8-5: exceptSlots belongs to a teleport effect only.
        if (kind != (int)AbilityEffectKind.Teleport && x.ExceptSlots != null) Unused(c, q + ".exceptSlots", name);
        if (kind == (int)AbilityEffectKind.Spawn) return BuildSpawn(c, x, q, name, ability, abilityKind, faction, unitRefs);
        if (kind == (int)AbilityEffectKind.Teleport) return BuildTeleport(c, x, q, name, ability, abilityKind);
        // M4-4b-3b: the spawn fields belong to a spawn effect only.
        if (x.Unit != null) Unused(c, q + ".unit", name);
        if (x.Count != null) Unused(c, q + ".count", name);
        if (x.Lifetime != null) Unused(c, q + ".lifetime", name);
        if (kind == (int)AbilityEffectKind.Damage)
        {
            if (x.Status != null) Unused(c, q + ".status", name);
            if (x.Magnitude != null) Unused(c, q + ".magnitude", name);
            if (x.Duration != null) Unused(c, q + ".duration", name);
            if (x.BlocksVision != null) Unused(c, q + ".blocksVision", name);
            if (x.Statuses != null) Unused(c, q + ".statuses", name);
            double friendly = 0;
            if (x.FriendlyFire != null)
            {
                friendly = x.FriendlyFire.Value;
                if (!(friendly >= 0 && friendly <= 1))
                {
                    c.Error(q + ".friendlyFire", $"{friendly} is outside 0-1 (the fraction of the hit the caster's own units take)");
                    friendly = 0;
                }
                else if (friendly > 0 && affects >= 0 && affects != (int)AbilityAffects.EnemyUnits)
                {
                    c.Error(q + ".friendlyFire", $"ability '{ability}' affects '{DataLimits.AbilityAffectsIds[affects]}', which already takes the caster's own units in full");
                    friendly = 0;
                }
            }
            bool buildings = x.Buildings == true;
            if (buildings && affects == (int)AbilityAffects.OwnUnits)
            {
                c.Error(q + ".buildings", $"ability '{ability}' affects only own units; 'buildings' reaches only other players' buildings");
                buildings = false;
            }
            return new AbilityEffect
            {
                Kind = AbilityEffectKind.Damage,
                DamageType = c.Ref(table?.DamageTypeKeys, x.Type, q + ".type", "damage type"),
                Amount = c.Int(x.Amount, q + ".amount", 1),
                Status = -1,
                Buildings = buildings,
                FriendlyFire = (float)friendly,
                ZoneStatuses = ImmutableArray<ZoneStatus>.Empty,
                Unit = -1,
            };
        }
        if (x.Type != null) Unused(c, q + ".type", name);
        if (x.Amount != null) Unused(c, q + ".amount", name);
        if (x.Buildings != null) Unused(c, q + ".buildings", name);
        if (x.FriendlyFire != null) Unused(c, q + ".friendlyFire", name);
        if (kind == (int)AbilityEffectKind.CreateZone) return BuildZone(c, x, q, name, ability, statuses, statusKeys);
        if (x.BlocksVision != null) Unused(c, q + ".blocksVision", name);
        if (x.Statuses != null) Unused(c, q + ".statuses", name);
        StatusEntry(c, x.Status, x.Magnitude, x.Duration, q, statuses, statusKeys, out int status, out float magnitude, out int duration);
        return new AbilityEffect
        {
            Kind = AbilityEffectKind.ApplyStatus,
            DamageType = -1,
            Status = status,
            Magnitude = magnitude,
            DurationTicks = duration,
            ZoneStatuses = ImmutableArray<ZoneStatus>.Empty,
            Unit = -1,
        };
    }

    /// <summary>
    /// A <c>createZone</c> effect (M4-4b-2): <c>blocksVision</c> (optional, default false) and <c>statuses</c> (at least one
    /// entry, each <c>{status, magnitude, duration}</c> by the <c>applyStatus</c> rules, see <see cref="StatusEntry"/>). The
    /// zone's radius, lifetime and owner come from the ability (its <c>radius</c> and <c>duration</c>) and the caster.
    /// </summary>
    private static AbilityEffect BuildZone(Checker c, AbilityEffectJson x, string q, string name, string? ability, StatusDef[]? statuses, string[]? statusKeys)
    {
        if (x.Status != null) Unused(c, q + ".status", name);
        if (x.Magnitude != null) Unused(c, q + ".magnitude", name);
        if (x.Duration != null) Unused(c, q + ".duration", name);
        List<ZoneStatusJson?>? list = c.Obj(x.Statuses, q + ".statuses");
        if (list != null && list.Count == 0) c.Error(q + ".statuses", $"ability '{ability}': a zone needs at least one status");
        var entries = ImmutableArray.CreateBuilder<ZoneStatus>(list?.Count ?? 0);
        for (int k = 0; list != null && k < list.Count; k++)
        {
            string r = $"{q}.statuses[{k}]";
            ZoneStatusJson? e = c.Obj(list[k], r);
            if (e == null) continue;
            StatusEntry(c, e.Status, e.Magnitude, e.Duration, r, statuses, statusKeys, out int status, out float magnitude, out int duration);
            entries.Add(new ZoneStatus { Status = status, Magnitude = magnitude, DurationTicks = duration });
        }
        return new AbilityEffect
        {
            Kind = AbilityEffectKind.CreateZone,
            DamageType = -1,
            Status = -1,
            BlocksVision = x.BlocksVision == true,
            ZoneStatuses = entries.ToImmutable(),
            Unit = -1,
        };
    }

    /// <summary>
    /// A <c>spawn</c> effect (M4-4b-3b), on a <c>summon</c> ability only: <c>unit</c> a unit id of the ability's own faction,
    /// <c>count</c> a whole number 1 to <see cref="DataLimits.MaxSummonCount"/>, <c>lifetime</c> seconds, at least a tick. Every
    /// other effect field is an error on it.
    /// </summary>
    private static AbilityEffect BuildSpawn(Checker c, AbilityEffectJson x, string q, string name, string? ability, int abilityKind, int faction, UnitRefs refs)
    {
        if (abilityKind >= 0 && abilityKind != (int)AbilityKind.Summon)
            c.Error(q + ".kind", $"ability '{ability}' is a {DataLimits.AbilityKindIds[abilityKind]} ability; a 'spawn' effect belongs on a summon ability");
        if (x.Type != null) Unused(c, q + ".type", name);
        if (x.Amount != null) Unused(c, q + ".amount", name);
        if (x.Buildings != null) Unused(c, q + ".buildings", name);
        if (x.FriendlyFire != null) Unused(c, q + ".friendlyFire", name);
        if (x.Status != null) Unused(c, q + ".status", name);
        if (x.Magnitude != null) Unused(c, q + ".magnitude", name);
        if (x.Duration != null) Unused(c, q + ".duration", name);
        if (x.BlocksVision != null) Unused(c, q + ".blocksVision", name);
        if (x.Statuses != null) Unused(c, q + ".statuses", name);
        int unit = -1;
        string key = c.Id(x.Unit, q + ".unit");
        if (key.Length > 0)
        {
            int id = refs.Keys.IdOf(key);
            if (id < 0 || refs.Units[id] == null)
                c.Error(q + ".unit", $"unknown unit '{key}' (not in any units.json)");
            else if (refs.Units[id].Faction != faction)
                c.Error(q + ".unit", $"unit '{key}' belongs to faction '{refs.Folders[refs.Units[id].Faction]}', not '{refs.Folders[faction]}'");
            else
                unit = id;
        }
        int count = 0;
        if (x.Count == null) c.Error(q + ".count", "missing required field");
        else if (x.Count.Value != Math.Floor(x.Count.Value)) c.Error(q + ".count", $"{x.Count.Value} is not a whole number (the units summoned)");
        else if (!(x.Count.Value >= 1 && x.Count.Value <= DataLimits.MaxSummonCount))
            c.Error(q + ".count", $"{x.Count.Value} is outside 1-{DataLimits.MaxSummonCount} (the units one spawn effect summons)");
        else count = (int)x.Count.Value;
        return new AbilityEffect
        {
            Kind = AbilityEffectKind.Spawn,
            DamageType = -1,
            Status = -1,
            ZoneStatuses = ImmutableArray<ZoneStatus>.Empty,
            Unit = unit,
            Count = count,
            LifetimeTicks = c.Ticks(x.Lifetime, q + ".lifetime", 1),
        };
    }

    /// <summary>
    /// A <c>teleport</c> effect (M8-5), on a <c>targetGround</c> ability only (an error at its <c>kind</c> elsewhere; the
    /// ability's <c>affects</c> and its other effects are checked in <see cref="BuildAbility"/>): <c>exceptSlots</c> optional,
    /// unit slot names each once (<see cref="SlotMask"/>, as <c>forestStealth.exceptSlots</c>). Every other effect field is
    /// an error on it. The gather radius is the ability's <c>radius</c>; the kept formation and the snap are the rule, not fields.
    /// </summary>
    private static AbilityEffect BuildTeleport(Checker c, AbilityEffectJson x, string q, string name, string? ability, int abilityKind)
    {
        if (abilityKind >= 0 && abilityKind != (int)AbilityKind.TargetGround)
            c.Error(q + ".kind", $"ability '{ability}' is a {DataLimits.AbilityKindIds[abilityKind]} ability; a 'teleport' effect belongs on a targetGround ability");
        if (x.Type != null) Unused(c, q + ".type", name);
        if (x.Amount != null) Unused(c, q + ".amount", name);
        if (x.Buildings != null) Unused(c, q + ".buildings", name);
        if (x.FriendlyFire != null) Unused(c, q + ".friendlyFire", name);
        if (x.Status != null) Unused(c, q + ".status", name);
        if (x.Magnitude != null) Unused(c, q + ".magnitude", name);
        if (x.Duration != null) Unused(c, q + ".duration", name);
        if (x.BlocksVision != null) Unused(c, q + ".blocksVision", name);
        if (x.Statuses != null) Unused(c, q + ".statuses", name);
        if (x.Unit != null) Unused(c, q + ".unit", name);
        if (x.Count != null) Unused(c, q + ".count", name);
        if (x.Lifetime != null) Unused(c, q + ".lifetime", name);
        return new AbilityEffect
        {
            Kind = AbilityEffectKind.Teleport,
            DamageType = -1,
            Status = -1,
            ZoneStatuses = ImmutableArray<ZoneStatus>.Empty,
            Unit = -1,
            ExceptSlots = SlotMask(c, x.ExceptSlots, q + ".exceptSlots"),
        };
    }

    /// <summary>
    /// One status application, an <c>applyStatus</c> effect's or a zone's entry (at <paramref name="q"/>): <c>status</c> a
    /// <c>statuses.json</c> id; <c>magnitude</c> a whole number of at least 1 for damage over time (damage per second), a
    /// fraction above 0 and below 1 for a slow, and none for a blind (M4-4b-2: its sight and reach are the status's own);
    /// <c>duration</c> seconds, at least a tick, and for damage over time a whole number of seconds, at least 1 (M4-4b-1).
    /// </summary>
    private static void StatusEntry(Checker c, string? key, double? magnitudeJson, double? durationJson, string q, StatusDef[]? statuses, string[]? statusKeys,
        out int status, out float magnitudeOut, out int duration)
    {
        StatusAndMagnitude(c, key, magnitudeJson, q, statuses, statusKeys, out status, out magnitudeOut);
        duration = c.Ticks(durationJson, q + ".duration", 1);
        // M4-4b-1 (docs/01): damage over time pulses once a whole second, so a fraction of a second would land nothing.
        if (status >= 0 && duration > 0 && statuses![status].Kind == StatusKind.DamageOverTime
            && (durationJson!.Value < 1 || durationJson.Value != Math.Floor(durationJson.Value)))
        {
            c.Error(q + ".duration", $"{durationJson} s is not a whole number of seconds, at least 1 (damage over time '{key}' pulses once a second)");
            duration = 0;
        }
    }

    /// <summary>
    /// The <c>status</c> and <c>magnitude</c> of a status application at <paramref name="q"/> (<see cref="StatusEntry"/>'s rules
    /// without the duration; M4-4b-3a: a unit passive's too). A frenzied status takes any magnitude above 0.
    /// </summary>
    private static void StatusAndMagnitude(Checker c, string? key, double? magnitudeJson, string q, StatusDef[]? statuses, string[]? statusKeys,
        out int status, out float magnitudeOut)
    {
        status = -1;
        if (key == null) c.Error(q + ".status", "missing required field");
        else if (statusKeys != null)
        {
            status = Array.BinarySearch(statusKeys, key, StringComparer.Ordinal);
            if (status < 0)
            {
                c.Error(q + ".status", $"unknown status '{key}' (not in common/statuses.json)");
                status = -1;
            }
        }
        double magnitude = 0;
        if (status >= 0 && statuses![status].Kind == StatusKind.Blind)
        {
            if (magnitudeJson != null)
                c.Error(q + ".magnitude", $"blind status '{key}' takes no magnitude (its sight and reach are in common/statuses.json)");
        }
        else if (status >= 0 && statuses![status].Kind is StatusKind.Stealthed or StatusKind.Revealed)
        {
            // M4-5: stealth and reveal are on or off.
            if (magnitudeJson != null)
                c.Error(q + ".magnitude", $"{DataLimits.StatusKindIds[(int)statuses[status].Kind]} status '{key}' takes no magnitude (it is on or off)");
        }
        else if (statusKeys == null && magnitudeJson == null)
        {
            // M4-H3: common/statuses.json failed, so whether this status takes a magnitude is unknown; that file's error says
            // why (a missing magnitude here was a second, misleading error for a blind or stealth status).
        }
        else
        {
            magnitude = c.Pos(magnitudeJson, q + ".magnitude");
            if (status >= 0 && magnitude > 0)
            {
                StatusKind sk = statuses![status].Kind;
                if (sk == StatusKind.DamageOverTime && magnitude != Math.Floor(magnitude))
                {
                    c.Error(q + ".magnitude", $"{magnitude} is not a whole number (damage per second of '{key}')");
                    magnitude = 0;
                }
                else if (sk == StatusKind.Slow && !(magnitude < 1))
                {
                    c.Error(q + ".magnitude", $"{magnitude} must be below 1 (the fraction of speed '{key}' takes away)");
                    magnitude = 0;
                }
                else if (sk == StatusKind.Regenerating && magnitude > DataLimits.MaxRegenPerSecond)
                {
                    // M7-1: HP per second, as the faction regen's rate.
                    c.Error(q + ".magnitude", $"{magnitude} HP/s is above the maximum {DataLimits.MaxRegenPerSecond} HP/s (regenerating '{key}')");
                    magnitude = 0;
                }
                else if (sk == StatusKind.Regenerating && !IsOnRegenStep(magnitude))
                {
                    // M7-H1 (BUG-1166): off the step a float magnitude rounded unlike the same faction rate; refused as there.
                    c.Error(q + ".magnitude", $"{OffRegenStep(magnitude)} (regenerating '{key}')");
                    magnitude = 0;
                }
                else if (sk == StatusKind.Regenerating && RegenPerTick(magnitude) < 1)
                {
                    c.Error(q + ".magnitude", $"{magnitude} HP/s rounds to 0 (regenerating '{key}'; the step is {RegenStep} HP/s)");
                    magnitude = 0;
                }
                // M4-4b-3a: a frenzied magnitude is any fraction above 0 (the attack-speed increase; 0.5 = +50 %).
            }
        }
        magnitudeOut = (float)magnitude;
    }

    private static void Unused(Checker c, string path, string kind) => c.Error(path, $"a '{kind}' effect has no such field");

    /// <summary>Whether <paramref name="list"/> has at least one effect and every one is a <c>spawn</c> (BUG-0452: such a summon reads no <c>affects</c>).</summary>
    private static bool OnlySpawns(List<AbilityEffectJson?>? list)
    {
        if (list == null || list.Count == 0) return false;
        foreach (AbilityEffectJson? e in list)
            if (e?.Kind != DataLimits.AbilityEffectKindIds[(int)AbilityEffectKind.Spawn]) return false;
        return true;
    }

    /// <summary>
    /// A required spelling from <paramref name="ids"/> (its index), or -1 after one error: "not supported yet" for a
    /// spelling in <paramref name="planned"/> (a docs/02 kind the sim doesn't run yet), else unknown.
    /// </summary>
    private static int KindOf(Checker c, string? value, string path, ImmutableArray<string> ids, ImmutableArray<string> planned)
    {
        string key = c.Text(value, path);
        if (key.Length == 0) return -1;
        int k = ids.IndexOf(key);
        if (k >= 0) return k;
        if (planned.IndexOf(key) >= 0)
            c.Error(path, $"'{key}' is not supported yet (supported: {string.Join(", ", ids)})");
        else
            c.Error(path, $"unknown value '{key}' (expected one of {string.Join(", ", ids)})");
        return -1;
    }

    /// <summary>The entries of <paramref name="list"/> with a valid id, a repeat being an error at its second definition; <paramref name="sorted"/> their ids in ordinal order.</summary>
    private static int[] AcceptIds<T>(Checker c, List<T?>? list, string path, Func<T?, string?> idOf, out string[] sorted) where T : class
    {
        var accepted = new List<int>();
        var keys = new List<string>();
        for (int i = 0; list != null && i < list.Count; i++)
        {
            string id = c.Id(idOf(list[i]), $"{path}[{i}].id");
            if (id.Length == 0) continue;
            if (keys.Contains(id))
            {
                c.Error($"{path}[{i}].id", $"duplicate id '{id}'");
                continue;
            }
            keys.Add(id);
            accepted.Add(i);
        }
        sorted = keys.ToArray();
        Array.Sort(sorted, StringComparer.Ordinal);
        return accepted.ToArray();
    }

    /// <summary>
    /// M4-4a: each unit's <c>abilities</c> list becomes <see cref="UnitDef.Abilities"/>, in file order. One error at the
    /// entry for an unknown id, another faction's ability, or a repeat; one at the list for more than
    /// <see cref="DataLimits.MaxUnitAbilities"/>.
    /// </summary>
    private static void ResolveUnitAbilities(Checker c, string[] folders, UnitFileJson?[] unitFiles, List<(int Faction, int Index)> accepted,
        KeyIndex unitKeys, UnitDef[] units, AbilityDef[] abilities)
    {
        var table = new string[abilities.Length];
        for (int k = 0; k < abilities.Length; k++) table[k] = abilities[k].Key;
        var keys = new KeyIndex(table);
        foreach ((int f, int i) in accepted)
        {
            UnitJson json = unitFiles[f]!.Units![i]!;
            if (json.Abilities == null) continue;
            UnitDef u = units[unitKeys.IdOf(json.Id!)];
            if (u == null) continue;
            c.CurrentFile = $"factions/{folders[f]}/units.json";
            string p = $"units[{i}].abilities";
            if (json.Abilities.Count > DataLimits.MaxUnitAbilities)
                c.Error(p, $"{u.Key}: {json.Abilities.Count} abilities, above the maximum {DataLimits.MaxUnitAbilities}");
            var ids = ImmutableArray.CreateBuilder<int>(json.Abilities.Count);
            for (int k = 0; k < json.Abilities.Count; k++)
            {
                string q = $"{p}[{k}]";
                string key = c.Id(json.Abilities[k], q);
                if (key.Length == 0) continue;
                int a = keys.IdOf(key);
                if (a < 0)
                    c.Error(q, $"unknown ability '{key}' (not in any abilities.json)");
                else if (abilities[a].Faction != u.Faction)
                    c.Error(q, $"ability '{key}' belongs to faction '{folders[abilities[a].Faction]}', not '{folders[f]}'");
                else if (ids.Contains(a))
                    c.Error(q, $"ability '{key}' is listed twice");
                else
                    ids.Add(a);
            }
            u.Abilities = ids.ToImmutable();
        }
    }
}
