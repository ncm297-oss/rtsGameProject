using System;
using System.Collections.Immutable;
using System.Numerics;
using Rts.Sim.Combat;
using Rts.Sim.Data;
using Rts.Sim.Determinism;
using Rts.Sim.Economy;
using Rts.Sim.Entities;
using Rts.Sim.Map;
using Rts.Sim.Pathfinding;
using Rts.Sim.Spatial;
using Rts.Sim.Vision;

namespace Rts.Sim;

/// <summary>All gameplay state of one match: terrain, entity stores, RNG streams, and the tick counter.</summary>
/// <remarks>Only systems run by <see cref="Simulation.Tick"/> may write it.</remarks>
public sealed partial class World
{
    private readonly SimRng[] _rngs;
    private readonly PlayerLedger _ledger;

    /// <summary>Creates an empty world sized from the config, with terrain generated from the seed's map stream.</summary>
    public World(SimConfig config) : this(config, null)
    {
    }

    /// <summary>Test seam: a world on a hand-made map (null generates one from the seed, as in a match).</summary>
    internal World(SimConfig config, Heightmap? map) : this(config, map, placeResources: true)
    {
    }

    /// <summary>
    /// The world on <paramref name="map"/> (null generates one from the seed). <paramref name="placeResources"/> false is a
    /// save's load (M6-S2): the stored map comes in, the placer doesn't run, so construction draws from no stream, and the
    /// load then reads every store (<see cref="ReadFrom"/>).
    /// </summary>
    private World(SimConfig config, Heightmap? map, bool placeResources)
    {
        config.Validate();
        Config = config;
        // M6-S1: the stats buffers too; M6-S6: every seat's gold and wood from the match's starting-resources preset.
        _ledger = new PlayerLedger(config.PlayerCount, config.Data, config.StatsSampleCapacity, config.StartingPreset);
        Techs = new TechState(config.PlayerCount, config.Data);
        // M5-4c slice 2: derived from the seats and the data (both in every save and replay header), never saved or hashed.
        GoldPerTickOf = GatherRates(config, config.Data.Rules.GoldPerTick);
        WoodPerTickOf = GatherRates(config, config.Data.Rules.WoodPerTick);
        InitRegen(config); // M7-1: World.Regen.cs
        Units = new UnitStore(config.UnitCapacity, _ledger, Techs);
        InitForestStealth(config); // M8-1: World.ForestStealth.cs (after the unit store, whose per-unit state it may allocate)
        InitStillStealth(config); // M8-2: World.StillStealth.cs (likewise)
        InitDraw(config); // M6-S13: World.Draw.cs
        _rngs = new SimRng[RngStream.Count(config.PlayerCount)];
        for (int i = 0; i < _rngs.Length; i++)
            _rngs[i] = new SimRng(config.Seed, (ulong)i);
        // M6-S7: a hand-made map (SimConfig.MapId) is built from its file, the generator not run, so a replay or save
        // rebuilds it from the id as it rebuilds a generated one from seed + params: both count as "generated" here.
        MapDef? file = map == null ? config.MapFile : null;
        HasGeneratedMap = map == null;
        Heightmap = map ?? file?.Terrain ?? MapGenerator.Generate(config.Map, ref _rngs[RngStream.MapGen]);
        NavGrid = new NavGrid(Heightmap);
        // Before resources: plateaus are terrain only (BUG-0097).
        Plateaus = new Plateaus(NavGrid);
        // Resources before the flow-field cache, so its step mask starts from the grid with them.
        // The placer draws from the map stream after the terrain did, and nothing when counts are 0.
        Resources = new ResourceStore(config.ResourceCapacity, NavGrid, config.Data);
        // M8-1: the forest stealth reads which cells hold a standing tree; kept only in a match that seats the bonus.
        if (AnyForestStealth) Resources.TrackWoodCells();
        if (placeResources)
            ResourcePlacement = file != null ? MapFile.Place(file, Resources, config.Data) // M6-S7: draws nothing
                : ResourcePlacer.Place(config.Map, NavGrid, Resources, config.Data, ref _rngs[RngStream.MapGen]);
        Buildings = new BuildingStore(config.BuildingCapacity, NavGrid, config.Data, _ledger);
        SiteWorkers = new int[config.BuildingCapacity];
        DropOffSites = new int[config.BuildingCapacity];
        PushedUnits = new int[config.UnitCapacity];
        SpawnCacheCleared = new bool[Plateaus.Count];
        SpawnPlateauFull = new bool[Plateaus.Count];
        // M6-S4: the alliance table, before the hash, which reads it by reference (World.Teams.cs).
        _teamOf = new int[config.PlayerCount];
        _allied = AllianceTable(config, _teamOf, out bool alliances);
        HasAlliances = alliances;
        Spatial = new SpatialHash(config.UnitCapacity, NavGrid.Width, NavGrid.Height, _allied, config.PlayerCount);
        FlowFields = new FlowFieldCache(NavGrid, FlowFieldCache.CapacityFor(config.UnitCapacity, NavGrid.Width * NavGrid.Height));
        Seal = new SealCheck(NavGrid, FlowFields.BuildScratch);
        NavGrid.ShareScratch(FlowFields.BuildScratch); // the pocket rule's flood (BUG-0093)
        // M4-3a: per-player fog; its per-update cover layers lie over the same idle scratch in phase 12.
        Fog = new FogStore(this, config.PlayerCount, Heightmap, Units, Buildings, config.Data, FlowFields.BuildScratch);
        MoveOrder = new long[config.UnitCapacity];
        FieldMisses = new long[config.UnitCapacity];
        FieldRefreshes = new long[config.UnitCapacity];
        Neighbors = new int[config.UnitCapacity];
        PlannedStep = new Vector2[config.UnitCapacity];
        PlannedAction = new byte[config.UnitCapacity];
        PlannedRemaining = new float[config.UnitCapacity];
        ShoveStep = new Vector2[config.UnitCapacity];
        ShoveNeighbors = new int[config.UnitCapacity];
        DetectNeighbors = new int[config.UnitCapacity];
        ShovedGoals = new int[config.UnitCapacity];
        AnchorQueue = new int[config.UnitCapacity];
        AnchorLinked = new bool[config.UnitCapacity];
        BackedOffStops = new int[config.UnitCapacity];
        WallNormals = new Vector2[3 * config.UnitCapacity]; // a wall, plus two cone edges for an overlapped enemy
        WallLimits = new float[3 * config.UnitCapacity];
        HardWalls = new int[3 * config.UnitCapacity];
        ChainMembers = new int[Movement.MovementConstants.MaxChainShove];
        PlugMembers = new int[Movement.MovementConstants.MaxPlugCluster];
        RadiusClassOfType = new int[config.Data.Units.Length];
        RadiusClassCount = RadiusClasses(config.Data, RadiusClassOfType);
        PlugAnswers = new long[config.UnitCapacity * config.PlayerCount * RadiusClassCount];
        FlankBlock = new long[config.UnitCapacity * RadiusClassCount];
        FlankFirst = new int[config.UnitCapacity * RadiusClassCount];
        FlankNext = new int[config.UnitCapacity * RadiusClassCount];
        FlankQueue = new int[Movement.MovementConstants.MaxPlugCluster];
        FlankHeads = new int[Movement.MovementConstants.MaxPlugCluster];
        PlannedFlank = new int[config.UnitCapacity];
        DetourLo = new float[config.UnitCapacity];
        DetourHi = new float[config.UnitCapacity];
        DetourWall = new int[config.UnitCapacity];
        float maxRadius = 0f, maxSpeed = 0f;
        for (int t = 0; t < config.Data.Units.Length; t++)
        {
            if (config.Data.Units[t].Radius > maxRadius) maxRadius = config.Data.Units[t].Radius;
            if (config.Data.Units[t].SpeedPerTick > maxSpeed) maxSpeed = config.Data.Units[t].SpeedPerTick;
        }
        MaxUnitRadius = maxRadius;
        MaxUnitSpeed = maxSpeed;
        HitBonusInData = config.Data.AnyHitBonus(); // M8-3
        Hits = new PendingHit[config.UnitCapacity]; // one swing lands per unit per tick at most
        // Every unit and every building dies at most once a tick, and units and buildings share the list (BUG-0330).
        _deaths = new DeathEvent[config.UnitCapacity + config.BuildingCapacity];
        _defeatEvents = new DefeatEvent[config.PlayerCount]; // M5-4b: World.Defeat.cs
        // M7-8 (Request 58, World.DroppedOrders.cs): one start a unit a tick in phase 7, each phase-1 command applied once.
        _droppedOrders = new Orders.DroppedOrder[config.UnitCapacity + Math.Max(0, config.CommandCapacity)];
        _abilityEvents = new Abilities.AbilityEvent[2 * config.UnitCapacity]; // M4-4a: a cast starts and resolves once per unit per tick at most
        Projectiles = new ProjectileStore(config.ProjectileSlots);
        Zones = new Abilities.ZoneStore(config.ZoneCapacity, config.PlayerCount, config.Data); // M4-4b-2
        _impacts = new ProjectileImpact[config.ProjectileSlots]; // each projectile lands once
        CombatBuildings = new int[config.BuildingCapacity];
        CombatBuildingsOf = new int[config.PlayerCount];
        CombatEnemyExists = new bool[config.PlayerCount];
        foreach (BuildingDef b in config.Data.Buildings) AnyBuildingAttack |= b.Attack != null;
        CombatantType = new bool[config.Data.Units.Length];
        for (int t = 0; t < CombatantType.Length; t++) CombatantType[t] = CombatSystem.IsCombatant(config.Data.Units[t]);
        SurroundSpots = SurroundRule.MaxSpotsFor(config.Data);
        SurroundClaim = new int[config.UnitCapacity];
        Array.Fill(SurroundClaim, -1);
        SurroundHolder = new int[config.PlayerCount * config.BuildingCapacity * SurroundSpots]; // a layer per owner (BUG-0732)

        // M4-5: stealth and detection (World.Stealth.cs).
        _detectBytes = (config.PlayerCount + 7) / 8;
        _detectedBy = new byte[config.UnitCapacity * _detectBytes];
        DetectorBuildings = new int[config.BuildingCapacity];
        RevealedStatus = -1;
        for (int s = 0; s < config.Data.Statuses.Length; s++)
            if (config.Data.Statuses[s].Kind == StatusKind.Revealed) { RevealedStatus = s; break; }
        float detect = config.Data.Rules.StealthProximity;
        foreach (UnitDef t in config.Data.Units) detect = Math.Max(detect, t.Detector);
        StealthQueryRadius = detect;

        StructureClass = config.Data.DamageTable.ArmorClassKeys.IndexOf(CombatConstants.StructureClassKey);
        CombatEnabled = config.Combat;
        // M4-H3 (BUG-0461): the cast walk-in's patience and own-blocker range, from the config.
        CastWalkInPatienceTicks = Math.Max(1, (int)MathF.Round(config.CastWalkInPatienceSeconds * SimConstants.TicksPerSecond, MidpointRounding.AwayFromZero));
        CastWalkInBlockerRange = config.CastWalkInBlockerRange;
        // M6-S9: the gather overlap, from the data (0 = off: movement then never reads the scale).
        GatherOverlapOn = config.Data.Rules.GatherOverlap > 0f;
        GatherPairScale = 1f - config.Data.Rules.GatherOverlap;
        // The placer's closings happened before any unit existed; only later ones reset progress marks.
        SeenBlockVersion = NavGrid.BlockVersion;
    }

