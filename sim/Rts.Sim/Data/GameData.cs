using System;
using System.Collections.Immutable;
using Rts.Sim.Determinism;

namespace Rts.Sim.Data;

/// <summary>All loaded definitions, immutable, indexed by dense int ids. Build it with <see cref="DataLoader.LoadAll"/>.</summary>
/// <remarks>
/// Tick code indexes the arrays by id. The string lookups (<see cref="FindUnit"/>, <see cref="FindFaction"/>, <see cref="FindResource"/>, <see cref="FindBuilding"/>)
/// are for load time, commands from tests/UI, and tooling: they binary-search the sorted key arrays.
/// </remarks>
public sealed class GameData
{
    internal GameData()
    {
    }

    /// <summary>Damage type × armor class table.</summary>
    public required DamageTable DamageTable { get; init; }
    /// <summary>Global economy rules.</summary>
    public required RulesDef Rules { get; init; }
    /// <summary>Factions, indexed by faction id (M7-3: the order of <c>common/factions.json</c>, append-only).</summary>
    public required ImmutableArray<FactionDef> Factions { get; init; }
    /// <summary>Unit types of every faction, indexed by unit id (M7-3: faction by faction in faction order, ordinal order of the string ids within a faction).</summary>
    public required ImmutableArray<UnitDef> Units { get; init; }
    /// <summary>Resource node types (trees, gold mines), indexed by resource type id (ordinal order of their string ids). The loader always sets it; empty only for hand-built data.</summary>
    public ImmutableArray<ResourceDef> Resources { get; init; } = ImmutableArray<ResourceDef>.Empty;
    /// <summary>Projectile types of <c>common/projectiles.json</c> (M4-2b), indexed by id (ordinal order of their string ids); what <see cref="AttackDef.ProjectileTypeId"/> indexes. The loader always sets it; empty only for hand-built data.</summary>
    public ImmutableArray<ProjectileDef> Projectiles { get; init; } = ImmutableArray<ProjectileDef>.Empty;
    /// <summary>Building types of every faction, indexed by building id (M7-3: faction by faction in faction order, ordinal within a faction). The loader always sets it; empty only for hand-built data.</summary>
    public ImmutableArray<BuildingDef> Buildings { get; init; } = ImmutableArray<BuildingDef>.Empty;
    /// <summary>Per building type id, the unit type ids it trains (whose <see cref="UnitDef.TrainedAtTypeId"/> names it), ascending; built at load (M3-4). Empty for hand-built data.</summary>
    /// <remarks>Derived from the units' <see cref="UnitDef.TrainedAtTypeId"/>, which <see cref="ContentHash"/> covers.</remarks>
    public ImmutableArray<ImmutableArray<int>> Trains { get; init; } = ImmutableArray<ImmutableArray<int>>.Empty;

    /// <summary>M7-7 (Request 48): the load unit type <paramref name="unitType"/> carries a trip: its own <c>carry</c>, else <c>rules.json</c> <c>workerCarry</c>.</summary>
    public int CarryOf(int unitType) => Units[unitType].Carry > 0 ? Units[unitType].Carry : Rules.WorkerCarry;

    /// <summary>The unit type ids building type <paramref name="buildingTypeId"/> trains, ascending (locked ones included: <c>World.CanTrain</c> says which can be queued now); empty for an unknown type.</summary>
    public ImmutableArray<int> UnitsTrainedAt(int buildingTypeId) =>
        (uint)buildingTypeId < (uint)Trains.Length ? Trains[buildingTypeId] : ImmutableArray<int>.Empty;

    /// <summary>Techs of <c>common/techs.json</c> and every faction's <c>techs.json</c>, indexed by tech id (M7-3b: the common file's first, then faction by faction in faction order, ordinal within each file), M3-5. Empty for hand-built data.</summary>
    public ImmutableArray<TechDef> Techs { get; init; } = ImmutableArray<TechDef>.Empty;

    /// <summary>Every status type (<c>common/statuses.json</c>, M4-4a), indexed by status id (ordinal order of the string ids).</summary>
    public ImmutableArray<StatusDef> Statuses { get; init; } = ImmutableArray<StatusDef>.Empty;

