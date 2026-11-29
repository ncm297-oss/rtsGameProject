using System;
using Rts.Sim.Combat;
using Rts.Sim.Data;
using Rts.Sim.Economy;
using Rts.Sim.Entities;
using Rts.Sim.Map;
using Rts.Sim.Vision;

namespace Rts.Sim.Ai;

/// <summary>
/// One player's fog- and stealth-filtered window on a match (M5-1, docs/03 "AI architecture"): the only way AI code reads
/// the world. Answers the player's own units, buildings, economy, techs and queues always; an enemy unit only while the
/// player sees it (<see cref="FogStore.CanSeeUnit"/>: its cell visible at the last fog update or revealed by a high-ground
/// hit, never an enemy's stealthed unit the player doesn't detect); an enemy building only while the player sees it
/// (<see cref="FogStore.CanSeeBuilding"/>) or as a ghost from its last-known list; a resource node as the player last saw
/// it (M5-2, BUG-0540: a node gone out of sight stays answered until its ground is seen); and the explored / visible state
/// of every cell. M6-S5 (shared vision): "the player sees" is its team's: every answer above reads the fog's union of the
/// allies' eyes, so an ally's units and buildings are answered as own ones are, and an enemy any ally sees is seen.
/// </summary>
/// <remarks>
/// <para>
/// Read-only and stateless: it caches nothing, so one kept across ticks always answers for the current state, the same as
/// one built fresh (read it between ticks, as the view does). What the player remembers (ghosts, nodes) is the fog's. Every answer is a value (ids, handles, positions, the
/// <see cref="SeenUnit"/> / <see cref="SeenBuilding"/> / <see cref="SeenResource"/> / <see cref="BuildingGhost"/> records);
/// no world, store or fog reference leaves it. A slot the player may not see answers false with a default record, so the
/// out value leaks nothing either.
/// </para>
/// <para>
/// Enumeration is slot order through a cursor (<c>int slot = -1; while (view.NextUnit(ref slot, out SeenUnit u)) ...</c>):
/// no buffer, no callback, no allocation. Constructing one allocates the object alone (no per-player buffer).
/// </para>
/// </remarks>
public sealed class PlayerView
{
    private readonly World _world;
    private readonly FogStore _fog;
    private readonly UnitStore _units;
    private readonly BuildingStore _buildings;
    private readonly ResourceStore _resources;
    private readonly GameData _data;
    private readonly int _player;

    /// <summary>The view of player <paramref name="player"/> (0 to the match's player count - 1) on <paramref name="world"/>.</summary>
    public PlayerView(World world, int player)
    {
        ArgumentNullException.ThrowIfNull(world);
        if ((uint)player >= (uint)world.Config.PlayerCount) throw new ArgumentOutOfRangeException(nameof(player));
        _world = world;
        _fog = world.Fog;
        _units = world.Units;
        _buildings = world.Buildings;
        _resources = world.Resources;
        _data = world.Data;
        _player = player;
        Faction = world.FactionOf(player);
    }

    /// <summary>The player this view belongs to.</summary>
    public int Player => _player;

    /// <summary>The faction the player plays (<c>GameData.Factions</c>).</summary>
    public int Faction { get; }

    /// <summary>The match's tick number (between ticks: the next tick's).</summary>
    public int TickNumber => _world.TickNumber;

    // ---------- sides (M6-S4) ----------

    /// <summary>
    /// Whether <paramref name="player"/> is the player's enemy (<see cref="World.IsEnemy"/>): any other player, unless both
    /// are on one named team. The teams are the match's setup, known to every seat, so this reveals nothing the fog hides.
    /// M6-S5: allies share vision, so the view answers through the allies' eyes too (see the type's remarks).
    /// </summary>
    public bool IsEnemy(int player) => _world.IsEnemy(_player, player);

    /// <summary>Player <paramref name="player"/>'s team (<see cref="World.TeamOf"/>: 0 no team, 1-8 a named team; 0 for no such player).</summary>
    public int TeamOf(int player) => _world.TeamOf(player);

    /// <summary>Whether the player has an ally (another player on its named team); false in a free-for-all.</summary>
    public bool HasAlly => _world.HasAlly(_player);

    /// <summary>M5-4d: whether the match has a result (<see cref="World.MatchOver"/>): the result screen every seat is shown, so nothing hidden.</summary>
    public bool MatchOver => _world.MatchOver;

    /// <summary>
    /// M5-H5 (BUG-1119): whether <paramref name="player"/> is defeated (<see cref="World.IsDefeated"/>; false for no such
    /// player). Public under the win rule: every seat is told who is out (the result banner), so this reveals nothing the fog hides.
    /// </summary>
    public bool IsDefeated(int player) => _world.IsDefeated(player);

