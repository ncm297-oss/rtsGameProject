using System;
using System.Collections.Generic;
using Godot;
using Rts.Sim.Data;
using Rts.Sim.Map;

namespace Rts.Game;

/// <summary>The unit models of one <see cref="UnitViews.Bind"/> (M6-V20): per unit type its imported model, if its file loads, and its team materials.</summary>
/// <remarks>
/// A type's file is <c>{ModelRoot}{model}/{id}.glb</c>, where <c>model</c> is the data's <c>model</c> field (a path stem such as
/// <c>malazan/malazan_laborer</c>) and <c>id</c> its last segment (docs/04 "Directory layout"); no unit id is named in code. A
/// file that is missing, a Git LFS pointer (a clone without <c>git lfs pull</c>, BUG-0860), not a glTF binary, or without a
/// <c>team</c> material gives no model: the type keeps its capsule, and one warning line (never an <c>ERROR</c> line) says why,
/// once per file per run. The shared animation library (<see cref="LibraryPath"/>, imported as an <c>AnimationLibrary</c>)
/// is loaded once per run; its clips loop. The team surface of each model is drawn by <c>team_colour.gdshader</c>: one
/// material per type and player (the outfit's shading times the player colour), made here, never per frame.
/// M6-V24: a model file is one surface (its material named <c>team</c>) drawing one atlas whose alpha marks the team texels;
/// the file's extras carry the atlas layout (<see cref="AtlasOf"/>), which the material's <c>atlas_grid</c> takes, so the one
/// team material draws the whole figure. A file without the layout (built before M6-V24) is drawn as before: its team
/// surface in the player colour, its other surfaces with their own materials.
/// Clip maps (M6-V21): a model file carries its clip map (docs/04 state name -> library clip, the asset manifest's
/// <c>clips</c>) as glTF extras on its armature node, which Godot imports as the node's <c>extras</c> metadata. Each model
/// type gets its own small <see cref="AnimationLibrary"/> holding the shared library's <see cref="Animation"/>s under the
/// state names (no copy), so a player always plays <c>idle</c>, <c>walk</c>, <c>attack</c>, ... and the map decides which
/// motion that is: the Heavy Infantry's <c>attack</c> is the library's <c>attack_melee</c>. A state the map doesn't name
/// plays the library clip of that name (the pre-V21 rule); one the library lacks is left out, and the view plays idle.
/// Rigid models (M6-V33): a model file with no <see cref="Skeleton3D"/> (a siege machine built from kit parts, docs/04
/// "Unit models, as built (M6-V33)") is drawn as one rigid mesh: it gets no animation library and its instance no
/// <see cref="AnimationPlayer"/> (the humanoid clips' tracks resolve to nothing on it, and Godot warned of every one each
/// frame), and its overlays sit over the drawn mesh's top (<see cref="MeshTop"/>) instead of a bone. The rule is the file's
/// content, never a unit id.
/// Moving parts (M6-V35): a rigid model's file may carry, in its body node's extras (<see cref="PartsKey"/>), moving parts that
/// are mesh nodes of their own under the body (tools/art/build_building.py <c>movingParts</c>): one <c>swing</c> (the Catapult's
/// throwing arm with its bucket, turned by the view about its node's origin, its pivot, from rest to <see cref="SwingDegrees"/>)
/// and one <c>shot</c> riding it (the stone lying in the bucket, which the view hides while its shot is in the air and where the
/// drawn shot starts). Every mesh of the file takes the type's team material. The bounds, top, contact rectangle and overhang
/// are read from every mesh at rest, so a model split into parts measures as it did in one piece.
/// M6-V36: a third motion, <c>hang</c> (the Ram's log, slung on ropes): the view moves the hung node along the arc of its ropes'
/// lower ends without turning it (<see cref="Parts.HangPose"/>) and shears the rope node about the pivot so the ropes turn
/// with it (<see cref="Parts.RopesPose"/>), on the same timing as a swing.
/// </remarks>
public sealed class UnitModels
{
    /// <summary>The folder unit models live under (a test may point it at a scratch folder).</summary>
    public static string ModelRoot { get; set; } = "res://assets/models/";

    /// <summary>The shared animation library of the Universal humanoid rig (docs/04 "Animation setup").</summary>
    public const string LibraryPath = "res://assets/animations/universal_humanoid.glb";

    /// <summary>The team-colour shader every model's <c>team</c> surface is drawn with.</summary>
    public const string TeamShaderPath = "res://shaders/team_colour.gdshader";

    /// <summary>The material name that marks a model's team surface (docs/04 "Team color").</summary>
    public const string TeamMaterialName = "team";

    /// <summary>
    /// docs/04's clip names, in <see cref="Clip"/> order. M6-V23 (BUG-1441 item 4): the Casting state's slot is named after
    /// the library's one spell clip, <c>attack_cast</c>, so by the usual rule (a state the clip map does not name plays the
    /// library clip of its own name) every model type whose library holds that clip plays it while casting, with no
    /// re-import; a type without it plays idle (<see cref="UnitViews"/>' fallback).
    /// </summary>
    public static readonly StringName[] ClipNames = { "idle", "walk", "attack", "gather_gold", "gather_wood", "build", "attack_cast" };

    /// <summary>Clip indices into <see cref="ClipNames"/>.</summary>
    public enum Clip { Idle, Walk, Attack, GatherGold, GatherWood, Build, Cast }

    private static readonly Dictionary<string, PackedScene?> Loaded = new();
    private static AnimationLibrary? _library;
    private static bool _libraryTried;
    private static float[] _clipLength = Array.Empty<float>();
    // BUG-1350: held for the process (FogOfWar's shaders' rule), so no match start loads it behind a dying wrapper.
    private static Shader? _teamShader;

    private readonly PackedScene?[] _scenes;
    private readonly NodePath?[] _meshPath;
    private readonly int[] _teamSurface;
    private readonly ShaderMaterial?[][] _team;
    private readonly string[]?[] _clipMap;
    private readonly AnimationLibrary?[] _libs;
    private readonly float[]?[] _lengths;
    private readonly Atlas?[] _atlas;
    // M6-VH9 (BUG-1601): per type and Clip, the one-shot release share from the file's extras (0: the clip loops as before).
    private readonly float[][] _oneShot;
    // M6-V33: per type, whether its model has no skeleton (drawn rigid, no clips), and (M6-V34) its mesh's bounds in the
    // model at scale 1 (m): the top lifts the overlays, the ground plan is the footprint a rigid model is tilted on.
    private readonly bool[] _rigid;
    private readonly Aabb[] _meshBounds;
    // M6-VH11 (BUG-1957): per rigid type the ground plan of its contact points (its wheels' bottoms), scale 1.
    private readonly Vector4[] _contacts;
    private readonly Vector3[][] _overhang;
    // M6-V35: per type its moving parts (null: none) and its body mesh (what its wreck draws) with its place in the model.
    private readonly Parts?[] _parts;
    private readonly Mesh?[] _bodyMesh;
    private readonly Transform3D[] _bodyToRoot;

    /// <summary>Types with a model.</summary>
    public int ModelTypes { get; }

    /// <summary>Team materials made (types with a model times colours).</summary>
    public int TeamMaterialCount { get; }