    /// <summary>Every ability of every faction (<c>factions/&lt;id&gt;/abilities.json</c>, M4-4a), indexed by ability id (M7-3b: faction by faction in faction order, ordinal within a faction).</summary>
    public ImmutableArray<AbilityDef> Abilities { get; init; } = ImmutableArray<AbilityDef>.Empty;

    /// <summary>
    /// Per faction id, its <c>ai.json</c> (M5-1): difficulties, build order, compositions, attack and retreat thresholds. The
    /// loader always sets one per faction; empty for hand-built data. In <see cref="ContentHash"/> since M5-3 (every field).
    /// </summary>
    public ImmutableArray<AiDef> Ai { get; init; } = ImmutableArray<AiDef>.Empty;

    /// <summary>
    /// The AI's generic tunables (<c>common/rules.json</c> <c>ai</c>, M5-2): gold share, house margin, placement search and
    /// spacing, expansion reach; M5-3's scout, rally and wave knobs. In <see cref="ContentHash"/> since M5-3; all zero for hand-built data.
    /// </summary>
    public AiRulesDef AiRules { get; init; } = new();

    /// <summary>
    /// M6-S7: the hand-made maps of <c>maps/*.json</c> in file order (the files' names in ordinal order), each checked against
    /// the generator's start contract; empty without the folder (and for hand-built data). In <see cref="ContentHash"/>
    /// (every field, the count and the order) when there is one: data without maps hashes as before.
    /// </summary>
    public ImmutableArray<MapDef> Maps { get; init; } = ImmutableArray<MapDef>.Empty;

    /// <summary>Per building type id, the tech ids it researches (a tech of its slot, common or of its faction), ascending; built at load (M3-5). Empty for hand-built data.</summary>
    /// <remarks>Derived from the techs' slot and faction and the buildings', which <see cref="ContentHash"/> covers.</remarks>
    public ImmutableArray<ImmutableArray<int>> Research { get; init; } = ImmutableArray<ImmutableArray<int>>.Empty;

    /// <summary>Every tag any unit carries, ordinal order, de-duplicated: the ids <see cref="TechEffect.Tags"/> index. Derived from the units.</summary>
    public ImmutableArray<string> UnitTags { get; init; } = ImmutableArray<string>.Empty;

    /// <summary>Tech ids of <see cref="DataLimits.AgeTechIds"/>, in order (entry k researched = Age k + 2). Empty for hand-built data.</summary>
    public ImmutableArray<int> AgeTechs { get; init; } = ImmutableArray<int>.Empty;

    /// <summary>The tech ids building type <paramref name="buildingTypeId"/> researches, ascending (<c>World.CanResearch</c> says which can be queued now); empty for an unknown type.</summary>
    public ImmutableArray<int> TechsResearchableAt(int buildingTypeId) =>
        (uint)buildingTypeId < (uint)Research.Length ? Research[buildingTypeId] : ImmutableArray<int>.Empty;

