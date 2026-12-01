using System;
using Godot;
using Rts.Sim;
using Rts.Sim.Combat;
using Rts.Sim.Data;
using Rts.Sim.Entities;
using Rts.Sim.Map;
using Rts.Sim.ViewApi;

namespace Rts.Game;

/// <summary>The first combat views (M4-V1): hp bars over hurt units, and corpse and rubble markers where things died.</summary>
/// <remarks>
/// <para><b>Hp bars.</b> Each frame the live units below their maximum <c>World.MaxHp</c> (the type's <c>hp</c> plus the
/// owner's hp techs, M4-V7, BUG-0450, copied per slot by <see cref="UnitViews.FillMaxHp"/>;
/// <see cref="UnitHpBars.Collect(ReadOnlySpan{bool}, ReadOnlySpan{int}, ReadOnlySpan{int}, Span{int})"/>) get a
/// bar over the body at their interpolated position: a dark back and a fill of <c>Hp / max</c>, green through yellow to
/// red (<see cref="UnitHpBars.Color"/>). Two <see cref="MultiMesh"/>es (back, fill) hold one instance per bar, written
/// densely, so a dead or healed unit simply isn't listed the next frame. Above <see cref="BarFullZoom"/> the bars grow
/// with the zoom, as the cargo cube does (M3-V1), so they keep their screen size. M7-V1: a bar sits over the drawn body (its
/// type's data <c>scale</c> times the capsule) and its length follows the scale, never below <see cref="BarMinScale"/>
/// (<see cref="BarScaleFor"/>, per type at <see cref="Bind"/>); its thickness doesn't, so the cast bar and status markers
/// stacked above it keep their spacing.</para>
/// <para><b>Markers.</b> Every <see cref="DeathEvent"/> but an expiry (read between ticks: from <see cref="SimRunner.Ticked"/>, so a
/// frame of several ticks misses none, and from the frame loop for scenes that tick the sim themselves) adds a marker to a
/// <see cref="DeathMarkers"/> ring: a disc of the unit's drawn radius (M7-V3c: <see cref="UnitViews.DrawnRadius(UnitDef)"/>, its collision radius) in its owner's colour (<see cref="CorpseShade"/>) on a wider,
/// darker rim disc (<see cref="CorpseRimShade"/>, <see cref="CorpseRimScale"/>; M4-V2, BUG-0160: at 35 % both teams read
/// black) for <see cref="DeathMarkers.UnitLifetimeTicks"/>,
/// or a low grey box over a building's footprint for <see cref="DeathMarkers.BuildingLifetimeTicks"/>, both in game time
/// (sim ticks), at the death position on the terrain (a corpse at the highest ground under its rim,
/// <see cref="TerrainHeight.MaxUnder"/>, so it reads whole on a ramp: BUG-0190). The markers are two more <see cref="MultiMesh"/>es with one instance per
/// pool slot; an unused instance has a zero transform. A marker's transform is written only when it is added or removed,
/// so a steady frame writes nothing for them. The pool is fixed (<see cref="DeathMarkers.DefaultCapacity"/>): a death storm
/// replaces the oldest markers. A summoned unit whose lifetime ran out (<see cref="DeathEvent.Expired"/>, M4-V7) vanishes:
/// it leaves no corpse (<see cref="DeathMarkers.Collect"/> skips it).</para>
/// <para><b>Wrecks</b> (M6-V35): with <see cref="Units"/> drawing models, a dead machine (a rigid model type, <see cref="UnitModels.IsRigid"/>)
/// leaves its own body mesh (no arm; M6-V36: the Ram's log and ropes at rest: <see cref="UnitModels.BodyMesh"/>) instead of the disc, for the corpse's time: in its owner's
/// colour darkened by <see cref="CorpseShade"/> (<c>wreck.gdshader</c>), facing as it did when it died, lying on the ground
/// there (<see cref="UnitViews.RulePlane"/>, as the live machine stands) and tipped <see cref="WreckTipDegrees"/> onto one side
/// (about its contact rectangle's left edge, so nothing goes under the ground). One <see cref="MultiMesh"/> per machine type
/// of <see cref="WreckCapacity"/> instances; a death past that pool leaves the disc. Under the fog as a corpse is (the same
/// held-back rule, and the shader's fog by the cell under it). With placeholder capsules a machine leaves the disc.</para>
/// <para><b>Fog</b> (M4-V4): with <see cref="Fog"/> set (before <see cref="Bind"/>), a unit the local player doesn't see gets no
/// bar, and the corpse and rubble materials are the fog's: a marker on unexplored ground is not drawn, one on explored
/// ground is darkened (the GPU reads the cell under each instance). M6-VH3 (BUG-0281 item 2): a marker added while its
/// position is not visible to the local player (a death the player didn't see) is held back (<see cref="MarkerPending"/>)
/// and drawn the first fog refresh its position is visible, so explored fog shows only markers the player has seen.
/// M8-V1 (BUG-2010): a unit the fog's hide rule hid at the unit views' last look (<see cref="UnitViews.HidAtLastLook"/>: an
/// undetected Stealthed enemy, or one a vision-blocking zone hides) that dies where the player sees leaves no marker at all
/// (no corpse, no wreck; counted in <see cref="UnseenDeaths"/>): the player never saw it. A unit that was drawn keeps its marker.</para>
/// Views hold no gameplay state: a bar is redrawn from the store each frame, a marker is a position and a timer.
/// Everything is made in <see cref="Bind"/>, so a steady frame allocates nothing.
/// </remarks>
public partial class CombatViews : Node3D
{
    /// <summary>Bar length, thickness and gap above the body top at zoom up to <see cref="BarFullZoom"/>, in meters.</summary>
    public const float BarLength = 1.2f, BarThickness = 0.16f, BarGap = 0.35f;