    /// <summary>Loads every type's model and makes its team materials, one per entry of <paramref name="colours"/> (0xRRGGBB).</summary>
    public UnitModels(GameData data, uint[] colours)
    {
        int n = data.Units.Length;
        _scenes = new PackedScene?[n];
        _meshPath = new NodePath?[n];
        _teamSurface = new int[n];
        _team = new ShaderMaterial?[n][];
        _clipMap = new string[n][];
        _libs = new AnimationLibrary?[n];
        _lengths = new float[n][];
        _atlas = new Atlas?[n];
        _oneShot = new float[n][];
        _rigid = new bool[n];
        _meshBounds = new Aabb[n];
        _contacts = new Vector4[n];
        _overhang = new Vector3[n][];
        Array.Fill(_overhang, Array.Empty<Vector3>());
        _parts = new Parts?[n];
        _bodyMesh = new Mesh?[n];
        _bodyToRoot = new Transform3D[n];
        Shader shader = _teamShader ??= GD.Load<Shader>(TeamShaderPath);
        var missing = new List<string>();
        for (int t = 0; t < n; t++)
        {
            _team[t] = Array.Empty<ShaderMaterial?>();
            _oneShot[t] = new float[ClipNames.Length];
            string path = PathFor(data.Units[t].Model);
            PackedScene? scene = Load(path, missing);
            if (scene == null || !FindTeam(scene, path, out NodePath meshPath, out int surface, out Texture2D? texture, out string[] clipMap, out Atlas? atlas, _oneShot[t], out bool rigid, out Aabb meshBounds, out Vector4 contacts, out Vector3[] overhang, out Parts? parts, out Mesh? bodyMesh, out Transform3D bodyToRoot)) continue;
            _scenes[t] = scene;
            _parts[t] = parts;
            _bodyMesh[t] = bodyMesh;
            _bodyToRoot[t] = bodyToRoot;
            _rigid[t] = rigid;
            _meshBounds[t] = meshBounds;
            _contacts[t] = contacts;
            _overhang[t] = overhang;
            if (!rigid) SkinnedTypes++;
            _clipMap[t] = clipMap;
            _meshPath[t] = meshPath;
            _teamSurface[t] = surface;
            _atlas[t] = atlas;
            _team[t] = new ShaderMaterial?[colours.Length];
            for (int c = 0; c < colours.Length; c++)
            {
                var mat = new ShaderMaterial { Shader = shader };
                mat.SetShaderParameter("albedo_texture", texture!);
                mat.SetShaderParameter("team_colour", UnitViews.ColorFromRgb(colours[c]));
                // M6-V24: the one surface draws the atlas; its alpha says which texels take the player colour.
                mat.SetShaderParameter("use_atlas", atlas != null);
                if (atlas != null) mat.SetShaderParameter("atlas_grid", new Vector2(atlas.Grid.X, atlas.Grid.Y));
                _team[t][c] = mat;
                TeamMaterialCount++;
            }
            ModelTypes++;
        }
        if (missing.Count > 0)
            GD.PushWarning($"Unit models: {missing.Count} file(s) missing ({missing[0]}{(missing.Count > 1 ? ", ..." : "")}): those types draw the placeholder capsule.");
        // M6-V33: only a skinned model plays clips; a match whose models are all rigid never loads the library.
        if (SkinnedTypes > 0) LoadLibrary();
        // Each model type's library: the shared clips its map names, under the state names (made per Bind from the library
        // as it is now, so a test that swaps the library sees the swap). M6-V33: a rigid type has none.
        for (int t = 0; t < n && _library != null; t++)
        {
            if (_scenes[t] == null || _rigid[t]) continue;
            var lib = new AnimationLibrary();
            var lengths = new float[ClipNames.Length];
            for (int c = 0; c < ClipNames.Length; c++)
            {
                StringName source = _clipMap[t]![c];
                if (!_library.HasAnimation(source)) continue;
                Animation anim = _library.GetAnimation(source);
                lib.AddAnimation(ClipNames[c], anim);
                lengths[c] = (float)anim.Length;
            }
            _libs[t] = lib;
            _lengths[t] = lengths;
        }
        // M6-VH8 (BUG-1441 item 2): each model type's highest bone over every clip its players hold, for the overlays' line.
        var sampling = System.Diagnostics.Stopwatch.StartNew();
        _topBone = new float[n];
        _topBoneName = new string[n];
        _topBoneClip = new string[n];
        _propTop = new float[n];
        _propTopClip = new string[n];
        _propTops = new float[n][];
        for (int t = 0; t < n; t++)
        {
            _topBoneName[t] = _topBoneClip[t] = _propTopClip[t] = "";
            _topBone[t] = _propTop[t] = float.NaN;
            _propTops[t] = new float[ClipNames.Length];
            Array.Fill(_propTops[t], float.NaN);
            if (_scenes[t] == null) continue;
            string path = PathFor(data.Units[t].Model);
            Rig? rig = RigOf(_scenes[t]!, path);
            if (rig == null) continue; // no skeleton: NaN (M6-V33: a rigid model; the view takes its MeshTop)
            Props props = PropsOf(_scenes[t]!, path, rig, _atlas[t]);
            (float top, string bone, string clip) = (float.MinValue, "", "");
            (float propTop, string propClip) = (float.NaN, "");
            AnimationLibrary? lib = _libs[t];
            if (lib == null || lib.GetAnimationList().Count == 0)
            {
                (top, bone) = ClipTop(rig, null);
                propTop = PropTopOf(rig, null, props, path);
            }
            else
                foreach (StringName name in lib.GetAnimationList())
                {
                    Animation anim = lib.GetAnimation(name);
                    (float y, string b) = ClipTop(rig, anim);
                    if (y > top) (top, bone, clip) = (y, b, name.ToString());
                    float py = PropTopOf(rig, anim, props, path);
                    int c = Array.IndexOf(ClipNames, name);
                    if (c >= 0) _propTops[t][c] = py;
                    if (py > propTop || (float.IsNaN(propTop) && !float.IsNaN(py))) (propTop, propClip) = (py, name.ToString());
                }
            _topBone[t] = top;
            _topBoneName[t] = bone;
            _topBoneClip[t] = clip;
            _propTop[t] = propTop;
            _propTopClip[t] = propClip;
        }
        TopBoneMs += sampling.Elapsed.TotalMilliseconds;
    }

    /// <summary>Types with a skinned model (a skeleton: the figures), the ones that play clips (M6-V33).</summary>
    public int SkinnedTypes { get; }

    /// <summary>True when type <paramref name="type"/> is drawn as a rigid model (M6-V33): its file has no skeleton, so it plays no clip.</summary>
    public bool IsRigid(int type) => Has(type) && _rigid[type];

    /// <summary>
    /// The top of type <paramref name="type"/>'s drawn mesh in meters above its origin (its ground) at scale 1, from the mesh's
    /// bounds in the model (M6-V33: a rigid model's overlays sit over it); NaN for a capsule type.
    /// </summary>
    public float MeshTop(int type) => Has(type) ? _meshBounds[type].End.Y : float.NaN;

    /// <summary>
    /// Type <paramref name="type"/>'s drawn mesh's bounds in meters in its model's frame at scale 1 (M6-V34): its ground plan
    /// (x, z) is the footprint <see cref="UnitViews"/> tilts a rigid model on, its top is <see cref="MeshTop"/>; an empty box
    /// for a capsule type.
    /// </summary>
    public Aabb MeshBounds(int type) => Has(type) ? _meshBounds[type] : default;

    /// <summary>
    /// A rigid type's contact rectangle (M6-VH11, BUG-1957) at scale 1: (min x, max x, min z, max z) in its model's frame, m, of
    /// the vertices within <see cref="ContactBand"/> of its lowest (its wheels' bottoms), the points <see cref="UnitViews"/>
    /// fits its slope plane to; zero for a skinned or capsule type.
    /// </summary>
    public Vector4 Contacts(int type) => IsRigid(type) ? _contacts[type] : default;

    /// <summary>
    /// A rigid type's overhang points (M6-VH11, BUG-1957) at scale 1, in its model's frame: beyond its contact rectangle, in each
    /// of the eight directions round it and in the near and far half of the mesh's reach there, the lowest vertex (of those
    /// within <see cref="ContactBand"/> of it, the farthest out); one ahead, behind or to a side is repeated across the
    /// rectangle's width there (its two edges and middle). At most 32; empty for a skinned or capsule type. The shared
    /// array; don't write it.
    /// </summary>
    public Vector3[] Overhang(int type) => IsRigid(type) ? _overhang[type] : Array.Empty<Vector3>();

    /// <summary>The name of the glTF extras key that holds a rigid model's moving parts (M6-V35, tools/art/build_building.py).</summary>
    public const string PartsKey = "parts";

    /// <summary>
    /// A rigid model's moving parts (M6-V35), read from its file: the swing node (its path from the model's root, its rest
    /// transform under its parent, the parent's transform in the model's frame, the axis it turns about in its parent's frame
    /// and its full turn in radians), the shot node riding it (its path and its origin in the swing's frame), and every mesh
    /// of the model but the body (each takes the team material and the hit flash).
    /// </summary>
    public sealed class Parts
    {
        /// <summary>The swing node's path from the model's root, or null when the file has none.</summary>
        public NodePath? Swing { get; init; }