    // ---------- the fog grid ----------

    /// <summary>Map width in cells (cells are row-major, <c>y * MapWidth + x</c>).</summary>
    public int MapWidth => _fog.Width;

    /// <summary>Map height in cells.</summary>
    public int MapHeight => _fog.Height;

    /// <summary>Whether the player has ever seen <paramref name="cell"/> (explored or visible); false out of range.</summary>
    public bool IsExplored(int cell) => _fog.IsExplored(_player, cell);

    /// <summary>Whether <paramref name="cell"/> was inside one of the player's sight circles at the last fog update; false out of range.</summary>
    public bool IsVisible(int cell) => _fog.IsVisible(_player, cell);

    // ---------- the terrain (M5-4d slice 2): static since load, the same for every player, so no fog ----------

    /// <summary>The terrain level of <paramref name="cell"/> (a ramp reports its lower level); -1 off the map.</summary>
    public int LevelAt(int cell)
    {
        NavGrid g = _world.NavGrid;
        return (uint)cell < (uint)(g.Width * g.Height) ? g.LevelAt(cell % g.Width, cell / g.Width) : -1;
    }

    /// <summary>Whether <paramref name="cell"/> is a ramp cell (<see cref="NavFlags.Ramp"/>, a terrain flag); false off the map.</summary>
    public bool IsRamp(int cell)
    {
        NavGrid g = _world.NavGrid;
        return (uint)cell < (uint)(g.Width * g.Height) && (g.FlagsAt(cell % g.Width, cell / g.Width) & NavFlags.Ramp) != 0;
    }

    /// <summary>The terrain plateau of <paramref name="cell"/> (M3-H2: labelled at load, before any building or node), -1 for none.</summary>
    public int PlateauAt(int cell) => _world.Plateaus.At(cell);

    /// <summary>
    /// M6-S12 (BUG-1461): whether the player knows cell (<paramref name="x"/>, <paramref name="y"/>) is closed to ground units:
    /// off the map; closed by the terrain (a cliff, the border, a pocket, as <see cref="CanPlace"/> judges them); covered by a
    /// building it knows (its own, one it sees, a ghost of the same building: the rule <see cref="CanPlace"/> uses); or by a
    /// live node on ground it has explored (it saw it: no match spawns nodes later). M6-S14 (BUG-1555): and, as
    /// <see cref="CanPlace"/> does, by what it remembers: the whole footprint of a ghost (also of a building razed out of its
    /// sight) and of a node it remembers (also one felled out of its sight), as a building it knows closes its whole footprint,
    /// until a fog update shows it that ground again (the fog drops the memory then). A building it never saw reads open.
    /// Read-only and allocation-free; the memory is walked only for a cell its truth does not close.
    /// <see cref="KnownClosedWindow"/> answers a block of cells with one walk of the memory.
    /// </summary>
    public bool IsKnownClosed(int x, int y)
    {
        NavGrid g = _world.NavGrid;
        if (!g.InBounds(x, y)) return true;
        int cell = y * g.Width + x;
        return TruthKnownClosed(g, x, y, cell) || RemembersClosed(x, y, 1, 1, default, g.Width);
    }

    /// <summary>
    /// M6-S14 (BUG-1555): <see cref="IsKnownClosed"/> for every cell of the <paramref name="width"/> x <paramref name="height"/>
    /// block whose top-left cell is (<paramref name="x0"/>, <paramref name="y0"/>), written row by row into
    /// <paramref name="closed"/> (at least <c>width x height</c> long; a cell off the map is closed). The same answers as
    /// <see cref="IsKnownClosed"/> cell by cell (a test holds them equal), with the memory walked once for the block instead
    /// of once a cell: the rally search reads up to 21 x 21 cells a think. Allocates nothing.
    /// </summary>
    public void KnownClosedWindow(int x0, int y0, int width, int height, Span<bool> closed)
    {
        NavGrid g = _world.NavGrid;
        bool open = false; // a cell its truth does not close: only then is the memory walked
        for (int dy = 0; dy < height; dy++)
            for (int dx = 0; dx < width; dx++)
            {
                int x = x0 + dx, y = y0 + dy, i = dy * width + dx;
                if (!g.InBounds(x, y))
                {
                    closed[i] = true;
                    continue;
                }
                int cell = y * g.Width + x;
                closed[i] = TruthKnownClosed(g, x, y, cell);
                open |= !closed[i];
            }
        if (open) RemembersClosed(x0, y0, width, height, closed, g.Width);
    }