    /// <summary>The smallest share of <see cref="BarLength"/> a bar is drawn at however small its unit's data scale (M7-V1: a 0.5 unit's bar stays readable).</summary>
    public const float BarMinScale = 0.75f;

    /// <summary>Zoom (camera height, m) up to which bars keep their size; above it they grow in proportion (the cargo rule).</summary>
    public const float BarFullZoom = UnitViews.CargoFullZoom;

    /// <summary>Corpse disc height and rubble box height, in meters; rubble covers this share of the footprint.</summary>
    public const float CorpseHeight = 0.08f, RubbleHeight = 0.6f, RubbleShare = 0.95f;

    // Placeholder looks until the M6 art pass (M2-1 rule).
    private static readonly Color BarBackColor = new(0.08f, 0.08f, 0.08f);
    private static readonly Color RubbleColor = new(0.42f, 0.40f, 0.37f);
    /// <summary>A corpse's fill is its owner's colour at this share (M4-V2: 0.35 read black for both teams, BUG-0160).</summary>
    public const float CorpseShade = 0.85f;

    /// <summary>A corpse's rim is its owner's colour darkened to this share, so the disc's edge reads on any ground.</summary>
    public const float CorpseRimShade = 0.3f;

    /// <summary>The rim disc's radius over the corpse's, and its height (under the fill's <see cref="CorpseHeight"/>, so only the ring outside shows).</summary>
    public const float CorpseRimScale = 1.2f, CorpseRimHeight = 0.06f;

    /// <summary>How far a machine's wreck is tipped onto one side (M6-V35), degrees: a broken machine, read at 20-60 m.</summary>
    public const float WreckTipDegrees = 17f;

    /// <summary>Wrecks drawn at once per machine type (M6-V35); a death past them leaves the corpse disc.</summary>
    public const int WreckCapacity = 64;

    /// <summary>The unit views whose models a wreck is drawn from (M6-V35); set before <see cref="Bind"/>. Null, or views drawing capsules, leaves every unit a disc.</summary>
    public UnitViews? Units { get; set; }

    /// <summary>The runner whose sim is shown each frame; null shows nothing (tests call <see cref="Sync"/> directly).</summary>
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

    /// <summary>The camera whose zoom sizes the bars; null keeps the base size.</summary>
    public RtsCamera? Camera { get; set; }

    /// <summary>The fog (M4-V4): its hide rule drops hidden units' bars, and its materials draw the markers; set before <see cref="Bind"/>. Null draws everything.</summary>
    public FogOfWar? Fog { get; set; }

    /// <summary>Per unit type, the height the bars sit over (M6-VH8: <see cref="UnitViews.OverlayLines"/>, set before <see cref="Bind"/>); null uses each type's capsule top (<see cref="UnitViews.DrawnHeight"/>).</summary>
    public float[]? OverlayLines { get; set; }

    /// <summary>The height above the ground the bars of type <paramref name="type"/> sit over since <see cref="Bind"/> (the bar's centre is <see cref="BarGap"/> times the zoom factor above it).</summary>
    public float BarLineOf(int type) => _bodyTop[type];

    /// <summary>The per-slot maximum hp the bars read (BUG-0490: <c>Match</c> sets <see cref="UnitViews.MaxHp"/> before <see cref="Bind"/>, so one fill a frame serves both); null (or shorter than the unit store) at <see cref="Bind"/> makes an own one.</summary>
    public SlotMaxHp? MaxHp { get; set; }