        /// <summary>The swing node's transform under its parent at rest (its origin is the pivot).</summary>
        public Transform3D SwingRest { get; init; }

        /// <summary>The swing's parent's transform in the model's frame (scale 1).</summary>
        public Transform3D SwingParentToModel { get; init; }

        /// <summary>The axis the swing turns about, in its parent's frame (unit length).</summary>
        public Vector3 SwingAxis { get; init; }

        /// <summary>The swing's full turn from rest, radians (negative: toward the model's front, -Z, about +X).</summary>
        public float SwingRadians { get; init; }

        /// <summary>The shot node's path from the model's root (the stone lying in the bucket), or null.</summary>
        public NodePath? Shot { get; init; }

        /// <summary>The shot node's origin in the swing node's frame.</summary>
        public Vector3 ShotOrigin { get; init; }

        /// <summary>Every mesh node of the model but the body's, by path from the model's root.</summary>
        public NodePath[] Meshes { get; init; } = Array.Empty<NodePath>();

        /// <summary>The hang node's path from the model's root (M6-V36: the Ram's log), or null when the file has none.</summary>
        public NodePath? Hang { get; init; }

        /// <summary>The hang node's transform under its parent at rest (its origin is the ropes' pivot).</summary>
        public Transform3D HangRest { get; init; }

        /// <summary>The hang's parent's transform in the model's frame (scale 1).</summary>
        public Transform3D HangParentToModel { get; init; }

        /// <summary>The axis the hang's ropes turn about, in its parent's frame (unit length).</summary>
        public Vector3 HangAxis { get; init; }

        /// <summary>The ropes' full turn from rest, radians (positive about +X: the hung part forward, toward -Z).</summary>
        public float HangRadians { get; init; }

        /// <summary>The ropes' length, m (scale 1): how far under the pivot the hung part is tied.</summary>
        public float HangLength { get; init; }

        /// <summary>The hang's rope node's path from the model's root (the ropes, turned with the hang), or null.</summary>
        public NodePath? Ropes { get; init; }

        /// <summary>The rope node's transform under its parent at rest (its origin at the pivot).</summary>
        public Transform3D RopesRest { get; init; }

        /// <summary>The swing's transform under its parent turned by <paramref name="share"/> of its full turn (0: rest).</summary>
        public Transform3D SwingPose(float share) => new(new Basis(SwingAxis, SwingRadians * share) * SwingRest.Basis, SwingRest.Origin);

        /// <summary>The shot's origin in the model's frame (scale 1) with the swing turned by <paramref name="share"/> of its full turn.</summary>
        public Vector3 ShotInModel(float share) => SwingParentToModel * (SwingPose(share) * ShotOrigin);

        /// <summary>
        /// How far the hung part has moved in its parent's frame with its ropes turned by <paramref name="share"/> of their full
        /// turn (M6-V36): the ropes' lower end turned about the axis, less where it hangs at rest. Exactly zero at 0.
        /// </summary>
        public Vector3 HangOffset(float share)
        {
            var rope = new Vector3(0f, -HangLength, 0f);
            return new Basis(HangAxis, HangRadians * share) * rope - rope;
        }

        /// <summary>The hang's transform under its parent with its ropes turned by <paramref name="share"/> (M6-V36): moved by <see cref="HangOffset"/>, never turned (the part stays level).</summary>
        public Transform3D HangPose(float share) => new(HangRest.Basis, HangRest.Origin + HangOffset(share));

        /// <summary>
        /// The rope node's transform under its parent with the ropes turned by <paramref name="share"/> (M6-V36): a shear about the
        /// pivot that moves a point <see cref="HangLength"/> under it by <see cref="HangOffset"/> and keeps the pivot's height where
        /// it is, so every rope (each tied at the pivot's height) turns about its own tie and its lower end stays on the hung part.
        /// </summary>
        public Transform3D RopesPose(float share)
        {
            Vector3 d = HangOffset(share);
            float l = HangLength;
            // I + d r^T / |r|^2 with r = (0, -l, 0): only the y column moves.
            var shear = new Basis(Vector3.Right, Vector3.Up - d / l, Vector3.Back);
            return new Transform3D(shear * RopesRest.Basis, RopesRest.Origin);
        }

        /// <summary>The centre of the hung part's rest origin in the model's frame (scale 1) with its ropes turned by <paramref name="share"/>.</summary>
        public Vector3 HangInModel(float share) => HangParentToModel * HangPose(share).Origin;
    }

    /// <summary>Type <paramref name="type"/>'s moving parts (M6-V35; M6-V36: the Ram's hang), or null for a type without (a figure, a capsule).</summary>
    public Parts? PartsOf(int type) => Has(type) ? _parts[type] : null;

    /// <summary>Type <paramref name="type"/>'s swing's full turn in degrees (M6-V35: the Catapult's arm from rest to the stop beam); 0 without one.</summary>
    public float SwingDegrees(int type) => PartsOf(type) is Parts p && p.Swing != null ? Mathf.RadToDeg(p.SwingRadians) : 0f;

    /// <summary>Type <paramref name="type"/>'s hang's full turn in degrees (M6-V36: the Ram's ropes from hanging straight to the log at its foremost); 0 without one.</summary>
    public float HangDegrees(int type) => PartsOf(type) is Parts p && p.Hang != null ? Mathf.RadToDeg(p.HangRadians) : 0f;

    /// <summary>
    /// A rigid type's body mesh (M6-V35: the model without its moving parts, what its wreck draws), or null. M6-V36: with a
    /// hang, the body with the hang and its ropes added at rest (a log has nowhere to go; the Catapult's arm is thrown clear).
    /// </summary>
    public Mesh? BodyMesh(int type) => IsRigid(type) ? _bodyMesh[type] : null;

    /// <summary>The body mesh's transform in the model's frame (M6-V35; identity for a file built by the kit builder).</summary>
    public Transform3D BodyToRoot(int type) => IsRigid(type) ? _bodyToRoot[type] : Transform3D.Identity;

    /// <summary>Milliseconds spent finding the types' highest bones since the program started (a test counter: the first Bind of a run samples, later ones read the cache).</summary>
    public static double TopBoneMs { get; private set; }

    private readonly float[] _topBone;
    private readonly string[] _topBoneName, _topBoneClip;
    private readonly float[] _propTop;
    private readonly string[] _propTopClip;

    /// <summary>
    /// Type <paramref name="type"/>'s highest prop point in meters above its feet at scale 1 (M6-VH9, BUG-1600 item 3): the
    /// vertices that read the props' own tile (<see cref="Atlas.IsProp"/>: the Mage's staff and its bronze head, a javelin, a
    /// helmet), skinned to their bone, over the same 17 poses of every clip as <see cref="TopBone"/>; NaN for a type without
    /// props, a capsule type, or a file without the atlas layout. A team prop (the shield) is not counted.
    /// </summary>
    public float PropTop(int type) => Has(type) ? _propTop[type] : float.NaN;

    /// <summary>The state clip in which <see cref="PropTop"/> is reached (empty without props).</summary>
    public string PropTopClip(int type) => Has(type) ? _propTopClip[type] : "";

    /// <summary>Type <paramref name="type"/>'s highest prop point (as <see cref="PropTop(int)"/>) over the 17 poses of clip <paramref name="clip"/> alone; NaN when it has no props or doesn't hold that clip.</summary>
    public float PropTop(int type, Clip clip) => Has(type) && (uint)clip < (uint)ClipNames.Length ? _propTops[type][(int)clip] : float.NaN;

    private readonly float[][] _propTops;

    /// <summary>
    /// The share of clip <paramref name="clip"/>'s length at which type <paramref name="type"/>'s figure releases its shot,
    /// when its file's clip map marks that clip one-shot (M6-VH9, BUG-1601: <c>oneShot</c> in the extras, from the asset
    /// manifest); 0 when the clip loops as every clip did before.
    /// </summary>
    public float OneShotRelease(int type, Clip clip) => Has(type) && (uint)clip < (uint)ClipNames.Length ? _oneShot[type][(int)clip] : 0f;

    /// <summary>The name of the glTF extras key that holds a model's one-shot clip marks (M6-VH9, tools/art/build_unit.py).</summary>
    public const string OneShotKey = "oneShot";