    /// <summary>
    /// The part of <see cref="IsKnownClosed"/> read from the cell's truth (M6-S12): the terrain, a building the player knows,
    /// a live node on explored ground. Cell (<paramref name="x"/>, <paramref name="y"/>) on the map.
    /// </summary>
    private bool TruthKnownClosed(NavGrid g, int x, int y, int cell)
    {
        NavFlags f = g.FlagsAt(x, y);
        if ((f & NavFlags.Blocked) == 0) return false;
        if ((f & NavFlags.Resource) != 0) return _fog.IsExplored(_player, cell);
        if ((f & NavFlags.Building) == 0) return true; // terrain or a pocket
        int k = _buildings.SlotAt(x, y);
        return k >= 0 && KnowsBuilding(k);
    }

    /// <summary>
    /// M6-S14 (BUG-1555): <see cref="CheckPlace"/>'s two memory loops (the ghosts in use, the node slots ever used: a node
    /// remembered, live or gone) over the block at (<paramref name="x0"/>, <paramref name="y0"/>) of <paramref name="width"/> x
    /// <paramref name="height"/> cells. With an empty <paramref name="closed"/>: whether anything remembered covers the block
    /// (a one-cell block is a cell). Otherwise every cell of it a footprint covers is set closed in
    /// <paramref name="closed"/> (row by row), and the result is whether any was. Allocates nothing.
    /// </summary>
    private bool RemembersClosed(int x0, int y0, int width, int height, Span<bool> closed, int mapWidth)
    {
        bool any = false;
        int left = _fog.GhostCount(_player);
        if (left > 0)
        {
            ReadOnlySpan<BuildingGhost> list = _fog.Ghosts(_player);
            for (int s = 0; s < list.Length && left > 0; s++)
            {
                BuildingGhost gh = list[s];
                if (!gh.Known) continue;
                left--;
                BuildingDef gd = _data.Buildings[gh.TypeId];
                if (!Overlaps(gh.Cell, gd.FootprintWidth, gd.FootprintHeight, x0, y0, width, height, mapWidth)) continue;
                if (closed.IsEmpty) return true;
                any |= Mark(gh.Cell, gd.FootprintWidth, gd.FootprintHeight, x0, y0, width, height, closed, mapWidth);
            }
        }
        int nodes = _resources.HighWater; // no node was ever past it
        for (int s = 0; s < nodes; s++)
        {
            NodeMemory m = _fog.NodeAt(_player, s);
            if (!m.Known) continue; // live or gone: the node it saw there (a live one's explored cells its truth closes too)
            ResourceDef rd = _data.Resources[m.TypeId];
            if (!Overlaps(m.Cell, rd.FootprintWidth, rd.FootprintHeight, x0, y0, width, height, mapWidth)) continue;
            if (closed.IsEmpty) return true;
            any |= Mark(m.Cell, rd.FootprintWidth, rd.FootprintHeight, x0, y0, width, height, closed, mapWidth);
        }
        return any;
    }

    /// <summary>Sets closed every cell of the block (see <see cref="RemembersClosed"/>) a footprint at <paramref name="cell"/> covers (the caller found they overlap); true.</summary>
    private static bool Mark(int cell, int fw, int fh, int x0, int y0, int width, int height, Span<bool> closed, int mapWidth)
    {
        int ax = cell % mapWidth, ay = cell / mapWidth;
        int xa = Math.Max(ax, x0), xb = Math.Min(ax + fw, x0 + width), ya = Math.Max(ay, y0), yb = Math.Min(ay + fh, y0 + height);
        for (int y = ya; y < yb; y++)
            for (int x = xa; x < xb; x++) closed[(y - y0) * width + (x - x0)] = true;
        return true;
    }

    // ---------- the start list (M5-9b): map data every seat is given, so no fog ----------

    /// <summary>
    /// M5-9b: the map's start locations (<see cref="World.StartLocations"/>, in player order: player p starts on location p);
    /// 0 on a hand-built map. The list is part of the map every seat is given before the match (the setup screen shows it),
    /// like the terrain: it says where a base may have been placed, not what stands there now.
    /// </summary>
    public int StartCount => _world.StartLocations.Length;

    /// <summary>M5-9b: the centre cell of start location <paramref name="k"/> (<see cref="StartCount"/>); -1 out of range.</summary>
    public int StartCell(int k)
    {
        ReadOnlySpan<StartLocation> starts = _world.StartLocations;
        return (uint)k < (uint)starts.Length ? starts[k].Cell : -1;
    }

    /// <summary>M5-9b: the match's player count (the setup every seat is shown): start locations from this index on are unused.</summary>
    public int PlayerCount => _world.Config.PlayerCount;

    // ---------- own economy ----------