    private SimRunner? _runner;
    private MultiMesh _back = null!, _fill = null!, _corpses = null!, _rims = null!, _rubble = null!;
    private GameData _data = null!;
    private Color[] _corpseColors = Array.Empty<Color>(), _rimColors = Array.Empty<Color>();
    private float[] _bodyTop = Array.Empty<float>();
    // Per type, its bar length's share of BarLength (M7-V1).
    private float[] _barTypeScale = Array.Empty<float>();
    private float[] _shownLength = Array.Empty<float>();
    private int[] _hurt = Array.Empty<int>();
    private float[] _shownFill = Array.Empty<float>();
    private Color[] _shownColor = Array.Empty<Color>();
    // The transform written for each marker instance (the dummy renderer of headless runs keeps no instance data to read back).
    private Transform3D[] _markerTransform = Array.Empty<Transform3D>();
    private int[] _added = Array.Empty<int>(), _removed = Array.Empty<int>();
    // What each marker instance shows: 0 nothing, 1 a corpse, 2 rubble.
    private byte[] _markerShown = Array.Empty<byte>();
    // Markers added out of the local player's sight, drawn once their position is seen (BUG-0281 item 2).
    private bool[] _pending = Array.Empty<bool>();
    private int _pendingCount, _pendingCheckedTick = int.MinValue;
    // M6-V35: per unit type its wrecks' multimesh (null: not a machine) and which of its instances are in use; per marker slot
    // the unit's facing at its death, and the wreck instance it shows (-1: none); per player its wreck colour (linear).
    private MultiMesh?[] _wrecks = Array.Empty<MultiMesh?>();
    private bool[][] _wreckUsed = Array.Empty<bool[]>();
    private int[] _wreckCount = Array.Empty<int>();
    private float[] _deathFacing = Array.Empty<float>();
    private int[] _wreckIndex = Array.Empty<int>();
    private int[] _wreckType = Array.Empty<int>();
    private Color[] _wreckShownColor = Array.Empty<Color>();
    private Color[] _wreckColors = Array.Empty<Color>();
    private float _barScale = 1f;
    // BUG-2010: the deaths that leave a marker when some of a tick's don't (grown on demand, so a steady tick allocates nothing).
    private DeathEvent[] _kept = Array.Empty<DeathEvent>();

    /// <summary>Unit deaths that left no marker because the player never saw the unit (BUG-2010: hidden by the fog's hide rule at the views' last look, died where the player sees).</summary>
    public long UnseenDeaths { get; private set; }

    /// <summary>The marker pool (positions, kinds, expiry ticks).</summary>
    public DeathMarkers Markers { get; private set; } = null!;

    /// <summary>Bars drawn this frame.</summary>
    public int ShownBars { get; private set; }

    /// <summary>The unit slot under bar <paramref name="k"/> (k below <see cref="ShownBars"/>).</summary>
    public int BarSlot(int k) => _hurt[k];

    /// <summary>The fill of bar <paramref name="k"/> as drawn.</summary>
    public float BarFill(int k) => _shownFill[k];

    /// <summary>The colour of bar <paramref name="k"/> as drawn (the value written to its instance).</summary>
    public Color BarColor(int k) => _shownColor[k];

    /// <summary>The length bar <paramref name="k"/> is drawn at, in meters (zoom and its unit's scale, M7-V1).</summary>
    public float BarLengthOf(int k) => _shownLength[k];

    /// <summary>A bar's share of <see cref="BarLength"/> for a unit of data scale <paramref name="scale"/>: the scale, at least <see cref="BarMinScale"/>.</summary>
    public static float BarScaleFor(float scale) => Math.Max(scale, BarMinScale);

    /// <summary>The bar length drawn at the current zoom for a scale-1 unit, in meters.</summary>
    public float BarLengthNow => BarLength * _barScale;

    /// <summary>What marker instance <paramref name="slot"/> shows: 0 nothing, 1 a corpse, 2 rubble, 3 a machine's wreck (M6-V35).</summary>
    public int MarkerShown(int slot) => _markerShown[slot];

    /// <summary>The wreck instance marker <paramref name="slot"/> shows in its type's <see cref="WreckMesh"/> (M6-V35), or -1.</summary>
    public int WreckIndex(int slot) => (uint)slot < (uint)_wreckIndex.Length ? _wreckIndex[slot] : -1;

    /// <summary>The colour written to the wreck instance of marker <paramref name="slot"/> (M6-V35; headless runs keep no instance data to read back).</summary>
    public Color WreckShownColor(int slot) => (uint)slot < (uint)_wreckShownColor.Length ? _wreckShownColor[slot] : default;

    /// <summary>Wrecks of unit type <paramref name="type"/> drawn now (M6-V35), at most <see cref="WreckCapacity"/>.</summary>
    public int WrecksShownOf(int type) => (uint)type < (uint)_wreckCount.Length ? _wreckCount[type] : 0;