    // A model file's prop vertices (the props' tile), each with its skeleton bone and its place in that bone's bind frame.
    private sealed class Props
    {
        public int[] Bone = Array.Empty<int>();
        public Vector3[] Local = Array.Empty<Vector3>();
    }

    private static readonly Dictionary<string, Props> PropSets = new();
    // Per (file, clip instance): its props' highest point over the clip's samples.
    private static readonly Dictionary<(string, ulong), float> PropTops = new();

    // The prop vertices of the scene's skinned mesh: each vertex reading the props' tile, with its most-weighted bone (a prop
    // is bound to one bone, build_unit.py) and its position in that bone's frame (the skin's bind pose); read once per file.
    private static Props PropsOf(PackedScene scene, string path, Rig rig, Atlas? atlas)
    {
        if (PropSets.TryGetValue(path, out Props? known)) return known;
        var props = new Props();
        Node probe = scene.Instantiate();
        if (atlas != null)
            foreach (Node n in probe.FindChildren("*", "MeshInstance3D", true, false))
            {
                var mi = (MeshInstance3D)n;
                if (mi.Mesh == null || mi.Skin == null || mi.Mesh.GetSurfaceCount() == 0) continue;
                Godot.Collections.Array arrays = mi.Mesh.SurfaceGetArrays(0);
                Vector3[] vertices = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                Vector2[] uvs = arrays[(int)Mesh.ArrayType.TexUV].AsVector2Array();
                int[] bones = arrays[(int)Mesh.ArrayType.Bones].AsInt32Array();
                float[] weights = arrays[(int)Mesh.ArrayType.Weights].AsFloat32Array();
                int per = vertices.Length > 0 ? bones.Length / vertices.Length : 0;
                Skin skin = mi.Skin;
                var bone = new List<int>();
                var local = new List<Vector3>();
                for (int v = 0; v < vertices.Length && per > 0; v++)
                {
                    if (v >= uvs.Length || !atlas.IsProp(uvs[v])) continue;
                    int best = 0;
                    for (int k = 1; k < per; k++) if (weights[v * per + k] > weights[v * per + best]) best = k;
                    int bind = bones[v * per + best];
                    if ((uint)bind >= (uint)skin.GetBindCount()) continue;
                    int b = skin.GetBindBone(bind);
                    if (b < 0) b = Array.IndexOf(rig.Names, skin.GetBindName(bind).ToString());
                    if (b < 0) continue;
                    bone.Add(b);
                    local.Add(skin.GetBindPose(bind) * vertices[v]);
                }
                props.Bone = bone.ToArray();
                props.Local = local.ToArray();
                break;
            }
        probe.Free();
        PropSets[path] = props;
        return props;
    }

    // The props' highest point (model space, scale 1) over TopBoneSamples + 1 poses of clip `anim` (the rest pose for null);
    // NaN without props.
    private static float PropTopOf(Rig rig, Animation? anim, Props props, string path)
    {
        if (props.Bone.Length == 0) return float.NaN;
        (string, ulong) key = (path, anim?.GetInstanceId() ?? 0);
        if (PropTops.TryGetValue(key, out float known)) return known;
        int nb = rig.Names.Length;
        var pos = new Vector3[nb];
        var rot = new Quaternion[nb];
        var scale = new Vector3[nb];
        var global = new Transform3D[nb];
        var done = new bool[nb];
        float top = float.MinValue;
        int samples = anim == null ? 0 : TopBoneSamples;
        for (int k = 0; k <= samples; k++)
        {
            Pose(rig, anim, anim == null ? 0.0 : anim.Length * k / samples, pos, rot, scale, done);
            for (int v = 0; v < props.Bone.Length; v++)
            {
                float y = (rig.ToModel * Global(rig, props.Bone[v], pos, rot, scale, global, done) * props.Local[v]).Y;
                if (y > top) top = y;
            }
        }
        PropTops[key] = top;
        return top;
    }

    // Clip `anim`'s pose at `time` into pos / rot / scale (each bone's rest where the clip has no track for it), done cleared.
    private static void Pose(Rig rig, Animation? anim, double time, Vector3[] pos, Quaternion[] rot, Vector3[] scale, bool[] done)
    {
        for (int b = 0; b < rig.Names.Length; b++)
        {
            pos[b] = rig.Rest[b].Origin;
            rot[b] = rig.Rest[b].Basis.GetRotationQuaternion();
            scale[b] = rig.Rest[b].Basis.Scale;
            done[b] = false;
        }
        int tracks = anim?.GetTrackCount() ?? 0;
        for (int t = 0; t < tracks; t++)
        {
            Animation.TrackType type = anim!.TrackGetType(t);
            if (type is not (Animation.TrackType.Position3D or Animation.TrackType.Rotation3D or Animation.TrackType.Scale3D)) continue;
            NodePath path = anim.TrackGetPath(t);
            if (path.GetSubNameCount() == 0) continue;
            int b = Array.IndexOf(rig.Names, path.GetSubName(0).ToString());
            if (b < 0) continue;
            switch (type)
            {
                case Animation.TrackType.Position3D: pos[b] = anim.PositionTrackInterpolate(t, time); break;
                case Animation.TrackType.Rotation3D: rot[b] = anim.RotationTrackInterpolate(t, time); break;
                default: scale[b] = anim.ScaleTrackInterpolate(t, time); break;
            }
        }
    }

    /// <summary>
    /// Type <paramref name="type"/>'s highest bone in meters above its feet at scale 1 (the file's base figure), over every
    /// clip its players hold, sampled 17 times a clip (M6-VH8, BUG-1441 item 2; the rest pose when it has no clip); NaN for a
    /// capsule type or a model without a skeleton. Bones named <c>root</c> or with <c>ik</c> in their name, and the skeleton's parentless bone, don't count.
    /// </summary>
    public float TopBone(int type) => Has(type) ? _topBone[type] : float.NaN;

    /// <summary>The bone that reaches <see cref="TopBone"/>, and the state clip it does it in (empty for a capsule type or the rest pose).</summary>
    public (string Bone, string Clip) TopBoneOf(int type) => Has(type) ? (_topBoneName[type], _topBoneClip[type]) : ("", "");

    /// <summary>Samples a clip is read at for <see cref="TopBone"/> (at 0, 1/16, ... and 16/16 of its length).</summary>
    public const int TopBoneSamples = 16;

    // A model file's skeleton: its bones' names, parents, rest poses, the skeleton node's place in the model, and which
    // bones count for the top. Read once per file per run.
    private sealed class Rig
    {
        public string[] Names = Array.Empty<string>();
        public int[] Parent = Array.Empty<int>();
        public Transform3D[] Rest = Array.Empty<Transform3D>();
        public bool[] Counted = Array.Empty<bool>();
        public Transform3D ToModel = Transform3D.Identity;
        // The skeleton's content (bone names, parents, rest poses, place in the model): files with the same rig share
        // their clips' results (the eleven model files today are two or three rigs).
        public string Signature = "";
    }

    private static readonly Dictionary<string, Rig?> Rigs = new();
    // Per (rig signature, clip instance): the clip's highest counted bone and its name (a clip the tests swap in is another instance).
    private static readonly Dictionary<(string, ulong), (float Top, string Bone)> ClipTops = new();

    private static Rig? RigOf(PackedScene scene, string path)
    {
        if (Rigs.TryGetValue(path, out Rig? known)) return known;
        Node probe = scene.Instantiate();
        Rig? rig = null;
        Godot.Collections.Array<Node> found = probe.FindChildren("*", "Skeleton3D", true, false);
        if (found.Count > 0 && found[0] is Skeleton3D skel && skel.GetBoneCount() > 0)
        {
            int n = skel.GetBoneCount();
            rig = new Rig { Names = new string[n], Parent = new int[n], Rest = new Transform3D[n], Counted = new bool[n] };
            for (int b = 0; b < n; b++)
            {
                rig.Names[b] = skel.GetBoneName(b);
                rig.Parent[b] = skel.GetBoneParent(b);
                rig.Rest[b] = skel.GetBoneRest(b);
                string lower = rig.Names[b].ToLowerInvariant();
                rig.Counted[b] = rig.Parent[b] >= 0 && lower != "root" && !lower.Contains("ik", StringComparison.Ordinal);
            }
            // The skeleton's place under the model's root (the root's own transform is the view's: scale and offset).
            for (Node? x = skel; x != null && x != probe; x = x.GetParent())
                if (x is Node3D n3) rig.ToModel = n3.Transform * rig.ToModel;
            var sig = new System.Text.StringBuilder();
            sig.Append(rig.ToModel.ToString());
            for (int b = 0; b < n; b++) sig.Append('|').Append(rig.Names[b]).Append(',').Append(rig.Parent[b]).Append(',').Append(rig.Rest[b].ToString());
            rig.Signature = sig.ToString();
        }
        probe.Free();
        Rigs[path] = rig;
        return rig;
    }