    /// <summary>The player's gold.</summary>
    public int Gold => _world.Gold[_player];

    /// <summary>The player's wood.</summary>
    public int Wood => _world.Wood[_player];

    /// <summary>The player's population in half-pop (1 pop = 2).</summary>
    public int HalfPop => _world.HalfPop[_player];

    /// <summary>The player's population cap in half-pop.</summary>
    public int HalfPopCap => _world.HalfPopCap[_player];

    /// <summary>The player's age (1 at start, 2 after <c>age_ii</c>).</summary>
    public int Age => _world.Age(_player);

    /// <summary>
    /// M6-SH1 (BUG-1052): how many of the player's own units have died this match (<see cref="World.UnitLosses"/>, saved with
    /// the match stats). Own seat only: a player knows what it lost, so this is not hidden information; no other seat's is read.
    /// </summary>
    public int OwnUnitLosses => _world.UnitLosses[_player];

    /// <summary>Whether the player has researched tech <paramref name="techId"/>; false for an unknown id.</summary>
    public bool HasTech(int techId) => _world.HasTech(_player, techId);

    /// <summary>
    /// M8-6 (Request 56 G7): whether the player meets ability <paramref name="abilityId"/>'s <c>requires</c> now
    /// (<see cref="World.IsAbilityUnlocked"/>). Own seat only: its own techs and finished buildings, no fog question.
    /// </summary>
    public bool IsAbilityUnlocked(int abilityId) => _world.IsAbilityUnlocked(_player, abilityId);

    // ---------- units ----------

    /// <summary>Unit slots in the match (the cursor's range).</summary>
    public int UnitSlots => _units.Capacity;

    /// <summary>
    /// Unit slot <paramref name="slot"/> as the player sees it: true for a live own unit, or a live enemy unit
    /// <see cref="FogStore.CanSeeUnit"/> grants; false (and a default record) for anything else.
    /// </summary>
    public bool TryGetUnit(int slot, out SeenUnit unit)
    {
        if (!_fog.CanSeeUnit(_player, slot)) // own units included; false for a dead slot or out of range
        {
            unit = default;
            return false;
        }
        unit = UnitAt(slot);
        return true;
    }

    /// <summary>The next unit after slot <paramref name="slot"/> the player sees (start at -1); false when there is none.</summary>
    public bool NextUnit(ref int slot, out SeenUnit unit)
    {
        int n = _units.Capacity;
        int s = _fog.NextSeenUnit(_player, First(slot, n)); // CanSeeUnit's answer as one loop (2,500 slots x 8 players a tick)
        slot = s;
        if (s >= n)
        {
            unit = default;
            return false;
        }
        unit = UnitAt(s);
        return true;
    }

    /// <summary>
    /// M5-3 (BUG-0574): what the player's own live unit in slot <paramref name="slot"/> carries (its load and the kind, as the
    /// player's own panel shows it); false (0, gold) for any other slot: another player's cargo is never answered.
    /// </summary>
    public bool TryGetCargo(int slot, out int amount, out ResourceKind kind)
    {
        if ((uint)slot >= (uint)_units.Capacity || !_units.Alive[slot] || _units.Owner[slot] != _player)
        {
            amount = 0;
            kind = ResourceKind.Gold;
            return false;
        }
        amount = _units.Cargo[slot];
        kind = _units.CargoKind[slot];
        return true;
    }

    /// <summary>
    /// M5-H1 (BUG-0640): the building the player's own live unit in slot <paramref name="slot"/> is ordered to build or repair
    /// (walking to it or at work), as the player's own selection shows it; false for none, and for any other player's unit.
    /// </summary>
    public bool TryGetBuildTarget(int slot, out EntityHandle building)
    {
        building = default;
        if ((uint)slot >= (uint)_units.Capacity || !_units.Alive[slot] || _units.Owner[slot] != _player) return false;
        building = _units.BuildTarget[slot];
        return building.Generation != 0;
    }

    /// <summary>
    /// M5-4c: the tick from which ability <paramref name="abilityIndex"/> (its index in the unit's type's list, what
    /// <c>UseAbility</c> names) of the player's own live unit in slot <paramref name="slot"/> may be used again, as the
    /// player's own command card shows its cooldown (0: never used); false (0) for an index its type lacks, and for any other
    /// player's unit.
    /// </summary>
    public bool TryGetAbilityReady(int slot, int abilityIndex, out int readyTick)
    {
        readyTick = 0;
        if (!IsOwnUnit(slot) || (uint)abilityIndex >= (uint)_data.Units[_units.TypeId[slot]].Abilities.Length) return false;
        readyTick = _units.AbilityReadyTick[slot * DataLimits.MaxUnitAbilities + abilityIndex];
        return true;
    }

