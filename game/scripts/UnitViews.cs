using System;
using Godot;
using Rts.Sim;
using Rts.Sim.Data;
using Rts.Sim.Entities;
using Rts.Sim.Map;
using Rts.Sim.ViewApi;

namespace Rts.Game;

/// <summary>Unit views: one <see cref="MeshInstance3D"/> per unit slot, placed from the sim every frame, drawing its type's model or its placeholder capsule.</summary>
/// <remarks>
/// Models (M6-V20): with <see cref="UseModels"/> on, a type whose model file loads (<see cref="UnitModels"/>, the path from
/// <c>UnitDef.Model</c>) is drawn as that model: the slot's node keeps its place at the capsule's centre (the cargo marker's
/// frame) and draws no mesh; a child "Model" (the imported scene, feet on the ground, at the type's data <c>scale</c>) holds
/// the skinned mesh, whose <c>team</c> surface is overridden by the owner's team material and which takes the flash
/// overlay (not the worker tint, M6-VH7), and an <see cref="AnimationPlayer"/> on the shared library playing
/// <see cref="ClipFor"/> the unit's sim state each frame (only a change of clip touches it), advanced by the
/// <see cref="CrowdAnimator"/> schedule (M6-VH7). A slot reused by a type of another model or by a capsule type
/// frees its model; a hidden slot's player stops. Every other type is the capsule below. M6-V24: a model is one surface (one
/// atlas, one team material for the whole figure); the cast clip starts at its first frame and follows the cast's progress
/// (<see cref="CastProgress"/>, BUG-1530) instead of the crowd phase and the clock.
/// A slot's node is created the first time the slot holds a live unit and hidden while it is dead,
/// so a unit respawned into the slot reuses it. Meshes (one per unit type, radius from data, M7-V1: height times the
/// type's data <c>scale</c>, M7-V3c: width the collision radius alone, <see cref="DrawnRadius(UnitDef)"/> / <see cref="DrawnHeight"/>) and
/// materials (one per faction, its <c>PrimaryColor</c>; M6-V3: with the match's per-player colours, one per player, set
/// on a slot's node as its material override when the slot's owner changes) are all made in <see cref="Bind"/>. Views
/// hold no gameplay state; they only read the unit store.
/// Worker feedback (M3-V1): a standing worker's <see cref="UnitState"/> (<c>Gathering</c>, <c>Returning</c>,
/// <c>Building</c>) tints its capsule through a shared overlay material (a model shows no tint, BUG-1320), and while <c>Cargo</c> &gt; 0 a small marker
/// floats above it, gold-coloured or wood-brown by <c>CargoKind</c>. A slot's marker node is made the first time it
/// carries and then reused; overlay and marker are only touched when what they show changes, so a steady frame
/// allocates nothing.
/// Hit flash (M4-V1): a unit whose hp fell since the last frame (<see cref="HitFlash"/>, comparing the store's <c>Hp</c>
/// with what the last frame saw; no sim event) shows a white overlay for <see cref="HitFlash.DefaultSeconds"/> of view
/// time, which a new hit starts again; it takes the place of the worker tint while lit. A unit first seen below its maximum
/// hp (hit between two frames, before its view existed) flashes once too (M4-V2, BUG-0160); the maximum is
/// <c>World.MaxHp</c>, hp techs included, copied per slot each frame (<see cref="FillMaxHp"/>; M4-V7, BUG-0450). A dead unit's node is hidden on the
/// first frame after its death (the slot reads not alive), so its view goes the frame the death is shown.
/// Fog (M4-V4): with <see cref="Fog"/> set, a unit the local player doesn't see (<c>Fog.CanSeeUnit</c> false, through
/// <see cref="FogView.UnitShown"/>) is hidden like a dead one, and its cargo marker and flash with it. A unit that comes
/// into sight is placed at its interpolated position before it is shown, in the same frame, so it never pops in at a
/// stale spot; its flash timer kept running while it was hidden.
/// Rigid models (M6-V33): a type whose model has no skeleton (<see cref="UnitModels.IsRigid"/>, a siege machine) is drawn
/// as that model with no <see cref="AnimationPlayer"/>: it stands, moves and turns with the slot's node (the same
/// interpolated position and facing as a figure) and plays no clip in any state; its overlay line is the drawn mesh's top
/// (<see cref="RigidOverlayLine"/>). Everything else (team material, flash, fog, death, slot reuse) is a figure's.
/// Slopes (M6-V34, BUG-1955): each frame a shown rigid model is pitched and rolled to the ground under the four corners of its
/// footprint (its mesh's ground plan times the data scale, turned by its drawn facing, at its drawn position:
/// <see cref="GroundPlane"/>), about its own origin and lifted to that plane; a corner beyond a wall (a cliff, a ramp's side)
/// reads the ground on the centre's side of it (<see cref="ReachedHeight"/>), so a cliff edge never tips it. Only the model
/// child is tilted: the slot's node (bars, marks, cargo marker) keeps its upright yaw, the ring and the pick keep the sim's
/// point and radius, figures and capsules are never tilted, and a slot's next model starts upright. The model is written only
/// when its tilt changed (on flat ground never).
/// </remarks>
public partial class UnitViews : Node3D
{
    /// <summary>Capsule height above twice the radius, in meters.</summary>
    public const float ExtraBodyHeight = 1f;

    /// <summary>Cargo marker edge length, and its gap above the body, in meters.</summary>
    public const float CargoSize = 0.35f, CargoGap = 0.3f;

    /// <summary>
    /// Zoom (camera height, m) up to which the cargo marker keeps <see cref="CargoSize"/>; above it the marker grows in
    /// proportion, so it keeps its 30 m screen size (BUG-0107: at 60 m the 0.35 m cube was 3-4 px). At 60 m it is
    /// 0.7 m; its bottom still clears the body by 0.125 m, so the position needn't change.
    /// </summary>
    public const float CargoFullZoom = 30f;

    /// <summary>
    /// The room over a model type's highest bone (M6-VH8, BUG-1441 item 2), in meters at scale 1, times the data <c>scale</c>:
    /// the overlays' line (<see cref="OverlayLine"/>) is this far over the highest bone of any of the figure's clips (0.18 m for
    /// a man, 0.27 m for a 1.5 giant). Every overlay sits a further gap above the line (the hp bar's <see cref="CombatViews.BarGap"/>,
    /// the cargo marker's <see cref="CargoGap"/>), so none reaches into the head.
    /// </summary>
    public const float ModelHeadRoom = 0.18f;

    /// <summary>The camera whose zoom sizes the cargo markers; null keeps <see cref="CargoSize"/>.</summary>
    public RtsCamera? Camera { get; set; }

    private float _cargoZoom = float.NaN;

    // Placeholder tints until the M6 art pass (M2-1 rule). Cargo colours match the props' gold and trunk.
    private static readonly Color GoldCargoColor = new(0.90f, 0.70f, 0.15f);
    private static readonly Color WoodCargoColor = new(0.45f, 0.28f, 0.12f);
    private static readonly Color GatheringTint = new(0.25f, 0.95f, 0.35f, 0.45f);
    private static readonly Color ReturningTint = new(1.00f, 0.80f, 0.20f, 0.45f);
    private static readonly Color BuildingTint = new(0.30f, 0.65f, 1.00f, 0.45f);
    private static readonly Color FlashTint = new(1.00f, 1.00f, 1.00f, 0.75f);