    // The highest counted bone (model space, scale 1) over TopBoneSamples + 1 poses of clip `anim` on `rig` (the rest pose
    // for null). The pose is the clip's track values where it has them, else the bone's rest (a fresh player's pose).
    private static (float Top, string Bone) ClipTop(Rig rig, Animation? anim)
    {
        (string, ulong) key = (rig.Signature, anim?.GetInstanceId() ?? 0);
        if (anim != null && ClipTops.TryGetValue(key, out var known)) return known;
        int nb = rig.Names.Length;
        int tracks = anim?.GetTrackCount() ?? 0;
        var trackBone = new int[tracks];
        for (int t = 0; t < tracks; t++)
        {
            trackBone[t] = -1;
            Animation.TrackType type = anim!.TrackGetType(t);
            if (type is not (Animation.TrackType.Position3D or Animation.TrackType.Rotation3D or Animation.TrackType.Scale3D)) continue;
            NodePath path = anim.TrackGetPath(t);
            if (path.GetSubNameCount() > 0) trackBone[t] = Array.IndexOf(rig.Names, path.GetSubName(0).ToString());
        }
        var pos = new Vector3[nb];
        var rot = new Quaternion[nb];
        var scale = new Vector3[nb];
        var global = new Transform3D[nb];
        var done = new bool[nb];
        float top = float.MinValue;
        string bone = "";
        int samples = anim == null ? 0 : TopBoneSamples;
        for (int k = 0; k <= samples; k++)
        {
            double time = anim == null ? 0.0 : anim.Length * k / samples;
            for (int b = 0; b < nb; b++)
            {
                pos[b] = rig.Rest[b].Origin;
                rot[b] = rig.Rest[b].Basis.GetRotationQuaternion();
                scale[b] = rig.Rest[b].Basis.Scale;
                done[b] = false;
            }
            for (int t = 0; t < tracks; t++)
            {
                int b = trackBone[t];
                if (b < 0) continue;
                switch (anim!.TrackGetType(t))
                {
                    case Animation.TrackType.Position3D: pos[b] = anim.PositionTrackInterpolate(t, time); break;
                    case Animation.TrackType.Rotation3D: rot[b] = anim.RotationTrackInterpolate(t, time); break;
                    default: scale[b] = anim.ScaleTrackInterpolate(t, time); break;
                }
            }
            for (int b = 0; b < nb; b++)
            {
                if (!rig.Counted[b]) continue;
                float y = (rig.ToModel * Global(rig, b, pos, rot, scale, global, done)).Origin.Y;
                if (y > top) (top, bone) = (y, rig.Names[b]);
            }
        }
        if (anim != null) ClipTops[key] = (top, bone);
        return (top, bone);
    }

    // Bone b's pose in skeleton space: its parent's times its own (Godot's bone pose: rotation then scale, at the position).
    private static Transform3D Global(Rig rig, int b, Vector3[] pos, Quaternion[] rot, Vector3[] scale, Transform3D[] global, bool[] done)
    {
        if (done[b]) return global[b];
        var local = new Transform3D(new Basis(rot[b]) * Basis.FromScale(scale[b]), pos[b]);
        int parent = rig.Parent[b];
        global[b] = parent >= 0 ? Global(rig, parent, pos, rot, scale, global, done) * local : local;
        done[b] = true;
        return global[b];
    }

    /// <summary>A unit model's file for a data <c>model</c> stem: <c>{ModelRoot}{model}/{last segment}.glb</c>.</summary>
    public static string PathFor(string model) => $"{ModelRoot}{model}/{model[(model.LastIndexOf('/') + 1)..]}.glb";

    /// <summary>True when unit type <paramref name="type"/> is drawn as a model.</summary>
    public bool Has(int type) => (uint)type < (uint)_scenes.Length && _scenes[type] != null;

    /// <summary>The shared animation library, or null when it didn't load (models then stand in their bind pose).</summary>
    public static AnimationLibrary? Library => _library;

    /// <summary>Whether the library holds clip <paramref name="clip"/>.</summary>
    public static bool HasClip(Clip clip) => _library != null && _library.HasAnimation(ClipNames[(int)clip]);

    /// <summary>Clip <paramref name="clip"/>'s length in seconds (0 when the library lacks it).</summary>
    public static float ClipLength(Clip clip) => (int)clip < _clipLength.Length ? _clipLength[(int)clip] : 0f;

    /// <summary>The library clip type <paramref name="type"/> plays for <paramref name="clip"/> (M6-V21: its file's clip map, else the state's own name), or null for a capsule type.</summary>
    public string? ClipSource(int type, Clip clip) => Has(type) ? _clipMap[type]![(int)clip] : null;

    /// <summary>Whether type <paramref name="type"/>'s players hold clip <paramref name="clip"/> (its source is in the library).</summary>
    public bool HasClip(int type, Clip clip) => Has(type) && _libs[type]?.HasAnimation(ClipNames[(int)clip]) == true;

    /// <summary>The length in seconds of what type <paramref name="type"/> plays for <paramref name="clip"/> (0 when it has none).</summary>
    public float ClipLength(int type, Clip clip) => Has(type) && _lengths[type] is float[] l ? l[(int)clip] : 0f;

    /// <summary>Type <paramref name="type"/>'s animation library (the shared clips under the state names), or null.</summary>
    public AnimationLibrary? LibraryOf(int type) => Has(type) ? _libs[type] : null;

    /// <summary>The team material of type <paramref name="type"/> in colour <paramref name="colour"/>, or null.</summary>
    public ShaderMaterial? TeamMaterial(int type, int colour) =>
        Has(type) && (uint)colour < (uint)_team[type].Length ? _team[type][colour] : null;

    /// <summary>The surface index of type <paramref name="type"/>'s team material on its mesh (M6-V24: 0, the mesh's one surface).</summary>
    public int TeamSurface(int type) => _teamSurface[type];

    /// <summary>Type <paramref name="type"/>'s atlas layout (M6-V24, read from its file's extras), or null for a capsule type or a file from before M6-V24.</summary>
    public Atlas? AtlasOf(int type) => Has(type) ? _atlas[type] : null;

    /// <summary>A new instance of type <paramref name="type"/>'s model with no animation player (M6-V33: how a rigid model is drawn).</summary>
    public Node3D Instantiate(int type, out MeshInstance3D mesh)
    {
        var root = _scenes[type]!.Instantiate<Node3D>();
        root.Name = "Model";
        mesh = root.GetNode<MeshInstance3D>(_meshPath[type]!);
        mesh.CastShadow = GeometryInstance3D.ShadowCastingSetting.On;
        // M6-V35: a moving part casts its shadow as the body does.
        if (_parts[type] is Parts parts)
            foreach (NodePath p in parts.Meshes) root.GetNode<MeshInstance3D>(p).CastShadow = GeometryInstance3D.ShadowCastingSetting.On;
        return root;
    }

    /// <summary>A new instance of type <paramref name="type"/>'s model with an <see cref="AnimationPlayer"/> on the shared library (M6-V33: a rigid type's player has no library, so it plays nothing; <see cref="UnitViews"/> gives a rigid model none).</summary>
    public Node3D Instantiate(int type, out MeshInstance3D mesh, out AnimationPlayer player)
    {
        Node3D root = Instantiate(type, out mesh);
        // Manual: UnitViews' crowd schedule advances it (M6-VH7, CrowdAnimator), never Godot's own process step.
        player = new AnimationPlayer { Name = "AnimationPlayer", PlaybackDefaultBlendTime = 0.15, CallbackModeProcess = AnimationMixer.AnimationCallbackModeProcess.Manual };
        root.AddChild(player);
        if (_libs[type] is AnimationLibrary lib) player.AddAnimationLibrary("", lib);
        return root;
    }

