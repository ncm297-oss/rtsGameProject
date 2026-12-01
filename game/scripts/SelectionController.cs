using System;
using Godot;
using Rts.Sim;
using Rts.Sim.Commands;
using Rts.Sim.Data;
using Rts.Sim.Entities;
using Rts.Sim.Orders;
using Rts.Sim.ViewApi;

namespace Rts.Game;

/// <summary>Selection, control groups, subgroups and unit orders for the local player (docs/02 "Controls and camera").</summary>
/// <remarks>
/// Left click selects the nearest own unit under the cursor, a 4 px drag box-selects own units by
/// their projected centres; Shift (<c>select_add</c>) toggles a clicked unit or adds a box. A
/// double-click or Ctrl + click (<c>select_type</c>) selects every own on-screen unit of the
/// clicked type. Right click, A + click, S and H all go through <see cref="Order"/>, as does the
/// minimap; M + click is a plain Move (M3-V2). A right click on a live resource node with a worker
/// selected is a Gather for the workers and a Move for the rest (<see cref="ContextOrder"/>, M3-V1),
/// on an own damaged building a Repair and on an own site a joining Build (M3-V2); the minimap's
/// right click is a Move, or an Attack on a visible enemy unit's dot (M4-V4). A right click whose ray meets a building's drawn box first means that building (its
/// footprint centre), not the ground behind it (<see cref="ContextTarget"/>, BUG-0108). With an own finished building
/// selected a right click (3D view or minimap) sets its rally point, and one on the building itself clears it (M3-V3);
/// the production card's train, research and queue-cancel presses enqueue through <see cref="Produce"/> and
/// <see cref="CancelQueueItem"/>. A left click that hits no unit selects the own building whose box it
/// hits (<see cref="SelectedBuilding"/>, M3-V2: alone, units cleared; a box never selects one). The
/// command card (<see cref="Card"/>) sees keys and clicks first while its build menu or ghost is up. A right click or an
/// A + click whose ray meets an enemy unit's drawn body or an enemy building's box first (<see cref="EnemyAt"/>, M4-V2) is an
/// <c>Attack</c> on it for every selected unit (<see cref="AttackOrder"/>; Shift queues), marked by the red
/// <see cref="TargetRing"/>; an own unit or building in front hides what is behind it, as the player sees it. M6-V8: a left
/// click that hits no unit and no own building selects the resource node whose drawn prop it hits first
/// (<see cref="SelectedResource"/>: alone, units and building cleared, no command; the panel shows what is left). Under the fog
/// (M4-V4) only what the screen draws is under the cursor: an enemy the <see cref="Fog"/> hides is neither a target nor a
/// building to right-click, so a click there means the ground. A fog ghost (M4-V5, a remembered enemy building drawn in
/// explored fog) is picked like a box: a right click or A + click on it is an Attack on its remembered handle, and a right
/// click with a building selected rallies to its remembered footprint. The geometry lives in the pure <see cref="ScreenPicker"/> and <see cref="GroundPicker"/>,
/// groups and subgroups in <see cref="ControlGroups"/> and <see cref="Rts.Sim.ViewApi.Subgroups"/>;
/// the sim is changed only through <see cref="Simulation.Enqueue"/>. A selection action that leaves
/// a changed, non-empty selection plays <see cref="SfxEvent.Select"/>; an order that enqueued
/// anything plays <see cref="SfxEvent.Command"/> (M2-6).
/// </remarks>
public partial class SelectionController : Node
{
    // Cached so per-frame and per-click lookups do not allocate a StringName from a string (BUG-0341).
    private static readonly StringName OrderQueue = "order_queue";

    /// <summary>The human player's index until the match setup screen exists.</summary>
    public const int LocalPlayer = 0;

    private static readonly StringName[] GroupActions =
        { "group_1", "group_2", "group_3", "group_4", "group_5", "group_6", "group_7", "group_8", "group_9" };

    private SimRunner _runner = null!;
    private RtsCamera _camera = null!;
    private SelectionRings _rings = null!;
    private ColorRect _box = null!;
    private Sfx? _sfx;

    private Vector2 _press;
    private bool _pressing, _boxing, _doubleClick;
    private static readonly int IssuedSlots = MaxKind() + 1;
    private readonly int[] _issued = new int[IssuedSlots];
    private CommandKind _target = CommandKind.Noop;
    // The ability armed by its card button or grid key (M4-V6a), meaningful while _target is UseAbility.
    private int _targetAbility = -1;

    // The selected building: slot and generation (view state only; -1 for none).
    private int _building = -1, _buildingGen;
    private int _shownOutline = -1, _shownOutlineGen;

    // The selected resource node (M6-V8): slot, and the type, anchor and generation it had when picked (view state only; -1 for none).
    private int _resource = -1, _resourceType, _resourceCell, _resourceGen;

    // Per unit type: in the worker slot (gathers on a right click on a node).
    private bool[] _isWorkerType = Array.Empty<bool>();

    // M6-V22: the order reader for the first Shift-placed building's rule, built once for the world it reads.
    private OrderPath? _orders;
    private World? _ordersOf;

    // M6-V23 (BUG-1501): per unit slot, the queued unit orders this controller sent that the sim has not applied yet (not
    // in the unit's queue), so the full-queue Build check counts them. A command sent while the tick number is T is due at
    // T + 1 and applies in the tick that starts at T + 1 (Simulation.Enqueue / CountDue), so two batches can be pending:
    // the latest (due _sentDue) and the one before it (due _sentDue - 1). Input bookkeeping only: a batch reads as 0 once
    // the tick it was due in has run, and everything does when the world changes.
    private int[] _sentDue = Array.Empty<int>(), _sentCount = Array.Empty<int>(), _sentPrevCount = Array.Empty<int>();
    private World? _sentOf;

    // M6-V16: per player, whether it is the local player's enemy (World.IsEnemy), built once for the world it was read from.
    private bool[] _enemies = Array.Empty<bool>();
    private World? _enemiesOf;

    // Per-slot projection scratch, filled on each click or box release.
    private System.Numerics.Vector2[] _screen = Array.Empty<System.Numerics.Vector2>();
    private float[] _radiusPx = Array.Empty<float>();
    private bool[] _candidate = Array.Empty<bool>();
    private int[] _picked = Array.Empty<int>();

    // The selection before the current selection action, to tell whether it changed (Select sound).
    private EntityHandle[] _before = Array.Empty<EntityHandle>();
    private int _beforeCount;

    /// <summary>The selected units.</summary>
    public SelectionSet Selection { get; private set; } = new(1);

    /// <summary>Control groups 1-9 (index 0-8).</summary>
    public ControlGroups Groups { get; private set; } = new(1);

    /// <summary>The selection's unit types and the active one (Tab).</summary>
    public Subgroups Subgroups { get; private set; } = new(1);

    /// <summary>True after A or M: the next left click on the map orders <see cref="TargetKind"/> there.</summary>
    /// <remarks>Ends on that click, on Esc, S, H, any right-click (3D view or minimap), or when the selection becomes empty.</remarks>
    public bool Targeting
    {
        get => _target != CommandKind.Noop;
        private set { if (!value) _target = CommandKind.Noop; }
    }

    /// <summary>The order the next targeting click gives: <see cref="CommandKind.AttackMove"/> (A), <see cref="CommandKind.Move"/> (M), <see cref="CommandKind.UseAbility"/> (an ability button, M4-V6a), or <see cref="CommandKind.Noop"/> when not targeting.</summary>
    public CommandKind TargetKind => _target;

    /// <summary>The ability id (index into <c>GameData.Abilities</c>) the next targeting click casts, or -1 when ability targeting is not armed (M4-V6a).</summary>
    public int TargetAbility => _target == CommandKind.UseAbility ? _targetAbility : -1;

    /// <summary>The unit the last ability order went to (M4-V6a); default before the first.</summary>
    public EntityHandle LastCaster { get; private set; }

    /// <summary>The command card that sees keys and clicks first (build menus, ghost); null without a HUD.</summary>
    public CommandCard? Card { get; set; }

    /// <summary>The Attack order's red ring (M4-V2); null draws none.</summary>
    public TargetRing? TargetRing { get; set; }

    /// <summary>The fog (M4-V4): a unit or building it hides is not under the cursor (no Attack, no context target); null sees everything.</summary>
    public FogOfWar? Fog { get; set; }

    /// <summary>Draws the selected building's footprint outline; null draws none.</summary>
    public BuildingOutline? Outline { get; set; }

    /// <summary>The selected building's slot, or -1 (M3-V2). A view selection: a dead or reused slot reads -1 from the next read on.</summary>
    public int SelectedBuilding
    {
        get
        {
            if (_building < 0 || _runner?.Simulation is not Simulation sim) return -1;
            BuildingStore b = sim.World.Buildings;
            if (!b.Alive[_building] || b.Generation[_building] != _buildingGen) _building = -1;
            return _building;
        }
    }

    /// <summary>The selected building's slot when it is an own finished building (it has a production queue and a rally point), else -1 (M3-V3).</summary>
    public int SelectedFinishedBuilding
    {
        get
        {
            int slot = SelectedBuilding;
            if (slot < 0) return -1;
            BuildingStore b = _runner.Simulation!.World.Buildings;
            return !b.UnderConstruction[slot] && b.Owner[slot] == LocalPlayer ? slot : -1;
        }
    }

    /// <summary>
    /// The selected resource node's slot, or -1 (M6-V8). It stays selected while the player's last-seen copy
    /// (<see cref="FogOfWar.Resources"/>) still draws it: a node felled or mined out where the player can't see it stays
    /// selected until its ground is seen again. Without a fog node, while the store's node lives.
    /// </summary>
    public int SelectedResource
    {
        get
        {
            if (_resource < 0 || _runner?.Simulation is not Simulation sim) return -1;
            World world = sim.World;
            if (Fog?.Resources(world) is SeenResources seen)
            {
                if (!seen.Alive[_resource] || seen.TypeId[_resource] != _resourceType || seen.Cell[_resource] != _resourceCell) _resource = -1;
            }
            else if (!world.Resources.Alive[_resource] || world.Resources.Generation[_resource] != _resourceGen) _resource = -1;
            return _resource;
        }
    }