    /// <summary>The flag that forces the placeholder capsules for every unit type (M6-V20).</summary>
    public const string PlaceholderArtFlag = "--placeholder-art";

    /// <summary>
    /// Whether <see cref="Bind"/> draws a type that has a model file as that model (M6-V20); on unless the command line holds
    /// <see cref="PlaceholderArtFlag"/>. A scene that pins capsule geometry or pixels sets it false before binding.
    /// </summary>
    public static bool UseModels { get; set; } = Array.IndexOf(OS.GetCmdlineUserArgs(), PlaceholderArtFlag) < 0;

    /// <summary>The runner whose sim is shown each frame; null shows nothing (tests call <see cref="Sync"/> directly).</summary>
    public SimRunner? Runner { get; set; }

    /// <summary>The fog whose hide rule applies (M4-V4); null shows every live unit.</summary>
    public FogOfWar? Fog { get; set; }

    /// <summary>Each slot's maximum hp this tick (World.MaxHp), for the hit flash's first-sight rule (M4-V2, M4-V7); made in <see cref="Bind"/> and shared with <see cref="CombatViews.MaxHp"/> by <c>Match</c>, so it is filled once a frame (BUG-0490).</summary>
    public SlotMaxHp MaxHp { get; private set; } = new(0);

    private CapsuleMesh[] _meshes = Array.Empty<CapsuleMesh>();
    private float[] _halfHeight = Array.Empty<float>();
    private float[] _overlayLine = Array.Empty<float>();
    private MeshInstance3D?[] _views = Array.Empty<MeshInstance3D?>();
    private int[] _viewType = Array.Empty<int>();
    private int[] _viewOwner = Array.Empty<int>();
    private StandardMaterial3D[] _playerMats = Array.Empty<StandardMaterial3D>();
    private bool[] _shown = Array.Empty<bool>();

    // Worker feedback: overlay per UnitState (null for untinted states), marker mesh per ResourceKind.
    private StandardMaterial3D?[] _tints = Array.Empty<StandardMaterial3D?>();
    private BoxMesh[] _cargoMeshes = Array.Empty<BoxMesh>();
    private MeshInstance3D?[] _markers = Array.Empty<MeshInstance3D?>();
    // What each slot shows now: the tinted state (Idle: none), the cargo kind (-1: none).
    private UnitState[] _shownTint = Array.Empty<UnitState>();
    private sbyte[] _shownCargo = Array.Empty<sbyte>();
    private bool[] _shownLit = Array.Empty<bool>();
    private StandardMaterial3D _flashMat = null!;

    // M6-V20: models (null: capsules only), the faction colour index each type's team material falls back to without
    // per-player colours, and per slot its model instance (kept while the slot's type keeps the same model), the mesh the
    // overlays go on, its player and the clip it shows (-1: none).
    private UnitModels? _models;
    private int[] _factionColour = Array.Empty<int>();
    private string[] _modelPath = Array.Empty<string>();
    private float[] _modelScale = Array.Empty<float>();
    private Node3D?[] _model = Array.Empty<Node3D?>();
    private MeshInstance3D?[] _modelMesh = Array.Empty<MeshInstance3D?>();
    private AnimationPlayer?[] _anim = Array.Empty<AnimationPlayer?>();
    private int[] _shownClip = Array.Empty<int>();
    private CrowdAnimator _crowd = new(0);
    // M6-V24 (BUG-1530): per slot the length of the cast clip it plays (0: none, or the idle fallback) and where that clip
    // stands this frame; the slots casting this frame, made by Sync and read by AdvanceAnimations.
    private float[] _castLength = Array.Empty<float>();
    private float[] _castAt = Array.Empty<float>();
    private int[] _castSlots = Array.Empty<int>();
    private int _castCount;
    // M6-VH9 (BUG-1601): per slot the length and release share of the one-shot attack clip it plays (0: none, or a looping
    // clip); such a slot is put on the same seek list as a caster (its time in _castAt).
    private float[] _shotLength = Array.Empty<float>();
    private float[] _shotRelease = Array.Empty<float>();
    // M6-V34 (BUG-1955): per type whether its model is tilted to the ground (a rigid model) and its footprint, the mesh's
    // ground plan times the data scale (min x, max x, min z, max z in the model's frame, m); per slot the tilt its model shows
    // (the plane's slopes along the model's x and z and its height over the centre's ground; all 0: the upright base).
    private bool[] _tilts = Array.Empty<bool>();
    private Vector4[] _footprint = Array.Empty<Vector4>();
    private Vector3[] _shownTilt = Array.Empty<Vector3>();

    /// <summary>The models of the last <see cref="Bind"/>, or null when <see cref="UseModels"/> was off.</summary>
    public UnitModels? Models => _models;

    /// <summary>
    /// Per unit type, the height above the ground (m) the overlays sit over (M6-VH8, BUG-1441 item 2): for a model type its
    /// figure as drawn, the highest bone over every clip (<see cref="UnitModels.TopBone"/>) plus <see cref="ModelHeadRoom"/>,
    /// times the data <c>scale</c>; for a capsule type <see cref="DrawnHeight"/>, as before. Made in <see cref="Bind"/>; the
    /// hp bars (<see cref="CombatViews.OverlayLines"/>), the cast bar, status marks and cue words
    /// (<see cref="AbilityViews.OverlayLines"/>) and the cargo marker read it.
    /// </summary>
    public float[] OverlayLines => _overlayLine;

    /// <summary>Type <paramref name="type"/>'s overlay line (<see cref="OverlayLines"/>).</summary>
    public float OverlayLine(int type) => _overlayLine[type];

    /// <summary>True when type <paramref name="type"/> is drawn as a model (M6-V20), false for a capsule.</summary>
    public bool DrawsModel(int type) => _models?.Has(type) == true;

    /// <summary>Slot <paramref name="slot"/>'s model instance (M6-V20), or null while it shows a capsule.</summary>
    public Node3D? ModelOf(int slot) => (uint)slot < (uint)_model.Length ? _model[slot] : null;

    /// <summary>Slot <paramref name="slot"/>'s model mesh, the node the team material and the overlays go on, or null.</summary>
    public MeshInstance3D? ModelMeshOf(int slot) => (uint)slot < (uint)_modelMesh.Length ? _modelMesh[slot] : null;

    /// <summary>Slot <paramref name="slot"/>'s animation player, or null while it shows a capsule.</summary>
    public AnimationPlayer? AnimatorOf(int slot) => (uint)slot < (uint)_anim.Length ? _anim[slot] : null;

    /// <summary>The clip slot <paramref name="slot"/> plays (an index into <see cref="UnitModels.ClipNames"/>), or -1.</summary>
    public int ShownClip(int slot) => (uint)slot < (uint)_shownClip.Length ? _shownClip[slot] : -1;

    /// <summary>Hit-flash bookkeeping (M4-V1): which slots are lit and for how long.</summary>
    public HitFlash Flash { get; private set; } = new(0);

    /// <summary>The overlay material of a lit (just hit) unit.</summary>
    public StandardMaterial3D FlashMaterial => _flashMat;