    /// <summary>Unit type <paramref name="type"/>'s wrecks' multimesh (M6-V35), or null when it leaves a disc.</summary>
    public MultiMesh? WreckMesh(int type) => (uint)type < (uint)_wrecks.Length ? _wrecks[type] : null;

    /// <summary>Wrecks drawn now, every type (M6-V35).</summary>
    public int WrecksShown
    {
        get
        {
            int n = 0;
            foreach (int c in _wreckCount) n += c;
            return n;
        }
    }

    /// <summary>The colour (linear) a wreck of player <paramref name="player"/> takes on its team texels (M6-V35: the player colour; the shader darkens it).</summary>
    public Color WreckColor(int player) => (uint)player < (uint)_wreckColors.Length ? _wreckColors[player] : Colors.Black;

    /// <summary>Whether marker <paramref name="slot"/> is held back: added where the local player doesn't see, not drawn until it does.</summary>
    public bool MarkerPending(int slot) => _pending[slot];

    /// <summary>Markers held back (<see cref="MarkerPending"/>).</summary>
    public int PendingMarkers => _pendingCount;

    /// <summary>The transform written to marker instance <paramref name="slot"/> (a zero basis while unused).</summary>
    public Transform3D MarkerTransform(int slot) => _markerTransform[slot];

    /// <summary>Marker instances whose transform was written so far (added or removed; nothing in a steady frame).</summary>
    public long MarkerWrites { get; private set; }

    /// <summary>The corpse multimesh (one instance per pool slot).</summary>
    public MultiMesh CorpseMesh => _corpses;

    /// <summary>The corpse rim multimesh (one instance per pool slot, drawn with each corpse).</summary>
    public MultiMesh CorpseRimMesh => _rims;

    /// <summary>The fill colour of player <paramref name="player"/>'s corpses (black for an unknown player).</summary>
    public Color CorpseColor(int player) => (uint)player < (uint)_corpseColors.Length ? _corpseColors[player] : Colors.Black;

    /// <summary>The rim colour of player <paramref name="player"/>'s corpses.</summary>
    public Color CorpseRimColor(int player) => (uint)player < (uint)_rimColors.Length ? _rimColors[player] : Colors.Black;

    /// <summary>The rubble multimesh (one instance per pool slot).</summary>
    public MultiMesh RubbleMesh => _rubble;