    /// <summary>Selects resource node <paramref name="slot"/> alone (units and building cleared, targeting ended; M6-V8); false (nothing changed) when no node is drawn there.</summary>
    public bool SelectResource(int slot)
    {
        if (_runner?.Simulation is not Simulation sim) return false;
        World world = sim.World;
        SeenResources? seen = Fog?.Resources(world);
        ResourceStore r = world.Resources;
        if ((uint)slot >= (uint)r.Capacity || !(seen != null ? seen.Alive[slot] : r.Alive[slot])) return false;
        Selection.Clear();
        Subgroups.Update(Selection.Items, world.Units.TypeId, reset: true);
        Targeting = false;
        ClearBuilding();
        _resource = slot;
        _resourceType = seen != null ? seen.TypeId[slot] : r.TypeId[slot];
        _resourceCell = seen != null ? seen.Cell[slot] : r.Cell[slot];
        _resourceGen = r.Generation[slot];
        return true;
    }

    /// <summary>
    /// The resource node whose drawn prop the camera ray at <paramref name="screen"/> meets first (M6-V8): the nodes as the
    /// player last saw them (<see cref="FogOfWar.Resources"/>, so a remembered tree in explored fog is clickable and an unseen
    /// one isn't), hidden by terrain and by any building box or ghost the screen draws in front; -1 for none.
    /// </summary>
    public int PickResource(Vector2 screen)
    {
        if (_runner?.Simulation is not Simulation sim) return -1;
        ResourcePicks++;
        World world = sim.World;
        Vector3 o = _camera.ProjectRayOrigin(screen), d = _camera.ProjectRayNormal(screen).Normalized();
        System.Numerics.Vector3 so = new(o.X, o.Y, o.Z), sd = new(d.X, d.Y, d.Z);
        SeenResources? seen = Fog?.Resources(world);
        ResourceStore r = world.Resources;
        int node = seen != null
            ? ResourcePicker.PickRay(world.NavGrid, world.Data.Resources, seen.Alive, seen.TypeId, seen.Cell, world.Heightmap, so, sd, PropsView.Shape, out float nodeT)
            : ResourcePicker.PickRay(world.NavGrid, world.Data.Resources, r.Alive, r.TypeId, r.Cell, world.Heightmap, so, sd, PropsView.Shape, out nodeT);
        if (node < 0) return -1;
        FogView? fog = Fog?.Refreshed(world);
        // M6-VH9 (BUG-1681): buildings and ghosts by their drawn shapes; a node seen through a model's gaps is the node.
        BuildingOnRay(world, fog, -1, o, d, out float buildingT);
        GhostOnRay(world, fog, o, d, out float ghostT);
        return nodeT < buildingT && nodeT <= ghostT ? node : -1;
    }

    /// <summary>Calls of <see cref="PickResource"/> so far (M6-V27: a left click on open ground walks the ray for nodes once).</summary>
    public int ResourcePicks { get; private set; }

    /// <summary>Drops the resource node selection, if any.</summary>
    public void ClearResource() => _resource = -1;

    /// <summary>
    /// False in replay playback (M6-V9): no order of any kind reaches the sim. A right click orders nothing, A / M / an ability
    /// arm nothing, S / H and the card's keys send nothing, and every public order call (<see cref="Order"/>,
    /// <see cref="ContextOrder"/>, <see cref="AttackOrder"/>, <see cref="RallyOrder"/>, <see cref="Produce"/>, <see cref="OrderBuild"/>
    /// ...) returns without enqueuing. Selection, control groups and Tab still work. True in a live match.
    /// </summary>
    public bool OrdersEnabled { get; set; } = true;

    /// <summary>Orders dropped because the command queue was too full to take a whole order (logged).</summary>
    public int DroppedOrders { get; private set; }

    /// <summary>Commands of <paramref name="kind"/> enqueued by <see cref="Order"/> so far (one per unit).</summary>
    public int IssuedCount(CommandKind kind) => (uint)kind < (uint)_issued.Length ? _issued[(int)kind] : 0;

    public override void _Ready()
    {
        _box = GetNode<ColorRect>("BoxLayer/Box");
        _box.Visible = false;
    }

    /// <summary>Connects the controller to the match; call once after the sim exists.</summary>
    /// <param name="sfx">Where selection and order sounds go; null plays none.</param>
    public void Init(SimRunner runner, RtsCamera camera, SelectionRings rings, Sfx? sfx = null)
    {
        _runner = runner;
        _sfx = sfx;
        _camera = camera;
        _rings = rings;
        World world = runner.Simulation!.World;
        int capacity = world.Units.Capacity;
        Selection = new SelectionSet(capacity);
        Groups = new ControlGroups(capacity);
        Subgroups = new Subgroups(Math.Max(1, world.Data.Units.Length));
        _isWorkerType = new bool[world.Data.Units.Length];
        for (int t = 0; t < _isWorkerType.Length; t++) _isWorkerType[t] = world.Data.Units[t].Slot == UnitSlot.Worker;
        _screen = new System.Numerics.Vector2[capacity];
        _radiusPx = new float[capacity];
        _candidate = new bool[capacity];
        _picked = new int[capacity];
        _before = new EntityHandle[capacity];
        _boxTops = new float[world.Data.Buildings.Length];
        for (int t = 0; t < _boxTops.Length; t++) _boxTops[t] = BuildingViews.DrawnHeight(world.Data.Buildings[t]);
        _rings.Init(capacity);
    }

    public override void _Process(double delta)
    {
        if (_runner?.Simulation is not Simulation sim) return;
        World world = sim.World;
        UnitStore u = world.Units;
        Selection.Prune(u.Alive, u.Generation);
        Groups.Prune(u.Alive, u.Generation);
        Groups.PruneBuildings(world.Buildings.Alive, world.Buildings.Generation);
        // Nothing left to attack-move: the next click must be a normal selection click (BUG-0067).
        if (Selection.Count == 0) Targeting = false;
        // A death keeps the active subgroup while its type is still selected.
        Subgroups.Update(Selection.Items, u.TypeId, reset: false);
        _rings.Sync(world, (float)_runner.Alpha, Selection.Items);
        SyncOutline(world);
    }

    /// <summary>Clears a dead or reused building selection and keeps the footprint outline on the selected building; touches the outline only when the selection changes. Allocation-free.</summary>
    public void SyncOutline(World world)
    {
        int slot = SelectedBuilding;
        int gen = slot >= 0 ? world.Buildings.Generation[slot] : 0;
        if (slot == _shownOutline && gen == _shownOutlineGen) return;
        _shownOutline = slot;
        _shownOutlineGen = gen;
        if (slot >= 0) Outline?.ShowFor(world, slot);
        else Outline?.HideOutline();
    }

    public override void _Notification(int what)
    {
        // BUG-0580: a paused node gets no input, so a select release while the match is paused never arrives; the press
        // (and its box) is dropped at the pause rather than left live after Resume. Nothing is selected by the dropped press.
        if (what == NotificationPaused || what == NotificationUnpaused) DropPress();
    }

    /// <summary>True between a <c>select</c> press and its release (a click or box under way).</summary>
    public bool Pressing => _pressing;

    private void DropPress()
    {
        _pressing = false;
        _boxing = false;
        if (_box != null) _box.Visible = false;
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (_runner?.Simulation == null) return;
        if (e is InputEventMouseButton mb)
        {
            if (mb.IsActionPressed("select"))
            {
                // A placement ghost takes the click: a green one places, a red one does nothing; it never selects.
                if (Card != null && Card.GhostActive)
                {
                    Card.GhostClick(Input.IsActionPressed(OrderQueue), mb.Position);
                    return;
                }
                // The selection may have died since the last _Process; then this is a normal click (BUG-0067).
                if (Targeting) PruneSelection();
                // While targeting, a left click is the order's point and never selects; off the map it does nothing.
                if (Targeting)
                {
                    AttackMoveClick(mb.Position);
                    return;
                }
                _pressing = true;
                _boxing = false;
                _doubleClick = mb.DoubleClick;
                _press = mb.Position;
            }
            else if (mb.IsActionReleased("select") && _pressing)
            {
                _pressing = false;
                _box.Visible = false;
                FinishSelect(mb.Position);
            }
            else if (mb.IsActionPressed("command"))
            {
                if (!OrdersEnabled) return; // M6-V9: playback, a right click means nothing
                if (Card != null && Card.MenuOpen) Card.CloseMenu(); // closes a build menu (and its ghost), orders nothing
                else if (Targeting) CancelTargeting(); // right click cancels targeting and orders nothing
                else CommandAt(mb.Position, Input.IsActionPressed(OrderQueue));
            }
        }
        else if (e is InputEventMouseMotion motion && _pressing)
        {
            if (!_boxing && ScreenPicker.IsDrag(ToNumerics(_press), ToNumerics(motion.Position))) _boxing = true;
            if (_boxing)
            {
                _box.Position = _press.Min(motion.Position);
                _box.Size = (motion.Position - _press).Abs();
                _box.Visible = true;
            }
        }
        else if (e is InputEventKey) HandleKey(e);
    }

    private void HandleKey(InputEvent e)
    {
        // Build menus own the grid keys while open (docs/02 "Grid hotkeys"); B / V and a site's Cancel too.
        if (Card != null && Card.HandleKey(e)) return;
        bool queued = Input.IsActionPressed(OrderQueue);
        if (e.IsActionPressed("order_cancel")) CancelTargeting();
        else if (e.IsActionPressed("order_attack_move")) BeginAttackMove();
        else if (e.IsActionPressed("order_move")) BeginMove();
        else if (OrdersEnabled && (e.IsActionPressed("order_stop") || e.IsActionPressed("order_hold")))
        {
            Targeting = false;
            Order(e.IsActionPressed("order_stop") ? CommandKind.Stop : CommandKind.HoldPosition, null, queued);
        }
        else if (e.IsActionPressed("subgroup_next")) Subgroups.Next();
        else
        {
            for (int g = 0; g < GroupActions.Length; g++)
            {
                if (!e.IsActionPressed(GroupActions[g])) continue;
                GroupKey(g);
                return;
            }
        }
    }