    /// <summary>Stable 64-bit hash of every field of every definition, in id order; replays store it and refuse to play on other data.</summary>
    /// <remarks>
    /// FNV-1a through <see cref="StateHasher"/>, strings char by char, so it is the same in every
    /// process. Display text is included: a replay is tied to the exact data it was recorded with.
    /// A new field on any def must be added here (DataContentHashTests changes every field in turn).
    /// </remarks>
    public ulong ContentHash()
    {
        var h = new StateHasher();
        DamageTable t = DamageTable;
        AddAll(ref h, t.ArmorClassKeys);
        AddAll(ref h, t.ArmorClassNames);
        AddAll(ref h, t.DamageTypeKeys);
        AddAll(ref h, t.DamageTypeNames);
        h.Add(t.IgnoresArmor.Length);
        foreach (bool b in t.IgnoresArmor) h.Add(b);
        AddAll(ref h, t.Multipliers);

        RulesDef r = Rules;
        h.Add(r.StartingResources.Length); // M6-S6: the presets in file order, every field
        foreach (StartingResourcesDef s in r.StartingResources)
        {
            h.Add(s.Key);
            h.Add(s.DisplayName);
            h.Add(s.Description);
            h.Add(s.Gold);
            h.Add(s.Wood);
            h.Add(s.AiSpendAbove); // BUG-1050
        }
        h.Add(r.StartingWorkers);
        h.Add(r.HalfPopCap);
        h.Add(r.WorkerCarry);
        h.Add(r.GoldPerTick);
        h.Add(r.WoodPerTick);
        h.Add(r.StartMineCount);
        h.Add(r.StartMineGold);
        h.Add(r.ExpansionMineCount);
        h.Add(r.ExpansionMineGold);
        h.Add(r.TreeWood);
        h.Add(r.NodeSearchRadius);
        h.Add(r.RepairRateFactor);
        h.Add(r.RepairCostFactor);
        h.Add(r.BuildingSight); // M4-3a
        h.Add(r.StealthProximity); // M4-5
        h.Add(r.RevealTicks);
        // M6-S9: the gather overlap only when on (a marker, then the value), so data without it hashes as before (M8-1's pattern).
        if (r.GatherOverlap != 0f)
        {
            h.Add(1);
            h.Add(r.GatherOverlap);
        }
        // M6-S13: the draw rule's wait only when the block is there (a marker, then the ticks), so data without it hashes as before.
        if (r.DrawAfterTicks != 0)
        {
            h.Add(2);
            h.Add(r.DrawAfterTicks);
        }

        h.Add(Factions.Length);
        foreach (FactionDef f in Factions)
        {
            h.Add(f.Id);
            h.Add(f.Key);
            h.Add(f.DisplayName);
            h.Add(f.Description);
            h.Add(f.BonusDisplayName);
            h.Add(f.BonusDescription);
            h.Add(f.GoldName);
            h.Add(f.WoodName);
            h.Add((ulong)f.PrimaryColor);
            h.Add((ulong)f.SecondaryColor);
            h.Add((ulong)f.AccentColor);
            h.Add(f.Units.Length);
            foreach (int id in f.Units) h.Add(id);
            h.Add(f.RegenPerTick); // M7-1
            h.Add(f.RegenDelayTicks);
            // M8-1: the forest stealth only when the file carries it (a marker, then every field), so data without it hashes
            // as before; any field away from its default counts, so each one moves the hash on its own.
            if (f.ForestStealthStatus >= 0 || f.ForestStealthDelayTicks != 0 || f.ForestStealthExceptSlots != 0)
            {
                h.Add(1);
                h.Add(f.ForestStealthStatus);
                h.Add(f.ForestStealthDelayTicks);
                h.Add(f.ForestStealthExceptSlots);
            }
        }

        h.Add(Units.Length);
        foreach (UnitDef u in Units)
        {
            h.Add(u.Id);
            h.Add(u.Key);
            h.Add(u.Faction);
            h.Add((int)u.Slot);
            h.Add(u.DisplayName);
            h.Add(u.Description);
            h.Add(u.Model);
            h.Add(u.Hp);
            h.Add(u.Armor);
            h.Add(u.ArmorClass);
            AddAttack(ref h, u.Attack);
            h.Add(u.SpeedPerTick);
            h.Add(u.Sight);
            h.Add(u.Radius);
            h.Add(u.CostGold);
            h.Add(u.CostWood);
            h.Add(u.HalfPop);
            h.Add(u.TrainTicks);
            h.Add(u.TrainedAt);
            h.Add(u.TrainedAtTypeId);
            AddAll(ref h, u.Requires);
            AddAll(ref h, u.RequiresTechs);
            AddAll(ref h, u.RequiresBuildings);
            AddAll(ref h, u.Tags);
            AddAll(ref h, u.Abilities); // M4-4a
            // M4-4b-3a: the passives, every field, and the per-trigger indices.
            int passives = u.Passives.IsDefault ? 0 : u.Passives.Length;
            h.Add(passives);
            for (int k = 0; k < passives; k++)
            {
                UnitPassive ps = u.Passives[k];
                h.Add((int)ps.Trigger);
                h.Add(ps.HpFraction);
                h.Add(ps.Status);
                h.Add(ps.Magnitude);
                h.Add(ps.DurationTicks);
                h.Add(ps.Radius);
                AddAll(ref h, ps.Units);
                // M8-3: the pack's two fields only when set (a nearbyOwn passive), so the passives that ship hash as before.
                if (ps.DamageBonus != 0f || ps.MaxStacks != 0)
                {
                    h.Add(3);
                    h.Add(ps.DamageBonus);
                    h.Add(ps.MaxStacks);
                }
            }
            h.Add(u.BelowHpPassive);
            h.Add(u.DeathPassive);
            h.Add(u.Detector); // M4-5
            h.Add(u.Scale); // M7-1
            // M7-2: only away from the default, so data without packs or onHit passives hashes as before (the golden's
            // header data hash holds). The onHit entry itself is hashed with the passives above.
            if (u.SpawnCount != 1) h.Add(u.SpawnCount);
            if (u.HitPassive >= 0) h.Add(u.HitPassive);
            // M7-7 (Request 48): only when the file carries it (a marker, then the value), so data without it hashes as before.
            if (u.Carry > 0)
            {
                h.Add(1);
                h.Add(u.Carry);
            }
            // M8-2: the stand-still stealth only when the file carries it (a marker of its own, then both fields), so data
            // without it hashes as before; either field away from its default counts, so each moves the hash on its own.
            if (u.StillStealthStatus >= 0 || u.StillStealthDelayTicks != 0)
            {
                h.Add(2);
                h.Add(u.StillStealthStatus);
                h.Add(u.StillStealthDelayTicks);
            }
            // M8-3: the nearbyOwn index only when set (a marker of its own, then the index); the entry is hashed above.
            if (u.NearbyPassive >= 0)
            {
                h.Add(3);
                h.Add(u.NearbyPassive);
            }
            // M8-4 (Request 56 G4): the limit only when set (a marker of its own, then the value), so data without it hashes
            // as before.
            if (u.MaxAlive != 0)
            {
                h.Add(4);
                h.Add(u.MaxAlive);
            }
        }

        h.Add(Resources.Length);
        foreach (ResourceDef d in Resources)
        {
            h.Add(d.Id);
            h.Add(d.Key);
            h.Add(d.DisplayName);
            h.Add(d.Description);
            h.Add((int)d.Resource);
            h.Add(d.FootprintWidth);
            h.Add(d.FootprintHeight);
        }

        // M4-2b: the projectile types. Hand-built data has none and adds one word, as an empty list always did.
        h.Add(Projectiles.Length);
        foreach (ProjectileDef p in Projectiles)
        {
            h.Add(p.Id);
            h.Add(p.Key);
            h.Add((int)p.Kind);
            h.Add(p.SpeedPerTick);
            h.Add(p.HitTolerance);
            h.Add(p.LeadSpeedPerTick);
        }

        h.Add(Buildings.Length);
        foreach (BuildingDef b in Buildings)
        {
            h.Add(b.Id);
            h.Add(b.Key);
            h.Add(b.Faction);
            h.Add((int)b.Slot);
            h.Add(b.DisplayName);
            h.Add(b.Description);
            h.Add(b.FootprintWidth);
            h.Add(b.FootprintHeight);
            h.Add(b.Hp);
            h.Add(b.Armor);
            h.Add(b.CostGold);
            h.Add(b.CostWood);
            h.Add(b.BuildTicks);
            h.Add(b.HalfPopProvided);
            h.Add(b.DropOff);
            AddAll(ref h, b.Requires);
            AddAll(ref h, b.RequiresTechs);
            AddAll(ref h, b.RequiresBuildings);
            h.Add(b.Sight); // M4-3a
            // M4-3b: a flag, then the attack's fields when it has one; then the detector radius.
            h.Add(b.Attack != null);
            if (b.Attack != null) AddAttack(ref h, b.Attack);
            h.Add(b.Detector);
            // M7-4: only away from the default, so data without a building scale hashes as before (the golden's header holds).
            if (b.Scale != 1f) h.Add(b.Scale);
        }

        h.Add(Techs.Length);
        foreach (TechDef tech in Techs)
        {
            h.Add(tech.Id);
            h.Add(tech.Key);
            h.Add(tech.Faction);
            h.Add(tech.DisplayName);
            h.Add(tech.Description);
            h.Add((int)tech.ResearchedAtSlot);
            h.Add(tech.CostGold);
            h.Add(tech.CostWood);
            h.Add(tech.ResearchTicks);
            AddAll(ref h, tech.Requires);
            AddAll(ref h, tech.RequiresTechs);
            AddAll(ref h, tech.RequiresBuildings);
            AddAll(ref h, tech.RequiresAnyOf);
            h.Add(tech.RequiresAnyOfCount);
            AddAll(ref h, tech.RequiresAnyOfSlots);
            h.Add(tech.Effects.Length);
            foreach (TechEffect e in tech.Effects)
            {
                h.Add((int)e.Stat);
                h.Add(e.Amount);
                h.Add(e.AttackType);
                AddAll(ref h, e.Tags);
                AddAll(ref h, e.Units);
                h.Add(e.Siege);
                // M7-4: a statusDuration effect's statuses, only on that stat (no shipped tech has one).
                if (e.Stat == TechStat.StatusDuration || !e.Statuses.IsDefaultOrEmpty) AddAll(ref h, e.Statuses);
            }
        }
        // M4-4a: the status types and the abilities. Hand-built data has none and adds two words.
        h.Add(Statuses.Length);
        foreach (StatusDef st in Statuses)
        {
            h.Add(st.Id);
            h.Add(st.Key);
            h.Add(st.DisplayName);
            h.Add(st.Description);
            h.Add((int)st.Kind);
            h.Add(st.DamageType);
            h.Add(st.Sight); // M4-4b-2
            h.Add(st.Reach);
            h.Add(st.StateHashId); // M7-1
            // M7-4: only away from the defaults, so data without them hashes as before (the golden's header holds).
            if (st.DamageBonus != 0f) h.Add(st.DamageBonus);
            if (st.OnEndStatus >= 0 || st.OnEndMagnitude != 0f || st.OnEndTicks != 0)
            {
                h.Add(st.OnEndStatus);
                h.Add(st.OnEndMagnitude);
                h.Add(st.OnEndTicks);
            }
        }
        h.Add(Abilities.Length);
        foreach (AbilityDef a in Abilities)
        {
            h.Add(a.Id);
            h.Add(a.Key);
            h.Add(a.Faction);
            h.Add(a.DisplayName);
            h.Add(a.Description);
            h.Add((int)a.Kind);
            h.Add(a.Range);
            h.Add(a.Radius);
            h.Add(a.CastTicks);
            h.Add(a.CooldownTicks);
            h.Add(a.DurationTicks);
            h.Add((int)a.Affects);
            h.Add(a.HitsBuildings);
            h.Add(a.ZoneEffect); // M4-4b-2
            h.Add(a.Effects.Length);
            foreach (AbilityEffect e in a.Effects)
            {
                h.Add((int)e.Kind);
                h.Add(e.DamageType);
                h.Add(e.Amount);
                h.Add(e.Status);
                h.Add(e.Magnitude);
                h.Add(e.DurationTicks);
                h.Add(e.Buildings);
                h.Add(e.FriendlyFire);
                // M4-4b-2: a zone's vision flag and statuses (empty on every other kind).
                h.Add(e.BlocksVision);
                int zs = e.ZoneStatuses.IsDefault ? 0 : e.ZoneStatuses.Length;
                h.Add(zs);
                for (int k = 0; k < zs; k++)
                {
                    h.Add(e.ZoneStatuses[k].Status);
                    h.Add(e.ZoneStatuses[k].Magnitude);
                    h.Add(e.ZoneStatuses[k].DurationTicks);
                }
                // M4-4b-3b: a spawn effect's unit, count and lifetime, only on that kind, so data without one hashes as before.
                if (e.Kind == AbilityEffectKind.Spawn)
                {
                    h.Add(e.Unit);
                    h.Add(e.Count);
                    h.Add(e.LifetimeTicks);
                }
                // M8-5: a teleport's excepted slots, only on that kind (no shipped ability has one, so the shipped hash holds).
                if (e.Kind == AbilityEffectKind.Teleport) h.Add(e.ExceptSlots);
            }
            // M8-6 (Request 56 G7): the requirements only when the file names one (a marker, then the ids as written and
            // resolved), so data without them (or with an empty list) hashes as before.
            if (!a.Requires.IsDefaultOrEmpty || a.HasRequirement)
            {
                h.Add(6);
                AddAll(ref h, a.Requires);
                AddAll(ref h, a.RequiresTechs);
                AddAll(ref h, a.RequiresBuildings);
            }
        }
        AddAi(ref h);
        if (!Maps.IsDefaultOrEmpty) AddMaps(ref h); // M6-S7: data without maps hashes as before
        return h.Value;
    }