    /// <summary>True while slot <paramref name="slot"/>'s view is drawn (a live unit the fog doesn't hide).</summary>
    public bool IsShown(int slot) => (uint)slot < (uint)_shown.Length && _shown[slot];

    /// <summary>True while slot <paramref name="slot"/>'s view shows the hit flash.</summary>
    public bool ShownLit(int slot) => (uint)slot < (uint)_shownLit.Length && _shownLit[slot];

    /// <summary>View nodes created so far (one per slot ever used).</summary>
    public int NodeCount { get; private set; }

    /// <summary>Meshes created (one per unit type).</summary>
    public int MeshCount => _meshes.Length;

    /// <summary>Materials created (one per faction).</summary>
    public int MaterialCount { get; private set; }

    /// <summary>Per-player body materials (M6-V3), one per <c>playerRgb</c> entry given to <see cref="Bind"/>; 0 without.</summary>
    public int PlayerMaterialCount => _playerMats.Length;

    /// <summary>Player <paramref name="player"/>'s body material (M6-V3), or null without per-player colours.</summary>
    public StandardMaterial3D? PlayerMaterial(int player) => (uint)player < (uint)_playerMats.Length ? _playerMats[player] : null;

    /// <summary>Cargo marker nodes created so far (one per slot that ever carried).</summary>
    public int MarkerCount { get; private set; }

    /// <summary>Creates the shared meshes and materials and sizes the slot pool; call once before the first <see cref="Sync"/>.</summary>
    /// <param name="playerRgb">Per player, its colour (0xRRGGBB, M6-V3: the match's <c>PlayerRgb</c>); null draws each unit in its type's faction's colour.</param>
    public void Bind(GameData data, int unitCapacity, uint[]? playerRgb = null)
    {
        _playerMats = new StandardMaterial3D[playerRgb?.Length ?? 0];
        for (int p = 0; p < _playerMats.Length; p++)
            _playerMats[p] = new StandardMaterial3D { AlbedoColor = ColorFromRgb(playerRgb![p]), Roughness = 0.8f };

        var materials = new StandardMaterial3D[data.Factions.Length];
        for (int f = 0; f < materials.Length; f++)
            materials[f] = new StandardMaterial3D { AlbedoColor = ColorFromRgb(data.Factions[f].PrimaryColor), Roughness = 0.8f };
        MaterialCount = materials.Length;

        _meshes = new CapsuleMesh[data.Units.Length];
        _halfHeight = new float[data.Units.Length];
        for (int t = 0; t < _meshes.Length; t++)
        {
            UnitDef def = data.Units[t];
            // M7-V1: the data scale is applied here, once per type, so the per-frame path is unchanged.
            float height = DrawnHeight(def);
            // Low-poly on purpose: 2,000 of these are on screen at once (M2-7 perf budget).
            _meshes[t] = new CapsuleMesh { Radius = DrawnRadius(def), Height = height, RadialSegments = 12, Rings = 3, Material = materials[def.Faction] };
            _halfHeight[t] = height / 2;
        }

        MaxHp = new SlotMaxHp(unitCapacity);
        _views = new MeshInstance3D?[unitCapacity];
        _viewType = new int[unitCapacity];
        Array.Fill(_viewType, -1);
        _viewOwner = new int[unitCapacity];
        Array.Fill(_viewOwner, -1);
        _shown = new bool[unitCapacity];

        _tints = new StandardMaterial3D?[(int)UnitState.Building + 1];
        _tints[(int)UnitState.Gathering] = Tint(GatheringTint);
        _tints[(int)UnitState.Returning] = Tint(ReturningTint);
        _tints[(int)UnitState.Building] = Tint(BuildingTint);
        _cargoMeshes = new BoxMesh[(int)ResourceKind.Wood + 1];
        _cargoMeshes[(int)ResourceKind.Gold] = CargoMesh(GoldCargoColor);
        _cargoMeshes[(int)ResourceKind.Wood] = CargoMesh(WoodCargoColor);
        _markers = new MeshInstance3D?[unitCapacity];
        _shownTint = new UnitState[unitCapacity];
        _shownCargo = new sbyte[unitCapacity];
        Array.Fill(_shownCargo, (sbyte)-1);
        _shownLit = new bool[unitCapacity];
        _flashMat = Tint(FlashTint);
        Flash = new HitFlash(unitCapacity);

        // M6-V20: the team materials come in the per-player colours when given, else one per faction (the capsule's rule).
        _models = null;
        if (UseModels)
        {
            uint[] colours = playerRgb ?? new uint[data.Factions.Length];
            if (playerRgb == null)
                for (int f = 0; f < colours.Length; f++) colours[f] = data.Factions[f].PrimaryColor;
            _models = new UnitModels(data, colours);
            if (_models.ModelTypes == 0) _models = null;
        }
        _factionColour = new int[data.Units.Length];
        _modelPath = new string[data.Units.Length];
        _modelScale = new float[data.Units.Length];
        for (int t = 0; t < _factionColour.Length; t++)
        {
            _factionColour[t] = data.Units[t].Faction;
            _modelPath[t] = data.Units[t].Model;
            _modelScale[t] = data.Units[t].Scale;
        }
        _model = new Node3D?[unitCapacity];
        _modelMesh = new MeshInstance3D?[unitCapacity];
        _anim = new AnimationPlayer?[unitCapacity];
        _shownClip = new int[unitCapacity];
        Array.Fill(_shownClip, -1);
        _castLength = new float[unitCapacity];
        _castAt = new float[unitCapacity];
        _castSlots = new int[unitCapacity];
        _castCount = 0;
        _crowd = new CrowdAnimator(unitCapacity);
        _shotLength = new float[unitCapacity];
        _shotRelease = new float[unitCapacity];
        _shownTilt = new Vector3[unitCapacity];
        _tilts = new bool[data.Units.Length];
        _footprint = new Vector4[data.Units.Length];
        for (int t = 0; t < _tilts.Length && _models != null; t++)
        {
            if (!_models.IsRigid(t)) continue;
            Aabb box = _models.MeshBounds(t);
            float s = data.Units[t].Scale;
            _footprint[t] = new Vector4(box.Position.X * s, box.End.X * s, box.Position.Z * s, box.End.Z * s);
            _tilts[t] = box.Size.X > 0f && box.Size.Z > 0f && float.IsFinite(box.Size.X) && float.IsFinite(box.Size.Z);
        }
        _overlayLine = new float[data.Units.Length];
        for (int t = 0; t < _overlayLine.Length; t++)
            _overlayLine[t] = _models?.IsRigid(t) == true
                ? RigidOverlayLine(_models.MeshTop(t), data.Units[t])
                : OverlayLineOf(_models?.TopBone(t) ?? float.NaN, _models == null ? float.NaN : PlayedPropTop(_models, data, t), data.Units[t]);
    }

    /// <summary>
    /// A rigid model type's overlay line (M6-V33): its drawn mesh's top <paramref name="meshTop"/> (scale 1) times the data
    /// <c>scale</c>, so its hp bar sits <see cref="CombatViews.BarGap"/> over the machine as a figure's sits over its line;
    /// <see cref="DrawnHeight"/> when the top is unknown (NaN).
    /// </summary>
    public static float RigidOverlayLine(float meshTop, UnitDef def) => float.IsFinite(meshTop) ? meshTop * def.Scale : DrawnHeight(def);