    /// <summary>Creates the meshes, materials and pools; call once before the first <see cref="Sync"/>.</summary>
    /// <param name="playerRgb">Per player, its colour (0xRRGGBB), darkened for its corpses.</param>
    public void Bind(GameData data, int unitCapacity, uint[] playerRgb, int markerCapacity = DeathMarkers.DefaultCapacity)
    {
        _data = data;
        _bodyTop = new float[data.Units.Length];
        _barTypeScale = new float[data.Units.Length];
        for (int t = 0; t < _bodyTop.Length; t++)
        {
            // M7-V1: over the drawn body; M6-VH8: a model type's figure as drawn (UnitViews.OverlayLines) when the match gives it.
            _bodyTop[t] = OverlayLines is float[] lines && t < lines.Length ? lines[t] : UnitViews.DrawnHeight(data.Units[t]);
            _barTypeScale[t] = BarScaleFor(data.Units[t].Scale);
        }
        _corpseColors = new Color[playerRgb.Length];
        _rimColors = new Color[playerRgb.Length];
        for (int p = 0; p < playerRgb.Length; p++)
        {
            Color c = UnitViews.ColorFromRgb(playerRgb[p]);
            _corpseColors[p] = new Color(c.R * CorpseShade, c.G * CorpseShade, c.B * CorpseShade);
            _rimColors[p] = new Color(c.R * CorpseRimShade, c.G * CorpseRimShade, c.B * CorpseRimShade);
        }
        _hurt = new int[unitCapacity];
        // A shared array from Match is kept; one too short for this unit store (an earlier Bind's own) is replaced (BUG-0521 item 3).
        if (MaxHp == null || MaxHp.Capacity < unitCapacity) MaxHp = new SlotMaxHp(unitCapacity);
        _shownFill = new float[unitCapacity];
        _shownLength = new float[unitCapacity];
        _shownColor = new Color[unitCapacity];
        _back = Multi("HpBack", new BoxMesh { Size = Vector3.One, Material = Flat(BarBackColor, vertexColor: false) }, unitCapacity, colors: false);
        _fill = Multi("HpFill", new BoxMesh { Size = Vector3.One, Material = Flat(Colors.White, vertexColor: true) }, unitCapacity, colors: true);
        _back.VisibleInstanceCount = 0;
        _fill.VisibleInstanceCount = 0;

        Markers = new DeathMarkers(markerCapacity);
        _added = new int[Math.Max(unitCapacity, markerCapacity)];
        _removed = new int[markerCapacity];
        _markerShown = new byte[markerCapacity];
        _pending = new bool[markerCapacity];
        _pendingCount = 0;
        _markerTransform = new Transform3D[markerCapacity];
        Material corpseMat = Fog != null ? Fog.MarkerMaterial()
            : new StandardMaterial3D { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, AlbedoColor = Colors.White, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        var disc = new CylinderMesh { TopRadius = 1f, BottomRadius = 1f, Height = 1f, RadialSegments = 16, Rings = 1, Material = corpseMat };
        _rims = Multi("CorpseRims", disc, markerCapacity, colors: true);
        _corpses = Multi("Corpses", disc, markerCapacity, colors: true);
        Material rubbleMat = Fog != null ? Fog.PropMaterial(RubbleColor, 1f) : new StandardMaterial3D { AlbedoColor = RubbleColor, Roughness = 1f };
        _rubble = Multi("Rubble", new BoxMesh { Size = Vector3.One, Material = rubbleMat }, markerCapacity, colors: false);
        var hidden = new Transform3D(new Basis(Vector3.Zero, Vector3.Zero, Vector3.Zero), Vector3.Zero);
        for (int i = 0; i < markerCapacity; i++)
        {
            _corpses.SetInstanceTransform(i, hidden);
            _rims.SetInstanceTransform(i, hidden);
            _rubble.SetInstanceTransform(i, hidden);
        }
        BindWrecks(data, playerRgb, markerCapacity, hidden);
    }

    // M6-V35: a wreck multimesh per machine type the unit views draw as a model, its instances hidden until used.
    private void BindWrecks(GameData data, uint[] playerRgb, int markerCapacity, Transform3D hidden)
    {
        _wrecks = new MultiMesh?[data.Units.Length];
        _wreckUsed = new bool[data.Units.Length][];
        Array.Fill(_wreckUsed, Array.Empty<bool>());
        _wreckCount = new int[data.Units.Length];
        _deathFacing = new float[markerCapacity];
        _wreckIndex = new int[markerCapacity];
        Array.Fill(_wreckIndex, -1);
        _wreckType = new int[markerCapacity];
        _wreckShownColor = new Color[markerCapacity];
        _wreckColors = new Color[playerRgb.Length];
        for (int p = 0; p < playerRgb.Length; p++) _wreckColors[p] = UnitViews.ColorFromRgb(playerRgb[p]).SrgbToLinear();
        if (Units?.Models is not UnitModels models) return;
        for (int t = 0; t < data.Units.Length; t++)
        {
            if (models.BodyMesh(t) is not Mesh body || models.TeamMaterial(t, 0) is not ShaderMaterial team) continue;
            ShaderMaterial mat = Fog != null ? Fog.WreckMaterial() : new ShaderMaterial { Shader = FogOfWar.WreckShader };
            mat.SetShaderParameter("albedo_texture", team.GetShaderParameter("albedo_texture"));
            Vector2I grid = models.AtlasOf(t)?.Grid ?? Vector2I.One;
            mat.SetShaderParameter("atlas_grid", new Vector2(grid.X, grid.Y));
            mat.SetShaderParameter("brightness", CorpseShade);
            var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = body, InstanceCount = WreckCapacity };
            for (int i = 0; i < WreckCapacity; i++) mm.SetInstanceTransform(i, hidden);
            mm.VisibleInstanceCount = 0;
            AddChild(new MultiMeshInstance3D { Name = $"Wrecks{t}", Multimesh = mm, MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.On });
            _wrecks[t] = mm;
            _wreckUsed[t] = new bool[WreckCapacity];
        }
    }

    // A dead unit's facing as its slot last held it (the store keeps it when the slot is freed); 0 for a building, or a slot
    // already taken again.
    private static float FacingAtDeath(World world, in DeathEvent death)
    {
        int i = death.Victim.Index;
        UnitStore u = world.Units;
        return !death.IsBuilding && (uint)i < (uint)u.Capacity && !u.Alive[i] ? u.Facing[i] : 0f;
    }

    public override void _ExitTree() => Runner = null;

    public override void _Process(double delta)
    {
        if (_runner?.Simulation is Simulation sim) Sync(sim.World, (float)_runner.Alpha);
    }

    // Each tick the runner runs: take its deaths while they are still in World.Deaths.
    private void OnTicked(Simulation sim) => CollectDeaths(sim.World);