    /// <summary>The map's start locations in player order (M5-4a; <see cref="NavGrid.StartLocations"/>); empty on a hand-built map. Not hashed.</summary>
    public ReadOnlySpan<StartLocation> StartLocations => NavGrid.StartLocations;

    private readonly DeathEvent[] _deaths;
    private readonly ProjectileImpact[] _impacts;
    private readonly Abilities.AbilityEvent[] _abilityEvents;

    /// <summary>
    /// The casts that started or resolved in the last tick run (M4-4a), in the order they happened (phase 1 starts, then
    /// phase 6 in slot order, then phase 7 popped starts). Emptied at the start of every tick like <see cref="Deaths"/>.
    /// Output for views, not state: not hashed.
    /// </summary>
    public ReadOnlySpan<Abilities.AbilityEvent> AbilityEvents => _abilityEvents.AsSpan(0, AbilityEventCount);

    /// <summary>Number of entries in <see cref="AbilityEvents"/>.</summary>
    internal int AbilityEventCount { get; private set; }

    /// <summary>Appends a cast moment to this tick's <see cref="AbilityEvents"/>; past capacity (a unit re-ordered to cast again and again in one tick) it is not recorded.</summary>
    internal void RecordAbilityEvent(in Abilities.AbilityEvent e)
    {
        if (AbilityEventCount < _abilityEvents.Length) _abilityEvents[AbilityEventCount++] = e;
    }