    /// <summary>
    /// Type <paramref name="type"/>'s highest prop point (scale 1; NaN without props) over the clips its data has it play
    /// (M6-VH9): idle, walk and attack; the cast clip when one of its abilities has a cast the view shows (more than one
    /// tick); a worker's gathering and building clips. A soldier's weapon swung overhead in a gathering clip it never plays
    /// does not lift its bars.
    /// </summary>
    public static float PlayedPropTop(UnitModels models, GameData data, int type)
    {
        UnitDef def = data.Units[type];
        bool casts = false;
        foreach (int a in def.Abilities) casts |= data.Abilities[a].CastTicks > 1;
        float top = float.NaN;
        for (int c = 0; c < UnitModels.ClipNames.Length; c++)
        {
            var clip = (UnitModels.Clip)c;
            bool plays = clip switch
            {
                UnitModels.Clip.Idle or UnitModels.Clip.Walk or UnitModels.Clip.Attack => true,
                UnitModels.Clip.Cast => casts,
                _ => def.IsWorker,
            };
            float y = models.PropTop(type, clip);
            if (plays && (float.IsNaN(top) || y > top)) top = y;
        }
        return top;
    }

    /// <summary>
    /// The room over a model type's highest prop point (M6-VH9, BUG-1600 item 3), in meters at scale 1: a prop that reaches
    /// above the head (the Cadre Mage's staff head) lifts the overlay line to this far over its top. Less than
    /// <see cref="ModelHeadRoom"/>: a prop's top is its own surface, while the bones' room covers the head mesh over the head
    /// bone, so a prop worn on the head (a helmet, a wrap) stays under the line and its type keeps it.
    /// </summary>
    public const float PropHeadRoom = 0.1f;

    /// <summary>
    /// A type's overlay line (<see cref="OverlayLines"/>) from its model's highest bone <paramref name="topBone"/> and highest
    /// prop point <paramref name="propTop"/> (scale 1; NaN when absent): <c>max(topBone + ModelHeadRoom, propTop + PropHeadRoom)</c>
    /// times the data <c>scale</c>, so a prop over the head is under the bars (M6-VH9) and a type with none is unchanged;
    /// <see cref="DrawnHeight"/> for a capsule type (no bone).
    /// </summary>
    public static float OverlayLineOf(float topBone, float propTop, UnitDef def)
    {
        if (!float.IsFinite(topBone)) return DrawnHeight(def);
        float line = topBone + ModelHeadRoom;
        if (float.IsFinite(propTop)) line = Math.Max(line, propTop + PropHeadRoom);
        return line * def.Scale;
    }

    /// <summary>The state whose tint slot <paramref name="slot"/> shows (<see cref="UnitState.Idle"/>: none).</summary>
    public UnitState ShownTint(int slot) => _shownTint[slot];

    /// <summary>The cargo kind slot <paramref name="slot"/>'s marker shows, or -1 for no marker.</summary>
    public int ShownCargo(int slot) => _shownCargo[slot];

    /// <summary>The cargo marker node of slot <paramref name="slot"/>, or null if it never carried.</summary>
    public MeshInstance3D? MarkerOf(int slot) => (uint)slot < (uint)_markers.Length ? _markers[slot] : null;

    /// <summary>The overlay material that tints a unit in <paramref name="state"/>, or null for an untinted state.</summary>
    public StandardMaterial3D? TintOf(UnitState state) => (uint)state < (uint)_tints.Length ? _tints[(int)state] : null;

    /// <summary>The marker mesh for cargo of <paramref name="kind"/>.</summary>
    public BoxMesh CargoMeshOf(ResourceKind kind) => _cargoMeshes[(int)kind];

    /// <summary>The state a unit's tint shows: its own if <see cref="TintOf"/> has a material for it, else <see cref="UnitState.Idle"/> (none).</summary>
    public UnitState TintStateFor(UnitState state) => TintOf(state) != null ? state : UnitState.Idle;

    /// <summary>The view node of a slot, or null if the slot has never held a unit.</summary>
    public MeshInstance3D? ViewOf(int slot) => (uint)slot < (uint)_views.Length ? _views[slot] : null;

    public override void _Process(double delta)
    {
        if (Camera != null && Camera.Zoom != _cargoZoom) SetCargoZoom(Camera.Zoom);
        if (Runner?.Simulation is Simulation sim) Sync(sim.World, (float)Runner.Alpha, (float)delta);
        // M6-VH7: the models' players are manual; the crowd schedule advances them (also in tests that call Sync directly).
        Camera3D? eye = GetViewport()?.GetCamera3D();
        AdvanceAnimations(delta, eye?.GlobalPosition);
    }

    /// <summary>The models' animation schedule (M6-VH7): which players advanced when.</summary>
    public CrowdAnimator Crowd => _crowd;

    /// <summary>
    /// One frame of the models' animation (M6-VH7, <see cref="CrowdAnimator"/>): the shown figures nearest
    /// <paramref name="eye"/> advance by <paramref name="delta"/> times <see cref="AnimationRate"/> (M6-V21: the game speed;
    /// nothing while paused), the rest staggered; a null eye advances every shown figure. Called by <see cref="_Process"/>
    /// with the viewport's camera; allocation-free.
    /// </summary>
    public void AdvanceAnimations(double delta, Vector3? eye)
    {
        double rate = AnimationRate;
        // Paused: no figure moves, and the schedule doesn't run (its stagger phase and the figures' waits hold still).
        if (rate <= 0.0) return;
        _crowd.Advance(_anim, _shown, _views, eye, delta * rate);
        // M6-V24 (BUG-1530): a casting figure's clip stands where the cast is (set by the last Sync), whatever the schedule
        // advanced it by, so the gesture starts with the cast, spans it once and never wraps.
        for (int k = 0; k < _castCount; k++)
        {
            int slot = _castSlots[k];
            if (_anim[slot] is AnimationPlayer anim && anim.Active) anim.Seek(_castAt[slot], true);
        }
    }

    /// <summary>
    /// How far through a cast the view shows it (M6-V24, BUG-1530), from 0 on the first tick the unit is seen casting to 1 on
    /// the tick the ability lands: the sim counts the starting tick (<c>AbilitySystem</c>), so a cast of
    /// <paramref name="castTicks"/> ticks is seen for <c>castTicks - 1</c> of them; <paramref name="ticksLeft"/> is
    /// <c>UnitStore.CastTicks</c> and <paramref name="alpha"/> the frame's place between ticks. 1 for a cast never seen (one tick).
    /// </summary>
    public static float CastProgress(int ticksLeft, int castTicks, float alpha)
    {
        int shown = castTicks - 1;
        if (shown <= 0) return 1f;
        float a = Math.Clamp(float.IsNaN(alpha) ? 1f : alpha, 0f, 1f);
        return Math.Clamp((shown - ticksLeft + a) / shown, 0f, 1f);
    }