    /// <summary>Adds the markers for the deaths of the last tick run (once per tick; a later call for the same tick adds nothing).</summary>
    public void CollectDeaths(World world)
    {
        if (Markers == null || Markers.LastCollectedTick == world.TickNumber) return;
        ReadOnlySpan<DeathEvent> deaths = KeptDeaths(world);
        int n = Markers.Collect(deaths, world.TickNumber, _added);
        // M6-V35: each new marker's facing (a wreck faces as its machine did), in the order Collect added them.
        for (int d = 0, k = 0; d < deaths.Length && k < n && k < _added.Length; d++)
        {
            if (deaths[d].Expired) continue;
            _deathFacing[_added[k++]] = FacingAtDeath(world, deaths[d]);
        }
        if (n <= _added.Length)
        {
            for (int i = 0; i < n; i++) ShowMarker(world, _added[i]);
            return;
        }
        // More deaths in one tick than the slot list holds (the ring wrapped): redraw every marker in use.
        DeathMarkers m = Markers;
        for (int slot = 0; slot < m.Capacity; slot++)
            if (m.Active[slot]) ShowMarker(world, slot);
    }

    // BUG-2010: the last tick's deaths less those of units the player never saw die: a unit the fog's hide rule hid at the
    // views' last look (an undetected Stealthed enemy, one a vision-blocking zone hides) that died where the player sees.
    // Nothing of it was drawn, so its death leaves no corpse or wreck. A death in the fog is kept (M4-V4's hold-back draws
    // it once the point is seen), and so is every unit that was drawn (a detected or Revealed enemy, an own hidden unit).
    private ReadOnlySpan<DeathEvent> KeptDeaths(World world)
    {
        ReadOnlySpan<DeathEvent> deaths = world.Deaths;
        if (Units == null || deaths.Length == 0) return deaths;
        FogView? fog = Fog?.Refreshed(world);
        int first = -1;
        for (int d = 0; d < deaths.Length && first < 0; d++)
            if (Unseen(world, fog, deaths[d])) first = d;
        if (first < 0) return deaths;
        if (_kept.Length < deaths.Length) _kept = new DeathEvent[Math.Max(deaths.Length, _kept.Length * 2)];
        int k = 0;
        for (int d = 0; d < deaths.Length; d++)
        {
            if (d >= first && Unseen(world, fog, deaths[d]))
            {
                UnseenDeaths++;
                continue;
            }
            _kept[k++] = deaths[d];
        }
        return new ReadOnlySpan<DeathEvent>(_kept, 0, k);
    }

    private bool Unseen(World world, FogView? fog, in DeathEvent death) =>
        !death.IsBuilding && !death.Expired && Units!.HidAtLastLook(death.Victim) && (fog == null || fog.ShowsPoint(world.Fog, death.Position));

    /// <summary>Adds markers for <paramref name="deaths"/> as if seen at tick <paramref name="tick"/> (test hook for death storms the sim can't stage in one tick); an expiry adds none.</summary>
    public void AddDeaths(World world, ReadOnlySpan<DeathEvent> deaths, long tick)
    {
        for (int i = 0; i < deaths.Length; i++)
        {
            if (deaths[i].Expired) continue;
            int slot = Markers.Add(deaths[i], tick);
            _deathFacing[slot] = FacingAtDeath(world, deaths[i]);
            ShowMarker(world, slot);
        }
    }

    /// <summary>One frame: deaths of the last tick, expired markers, and every hurt unit's bar. No allocation.</summary>
    public void Sync(World world, float alpha)
    {
        if (Markers == null) return;
        CollectDeaths(world);
        int gone = Markers.Expire(world.TickNumber, _removed);
        for (int k = 0; k < gone && k < _removed.Length; k++) HideMarker(_removed[k]);
        if (_pendingCount > 0) RevealPending(world);
        if (Camera != null) _barScale = Math.Max(1f, Camera.Zoom / BarFullZoom);
        SyncBars(world, alpha);
    }

    private void SyncBars(World world, float alpha)
    {
        UnitStore u = world.Units;
        FogView? fog = Fog?.Refreshed(world);
        // The hurt units the screen shows: through the fog's shown list, so a hidden unit gets no bar.
        int[] maxHp = MaxHp!.Refreshed(world);
        int n = UnitHpBars.Collect(fog != null ? fog.UnitShown : u.Alive, u.Hp, maxHp, _hurt);
        float thick = BarThickness * _barScale;
        for (int k = 0; k < n; k++)
        {
            int i = _hurt[k];
            int type = u.TypeId[i];
            UnitHpBars.Shows(u.Hp[i], maxHp[i], out float fill);
            _shownFill[k] = fill;
            float len = BarLength * _barScale * _barTypeScale[type];
            _shownLength[k] = len;
            Vector3 top = UnitViews.GroundPoint(world, i, alpha) + new Vector3(0f, _bodyTop[type] + BarGap * _barScale, 0f);
            _back.SetInstanceTransform(k, new Transform3D(Basis.FromScale(new Vector3(len, thick * 0.8f, thick * 0.8f)), top));
            float filled = Math.Max(len * fill, 1e-3f);
            _fill.SetInstanceTransform(k, new Transform3D(Basis.FromScale(new Vector3(filled, thick, thick)), top + new Vector3(-len / 2f + filled / 2f, 0f, 0f)));
            System.Numerics.Vector3 c = UnitHpBars.Color(fill);
            _shownColor[k] = new Color(c.X, c.Y, c.Z);
            _fill.SetInstanceColor(k, _shownColor[k]);
        }
        if (n != ShownBars)
        {
            _back.VisibleInstanceCount = n;
            _fill.VisibleInstanceCount = n;
            ShownBars = n;
        }
    }