    /// <summary>
    /// M5-4c: the ability (its index in the type's list) the player's own live unit in slot <paramref name="slot"/> is casting
    /// or walking into range to cast, as its own panel shows it; false (-1) for none, and for any other player's unit.
    /// </summary>
    public bool TryGetCast(int slot, out int abilityIndex)
    {
        abilityIndex = IsOwnUnit(slot) ? _units.CastAbility[slot] : -1;
        return abilityIndex >= 0;
    }

    /// <summary>
    /// M5-4c slice 2: the enemy unit the player's own live unit in slot <paramref name="slot"/> holds under an explicit
    /// <c>Attack</c> order (its own selection shows the order); false (default) for none, for an Attack on a building, and
    /// for any other player's unit.
    /// </summary>
    public bool TryGetAttackOrder(int slot, out EntityHandle target)
    {
        target = default;
        if (!IsOwnUnit(slot) || _units.Mode[slot] != CombatMode.Ordered || _units.TargetIsBuilding[slot]) return false;
        target = _units.Target[slot];
        return target.Generation != 0;
    }

    /// <summary>
    /// M5-4c slice 2: the enemy unit the player's own live unit in slot <paramref name="slot"/> last gave up chasing (out of
    /// reach: BUG-0137's give-up memory, cleared by its next order); false (default) for none, for a building, and for any
    /// other player's unit.
    /// </summary>
    public bool TryGetGivenUp(int slot, out EntityHandle target)
    {
        target = default;
        if (!IsOwnUnit(slot) || _units.IgnoredIsBuilding[slot]) return false;
        target = _units.Ignored[slot];
        return target.Generation != 0;
    }

    /// <summary>M5-4c slice 2: the maximum hp of the player's own units of <paramref name="unitType"/> (its type's plus its own hp techs, as its panel shows); 0 for an unknown type.</summary>
    public int MaxHpOf(int unitType) => _world.MaxHpOf(_player, unitType);

    private bool IsOwnUnit(int slot) => (uint)slot < (uint)_units.Capacity && _units.Alive[slot] && _units.Owner[slot] == _player;

    /// <summary>
    /// The unit in slot <paramref name="s"/>. BUG-0640: a worker with a building order that stands Idle (its walk to the site
    /// just ended out of reach) is answered as <see cref="UnitState.Building"/>, which the construction system makes it next
    /// tick; read as Idle on that one tick, the AI's economy sent it to gather and the site was left unbuilt.
    /// </summary>
    private SeenUnit UnitAt(int s)
    {
        UnitState state = _units.State[s];
        if (state == UnitState.Idle && _units.BuildTarget[s].Generation != 0) state = UnitState.Building;
        return new(new EntityHandle(s, _units.Generation[s]), _units.Owner[s], _units.TypeId[s], _units.Position[s], _units.Hp[s], state);
    }

    // ---------- buildings ----------

    /// <summary>Building slots in the match (the cursor's range, and the ghost list's).</summary>
    public int BuildingSlots => _buildings.Capacity;

    /// <summary>
    /// Building slot <paramref name="slot"/> as the player sees it now: true for a live own building, or a live enemy building
    /// <see cref="FogStore.CanSeeBuilding"/> grants (a footprint cell visible at the last update, or a tower revealed by its
    /// hit from high ground); false (and a default record) otherwise.
    /// </summary>
    public bool TryGetBuilding(int slot, out SeenBuilding building)
    {
        if (!_fog.CanSeeBuilding(_player, slot))
        {
            building = default;
            return false;
        }
        building = new SeenBuilding(new EntityHandle(slot, _buildings.Generation[slot]), _buildings.Owner[slot],
            _buildings.TypeId[slot], _buildings.Cell[slot], _buildings.Hp[slot], _buildings.UnderConstruction[slot]);
        return true;
    }

    /// <summary>The next building after slot <paramref name="slot"/> the player sees now (start at -1); false when there is none.</summary>
    public bool NextBuilding(ref int slot, out SeenBuilding building)
    {
        int n = _buildings.Capacity;
        ReadOnlySpan<bool> alive = _buildings.Alive;
        for (int s = First(slot, n); s < n; s++)
        {
            if (!alive[s] || !TryGetBuilding(s, out building)) continue;
            slot = s;
            return true;
        }
        slot = n;
        building = default;
        return false;
    }