    /// <summary>Empties <see cref="AbilityEvents"/> (start of a tick).</summary>
    internal void ClearAbilityEvents() => AbilityEventCount = 0;

    /// <summary>
    /// The live zones (M4-4b-2): read-only spans for the view (owner, centre, ability, ticks remaining) and per-slot radius
    /// and vision flag. Hashed state; written only by the ability phases (made in phase 6, counted down in phase 5).
    /// </summary>
    public Abilities.ZoneStore Zones { get; }

    /// <summary>
    /// Projectiles in flight (M4-2b): read-only spans for the view (position, last position, impact point, type, owner).
    /// Hashed state; written only by the combat phases.
    /// </summary>
    public ProjectileStore Projectiles { get; }

    /// <summary>
    /// The projectiles that landed in the last tick run (M4-2b), slot order: where, which type, whose, and whether it hit
    /// (a lob always does). Emptied at the start of every tick like <see cref="Deaths"/>. Output for views, not state: not hashed.
    /// </summary>
    public ReadOnlySpan<ProjectileImpact> Impacts => _impacts.AsSpan(0, ImpactCount);

    /// <summary>Number of entries in <see cref="Impacts"/>.</summary>
    internal int ImpactCount { get; private set; }

    /// <summary>Appends a landing to this tick's <see cref="Impacts"/>.</summary>
    internal void RecordImpact(in ProjectileImpact e) => _impacts[ImpactCount++] = e;

    /// <summary>Empties <see cref="Impacts"/> (start of a tick).</summary>
    internal void ClearImpacts() => ImpactCount = 0;

    /// <summary>
    /// Fog of war (M4-3a): each player's unexplored / explored / visible cells, rebuilt every 4 ticks in phase 12, and the
    /// high-ground reveals. Read it; only the sim writes. The explored bits and reveals are hashed, the visible bits derived.
    /// </summary>
    public FogStore Fog { get; }

    /// <summary>Whether units fight (<see cref="SimConfig.Combat"/>); fixed for the match.</summary>
    public bool CombatEnabled { get; }

    /// <summary>
    /// The killing blows of the last tick run (M4-1), in the order they landed (attacker slot order): one per unit or
    /// building that died. Emptied at the start of every tick, so between ticks it holds exactly the last tick's deaths.
    /// Output for views and stats, not state: not hashed. It holds as many events as there are unit and building slots;
    /// past that (only a summon reusing slots freed earlier in the same tick, dying again, could get there: BUG-0452) a
    /// death is counted but not listed, so a view would not hear of it.
    /// </summary>
    public ReadOnlySpan<DeathEvent> Deaths => _deaths.AsSpan(0, DeathCount);

    /// <summary>Number of entries in <see cref="Deaths"/>.</summary>
    internal int DeathCount { get; private set; }

    /// <summary>
    /// Appends a death to this tick's <see cref="Deaths"/> and counts it in the killer's kills (M6-S5: only an enemy's; a
    /// friendly-fire death, own or allied, is nobody's kill) and the victim owner's losses
    /// (M6-S1: and in the unit or building half of each, by <see cref="DeathEvent.IsBuilding"/>)
    /// (M4-4b-3b: an expiry, <see cref="DeathEvent.Expired"/>, counts neither; M5-H2: nor a defeated player's collapse,
    /// <see cref="DeathEvent.Collapsed"/>). Past the list's capacity the event is not
    /// recorded (the counts still are): only a summon reusing slots freed earlier in the same tick could get there.
    /// </summary>
    internal void RecordDeath(in DeathEvent e)
    {
        System.Diagnostics.Debug.Assert(DeathCount < _deaths.Length, "death list full: an event is dropped (BUG-0452)");
        if (DeathCount < _deaths.Length) _deaths[DeathCount++] = e;
        // M6-S5 (BUG-1044 item 1): a friendly-fire death (an own or an ally's attacker) is the victim's loss and nobody's kill.
        if (!e.Expired && !e.Collapsed) _ledger.CountDeath(IsEnemy(e.KillerOwner, e.VictimOwner) ? e.KillerOwner : -1, e.VictimOwner, e.IsBuilding);
    }

    /// <summary>Empties <see cref="Deaths"/> (start of a tick).</summary>
    internal void ClearDeaths() => DeathCount = 0;

    /// <summary>Each player's killing blows, units and buildings (M4-1), indexed by player. Hashed.</summary>
    public ReadOnlySpan<int> Kills => _ledger.Kills;