    /// <summary>
    /// M5-3: every field of <c>rules.json</c> <c>ai</c> and of every faction's <c>ai.json</c> (a replay with an AI seat was
    /// played by that data; playback runs no AI, but the recording is tied to it like any other data).
    /// </summary>
    /// <summary>M6-S14: the hash's marker before <see cref="AiRulesDef.MinWorkers"/> (written only when it is not 1): negative, so it is never a counter-table length (-1 or more).</summary>
    private const int MinWorkersMarker = -14;

    private void AddAi(ref StateHasher h)
    {
        AiRulesDef r = AiRules;
        h.Add(r.GoldShare);
        h.Add(r.HouseHalfPopMargin);
        h.Add(r.PlacementSearchCells);
        h.Add(r.SpacingCells);
        h.Add(r.ExpandReachCells);
        h.Add(r.ScoutAfterTicks);
        h.Add(r.ScoutRadius);
        h.Add(r.ScoutReach);
        h.Add(r.ScoutGrid);
        h.Add(r.RallyDistance);
        h.Add(r.RallyReach);
        h.Add(r.WaveCooldownTicks);
        h.Add(r.DefendRadius); // M5-4b
        h.Add(r.DefendForTicks);
        h.Add(r.WorkerFleeRadius);
        h.Add(r.CastMinTargets); // M5-4c
        h.Add(r.DefendRatio); // M5-4f
        h.Add(r.DefendMinValue);
        h.Add(r.RecallHallHp);
        h.Add(r.ReserveShift); // M5-4g
        h.Add(r.ReserveArmyShare); // M5-4g, BUG-1021
        h.Add(r.GatherReach); // M6-S5, BUG-1045
        h.Add(r.ScoutReplacements); // M6-SH1, BUG-1052
        h.Add(r.SpendDownQueue); // M6-SH1, BUG-1051
        h.Add(r.HuntMemoryTicks); // M5-4d
        h.Add(r.FocusReach); // M5-4c slice 2
        h.Add(r.CounterMemoryTicks); // M5-9a
        h.Add(r.StarvedWaveAfterTicks); // M5-9a round 2
        h.Add(r.StarvedMinArmy);
        h.Add(r.FarExpandReach); // M5-9b
        // M6-S14 (BUG-1660): the worker floor, only when it is not 1 (a marker no counter-table length can be, then the
        // value): 1 is the M6-SH2 rule exactly, so data with the floor at 1 hashes as the data before M6-S14 did and plays
        // the same; the shipped 4 moves the hash once.
        if (r.MinWorkers != 1)
        {
            h.Add(MinWorkersMarker);
            h.Add(r.MinWorkers);
        }
        h.Add(r.CounterMasks.IsDefault ? -1 : r.CounterMasks.Length);
        if (!r.CounterMasks.IsDefault)
            foreach (byte mask in r.CounterMasks) h.Add((int)mask);
        h.Add(Ai.Length);
        foreach (AiDef a in Ai)
        {
            h.Add(a.Faction);
            h.Add(a.Difficulties.IsDefault ? -1 : a.Difficulties.Length);
            if (!a.Difficulties.IsDefault)
                foreach (AiDifficultyDef d in a.Difficulties)
                {
                    h.Add(d.ThinkTicks);
                    h.Add(d.BuildOrderSlackTicks);
                    h.Add(d.WaveSizeMultiplier);
                    h.Add(d.GatherBonus);
                    h.Add(d.FocusFire);
                    h.Add(d.PullBackWounded);
                    h.Add(d.UseAbilities);
                    h.Add(d.ExpandAfterTicks);
                    h.Add(d.CounterStrength); // M5-9a
                }
            // M5-8a: every opening, in file order (the order is the pick's index, so it is content too).
            h.Add(a.Openings.IsDefault ? -1 : a.Openings.Length);
            if (!a.Openings.IsDefault)
                foreach (AiOpening o in a.Openings) AddOpening(ref h, o);
            h.Add(a.RetreatHpFraction);
            h.Add(a.RetreatLossFraction);
        }
    }