    /// <summary>What A does: arms attack-move targeting, only when something is selected.</summary>
    public void BeginAttackMove() => _target = OrdersEnabled && Selection.Count > 0 ? CommandKind.AttackMove : CommandKind.Noop;

    /// <summary>What M does (M3-V2): arms Move targeting (a plain move ignoring enemies, today what a right click on ground does), only when something is selected.</summary>
    public void BeginMove() => _target = OrdersEnabled && Selection.Count > 0 ? CommandKind.Move : CommandKind.Noop;

    /// <summary>
    /// What an ability button or its grid key does (M4-V6a): arms targeting for ability <paramref name="abilityId"/> when
    /// some selected unit has it off cooldown (<see cref="AbilityCaster.SoonestReady"/>); false (nothing armed, any
    /// other targeting left as it was) otherwise. M4-V6d: a no-target ability (<see cref="AbilityCaster.IsNoTarget"/>:
    /// <see cref="AbilityKind.SelfAura"/>, and <see cref="AbilityKind.Summon"/> since M4-V7) arms
    /// nothing: the press casts at once (<see cref="SelfAbilityOrder"/>, queued when <paramref name="queued"/>) and ends any
    /// targeting; true if it enqueued.
    /// </summary>
    public bool BeginAbility(int abilityId, bool queued = false)
    {
        if (!OrdersEnabled) return false;
        if (_runner?.Simulation is not Simulation sim) return false;
        World world = sim.World;
        if ((uint)abilityId >= (uint)world.Data.Abilities.Length) return false;
        // M8-V1: an ability whose requires the local player has not met arms nothing and casts nothing (its button is greyed).
        if (!world.IsAbilityUnlocked(LocalPlayer, abilityId)) return false;
        Selection.Prune(world.Units.Alive, world.Units.Generation);
        if (SoonestReady(abilityId) != 0) return false;
        if (AbilityCaster.IsNoTarget(world.Data.Abilities[abilityId].Kind))
        {
            Targeting = false;
            return SelfAbilityOrder(abilityId, queued);
        }
        _target = CommandKind.UseAbility;
        _targetAbility = abilityId;
        return true;
    }

    /// <summary>
    /// The selected unit that would cast no-target ability <paramref name="abilityId"/> now (M4-V6d): <see cref="PickCaster"/>
    /// at the selection's <see cref="AbilityCaster.Lead"/> (the first selected unit with the ability), so the lead casts when
    /// it is ready and free, else the ready free one nearest it; -1 for none. Allocation-free.
    /// </summary>
    public int SelfCaster(int abilityId, bool queued, out int index)
    {
        index = -1;
        if (_runner?.Simulation is not Simulation sim || (uint)abilityId >= (uint)sim.World.Data.Abilities.Length) return -1;
        UnitStore u = sim.World.Units;
        if (!AbilityCaster.Lead(Selection.Items, u.Alive, u.Generation, u.TypeId, u.Position, sim.World.Data.Units, abilityId, out System.Numerics.Vector2 lead))
            return -1;
        return PickCaster(abilityId, lead, queued, out index);
    }

    /// <summary>
    /// The no-target cast (M4-V6d, docs/03 "For the view (M4-V6d)"): exactly one <c>UseAbility</c> of
    /// <paramref name="abilityId"/> for <see cref="SelfCaster"/>'s unit at that unit's own position (the sim ignores the
    /// point but needs one on the map), queued when <paramref name="queued"/>; one Command sound. Nothing when no selected
    /// unit is ready (a queued press: ready and free) or the command queue is full. Returns true if it enqueued.
    /// </summary>
    public bool SelfAbilityOrder(int abilityId, bool queued)
    {
        if (!OrdersEnabled) return false;
        if (_runner?.Simulation is not Simulation sim) return false;
        if (!sim.World.IsAbilityUnlocked(LocalPlayer, abilityId)) return false; // M8-V1: locked, sends nothing
        Selection.Prune(sim.World.Units.Alive, sim.World.Units.Generation);
        int caster = SelfCaster(abilityId, queued, out int index);
        if (caster < 0 || !RoomFor(sim, 1, "Ability")) return false;
        SendCast(sim, abilityId, caster, index, sim.World.Units.Position[caster], queued);
        return true;
    }

    /// <summary>
    /// The point an ability click at <paramref name="screen"/> aims at (M4-V6a): an enemy unit drawn under the cursor
    /// (<see cref="EnemyAt"/>) gives its position, so a click on a body means the unit and not the ground behind it; else
    /// the ground under the ray. False when the ray meets neither. Allocation-free.
    /// </summary>
    public bool AbilityPoint(Vector2 screen, out System.Numerics.Vector2 point)
    {
        point = default;
        if (_runner?.Simulation is not Simulation sim) return false;
        World world = sim.World;
        if (EnemyAt(screen, out EntityHandle enemy, out bool isBuilding) && !isBuilding && world.Units.IsAlive(enemy))
        {
            point = world.Units.Position[enemy.Index];
            return true;
        }
        Vector3 o = _camera.ProjectRayOrigin(screen), d = _camera.ProjectRayNormal(screen);
        if (!GroundPicker.TryPick(world.Heightmap, new(o.X, o.Y, o.Z), new(d.X, d.Y, d.Z), out System.Numerics.Vector3 hit)) return false;
        point = new System.Numerics.Vector2(hit.X, hit.Z);
        return true;
    }

    /// <summary>The selected unit that would cast ability <paramref name="abilityId"/> at <paramref name="point"/> (<see cref="AbilityCaster.PickCaster"/>: the nearest ready one, a free one before one already casting, queued or sent it this tick), its list index in <paramref name="index"/>; -1 for none.</summary>
    public int PickCaster(int abilityId, System.Numerics.Vector2 point, bool queued, out int index)
    {
        index = -1;
        if (_runner?.Simulation is not Simulation sim || (uint)abilityId >= (uint)sim.World.Data.Abilities.Length) return -1;
        World world = sim.World;
        ForgetIfNewMatch(sim);
        UnitStore u = world.Units;
        return AbilityCaster.PickCaster(Selection.Items, u.Alive, u.Generation, u.TypeId, u.Position, u.CastAbility, u.AbilityReadyTick,
            u.QueueCount, u.QueueKind, u.QueueTypeId, _sentCasts.For(world.TickNumber, abilityId),
            world.Data.Units, abilityId, world.TickNumber, point, queued, out index);
    }

    // The casters sent a UseAbility whose command has not applied yet (BUG-0370): a second click before it applies passes them over.
    private readonly SentCasts _sentCasts = new();

    // The match the per-tick click memories (sent casters, the last Cancel) belong to; a new Simulation clears them (BUG-0250 item 3).
    private Simulation? _memorySim;

    private void ForgetIfNewMatch(Simulation sim)
    {
        if (ReferenceEquals(sim, _memorySim)) return;
        _memorySim = sim;
        _sentCasts.Clear();
        (_cancelSlot, _cancelGeneration, _cancelTick) = (-1, 0, -1);
    }

    /// <summary>What the ability button shows for ability <paramref name="abilityId"/> (<see cref="AbilityCaster.SoonestReady"/> over the selection, live units only): 0 when a selected unit with it is off cooldown, else the fewest ticks until one is; -1 when none has it.</summary>
    public int SoonestReady(int abilityId)
    {
        if (_runner?.Simulation is not Simulation sim || (uint)abilityId >= (uint)sim.World.Data.Abilities.Length) return -1;
        World world = sim.World;
        UnitStore u = world.Units;
        return AbilityCaster.SoonestReady(Selection.Items, u.Alive, u.Generation, u.TypeId, u.AbilityReadyTick, world.Data.Units, abilityId, world.TickNumber);
    }

    /// <summary>
    /// The ability order (M4-V6a, docs/02 "Ability system"): exactly one <c>UseAbility</c> of <paramref name="abilityId"/>
    /// at <paramref name="point"/> for the nearest ready selected caster (<see cref="PickCaster"/>), queued when
    /// <paramref name="queued"/>; one Command sound. Nothing when no selected unit is ready, the point is not finite or the
    /// command queue is full. The sim walks the caster into range and drops what it refuses. Returns true if it enqueued.
    /// </summary>
    public bool AbilityOrder(int abilityId, System.Numerics.Vector2 point, bool queued)
    {
        if (!OrdersEnabled) return false;
        if (_runner?.Simulation is not Simulation sim || !float.IsFinite(point.X) || !float.IsFinite(point.Y)) return false;
        // M8-V1: locked again since the targeting was armed (a required building lost): the sim would refuse it; send nothing.
        if (!sim.World.IsAbilityUnlocked(LocalPlayer, abilityId)) return false;
        Selection.Prune(sim.World.Units.Alive, sim.World.Units.Generation);
        int caster = PickCaster(abilityId, point, queued, out int index);
        if (caster < 0 || !RoomFor(sim, 1, "Ability")) return false;
        SendCast(sim, abilityId, caster, index, point, queued);
        return true;
    }

    private void SendCast(Simulation sim, int abilityId, int caster, int index, System.Numerics.Vector2 point, bool queued)
    {
        var h = new EntityHandle(caster, sim.World.Units.Generation[caster]);
        SendUnitOrder(sim, Command.UseAbility(LocalPlayer, h, index, point, queued));
        _sentCasts.Note(sim.World.TickNumber + 1, abilityId, h); // Enqueue stamps it for the next tick number
        LastCaster = h;
        _issued[(int)CommandKind.UseAbility]++;
        _sfx?.Play(SfxEvent.Command);
    }