    /// <summary>Each player's units and buildings lost to killing blows (M4-1), indexed by player. Hashed.</summary>
    public ReadOnlySpan<int> Losses => _ledger.Losses;

    /// <summary>Scratch for <see cref="CombatSystem"/>: the hits queued in phase 10, applied in phase 11; derived, not hashed.</summary>
    internal PendingHit[] Hits { get; }

    /// <summary>Number of entries in <see cref="Hits"/>.</summary>
    internal int HitCount { get; set; }

    /// <summary>
    /// Scratch for <see cref="Economy.EconomySystem"/> (M6-SH2, BUG-1538): this tick's drop-off sites (any owner, under
    /// construction), slot order, so a loaded walker tests the few sites rather than every building slot; derived, not hashed.
    /// </summary>
    internal int[] DropOffSites { get; }

    /// <summary>Number of entries in <see cref="DropOffSites"/>.</summary>
    internal int DropOffSiteCount { get; set; }

    /// <summary>Scratch for <see cref="CombatSystem"/>: this tick's live building slots, slot order; derived, not hashed.</summary>
    internal int[] CombatBuildings { get; }

    /// <summary>Number of entries in <see cref="CombatBuildings"/>.</summary>
    internal int CombatBuildingCount { get; set; }

    /// <summary>Scratch for <see cref="CombatSystem"/>: this tick's live buildings per side (M6-S4: indexed by <see cref="SpatialHash.SideOf"/>, the owner in a free-for-all), so a scan with no enemy building skips the list; derived, not hashed.</summary>
    internal int[] CombatBuildingsOf { get; }

    /// <summary>Scratch for <see cref="CombatSystem"/>: per player, whether any enemy (M6-S4: not an ally) has a unit or a building this tick (else its units skip their scans); derived, not hashed.</summary>
    internal bool[] CombatEnemyExists { get; }

    /// <summary>Whether any building type in the data has an attack (M4-3b): else <see cref="TowerSystem"/> skips its loops.</summary>
    internal bool AnyBuildingAttack { get; }

    /// <summary>Per unit type: whether it counts as "can attack" in the target priority (<see cref="CombatSystem.IsCombatant"/>), read from the data once.</summary>
    internal bool[] CombatantType { get; }

    /// <summary>Pathing slice 1 (<see cref="SurroundRule"/>): standing spots per building slot, the most any footprint in the data has.</summary>
    internal int SurroundSpots { get; }

    /// <summary>
    /// Pathing slice 1: per unit, the spot key ((owner x building capacity + building slot) x <see cref="SurroundSpots"/> + spot;
    /// a layer per owner since BUG-0732) it claims, -1 for none.
    /// Valid only while <see cref="SurroundHolder"/> names the unit back (checked on read, so nothing clears it). Not hashed,
    /// yet it decides the next re-pick (BUG-0733): a save must store both arrays whole (docs/03 "Implementation (pathing slice 1)").
    /// </summary>
    internal int[] SurroundClaim { get; }

    /// <summary>Pathing slice 1: per spot key, the claiming unit's slot + 1 (0 for none); see <see cref="SurroundClaim"/>.</summary>
    internal int[] SurroundHolder { get; }

    /// <summary>Test seam: false turns the surround rule off, so a scene can print the before / after counts (pathing slice 1).</summary>
    internal bool SurroundRuleOn { get; set; } = true;

    /// <summary>Test seam: false turns the flank rule off (movement's walk round its own planted line, and combat's "queued behind its own line" keep), so a scene can print the before / after counts (pathing slice 2).</summary>
    internal bool FlankRuleOn { get; set; } = true;

    /// <summary>The armor class buildings take damage as (<see cref="CombatConstants.StructureClassKey"/>); -1 when the data has none.</summary>
    internal int StructureClass { get; }

    /// <summary>Scratch for the never-seal placement rule (M3-3); derived, not hashed.</summary>
    internal SealCheck Seal { get; }

    /// <summary>Scratch for <see cref="ConstructionSystem"/>: per building slot, the workers in reach this tick (-1: its workers stop); derived, not hashed.</summary>
    internal int[] SiteWorkers { get; }

    /// <summary>Scratch for <see cref="ProductionSystem"/>: per plateau, whether this tick's spawns have filled the plateau's box of the free-cell cache; derived, not hashed.</summary>
    internal bool[] SpawnCacheCleared { get; }

    /// <summary>
    /// Scratch for <see cref="ProductionSystem"/>: per plateau, whether a spawn this tick found no free cell on it, so
    /// later heads there wait without walking it again (no cell frees during the production phase; BUG-0097's cost
    /// note); derived, not hashed.
    /// </summary>
    internal bool[] SpawnPlateauFull { get; }

    /// <summary>The terrain's plateaus (connected passable same-level ground at load, M3-H2); derived from terrain, not hashed.</summary>
    internal Plateaus Plateaus { get; }

    /// <summary>Scratch for <see cref="ConstructionSystem"/>'s push-out: the units a new site sets down, slot order; derived, not hashed.</summary>
    internal int[] PushedUnits { get; }

    /// <summary>The faction <paramref name="player"/> plays: its seat's (<see cref="SimConfig.SeatOf"/>, M5-2), by default faction <c>p mod factions</c> in id order; -1 for no such player.</summary>
    public int FactionOf(int player) =>
        _ledger.Has(player) && Data.Factions.Length > 0 ? Config.SeatOf(player).Faction : -1;