    /// <summary>
    /// The cast clip's time for slot <paramref name="slot"/> (M6-V24, BUG-1530): <see cref="CastProgress"/> of its cast times the
    /// clip's <paramref name="length"/>, just short of the end (a looping clip at its very end would show its first frame);
    /// 0 when the slot has no cast in hand. Reads the unit store and the data only.
    /// </summary>
    public static float CastClipTime(World world, int slot, float alpha, float length)
    {
        UnitStore u = world.Units;
        int index = u.CastAbility[slot];
        if (index < 0 || length <= 0f) return 0f;
        UnitDef def = world.Data.Units[u.TypeId[slot]];
        if ((uint)index >= (uint)def.Abilities.Length) return 0f;
        int castTicks = Math.Max(1, world.Data.Abilities[def.Abilities[index]].CastTicks);
        return Math.Min(CastProgress(u.CastTicks[slot], castTicks, alpha) * length, length - CastEndMargin);
    }

    /// <summary>How far short of its end the cast clip stops (seconds), so a looping clip never wraps to its first frame.</summary>
    public const float CastEndMargin = 1e-3f;

    /// <summary>
    /// How fast the figures' clips run against view time (M6-V21, docs/01 2026-11-14 (d) (f)): the runner's
    /// <see cref="SimRunner.GameSpeed"/> (1 without a runner), so a clip plays at 2x on Fast; 0 while this node can't
    /// process (the match's tree paused: the pause menu, the match-over banner), so paused figures stand still; 0 once a
    /// watched replay has reached its end or stopped (M6-VH8: no more ticks come, so the figures stand as the last tick left them).
    /// </summary>
    public double AnimationRate =>
        (IsInsideTree() && !CanProcess()) || Runner?.PlaybackState is PlaybackState.Ended or PlaybackState.Stopped ? 0.0 : Runner?.GameSpeed ?? 1.0;

    /// <summary>Sizes the shared cargo meshes for camera zoom <paramref name="zoom"/> (one write per kind, only when the zoom changed).</summary>
    public void SetCargoZoom(float zoom)
    {
        _cargoZoom = zoom;
        float size = CargoSize * Math.Max(1f, zoom / CargoFullZoom);
        foreach (BoxMesh m in _cargoMeshes) m.Size = new Vector3(size, size, size);
    }

    /// <summary>Places every live unit at its interpolated position and facing and hides dead slots. No allocation once each slot has its node.</summary>
    /// <param name="delta">View seconds since the last call, for the hit flash's timer (0: the flash doesn't fade).</param>
    public void Sync(World world, float alpha, float delta = 0f)
    {
        UnitStore u = world.Units;
        Flash.UpdateWithSlotMax(u.Alive, u.Generation, u.Hp, MaxHp.Refreshed(world), delta);
        FogView? fog = Fog?.Refreshed(world);
        int n = Math.Min(u.Capacity, _views.Length);
        _castCount = 0;
        for (int i = 0; i < n; i++)
        {
            MeshInstance3D? view = _views[i];
            if (!u.Alive[i])
            {
                if (_shown[i]) Hide(i, view!);
                continue;
            }
            // A slot gets its node when it first holds a live unit, seen or not, so the fog never changes when nodes are made.
            view ??= CreateView(i);
            // M6-V21: the same for its type and a model type's instance: set when the slot gets its unit, seen or not, so a
            // fogged army coming into sight makes nothing (0 bytes). A model made hidden doesn't animate until shown.
            int type = u.TypeId[i];
            if (_viewType[i] != type)
            {
                SetType(i, view, type);
                if (!_shown[i] && _anim[i] is AnimationPlayer still) still.Active = false;
            }
            if (fog != null && !fog.ShowsUnit(i))
            {
                if (_shown[i]) Hide(i, view);
                continue;
            }
            MeshInstance3D? model = _modelMesh[i];
            int owner = u.Owner[i];
            if (_viewOwner[i] != owner && model != null)
            {
                // M6-V20: the model's team surface in the owner's colour (the faction's without per-player colours).
                int colour = _playerMats.Length > 0 ? owner : _factionColour[type];
                model.SetSurfaceOverrideMaterial(_models!.TeamSurface(type), _models.TeamMaterial(type, colour));
                _viewOwner[i] = owner;
            }
            else if (_viewOwner[i] != owner && _playerMats.Length > 0)
            {
                view.MaterialOverride = (uint)owner < (uint)_playerMats.Length ? _playerMats[owner] : null;
                _viewOwner[i] = owner;
            }
            if (!_shown[i])
            {
                view.Visible = true;
                _shown[i] = true;
                if (_anim[i] is AnimationPlayer resumed) resumed.Active = true;
            }
            Vector3 ground = GroundPoint(world, i, alpha);
            float facing = BlendFacing(u.PrevFacing[i], u.Facing[i], alpha);
            var yaw = new Basis(Vector3.Up, Yaw(facing));
            view.Transform = new Transform3D(yaw, ground + new Vector3(0f, _halfHeight[type], 0f));
            // M6-V34 (BUG-1955): a rigid model lies on the ground under its footprint; its node (bars, ring, pick) stays level.
            if (_tilts[type] && _model[i] is Node3D rigid) Tilt(i, type, rigid, world.Heightmap, ground, yaw);

            UnitState tint = TintStateFor(u.State[i]);
            bool lit = Flash.IsLit(i);
            if (tint != _shownTint[i] || lit != _shownLit[i])
            {
                // On a model the overlay goes on its mesh (the slot's own node draws nothing then), and only the hit flash:
                // a worker's state tint over the whole figure hid its outfit and team colour (M6-VH7, BUG-1320). Its
                // clip and cargo marker say what it is doing. A capsule keeps its tint.
                if (model != null) model.MaterialOverlay = lit ? _flashMat : null;
                else view.MaterialOverlay = lit ? _flashMat : _tints[(int)tint];
                _shownTint[i] = tint;
                _shownLit[i] = lit;
            }
            if (_anim[i] is AnimationPlayer anim)
            {
                int clip = (int)ClipFor(world, i);
                if (clip != _shownClip[i]) PlayClip(i, anim, clip);
                // M6-V24 (BUG-1530): the cast clip follows the cast, not the clock (AdvanceAnimations puts it there).
                if (_castLength[i] > 0f)
                {
                    _castAt[i] = CastClipTime(world, i, alpha, _castLength[i]);
                    _castSlots[_castCount++] = i;
                }
                else if (_shotLength[i] > 0f)
                {
                    // M6-VH9 (BUG-1601): a one-shot attack clip stands where the swing is, not where the clock is.
                    _castAt[i] = OneShotClipTime(world, i, alpha, _shotLength[i], _shotRelease[i]);
                    _castSlots[_castCount++] = i;
                }
            }
            sbyte cargo = u.Cargo[i] > 0 ? (sbyte)u.CargoKind[i] : (sbyte)-1;
            if (cargo != _shownCargo[i]) ShowCargo(i, view, type, cargo);
        }
    }