    /// <summary>M6-S7: every field of every map, in file order (the order is the setup's list, so it is content too), the count first.</summary>
    private void AddMaps(ref StateHasher h)
    {
        h.Add(Maps.Length);
        foreach (MapDef m in Maps)
        {
            h.Add(m.Id);
            h.Add(m.Key);
            h.Add(m.DisplayName);
            h.Add(m.Description);
            h.Add(m.Players);
            h.Add(m.Size);
            h.Add(m.Levels.Length);
            foreach (byte level in m.Levels) h.Add((int)level);
            h.Add(m.Ramps.Length);
            foreach (MapRampDef r in m.Ramps)
            {
                h.Add(r.X);
                h.Add(r.Y);
                h.Add(r.Width);
                h.Add(r.Height);
                h.Add((int)r.Up);
            }
            h.Add(m.Starts.Length);
            foreach (int s in m.Starts) h.Add(s);
            h.Add(m.Nodes.Length);
            foreach (MapNodeDef n in m.Nodes)
            {
                h.Add(n.TypeId);
                h.Add(n.Cell);
                h.Add(n.Amount);
            }
            h.Add(m.ForestCount);
        }
    }

    /// <summary>M5-8a: every field of an AI opening (its id and names too: a stats screen shows them).</summary>
    private static void AddOpening(ref StateHasher h, AiOpening o)
    {
        h.Add(o.Id ?? "");
        h.Add(o.DisplayName ?? "");
        h.Add(o.Description ?? "");
        AddSteps(ref h, o.BuildOrder);
        h.Add(o.Compositions.IsDefault ? -1 : o.Compositions.Length);
        if (!o.Compositions.IsDefault)
            foreach (AiComposition c in o.Compositions)
            {
                h.Add(c.Age);
                AddAll(ref h, c.Units);
                h.Add(c.Weights.IsDefault ? -1 : c.Weights.Length);
                if (!c.Weights.IsDefault) foreach (float w in c.Weights) h.Add(w);
            }
        h.Add(o.AttackMinHalfPop);
        h.Add(o.AttackMinCost);
        // M7-6: only when the file carries it, so data without it hashes as before (the golden's header holds).
        if (o.ReserveArmyShare is float share)
        {
            h.Add(1);
            h.Add(share);
        }
        // M7-9 (Request 59): only when the file carries buildOrders (a marker 2, a bit per difficulty with an entry, then each
        // entry's id and steps in difficulty order), so data without the field hashes as before (the golden's header holds)
        // and the JSON key order never matters.
        int mask = 0;
        for (int k = 0; k < DataLimits.AiDifficultyIds.Length; k++)
            if (AiOpening.HasEntry(o.BuildOrders, k)) mask |= 1 << k;
        if (mask != 0)
        {
            h.Add(2);
            h.Add(mask);
            for (int k = 0; k < DataLimits.AiDifficultyIds.Length; k++)
            {
                if ((mask & (1 << k)) == 0) continue;
                h.Add(DataLimits.AiDifficultyIds[k]);
                AddSteps(ref h, o.BuildOrders[k]);
            }
        }
    }