    /// <summary>
    /// Whether <paramref name="player"/> may queue a unit of <paramref name="unitTypeId"/> at building slot
    /// <paramref name="buildingSlot"/> now (M3-4): the rule <c>Command.Train</c> applies, and what the view's production
    /// card asks. Read-only and allocation-free; <paramref name="reason"/> is the first rule broken, in <see cref="TrainError"/> order.
    /// Since M3-6 <see cref="TrainError.LockedByRequirement"/> means the unit's <c>requires</c> is not met now (a tech not
    /// researched, no own finished building of a required type); it is checked when the Train applies, not at completion.
    /// </summary>
    /// <remarks>
    /// M8-4 (Request 56 G4): <see cref="TrainError.LimitReached"/> when the unit type's <c>maxAlive</c> would be passed (see
    /// <see cref="UnitLimit"/>); it is appended last to the enum but checked after <see cref="TrainError.LockedByRequirement"/>
    /// and before <see cref="TrainError.QueueFull"/> and <see cref="TrainError.CannotAfford"/>.
    /// </remarks>
    public bool CanTrain(int player, int buildingSlot, int unitTypeId, out TrainError reason)
    {
        reason = ProductionSystem.Check(this, player, buildingSlot, unitTypeId);
        return reason == TrainError.None;
    }

    /// <summary>
    /// M8-4 (Request 56 G4): whether <paramref name="unitTypeId"/> has a limit (<c>units.json</c> <c>maxAlive</c>), and
    /// <paramref name="player"/>'s count against it: its live units of the type (made any way) plus those its queued items of
    /// the type will spawn; <paramref name="limit"/> is the type's <c>maxAlive</c>. False, both 0, for a type without one or
    /// out-of-range ids. Read-only, allocation-free, one read (a kept count): the view draws "5 / 7" from it.
    /// </summary>
    public bool UnitLimit(int player, int unitTypeId, out int count, out int limit)
    {
        limit = (uint)unitTypeId < (uint)Data.Units.Length && _ledger.Has(player) ? Data.Units[unitTypeId].MaxAlive : 0;
        count = limit > 0 ? _ledger.LimitedCount(player, unitTypeId) : 0;
        return limit > 0;
    }

    /// <summary>
    /// M8-6 (Request 56 G7): whether <paramref name="player"/> meets ability <paramref name="abilityId"/>'s <c>requires</c> now
    /// (techs researched, own finished buildings), so a cast of it may start: what the view's ability button asks ("is this
    /// ability unlocked for this player"). True for an ability without a requirement; false for out-of-range ids or no such
    /// player. Read-only, allocation-free; cooldown and range are not part of it.
    /// </summary>
    public bool IsAbilityUnlocked(int player, int abilityId)
    {
        if ((uint)abilityId >= (uint)Data.Abilities.Length || !_ledger.Has(player)) return false;
        return Abilities.AbilitySystem.IsUnlocked(this, player, Data.Abilities[abilityId]);
    }

    /// <summary>M8-4: <paramref name="player"/>'s count of <paramref name="unitType"/> against its limit (0 for a type without one); see <see cref="UnitLimit"/>.</summary>
    internal int LimitedCount(int player, int unitType) => _ledger.LimitedCount(player, unitType);

    /// <summary>
    /// Whether <paramref name="player"/> may queue tech <paramref name="techId"/> at building slot <paramref name="buildingSlot"/>
    /// now (M3-5): the rule <c>Command.Research</c> applies, and what the view's research buttons ask. Read-only and
    /// allocation-free; <paramref name="reason"/> is the first rule broken, in <see cref="ResearchError"/> order (M3-6:
    /// <see cref="ResearchError.Requires"/> for an unmet <c>requires</c> or <c>requiresAnyOf</c>, checked at queue time).
    /// </summary>
    public bool CanResearch(int player, int buildingSlot, int techId, out ResearchError reason)
    {
        reason = ProductionSystem.CheckResearch(this, player, buildingSlot, techId);
        return reason == ResearchError.None;
    }

    /// <summary>Whether <paramref name="player"/> has researched tech <paramref name="techId"/> (M3-5); false for out-of-range ids. Hashed state.</summary>
    public bool HasTech(int player, int techId) => Techs.Has(player, techId);

    /// <summary><paramref name="player"/>'s age (M3-5): 1 at start, 2 once <c>age_ii</c> is researched (<see cref="GameData.AgeTechs"/>); 0 for no such player.</summary>
    public int Age(int player) => Techs.Age(player);

    /// <summary>
    /// What <paramref name="player"/>'s researched techs add to <paramref name="stat"/> of unit type <paramref name="unitType"/>
    /// (M3-5): the sum of every matching effect, in sim units (whole points for attack / armor / hp, meters for range,
    /// ticks for ability cooldown). Read-only and allocation-free (one array read); 0 for out-of-range ids. Combat applies
    /// the attack and armor bonuses since M4-1 (<see cref="Combat.DamageCalc"/>); hp, range and ability cooldown not yet.
    /// </summary>
    public float TechBonus(int player, int unitType, TechStat stat) => Techs.Bonus(player, unitType, stat);

    /// <summary>Per-player researched techs (M3-5): the flags are hashed state, the bonus sums derived.</summary>
    internal TechState Techs { get; }

    /// <summary>
    /// The maximum hit points of a unit of <paramref name="unitType"/> owned by <paramref name="player"/> (M4-4b-3b, BUG-0421):
    /// the type's <c>hp</c> plus the player's <c>hp</c> tech bonus for the type (whole points), at least 1. A unit spawns with
    /// it; 0 for an unknown type.
    /// </summary>
    public int MaxHpOf(int player, int unitType)
    {
        if ((uint)unitType >= (uint)Data.Units.Length) return 0;
        return Math.Max(1, Data.Units[unitType].Hp + DamageCalc.Points(Techs.Bonus(player, unitType, TechStat.Hp)));
    }

    /// <summary>Live unit slot <paramref name="unitSlot"/>'s maximum hit points (<see cref="MaxHpOf"/> for its owner and type): the read for an hp bar.</summary>
    public int MaxHp(int unitSlot) => MaxHpOf(Units.Owner[unitSlot], Units.TypeId[unitSlot]);