    /// <summary>What a left click at <paramref name="screen"/> does while targeting: gives the armed order (<see cref="TargetKind"/>: attack-move after A, move after M) at the ground there (queued while <c>order_queue</c> is held) and disarms; false (still armed) when not targeting or off the map. After A, a click on an enemy unit or building (<see cref="EnemyAt"/>) is an <c>Attack</c> on it instead (M4-V2). After an ability button, the click is one <see cref="AbilityOrder"/> at <see cref="AbilityPoint"/> (M4-V6a), and disarms even when no caster is ready; with <c>order_queue</c> held and the cast sent it stays armed for the next queued cast (M4-V6b, BUG-0342).</summary>
    public bool AttackMoveClick(Vector2 screen)
    {
        if (!Targeting || !OrdersEnabled) return false;
        bool queued = Input.IsActionPressed(OrderQueue);
        if (_target == CommandKind.UseAbility)
        {
            if (!AbilityPoint(screen, out System.Numerics.Vector2 point)) return false;
            int ability = _targetAbility;
            bool sent = AbilityOrder(ability, point, queued);
            // Shift keeps the ability armed after a cast went out, so several casts queue from one key press (BUG-0342,
            // the common RTS convention); right-click or Esc ends it. A click that sent nothing disarms as before.
            if (!(queued && sent)) Targeting = false;
            return sent;
        }
        if (_target == CommandKind.AttackMove && EnemyAt(screen, out EntityHandle enemy, out bool isBuilding))
        {
            AttackOrder(enemy, isBuilding, queued);
            Targeting = false;
            return true;
        }
        if (!OrderAt(_target, screen, queued)) return false;
        Targeting = false;
        return true;
    }

    /// <summary>Ends A-targeting without ordering anything (Esc, or a right-click on the 3D view or the minimap).</summary>
    public void CancelTargeting() => Targeting = false;

    // Ctrl + digit assigns, Shift + digit adds (Ctrl wins when both are held), a plain digit recalls;
    // a second quick recall of the same group centres the camera on it. M6-V7: with a building selected, Ctrl or Shift +
    // digit makes the group that building alone (a group is units or one building, as the selection is); recalling it
    // selects the building (card and panel follow) and a double-tap centres on its footprint.
    private void GroupKey(int g)
    {
        World world = _runner.Simulation!.World;
        UnitStore u = world.Units;
        BuildingStore b = world.Buildings;
        Selection.Prune(u.Alive, u.Generation);
        int building = SelectedBuilding;
        if (Input.IsActionPressed("group_assign") || Input.IsActionPressed("group_add"))
        {
            if (building >= 0) Groups.AssignBuilding(g, b.HandleOf(building));
            else if (Input.IsActionPressed("group_assign"))
            {
                if (Selection.Count > 0) Groups.Assign(g, Selection.Items); // an empty selection never wipes a group
            }
            else Groups.Add(g, Selection.Items);
            return;
        }
        int held = Groups.RecallBuilding(g, b.Alive, b.Generation);
        if (held >= 0)
        {
            if (held != building) _sfx?.Play(SfxEvent.Select);
            SelectBuilding(held);
        }
        else
        {
            SnapshotSelection();
            if (Groups.Recall(g, Selection, u.Alive, u.Generation) == 0) return;
            SelectionChanged();
            PlaySelectIfChanged();
        }
        if (Groups.Tap(g, Time.GetTicksMsec() / 1000.0)
            && (Groups.TryBuildingCentre(g, b, world.Data.Buildings, world.NavGrid, out System.Numerics.Vector2 centre)
                || Groups.TryMean(g, u.Position, u.Alive, u.Generation, out centre)))
            _camera.SetFocus(centre.X, centre.Y);
    }

    /// <summary>Screen position (pixels) of a unit's body centre as the picker sees it; false if behind the camera.</summary>
    public bool TryScreenPosition(int slot, out Vector2 screen)
    {
        World world = _runner.Simulation!.World;
        Vector3 p = BodyCentre(world, slot, (float)_runner.Alpha);
        screen = _camera.UnprojectPosition(p);
        return !_camera.IsPositionBehind(p);
    }

    private void FinishSelect(Vector2 release)
    {
        bool add = Input.IsActionPressed("select_add");
        if (_boxing || ScreenPicker.IsDrag(ToNumerics(_press), ToNumerics(release)))
        {
            _boxing = false;
            BoxSelect(_press, release, add);
            return;
        }
        SnapshotSelection();
        Project();
        UnitStore u = _runner.Simulation!.World.Units;
        int slot = ScreenPicker.PickClick(_screen, _radiusPx, _candidate, ToNumerics(release));
        // M6-VH9 (BUG-1630): an own unit behind a building's drawn shape is hidden there; the click means what is in front.
        if (slot >= 0 && HiddenByBuilding(slot, release)) slot = -1;
        // M6-VH9 (BUG-1681): a resource node PickResource gives is drawn in front of every building on the ray (a model's air
        // included), so it comes before the building pick (PickBuilding gives none there); a node behind a drawn building is not given.
        int node = slot < 0 ? PickResource(release) : -1;
        // M6-V27: node < 0 is PickBuilding's own resource check already answered, so the ray is walked for nodes once a click.
        int building = slot < 0 && node < 0 ? OwnBuildingAt(release) : -1;
        if (building >= 0)
        {
            // A building is selected alone (M3-V2), Shift or not.
            int was = SelectedBuilding;
            SelectBuilding(building);
            if (was != building) _sfx?.Play(SfxEvent.Select);
            return;
        }
        if (slot < 0)
        {
            // M6-V8: a resource node is selected alone, Shift or not, like a building; it sends no command.
            if (node >= 0)
            {
                int was = SelectedResource;
                SelectResource(node);
                if (was != node) _sfx?.Play(SfxEvent.Select);
                return;
            }
            // Shift + click on empty ground keeps the selection, as in most RTS games.
            if (!add)
            {
                Selection.Clear();
                ClearBuilding();
                ClearResource();
            }
        }
        else if (_doubleClick || Input.IsActionPressed("select_type")) SelectType(u.TypeId[slot], add);
        else if (add) Selection.Toggle(new EntityHandle(slot, u.Generation[slot]));
        else
        {
            Selection.Clear();
            Selection.Add(new EntityHandle(slot, u.Generation[slot]));
        }
        SelectionChanged();
        PlaySelectIfChanged();
    }

    /// <summary>What a box drag from <paramref name="from"/> to <paramref name="to"/> (screen pixels) does: selects the own units whose centres are inside, added to the selection when <paramref name="add"/> (Shift); returns the selection size.</summary>
    public int BoxSelect(Vector2 from, Vector2 to, bool add)
    {
        SnapshotSelection();
        Project();
        UnitStore u = _runner.Simulation!.World.Units;
        int n = ScreenPicker.PickBox(_screen, _candidate, ToNumerics(from), ToNumerics(to), _picked);
        // A box never selects a building; a plain one drops it like the units.
        if (!add)
        {
            Selection.Clear();
            ClearBuilding();
            ClearResource();
        }
        for (int i = 0; i < n; i++) Selection.Add(new EntityHandle(_picked[i], u.Generation[_picked[i]]));
        SelectionChanged();
        PlaySelectIfChanged();
        return Selection.Count;
    }

    // Remembers the live selection before a selection action; leaves targeting alone (QaH1: a recall keeps A armed).
    private void SnapshotSelection()
    {
        UnitStore u = _runner.Simulation!.World.Units;
        Selection.Prune(u.Alive, u.Generation);
        Selection.Items.CopyTo(_before);
        _beforeCount = Selection.Count;
    }

    // Select sound when the action left a non-empty selection that differs (as a set) from the snapshot.
    private void PlaySelectIfChanged()
    {
        if (Selection.Count == 0) return;
        bool same = Selection.Count == _beforeCount;
        for (int i = 0; same && i < _beforeCount; i++) same = Selection.Contains(_before[i]);
        if (!same) _sfx?.Play(SfxEvent.Select);
    }

    // Every own on-screen unit of the type (Project() has run): a box over the whole viewport, filtered by type.
    private void SelectType(int type, bool add)
    {
        UnitStore u = _runner.Simulation!.World.Units;
        Vector2 view = _camera.GetViewport().GetVisibleRect().Size;
        int n = ScreenPicker.PickBox(_screen, _candidate, System.Numerics.Vector2.Zero, ToNumerics(view), _picked);
        if (!add) Selection.Clear();
        for (int i = 0; i < n; i++)
        {
            int s = _picked[i];
            if (u.TypeId[s] == type) Selection.Add(new EntityHandle(s, u.Generation[s]));
        }
    }

    // A selection the player made: the first subgroup becomes active; selected units replace a selected building.
    private void SelectionChanged()
    {
        UnitStore u = _runner.Simulation!.World.Units;
        PruneSelection();
        Subgroups.Update(Selection.Items, u.TypeId, reset: true);
        if (Selection.Count > 0)
        {
            ClearBuilding();
            ClearResource();
        }
    }

    /// <summary>Selects own building slot <paramref name="slot"/> alone (units cleared, targeting ended); false (nothing changed) for a dead slot or another player's building.</summary>
    public bool SelectBuilding(int slot)
    {
        if (_runner?.Simulation is not Simulation sim) return false;
        BuildingStore b = sim.World.Buildings;
        if ((uint)slot >= (uint)b.Capacity || !b.Alive[slot] || b.Owner[slot] != LocalPlayer) return false;
        Selection.Clear();
        Subgroups.Update(Selection.Items, sim.World.Units.TypeId, reset: true);
        Targeting = false;
        ClearResource();
        _building = slot;
        _buildingGen = b.Generation[slot];
        return true;
    }

    /// <summary>Drops the building selection, if any.</summary>
    public void ClearBuilding() => _building = -1;

    /// <summary>
    /// The building views whose drawn heights picking follows (M6-VH9, BUG-1630: <see cref="BuildingViews.PickTops"/>,
    /// <see cref="BuildingViews.SiteHeights"/>) and whose models hide the units behind them; null (before <c>Match</c> sets it, or
    /// in a scene without building views) picks each type at its box's drawn height.
    /// </summary>
    public BuildingViews? Buildings { get; set; }

    // Each type's box height (BuildingViews.DrawnHeight), made in Init: the heights without building views.
    private float[] _boxTops = Array.Empty<float>();

    private ReadOnlySpan<float> PickTops => Buildings is BuildingViews v && v.PickTops.Length > 0 ? v.PickTops : _boxTops;
    private ReadOnlySpan<float> SiteHeights => Buildings is BuildingViews v && v.SiteHeights.Length > 0 ? v.SiteHeights : _boxTops;