    // The scene at path, or null with one warning: a missing file, an LFS pointer or a non-glTF file never reaches GD.Load,
    // whose failed import would print an engine ERROR line (BUG-0860's lesson).
    // A missing file is the normal case for a type the art pass hasn't reached: those are counted into one line per run.
    private static PackedScene? Load(string path, List<string> missing)
    {
        if (Loaded.TryGetValue(path, out PackedScene? known)) return known;
        string? why = Problem(path);
        PackedScene? scene = null;
        if (why == null)
        {
            scene = ResourceLoader.Load<PackedScene>(path);
            if (scene == null) why = "did not load";
        }
        if (why == Missing) missing.Add(path);
        else if (why != null) GD.PushWarning($"Unit model {path} {why}: drawing the placeholder capsule.");
        Loaded[path] = scene;
        return scene;
    }

    /// <summary>What <see cref="Problem"/> says of a file that is not there (the normal case for a type the art pass hasn't reached).</summary>
    internal const string Missing = "is missing";

    /// <summary>Why the model file at <paramref name="path"/> can't be loaded (missing, a Git LFS pointer, not a glTF binary), or null when it can (M6-V26: shared with <see cref="BuildingModels"/>).</summary>
    internal static string? Problem(string path)
    {
        if (FileAccess.FileExists(path))
        {
            using FileAccess? f = FileAccess.Open(path, FileAccess.ModeFlags.Read);
            byte[] head = f == null ? Array.Empty<byte>() : f.GetBuffer(Math.Min(24, (long)f.GetLength()));
            string text = System.Text.Encoding.ASCII.GetString(head);
            if (text.StartsWith("version https://git-lfs", StringComparison.Ordinal)) return "is a Git LFS pointer (run git lfs pull and re-import)";
            if (!text.StartsWith("glTF", StringComparison.Ordinal)) return "is not a glTF binary";
        }
        // An exported build has no source file, only the import: ResourceLoader knows it.
        return ResourceLoader.Exists(path) ? null : Missing;
    }

    // The model's first mesh with a "team" surface: its path from the root, the surface, and the texture the team shader
    // shades; and its clip map (M6-V21): per Clip, the library clip its extras name, else the state's own name. M6-V33:
    // whether the scene has no skeleton (rigid), and that mesh's bounds in the model (through its parents' transforms).
    private static bool FindTeam(PackedScene scene, string path, out NodePath meshPath, out int surface, out Texture2D? texture, out string[] clipMap, out Atlas? atlas, float[] oneShot, out bool rigid, out Aabb meshBounds, out Vector4 contacts, out Vector3[] overhang, out Parts? parts, out Mesh? bodyMesh, out Transform3D bodyToRoot)
    {
        meshPath = new NodePath();
        surface = -1;
        texture = null;
        meshBounds = default;
        contacts = default;
        overhang = Array.Empty<Vector3>();
        parts = null;
        bodyMesh = null;
        bodyToRoot = Transform3D.Identity;
        Node probe = scene.Instantiate();
        rigid = probe.FindChildren("*", "Skeleton3D", true, false).Count == 0;
        Godot.Collections.Dictionary? extras = ReadExtras(probe);
        clipMap = ReadClipMap(extras);
        atlas = ReadAtlas(extras);
        ReadOneShot(extras, oneShot);
        foreach (Node n in probe.FindChildren("*", "MeshInstance3D", true, false))
        {
            Mesh? mesh = ((MeshInstance3D)n).Mesh;
            for (int s = 0; mesh != null && s < mesh.GetSurfaceCount(); s++)
            {
                if (mesh.SurfaceGetMaterial(s) is not BaseMaterial3D m || m.ResourceName != TeamMaterialName) continue;
                meshPath = probe.GetPathTo(n);
                surface = s;
                texture = m.AlbedoTexture;
                Transform3D toRoot = Transform3D.Identity;
                for (Node? x = n; x != null && x != probe; x = x.GetParent())
                    if (x is Node3D n3) toRoot = n3.Transform * toRoot;
                meshBounds = toRoot * mesh.GetAabb();
                bodyMesh = mesh;
                bodyToRoot = toRoot;
                if (rigid)
                {
                    // M6-V35: every mesh of the model at rest (the body and its moving parts) gives the bounds and contacts.
                    Vector3[] all = RigidVertices(probe, out Aabb allBounds);
                    meshBounds = allBounds;
                    contacts = ContactsOf(path, all, meshBounds, out overhang);
                    parts = ReadParts(probe, (MeshInstance3D)n, extras, path);
                    // M6-V36: a hung part (the Ram's log) has nowhere to go when the machine dies: its wreck keeps it at rest.
                    if (parts?.Hang != null) bodyMesh = WithHangAtRest(probe, (MeshInstance3D)n, parts);
                }
                break;
            }
            if (surface >= 0) break;
        }
        probe.Free();
        // Once per file per run, like the loader's other warnings: FindTeam runs at every Bind (BUG-1322).
        if (surface < 0 && NoTeamWarned.Add(path))
        {
            NoTeamWarnings++;
            GD.PushWarning($"Unit model {path} has no '{TeamMaterialName}' material: drawing the placeholder capsule.");
        }
        return surface >= 0;
    }

    private static readonly HashSet<string> NoTeamWarned = new();

    /// <summary>
    /// How far over a rigid model's lowest vertex (m, at scale 1) a vertex still counts as one of its contact points
    /// (M6-VH11, BUG-1957): the bottoms of its wheels. A wheel's next ring of vertices is several centimetres up, so only the
    /// parts that touch the ground are in.
    /// </summary>
    public const float ContactBand = 0.02f;

    /// <summary>
    /// The least share of the mesh's own length (or width) the contact points must span; under it that axis takes the mesh's
    /// whole ground plan instead (M6-VH11: one low part, or a single axle, would give a plane with no base on that axis).
    /// </summary>
    public const float ContactLeastSpan = 0.25f;

    /// <summary>
    /// The steepest the ground can rise against a machine's plane under an overhanging part (rise a meter, M6-VH11): twice the
    /// steepest ramp a map may have (<see cref="MapConstants.MaxRampSlope"/>, a machine tilted down one slope with a part over
    /// one rising the other way) with a tenth more for the ramps' steeper drawn end cells (BUG-1958). A part higher than this
    /// times its distance out from the contact rectangle can't dip and is not read.
    /// </summary>
    public const float OverhangSlope = 2.2f * MapConstants.MaxRampSlope;