    // Shows or hides the slot's cargo marker; the marker is a child of the body, so it follows it and hides with it.
    private void ShowCargo(int slot, MeshInstance3D view, int type, sbyte cargo)
    {
        _shownCargo[slot] = cargo;
        MeshInstance3D? marker = _markers[slot];
        if (cargo < 0 || cargo >= _cargoMeshes.Length)
        {
            if (marker != null) marker.Visible = false;
            return;
        }
        if (marker == null)
        {
            marker = new MeshInstance3D { Name = "Cargo", CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            view.AddChild(marker);
            _markers[slot] = marker;
            MarkerCount++;
        }
        marker.Mesh = _cargoMeshes[cargo];
        // The node sits at the capsule's centre; the marker floats over the type's overlay line (the capsule's top, or a
        // model's figure: M6-VH8), so types of every height carry it just over the head.
        marker.Position = new Vector3(0f, _overlayLine[type] - _halfHeight[type] + CargoGap + CargoSize / 2f, 0f);
        marker.Visible = true;
    }

    private static StandardMaterial3D Tint(Color c) => new()
    {
        AlbedoColor = c,
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
    };

    private static BoxMesh CargoMesh(Color c) => new()
    {
        Size = new Vector3(CargoSize, CargoSize, CargoSize),
        Material = new StandardMaterial3D { AlbedoColor = c, Roughness = 0.6f },
    };

    /// <summary>Calls of <see cref="FillMaxHp"/> since the program started (a test counter: BUG-0490's one fill a frame).</summary>
    public static int MaxHpFills { get; private set; }

    /// <summary>
    /// Writes each live slot's maximum hit points, <c>World.MaxHp(slot)</c> (the type's <c>hp</c> plus its owner's hp techs),
    /// into <paramref name="maxHp"/>, 0 for a dead slot (M4-V7, BUG-0450: the hp bar's and the first-sight flash's maximum).
    /// One array read per live unit; allocation-free.
    /// </summary>
    public static void FillMaxHp(World world, Span<int> maxHp)
    {
        MaxHpFills++;
        UnitStore u = world.Units;
        int n = Math.Min(u.Capacity, maxHp.Length);
        for (int i = 0; i < n; i++) maxHp[i] = u.Alive[i] ? world.MaxHp(i) : 0;
    }

    /// <summary>A unit's interpolated ground point in view coordinates: lerp(PrevPosition, Position, alpha) with alpha clamped to [0, 1], on the terrain surface.</summary>
    public static Vector3 GroundPoint(World world, int slot, float alpha)
    {
        UnitStore u = world.Units;
        // Clamped so a bad alpha can never extrapolate past the current tick.
        float a = Math.Clamp(float.IsNaN(alpha) ? 1f : alpha, 0f, 1f);
        System.Numerics.Vector2 p = System.Numerics.Vector2.Lerp(u.PrevPosition[slot], u.Position[slot], a);
        return new Vector3(p.X, TerrainHeight.At(world.Heightmap, p.X, p.Y), p.Y);
    }

    /// <summary>A unit's interpolated sim facing: from <paramref name="prev"/> toward <paramref name="current"/> the short way round by alpha (clamped to [0, 1] like <see cref="GroundPoint"/>).</summary>
    /// <remarks>
    /// The difference is wrapped into [-π, π), so 0.9π to -0.9π turns 0.2π through ±π, not 1.8π
    /// back through 0. An exact half turn wraps to -π, so it always turns the same way. The result
    /// is not wrapped: it may leave [-π, π] by up to π, which <see cref="Yaw"/> doesn't mind.
    /// </remarks>
    public static float BlendFacing(float prev, float current, float alpha)
    {
        float a = Math.Clamp(float.IsNaN(alpha) ? 1f : alpha, 0f, 1f);
        float d = current - prev;
        d -= Mathf.Floor((d + Mathf.Pi) / Mathf.Tau) * Mathf.Tau;
        return prev + d * a;
    }

    /// <summary>Godot yaw (radians about +Y) that turns a node's forward (-Z) to the sim facing.</summary>
    /// <remarks>
    /// Sim facing θ = Atan2(vy, vx) points along (cos θ, sin θ) on the ground, which is Godot
    /// (cos θ, 0, sin θ). A yaw φ turns -Z to (-sin φ, 0, -cos φ); equal when φ = -θ - π/2.
    /// </remarks>
    public static float Yaw(float facing) => -facing - Mathf.Pi / 2f;

    /// <summary>Placeholder capsule height for a unit radius (at scale 1; the hit test's body, M7-V1).</summary>
    public static float BodyHeight(float radius) => 2f * radius + ExtraBodyHeight;

    /// <summary>A unit type's drawn capsule radius (M7-V3c): its collision radius alone, so a body is as wide as the room the sim gives it.</summary>
    /// <remarks>Data <c>scale</c> is the height only (<see cref="DrawnHeight"/>); scaling the width as well drew a 0.75 m giant 1.125 m wide,
    /// inside its neighbours (BUG-1260).</remarks>
    public static float DrawnRadius(UnitDef def) => def.Radius;

    /// <summary>A unit type's drawn capsule height (M7-V1): <see cref="BodyHeight"/> of its radius times its data <c>scale</c>, never under twice its radius.</summary>
    /// <remarks>BUG-1290: Godot's <see cref="CapsuleMesh"/> clamps its radius to half its height, so a wide type at a small scale
    /// (<c>scale &lt; 2 radius / (2 radius + 1)</c>) was drawn narrower than its collision radius; such a type is drawn as a ball
    /// instead, and the bar and markers that read this height follow it.</remarks>
    public static float DrawnHeight(UnitDef def) => Math.Max(BodyHeight(def.Radius) * def.Scale, 2f * DrawnRadius(def));

    /// <summary>
    /// Live unit slot <paramref name="slot"/>'s drawn radius (M7-V3c): its collision radius, what the rings, corpse and cue
    /// discs size from. One array read, allocation-free. Click and box select keep the sim's radius too
    /// (docs/03 "Implementation (M7-V1)", "(M7-V3c)").
    /// </summary>
    public static float DrawnRadius(World world, int slot) => world.Units.Radius[slot];

    /// <summary>The capsule mesh of unit type <paramref name="type"/> (shared by every unit of it), or null before <see cref="Bind"/>.</summary>
    public CapsuleMesh? MeshOf(int type) => (uint)type < (uint)_meshes.Length ? _meshes[type] : null;

    /// <summary>Converts a data colour 0xRRGGBB (sRGB) to a Godot colour.</summary>
    public static Color ColorFromRgb(uint rgb) =>
        new(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f);

    private void Hide(int slot, MeshInstance3D view)
    {
        view.Visible = false;
        _shown[slot] = false;
        // A hidden model doesn't animate (a dead slot may wait a long time for its next unit).
        if (_anim[slot] is AnimationPlayer anim) anim.Active = false;
    }

    // The slot now holds a unit of another type: the capsule's mesh, or the type's model (a new instance unless the slot
    // already holds one of the same scene). Material, overlay and clip are set again on the next lines of Sync.
    private void SetType(int slot, MeshInstance3D view, int type)
    {
        int old = _viewType[slot];
        _viewType[slot] = type;
        _viewOwner[slot] = -1;
        _shownTint[slot] = (UnitState)byte.MaxValue;
        _shownClip[slot] = -1;
        _castLength[slot] = 0f;
        _shotLength[slot] = 0f;
        bool model = _models?.Has(type) == true;
        bool sameScene = model && old >= 0 && _model[slot] != null && _modelPath[old] == _modelPath[type];
        if (_model[slot] != null && !sameScene)
        {
            // Out of the slot's node before it is freed (at the frame's end): otherwise it still holds the name "Model"
            // and a new model added this frame got an auto name (BUG-1322).
            view.RemoveChild(_model[slot]);
            _model[slot]!.QueueFree();
            _model[slot] = null;
            _modelMesh[slot] = null;
            _anim[slot] = null;
        }
        view.MaterialOverride = null;
        view.MaterialOverlay = null;
        if (!model)
        {
            view.Mesh = _meshes[type];
            return;
        }
        view.Mesh = null;
        if (_model[slot] == null)
        {
            // M6-V33: a rigid model gets no player (nothing on it is animated; the humanoid clips resolve to nothing on it).
            AnimationPlayer? anim = null;
            MeshInstance3D mesh;
            Node3D root = _models!.IsRigid(type) ? _models.Instantiate(type, out mesh) : _models.Instantiate(type, out mesh, out anim);
            view.AddChild(root);
            _model[slot] = root;
            _modelMesh[slot] = mesh;
            _anim[slot] = anim;
            _crowd.Reset(slot);
            ModelNodeCount++;
        }
        // The slot's node sits at the capsule's centre (the cargo marker's frame); the model's feet go to the ground. A data
        // scale other than 1 scales the model uniformly (M6-V20; since M7-V5 the Teblor figures, 1.5: the file holds the
        // base figure, the size comes from the data alone).
        float s = _modelScale[type];
        _model[slot]!.Transform = new Transform3D(Basis.Identity.Scaled(new Vector3(s, s, s)), new Vector3(0f, -_halfHeight[type], 0f));
        // M6-V34: the model starts upright; a rigid one is tilted by Sync's next lines (a figure that reuses the slot never is).
        _shownTilt[slot] = Vector3.Zero;
    }

    /// <summary>
    /// The plane a rigid model lies on (M6-V34, BUG-1955), in its node's frame: the ground heights under the four corners of
    /// <paramref name="footprint"/> (min x, max x, min z, max z in the model's frame, m, at the data scale), turned by
    /// <paramref name="yaw"/> about <paramref name="ground"/> (the centre's ground point, <see cref="TerrainHeight.At"/>);
    /// returns (slope along the model's x, slope along its z, the plane's height over <paramref name="ground"/> at the centre),
    /// the least-squares plane through the four (it passes through all four on one ramp). A cliff never tips it: each corner is
    /// read as <see cref="ReachedHeight"/> from the centre, so a corner beyond a wall (a cliff, a ramp's side wall: the disc
    /// sampler's rule, BUG-0223 / 0224) reads the ground on the centre's side of that wall, where the wall begins; over a
    /// plateau's drop or against a cliff's foot that is the centre's own level, so the machine stays level. On flat ground
    /// exactly (0, 0, 0). Allocation-free.
    /// </summary>
    public static Vector3 GroundPlane(Heightmap map, Vector3 ground, Basis yaw, Vector4 footprint)
    {
        float x0 = footprint.X, x1 = footprint.Y, z0 = footprint.Z, z1 = footprint.W;
        float h00 = CornerRise(map, ground, yaw, x0, z0), h10 = CornerRise(map, ground, yaw, x1, z0);
        float h01 = CornerRise(map, ground, yaw, x0, z1), h11 = CornerRise(map, ground, yaw, x1, z1);
        if (h00 == 0f && h10 == 0f && h01 == 0f && h11 == 0f) return Vector3.Zero;
        float b = (h10 + h11 - h00 - h01) / (2f * (x1 - x0));
        float c = (h01 + h11 - h00 - h10) / (2f * (z1 - z0));
        float mean = (h00 + h10 + h01 + h11) / 4f;
        return new Vector3(b, c, mean - b * (x0 + x1) / 2f - c * (z0 + z1) / 2f);
    }

    // The ground's rise over the centre's under the footprint corner (x, z) of the model's frame, as reached from the centre.
    private static float CornerRise(Heightmap map, Vector3 ground, Basis yaw, float x, float z)
    {
        Vector3 off = yaw.X * x + yaw.Z * z;
        return ReachedHeight(map, ground.X, ground.Z, ground.X + off.X, ground.Z + off.Z) - ground.Y;
    }

    /// <summary>
    /// The ground height (m) under sim point (<paramref name="x1"/>, <paramref name="y1"/>) as reached over the drawn surface
    /// from (<paramref name="x0"/>, <paramref name="y0"/>) in a straight line (M6-V34): <see cref="TerrainHeight.At"/> there when
    /// the surface is joined all the way, else the height on the near side of the first wall the line meets, at the point it
    /// meets it. A wall is <c>TerrainHeight.MaxUnder</c>'s (BUG-0223 / 0224): a cell edge where the two cells' surfaces don't
    /// meet. Drawn surfaces that join meet exactly (<see cref="TerrainHeight.CellCorners"/>), and the two cells are compared on
    /// the edge's own coordinate, so any step is a wall and no tolerance is needed; as a corner crosses a wall its reading
    /// does not jump (the near side's height at the crossing is where it was). Points off the map are clamped onto it, as
    /// <see cref="TerrainHeight.At"/> does. Allocation-free.
    /// </summary>
    public static float ReachedHeight(Heightmap map, float x0, float y0, float x1, float y1)
    {
        const float cs = MapConstants.CellSize;
        int ix = ClampCell(x0 / cs, map.Width), iy = ClampCell(y0 / cs, map.Height);
        int tx = ClampCell(x1 / cs, map.Width), ty = ClampCell(y1 / cs, map.Height);
        float dx = x1 - x0, dy = y1 - y0;
        int sx = Math.Sign(tx - ix), sy = Math.Sign(ty - iy);
        // Each step moves one cell toward the target, so the guard is never reached on a finite segment.
        for (int guard = Math.Abs(tx - ix) + Math.Abs(ty - iy); guard > 0 && (ix != tx || iy != ty); guard--)
        {
            float px = ix != tx && dx != 0f ? ((sx > 0 ? ix + 1 : ix) * cs - x0) / dx : float.PositiveInfinity;
            float py = iy != ty && dy != 0f ? ((sy > 0 ? iy + 1 : iy) * cs - y0) / dy : float.PositiveInfinity;
            if (float.IsPositiveInfinity(px) && float.IsPositiveInfinity(py)) break; // clamped off the map
            int nx = ix, ny = iy;
            float ex, ey;
            // The crossing on the edge's own coordinate (an exact multiple of the cell size), so both cells read it exactly.
            if (px <= py) { ex = (sx > 0 ? ix + 1 : ix) * cs; ey = y0 + dy * px; nx = ix + sx; }
            else { ey = (sy > 0 ? iy + 1 : iy) * cs; ex = x0 + dx * py; ny = iy + sy; }
            float here = TerrainHeight.InCell(map, ix, iy, ex, ey);
            if (here != TerrainHeight.InCell(map, nx, ny, ex, ey)) return here;
            ix = nx;
            iy = ny;
        }
        return TerrainHeight.InCell(map, ix, iy, x1, y1);
    }

    // TerrainHeight's cell clamp: in float before the cast (an out-of-range cast is int.MinValue); NaN lands on cell 0.
    private static int ClampCell(float f, int size) => f >= 0f ? (int)MathF.Min(f, size - 1) : 0;

    /// <summary>
    /// The rotation (M6-V34) that lays a model's upright frame on a plane rising <paramref name="slopeX"/> per meter along its
    /// x and <paramref name="slopeZ"/> along its z: its up the plane's normal, its forward (-Z) kept in the vertical plane of
    /// its heading, so the tilt never turns where it points. Identity for (0, 0).
    /// </summary>
    public static Basis TiltBasis(float slopeX, float slopeZ)
    {
        var up = new Vector3(-slopeX, 1f, -slopeZ).Normalized();
        var back = new Vector3(0f, slopeZ, 1f).Normalized();
        return new Basis(up.Cross(back).Normalized(), up, back);
    }

    // Lays slot `slot`'s rigid model on the ground under its footprint (GroundPlane), turned about its own origin (the ground
    // point under its centre) and lifted to the plane's height there. Writes the model only when its tilt changed, so a
    // machine on flat ground keeps the base transform SetType gave it.
    private void Tilt(int slot, int type, Node3D model, Heightmap map, Vector3 ground, Basis yaw)
    {
        Vector3 plane = GroundPlane(map, ground, yaw, _footprint[type]);
        if (plane == _shownTilt[slot]) return;
        _shownTilt[slot] = plane;
        float s = _modelScale[type];
        Basis basis = plane.X == 0f && plane.Y == 0f ? Basis.Identity : TiltBasis(plane.X, plane.Y);
        model.Transform = new Transform3D(basis.Scaled(new Vector3(s, s, s)), new Vector3(0f, plane.Z - _halfHeight[type], 0f));
    }

    /// <summary>Slot <paramref name="slot"/>'s shown tilt (M6-V34): <see cref="GroundPlane"/>'s slopes and lift as last drawn; zero while upright.</summary>
    public Vector3 ShownTilt(int slot) => (uint)slot < (uint)_shownTilt.Length ? _shownTilt[slot] : Vector3.Zero;

    /// <summary>The clip a model shows for slot <paramref name="slot"/>'s sim state (M6-V20): standing, moving, attacking, a worker's three states, and casting (M6-V23; played as idle by a type whose library lacks the cast clip).</summary>
    public static UnitModels.Clip ClipFor(World world, int slot)
    {
        UnitStore u = world.Units;
        switch (u.State[slot])
        {
            case UnitState.Moving: return UnitModels.Clip.Walk;
            case UnitState.Attacking: return UnitModels.Clip.Attack;
            case UnitState.Building: return UnitModels.Clip.Build;
            case UnitState.Casting: return UnitModels.Clip.Cast;
            case UnitState.Gathering:
                EntityHandle node = u.GatherNode[slot];
                ResourceKind kind = world.Resources.IsAlive(node) ? world.Data.Resources[world.Resources.TypeId[node.Index]].Resource : u.CargoKind[slot];
                return kind == ResourceKind.Wood ? UnitModels.Clip.GatherWood : UnitModels.Clip.GatherGold;
            default: return UnitModels.Clip.Idle; // Idle, Returning (standing with a load)
        }
    }

    // Plays the clip (idle when the type's library lacks it), started at a phase from the slot so a crowd doesn't move in
    // step. M6-V21: the type's own library (its file's clip map) decides which motion a state name is. M6-V24 (BUG-1530):
    // the cast clip starts at its first frame instead and from then on stands where the cast is (Sync, AdvanceAnimations).
    private void PlayClip(int slot, AnimationPlayer anim, int clip)
    {
        _shownClip[slot] = clip;
        _castLength[slot] = 0f;
        int type = _viewType[slot];
        if (!_models!.HasClip(type, (UnitModels.Clip)clip)) clip = (int)UnitModels.Clip.Idle;
        if (!_models.HasClip(type, (UnitModels.Clip)clip))
        {
            anim.Stop();
            return;
        }
        anim.Play(UnitModels.ClipNames[clip]);
        float length = _models.ClipLength(type, (UnitModels.Clip)clip);
        _shotLength[slot] = 0f;
        float release = _models.OneShotRelease(type, (UnitModels.Clip)clip);
        if (clip == (int)UnitModels.Clip.Cast)
        {
            _castLength[slot] = length;
            anim.Seek(0.0, true);
        }
        else if (release > 0f && length > 0f)
        {
            // M6-VH9 (BUG-1601): a clip the clip map marks one-shot (the Sapper's throw) starts in its ready pose and from then
            // on follows the swing (Sync, AdvanceAnimations), once per shot.
            _shotLength[slot] = length;
            _shotRelease[slot] = release;
            anim.Seek(0.0, true);
        }
        else if (length > 0f) anim.Seek(slot * CrowdPhase % length, true);
    }

    /// <summary>
    /// The time in a one-shot attack clip of <paramref name="length"/> seconds for slot <paramref name="slot"/> (M6-VH9,
    /// BUG-1601), whose release is <paramref name="release"/> of the way in: the clip is placed so its release meets the shot
    /// leaving. The sim's swing says when that is: mid-windup the shot leaves in <c>WindupTicks - alpha</c> ticks; between
    /// shots the next swing starts when the cooldown runs out, then winds up (<c>CooldownTicks + windup - alpha</c>, a cooldown
    /// of 0 waiting one tick). After a shot the clip plays on from the release to its end (the time since the shot from the
    /// data cooldown); before the lead-in it holds its first frame, the ready pose. Reads the unit store and the data only.
    /// </summary>
    public static float OneShotClipTime(World world, int slot, float alpha, float length, float release)
    {
        if (length <= 0f) return 0f;
        UnitStore u = world.Units;
        AttackDef attack = world.Data.Units[u.TypeId[slot]].Attack;
        float a = Math.Clamp(float.IsNaN(alpha) ? 1f : alpha, 0f, 1f);
        const float tick = (float)FixedStepClock.TickSeconds;
        float releaseAt = release * length;
        int windup = u.WindupTicks[slot], cooldown = u.CooldownTicks[slot];
        if (windup == 0)
        {
            // The follow-through of the shot just gone (its cooldown started with the swing, a windup before the shot).
            float since = (attack.CooldownTicks - attack.WindupTicks - cooldown + a) * tick;
            if (since >= 0f && releaseAt + since < length - CastEndMargin) return releaseAt + since;
        }
        float toShot = (windup > 0 ? windup - a : Math.Max(cooldown, 1) + attack.WindupTicks - a) * tick;
        float t = releaseAt - toShot;
        return t <= 0f ? 0f : Math.Min(t, length - CastEndMargin);
    }

    /// <summary>Seconds of clip between neighbouring slots' start phases (M6-V20), so a crowd doesn't move in step; the cast clip has none (BUG-1530).</summary>
    public const float CrowdPhase = 0.37f;

    /// <summary>Model instances created so far (M6-V20; one per slot and model scene it held).</summary>
    public int ModelNodeCount { get; private set; }

    private MeshInstance3D CreateView(int slot)
    {
        var view = new MeshInstance3D { Name = $"Unit{slot}", Visible = false };
        AddChild(view);
        _views[slot] = view;
        NodeCount++;
        return view;
    }
}