    /// <summary>A build order's count, then every step's fields in file order (the order is behaviour, so it is content too).</summary>
    private static void AddSteps(ref StateHasher h, ImmutableArray<AiStep> steps)
    {
        h.Add(steps.IsDefault ? -1 : steps.Length);
        if (steps.IsDefault) return;
        foreach (AiStep s in steps)
        {
            h.Add((int)s.Trigger);
            h.Add(s.At);
            h.Add((int)s.Action);
            h.Add(s.Target);
            h.Add(s.TargetKey ?? "");
            h.Add(s.Count);
            // M7-8 (Request 55): only when one is true (a marker, then both as bits), so a build order without them,
            // or with them written false, hashes as before (the golden's header holds).
            if (s.ThroughReserve || s.NoReserve)
            {
                h.Add(5);
                h.Add((s.ThroughReserve ? 1 : 0) | (s.NoReserve ? 2 : 0));
            }
        }
    }

    /// <summary>Every field of an attack (a unit's, or since M4-3b a building's).</summary>
    private static void AddAttack(ref StateHasher h, AttackDef a)
    {
        h.Add(a.Value);
        h.Add(a.DamageType);
        h.Add(a.CooldownTicks);
        h.Add(a.WindupTicks);
        h.Add(a.Range);
        h.Add(a.MinRange);
        h.Add(a.Splash);
        h.Add(a.FriendlyFire);
        h.Add(a.Projectile);
        h.Add(a.ProjectileTypeId);
        h.Add((int)a.Targets);
        AddAll(ref h, a.BonusVs);
        // M8-3: only when set (a marker, then the value), so an attack without it hashes as before.
        if (a.FromStealthBonus != 0f)
        {
            h.Add(4);
            h.Add(a.FromStealthBonus);
        }
    }