    /// <summary>
    /// Whether <paramref name="player"/> may place a building of <paramref name="typeId"/> with its anchor (lowest x, y)
    /// at <paramref name="anchorCell"/> now (docs/02 "Buildings" placement rule, M3-3): the rule <c>Command.Build</c>
    /// applies, and the view's placement ghost asks. Read-only and allocation-free; <paramref name="reason"/> is the
    /// first rule broken, in <see cref="PlacementError"/> order (M3-6: <see cref="PlacementError.Requires"/> right after
    /// <see cref="PlacementError.WrongFaction"/>, checked when the Build starts).
    /// </summary>
    public bool CanPlace(int player, int typeId, int anchorCell, out PlacementError reason)
    {
        reason = ConstructionSystem.Check(this, player, typeId, anchorCell);
        return reason == PlacementError.None;
    }

    /// <summary>True (and the amounts taken) if <paramref name="player"/> has at least <paramref name="gold"/> and <paramref name="wood"/>.</summary>
    internal bool TrySpend(int player, int gold, int wood) => _ledger.TrySpend(player, gold, wood);

    /// <summary>Per-player totals and population, shared with the stores (M3-4).</summary>
    internal PlayerLedger Ledger => _ledger;

    /// <summary>
    /// M5-4c slice 2 (docs/02 "AI opponent": Hard's 25% gather bonus): per player, the gold a worker of theirs takes per tick
    /// in reach of a mine, <c>rules.json</c> <c>gatherRate.gold</c> x (1 + its seat's <c>gatherBonus</c>, <see cref="GatherBonusOf"/>).
    /// </summary>
    internal float[] GoldPerTickOf { get; }

    /// <summary>See <see cref="GoldPerTickOf"/>, for wood.</summary>
    internal float[] WoodPerTickOf { get; }

    /// <summary>
    /// M5-4c slice 2: the gather bonus of <paramref name="player"/>'s seat: its difficulty's <c>gatherBonus</c> in its faction's
    /// <c>ai.json</c> (0 for a faction without one). Keyed on the difficulty, not the controller: a replay plays every seat as
    /// human with the recorded difficulty (<c>ReplayPlayer</c>, the view's playback), so an AI seat's recording gathers as it
    /// was played; a seat a person plays is Normal (bonus 0) wherever the game builds one (<see cref="SimConfig.SeatOf"/>, the
    /// skirmish setup).
    /// </summary>
    internal static float GatherBonusOf(SimConfig config, int player)
    {
        PlayerSeat seat = config.SeatOf(player);
        ImmutableArray<AiDef> ai = config.Data.Ai;
        if ((uint)seat.Faction >= (uint)ai.Length || ai[seat.Faction] == null || ai[seat.Faction].Difficulties.IsDefaultOrEmpty) return 0f;
        return ai[seat.Faction].Difficulty(seat.Difficulty).GatherBonus;
    }

    /// <summary>Per player, <paramref name="rate"/> x (1 + its gather bonus): the rate itself, bit for bit, at a bonus of 0.</summary>
    private static float[] GatherRates(SimConfig config, float rate)
    {
        var rates = new float[config.PlayerCount];
        for (int p = 0; p < rates.Length; p++) rates[p] = rate * (1f + GatherBonusOf(config, p));
        return rates;
    }

    /// <summary>Largest unit collision radius in <see cref="Data"/>: a neighbor query of own radius plus this finds every unit that can touch.</summary>
    internal float MaxUnitRadius { get; }

    /// <summary>Largest unit speed (m/tick) in <see cref="Data"/>: no unit moves further than this in one tick.</summary>
    internal float MaxUnitSpeed { get; }

    /// <summary>
    /// M8-3: whether the data has a unit type whose hits carry a factor of their own (<see cref="GameData.AnyHitBonus"/>):
    /// the one flag <see cref="Combat.HitFactor"/> tests before reading either. Derived from the data; never saved or hashed.
    /// </summary>
    internal bool HitBonusInData { get; }

    /// <summary>Scratch for <see cref="Movement.MovementSystem"/>: the shove each standing Idle unit gets from friendly walkers this tick, summed in walk order; zero again once applied; derived, not hashed.</summary>
    internal Vector2[] ShoveStep { get; }

    /// <summary>Scratch for <see cref="Movement.MovementSystem"/>: a second neighbor query while <see cref="Neighbors"/> is in use (does a parked unit stand alone?); derived, not hashed.</summary>
    internal int[] ShoveNeighbors { get; }

    /// <summary>
    /// Scratch for <see cref="Abilities.StealthSystem.OnStealthStarted"/> (M4-H3, BUG-0480): the enemies round a unit that just
    /// got its first Stealthed status, in any phase. Its own array, so a caller iterating <see cref="Neighbors"/> or
    /// <see cref="ShoveNeighbors"/> (a death passive, a resolve, a splash) that applies a stealth keeps its list; derived, not hashed.
    /// </summary>
    internal int[] DetectNeighbors { get; }

    /// <summary>Scratch for <see cref="Movement.MovementSystem"/>: goal cells of the units a shove moved this tick, whose groups re-check their anchors; derived, not hashed.</summary>
    internal int[] ShovedGoals { get; }

    /// <summary>Scratch for <see cref="Movement.MovementSystem"/>: the slots shoved this tick, then the anchor re-check's breadth-first queue of linked units; derived, not hashed.</summary>
    internal int[] AnchorQueue { get; }

    /// <summary>Scratch for <see cref="Movement.MovementSystem"/>'s anchor re-check: which slots are linked to their point; all false between re-checks; derived, not hashed.</summary>
    internal bool[] AnchorLinked { get; }

    /// <summary>Scratch for <see cref="Movement.MovementSystem"/>: the units that gave up while backing off this tick, checked again at its end; derived, not hashed.</summary>
    internal int[] BackedOffStops { get; }