    // Adds `p` unless a point at the same ground position is there; then keeps the lower.
    private static void AddOnce(List<Vector3> list, Vector3 p)
    {
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i].X != p.X || list[i].Z != p.Z) continue;
            if (p.Y < list[i].Y) list[i] = p;
            return;
        }
        list.Add(p);
    }

    // Per model file, its contact rectangle and overhang points: read once per run (FindTeam runs at every Bind).
    private static readonly Dictionary<string, (Vector4 Rect, Vector3[] Overhang)> ContactCache = new();

    /// <summary>Contact rectangles read from a mesh since the program started (a test counter: one per rigid file per run).</summary>
    public static int ContactReads { get; private set; }

    // A rigid model's contact rectangle (M6-VH11, BUG-1957): the ground plan (min x, max x, min z, max z in the model's frame,
    // m, scale 1) of its vertices within ContactBand of its lowest one, the parts it stands on (a machine's wheel bottoms);
    // an axis they span less than ContactLeastSpan of the mesh on takes the mesh's bounds on it. And its overhang points:
    // beyond the rectangle, in each of the eight directions round it (ahead, behind, the sides, the corners), the lowest
    // vertex there (the parts that would dip into a slope the wheels have not reached). A general rule over the file's
    // vertices, never a unit id or a per-type number.
    private static Vector4 ContactsOf(string path, Vector3[] verts, Aabb bounds, out Vector3[] overhang)
    {
        if (ContactCache.TryGetValue(path, out var known))
        {
            overhang = known.Overhang;
            return known.Rect;
        }
        ContactReads++;
        float lowest = float.MaxValue;
        foreach (Vector3 v in verts) lowest = Math.Min(lowest, v.Y);
        float x0 = float.MaxValue, x1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue;
        foreach (Vector3 p in verts)
            {
                if (p.Y > lowest + ContactBand) continue;
                (x0, x1, z0, z1) = (Math.Min(x0, p.X), Math.Max(x1, p.X), Math.Min(z0, p.Z), Math.Max(z1, p.Z));
            }
        if (!(x1 - x0 >= ContactLeastSpan * bounds.Size.X)) (x0, x1) = (bounds.Position.X, bounds.End.X);
        if (!(z1 - z0 >= ContactLeastSpan * bounds.Size.Z)) (z0, z1) = (bounds.Position.Z, bounds.End.Z);
        var rect = new Vector4(x0, x1, z0, z1);
        // Each of the eight regions round the rectangle split in two by the distance out from it (the near and the far half of
        // the mesh's reach there): per part the lowest vertex, of those within ContactBand of it the farthest out.
        float reachX = Math.Max(x0 - bounds.Position.X, bounds.End.X - x1), reachZ = Math.Max(z0 - bounds.Position.Z, bounds.End.Z - z1);
        float reach = Math.Max(Math.Max(reachX, reachZ), 1e-6f);
        var low = new Vector3[18];
        var lowOut = new float[18];
        var have = new bool[18];
        for (int pass = 0; pass < 2; pass++)
                foreach (Vector3 p in verts)
                {
                    int ix = p.X < x0 ? 0 : p.X > x1 ? 2 : 1, iz = p.Z < z0 ? 0 : p.Z > z1 ? 2 : 1;
                    if (ix == 1 && iz == 1) continue;
                    float outward = Math.Max(Math.Max(x0 - p.X, p.X - x1), Math.Max(z0 - p.Z, p.Z - z1));
                    int k = (iz * 3 + ix) * 2 + (outward > reach / 2f ? 1 : 0);
                    if (pass == 0)
                    {
                        if (have[k] && p.Y >= low[k].Y) continue;
                        (low[k], lowOut[k], have[k]) = (p, outward, true);
                    }
                    else if (p.Y <= low[k].Y + ContactBand && outward > lowOut[k])
                        (low[k], lowOut[k]) = (new Vector3(p.X, low[k].Y, p.Z), outward);
                }
        // A part ahead, behind or to a side is sampled across the rectangle's whole width there (its two edges and its middle):
        // a wheel's rim at one side may stand over a ramp the side's own sample is walled off from.
        // A part higher over the ground than OverhangSlope times its distance out from the rectangle can never dip into it
        // (no slope under it rises that fast against the plane) and is not read; the same point twice is read once.
        var list = new List<Vector3>();
        for (int k = 0; k < low.Length; k++)
        {
            if (!have[k]) continue;
            int region = k / 2, ix = region % 3, iz = region / 3;
            Vector3 p = low[k];
            float dx = Math.Max(Math.Max(x0 - p.X, p.X - x1), 0f), dz = Math.Max(Math.Max(z0 - p.Z, p.Z - z1), 0f);
            if (p.Y - lowest >= OverhangSlope * MathF.Sqrt(dx * dx + dz * dz)) continue;
            if (ix == 1) foreach (float x in new[] { x0, (x0 + x1) / 2f, x1 }) AddOnce(list, new Vector3(x, p.Y, p.Z));
            else if (iz == 1) foreach (float z in new[] { z0, (z0 + z1) / 2f, z1 }) AddOnce(list, new Vector3(p.X, p.Y, z));
            else AddOnce(list, p);
        }
        overhang = list.ToArray();
        ContactCache[path] = (rect, overhang);
        return rect;
    }

    // M6-V35: every vertex of every mesh of a rigid model at rest, in the model's frame (the body's first, then each part's in
    // node order), and their bounds.
    private static Vector3[] RigidVertices(Node probe, out Aabb bounds)
    {
        var all = new List<Vector3>();
        foreach (Node n in probe.FindChildren("*", "MeshInstance3D", true, false))
        {
            Mesh? mesh = ((MeshInstance3D)n).Mesh;
            if (mesh == null) continue;
            Transform3D toRoot = Transform3D.Identity;
            for (Node? x = n; x != null && x != probe; x = x.GetParent())
                if (x is Node3D n3) toRoot = n3.Transform * toRoot;
            for (int s = 0; s < mesh.GetSurfaceCount(); s++)
                foreach (Vector3 v in mesh.SurfaceGetArrays(s)[(int)Mesh.ArrayType.Vertex].AsVector3Array()) all.Add(toRoot * v);
        }
        bounds = default;
        for (int i = 0; i < all.Count; i++) bounds = i == 0 ? new Aabb(all[i], Vector3.Zero) : bounds.Expand(all[i]);
        return all.ToArray();
    }

    // M6-V35: the moving parts in the body's extras (PartsKey: node name -> {motion, axis, degrees, parent}), found as nodes of
    // the model. Without them (or when they don't match the file's nodes: one warning a file) the other meshes, if any, still
    // take the team material and nothing moves.
    private static Parts? ReadParts(Node probe, MeshInstance3D body, Godot.Collections.Dictionary? extras, string path)
    {
        var meshes = new List<NodePath>();
        foreach (Node n in probe.FindChildren("*", "MeshInstance3D", true, false))
            if (n != body) meshes.Add(probe.GetPathTo(n));
        if (extras == null || !extras.TryGetValue(PartsKey, out Variant v) || v.Obj is not Godot.Collections.Dictionary parts)
            return meshes.Count == 0 ? null : new Parts { Meshes = meshes.ToArray() };
        Node3D? swing = null, shot = null, hang = null, ropes = null;
        Vector3 axis = Vector3.Zero, hangAxis = Vector3.Zero;
        float radians = 0f, hangRadians = 0f, length = 0f;
        bool bad = false;
        foreach (var (key, value) in parts)
        {
            if (value.Obj is not Godot.Collections.Dictionary part || !part.TryGetValue("motion", out Variant m)) continue;
            if (probe.FindChild(key.AsString(), true, false) is not Node3D node) continue;
            string motion = m.AsString();
            if ((motion == "swing" || motion == "hang") && ReadTurn(part, out Vector3 ax, out float rad))
            {
                if (motion == "swing") (swing, axis, radians) = (node, ax, rad);
                else
                {
                    (hang, hangAxis, hangRadians) = (node, ax, rad);
                    // M6-V36: the ropes' length, and the node the ropes are drawn in (none: a hang with no ropes drawn).
                    length = part.TryGetValue("length", out Variant len) ? (float)len.AsDouble() : float.NaN;
                    if (part.TryGetValue("ropes", out Variant r))
                    {
                        ropes = probe.FindChild(r.AsString(), true, false) as Node3D;
                        bad |= ropes == null;
                    }
                }
            }
            else if (motion == "shot") shot = node;
            else bad = true;
        }
        // M6-V36: a swing or a hang (or both), each with a finite turn; a hang's ropes a positive length; a shot rides the swing.
        bad |= swing == null && hang == null;
        bad |= swing != null && !(axis.IsFinite() && axis != Vector3.Zero && float.IsFinite(radians));
        bad |= hang != null && !(hangAxis.IsFinite() && hangAxis != Vector3.Zero && float.IsFinite(hangRadians) && float.IsFinite(length) && length > 0f);
        bad |= shot != null && (swing == null || shot.GetParent() != swing);
        if (bad)
        {
            if (PartsWarned.Add(path)) GD.PushWarning($"Unit model {path}: its moving parts don't match its nodes; drawn still.");
            return new Parts { Meshes = meshes.ToArray() };
        }
        return new Parts
        {
            Swing = swing == null ? null : probe.GetPathTo(swing),
            SwingRest = swing?.Transform ?? Transform3D.Identity,
            SwingParentToModel = swing == null ? Transform3D.Identity : ParentToModel(probe, swing),
            SwingAxis = axis,
            SwingRadians = radians,
            Shot = shot == null ? null : probe.GetPathTo(shot),
            ShotOrigin = shot?.Transform.Origin ?? Vector3.Zero,
            Hang = hang == null ? null : probe.GetPathTo(hang),
            HangRest = hang?.Transform ?? Transform3D.Identity,
            HangParentToModel = hang == null ? Transform3D.Identity : ParentToModel(probe, hang),
            HangAxis = hangAxis,
            HangRadians = hangRadians,
            HangLength = hang == null ? 0f : length,
            Ropes = ropes == null ? null : probe.GetPathTo(ropes),
            RopesRest = ropes?.Transform ?? Transform3D.Identity,
            Meshes = meshes.ToArray(),
        };
    }

    // M6-V36: the body's mesh with the hang and its ropes added at rest, in the body's frame: what the wreck of a machine
    // with a hung part draws (a swing is thrown clear and left out, M6-V35). Made once per file per Bind.
    private static Mesh WithHangAtRest(Node probe, MeshInstance3D body, Parts parts)
    {
        var st = new SurfaceTool();
        for (int s = 0; s < body.Mesh.GetSurfaceCount(); s++) st.AppendFrom(body.Mesh, s, Transform3D.Identity);
        Transform3D bodyToModel = ParentToModel(probe, body) * body.Transform;
        foreach (NodePath? p in new[] { parts.Hang, parts.Ropes })
        {
            if (p == null || probe.GetNodeOrNull<MeshInstance3D>(p) is not MeshInstance3D mi || mi.Mesh == null) continue;
            Transform3D toBody = bodyToModel.AffineInverse() * ParentToModel(probe, mi) * mi.Transform;
            for (int s = 0; s < mi.Mesh.GetSurfaceCount(); s++) st.AppendFrom(mi.Mesh, s, toBody);
        }
        return st.Commit();
    }

    // A swing's or hang's extras: its axis (normalized) and its turn in radians; false when either is missing.
    private static bool ReadTurn(Godot.Collections.Dictionary part, out Vector3 axis, out float radians)
    {
        axis = Vector3.Zero;
        radians = 0f;
        if (!part.TryGetValue("axis", out Variant a) || a.Obj is not Godot.Collections.Array ax || ax.Count != 3 || !part.TryGetValue("degrees", out Variant d)) return false;
        axis = new Vector3((float)ax[0].AsDouble(), (float)ax[1].AsDouble(), (float)ax[2].AsDouble()).Normalized();
        radians = Mathf.DegToRad((float)d.AsDouble());
        return true;
    }

    // A node's parent's transform in the model's frame (the probe's).
    private static Transform3D ParentToModel(Node probe, Node node)
    {
        Transform3D parentToModel = Transform3D.Identity;
        for (Node? x = node.GetParent(); x != null && x != probe; x = x.GetParent())
            if (x is Node3D n3) parentToModel = n3.Transform * parentToModel;
        return parentToModel;
    }

    private static readonly HashSet<string> PartsWarned = new();

    /// <summary>The name of the glTF extras key that holds a model's clip map (M6-V21, tools/art/build_unit.py).</summary>
    public const string ClipMapKey = "clips";

    // The imported glTF extras of the first node that has them (the armature's: the builder writes no other extras), or null.
    internal static Godot.Collections.Dictionary? ReadExtras(Node root)
    {
        Node? holder = root.HasMeta("extras") ? root : null;
        if (holder == null)
            foreach (Node n in root.FindChildren("*", "", true, false))
                if (n.HasMeta("extras")) { holder = n; break; }
        return holder?.GetMeta("extras").Obj as Godot.Collections.Dictionary;
    }

    // The clip map in the extras; a file without one, or an entry that is not a string, keeps the state's own name.
    private static string[] ReadClipMap(Godot.Collections.Dictionary? extras)
    {
        var map = new string[ClipNames.Length];
        for (int c = 0; c < map.Length; c++) map[c] = ClipNames[c];
        if (extras == null || !extras.TryGetValue(ClipMapKey, out Variant clipsVar) || clipsVar.Obj is not Godot.Collections.Dictionary clips) return map;
        for (int c = 0; c < map.Length; c++)
            if (clips.TryGetValue(ClipNames[c].ToString(), out Variant v) && v.VariantType == Variant.Type.String) map[c] = v.AsString();
        return map;
    }

    // The one-shot marks in the extras (state name -> release share in (0, 1)); anything else leaves the clip looping.
    private static void ReadOneShot(Godot.Collections.Dictionary? extras, float[] oneShot)
    {
        if (extras == null || !extras.TryGetValue(OneShotKey, out Variant v) || v.Obj is not Godot.Collections.Dictionary marks) return;
        for (int c = 0; c < oneShot.Length; c++)
            if (marks.TryGetValue(ClipNames[c].ToString(), out Variant r) && r.VariantType is Variant.Type.Float or Variant.Type.Int)
            {
                float share = (float)r.AsDouble();
                if (share > 0f && share < 1f) oneShot[c] = share;
            }
    }

    /// <summary>The name of the glTF extras key that holds a model's atlas layout (M6-V24, tools/art/build_unit.py).</summary>
    public const string AtlasKey = "atlas";

    /// <summary>The name of the atlas tile that holds the props' flat colours (M6-V24).</summary>
    public const string PropsTile = "props";

    /// <summary>A model's atlas layout (M6-V24): its grid of tiles and which tile holds what (a role texture or the props' colours).</summary>
    public sealed class Atlas
    {
        /// <summary>Columns and rows of equal tiles.</summary>
        public Vector2I Grid { get; init; }

        /// <summary>Tile name (<c>team</c>, <c>outfit</c>, <c>skin</c>, <c>head</c>, <c>hair</c>, <see cref="PropsTile"/>) to its column and row from the top-left.</summary>
        public Dictionary<string, Vector2I> Tiles { get; init; } = new();

        /// <summary>Tile <paramref name="name"/>'s rectangle in UV space (u right, v down, as imported), or an empty one when the atlas has no such tile.</summary>
        public Rect2 TileRect(string name) =>
            Tiles.TryGetValue(name, out Vector2I t) ? new Rect2((float)t.X / Grid.X, (float)t.Y / Grid.Y, 1f / Grid.X, 1f / Grid.Y) : new Rect2();

        /// <summary>The name of the tile UV <paramref name="uv"/> lies in, or "" when no named tile holds it (tests and tools: a face's role).</summary>
        public string TileAt(Vector2 uv)
        {
            var cell = new Vector2I((int)Math.Floor(uv.X * Grid.X), (int)Math.Floor(uv.Y * Grid.Y));
            foreach (KeyValuePair<string, Vector2I> tile in Tiles)
                if (tile.Value == cell) return tile.Key;
            return "";
        }

        /// <summary>Whether UV <paramref name="uv"/> reads a prop's own colour (the <see cref="PropsTile"/>): a figure measured without its props skips those vertices.</summary>
        public bool IsProp(Vector2 uv) => TileAt(uv) == PropsTile;
    }

    // The atlas layout in the extras ({grid: [c, r], tiles: {name: [c, r]}}), or null for a file from before M6-V24.
    internal static Atlas? ReadAtlas(Godot.Collections.Dictionary? extras)
    {
        if (extras == null || !extras.TryGetValue(AtlasKey, out Variant atlasVar) || atlasVar.Obj is not Godot.Collections.Dictionary atlas) return null;
        if (!atlas.TryGetValue("grid", out Variant gridVar) || gridVar.Obj is not Godot.Collections.Array grid || grid.Count != 2) return null;
        var result = new Atlas { Grid = new Vector2I(Math.Max(1, grid[0].AsInt32()), Math.Max(1, grid[1].AsInt32())) };
        if (atlas.TryGetValue("tiles", out Variant tilesVar) && tilesVar.Obj is Godot.Collections.Dictionary tiles)
            foreach (var (key, value) in tiles)
                if (value.Obj is Godot.Collections.Array cr && cr.Count == 2) result.Tiles[key.AsString()] = new Vector2I(cr[0].AsInt32(), cr[1].AsInt32());
        return result;
    }

    /// <summary>"No team material" warnings printed since the program started (a test counter: one per file per run, BUG-1322).</summary>
    public static int NoTeamWarnings { get; private set; }

    private static void LoadLibrary()
    {
        if (_libraryTried) return;
        _libraryTried = true;
        string? why = Problem(LibraryPath);
        if (why == null) _library = ResourceLoader.Load<AnimationLibrary>(LibraryPath);
        if (_library == null)
        {
            GD.PushWarning($"Animation library {LibraryPath} {why ?? "did not load"}: unit models stand still.");
            return;
        }
        _clipLength = new float[ClipNames.Length];
        for (int c = 0; c < ClipNames.Length; c++)
            if (_library.HasAnimation(ClipNames[c])) _clipLength[c] = (float)_library.GetAnimation(ClipNames[c]).Length;
    }
}