    private static void AddAll(ref StateHasher h, ImmutableArray<int> items)
    {
        h.Add(items.IsDefault ? -1 : items.Length);
        if (items.IsDefault) return;
        foreach (int i in items) h.Add(i);
    }

    private static void AddAll(ref StateHasher h, ImmutableArray<string> items)
    {
        h.Add(items.Length);
        foreach (string s in items) h.Add(s);
    }

    private static void AddAll(ref StateHasher h, ImmutableArray<float> items)
    {
        h.Add(items.Length);
        foreach (float f in items) h.Add(f);
    }

    /// <summary>
    /// M8-1: whether any faction has the forest-stealth bonus (<see cref="FactionDef.HasForestStealth"/>). With one, every
    /// world on this data keeps, hashes and saves the forest's per-unit state; without, none exists (docs/03 "Implementation (M8-1)").
    /// </summary>
    public bool AnyForestStealth()
    {
        foreach (FactionDef f in Factions)
            if (f.HasForestStealth) return true;
        return false;
    }

    /// <summary>
    /// M8-2: whether any unit type carries the stand-still stealth (<see cref="UnitDef.HasStillStealth"/>). With one, every
    /// world on this data keeps, hashes and saves its per-unit state; without, none exists (docs/03 "Implementation (M8-2)").
    /// </summary>
    public bool AnyStillStealth()
    {
        foreach (UnitDef u in Units)
            if (u.HasStillStealth) return true;
        return false;
    }