    /// <summary>Scratch for <see cref="Movement.MovementSystem"/>'s wall check: the unit normal toward each hard wall a step touches; derived, not hashed.</summary>
    internal Vector2[] WallNormals { get; }

    /// <summary>Scratch for <see cref="Movement.MovementSystem"/>'s wall check: how far a step may go along <see cref="WallNormals"/>; derived, not hashed.</summary>
    internal float[] WallLimits { get; }

    /// <summary>Scratch for <see cref="Movement.MovementSystem"/>'s wall check: which of <see cref="WallNormals"/> are hard walls (other players' standing units); derived, not hashed.</summary>
    internal int[] HardWalls { get; }

    /// <summary>Scratch for <see cref="Movement.MovementSystem"/>'s detour: each wall's blocked interval of directions, low end (radians); derived, not hashed.</summary>
    internal float[] DetourLo { get; }

    /// <summary>Scratch for the detour: each wall's blocked interval, high end (radians); derived, not hashed.</summary>
    internal float[] DetourHi { get; }

    /// <summary>Scratch for the detour: the slot of each wall whose interval is in <see cref="DetourLo"/>; derived, not hashed.</summary>
    internal int[] DetourWall { get; }

    /// <summary>Scratch for <see cref="Movement.MovementSystem"/>'s plug test: the cluster of hard units searched; derived, not hashed.</summary>
    internal int[] PlugMembers { get; }

    /// <summary>
    /// Scratch for <see cref="Movement.MovementSystem"/>'s plug test: per unit, per walker owner and
    /// radius class (<see cref="RadiusClassCount"/>), the answer worked out in pass
    /// <see cref="PlugEpoch"/> (epoch x 4 + answer bits), so each cluster is searched about once per pass
    /// (BUG-0044); derived, not hashed.
    /// </summary>
    internal long[] PlugAnswers { get; }

    /// <summary>The movement pass <see cref="PlugAnswers"/> (and <see cref="FlankBlock"/>) are valid for: bumped at the start of each pass that reads them; derived, not hashed.</summary>
    internal long PlugEpoch { get; set; }

    /// <summary>
    /// Scratch for <see cref="Movement.MovementSystem"/>'s flank rule (pathing slice 2): per unit and walker radius class, the
    /// own planted block it belongs to as worked out in pass <see cref="PlugEpoch"/> (epoch x 256 + the block's size, or a
    /// marker for "bigger than <see cref="Movement.MovementConstants.MaxPlugCluster"/>" / "being searched"), so each block is
    /// searched about once per pass; derived, not hashed.
    /// </summary>
    internal long[] FlankBlock { get; }

    /// <summary>Scratch for the flank rule: per unit and radius class, the first member of its block (the head of the <see cref="FlankNext"/> list); derived, not hashed.</summary>
    internal int[] FlankFirst { get; }

    /// <summary>Scratch for the flank rule: per unit and radius class, the next member of its block, -1 at the end; derived, not hashed.</summary>
    internal int[] FlankNext { get; }

    /// <summary>Scratch for the flank rule: one block search's members, in visiting order; derived, not hashed.</summary>
    internal int[] FlankQueue { get; }

    /// <summary>Scratch for the flank rule: the first members of the blocks one walker's test met (each block counted once); derived, not hashed.</summary>
    internal int[] FlankHeads { get; }

    /// <summary>Scratch for the flank rule: per unit, the flank mark the plan pass writes into <see cref="Entities.UnitStore.Flank"/> when the step applies (0: none this tick); derived, not hashed.</summary>
    internal int[] PlannedFlank { get; }

    /// <summary>Number of distinct unit radii in <see cref="Data"/> (the plug test depends on the walker's radius only).</summary>
    internal int RadiusClassCount { get; }

    /// <summary>Each unit type's index among the distinct radii, in ascending radius order.</summary>
    internal int[] RadiusClassOfType { get; }

    /// <summary>Fills <paramref name="classOfType"/> with each type's rank among the distinct radii (ascending) and returns how many there are (at least 1).</summary>
    private static int RadiusClasses(GameData data, int[] classOfType)
    {
        int n = data.Units.Length, count = 0;
        for (int t = 0; t < n; t++)
        {
            // The rank is how many distinct radii are smaller; each radius counts once, at its first type.
            int rank = 0;
            for (int s = 0; s < n; s++)
                if (data.Units[s].Radius < data.Units[t].Radius && FirstWithRadius(data, s)) rank++;
            classOfType[t] = rank;
            if (FirstWithRadius(data, t)) count++;
        }
        return Math.Max(count, 1);
    }

    /// <summary>True if no type before <paramref name="t"/> has its radius.</summary>
    private static bool FirstWithRadius(GameData data, int t)
    {
        for (int s = 0; s < t; s++)
            if (data.Units[s].Radius == data.Units[t].Radius) return false;
        return true;
    }

    /// <summary>Scratch for <see cref="Movement.MovementSystem"/>'s chain shove: the line of units one shove moves; derived, not hashed.</summary>
    internal int[] ChainMembers { get; }

    /// <summary>Scratch for <see cref="Movement.MovementSystem"/>'s neighbor queries, sized to every slot so a query is never truncated; also combat's scans (phase 7) and splash queries (phase 11, M4-2b); derived, not hashed.</summary>
    internal int[] Neighbors { get; }

    /// <summary>Scratch for <see cref="Movement.MovementSystem"/>: each Moving unit's planned step, applied once every unit has planned, then each shoved unit's trimmed shove; derived, not hashed.</summary>
    internal Vector2[] PlannedStep { get; }

    /// <summary>Scratch for <see cref="Movement.MovementSystem"/>: each Moving unit's planned outcome (walk, wait, arrive, abandon); derived, not hashed.</summary>
    internal byte[] PlannedAction { get; }