    /// <summary>
    /// True when a drawn building hides own unit <paramref name="slot"/> where <paramref name="screen"/> is (M6-VH9, BUG-1630):
    /// on the camera ray through the click the building is met before the unit's body (its pick box, and for a model its
    /// triangles: the box is wider than many models), and it covers the unit's top as well. A click there means the building,
    /// not the unit behind it; a unit whose head shows over a low building (a worker behind its site) is still the unit.
    /// </summary>
    public bool HiddenByBuilding(int slot, Vector2 screen)
    {
        World world = _runner.Simulation!.World;
        Vector3 o = _camera.ProjectRayOrigin(screen), d = _camera.ProjectRayNormal(screen).Normalized();
        float alpha = (float)_runner.Alpha;
        // The unit's near side on the click's ray (the click is anywhere on its disc; its centre less its radius is near enough).
        if (!BuildingInFront(world, o, d, (BodyCentre(world, slot, alpha) - o).Length() - world.Units.Radius[slot])) return false;
        Vector3 top = UnitViews.GroundPoint(world, slot, alpha) + new Vector3(0f, UnitViews.DrawnHeight(world.Data.Units[world.Units.TypeId[slot]]), 0f);
        Vector3 toTop = top - o;
        return BuildingInFront(world, o, toTop.Normalized(), toTop.Length());
    }

    // True when a drawn building (a box, or a model's triangles) is met on the ray from o along the unit d within `within` meters.
    private bool BuildingInFront(World world, Vector3 o, Vector3 d, float within) =>
        BuildingOnRay(world, Fog?.Refreshed(world), -1, o, d, out float t) >= 0 && t < within;

    /// <summary>
    /// The own building a left click at screen point <paramref name="screen"/> selects, or -1: the own building whose drawn shape
    /// is met first (<see cref="BuildingOnRay"/>: a model's pick box met only in its air still picks it when no other own
    /// building is drawn on the ray), unless a resource node is drawn in front of it there (<see cref="PickResource"/>, M6-VH9
    /// BUG-1681: a tree seen through the Keep's gaps is the tree, for the left click as for the right) or another player's
    /// building, live or remembered, is drawn in front of it there (M6-V27, BUG-1682: the click then selects nothing).
    /// </summary>
    public int PickBuilding(Vector2 screen)
    {
        int building = OwnBuildingAt(screen);
        return building >= 0 && PickResource(screen) >= 0 ? -1 : building;
    }

    // PickBuilding without the resource check (FinishSelect has already asked PickResource: M6-V27, one ray walk a click).
    // M6-V27 (BUG-1682): the own building drawn first, unless another player's building (or a remembered one) is drawn in
    // front of it on the ray: the click then means that building, which a left click doesn't select, so nothing (the
    // BUG-1630 pattern). A building met only in its model's air (AirDistance) is in front of nothing.
    private int OwnBuildingAt(Vector2 screen)
    {
        World world = _runner.Simulation!.World;
        Vector3 o = _camera.ProjectRayOrigin(screen), d = _camera.ProjectRayNormal(screen).Normalized();
        int building = BuildingOnRay(world, null, LocalPlayer, o, d, out float ownT);
        if (building < 0) return -1;
        FogView? fog = Fog?.Refreshed(world);
        int front = BuildingOnRay(world, fog, -1, o, d, out float frontT);
        if (front >= 0 && front != building && world.Buildings.Owner[front] != LocalPlayer && frontT < ownT) return -1;
        if (GhostOnRay(world, fog, o, d, out float ghostT) >= 0 && ghostT < ownT) return -1;
        return building;
    }

    /// <summary>
    /// The ray distance <see cref="BuildingOnRay"/> and <see cref="GhostOnRay"/> give a building met only in its model's pick box,
    /// not on its triangles (its air): farther than anything drawn, so the air means the building only when nothing else drawn
    /// is on the ray (M6-VH9, BUG-1681).
    /// </summary>
    public const float AirDistance = float.MaxValue;

    // Scratch copies of a shown list for the drawn-shape picks (a building met in its air is struck off and the ray picked
    // again), sized once per store.
    private bool[] _drawnShown = Array.Empty<bool>();

    /// <summary>
    /// The building of <paramref name="owner"/> (any owner when negative; only those the fog draws when <paramref name="fog"/>
    /// is set) whose drawn shape the ray from <paramref name="o"/> along the unit <paramref name="d"/> meets first (M6-VH9,
    /// BUG-1681), its distance in <paramref name="t"/>: a box type or a site at its box (<see cref="BuildingPicker.PickRay"/>
    /// at the drawn heights), a model at its triangles (<see cref="BuildingViews.ModelRayDistance"/>), so what is seen through a
    /// model's gaps or over its roof is not behind its pick box. When the ray meets no drawn shape but enters a model's pick box,
    /// that building with <see cref="AirDistance"/>. -1 and +infinity for none. Allocation-free after the first call.
    /// </summary>
    public int BuildingOnRay(World world, FogView? fog, int owner, Vector3 o, Vector3 d, out float t) =>
        DrawnOnRay(world, fog, ghosts: false, owner, o, d, out t);

    /// <summary>As <see cref="BuildingOnRay"/> for the fog's ghosts (remembered buildings, <see cref="FogView.GhostShown"/>): a remembered model at its triangles (<see cref="BuildingViews.GhostModelRayDistance"/>), a remembered box or foundation at its box; -1 without a fog.</summary>
    public int GhostOnRay(World world, FogView? fog, Vector3 o, Vector3 d, out float t)
    {
        t = float.PositiveInfinity;
        if (fog == null || fog.GhostCount == 0) return -1;
        return DrawnOnRay(world, fog, ghosts: true, -1, o, d, out t);
    }

    // The drawn-first walk: the boxes along the ray in entry order (each pick strikes the last one off a scratch copy of the
    // shown list) until the next box is entered past the nearest drawn shape found. A box is its own drawn shape, so the
    // first box ends the walk unless it is a model met in its air or behind another box's entry.
    private int DrawnOnRay(World world, FogView? fog, bool ghosts, int owner, Vector3 o, Vector3 d, out float t)
    {
        System.Numerics.Vector3 so = new(o.X, o.Y, o.Z), sd = new(d.X, d.Y, d.Z);
        ReadOnlySpan<bool> shown = ghosts ? fog!.GhostShown : fog != null ? fog.BuildingShown : ReadOnlySpan<bool>.Empty;
        int first = PickBox(world, fog, ghosts, owner, so, sd, shown, out float entry);
        t = entry;
        if (first < 0 || !IsModel(first, ghosts)) return first;
        int n = ghosts ? shown.Length : world.Buildings.Capacity;
        if (_drawnShown.Length < n) _drawnShown = new bool[n];
        Span<bool> scratch = _drawnShown.AsSpan(0, n);
        for (int i = 0; i < n; i++) scratch[i] = shown.IsEmpty || (i < shown.Length && shown[i]);
        int best = -1;
        float bestT = float.PositiveInfinity;
        for (int slot = first; slot >= 0 && entry < bestT; slot = PickBox(world, fog, ghosts, owner, so, sd, scratch, out entry))
        {
            float drawn = !IsModel(slot, ghosts) ? entry
                : ghosts ? Buildings!.GhostModelRayDistance(slot, o, d) : Buildings!.ModelRayDistance(slot, o, d);
            if (drawn < bestT)
            {
                best = slot;
                bestT = drawn;
            }
            scratch[slot] = false;
        }
        if (best >= 0)
        {
            t = bestT;
            return best;
        }
        t = AirDistance;
        return first;
    }

    private bool IsModel(int slot, bool ghost) =>
        Buildings is BuildingViews v && (ghost ? v.GhostShownAsModel(slot) : v.ShownAsModel(slot));

    private int PickBox(World world, FogView? fog, bool ghosts, int owner, System.Numerics.Vector3 so, System.Numerics.Vector3 sd,
        ReadOnlySpan<bool> shown, out float entry) => ghosts
        // A remembered site is drawn as a foundation (M6-V1), so it is picked as one; M6-VH9: a remembered model at its top.
        ? BuildingPicker.PickGhostRay(shown, fog!.Ghosts, world.Data.Buildings, world.NavGrid, world.Heightmap, so, sd, PickTops, SiteHeights,
            BuildingViews.SiteMinHeight, out entry)
        : BuildingPicker.PickRay(world.Buildings, world.Data.Buildings, world.NavGrid, world.Heightmap, owner, so, sd, PickTops, SiteHeights,
            BuildingViews.SiteMinHeight, shown, out entry);

    /// <summary>Live selected units in the <c>worker</c> slot (prunes the selection first).</summary>
    public int SelectedWorkerCount()
    {
        if (_runner?.Simulation is not Simulation sim) return 0;
        UnitStore u = sim.World.Units;
        Selection.Prune(u.Alive, u.Generation);
        int n = 0;
        foreach (EntityHandle h in Selection.Items)
            if (_isWorkerType[u.TypeId[h.Index]]) n++;
        return n;
    }

    /// <summary>Live selected units in the <c>worker</c> slot, without pruning the selection (the card's per-frame read: a key handler must see the selection as the player left it).</summary>
    public int LiveWorkerCount()
    {
        if (_runner?.Simulation is not Simulation sim) return 0;
        UnitStore u = sim.World.Units;
        int n = 0;
        foreach (EntityHandle h in Selection.Items)
            if (u.Alive[h.Index] && u.Generation[h.Index] == h.Generation && _isWorkerType[u.TypeId[h.Index]]) n++;
        return n;
    }

    /// <summary>True when the active Tab subgroup is a <c>worker</c>-slot type (the card then offers the build menus).</summary>
    public bool ActiveSubgroupIsWorker =>
        Selection.Count > 0 && Subgroups.Count > 0 && (uint)Subgroups.ActiveType < (uint)_isWorkerType.Length && _isWorkerType[Subgroups.ActiveType];