    /// <summary>
    /// M8-3: whether any unit type's hits carry a damage factor of their own: an <c>attack.fromStealthBonus</c> or a
    /// <c>nearbyOwn</c> passive. Without one, a hit's factor is the status factor alone after one flag test
    /// (docs/03 "Implementation (M8-3)"). Nothing is stored either way.
    /// </summary>
    public bool AnyHitBonus()
    {
        foreach (UnitDef u in Units)
            if (u.Attack.FromStealthBonus > 0f || u.NearbyPassive >= 0) return true;
        return false;
    }

    /// <summary>Unit id for a string id, or -1.</summary>
    public int FindUnit(string key) => Find(Units, static u => u.Key, key);

    /// <summary>Resource type id for a string id, or -1.</summary>
    public int FindResource(string key) => Find(Resources, static r => r.Key, key);

    /// <summary>Projectile type id for a string id, or -1.</summary>
    public int FindProjectile(string key) => Find(Projectiles, static p => p.Key, key);

    /// <summary>Building type id for a string id, or -1.</summary>
    public int FindBuilding(string key) => Find(Buildings, static b => b.Key, key);

    /// <summary>Tech id for a string id, or -1.</summary>
    public int FindTech(string key) => Find(Techs, static t => t.Key, key);

    /// <summary>Status id for a string id, or -1 (M4-4a).</summary>
    public int FindStatus(string key) => Find(Statuses, static x => x.Key, key);

    /// <summary>Ability id for a string id, or -1 (M4-4a).</summary>
    public int FindAbility(string key) => Find(Abilities, static x => x.Key, key);

    /// <summary>M6-S7: the index in <see cref="Maps"/> of the map with id <paramref name="key"/>, or -1 (a walk in file order: the list is short and read at match setup only).</summary>
    public int FindMap(string key)
    {
        for (int i = 0; i < Maps.Length; i++)
            if (string.Equals(Maps[i].Key, key, StringComparison.Ordinal)) return i;
        return -1;
    }

    /// <summary>Faction id for a string id, or -1.</summary>
    public int FindFaction(string key) => Find(Factions, static f => f.Key, key);

    // A walk, not a binary search (M7-3): unit types, buildings and factions are in faction order, ordinal only within a
    // faction (common/factions.json), so no table is safely sorted by its keys. Lookups by string id are setup-time and test
    // calls (the tables are tens of entries); the sim's hot paths use ids.
    private static int Find<T>(ImmutableArray<T> items, Func<T, string> keyOf, string key)
    {
        for (int i = 0; i < items.Length; i++)
            if (string.Equals(keyOf(items[i]), key, StringComparison.Ordinal)) return i;
        return -1;
    }
}