    private void ShowMarker(World world, int slot)
    {
        if (_markerShown[slot] != 0 || _pending[slot]) HideMarker(slot); // the ring replaced the oldest marker
        if (Fog?.Refreshed(world) is FogView fog && !fog.ShowsPoint(world.Fog, Markers.Position[slot]))
        {
            _pending[slot] = true;
            _pendingCount++;
            return;
        }
        Place(world, slot);
    }

    // Draws the held-back markers whose position the fog now shows; runs once per fog refresh while any is held.
    private void RevealPending(World world)
    {
        if (Fog?.Refreshed(world) is not FogView fog)
        {
            for (int slot = 0; slot < _pending.Length && _pendingCount > 0; slot++)
                if (_pending[slot]) Reveal(world, slot);
            return;
        }
        if (fog.RefreshedTick == _pendingCheckedTick) return;
        _pendingCheckedTick = fog.RefreshedTick;
        for (int slot = 0; slot < _pending.Length && _pendingCount > 0; slot++)
            if (_pending[slot] && fog.ShowsPoint(world.Fog, Markers.Position[slot])) Reveal(world, slot);
    }

    private void Reveal(World world, int slot)
    {
        _pending[slot] = false;
        _pendingCount--;
        Place(world, slot);
    }

    // Writes marker `slot`'s instance (a corpse or rubble) at its position on the terrain.
    private void Place(World world, int slot)
    {
        bool building = Markers.IsBuilding[slot];
        System.Numerics.Vector2 p = Markers.Position[slot];
        float y = TerrainHeight.At(world.Heightmap, p.X, p.Y);
        int type = Markers.Type[slot];
        if (building)
        {
            BuildingDef def = _data.Buildings[Math.Clamp(type, 0, _data.Buildings.Length - 1)];
            var size = new Vector3(def.FootprintWidth * MapConstants.CellSize * RubbleShare, RubbleHeight, def.FootprintHeight * MapConstants.CellSize * RubbleShare);
            _markerTransform[slot] = new Transform3D(Basis.FromScale(size), new Vector3(p.X, y + RubbleHeight / 2f, p.Y));
            _rubble.SetInstanceTransform(slot, _markerTransform[slot]);
            _markerShown[slot] = 2;
        }
        else if (PlaceWreck(world, slot, type, p))
            _markerShown[slot] = 3;
        else
        {
            float r = UnitViews.DrawnRadius(_data.Units[Math.Clamp(type, 0, _data.Units.Length - 1)]); // M7-V3c: the drawn body's, the collision radius
            // At the highest ground under the rim, so a disc on a ramp is not half buried (BUG-0190 item 1).
            y = TerrainHeight.MaxUnder(world.Heightmap, p.X, p.Y, r * CorpseRimScale);
            _markerTransform[slot] = new Transform3D(Basis.FromScale(new Vector3(r, CorpseHeight, r)), new Vector3(p.X, y + CorpseHeight / 2f, p.Y));
            _corpses.SetInstanceTransform(slot, _markerTransform[slot]);
            float rr = r * CorpseRimScale;
            _rims.SetInstanceTransform(slot, new Transform3D(Basis.FromScale(new Vector3(rr, CorpseRimHeight, rr)), new Vector3(p.X, y + CorpseRimHeight / 2f, p.Y)));
            int owner = Markers.Owner[slot];
            _corpses.SetInstanceColor(slot, CorpseColor(owner));
            _rims.SetInstanceColor(slot, CorpseRimColor(owner));
            _markerShown[slot] = 1;
        }
        MarkerWrites++;
    }