    /// <summary>
    /// What a green placement click orders (M3-V2): one <c>Build</c> of <paramref name="typeId"/> anchored at
    /// <paramref name="anchor"/> per selected live worker (the first to apply places the site, the rest join it: docs/03
    /// M3-3), queued when <paramref name="queued"/>; one Command sound. Returns the Builds enqueued: 0 with no worker or
    /// when they don't all fit the command queue. M6-V22: with <paramref name="queueBehindEndingOrders"/> each worker's Build
    /// is queued when <see cref="OrderPath.QueuesBehind"/> says it is busy (an order that ends, or since M6-V23 a gather
    /// loop, which the sim ends after the trip in hand), else it replaces (an idle worker: the first Shift placement of a
    /// ghost). M6-VH8 (BUG-1471 item 2): a worker whose Build would be queued onto a full queue
    /// (<see cref="OrderConstants.QueueCapacity"/>) gets none; when that leaves no worker, nothing is sent, the Refused
    /// sound plays and 0 is returned (the ghost does not count it as placed). M6-V23 (BUG-1501): the full count includes the
    /// queued orders this controller sent the worker that the sim has not applied yet (<see cref="PendingQueuedOrders"/>).
    /// </summary>
    public int OrderBuild(int typeId, int anchor, bool queued, bool queueBehindEndingOrders = false)
    {
        if (!OrdersEnabled) return 0;
        if (_runner?.Simulation is not Simulation sim) return 0;
        World world = sim.World;
        int workers = SelectedWorkerCount();
        if (workers == 0 || (uint)anchor >= (uint)(world.NavGrid.Width * world.NavGrid.Height)) return 0;
        if (sim.PendingCommandCount + workers > world.Config.CommandCapacity)
        {
            DroppedOrders++;
            GD.PushWarning($"Build order for {workers} workers dropped: command queue full.");
            return 0;
        }
        System.Numerics.Vector2 point = PlacementGhost.AnchorPoint(world.NavGrid, anchor);
        UnitStore u = world.Units;
        if (queueBehindEndingOrders && !ReferenceEquals(_ordersOf, world))
        {
            _orders = OrderPathView.NewReader(world);
            _ordersOf = world;
        }
        // M6-VH8 (BUG-1471 item 2): a Build that would be queued onto a full queue is dropped by the sim (UnitQueueFull), so
        // such a worker is left out; with none left the placement is refused here (the Refused sound, nothing sent) and the
        // ghost does not count it.
        int sent = 0;
        foreach (EntityHandle h in Selection.Items)
        {
            if (!_isWorkerType[u.TypeId[h.Index]]) continue;
            bool queue = queued || (queueBehindEndingOrders && _orders!.QueuesBehind(h.Index));
            if (queue && u.QueueCount[h.Index] + PendingQueuedOrders(sim, h.Index) >= OrderConstants.QueueCapacity) continue;
            SendUnitOrder(sim, Command.Build(LocalPlayer, h, typeId, point, queue));
            sent++;
        }
        if (sent == 0)
        {
            RefusedBuilds++;
            _sfx?.Play(SfxEvent.Refused);
            return 0;
        }
        _issued[(int)CommandKind.Build] += sent;
        _sfx?.Play(SfxEvent.Command);
        return sent;
    }

    /// <summary>Placements <see cref="OrderBuild"/> refused because every selected worker's queue was full (M6-VH8, BUG-1471 item 2).</summary>
    public int RefusedBuilds { get; private set; }

    /// <summary>
    /// Queued (Shift) unit orders this controller sent unit slot <paramref name="slot"/> that the sim has not applied yet,
    /// so not in its queue (M6-V23, BUG-1501); 0 once the tick they apply in has run. Unqueued orders sent meanwhile are not
    /// subtracted (the check errs toward refusing, never toward a silent drop).
    /// </summary>
    public int PendingQueuedOrders(Simulation sim, int slot)
    {
        if (!ReferenceEquals(_sentOf, sim.World) || (uint)slot >= (uint)_sentDue.Length) return 0;
        int due = _sentDue[slot], now = sim.TickNumber;
        // A batch due at D is still pending while the tick number is at most D (the tick starting at D applies it).
        return (due >= now ? _sentCount[slot] : 0) + (due - 1 >= now ? _sentPrevCount[slot] : 0);
    }

    // Every unit order this controller gives goes through here: enqueued, and a queued one counted for its slot until the
    // tick it applies in has run (BUG-1501).
    private void SendUnitOrder(Simulation sim, Command command)
    {
        sim.Enqueue(command);
        if (!command.IsQueued) return;
        World world = sim.World;
        if (!ReferenceEquals(_sentOf, world))
        {
            _sentDue = new int[world.Units.Capacity]; // once per match (the unit store never grows)
            _sentCount = new int[world.Units.Capacity];
            _sentPrevCount = new int[world.Units.Capacity];
            Array.Fill(_sentDue, int.MinValue / 2);
            _sentOf = world;
        }
        int slot = command.Unit.Index;
        if ((uint)slot >= (uint)_sentDue.Length) return;
        int due = sim.TickNumber + 1; // Simulation.Enqueue's stamp
        if (_sentDue[slot] != due)
        {
            _sentPrevCount[slot] = _sentDue[slot] == due - 1 ? _sentCount[slot] : 0;
            _sentCount[slot] = 0;
            _sentDue[slot] = due;
        }
        _sentCount[slot]++;
    }

    // The site the last Cancel was sent for, and the tick it was sent between (BUG-0126 item 4); cleared with the match (BUG-0250 item 3).
    private int _cancelSlot = -1, _cancelGeneration, _cancelTick = -1;

    /// <summary>What the card's Cancel does (M3-V2): one <c>Cancel</c> at the selected own site's footprint centre; false (nothing enqueued) when no own site is selected, a Cancel for this site is already waiting for the next tick (a second press, BUG-0126), or the command queue is full.</summary>
    public bool CancelSelectedSite()
    {
        if (!OrdersEnabled) return false;
        if (_runner?.Simulation is not Simulation sim) return false;
        int slot = SelectedBuilding;
        BuildingStore b = sim.World.Buildings;
        if (slot < 0 || !b.UnderConstruction[slot] || b.Owner[slot] != LocalPlayer) return false;
        ForgetIfNewMatch(sim);
        if (sim.TickNumber == _cancelTick && slot == _cancelSlot && b.Generation[slot] == _cancelGeneration) return false;
        if (sim.PendingCommandCount + 1 > sim.World.Config.CommandCapacity)
        {
            DroppedOrders++;
            GD.PushWarning("Cancel dropped: command queue full.");
            return false;
        }
        sim.Enqueue(Command.Cancel(LocalPlayer, SiteCenter(sim.World, slot)));
        (_cancelSlot, _cancelGeneration, _cancelTick) = (slot, b.Generation[slot], sim.TickNumber);
        _issued[(int)CommandKind.Cancel]++;
        _sfx?.Play(SfxEvent.Command);
        return true;
    }

    /// <summary>The footprint centre (meters) of building slot <paramref name="slot"/>: where the card's Cancel points.</summary>
    public static System.Numerics.Vector2 SiteCenter(World world, int slot) =>
        StartBase.FootprintCenter(world.NavGrid, world.Data.Buildings[world.Buildings.TypeId[slot]], world.Buildings.Cell[slot]);

    // Drops dead units from the selection; targeting needs someone to order.
    private void PruneSelection()
    {
        UnitStore u = _runner.Simulation!.World.Units;
        Selection.Prune(u.Alive, u.Generation);
        if (Selection.Count == 0) Targeting = false;
    }

    // Fills the per-slot screen centre, pixel radius and candidate flag (live, own, in front of the camera).
    private void Project()
    {
        World world = _runner.Simulation!.World;
        UnitStore u = world.Units;
        float alpha = (float)_runner.Alpha;
        Transform3D cam = _camera.GlobalTransform;
        Vector3 forward = -cam.Basis.Z;
        float viewHeight = _camera.GetViewport().GetVisibleRect().Size.Y;
        float tanHalfFov = Mathf.Tan(Mathf.DegToRad(_camera.Fov) / 2f);
        for (int i = 0; i < u.Capacity; i++)
        {
            _candidate[i] = false;
            if (!u.Alive[i] || u.Owner[i] != LocalPlayer) continue;
            Vector3 p = BodyCentre(world, i, alpha);
            float depth = (p - cam.Origin).Dot(forward);
            if (depth <= _camera.Near || _camera.IsPositionBehind(p)) continue;
            _screen[i] = ToNumerics(_camera.UnprojectPosition(p));
            // Pixels per meter at that depth for a vertical-FOV perspective camera.
            _radiusPx[i] = u.Radius[i] * viewHeight / (2f * depth * tanHalfFov);
            _candidate[i] = true;
        }
    }

    /// <summary>What a right click (Move) or targeting click (AttackMove) at <paramref name="screen"/> orders: picks the ground there and calls <see cref="Order"/>; false if the ray missed the map.</summary>
    public bool OrderAt(CommandKind kind, Vector2 screen, bool queued)
    {
        if (!OrdersEnabled) return false;
        Simulation sim = _runner.Simulation!;
        Vector3 origin = _camera.ProjectRayOrigin(screen), dir = _camera.ProjectRayNormal(screen);
        if (!GroundPicker.TryPick(sim.World.Heightmap, new(origin.X, origin.Y, origin.Z), new(dir.X, dir.Y, dir.Z), out System.Numerics.Vector3 hit))
            return false;
        Order(kind, new Vector2(hit.X, hit.Z), queued);
        return true;
    }

    /// <summary>
    /// What a right click at <paramref name="screen"/> on the 3D view orders: resolves the point (<see cref="ContextTarget"/>);
    /// with a building selected its rally order (<see cref="RallyOrder"/>, M3-V3: set there, cleared on the building
    /// itself, nothing for a site); otherwise <see cref="ContextOrder"/>. False if the click met neither a building nor the map.
    /// </summary>
    public bool CommandAt(Vector2 screen, bool queued)
    {
        if (!OrdersEnabled) return false;
        // An enemy under the cursor is an Attack (M4-V2); a selected building keeps its rally rule.
        if (SelectedBuilding < 0 && EnemyAt(screen, out EntityHandle enemy, out bool isBuilding))
        {
            AttackOrder(enemy, isBuilding, queued);
            return true;
        }
        if (!ContextTarget(screen, out System.Numerics.Vector2 point, out int building)) return false;
        if (SelectedBuilding >= 0)
        {
            RallyOrder(point, building);
            return true;
        }
        ContextOrder(new Vector2(point.X, point.Y), queued);
        return true;
    }