    /// <summary>
    /// The player's remembered enemy building in slot <paramref name="slot"/>'s entry of its last-known list
    /// (<see cref="FogStore.Ghosts"/>), as the player's own screen shows it: an entry that is known, whose building the player
    /// does not see now (<see cref="TryGetBuilding"/> false, or the slot now holds another building), and no cell of whose
    /// remembered footprint is visible. The building may be gone (it died out of sight); the entry is what was last seen.
    /// </summary>
    public bool TryGetGhost(int slot, out BuildingGhost ghost)
    {
        ReadOnlySpan<BuildingGhost> list = _fog.Ghosts(_player);
        if ((uint)slot >= (uint)list.Length || !list[slot].Known)
        {
            ghost = default;
            return false;
        }
        BuildingGhost g = list[slot];
        // Seen now: the live answer is the building, not its memory. A cell in sight shows the ground as it is (BUG-0310:
        // an entry outlives a building that died in sight until the next update).
        if (TryGetBuilding(slot, out SeenBuilding live) && live.Handle.Generation == g.Generation || _fog.SeesFootprint(_player, g.TypeId, g.Cell))
        {
            ghost = default;
            return false;
        }
        ghost = g;
        return true;
    }

    /// <summary>The next ghost after slot <paramref name="slot"/> (start at -1); false when there is none. The ghost's handle is (slot, <see cref="BuildingGhost.Generation"/>).</summary>
    public bool NextGhost(ref int slot, out BuildingGhost ghost)
    {
        int n = _buildings.Capacity;
        if (_fog.GhostCount(_player) > 0)
        {
            ReadOnlySpan<BuildingGhost> list = _fog.Ghosts(_player);
            for (int s = First(slot, n); s < n; s++)
            {
                if (!list[s].Known || !TryGetGhost(s, out ghost)) continue;
                slot = s;
                return true;
            }
        }
        slot = n;
        ghost = default;
        return false;
    }

    // ---------- own production queues ----------

    /// <summary>Items in the queue of the player's own building in slot <paramref name="buildingSlot"/>; 0 for any other slot.</summary>
    public int QueueCount(int buildingSlot) => IsOwnBuilding(buildingSlot) ? _buildings.QueueCount[buildingSlot] : 0;

    /// <summary>
    /// Item <paramref name="item"/> (0 = the head, in progress) of the queue of the player's own building in slot
    /// <paramref name="buildingSlot"/>: a unit type id, or a tech id when <paramref name="isTech"/>. False (-1, false) for
    /// another player's building, an empty slot, or past the queue.
    /// </summary>
    public bool TryGetQueueItem(int buildingSlot, int item, out int typeId, out bool isTech)
    {
        typeId = -1;
        isTech = false;
        if (!IsOwnBuilding(buildingSlot)) return false;
        typeId = _buildings.QueueTypeAt(buildingSlot, item);
        if (typeId < 0) return false;
        isTech = _buildings.QueueIsTechAt(buildingSlot, item);
        return true;
    }

    /// <summary>Ticks of work done on the head item of the player's own building in slot <paramref name="buildingSlot"/>; 0 for any other slot.</summary>
    public int QueueProgress(int buildingSlot) => IsOwnBuilding(buildingSlot) ? _buildings.Progress[buildingSlot] : 0;

    private bool IsOwnBuilding(int slot) =>
        (uint)slot < (uint)_buildings.Capacity && _buildings.Alive[slot] && _buildings.Owner[slot] == _player;

    // ---------- resource nodes ----------

    /// <summary>Resource node slots in the match (the cursor's range).</summary>
    public int ResourceSlots => _resources.Capacity;

    /// <summary>
    /// Resource slot <paramref name="slot"/> as the player knows it (M5-2, BUG-0540): the node of the player's node memory
    /// (<see cref="FogStore.NodeAt"/>), the one seen there at the last fog update that showed its ground. True while the node
    /// is alive (what is left in it only while a footprint cell is visible, -1 otherwise), and after it is gone (felled or
    /// mined out where the player can't look; <c>Remaining</c> -1) until a cell of its footprint is visible again, the
    /// rule the player's own screen draws trees with (<c>ViewApi.SeenResources</c>). False (and a default record) for a slot
    /// the player has no memory of, a node seen gone, or out of range.
    /// </summary>
    public bool TryGetResource(int slot, out SeenResource node)
    {
        if ((uint)slot >= (uint)_resources.Capacity)
        {
            node = default;
            return false;
        }
        NodeMemory m = _fog.NodeAt(_player, slot);
        if (!m.Known)
        {
            node = default;
            return false;
        }
        bool live = _resources.Alive[slot] && _resources.Generation[slot] == m.Generation;
        bool visible = _fog.SeesNodeFootprint(_player, m.TypeId, m.Cell);
        if (!live && visible) // gone, and its ground is in sight: the player sees it is gone (before the next update drops it)
        {
            node = default;
            return false;
        }
        node = new SeenResource(new EntityHandle(slot, m.Generation), m.TypeId, m.Cell, live && visible ? _resources.Remaining[slot] : -1);
        return true;
    }