    private void HideMarker(int slot)
    {
        if (_pending[slot])
        {
            _pending[slot] = false;
            _pendingCount--;
        }
        var hidden = new Transform3D(new Basis(Vector3.Zero, Vector3.Zero, Vector3.Zero), Vector3.Zero);
        if (_markerShown[slot] == 1)
        {
            _corpses.SetInstanceTransform(slot, hidden);
            _rims.SetInstanceTransform(slot, hidden);
        }
        else if (_markerShown[slot] == 2) _rubble.SetInstanceTransform(slot, hidden);
        else if (_markerShown[slot] == 3) FreeWreck(slot, hidden);
        _markerShown[slot] = 0;
        _markerTransform[slot] = hidden;
        MarkerWrites++;
    }

    // M6-V35: marker `slot` of a machine type as its wreck, in a free instance of the type's pool; false (the disc) for any
    // other type or a full pool.
    private bool PlaceWreck(World world, int slot, int type, System.Numerics.Vector2 p)
    {
        if ((uint)type >= (uint)_wrecks.Length || _wrecks[type] is not MultiMesh mm || Units?.Models is not UnitModels models) return false;
        bool[] used = _wreckUsed[type];
        int k = Array.IndexOf(used, false);
        if (k < 0) return false;
        used[k] = true;
        _wreckIndex[slot] = k;
        _wreckType[slot] = type;
        _wreckCount[type]++;
        _markerTransform[slot] = WreckTransform(world.Heightmap, Units, type, _data.Units[type].Scale, models.BodyToRoot(type), p, _deathFacing[slot]);
        mm.SetInstanceTransform(k, _markerTransform[slot]);
        Color c = WreckColor(Markers.Owner[slot]);
        _wreckShownColor[slot] = new Color(c.R, c.G, c.B, 1f);
        mm.SetInstanceCustomData(k, _wreckShownColor[slot]);
        if (mm.VisibleInstanceCount != WreckCapacity) mm.VisibleInstanceCount = WreckCapacity;
        return true;
    }

    private void FreeWreck(int slot, Transform3D hidden)
    {
        int k = _wreckIndex[slot];
        int type = _wreckType[slot]; // the marker's own type may already be the next death's (the ring replaced it)
        _wreckIndex[slot] = -1;
        if (k < 0 || (uint)type >= (uint)_wrecks.Length || _wrecks[type] is not MultiMesh mm) return;
        mm.SetInstanceTransform(k, hidden);
        _wreckUsed[type][k] = false;
        if (--_wreckCount[type] == 0) mm.VisibleInstanceCount = 0;
    }

    /// <summary>
    /// Where a wreck of machine type <paramref name="type"/> (data scale <paramref name="scale"/>, its body mesh at
    /// <paramref name="bodyToRoot"/> in its model) is drawn (M6-V35): at sim point <paramref name="p"/>, turned to
    /// <paramref name="facing"/>, on the plane a live machine there would stand on (<see cref="UnitViews.RulePlane"/>), tipped
    /// <see cref="WreckTipDegrees"/> about the left edge of its contact rectangle (<see cref="UnitViews.TiltFootprint"/>) so its
    /// right side rises. A pure function of the death; allocation-free.
    /// </summary>
    public static Transform3D WreckTransform(Heightmap map, UnitViews units, int type, float scale, Transform3D bodyToRoot, System.Numerics.Vector2 p, float facing)
    {
        var ground = new Vector3(p.X, TerrainHeight.At(map, p.X, p.Y), p.Y);
        var yaw = new Basis(Vector3.Up, UnitViews.Yaw(facing));
        Vector3 plane = units.RulePlane(map, ground, yaw, type);
        Basis tilt = plane.X == 0f && plane.Y == 0f ? Basis.Identity : UnitViews.TiltBasis(plane.X, plane.Y);
        float edge = units.TiltFootprint(type).X;
        var pivot = new Vector3(edge, 0f, 0f);
        var tip = new Transform3D(new Basis(Vector3.Back, Mathf.DegToRad(WreckTipDegrees)), Vector3.Zero);
        Transform3D tipped = new Transform3D(Basis.Identity, pivot) * tip * new Transform3D(Basis.Identity, -pivot);
        var placed = new Transform3D(yaw * tilt, ground + new Vector3(0f, plane.Z, 0f));
        return placed * tipped * new Transform3D(Basis.Identity.Scaled(new Vector3(scale, scale, scale)), Vector3.Zero) * bodyToRoot;
    }

    private MultiMesh Multi(string name, Mesh mesh, int count, bool colors)
    {
        var mm = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = colors,
            Mesh = mesh,
            InstanceCount = count,
        };
        AddChild(new MultiMeshInstance3D { Name = name, Multimesh = mm, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        return mm;
    }

    private static StandardMaterial3D Flat(Color c, bool vertexColor) => new()
    {
        AlbedoColor = c,
        VertexColorUseAsAlbedo = vertexColor,
        VertexColorIsSrgb = vertexColor, // instance colours are written in sRGB, like the albedo colours
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
    };
}