    /// <summary>
    /// M6-V16: per player, whether it is the local player's enemy (<c>World.IsEnemy</c>; read through <see cref="EnemyTable"/>), for the
    /// enemy pickers (<see cref="EnemyAt"/>, the minimap's right-click). Teams are fixed for a match: built on the first read of
    /// <paramref name="world"/>, then reused (no allocation per click).
    /// </summary>
    public ReadOnlySpan<bool> Enemies(World world)
    {
        if (!ReferenceEquals(_enemiesOf, world))
        {
            _enemies = new bool[world.Config.PlayerCount];
            for (int p = 0; p < _enemies.Length; p++) _enemies[p] = world.IsEnemy(LocalPlayer, p);
            _enemiesOf = world;
        }
        return _enemies;
    }

    /// <summary>
    /// The enemy under screen point <paramref name="screen"/> (M4-V2): what the camera ray meets first among unit bodies
    /// (<see cref="UnitPicker.PickRay"/>), buildings by their drawn shapes (<see cref="BuildingOnRay"/>, M6-VH9: a model at its
    /// triangles, its pick box's air only when nothing else is on the ray; BUG-1681), ghosts the same (<see cref="GhostOnRay"/>)
    /// and resource props, when it is an enemy's live unit or building (M6-V16: <see cref="Enemies"/>, so not an ally's): its
    /// handle in <paramref name="target"/>, <paramref name="isBuilding"/> for a building. False when the first thing hit is own,
    /// an ally's, a prop, or nothing (the click then means what it meant before: a Move). Allocation-free.
    /// </summary>
    public bool EnemyAt(Vector2 screen, out EntityHandle target, out bool isBuilding)
    {
        target = default;
        isBuilding = false;
        if (_runner?.Simulation is not Simulation sim) return false;
        World world = sim.World;
        Vector3 o = _camera.ProjectRayOrigin(screen), d = _camera.ProjectRayNormal(screen).Normalized();
        System.Numerics.Vector3 so = new(o.X, o.Y, o.Z), sd = new(d.X, d.Y, d.Z);
        UnitStore u = world.Units;
        // Only what the screen draws can be clicked (M4-V4): the fog's shown lists stand in for Alive.
        FogView? fog = Fog?.Refreshed(world);
        ReadOnlySpan<bool> units = fog != null ? fog.UnitShown : u.Alive;
        int unit = UnitPicker.PickRay(units, u.PrevPosition, u.Position, u.Radius, world.Heightmap, (float)_runner.Alpha, so, sd, UnitViews.ExtraBodyHeight, out float unitT);
        // M6-VH9 (BUG-1681): a building by its drawn shape, so an enemy seen through a model's gaps is not behind its pick box.
        int building = BuildingOnRay(world, fog, -1, o, d, out float buildingT);
        ResourceStore r = world.Resources;
        ResourcePicker.PickRay(world.NavGrid, world.Data.Resources, r.Alive, r.TypeId, r.Cell, world.Heightmap, so, sd, PropsView.Shape, out float nodeT);
        // A ghost (M4-V5) met before anything drawn is an Attack on the remembered building; the sim accepts the handle. M6-V16:
        // an ally's remembered building in front is no target (the sim would drop the Attack), as an ally's drawn one. Unreachable
        // since M6-S5 (an ally's building is never a ghost: always seen while it stands, collapsed when the ally is out); kept as a guard.
        ReadOnlySpan<bool> enemies = Enemies(world);
        int ghost = GhostOnRay(world, fog, o, d, out float ghostT);
        if (ghost >= 0 && ghostT < unitT && ghostT < buildingT && ghostT <= nodeT)
        {
            if (!EnemyTable.IsEnemyOwner(fog!.Ghosts[ghost].Owner, LocalPlayer, enemies)) return false;
            target = fog.GhostHandle(ghost);
            isBuilding = true;
            return true;
        }
        return UnitPicker.ResolveEnemy(units, u.Owner, u.Generation, unit, unitT, world.Buildings, building, buildingT, nodeT, LocalPlayer, enemies, out target, out isBuilding);
    }

    /// <summary>The remembered footprint centre (meters) of slot <paramref name="slot"/>'s ghost in <paramref name="fog"/>.</summary>
    public static System.Numerics.Vector2 GhostCenter(World world, FogView fog, int slot) =>
        StartBase.FootprintCenter(world.NavGrid, world.Data.Buildings[fog.Ghosts[slot].TypeId], fog.Ghosts[slot].Cell);

    /// <summary>
    /// The Attack order (M4-V2): one <c>Attack</c> on <paramref name="target"/> (a building handle when
    /// <paramref name="isBuilding"/>) per selected live unit, workers too (they obey an explicit Attack), queued when
    /// <paramref name="queued"/>; one Command sound and the red <see cref="TargetRing"/> on the target. Nothing with no
    /// selection, or when the whole order doesn't fit the command queue. The sim drops what it refuses (docs/03 "Implementation
    /// (M4-2a)"). Returns true if it enqueued.
    /// </summary>
    public bool AttackOrder(EntityHandle target, bool isBuilding, bool queued)
    {
        if (!OrdersEnabled) return false;
        if (_runner?.Simulation is not Simulation sim) return false;
        Selection.Prune(sim.World.Units.Alive, sim.World.Units.Generation);
        if (Selection.Count == 0 || !RoomFor(sim, Selection.Count, "Attack")) return false;
        foreach (EntityHandle h in Selection.Items) SendUnitOrder(sim, Command.Attack(LocalPlayer, h, target, isBuilding, queued));
        _issued[(int)CommandKind.Attack] += Selection.Count;
        _sfx?.Play(SfxEvent.Command);
        TargetRing?.Show(target, isBuilding);
        return true;
    }

    /// <summary>
    /// Where a right click at <paramref name="screen"/> points (BUG-0108): the building of any owner whose drawn shape the
    /// camera ray meets first (<see cref="BuildingOnRay"/>, M6-VH9: a model's pick box's air only when no node, ghost or other
    /// building is drawn on the ray; its slot in <paramref name="building"/>) gives its
    /// footprint centre, so the visible top of a box means the building and not the ground 2 m behind it; else the ground
    /// under the ray (<paramref name="building"/> -1). False when the ray meets neither. A resource node's drawn prop
    /// works the same way (M3-V3b; since M3-V4 <see cref="ResourcePicker.PickRay"/> tests <see cref="PropsView.Shape"/>, the
    /// trunk and cone or the mine's blocks, not the footprint's column, BUG-0125): when the ray meets a tree or a mine
    /// before any box, the point is the node's footprint centre, so a click on a canopy gathers that tree, and a click on
    /// open ground beside it is a Move. Terrain in front hides both.
    /// </summary>
    public bool ContextTarget(Vector2 screen, out System.Numerics.Vector2 point, out int building)
    {
        World world = _runner.Simulation!.World;
        Vector3 o = _camera.ProjectRayOrigin(screen), d = _camera.ProjectRayNormal(screen).Normalized();
        System.Numerics.Vector3 so = new(o.X, o.Y, o.Z), sd = new(d.X, d.Y, d.Z);
        FogView? fog = Fog?.Refreshed(world);
        // M6-VH9 (BUG-1681): by drawn shape; a model's air means it only when no node, ghost or other building is drawn on the ray.
        building = BuildingOnRay(world, fog, -1, o, d, out float buildingT);
        ResourceStore r = world.Resources;
        int node = ResourcePicker.PickRay(world.NavGrid, world.Data.Resources, r.Alive, r.TypeId, r.Cell, world.Heightmap, so, sd,
            PropsView.Shape, out float nodeT);
        int ghost = GhostOnRay(world, fog, o, d, out float ghostT);
        if (ghost >= 0 && ghostT < buildingT && ghostT <= nodeT)
        {
            // A ghost's remembered footprint is a point like a drawn box's (M4-V5); it is no live building to name.
            building = -1;
            point = GhostCenter(world, fog!, ghost);
            return true;
        }
        if (node >= 0 && nodeT < buildingT)
        {
            building = -1;
            ResourceDef def = world.Data.Resources[r.TypeId[node]];
            int w = world.NavGrid.Width, a = r.Cell[node];
            point = new System.Numerics.Vector2(a % w + def.FootprintWidth / 2f, a / w + def.FootprintHeight / 2f) * Rts.Sim.Map.MapConstants.CellSize;
            return true;
        }
        if (building >= 0)
        {
            point = SiteCenter(world, building);
            return true;
        }
        if (GroundPicker.TryPick(world.Heightmap, new(o.X, o.Y, o.Z), new(d.X, d.Y, d.Z), out System.Numerics.Vector3 hit))
        {
            point = new System.Numerics.Vector2(hit.X, hit.Z);
            return true;
        }
        point = default;
        return false;
    }

    /// <summary>
    /// A right click's rally order while a building is selected (M3-V3): on the selected building itself
    /// (<paramref name="building"/>) one <c>ClearRally</c>; anywhere else (ground, a resource node, another building) one
    /// <c>SetRally</c> to <paramref name="point"/>; one Command sound. Nothing for a selected site, a non-finite point or a
    /// full command queue. Returns true if it enqueued.
    /// </summary>
    public bool RallyOrder(System.Numerics.Vector2 point, int building = -1)
    {
        if (!OrdersEnabled) return false;
        if (_runner?.Simulation is not Simulation sim) return false;
        int slot = SelectedFinishedBuilding;
        if (slot < 0 || !float.IsFinite(point.X) || !float.IsFinite(point.Y)) return false;
        if (!RoomFor(sim, 1, "Rally")) return false;
        World world = sim.World;
        if (building == slot)
        {
            sim.Enqueue(Command.ClearRally(LocalPlayer, SiteCenter(world, slot)));
            _issued[(int)CommandKind.ClearRally]++;
        }
        else
        {
            sim.Enqueue(Command.SetRally(LocalPlayer, world.Buildings.Cell[slot], point));
            _issued[(int)CommandKind.SetRally]++;
        }
        _sfx?.Play(SfxEvent.Command);
        return true;
    }