    /// <summary>The next resource node after slot <paramref name="slot"/> the player knows (start at -1); false when there is none.</summary>
    public bool NextResource(ref int slot, out SeenResource node)
    {
        int n = _resources.Capacity;
        for (int s = First(slot, n); s < n; s++)
        {
            if (!_fog.NodeAt(_player, s).Known || !TryGetResource(s, out node)) continue;
            slot = s;
            return true;
        }
        slot = n;
        node = default;
        return false;
    }

    // ---------- own orders' rules (M5-2) ----------

    /// <summary>
    /// Whether the player may queue a unit of <paramref name="unitTypeId"/> at its own building in slot
    /// <paramref name="buildingSlot"/> now: <see cref="World.CanTrain"/>, which reads only the player's own state (a finished
    /// own building, its queue, the player's techs, buildings and gold), so it reveals nothing; any other slot is
    /// <see cref="TrainError.NoBuilding"/>.
    /// </summary>
    public bool CanTrain(int buildingSlot, int unitTypeId, out TrainError reason) => _world.CanTrain(_player, buildingSlot, unitTypeId, out reason);

    /// <summary>M8-4 (Request 56 G4): the player's own count of <paramref name="unitTypeId"/> against its <c>maxAlive</c> (<see cref="World.UnitLimit"/>: own state only); false, both 0, for a type without a limit.</summary>
    public bool UnitLimit(int unitTypeId, out int count, out int limit) => _world.UnitLimit(_player, unitTypeId, out count, out limit);

    /// <summary>Whether the player may queue tech <paramref name="techId"/> at its own building in slot <paramref name="buildingSlot"/> now: <see cref="World.CanResearch"/> (own state only, as <see cref="CanTrain"/>).</summary>
    public bool CanResearch(int buildingSlot, int techId, out ResearchError reason) => _world.CanResearch(_player, buildingSlot, techId, out reason);

    /// <summary>
    /// M5-2: whether the player may place a building of <paramref name="typeId"/> with its anchor at
    /// <paramref name="anchorCell"/>, judged on what the player knows (docs/01 2026-10-09: <see cref="World.CanPlace"/> counts
    /// hidden enemy buildings, so the AI may not ask it). The rules, first broken reported: the type, the faction and its
    /// <c>requires</c>; the map; every footprint cell explored; terrain (passable, no ramp, one level: a cell blocked by a
    /// building or a node is judged by the next rules, not by the grid); the player's own buildings, enemy buildings it sees
    /// now, and its ghosts (the remembered footprint, also of a building gone unseen); resource nodes it knows (alive on its
    /// explored ground, or remembered after they went out of its sight); cost; a free building slot. Not checked: units in
    /// the way and the never-seal rule (the Build applies them, and a refused Build costs nothing). A hidden enemy building
    /// the player never saw doesn't refuse here (the Build will). Two answers read world-wide state, as the human's own build
    /// ghost (<see cref="World.CanPlace"/>) does, so the AI learns no more than a player (BUG-0573): the free building slot
    /// (the store is shared by every player) and a pocket cell a building or node freed out of sight left (it reads as terrain).
    /// Read-only and allocation-free.
    /// </summary>
    public bool CanPlace(int typeId, int anchorCell, out PlacementError reason)
    {
        reason = CheckPlace(typeId, anchorCell);
        return reason == PlacementError.None;
    }

    /// <summary>
    /// The rules of <see cref="CanPlace"/> that don't depend on the cell (the type, the player's faction, the type's
    /// <c>requires</c>, cost, a free building slot): when this fails, <see cref="CanPlace"/> fails at every anchor, so a site
    /// search can stop before it starts (BUG-0572). Reveals nothing <see cref="CanPlace"/> doesn't.
    /// </summary>
    public bool CanPlaceAnywhere(int typeId, out PlacementError reason)
    {
        reason = (uint)typeId >= (uint)_data.Buildings.Length ? PlacementError.UnknownType : CheckTypeRules(_data.Buildings[typeId]);
        if (reason == PlacementError.None) reason = CheckSpend(_data.Buildings[typeId]);
        return reason == PlacementError.None;
    }

    private PlacementError CheckTypeRules(BuildingDef def)
    {
        if (Faction != def.Faction) return PlacementError.WrongFaction;
        if (!Requirements.Met(_world, _player, def.RequiresTechs, def.RequiresBuildings)) return PlacementError.Requires;
        return PlacementError.None;
    }