    /// <summary>Scratch for <see cref="Movement.MovementSystem"/>: each walking unit's estimated path left after its planned step; derived, not hashed.</summary>
    internal float[] PlannedRemaining { get; }

    /// <summary>Scratch for <see cref="Movement.MovementSystem"/>: Moving units keyed by (goal cell, slot); derived, not hashed.</summary>
    internal long[] MoveOrder { get; }

    /// <summary>Scratch for <see cref="Movement.MovementSystem"/>'s build pass: goals without a cached field keyed by (oldest order tick, goal cell); derived, not hashed.</summary>
    internal long[] FieldMisses { get; }

    /// <summary>Scratch for <see cref="Movement.MovementSystem"/>'s build pass: goals whose usable field is stale keyed by (field version, goal cell), refreshed after the misses; derived, not hashed.</summary>
    internal long[] FieldRefreshes { get; }

    /// <summary>
    /// <see cref="NavGrid.BlockVersion"/> as the last movement pass saw it; a difference makes the next pass reset
    /// every Moving unit's progress mark (M3-2b, BUG-0077). Hashed: a grid change between ticks (a test seam, or a
    /// phase after movement) leaves it behind the grid until the next pass, and it decides that reset.
    /// </summary>
    internal int SeenBlockVersion { get; set; }

    /// <summary>False for the test seam's hand-built maps, which a replay (seed + map params) can't rebuild; true for a generated map and (M6-S7) a map file, which a replay rebuilds from its id.</summary>
    internal bool HasGeneratedMap { get; private set; }

    /// <summary>
    /// M4-H3 (BUG-0461): stuck ticks a caster walking into range takes before it stops and its cast is dropped
    /// (<see cref="SimConfig.CastWalkInPatienceSeconds"/> in ticks, at least 1).
    /// </summary>
    public int CastWalkInPatienceTicks { get; }

    /// <summary>M4-H3 (BUG-0461): <see cref="SimConfig.CastWalkInBlockerRange"/> (m).</summary>
    public float CastWalkInBlockerRange { get; }

    /// <summary>
    /// M6-S9: whether the data's <see cref="RulesDef.GatherOverlap"/> is on (above 0). Derived from the data (its content hash
    /// covers the value), so never saved or hashed as state.
    /// </summary>
    internal bool GatherOverlapOn { get; }

    /// <summary>M6-S9: 1 - <see cref="RulesDef.GatherOverlap"/>: what a gather pair's radii sum is multiplied by in movement (1 when off).</summary>
    internal float GatherPairScale { get; }

    /// <summary>The match setup this world was built from.</summary>
    public SimConfig Config { get; }

    /// <summary>Unit, faction and rules definitions (<see cref="SimConfig.Data"/>).</summary>
    public GameData Data => Config.Data;

    /// <summary>Terrain levels and heights.</summary>
    public Heightmap Heightmap { get; }

    /// <summary>Ground passability derived from <see cref="Heightmap"/>.</summary>
    public NavGrid NavGrid { get; }

    /// <summary>Unit neighbour index, rebuilt by <see cref="Simulation.Tick"/> right after commands apply. Derived state.</summary>
    public SpatialHash Spatial { get; }

    /// <summary>Flow fields for move targets, built on demand by movement. Its metadata is hashed sim state (BUG-0021); outside the sim, read it only through public members.</summary>
    public FlowFieldCache FlowFields { get; }

    /// <summary>All units.</summary>
    public UnitStore Units { get; }

    /// <summary>All resource nodes (trees, gold mines). Read-only outside the sim.</summary>
    public ResourceStore Resources { get; }

    /// <summary>All buildings and construction sites (M3-3: placed by workers' <c>Build</c> commands, or the dev command <c>SpawnBuilding</c>). Read-only outside the sim.</summary>
    public BuildingStore Buildings { get; }

    /// <summary>Each player's gold, indexed by player (starts at the match's <c>rules.json</c> <c>startingResources</c> preset, <see cref="SimConfig.StartingResources"/>; workers deposit into it).</summary>
    public ReadOnlySpan<int> Gold => _ledger.Gold;

    /// <summary>Each player's wood, indexed by player (starts at the match's starting-resources preset).</summary>
    public ReadOnlySpan<int> Wood => _ledger.Wood;

    /// <summary>
    /// Each player's population in use, in half-pop units (pop 1 = 2), indexed by player (M3-4): every live unit counts
    /// its type's <c>pop</c> from its spawn (the dev <c>SpawnUnit</c> too, past the cap), and every production item that
    /// has started reserves its unit's. Derived from units and queues (kept incrementally), so not hashed.
    /// </summary>
    public ReadOnlySpan<int> HalfPop => _ledger.HalfPop;

    /// <summary>Each player's population cap in half-pop units, indexed by player (M3-4): the <c>popProvided</c> of its finished buildings, at most <c>rules.json</c> <c>popCap</c>. Derived from the buildings, so not hashed.</summary>
    public ReadOnlySpan<int> HalfPopCap => _ledger.HalfPopCap;

    /// <summary>Adds <paramref name="amount"/> of <paramref name="kind"/> to <paramref name="player"/>'s total, saturating at <see cref="int.MaxValue"/>.</summary>
    internal void AddToTotal(int player, ResourceKind kind, int amount) => _ledger.AddToTotal(player, kind, amount);

    /// <summary>What the resource placer put on the map at construction (counts can fall short of <see cref="SimConfig.Map"/>'s request).</summary>
    public ResourcePlacement ResourcePlacement { get; private set; }

    /// <summary>Number of the next tick to run (0 before the first tick).</summary>
    public int TickNumber { get; internal set; }

    /// <summary>Number of RNG streams.</summary>
    public int RngCount => _rngs.Length;

    /// <summary>The RNG for a stream id from <see cref="RngStream"/>; returned by ref so draws persist.</summary>
    public ref SimRng Rng(int stream) => ref _rngs[stream];
}