    /// <summary>
    /// What a production card press does (M3-V3): one <c>Train</c> (or <c>Research</c> when <paramref name="isTech"/>) of
    /// <paramref name="typeId"/> at the selected own finished building's footprint centre, one Command sound; nothing (no
    /// sound) when <c>World.CanTrain</c> / <c>CanResearch</c> refuses now, nothing is selected, or the command queue is full.
    /// </summary>
    public bool Produce(int typeId, bool isTech)
    {
        if (!OrdersEnabled) return false;
        if (_runner?.Simulation is not Simulation sim) return false;
        int slot = SelectedFinishedBuilding;
        if (slot < 0) return false;
        World world = sim.World;
        bool ok = isTech ? world.CanResearch(LocalPlayer, slot, typeId, out _) : world.CanTrain(LocalPlayer, slot, typeId, out _);
        if (!ok || !RoomFor(sim, 1, isTech ? "Research" : "Train")) return false;
        System.Numerics.Vector2 at = SiteCenter(world, slot);
        sim.Enqueue(isTech ? Command.Research(LocalPlayer, at, typeId) : Command.Train(LocalPlayer, at, typeId));
        _issued[(int)(isTech ? CommandKind.Research : CommandKind.Train)]++;
        _sfx?.Play(SfxEvent.Command);
        return true;
    }

    /// <summary>What a click on queue item <paramref name="item"/> of the selected own finished building does (M3-V3): one <c>CancelTrain</c> of it at the footprint centre, one Command sound; nothing past the queue's count.</summary>
    public bool CancelQueueItem(int item)
    {
        if (!OrdersEnabled) return false;
        if (_runner?.Simulation is not Simulation sim) return false;
        int slot = SelectedFinishedBuilding;
        if (slot < 0 || (uint)item >= (uint)sim.World.Buildings.QueueCount[slot]) return false;
        if (!RoomFor(sim, 1, "Cancel")) return false;
        sim.Enqueue(Command.CancelTrain(LocalPlayer, SiteCenter(sim.World, slot), item));
        _issued[(int)CommandKind.CancelTrain]++;
        _sfx?.Play(SfxEvent.Command);
        return true;
    }

    /// <summary>What a portrait click in the selection panel does (M3-V3): selects that unit alone (if it is still alive), Select sound if that changed the selection.</summary>
    public bool SelectOnly(EntityHandle unit)
    {
        if (_runner?.Simulation is not Simulation sim) return false;
        UnitStore u = sim.World.Units;
        if ((uint)unit.Index >= (uint)u.Capacity || !u.Alive[unit.Index] || u.Generation[unit.Index] != unit.Generation) return false;
        SnapshotSelection();
        Selection.Clear();
        Selection.Add(unit);
        SelectionChanged();
        PlaySelectIfChanged();
        return true;
    }

    // The command queue throws when full: a whole order or nothing (one warning).
    private bool RoomFor(Simulation sim, int n, string what)
    {
        if (sim.PendingCommandCount + n <= sim.World.Config.CommandCapacity) return true;
        DroppedOrders++;
        GD.PushWarning($"{what} dropped: command queue full.");
        return false;
    }

    /// <summary>
    /// The right click's context command at a ground point (sim x, y in meters), with at least one <c>worker</c>-slot unit
    /// selected: on a live resource node's cell (<see cref="ResourcePicker"/>) a <c>Gather</c> of that point for every
    /// selected worker; on an own finished building below full hit points (<see cref="BuildingPicker"/>, M3-V2) a
    /// <c>Repair</c> of it; on an own site a <c>Build</c> of the site's type at its anchor (joins it: docs/03 M3-3); every
    /// other selected unit a <c>Move</c> there. Anywhere else, or with no worker, a plain <see cref="Order"/> Move. Shift
    /// queues them all. One Command sound; nothing if the whole order doesn't fit the command queue. The sim resolves the
    /// node or building at apply.
    /// </summary>
    public void ContextOrder(Vector2 point, bool queued)
    {
        if (!OrdersEnabled) return;
        if (_runner?.Simulation is not Simulation sim) return;
        if (!float.IsFinite(point.X) || !float.IsFinite(point.Y)) return;
        var target = new System.Numerics.Vector2(point.X, point.Y);
        World world = sim.World;
        UnitStore u = world.Units;
        Selection.Prune(u.Alive, u.Generation);
        int workers = 0;
        foreach (EntityHandle h in Selection.Items)
            if (_isWorkerType[u.TypeId[h.Index]]) workers++;
        int site = -1;
        CommandKind work = workers == 0 ? CommandKind.Move : WorkAt(world, target, out site);
        if (work == CommandKind.Move)
        {
            Order(CommandKind.Move, point, queued);
            return;
        }
        if (sim.PendingCommandCount + Selection.Count > world.Config.CommandCapacity)
        {
            DroppedOrders++;
            GD.PushWarning($"{work} order for {Selection.Count} units dropped: command queue full.");
            return;
        }
        BuildingStore b = world.Buildings;
        int siteType = site >= 0 ? b.TypeId[site] : 0;
        System.Numerics.Vector2 anchorPoint = site >= 0 ? PlacementGhost.AnchorPoint(world.NavGrid, b.Cell[site]) : target;
        foreach (EntityHandle h in Selection.Items)
        {
            if (!_isWorkerType[u.TypeId[h.Index]]) SendUnitOrder(sim, Command.Move(LocalPlayer, h, target, queued));
            else if (work == CommandKind.Gather) SendUnitOrder(sim, Command.Gather(LocalPlayer, h, target, queued));
            else if (work == CommandKind.Repair) SendUnitOrder(sim, Command.Repair(LocalPlayer, h, target, queued));
            else SendUnitOrder(sim, Command.Build(LocalPlayer, h, siteType, anchorPoint, queued));
        }
        _issued[(int)work] += workers;
        _issued[(int)CommandKind.Move] += Selection.Count - workers;
        _sfx?.Play(SfxEvent.Command);
    }

    /// <summary>
    /// What selected workers do on a right click at a ground point: <see cref="CommandKind.Gather"/> on a live node,
    /// <see cref="CommandKind.Repair"/> on an own finished building below full hit points, <see cref="CommandKind.Build"/>
    /// on an own site (its slot in <paramref name="site"/>), else <see cref="CommandKind.Move"/>.
    /// </summary>
    public static CommandKind WorkAt(World world, System.Numerics.Vector2 point, out int site)
    {
        site = -1;
        if (NodeAt(world, point) >= 0) return CommandKind.Gather;
        BuildingStore b = world.Buildings;
        int slot = BuildingPicker.SlotAt(b, world.NavGrid, point);
        if (slot < 0 || b.Owner[slot] != LocalPlayer) return CommandKind.Move;
        if (b.UnderConstruction[slot])
        {
            site = slot;
            return CommandKind.Build;
        }
        return b.Hp[slot] < world.Data.Buildings[b.TypeId[slot]].Hp ? CommandKind.Repair : CommandKind.Move;
    }

    /// <summary>The one order path: enqueues one <paramref name="kind"/> command per selected live unit, or none if the whole order doesn't fit the command queue.</summary>
    /// <param name="kind">Move, AttackMove, Stop or HoldPosition.</param>
    /// <param name="point">Ground point (sim x, y in meters); required and finite for Move and AttackMove, ignored otherwise.</param>
    /// <param name="queued">Append to each unit's order queue (Shift) instead of replacing it.</param>
    public void Order(CommandKind kind, Vector2? point, bool queued)
    {
        if (!OrdersEnabled) return;
        if (_runner?.Simulation is not Simulation sim) return;
        if (kind is not (CommandKind.Move or CommandKind.AttackMove or CommandKind.Stop or CommandKind.HoldPosition))
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "not a unit order");
        var target = System.Numerics.Vector2.Zero;
        if (kind is CommandKind.Move or CommandKind.AttackMove)
        {
            if (point is not Vector2 p || !float.IsFinite(p.X) || !float.IsFinite(p.Y)) return;
            target = new System.Numerics.Vector2(p.X, p.Y);
        }
        Selection.Prune(sim.World.Units.Alive, sim.World.Units.Generation);
        if (Selection.Count == 0) return;
        // The queue throws when full; never send half an order.
        if (sim.PendingCommandCount + Selection.Count > sim.World.Config.CommandCapacity)
        {
            DroppedOrders++;
            GD.PushWarning($"{kind} order for {Selection.Count} units dropped: command queue full.");
            return;
        }
        foreach (EntityHandle h in Selection.Items)
        {
            SendUnitOrder(sim, kind switch
            {
                CommandKind.Move => Command.Move(LocalPlayer, h, target, queued),
                CommandKind.AttackMove => Command.AttackMove(LocalPlayer, h, target, queued),
                CommandKind.Stop => Command.Stop(LocalPlayer, h, queued),
                _ => Command.HoldPosition(LocalPlayer, h, queued),
            });
        }
        _issued[(int)kind] += Selection.Count;
        _sfx?.Play(SfxEvent.Command);
    }

    /// <summary>The slot of the live resource node covering a ground point (sim x, y in meters), or -1 (<see cref="ResourcePicker"/>).</summary>
    public static int NodeAt(World world, System.Numerics.Vector2 point) =>
        ResourcePicker.NodeAtPoint(world.NavGrid, world.Data.Resources, world.Resources.Alive, world.Resources.TypeId, world.Resources.Cell, point);

    // The middle of the placeholder capsule: what the player sees and clicks.
    private static Vector3 BodyCentre(World world, int slot, float alpha) =>
        UnitViews.GroundPoint(world, slot, alpha) + new Vector3(0f, UnitViews.BodyHeight(world.Units.Radius[slot]) / 2f, 0f);

    private static System.Numerics.Vector2 ToNumerics(Vector2 v) => new(v.X, v.Y);

    private static int MaxKind()
    {
        int max = 0;
        foreach (CommandKind k in Enum.GetValues<CommandKind>()) max = Math.Max(max, (int)k);
        return max;
    }
}