    private PlacementError CheckSpend(BuildingDef def)
    {
        if (Gold < def.CostGold || Wood < def.CostWood) return PlacementError.CannotAfford;
        if (_buildings.FreeCount == 0) return PlacementError.StoreFull;
        return PlacementError.None;
    }

    private PlacementError CheckPlace(int typeId, int anchorCell)
    {
        if ((uint)typeId >= (uint)_data.Buildings.Length) return PlacementError.UnknownType;
        BuildingDef def = _data.Buildings[typeId];
        PlacementError typeRules = CheckTypeRules(def);
        if (typeRules != PlacementError.None) return typeRules;
        NavGrid g = _world.NavGrid;
        int w = g.Width;
        if ((uint)anchorCell >= (uint)(w * g.Height)) return PlacementError.OffMap;
        int x0 = anchorCell % w, y0 = anchorCell / w, fw = def.FootprintWidth, fh = def.FootprintHeight;
        if (x0 + fw > w || y0 + fh > g.Height) return PlacementError.OffMap;
        // Explored before terrain: the player judges ground it has seen.
        for (int y = y0; y < y0 + fh; y++)
            for (int x = x0; x < x0 + fw; x++)
                if (!_fog.IsExplored(_player, y * w + x)) return PlacementError.Unexplored;
        int level = g.LevelAt(x0, y0);
        for (int y = y0; y < y0 + fh; y++)
            for (int x = x0; x < x0 + fw; x++)
            {
                NavFlags f = g.FlagsAt(x, y);
                if ((f & NavFlags.Ramp) != 0 || g.LevelAt(x, y) != level) return PlacementError.Blocked;
                if ((f & NavFlags.Blocked) == 0) continue;
                // A live node on ground the player explored: it saw it (no match spawns nodes later).
                if ((f & NavFlags.Resource) != 0) return PlacementError.Blocked;
                if ((f & NavFlags.Building) == 0) return PlacementError.Blocked; // cliff, border, a pocket: terrain
                int k = _buildings.SlotAt(x, y);
                if (k >= 0 && KnowsBuilding(k)) return PlacementError.Blocked;
            }
        // Remembered enemy buildings (their footprint as last seen; one may be gone or have moved slot).
        if (_fog.GhostCount(_player) > 0)
        {
            ReadOnlySpan<BuildingGhost> list = _fog.Ghosts(_player);
            for (int s = 0; s < list.Length; s++)
            {
                BuildingGhost gh = list[s];
                if (!gh.Known) continue;
                BuildingDef gd = _data.Buildings[gh.TypeId];
                if (Overlaps(gh.Cell, gd.FootprintWidth, gd.FootprintHeight, x0, y0, fw, fh, w)) return PlacementError.Blocked;
            }
        }
        // Nodes the player remembers that are gone (felled out of its sight, BUG-0540): it still believes they stand.
        int nodes = _resources.HighWater; // no node was ever past it
        for (int s = 0; s < nodes; s++)
        {
            NodeMemory m = _fog.NodeAt(_player, s);
            if (!m.Known || _resources.Alive[s] && _resources.Generation[s] == m.Generation) continue;
            ResourceDef rd = _data.Resources[m.TypeId];
            if (Overlaps(m.Cell, rd.FootprintWidth, rd.FootprintHeight, x0, y0, fw, fh, w)) return PlacementError.Blocked;
        }
        return CheckSpend(def);
    }

    /// <summary>Whether the player knows live building slot <paramref name="k"/> is there: its own, one it sees now, or one its ghost list holds (same building).</summary>
    private bool KnowsBuilding(int k) =>
        _buildings.Owner[k] == _player || _fog.CanSeeBuilding(_player, k) || _fog.Ghosts(_player)[k].Generation == _buildings.Generation[k];

    /// <summary>Whether a footprint at <paramref name="cell"/> of <paramref name="aw"/> x <paramref name="ah"/> overlaps the rectangle (<paramref name="x0"/>, <paramref name="y0"/>, <paramref name="bw"/>, <paramref name="bh"/>).</summary>
    private static bool Overlaps(int cell, int aw, int ah, int x0, int y0, int bw, int bh, int width)
    {
        int ax = cell % width, ay = cell / width;
        return ax < x0 + bw && x0 < ax + aw && ay < y0 + bh && y0 < ay + ah;
    }

    /// <summary>The first slot a cursor at <paramref name="slot"/> looks at: the one after it, 0 before the start, <paramref name="n"/> (none) past the end (no overflow at <c>int.MaxValue</c>).</summary>
    private static int First(int slot, int n) => slot < 0 ? 0 : slot >= n ? n : slot + 1;
}
