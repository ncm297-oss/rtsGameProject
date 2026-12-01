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
/// M6-VH11 (BUG-1956, BUG-1957): the footprint is the model's contact rectangle (<see cref="UnitModels.Contacts"/>, its wheels'
/// bottoms), a crest's error is shared and the overhang kept clear (<see cref="GroundPlane(Heightmap, Vector3, Basis, Vector4, ReadOnlySpan{Vector3}, float)"/>),
/// and the drawn tilt eases toward that plane in game time (<see cref="EaseTilt"/>), exact on a unit's first shown frame.
/// Moving parts (M6-V35): a rigid model whose file has a swing (<see cref="UnitModels.Parts"/>: the Catapult's arm) turns it
/// about its pivot by <see cref="SwingShare"/> of its full turn, a function of the sim's swing alone (<c>WindupTicks</c>,
/// <c>CooldownTicks</c>, the tick and the frame's place between ticks): forward to the stop beam over the windup, back to rest
/// over the cooldown. So it follows the game speed, stands still while paused, and shows the same pose for the same tick live,
/// after a load and in a replay. The stone lying in the bucket (the file's shot node) is hidden from the release until the arm
/// is back at rest; <see cref="ShotStart"/> is where the drawn shot starts (<see cref="ProjectileViews"/>). A swing given up
/// before its release (a target lost mid-windup, a Stop) leaves the sim's cooldown counting as after a shot; such an arm is
/// kept at rest. M6-V36 (BUG-1984): a ranged machine's windup that runs out with no shot (its target too near, or past range
/// and grace, on the release tick) leaves the same cooldown as a release; its arm eases back from the beam over
/// <see cref="NoShotReturnSeconds"/> with the stone kept in the bucket. M6-VH12 (BUG-1983, CLAUDE.md rule 7): how the swing in
/// hand ended is read from the sim's saved <c>UnitStore.LastSwing</c> (<see cref="NoteOf"/>), not noted by the view, so a
/// loaded match draws what live play drew. A machine with a hang (the Ram's log) moves it and its ropes by the same share as a
/// swing (<see cref="UnitModels.Parts.HangPose"/>): forward on its ropes over the windup, foremost on the tick the hit lands,
/// back over the cooldown, level all the way.
/// M8-V1 (docs/02 "Stealth and detection", docs/03 "For the view (M4-V8)"): a drawn unit that is Stealthed
/// (<c>World.IsStealthed</c>) has the hidden look: see-through to <see cref="HiddenOpacity"/> and darker by
/// <see cref="HiddenDarkness"/>, eased in and out over <see cref="HiddenEaseSeconds"/> of game time. Which units are drawn is
/// the fog's rule, so this is the local player's and its allies' hidden units, and an enemy's that the local player detects
/// (an enemy's it does not detect is not drawn at all; a Revealed one is not Stealthed, so it is drawn as normal). The ease
/// starts on the tick the sim changed (noted by the runner's tick hook, <see cref="NoteHiddenLooks"/>) and is a function of
/// that tick and the clock (<see cref="HiddenLook"/>), so it is the same at every game speed and frame rate, stands still
/// while paused, and a unit new to the view (spawned, coming into sight, every unit after a load) shows the sim's answer at
/// once. A model keeps its shared team material (the darkening is the team shader's per-instance <c>hidden_dark</c>); a
/// capsule's darkening is one of <see cref="HiddenDarkLevels"/> shared overlay materials. Bars, rings, marks and order lines
/// are other views' and unchanged. M6-VH12 (BUG-2013): the team colour is darkened by <see cref="HiddenTeamDarkShare"/> of the
/// rest's (a model's team texels through the shader's <c>hidden_team_dark</c>; a capsule's overlays, one set per colour, go
/// toward its colour darkened, <see cref="DarkOverlayColour"/>), so an own hidden unit and a found enemy's keep their colours.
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

    private SimRunner? _runner;

    /// <summary>
    /// The runner whose sim is shown each frame; null shows nothing (tests call <see cref="Sync"/> directly). M8-V1: its every
    /// tick is read for the units' stealth (<see cref="NoteHiddenLooks"/>), so no tick of a fast frame is missed.
    /// </summary>
    public SimRunner? Runner
    {
        get => _runner;
        set
        {
            if (_runner != null) _runner.Ticked -= OnTicked;
            _runner = value;
            if (_runner != null) _runner.Ticked += OnTicked;
        }
    }

    public override void _ExitTree() => Runner = null;

    private void OnTicked(Simulation sim) => NoteHiddenLooks(sim.World);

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
    // BUG-2010: per slot, the generation of the live unit the fog hid at the last sync (0: drawn, or none). Not cleared
    // when the unit dies, so a death read after it still knows the player never saw the unit.
    private int[] _hiddenAliveGen = Array.Empty<int>();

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
    // M6-VH11: the footprint is the contact rectangle (UnitModels.Contacts, the wheels' bottoms) times the data scale
    // (BUG-1957), and the shown tilt is eased toward the rule's plane (BUG-1956): per slot its world up, which unit
    // generation (0: none; generations start at 1) it was eased for, and the ground point and facing the rule's plane was last read at.
    private bool[] _tilts = Array.Empty<bool>();
    private Vector4[] _footprint = Array.Empty<Vector4>();
    private Vector3[][] _overhang = Array.Empty<Vector3[]>();
    private Vector3[] _shownTilt = Array.Empty<Vector3>();
    private Vector3[] _shownUp = Array.Empty<Vector3>();
    private int[] _tiltFor = Array.Empty<int>();
    private Vector3[] _tiltGround = Array.Empty<Vector3>();
    private float[] _tiltFacing = Array.Empty<float>();
    private bool[] _tiltSettled = Array.Empty<bool>();
    // The game time (s) of the last Sync, what the next one eases tilts over from; NaN before the first.
    private double _tiltClock = double.NaN;
    // M6-V35: per type its moving parts (null: none); per slot its swing and shot nodes, its other meshes (the team material
    // and the flash go on them too), the share of the swing drawn (-1: not drawn yet) and whether the shot is hidden.
    // M6-VH12 (BUG-1983): how the swing in hand ended is the sim's (UnitStore.LastSwing, saved), no longer a view note.
    private UnitModels.Parts?[] _partsOf = Array.Empty<UnitModels.Parts?>();
    private Node3D?[] _swing = Array.Empty<Node3D?>();
    private Node3D?[] _shotNode = Array.Empty<Node3D?>();
    private MeshInstance3D[][] _partMeshes = Array.Empty<MeshInstance3D[]>();
    private float[] _shownSwing = Array.Empty<float>();
    private bool[] _shotHidden = Array.Empty<bool>();
    // M6-V36: per slot its hang and rope nodes (the Ram's log and ropes).
    private Node3D?[] _hang = Array.Empty<Node3D?>();
    private Node3D?[] _ropes = Array.Empty<Node3D?>();
    // M8-V1: the hidden look's ease per slot (drawing state only): whether the look eases toward hidden (the sim's
    // World.IsStealthed as last noted), the clock (ticks, the tick plus the frame's place) its ease started at (-infinity:
    // settled), the unit generation those belong to (0: none; a new unit, a fresh Bind after a load and a unit coming into
    // view are settled on what the sim says), the look last drawn (-1: none) and a capsule's darkening overlay level drawn.
    private bool[] _hiddenTo = Array.Empty<bool>();
    private double[] _hiddenSince = Array.Empty<double>();
    private int[] _hiddenGen = Array.Empty<int>();
    private float[] _shownHidden = Array.Empty<float>();
    private byte[] _shownDark = Array.Empty<byte>();
    // M6-VH12 (BUG-2013): per colour (each player's when Bind had per-player colours, then each faction's) the capsule's
    // darkening overlays, one per step (index 0 unused), toward that colour darkened (DarkOverlayColour), not toward black.
    private StandardMaterial3D[][] _darkMats = Array.Empty<StandardMaterial3D[]>();

    /// <summary>
    /// How opaque a hidden unit is drawn at the full hidden look (M8-V1, docs/02 "Stealth and detection", shadow.md "Art notes":
    /// a dark, see-through figure): 1 is solid. A look constant, not a gameplay number (docs/04 "M8-V1").
    /// </summary>
    public const float HiddenOpacity = 0.3f;

    /// <summary>How much darker a hidden unit is drawn at the full hidden look (M8-V1): its colour times <c>1 - HiddenDarkness</c>.</summary>
    public const float HiddenDarkness = 0.7f;

    /// <summary>How long the hidden look takes to come or go, seconds of game time (M8-V1: no pop; paused, it stands still).</summary>
    public const float HiddenEaseSeconds = 0.25f;

    /// <summary>The steps a capsule's darkening overlay takes over the ease (M8-V1): one shared material a step and colour, so the crowd's materials are never copied per unit.</summary>
    public const int HiddenDarkLevels = 16;

    /// <summary>
    /// How much of <see cref="HiddenDarkness"/> a hidden unit's team colour takes (M6-VH12, BUG-2013; docs/01 2026-12-01 (a)
    /// (2): "about half as much"): a model's team-coloured texels are darkened by <c>HiddenDarkness * HiddenTeamDarkShare</c>
    /// (team_colour.gdshader <c>hidden_team_dark</c>), the rest by <see cref="HiddenDarkness"/>; a capsule, all team colour, is
    /// darkened the team's way (<see cref="DarkOverlayColour"/>). So an own hidden figure and a found enemy's keep their
    /// colours. A look constant (docs/04 "Clean-up (M6-VH12)").
    /// </summary>
    public const float HiddenTeamDarkShare = 0.5f;

    // The team shader's per-instance darkening (team_colour.gdshader `hidden_dark`, `hidden_team_dark`), cached so a write
    // allocates no StringName.
    private static readonly StringName HiddenDarkParam = HiddenDarkName;
    private static readonly StringName HiddenTeamDarkParam = HiddenTeamDarkName;

    /// <summary>The team shader's per-instance parameter names (M8-V1, M6-VH12): the rest's darkening and the team colour's.</summary>
    public const string HiddenDarkName = "hidden_dark", HiddenTeamDarkName = "hidden_team_dark";

    /// <summary>How a unit's swing in hand is drawn by how it ended (M6-V35; M6-V36, BUG-1984: a release with no shot; M6-VH12: read from the sim's <c>LastSwing</c>, <see cref="NoteFor"/>).</summary>
    public enum SwingNote : byte
    {
        /// <summary>Nothing noted: drawn by <see cref="SwingShare"/> alone.</summary>
        None,
        /// <summary>Given up before its release (a target lost mid-windup, a Stop): drawn at rest.</summary>
        GivenUp,
        /// <summary>Its windup ran out with no shot (the target too near, or past range and grace): eased back to rest from the release (<see cref="NoShotShare"/>), the stone kept.</summary>
        NoShot,
        /// <summary>Released with its shot: drawn by <see cref="SwingShare"/>.</summary>
        Fired,
    }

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

    /// <summary>Where slot <paramref name="slot"/>'s one-shot attack clip was last placed (M6-VH9, seconds into the clip; M6-V36 test read), or NaN when it plays none.</summary>
    public float OneShotTimeOf(int slot) => (uint)slot < (uint)_shotLength.Length && _shotLength[slot] > 0f ? _castAt[slot] : float.NaN;

    /// <summary>Slot <paramref name="slot"/>'s one-shot attack clip's length and release share (M6-VH9; 0 when it plays none).</summary>
    public (float Length, float Release) OneShotOf(int slot) => (uint)slot < (uint)_shotLength.Length ? (_shotLength[slot], _shotRelease[slot]) : (0f, 0f);

    /// <summary>Hit-flash bookkeeping (M4-V1): which slots are lit and for how long.</summary>
    public HitFlash Flash { get; private set; } = new(0);

    /// <summary>The overlay material of a lit (just hit) unit.</summary>
    public StandardMaterial3D FlashMaterial => _flashMat;

    /// <summary>True while slot <paramref name="slot"/>'s view is drawn (a live unit the fog doesn't hide).</summary>
    public bool IsShown(int slot) => (uint)slot < (uint)_shown.Length && _shown[slot];

    /// <summary>
    /// True when <paramref name="unit"/> was alive and hidden by the fog's hide rule (fog, an undetected Stealthed enemy, a
    /// vision-blocking zone) at the last <see cref="Sync"/> that saw it alive (BUG-2010: its death leaves no marker). Kept
    /// after the unit dies, until the slot holds another unit; false for a unit the views never looked at.
    /// </summary>
    public bool HidAtLastLook(EntityHandle unit) =>
        (uint)unit.Index < (uint)_hiddenAliveGen.Length && unit.Generation != 0 && _hiddenAliveGen[unit.Index] == unit.Generation;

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
        _hiddenAliveGen = new int[unitCapacity];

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
        _shownUp = new Vector3[unitCapacity];
        _tiltFor = new int[unitCapacity];
        _tiltGround = new Vector3[unitCapacity];
        _tiltFacing = new float[unitCapacity];
        _tiltSettled = new bool[unitCapacity];
        _tiltClock = double.NaN;
        _partsOf = new UnitModels.Parts?[data.Units.Length];
        for (int t = 0; t < _partsOf.Length && _models != null; t++) _partsOf[t] = _models.PartsOf(t);
        _swing = new Node3D?[unitCapacity];
        _shotNode = new Node3D?[unitCapacity];
        _partMeshes = new MeshInstance3D[unitCapacity][];
        Array.Fill(_partMeshes, Array.Empty<MeshInstance3D>());
        _shownSwing = new float[unitCapacity];
        _shotHidden = new bool[unitCapacity];
        _hang = new Node3D?[unitCapacity];
        _ropes = new Node3D?[unitCapacity];
        _hiddenTo = new bool[unitCapacity];
        _hiddenSince = new double[unitCapacity];
        _hiddenGen = new int[unitCapacity];
        _shownHidden = new float[unitCapacity];
        Array.Fill(_shownHidden, -1f);
        _shownDark = new byte[unitCapacity];
        // M6-VH12 (BUG-2013): per colour a capsule is drawn in (each player's, then each faction's), its steps' overlays.
        int players = playerRgb?.Length ?? 0;
        _darkMats = new StandardMaterial3D[players + data.Factions.Length][];
        for (int c = 0; c < _darkMats.Length; c++)
        {
            Color body = ColorFromRgb(c < players ? playerRgb![c] : data.Factions[c - players].PrimaryColor);
            _darkMats[c] = new StandardMaterial3D[HiddenDarkLevels + 1];
            for (int k = 1; k <= HiddenDarkLevels; k++) _darkMats[c][k] = Tint(DarkOverlayColour(body, k));
        }
        _tilts = new bool[data.Units.Length];
        _footprint = new Vector4[data.Units.Length];
        _overhang = new Vector3[data.Units.Length][];
        Array.Fill(_overhang, Array.Empty<Vector3>());
        for (int t = 0; t < _tilts.Length && _models != null; t++)
        {
            if (!_models.IsRigid(t)) continue;
            Vector4 c = _models.Contacts(t) * data.Units[t].Scale;
            _footprint[t] = c;
            Vector3[] o = _models.Overhang(t);
            _overhang[t] = new Vector3[o.Length];
            for (int k = 0; k < o.Length; k++) _overhang[t][k] = o[k] * data.Units[t].Scale;
            _tilts[t] = c.Y - c.X > 0f && c.W - c.Z > 0f && float.IsFinite(c.Y - c.X) && float.IsFinite(c.W - c.Z);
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
        // M6-VH11 (BUG-1956): the game time since the last sync (the tick and the frame's place between ticks), which a tilt
        // eases over: the game speed's, nothing while paused or between two syncs of the same moment, never negative. A call
        // with no frame time (delta 0: a test's placement) shows the rule's plane at once.
        double clock = (world.TickNumber + Math.Clamp(float.IsNaN(alpha) ? 1f : alpha, 0f, 1f)) / (double)SimConstants.TicksPerSecond;
        float tiltTime = delta <= 0f ? -1f : double.IsNaN(_tiltClock) ? 0f : (float)Math.Max(0.0, clock - _tiltClock);
        _tiltClock = clock;
        // M8-V1: the hidden look's clock, in ticks (the game's time: still while paused, the same game time at every speed).
        double hiddenClock = world.TickNumber + Math.Clamp(float.IsNaN(alpha) ? 1f : alpha, 0f, 1f);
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
                _hiddenAliveGen[i] = u.Generation[i];
                continue;
            }
            _hiddenAliveGen[i] = 0;
            MeshInstance3D? model = _modelMesh[i];
            int owner = u.Owner[i];
            if (_viewOwner[i] != owner && model != null)
            {
                // M6-V20: the model's team surface in the owner's colour (the faction's without per-player colours).
                int colour = _playerMats.Length > 0 ? owner : _factionColour[type];
                model.SetSurfaceOverrideMaterial(_models!.TeamSurface(type), _models.TeamMaterial(type, colour));
                // M6-V35: a moving part's mesh is drawn with the same material (one surface, the same atlas).
                foreach (MeshInstance3D part in _partMeshes[i]) part.SetSurfaceOverrideMaterial(0, _models.TeamMaterial(type, colour));
                _viewOwner[i] = owner;
            }
            else if (_viewOwner[i] != owner && _playerMats.Length > 0)
            {
                view.MaterialOverride = (uint)owner < (uint)_playerMats.Length ? _playerMats[owner] : null;
                _viewOwner[i] = owner;
                // M6-VH12: a hidden capsule's overlay is in its owner's colour, so it is written again below.
                _shownTint[i] = (UnitState)byte.MaxValue;
            }
            if (!_shown[i])
            {
                view.Visible = true;
                _shown[i] = true;
                if (_anim[i] is AnimationPlayer resumed) resumed.Active = true;
                // M8-V1: a unit coming into view shows the look the sim gives it now (no ease from what it was out of view).
                _hiddenGen[i] = 0;
            }
            Vector3 ground = GroundPoint(world, i, alpha);
            float facing = BlendFacing(u.PrevFacing[i], u.Facing[i], alpha);
            var yaw = new Basis(Vector3.Up, Yaw(facing));
            view.Transform = new Transform3D(yaw, ground + new Vector3(0f, _halfHeight[type], 0f));
            // M6-V34 (BUG-1955): a rigid model lies on the ground under its footprint; its node (bars, ring, pick) stays level.
            if (_tilts[type] && _model[i] is Node3D rigid) Tilt(i, type, rigid, world.Heightmap, ground, facing, yaw, u.Generation[i], tiltTime);
            // M6-V35: the swing (the Catapult's arm) where the sim's swing is; M6-V36: the hang (the Ram's log) too.
            if (_swing[i] != null || _hang[i] != null) PoseParts(world, i, type, alpha);

            // M8-V1: the hidden look, eased from the sim's stealth (noted on every tick by the runner's hook, else here).
            NoteHidden(world, i, world.TickNumber);
            float look = HiddenLook(_hiddenTo[i], _hiddenSince[i], hiddenClock);
            if (look != _shownHidden[i]) DrawHidden(i, view, model, look);
            byte dark = model == null ? DarkLevel(look) : (byte)0;

            UnitState tint = TintStateFor(u.State[i]);
            bool lit = Flash.IsLit(i);
            if (tint != _shownTint[i] || lit != _shownLit[i] || dark != _shownDark[i])
            {
                // On a model the overlay goes on its mesh (the slot's own node draws nothing then), and only the hit flash:
                // a worker's state tint over the whole figure hid its outfit and team colour (M6-VH7, BUG-1320). Its
                // clip and cargo marker say what it is doing. A capsule keeps its tint; M8-V1: a hidden capsule's darkening
                // takes the tint's place (the flash still comes first).
                if (model != null)
                {
                    model.MaterialOverlay = lit ? _flashMat : null;
                    foreach (MeshInstance3D part in _partMeshes[i]) part.MaterialOverlay = lit ? _flashMat : null;
                }
                else view.MaterialOverlay = lit ? _flashMat : dark > 0 ? _darkMats[DarkColourOf(owner, type)][dark] : _tints[(int)tint];
                _shownTint[i] = tint;
                _shownLit[i] = lit;
                _shownDark[i] = dark;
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
                    // M6-VH9 (BUG-1601): a one-shot attack clip stands where the swing is, not where the clock is. M6-V36
                    // (BUG-1984's family): a swing that threw nothing (given up, or its windup ran out with no shot) plays no
                    // follow-through when the unit plants again inside that cooldown.
                    SwingNote note = NoteOf(world, i);
                    _castAt[i] = OneShotClipTime(world, i, alpha, _shotLength[i], _shotRelease[i], note != SwingNote.GivenUp && note != SwingNote.NoShot);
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
        // M6-VH11: shown again (out of the fog, a new unit) it starts on the rule's plane, never eased from a stale tilt.
        if ((uint)slot < (uint)_tiltFor.Length) _tiltFor[slot] = 0;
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
            _swing[slot] = null;
            _shotNode[slot] = null;
            _hang[slot] = null;
            _ropes[slot] = null;
            _partMeshes[slot] = Array.Empty<MeshInstance3D>();
        }
        // M6-V35: a slot's next unit starts with its swing at rest and its shot in the bucket (drawn on its first sync).
        _shownSwing[slot] = -1f;
        _shotHidden[slot] = false;
        if (_shotNode[slot] is Node3D shotShown) shotShown.Visible = true;
        view.MaterialOverride = null;
        view.MaterialOverlay = null;
        // M8-V1: the hidden look is drawn again on the next lines of Sync (a kept model keeps its instance values till then).
        view.Transparency = 0f;
        _shownHidden[slot] = -1f;
        _shownDark[slot] = 0;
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
            // M6-V35: its moving parts' nodes (found once per instance).
            if (_partsOf[type] is UnitModels.Parts parts)
            {
                _swing[slot] = parts.Swing != null ? root.GetNode<Node3D>(parts.Swing) : null;
                _shotNode[slot] = parts.Shot != null ? root.GetNode<Node3D>(parts.Shot) : null;
                _hang[slot] = parts.Hang != null ? root.GetNode<Node3D>(parts.Hang) : null;
                _ropes[slot] = parts.Ropes != null ? root.GetNode<Node3D>(parts.Ropes) : null;
                var meshes = new MeshInstance3D[parts.Meshes.Length];
                for (int k = 0; k < meshes.Length; k++) meshes[k] = root.GetNode<MeshInstance3D>(parts.Meshes[k]);
                _partMeshes[slot] = meshes;
            }
        }
        // The slot's node sits at the capsule's centre (the cargo marker's frame); the model's feet go to the ground. A data
        // scale other than 1 scales the model uniformly (M6-V20; since M7-V5 the Teblor figures, 1.5: the file holds the
        // base figure, the size comes from the data alone).
        float s = _modelScale[type];
        _model[slot]!.Transform = new Transform3D(Basis.Identity.Scaled(new Vector3(s, s, s)), new Vector3(0f, -_halfHeight[type], 0f));
        // M6-V34: the model starts upright; a rigid one is tilted by Sync's next lines (a figure that reuses the slot never is).
        _shownTilt[slot] = Vector3.Zero;
        _tiltFor[slot] = 0;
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
    /// exactly (0, 0, 0). M6-VH11 (BUG-1957): the view passes the contact rectangle (<see cref="TiltFootprint"/>, the wheels'
    /// bottoms), and over a crest the plane is raised by <paramref name="crestShare"/> of the most the ground stands over it
    /// at the rectangle's centre and edge middles (0: the plain fit, M6-V34's rule). Allocation-free.
    /// </summary>
    public static Vector3 GroundPlane(Heightmap map, Vector3 ground, Basis yaw, Vector4 footprint, float crestShare = CrestShare) =>
        GroundPlane(map, ground, yaw, footprint, ReadOnlySpan<Vector3>.Empty, crestShare);

    /// <summary>
    /// <see cref="GroundPlane(Heightmap, Vector3, Basis, Vector4, float)"/> with the model's overhang points (M6-VH11, BUG-1957:
    /// <see cref="UnitModels.Overhang"/> times the data scale, in the model's frame): where one of them would dip into the
    /// ground (a slope ahead that the wheels have not reached yet, a ramp's foot), the plane is raised clear of the deepest dip
    /// (or by the crest's share, whichever is more; with <paramref name="crestShare"/> 0, M6-V34's plain fit, neither).
    /// Never leaning past <see cref="SteepestGround"/>; level at once with no ramp cell in reach (<see cref="RampDistance"/>).
    /// Allocation-free.
    /// </summary>
    public static Vector3 GroundPlane(Heightmap map, Vector3 ground, Basis yaw, Vector4 footprint, ReadOnlySpan<Vector3> overhang, float crestShare = CrestShare)
    {
        float x0 = footprint.X, x1 = footprint.Y, z0 = footprint.Z, z1 = footprint.W;
        // Only a ramp's cells slope (a step to another level is a wall, read on the near side): with no ramp cell within the
        // reach of any point read, every reading is the centre's own height and the plane is level. Exact, and the
        // common case's cost (a machine on open ground reads nothing).
        float reach2 = MathF.Max(MathF.Max(x0 * x0, x1 * x1) + MathF.Max(z0 * z0, z1 * z1), 0f);
        for (int k = 0; k < overhang.Length; k++) reach2 = MathF.Max(reach2, overhang[k].X * overhang[k].X + overhang[k].Z * overhang[k].Z);
        int reachCells = (int)MathF.Ceiling(MathF.Sqrt(reach2) / MapConstants.CellSize) + 1;
        if (RampDistance(map, ClampCell(ground.X / MapConstants.CellSize, map.Width), ClampCell(ground.Z / MapConstants.CellSize, map.Height)) > reachCells)
            return Vector3.Zero;
        float h00 = CornerRise(map, ground, yaw, x0, z0), h10 = CornerRise(map, ground, yaw, x1, z0);
        float h01 = CornerRise(map, ground, yaw, x0, z1), h11 = CornerRise(map, ground, yaw, x1, z1);
        bool level = h00 == 0f && h10 == 0f && h01 == 0f && h11 == 0f;
        float b = 0f, c = 0f, lift = 0f;
        if (!level)
        {
            b = (h10 + h11 - h00 - h01) / (2f * (x1 - x0));
            c = (h01 + h11 - h00 - h10) / (2f * (z1 - z0));
            float mean = (h00 + h10 + h01 + h11) / 4f;
            lift = mean - b * (x0 + x1) / 2f - c * (z0 + z1) / 2f;
        }
        if (crestShare == 0f) return level ? Vector3.Zero : new Vector3(b, c, lift);
        // M6-VH11 (BUG-1957): over a crest the plane through the four contact corners passes under the ground between them;
        // the plane is raised by crestShare of the most the ground stands over it at the rectangle's centre and its edges'
        // middles, so that error is shared between the contacts floating and the middle sinking. A hollow (the ground under
        // the plane) is left alone: lowering the plane there would sink the contacts. On four level contacts there is no crest.
        float over = 0f;
        if (!level)
        {
            float xm = (x0 + x1) / 2f, zm = (z0 + z1) / 2f;
            over = MathF.Max(over, CornerRise(map, ground, yaw, xm, zm) - (lift + b * xm + c * zm));
            over = MathF.Max(over, CornerRise(map, ground, yaw, x0, zm) - (lift + b * x0 + c * zm));
            over = MathF.Max(over, CornerRise(map, ground, yaw, x1, zm) - (lift + b * x1 + c * zm));
            over = MathF.Max(over, CornerRise(map, ground, yaw, xm, z0) - (lift + b * xm + c * z0));
            over = MathF.Max(over, CornerRise(map, ground, yaw, xm, z1) - (lift + b * xm + c * z1));
        }
        // The overhang: how far its lowest points would sit under the ground (each at its own height over the plane); the
        // plane is raised clear of the deepest (a part beyond the wheels can't share: nothing holds it up but the lift).
        float dip = 0f;
        for (int k = 0; k < overhang.Length; k++)
        {
            Vector3 o = overhang[k];
            dip = MathF.Max(dip, CornerRise(map, ground, yaw, o.X, o.Z) - (lift + b * o.X + c * o.Z + o.Y));
        }
        if (level && dip <= 0f) return Vector3.Zero;
        // Never leaning more than the steepest ground the map draws (a plane fitted over a bend between two ramps' cells can
        // combine both slopes).
        float steep = SteepestGround(map), g2 = b * b + c * c;
        if (g2 > steep * steep)
        {
            float k = steep / MathF.Sqrt(g2);
            b *= k;
            c *= k;
        }
        return new Vector3(b, c, lift + MathF.Max(crestShare * over, dip));
    }

    // SteepestGround's cache: the map it was measured on and its slope.
    private static Heightmap? _steepMap;
    private static float _steepSlope;
    // RampDistance's cache: the map, and per cell the distance (cells, 8-neighbour steps, at most 255) to its nearest ramp cell.
    private static Heightmap? _rampMap;
    private static byte[] _rampDist = Array.Empty<byte>();

    /// <summary>
    /// How many cells (8-neighbour steps, at most 255) cell (<paramref name="x"/>, <paramref name="y"/>) of map
    /// <paramref name="map"/> is from its nearest ramp cell (M6-VH11): 0 on a ramp. Measured once per map (a breadth-first
    /// pass) and cached; allocation-free after that.
    /// </summary>
    public static int RampDistance(Heightmap map, int x, int y)
    {
        if (!ReferenceEquals(map, _rampMap))
        {
            int w = map.Width, h = map.Height;
            var dist = new byte[w * h];
            Array.Fill(dist, byte.MaxValue);
            var queue = new int[w * h];
            int head = 0, tail = 0;
            for (int cy = 0; cy < h; cy++)
                for (int cx = 0; cx < w; cx++)
                    if (map.IsRamp(cx, cy)) { dist[cy * w + cx] = 0; queue[tail++] = cy * w + cx; }
            while (head < tail)
            {
                int c = queue[head++], cx = c % w, cy = c / w, d = dist[c] + 1;
                if (d >= byte.MaxValue) continue;
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int nx = cx + dx, ny = cy + dy;
                        if ((uint)nx >= (uint)w || (uint)ny >= (uint)h || dist[ny * w + nx] <= d) continue;
                        dist[ny * w + nx] = (byte)d;
                        queue[tail++] = ny * w + nx;
                    }
            }
            _rampDist = dist;
            _rampMap = map;
        }
        return (uint)x < (uint)map.Width && (uint)y < (uint)map.Height ? _rampDist[y * map.Width + x] : byte.MaxValue;
    }

    /// <summary>
    /// The steepest slope (rise a meter) of map <paramref name="map"/>'s drawn ground (M6-VH11): over every cell, the
    /// gradient of its surface at each of its four corners (<see cref="TerrainHeight.CellCorners"/>; a cell is bilinear, so
    /// its steepest is at a corner). Measured once per map and cached; allocation-free after that.
    /// </summary>
    public static float SteepestGround(Heightmap map)
    {
        if (ReferenceEquals(map, _steepMap)) return _steepSlope;
        Span<float> h = stackalloc float[4];
        float worst = 0f;
        const float cs = MapConstants.CellSize;
        for (int y = 0; y < map.Height; y++)
            for (int x = 0; x < map.Width; x++)
            {
                if (!map.IsRamp(x, y)) continue; // only a ramp's cells slope; the rest are level or walls
                TerrainHeight.CellCorners(map, x, y, h);
                float ax = MathF.Abs(h[1] - h[0]) / cs, bx = MathF.Abs(h[3] - h[2]) / cs;
                float ay = MathF.Abs(h[2] - h[0]) / cs, by = MathF.Abs(h[3] - h[1]) / cs;
                // Each corner's own pair of edges: (0, 0) ax / ay, (1, 0) ax / by, (0, 1) bx / ay, (1, 1) bx / by.
                worst = MathF.Max(worst, MathF.Max(MathF.Max(ax * ax + ay * ay, ax * ax + by * by), MathF.Max(bx * bx + ay * ay, bx * bx + by * by)));
            }
        _steepMap = map;
        _steepSlope = MathF.Sqrt(worst);
        return _steepSlope;
    }

    /// <summary>
    /// The rule's plane for a rigid model of type <paramref name="type"/> standing at <paramref name="ground"/> turned by
    /// <paramref name="yaw"/> (M6-VH11): <see cref="GroundPlane(Heightmap, Vector3, Basis, Vector4, ReadOnlySpan{Vector3}, float)"/>
    /// on its <see cref="TiltFootprint"/> and overhang points, what <see cref="Sync"/> eases the shown tilt toward. Zero for a type that is not tilted.
    /// </summary>
    public Vector3 RulePlane(Heightmap map, Vector3 ground, Basis yaw, int type) =>
        (uint)type < (uint)_tilts.Length && _tilts[type] ? GroundPlane(map, ground, yaw, _footprint[type], _overhang[type]) : Vector3.Zero;

    /// <summary>
    /// The share of a crest's error (the most the ground stands over the contact plane between the contacts) the plane is
    /// raised by (M6-VH11, BUG-1957): a half, so the contacts float and the middle sinks by the same amount.
    /// </summary>
    public const float CrestShare = 0.5f;

    /// <summary>
    /// How fast a rigid model's shown tilt may turn toward the rule's plane (<see cref="GroundPlane"/>), in degrees a second
    /// of game time (M6-VH11, BUG-1956): 1.2 degrees a 60 Hz frame at game speed 1, so a pop of the rule's plane (a corner's
    /// line passing a wall cell's vertex) is drawn as a short glide; faster than any drive over a ramp turns it at speed 1.
    /// </summary>
    public const float TiltEaseDegrees = 72f;

    /// <summary>How fast a rigid model's shown lift over its ground may follow the rule's plane, m a second of game time (M6-VH11, with <see cref="TiltEaseDegrees"/>).</summary>
    public const float TiltEaseLift = 2f;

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
    // M6-VH11 (BUG-1956): the shown tilt eases toward the rule's plane in the world (its up turns by at most TiltEaseDegrees,
    // its lift by TiltEaseLift, a second of `time`), so a turn on a ramp never lags and a pop of the plane is a short glide.
    // It is the rule's plane at once on the first frame a unit is shown in the slot (`generation` new to it: spawned, out
    // of fog, a reused slot, a new Bind after a load) and when `time` < 0 (no frame time). Once it has reached the plane and
    // the machine stands still (same ground point and facing), the plane is not read again. Drawing state only.
    private void Tilt(int slot, int type, Node3D model, Heightmap map, Vector3 ground, float facing, Basis yaw, int generation, float time)
    {
        bool snap = time < 0f || _tiltFor[slot] != generation;
        if (!snap && _tiltSettled[slot] && ground == _tiltGround[slot] && facing == _tiltFacing[slot]) return;
        Vector3 plane = GroundPlane(map, ground, yaw, _footprint[type], _overhang[type]);
        bool turned = facing != _tiltFacing[slot];
        _tiltGround[slot] = ground;
        _tiltFacing[slot] = facing;
        _tiltFor[slot] = generation;
        Vector3 up = _shownUp[slot];
        Vector3 shown = snap ? SnapTilt(plane, yaw, out up) : EaseTiltClear(map, ground, yaw, _shownTilt[slot], ref up, plane, turned, time, _footprint[type], _overhang[type]);
        _tiltSettled[slot] = shown == plane;
        _shownUp[slot] = up;
        if (shown == _shownTilt[slot]) return;
        _shownTilt[slot] = shown;
        float s = _modelScale[type];
        Basis basis = shown.X == 0f && shown.Y == 0f ? Basis.Identity : TiltBasis(shown.X, shown.Y);
        model.Transform = new Transform3D(basis.Scaled(new Vector3(s, s, s)), new Vector3(0f, shown.Z - _halfHeight[type], 0f));
    }

    /// <summary>
    /// One frame of the eased tilt (M6-VH11, BUG-1956): the shown tilt <paramref name="shown"/> (slopes along the model's x and z,
    /// lift; as <see cref="ShownTilt"/>) whose up in the world is <paramref name="up"/>, moved toward the rule's
    /// <paramref name="plane"/> for a model turned by <paramref name="yaw"/>: its up turns by at most
    /// <see cref="TiltEaseDegrees"/> and its lift by <see cref="TiltEaseLift"/> a second of game time <paramref name="time"/>,
    /// together; exactly <paramref name="plane"/> once both are within reach. <paramref name="up"/> becomes the new shown up.
    /// With no time and no turn (<paramref name="turned"/> false) it returns <paramref name="shown"/> unchanged. Allocation-free.
    /// </summary>
    public static Vector3 EaseTilt(Vector3 shown, ref Vector3 up, Vector3 plane, Basis yaw, bool turned, float time)
    {
        Vector3 target = yaw * PlaneUp(plane);
        float angle = up.AngleTo(target), liftGap = MathF.Abs(plane.Z - shown.Z);
        float maxAngle = Mathf.DegToRad(TiltEaseDegrees) * MathF.Max(time, 0f), maxLift = TiltEaseLift * MathF.Max(time, 0f), f = 1f;
        if (angle > maxAngle) f = maxAngle / angle;
        if (liftGap > maxLift) f = MathF.Min(f, maxLift / liftGap);
        if (f >= 1f)
        {
            up = target;
            return plane;
        }
        // Paused (no time) and not turned: exactly as it stands, not a round trip's last bits.
        if (f <= 0f && !turned) return shown;
        up = up.Slerp(target, f).Normalized();
        Vector3 local = yaw.Transposed() * up;
        return new Vector3(-local.X / local.Y, -local.Z / local.Y, shown.Z + (plane.Z - shown.Z) * f);
    }

    /// <summary>
    /// <see cref="EaseTilt"/> lifted clear of the ground (M6-V35, BUG-1981): while the drawn tilt is still on its way to the rule's
    /// <paramref name="plane"/>, its lift is raised (never lowered) so that no corner of the contact rectangle
    /// <paramref name="footprint"/> and no <paramref name="overhang"/> point is under the ground as reached from the centre
    /// (<see cref="ClearLift"/>); on the plane it is the plane. Only the lift changes, so the tilt's turn a frame is EaseTilt's.
    /// What <see cref="Sync"/> draws for a rigid model; allocation-free.
    /// </summary>
    public static Vector3 EaseTiltClear(Heightmap map, Vector3 ground, Basis yaw, Vector3 shown, ref Vector3 up, Vector3 plane, bool turned, float time, Vector4 footprint, ReadOnlySpan<Vector3> overhang)
    {
        Vector3 eased = EaseTilt(shown, ref up, plane, yaw, turned, time);
        if (eased == plane) return eased;
        return new Vector3(eased.X, eased.Y, MathF.Max(eased.Z, ClearLift(map, ground, yaw, eased, footprint, overhang)));
    }

    /// <summary>
    /// The least lift (m over <paramref name="ground"/>) at which a model tilted by <paramref name="tilt"/>'s slopes keeps the
    /// four corners of <paramref name="footprint"/> and every <paramref name="overhang"/> point (each at its own height over the
    /// plane) out of the ground as reached from its centre (M6-V35, BUG-1981). Allocation-free.
    /// </summary>
    public static float ClearLift(Heightmap map, Vector3 ground, Basis yaw, Vector3 tilt, Vector4 footprint, ReadOnlySpan<Vector3> overhang)
    {
        float b = tilt.X, c = tilt.Y, x0 = footprint.X, x1 = footprint.Y, z0 = footprint.Z, z1 = footprint.W;
        float need = MathF.Max(MathF.Max(CornerRise(map, ground, yaw, x0, z0) - b * x0 - c * z0, CornerRise(map, ground, yaw, x1, z0) - b * x1 - c * z0),
            MathF.Max(CornerRise(map, ground, yaw, x0, z1) - b * x0 - c * z1, CornerRise(map, ground, yaw, x1, z1) - b * x1 - c * z1));
        for (int k = 0; k < overhang.Length; k++)
            need = MathF.Max(need, CornerRise(map, ground, yaw, overhang[k].X, overhang[k].Z) - b * overhang[k].X - c * overhang[k].Z - overhang[k].Y);
        return need;
    }

    /// <summary>The tilt shown at once (M6-VH11): <paramref name="plane"/> itself, with its up in the world for a model turned by <paramref name="yaw"/>.</summary>
    public static Vector3 SnapTilt(Vector3 plane, Basis yaw, out Vector3 up)
    {
        up = yaw * PlaneUp(plane);
        return plane;
    }

    /// <summary>The up, in the model's frame, of a plane rising <c>plane.X</c> a meter along its x and <c>plane.Y</c> along its z (the tilt's normal).</summary>
    public static Vector3 PlaneUp(Vector3 plane) => new Vector3(-plane.X, 1f, -plane.Y).Normalized();

    /// <summary>
    /// Type <paramref name="type"/>'s tilt footprint (M6-VH11): its contact rectangle (<see cref="UnitModels.Contacts"/>, the
    /// wheels' bottoms) times the data scale, (min x, max x, min z, max z) in the model's frame, m; what <see cref="Sync"/>
    /// passes <see cref="GroundPlane"/>. Zero for a type that is not tilted.
    /// </summary>
    public Vector4 TiltFootprint(int type) => (uint)type < (uint)_footprint.Length ? _footprint[type] : Vector4.Zero;

    /// <summary>Slot <paramref name="slot"/>'s shown tilt (M6-V34; M6-VH11: eased toward <see cref="GroundPlane"/>): the drawn plane's slopes along the model's x and z and its lift, as last drawn; zero while upright.</summary>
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
    /// M6-V36: with <paramref name="shotGone"/> false (the view noted that the last swing threw nothing) there is no
    /// follow-through: the clip holds the ready pose until the next swing's lead-in.
    /// </summary>
    public static float OneShotClipTime(World world, int slot, float alpha, float length, float release, bool shotGone = true)
    {
        if (length <= 0f) return 0f;
        UnitStore u = world.Units;
        AttackDef attack = world.Data.Units[u.TypeId[slot]].Attack;
        float a = Math.Clamp(float.IsNaN(alpha) ? 1f : alpha, 0f, 1f);
        const float tick = (float)FixedStepClock.TickSeconds;
        float releaseAt = release * length;
        int windup = u.WindupTicks[slot], cooldown = u.CooldownTicks[slot];
        if (windup == 0 && shotGone)
        {
            // The follow-through of the shot just gone (its cooldown started with the swing, a windup before the shot).
            float since = (attack.CooldownTicks - attack.WindupTicks - cooldown + a) * tick;
            if (since >= 0f && releaseAt + since < length - CastEndMargin) return releaseAt + since;
        }
        float toShot = (windup > 0 ? windup - a : Math.Max(cooldown, 1) + attack.WindupTicks - a) * tick;
        float t = releaseAt - toShot;
        return t <= 0f ? 0f : Math.Min(t, length - CastEndMargin);
    }

    /// <summary>
    /// How long before its cooldown ends a swing is back at rest, at most (M6-V35), in seconds of game time: the arm is winched
    /// back over the cooldown and stands at rest a moment before the next windup (a quarter of the time between the release
    /// and the cooldown's end when that is shorter).
    /// </summary>
    public const float SwingRestLeadSeconds = 0.5f;

    /// <summary>
    /// How many ticks after the release a swing takes to come back to rest (M6-V35, <see cref="SwingShare"/>): the time from the
    /// release to the cooldown's end (<paramref name="cooldownTicks"/> less <paramref name="windupTicks"/>, the data's), less
    /// <see cref="SwingRestLeadSeconds"/> or a quarter of it, whichever is less; at least one tick.
    /// </summary>
    public static float SwingReturnTicks(int windupTicks, int cooldownTicks)
    {
        int back = cooldownTicks - windupTicks;
        float lead = Math.Min(SwingRestLeadSeconds * SimConstants.TicksPerSecond, back / 4f);
        return Math.Max(1f, back - lead);
    }

    /// <summary>
    /// How far along its swing slot <paramref name="slot"/>'s machine is (M6-V35): 0 at rest, 1 at the end of its swing (the
    /// Catapult's arm against the stop beam), a function of the sim's swing and the frame's place between ticks alone. Over the
    /// windup the arm swings forward, accelerating (the share of the windup gone, squared), and reaches 1 on the release tick;
    /// from the release (<c>WindupTicks</c> 0, the cooldown <c>CooldownTicks - WindupTicks</c> of the data's) it comes back over
    /// <see cref="SwingReturnTicks"/>, easing in and out, and stands at rest after. <paramref name="released"/> is true while it
    /// comes back (the stone is out of the bucket). With no swing in hand (never attacked, the cooldown over) 0. Reads the unit
    /// store and the data only; allocation-free. A swing given up before its release is not told apart here (the cooldown counts
    /// the same): <see cref="Sync"/> keeps such an arm at rest (<see cref="NoteOf"/>).
    /// </summary>
    public static float SwingShare(World world, int slot, float alpha, out bool released)
    {
        released = false;
        UnitStore u = world.Units;
        AttackDef attack = world.Data.Units[u.TypeId[slot]].Attack;
        float a = Math.Clamp(float.IsNaN(alpha) ? 1f : alpha, 0f, 1f);
        int windup = u.WindupTicks[slot], cooldown = u.CooldownTicks[slot];
        if (windup > 0)
        {
            float p = attack.WindupTicks > 0 ? Math.Clamp((attack.WindupTicks - windup + a) / attack.WindupTicks, 0f, 1f) : 1f;
            return p * p;
        }
        if (cooldown <= 0) return 0f;
        // Ticks since the release (a cooldown counts down from the data's at the swing's first tick, the windup after it).
        float since = attack.CooldownTicks - attack.WindupTicks - cooldown + a;
        float span = SwingReturnTicks(attack.WindupTicks, attack.CooldownTicks);
        if (since < 0f || since >= span) return 0f;
        released = true;
        float r = since / span;
        return 1f - r * r * (3f - 2f * r);
    }

    /// <summary>
    /// Whether shot ends <paramref name="ends"/> were fired by the unit <paramref name="unit"/> (BUG-1988): its attacker is that
    /// handle and not a building's (unit and building handles are separate stores whose slots both start at generation 1, so a
    /// tower's handle can equal a unit's).
    /// </summary>
    public static bool IsUnitsShot(ShotEnds ends, EntityHandle unit) => ends.Live && !ends.AttackerIsBuilding && ends.Attacker == unit;

    /// <summary>
    /// How slot <paramref name="slot"/>'s live unit's swing in hand ended (M6-V35, M6-V36), read from the sim
    /// (M6-VH12, BUG-1983: <c>UnitStore.LastSwing</c>, saved, so a loaded match and a replay read what live play did):
    /// <see cref="SwingNote.None"/> outside a swing's cooldown (no slot, a dead one, a windup running, the cooldown over);
    /// otherwise <see cref="NoteFor"/> of the value. The value belongs to the swing in hand: the sim writes it on the tick the
    /// windup ends (released or dropped), it stays until the next swing ends, and a freed or reused slot starts at none, so
    /// the slot's live unit is the one it speaks for. Reads the unit store and the data only; allocation-free.
    /// </summary>
    public SwingNote NoteOf(World world, int slot)
    {
        UnitStore u = world.Units;
        if ((uint)slot >= (uint)u.Capacity || !u.Alive[slot] || u.WindupTicks[slot] != 0 || u.CooldownTicks[slot] <= 0) return SwingNote.None;
        return NoteFor(u.LastSwing[slot], world.Data.Units[u.TypeId[slot]].Attack.ProjectileTypeId >= 0);
    }

    /// <summary>
    /// The drawing a swing that ended as <paramref name="end"/> gets (M6-VH12): given up before its release, at rest
    /// (<see cref="SwingNote.GivenUp"/>); released with nothing by a <paramref name="ranged"/> attacker, eased back with the
    /// stone kept (<see cref="SwingNote.NoShot"/>, BUG-1984); released with its shot or blow, <see cref="SwingNote.Fired"/>.
    /// A melee swing that released nothing (the Ram's blow on a target gone that tick) keeps <see cref="SwingShare"/>'s full
    /// swing as before M6-VH12 (<see cref="SwingNote.None"/>): the log reached its foremost on that tick either way.
    /// </summary>
    public static SwingNote NoteFor(Rts.Sim.Combat.SwingEnd end, bool ranged) => end switch
    {
        Rts.Sim.Combat.SwingEnd.GivenUp => SwingNote.GivenUp,
        Rts.Sim.Combat.SwingEnd.ReleasedNothing => ranged ? SwingNote.NoShot : SwingNote.None,
        Rts.Sim.Combat.SwingEnd.Released => SwingNote.Fired,
        _ => SwingNote.None,
    };

    /// <summary>True when slot <paramref name="slot"/>'s unit is in the cooldown of a swing it gave up before the release (M6-V35; M6-VH12: the sim's <c>LastSwing</c>).</summary>
    public bool SwingGivenUp(World world, int slot) => NoteOf(world, slot) == SwingNote.GivenUp;

    /// <summary>
    /// How long a swing whose windup ran out with no shot takes to ease back to rest from the end of its swing (M6-V36,
    /// BUG-1984), seconds of game time: a look, short enough that the arm is plainly not throwing (the brief's bound is 0.5 s).
    /// </summary>
    public const float NoShotReturnSeconds = 0.4f;

    /// <summary>
    /// The share of its swing slot <paramref name="slot"/>'s machine is drawn at in the cooldown of a windup that fired no shot
    /// (M6-V36, BUG-1984): from 1 on the release tick back to 0 over <see cref="NoShotReturnSeconds"/> (no longer than
    /// <see cref="SwingReturnTicks"/>), easing in and out, then 0. A function of the sim's counters and the frame's place
    /// between ticks; allocation-free.
    /// </summary>
    public static float NoShotShare(World world, int slot, float alpha)
    {
        UnitStore u = world.Units;
        AttackDef attack = world.Data.Units[u.TypeId[slot]].Attack;
        float a = Math.Clamp(float.IsNaN(alpha) ? 1f : alpha, 0f, 1f);
        if (u.WindupTicks[slot] != 0 || u.CooldownTicks[slot] <= 0) return 0f;
        float since = attack.CooldownTicks - attack.WindupTicks - u.CooldownTicks[slot] + a;
        float span = Math.Max(1f, Math.Min(NoShotReturnSeconds * SimConstants.TicksPerSecond, SwingReturnTicks(attack.WindupTicks, attack.CooldownTicks)));
        if (since < 0f || since >= span) return 0f;
        float r = since / span;
        return 1f - r * r * (3f - 2f * r);
    }

    // Turns slot `slot`'s swing to where the sim's swing is (SwingShare; at rest for a swing given up; M6-V36, BUG-1984: eased
    // back from the release for one that fired no shot) and hides its shot while it is out of the bucket; M6-V36: moves its hang
    // and its ropes by the same share. Writes only what changed, so a machine at rest writes nothing.
    private void PoseParts(World world, int slot, int type, float alpha)
    {
        float share = SwingShare(world, slot, alpha, out bool released);
        // Read whatever the share (SwingShare's last frame of a return can round to 0 with its stone still out).
        SwingNote note = NoteOf(world, slot);
        if (note == SwingNote.GivenUp)
        {
            share = 0f;
            released = false;
        }
        else if (note == SwingNote.NoShot)
        {
            share = NoShotShare(world, slot, alpha);
            released = false;
        }
        if (share != _shownSwing[slot])
        {
            UnitModels.Parts parts = _partsOf[type]!;
            if (_swing[slot] is Node3D swing) swing.Transform = parts.SwingPose(share);
            if (_hang[slot] is Node3D hang) hang.Transform = parts.HangPose(share);
            if (_ropes[slot] is Node3D ropes) ropes.Transform = parts.RopesPose(share);
            _shownSwing[slot] = share;
        }
        if (released != _shotHidden[slot])
        {
            _shotHidden[slot] = released;
            if (_shotNode[slot] is Node3D shot) shot.Visible = !released;
        }
    }

    /// <summary>The share of its swing slot <paramref name="slot"/>'s machine is drawn at (M6-V35; 0 at rest, 1 at the stop beam; M6-V36: a hang's too, 1 at the log's foremost), or -1 without a swing or hang or before it was drawn.</summary>
    public float ShownSwing(int slot) => (uint)slot < (uint)_swing.Length && (_swing[slot] != null || _hang[slot] != null) ? _shownSwing[slot] : -1f;

    /// <summary>Slot <paramref name="slot"/>'s hang node (M6-V36: the Ram's log), or null.</summary>
    public Node3D? HangNodeOf(int slot) => (uint)slot < (uint)_hang.Length ? _hang[slot] : null;

    /// <summary>Slot <paramref name="slot"/>'s rope node (M6-V36: the Ram's ropes), or null.</summary>
    public Node3D? RopesNodeOf(int slot) => (uint)slot < (uint)_ropes.Length ? _ropes[slot] : null;

    /// <summary>The angle slot <paramref name="slot"/>'s swing is drawn at, degrees from rest (M6-V35; signed as the file's full turn), or NaN without one.</summary>
    public float ShownSwingDegrees(int slot)
    {
        if ((uint)slot >= (uint)_swing.Length || _swing[slot] == null) return float.NaN;
        return Mathf.RadToDeg(_partsOf[_viewType[slot]]!.SwingRadians) * Math.Max(0f, _shownSwing[slot]);
    }

    /// <summary>Whether the stone lying in slot <paramref name="slot"/>'s bucket is hidden (M6-V35: its shot is out).</summary>
    public bool ShotHidden(int slot) => (uint)slot < (uint)_shotHidden.Length && _shotHidden[slot];

    /// <summary>Slot <paramref name="slot"/>'s swing node (M6-V35: the Catapult's arm), or null.</summary>
    public Node3D? SwingNodeOf(int slot) => (uint)slot < (uint)_swing.Length ? _swing[slot] : null;

    /// <summary>Slot <paramref name="slot"/>'s shot node (M6-V35: the stone lying in the bucket), or null.</summary>
    public Node3D? ShotNodeOf(int slot) => (uint)slot < (uint)_shotNode.Length ? _shotNode[slot] : null;

    /// <summary>Slot <paramref name="slot"/>'s moving parts' meshes (M6-V35; empty without).</summary>
    public MeshInstance3D[] PartMeshesOf(int slot) => (uint)slot < (uint)_partMeshes.Length ? _partMeshes[slot] : Array.Empty<MeshInstance3D>();

    /// <summary>
    /// Where a shot fired by <paramref name="attacker"/> starts as drawn (M6-V35): the stone lying in its bucket with its swing
    /// at the stop beam, in the world, from its model as last drawn (its place, facing, tilt and scale). False when the shooter
    /// is dead or not shown (fog), or its type has no shot part; the shot is then drawn from its usual start. Allocation-free.
    /// </summary>
    public bool ShotStart(World world, EntityHandle attacker, out Vector3 point)
    {
        point = default;
        int slot = attacker.Index;
        if (!world.Units.IsAlive(attacker) || (uint)slot >= (uint)_shown.Length || !_shown[slot] || _shotNode[slot] == null) return false;
        if (_model[slot] is not Node3D model || _partsOf[_viewType[slot]] is not UnitModels.Parts parts) return false;
        point = model.GlobalTransform * parts.ShotInModel(1f);
        return true;
    }

    // ---- M8-V1: the hidden look ----

    /// <summary>The hidden look's ease in ticks (<see cref="HiddenEaseSeconds"/>).</summary>
    public const double HiddenEaseTicks = HiddenEaseSeconds * SimConstants.TicksPerSecond;

    /// <summary>
    /// The hidden look (M8-V1) at clock <paramref name="clock"/> (ticks: the tick number plus the frame's place between ticks)
    /// of a look easing toward hidden (<paramref name="toHidden"/>) or toward normal since clock <paramref name="since"/>
    /// (negative infinity: settled): 0 normal, 1 the full hidden look, a smoothstep over <see cref="HiddenEaseTicks"/>.
    /// A function of the two values and the clock alone; allocation-free.
    /// </summary>
    public static float HiddenLook(bool toHidden, double since, double clock)
    {
        float s = Smooth(HiddenProgress(since, clock));
        return toHidden ? s : 1f - s;
    }

    private static float HiddenProgress(double since, double clock) =>
        double.IsNegativeInfinity(since) ? 1f : (float)Math.Clamp((clock - since) / HiddenEaseTicks, 0.0, 1.0);

    private static float Smooth(float p) => p * p * (3f - 2f * p);

    /// <summary>A capsule's darkening overlay step for hidden look <paramref name="look"/> (0: none; <see cref="HiddenDarkLevels"/>: the full look).</summary>
    public static byte DarkLevel(float look) => (byte)Math.Clamp((int)MathF.Round(look * HiddenDarkLevels), 0, HiddenDarkLevels);

    /// <summary>
    /// Notes every live unit's stealth (M8-V1, <c>World.IsStealthed</c>) on the tick the runner ran (<see cref="Runner"/>'s hook),
    /// so the hidden look starts its ease on the tick the sim changed it, whatever the frame rate or game speed (live and in
    /// playback alike); a test that ticks the sim itself may call it after each tick, else <see cref="Sync"/> notes what it sees.
    /// Allocation-free.
    /// </summary>
    public void NoteHiddenLooks(World world)
    {
        UnitStore u = world.Units;
        int n = Math.Min(u.Capacity, _hiddenGen.Length);
        for (int i = 0; i < n; i++)
            if (u.Alive[i]) NoteHidden(world, i, world.TickNumber);
    }

    // Slot i's stealth as of tick `at`: a unit new to the slot (or settled anew: shown again, a fresh Bind) takes the sim's
    // answer at once; a change starts the ease from where the old one stands, so a flip mid-ease turns back without a jump
    // (the smoothstep is symmetric: s(1 - p) = 1 - s(p)).
    private void NoteHidden(World world, int i, double at)
    {
        bool hidden = world.IsStealthed(i);
        int generation = world.Units.Generation[i];
        if (_hiddenGen[i] != generation)
        {
            _hiddenGen[i] = generation;
            _hiddenTo[i] = hidden;
            _hiddenSince[i] = double.NegativeInfinity;
            return;
        }
        if (hidden == _hiddenTo[i]) return;
        float p = HiddenProgress(_hiddenSince[i], at);
        _hiddenTo[i] = hidden;
        _hiddenSince[i] = at - (1.0 - p) * HiddenEaseTicks;
    }

    // Draws slot i at hidden look `look`: the whole figure see-through (GeometryInstance3D.Transparency: the instance alone goes
    // to the transparent pass, the shared material is untouched) and darker (a model: the team shader's per-instance
    // `hidden_dark`; a capsule: the overlay step Sync picks). Only on a change of look.
    private void DrawHidden(int i, MeshInstance3D view, MeshInstance3D? model, float look)
    {
        _shownHidden[i] = look;
        float clear = look * (1f - HiddenOpacity);
        if (model == null)
        {
            view.Transparency = clear;
            return;
        }
        float dark = look * HiddenDarkness, teamDark = dark * HiddenTeamDarkShare;
        model.Transparency = clear;
        model.SetInstanceShaderParameter(HiddenDarkParam, dark);
        model.SetInstanceShaderParameter(HiddenTeamDarkParam, teamDark);
        foreach (MeshInstance3D part in _partMeshes[i])
        {
            part.Transparency = clear;
            part.SetInstanceShaderParameter(HiddenDarkParam, dark);
            part.SetInstanceShaderParameter(HiddenTeamDarkParam, teamDark);
        }
    }

    /// <summary>
    /// The colour of a capsule's darkening overlay of step <paramref name="level"/> for a body of colour <paramref name="body"/>
    /// (M6-VH12, BUG-2013): the body's colour darkened, not black, at an alpha of <see cref="HiddenDarkness"/> times the
    /// step's share. At the full look (alpha <see cref="HiddenDarkness"/>) the blend <c>body (1 - a) + overlay a</c> is the
    /// body times <c>1 - HiddenDarkness * HiddenTeamDarkShare</c>, as a model's team colour is darkened; so the overlay's colour
    /// is the body's times <c>1 - HiddenTeamDarkShare</c>, in linear light (the blend's space), written back as sRGB.
    /// </summary>
    public static Color DarkOverlayColour(Color body, int level)
    {
        Color lin = body.SrgbToLinear();
        float keep = 1f - HiddenTeamDarkShare;
        Color c = new Color(lin.R * keep, lin.G * keep, lin.B * keep).LinearToSrgb();
        c.A = HiddenDarkness * Math.Clamp(level, 0, HiddenDarkLevels) / HiddenDarkLevels;
        return c;
    }

    // The overlay colour index of a capsule of `type` owned by `owner`: the owner's own with per-player colours, else the
    // type's faction's (as the capsule's body material).
    private int DarkColourOf(int owner, int type)
    {
        int players = _playerMats.Length;
        return (uint)owner < (uint)players ? owner : players + _factionColour[type];
    }

    /// <summary>The hidden look slot <paramref name="slot"/> was last drawn with (M8-V1: 0 normal, 1 the full look), or -1 before it was drawn.</summary>
    public float ShownHiddenLook(int slot) => (uint)slot < (uint)_shownHidden.Length ? _shownHidden[slot] : -1f;

    /// <summary>The capsule darkening step slot <paramref name="slot"/> shows (M8-V1; 0 for none and for a model).</summary>
    public int ShownDarkLevel(int slot) => (uint)slot < (uint)_shownDark.Length ? _shownDark[slot] : 0;

    /// <summary>
    /// The overlay material of darkening step <paramref name="level"/> (1 to <see cref="HiddenDarkLevels"/>) a capsule in slot
    /// <paramref name="slot"/> takes for its live unit's colour (M6-VH12: one shared set a colour), or null.
    /// </summary>
    public StandardMaterial3D? DarkMaterial(World world, int slot, int level)
    {
        if ((uint)slot >= (uint)world.Units.Capacity || level <= 0 || level > HiddenDarkLevels || _darkMats.Length == 0) return null;
        int c = DarkColourOf(world.Units.Owner[slot], world.Units.TypeId[slot]);
        return (uint)c < (uint)_darkMats.Length ? _darkMats[c][level] : null;
    }

    /// <summary>True when <paramref name="material"/> is one of the capsules' darkening overlays (any colour, any step; M8-V1, M6-VH12).</summary>
    public bool IsDarkMaterial(Material? material)
    {
        if (material == null) return false;
        foreach (StandardMaterial3D[] set in _darkMats)
            for (int k = 1; k < set.Length; k++) if (set[k] == material) return true;
        return false;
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
