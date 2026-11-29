using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using Godot;
using Rts.Sim;
using Rts.Sim.Commands;
using Rts.Sim.Data;
using Rts.Sim.Entities;
using Rts.Sim.Map;
using Rts.Sim.ViewApi;
using NVector2 = System.Numerics.Vector2;

namespace Rts.Game.Tests;

/// <summary>
/// QA (M6-V34, BUG-1955): attacks on the rigid-model slope tilt (<see cref="UnitViews.GroundPlane"/>) the developer's
/// <c>RigidSlopeTest</c> does not cover. Rigid types come from the manifest's <c>rigidModels</c> (no unit id literal).
/// </summary>
/// <remarks>
/// Headless, in the scene loop: <c>&amp; $env:GODOT --headless --path game res://tests/QaM6V34Test.tscn</c>; prints "QA M6-V34 TEST
/// PASS" or FAIL lines. Rows (seed-1 map, every rigid type):
/// <list type="bullet">
/// <item>(S) sweep over every ramp on the map: positions along its axis from 3 m below to 3 m above it (0.25 m a step), five
/// offsets across it, four facings (up, down, across, 45 degrees): the transform is finite, never upside down or steeper than
/// the map's steepest ramp cell (+0.5 deg), the front is within 0.05 deg of the sim facing, the slot's node is a pure yaw, the
/// slot has no AnimationPlayer. M6-VH11 (BUG-1957, was KNOWN up to 0.39 m): how deep any mesh vertex sinks under the ground
/// joined to the centre is at most 0.20 m, no placement sinks more than 0.05 m deeper than M6-V34's rule drew it (the outline's
/// corners, no crest share), the lowest vertex floats at most 0.30 m, and within 1 m of a ramp's middle (centre line) each
/// contact point is within 0.05 m of the ground; the level base's sink is printed beside them.</item>
/// <item>(F) off the ramps nothing tilts: every open cell of the map, at its centre and 0.9 m toward each side, eight facings,
/// with no ramp cell within reach of the footprint: <see cref="UnitViews.GroundPlane"/> is exactly zero (every plateau edge and
/// cliff foot on the map, not one of each).</item>
/// <item>(J) no jump: 1 cm steps across and along every ramp at four facings, driving along the machine's own facing every 15
/// degrees through every ramp at five offsets, and turning on the spot 1 degree a step: the rule's plane's change per step,
/// measured (it still pops where a corner's line passes a wall cell's vertex), failed at 10 degrees (a flip) or 2 in a 1
/// degree turn. M6-VH11 (BUG-1956, was KNOWN): the shown tilt (the rule's plane eased, <see cref="UnitViews.EaseTilt"/>) driven
/// at the data speed with 1 / 60 s frames, every 15 degrees through every ramp at five offsets and across each ramp: under 1.5
/// degrees a frame at game speed 1 (measured at the setup's fastest speed); and BUG-1956's four worst points driven through
/// by the real view (ticked, three frames a tick): under 1.5 degrees a frame.</item>
/// <item>(Z) fuzz: 50,000 seeded random points over and beyond the map (border cells and off the map included) at random
/// facings: the plane is finite and within the steepest-ramp bound.</item>
/// <item>(P) standing still on a ramp with the game paused: 200 syncs at random alphas and frame deltas move the model by
/// under 1e-3 degree and 0.1 mm (no jitter between two tilts; the interpolation's last-bit wobble, which the node shows too,
/// is allowed).</item>
/// <item>(B) border: a machine stood on the map's four corners and its edges' middles (and exactly on the far edge) is drawn
/// finite.</item>
/// <item>(C) data scale 1.5 on a forged data copy: on the first open ramp's middle facing along, across and at 45 degrees
/// every footprint corner within 0.05 m of the ground; on the ramp a 40-strong crowd of each rigid type has no animation
/// player and finite transforms.</item>
/// </list>
/// </remarks>
public partial class QaM6V34Test : Node
{
    private const string Tag = "QA M6-V34 TEST";
    private const float CornerTolerance = 0.05f;
    /// <summary>The deepest any mesh vertex may sink into the ground joined to the centre over the (S) sweep (M6-VH11, BUG-1957).</summary>
    private const float SinkBound = 0.20f;

    private readonly List<string> _failures = new();
    private GameData _data = null!;
    private int[] _rigid = Array.Empty<int>();
    private float _steepestAnyCorner;
    private Match _match = null!;
    private Simulation _sim = null!;
    private UnitViews _units = null!;

    private World W => _sim.World;
    private UnitStore U => _sim.World.Units;

    public override async void _Ready()
    {
        UnitViews.UseModels = true;
        UnitModels.ModelRoot = "res://assets/models/";
        string? forged = null;
        try
        {
            await Frames(1);
            string dataDir = ProjectSettings.GlobalizePath("res://data");
            DataLoadResult loaded = DataLoader.LoadAll(dataDir);
            if (!loaded.Ok) throw new InvalidOperationException("data failed to load");
            _data = loaded.Data!;
            JsonNode manifest = JsonNode.Parse(File.ReadAllText(Path.Combine(ProjectSettings.GlobalizePath("res://"), "..", "tools", "asset-manifest.json")))!;
            var ids = new List<string>();
            foreach (JsonNode? e in manifest["rigidModels"]?.AsArray() ?? new JsonArray()) ids.Add((string)e!["id"]!);
            _rigid = TypesOf(ids);
            if (Check(_rigid.Length >= 2, $"want at least two rigidModels entries, got {_rigid.Length}"))
            {
                StartMatch(_data);
                float steepest = SteepestRampDeg();
                GD.Print(string.Create(CultureInfo.InvariantCulture, $"map: steepest ramp cell {steepest:F2} deg"));
                foreach (int type in _rigid) SweepRows(type, steepest);
                foreach (int type in _rigid) FlatRows(type);
                foreach (int type in _rigid) ContinuityRows(type);
                // M6-VH11 (BUG-1956): the shown tilt frame to frame at game speed 1 (checked) and at the setup's fastest
                // speed (measured, criterion 4), then BUG-1956's four worst points through the real view.
                double fastest = 0;
                foreach (double s in SkirmishSetup.GameSpeeds) fastest = Math.Max(fastest, s);
                foreach (int type in _rigid) DriveRows(type, 1f, true);
                foreach (int type in _rigid) DriveRows(type, (float)fastest, false);
                WorstPointRows();
                FuzzRows(steepest);
                PausedRows();
                BorderRows();
                await EndMatch();

                // (C) a forged data copy with every rigid type at scale 1.5.
                forged = Path.Combine(Path.GetTempPath(), $"qa-m6v34-data-{System.Environment.ProcessId}");
                CopyDir(dataDir, forged);
                int patched = ForgeScale(forged, ids, 1.5f);
                DataLoadResult big = DataLoader.LoadAll(forged);
                if (Check(big.Ok && patched == ids.Count, $"(C) forged data: loaded {big.Ok}, {patched} of {ids.Count} entries patched"))
                {
                    _data = big.Data!;
                    _rigid = TypesOf(ids);
                    StartMatch(_data);
                    foreach (int type in _rigid) ScaleRows(type);
                    CrowdRows();
                    await EndMatch();
                }
            }
        }
        catch (Exception ex)
        {
            _failures.Add($"exception: {ex}");
        }
        finally
        {
            if (forged != null && Directory.Exists(forged)) Directory.Delete(forged, true);
        }
        foreach (string f in _failures) GD.Print($"{Tag} FAIL: {f}");
        if (_failures.Count == 0) GD.Print($"{Tag} PASS");
        SceneExit.Quit(this, _failures.Count == 0 ? 0 : 1);
    }

    private int[] TypesOf(List<string> ids)
    {
        var list = new List<int>();
        foreach (string id in ids)
        {
            int t = _data.FindUnit(id);
            if (Check(t >= 0, $"rigidModels entry {id} is not a unit type")) list.Add(t);
        }
        return list.ToArray();
    }

    // The steepest ground under any ramp cell (deg), from the cells' own corners.
    private float SteepestRampDeg()
    {
        Heightmap hm = W.Heightmap;
        Span<float> c = stackalloc float[4];
        float worst = 0f;
        for (int y = 0; y < hm.Height; y++)
            for (int x = 0; x < hm.Width; x++)
            {
                if (!hm.IsRamp(x, y)) continue;
                TerrainHeight.CellCorners(hm, x, y, c);
                float sx = Math.Abs(c[1] - c[0]) / MapConstants.CellSize, sy = Math.Abs(c[2] - c[0]) / MapConstants.CellSize;
                worst = Math.Max(worst, MathF.Atan(MathF.Sqrt(sx * sx + sy * sy)) * 180f / MathF.PI);
                // M6-VH11, measured: the steepest at any of the cell's four corners (its surface is bilinear).
                float sx2 = Math.Abs(c[3] - c[2]) / MapConstants.CellSize, sy2 = Math.Abs(c[3] - c[1]) / MapConstants.CellSize;
                foreach ((float a, float b) in new[] { (sx, sy2), (sx2, sy), (sx2, sy2) })
                    _steepestAnyCorner = Math.Max(_steepestAnyCorner, MathF.Atan(MathF.Sqrt(a * a + b * b)) * 180f / MathF.PI);
            }
        GD.Print(string.Create(CultureInfo.InvariantCulture, $"map: steepest ground at any ramp cell corner {_steepestAnyCorner:F2} deg (measured)"));
        return worst;
    }

    // M6-VH11: the footprint the view tilts on, its contact rectangle (the wheels' bottoms) times the data scale.
    private Vector4 Footprint(int type) => _units.TiltFootprint(type);

    // M6-V34's footprint, the mesh's whole ground plan times the data scale ("today's" rule for (S)'s no-deeper clause).
    private Vector4 OutlineFootprint(int type)
    {
        Aabb box = _units.Models!.MeshBounds(type);
        float s = _data.Units[type].Scale;
        return new Vector4(box.Position.X * s, box.End.X * s, box.Position.Z * s, box.End.Z * s);
    }

    // ---- (S) every ramp swept ----

    private void SweepRows(int type, float steepest)
    {
        string id = _data.Units[type].Key;
        Heightmap hm = W.Heightmap;
        NavGrid g = W.NavGrid;
        int slot = SpawnUnit(0, type, FirstOpen());
        if (!Check(slot >= 0, $"(S) {id}: no spawn")) return;
        _units.Sync(W, 1f); // the slot's node and model are made on its first sync
        Vector3[] verts = MeshVertices(slot);
        GD.Print($"(S) {id}: contact rectangle {_units.Models!.Contacts(type)} (scale 1), mesh bounds {_units.Models.MeshBounds(type)}, overhang points {string.Join(" ", _units.Models.Overhang(type))}");
        // M6-VH11: today's rule (M6-V34: the outline's corners, no crest share) per placement, for the no-deeper clause; the
        // contact points (the contact rectangle's corners at the lowest vertex) for the mid-ramp clause.
        Vector4 outline = OutlineFootprint(type), contact = Footprint(type);
        float s = _data.Units[type].Scale, lowY = _units.Models!.MeshBounds(type).Position.Y * s;
        float worstDeeper = 0f, worstContact = 0f, worstMiddle = 0f;
        string deeperAt = "", contactAt = "", middleAt = "";
        var seen = new HashSet<int>();
        int ramps = 0, placements = 0, bad = 0;
        float worstTilt = 0f, worstHeading = 0f, worstSink = 0f, worstBaseSink = 0f, worstGrowth = 0f, worstMidSink = 0f;
        string growthAt = "", sinkAt = "", hoverAt = "", midAt = "";
        float worstHover = 0f, worstBaseHover = 0f;
        for (int cy = 0; cy < hm.Height; cy++)
            for (int cx = 0; cx < hm.Width; cx++)
            {
                if (!hm.IsRamp(cx, cy) || !seen.Add(cy * hm.Width + cx)) continue;
                (int minX, int maxX, int minY, int maxY) = Flood(cx, cy, seen);
                (NVector2 mid, NVector2 up, float half, float width) = RampShape(minX, maxX, minY, maxY);
                if (half <= 0f) continue;
                ramps++;
                NVector2 across = new(-up.Y, up.X);
                float axis = MathF.Atan2(up.Y, up.X);
                for (float a = -(half + 3f); a <= half + 3f; a += 0.25f)
                    for (int k = -2; k <= 2; k++)
                    {
                        NVector2 at = mid + up * a + across * (k * width / 5f);
                        if (!g.WorldToCell(at, out int px, out int py) || !g.IsPassable(px, py)) continue;
                        bool allOnRamp = Math.Abs(a) <= half - 1.6f;
                        foreach (float facing in new[] { axis, axis + MathF.PI, axis + MathF.PI / 2f, axis + MathF.PI / 4f })
                        {
                            Place(slot, at, facing);
                            _units.Sync(W, 1f);
                            placements++;
                            Node3D model = _units.ModelOf(slot)!;
                            MeshInstance3D view = _units.ViewOf(slot)!;
                            Transform3D gt = model.GlobalTransform;
                            Vector3 upv = gt.Basis.Y.Normalized();
                            float tilt = Mathf.RadToDeg(upv.AngleTo(Vector3.Up));
                            Vector3 front = -gt.Basis.Z;
                            front.Y = 0f;
                            float heading = Mathf.RadToDeg(front.Normalized().AngleTo(new Vector3(MathF.Cos(facing), 0f, MathF.Sin(facing))));
                            bool finite = float.IsFinite(gt.Origin.X) && float.IsFinite(gt.Origin.Y) && float.IsFinite(gt.Origin.Z) && float.IsFinite(upv.Y);
                            bool yawOnly = view.Transform.Basis == new Basis(Vector3.Up, UnitViews.Yaw(facing));
                            bool noAnim = _units.AnimatorOf(slot) == null;
                            if (!finite || upv.Y <= 0f || tilt > steepest + 0.5f || heading > 0.05f || !yawOnly || !noAnim)
                            {
                                if (bad++ < 5)
                                    _failures.Add(string.Create(CultureInfo.InvariantCulture,
                                        $"(S) {id} at ({at.X:F2}, {at.Y:F2}) facing {Mathf.RadToDeg(facing):F0}: finite {finite}, up.y {upv.Y:F3}, tilt {tilt:F2} deg (bound {steepest + 0.5f:F2}), heading {heading:F3} deg, node a yaw {yawOnly}, no animation player {noAnim}"));
                            }
                            worstTilt = Math.Max(worstTilt, tilt);
                            worstHeading = Math.Max(worstHeading, heading);
                            // Sink: tilted and the base (the node's transform times the base model transform).
                            Transform3D baseT = view.GlobalTransform * BaseTransform(type);
                            (float sink, float hover) = Gaps(verts, gt, at);
                            (float baseSink, float baseHover) = Gaps(verts, baseT, at);
                            if (hover > worstHover) { worstHover = hover; hoverAt = string.Create(CultureInfo.InvariantCulture, $"{a:F2} m along, facing {Mathf.RadToDeg(facing - axis):F0} deg off up (base {baseHover:F3})"); }
                            worstBaseHover = Math.Max(worstBaseHover, baseHover);
                            if (allOnRamp && k == 0 && sink > worstMidSink) midAt = string.Create(CultureInfo.InvariantCulture, $"({at.X:F2}, {at.Y:F2}) {a:F2} m along a ramp of half length {half:F1}, facing {Mathf.RadToDeg(facing - axis):F0} deg off up (base {baseSink:F3})");
                            if (sink > worstSink) { worstSink = sink; sinkAt = string.Create(CultureInfo.InvariantCulture, $"({at.X:F2}, {at.Y:F2}) {a:F2} m along a ramp of half length {half:F1}, facing {Mathf.RadToDeg(facing - axis):F0} deg off up"); }
                            worstBaseSink = Math.Max(worstBaseSink, baseSink);
                            if (allOnRamp && k == 0) worstMidSink = Math.Max(worstMidSink, sink);
                            if (sink - baseSink > worstGrowth) { worstGrowth = sink - baseSink; growthAt = string.Create(CultureInfo.InvariantCulture, $"({at.X:F2}, {at.Y:F2}) {a:F2} m along, facing {Mathf.RadToDeg(facing - axis):F0} deg off up (tilted {sink:F3}, base {baseSink:F3})"); }
                            // Today's (M6-V34) drawing of the same placement.
                            var yawB = new Basis(Vector3.Up, UnitViews.Yaw(facing));
                            Vector3 groundAt = new(at.X, TerrainHeight.At(hm, at.X, at.Y), at.Y);
                            Vector3 old = UnitViews.GroundPlane(hm, groundAt, yawB, outline, 0f);
                            Basis oldBasis = old.X == 0f && old.Y == 0f ? Basis.Identity : UnitViews.TiltBasis(old.X, old.Y);
                            Transform3D oldT = view.GlobalTransform * new Transform3D(oldBasis.Scaled(new Vector3(s, s, s)), new Vector3(0f, old.Z - UnitViews.DrawnHeight(_data.Units[type]) / 2f, 0f));
                            float oldSink = Gaps(verts, oldT, at).Sink;
                            if (sink - oldSink > worstDeeper) { worstDeeper = sink - oldSink; deeperAt = string.Create(CultureInfo.InvariantCulture, $"({at.X:F2}, {at.Y:F2}) {a:F2} m along, facing {Mathf.RadToDeg(facing - axis):F0} deg off up (now {sink:F3}, M6-V34 {oldSink:F3}; drawn plane {_units.ShownTilt(slot)}, M6-V34's {old}; deepest vertex {DeepestVertex(verts, gt, at)})"); }
                            if (allOnRamp && k == 0)
                            {
                                // The contact points on a ramp's middle: each contact corner against the ground under it.
                                foreach ((float x, float z) in new[] { (contact.X, contact.Z), (contact.Y, contact.Z), (contact.X, contact.W), (contact.Y, contact.W) })
                                {
                                    Vector3 c = view.GlobalTransform * (model.Transform * new Vector3(x / s, lowY / s, z / s));
                                    float gap = Math.Abs(c.Y - TerrainHeight.At(hm, c.X, c.Z));
                                    if (gap > worstContact) { worstContact = gap; contactAt = string.Create(CultureInfo.InvariantCulture, $"({at.X:F2}, {at.Y:F2}) {a:F2} m along, facing {Mathf.RadToDeg(facing - axis):F0} deg off up"); }
                                    if (Math.Abs(a) <= 1f && gap > worstMiddle) { worstMiddle = gap; middleAt = string.Create(CultureInfo.InvariantCulture, $"({at.X:F2}, {at.Y:F2}) {a:F2} m along, facing {Mathf.RadToDeg(facing - axis):F0} deg off up"); }
                                }
                            }
                        }
                    }
            }
        GD.Print(string.Create(CultureInfo.InvariantCulture,
            $"(S) {id}: {ramps} ramps, {placements} placements, {bad} bad; steepest tilt {worstTilt:F2} deg (map's steepest ramp cell {steepest:F2}); worst heading {worstHeading:F4} deg; deepest vertex sink tilted {worstSink:F3} m at {sinkAt}; base (level) {worstBaseSink:F3} m; mid-ramp centre line {worstMidSink:F3} m at {midAt}; worst growth over the base {worstGrowth:F3} m at {growthAt}; floats at most {worstHover:F3} m over the joined ground at {hoverAt}, base {worstBaseHover:F3} m"));
        GD.Print(string.Create(CultureInfo.InvariantCulture,
            $"(S) {id}: against M6-V34's rule (the outline's corners) the most any placement now sinks deeper is {worstDeeper:F3} m at {deeperAt}; on the centre line all on the ramp the contact points are at most {worstContact:F3} m off the ground at {contactAt}, within 1 m of its middle {worstMiddle:F3} m at {middleAt}"));
        Check(ramps > 0 && placements > 100, $"(S) {id}: only {ramps} ramps / {placements} placements");
        // M6-VH11 (BUG-1957): the machine sits on its contact points (the wheels), the crest's error shared; the bounds of the
        // brief's criterion 5 (M6-V34: 0.393 m Ram, 0.243 m Catapult; floats 0.152 / 0.137).
        Check(worstSink <= SinkBound, $"(S) {id}: a vertex sinks {worstSink} m under the ground at {sinkAt} (bound {SinkBound})");
        Check(worstDeeper <= 0.05f, $"(S) {id}: a placement sinks {worstDeeper} m deeper than M6-V34 drew it at {deeperAt} (bound 0.05)");
        Check(worstHover <= 0.30f, $"(S) {id}: floats {worstHover} m over the ground at {hoverAt} (bound 0.30)");
        Check(worstMiddle <= CornerTolerance, $"(S) {id}: mid-ramp a contact point is {worstMiddle} m off the ground at {middleAt} (bound {CornerTolerance})");
        Free(slot);
    }

    // The deepest a vertex of the model (local `verts`, drawn by `xf`) sits under the ground joined to the centre `at`.
    private float Sink(Vector3[] verts, Transform3D xf, NVector2 at) => Gaps(verts, xf, at).Sink;

    // (Sink, Hover): the deepest a vertex sits under the ground joined to the centre, and how high the lowest one floats over
    // it (0 when any touches or sinks).
    private (float Sink, float Hover) Gaps(Vector3[] verts, Transform3D xf, NVector2 at)
    {
        Heightmap hm = W.Heightmap;
        float worst = 0f, lowest = float.MaxValue;
        foreach (Vector3 v in verts)
        {
            Vector3 p = xf * v;
            float ground = TerrainHeight.At(hm, p.X, p.Z);
            if (UnitViews.ReachedHeight(hm, at.X, at.Y, p.X, p.Z) != ground) continue; // beyond a wall: the wall's business
            worst = Math.Max(worst, ground - p.Y);
            lowest = Math.Min(lowest, p.Y - ground);
        }
        return (worst, lowest == float.MaxValue ? 0f : Math.Max(0f, lowest));
    }

    // The model-frame vertex that sinks deepest (for the report line).
    private Vector3 DeepestVertex(Vector3[] verts, Transform3D xf, NVector2 at)
    {
        Heightmap hm = W.Heightmap;
        float worst = float.MinValue;
        Vector3 best = Vector3.Zero;
        foreach (Vector3 v in verts)
        {
            Vector3 p = xf * v;
            float ground = TerrainHeight.At(hm, p.X, p.Z);
            if (UnitViews.ReachedHeight(hm, at.X, at.Y, p.X, p.Z) != ground) continue;
            if (ground - p.Y > worst) { worst = ground - p.Y; best = v; }
        }
        return best;
    }

    private Vector3[] MeshVertices(int slot)
    {
        var list = new List<Vector3>();
        Node3D model = _units.ModelOf(slot)!;
        foreach (Node n in model.FindChildren("*", "MeshInstance3D", true, false))
        {
            var mi = (MeshInstance3D)n;
            Transform3D toModel = Transform3D.Identity;
            for (Node? x = mi; x != null && x != model; x = x.GetParent())
                if (x is Node3D n3) toModel = n3.Transform * toModel;
            for (int s = 0; s < mi.Mesh.GetSurfaceCount(); s++)
            {
                var arrays = mi.Mesh.SurfaceGetArrays(s);
                foreach (Vector3 v in arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array()) list.Add(toModel * v);
            }
        }
        return list.ToArray();
    }

    // ---- (F) nothing tilts off the ramps ----

    private void FlatRows(int type)
    {
        string id = _data.Units[type].Key;
        Heightmap hm = W.Heightmap;
        NavGrid g = W.NavGrid;
        Vector4 foot = Footprint(type);
        float reach = MathF.Sqrt(MathF.Max(foot.X * foot.X, foot.Y * foot.Y) + MathF.Max(foot.Z * foot.Z, foot.W * foot.W));
        int cellsReach = (int)MathF.Ceiling((reach + 0.9f) / MapConstants.CellSize) + 1;
        int checkedN = 0, tilted = 0, edges = 0;
        for (int cy = 0; cy < g.Height; cy++)
            for (int cx = 0; cx < g.Width; cx++)
            {
                if (!g.IsPassable(cx, cy)) continue;
                bool nearRamp = false, nearOther = false;
                for (int dy = -cellsReach; dy <= cellsReach && !nearRamp; dy++)
                    for (int dx = -cellsReach; dx <= cellsReach && !nearRamp; dx++)
                    {
                        int x = Math.Clamp(cx + dx, 0, hm.Width - 1), y = Math.Clamp(cy + dy, 0, hm.Height - 1);
                        nearRamp = hm.IsRamp(x, y);
                        nearOther |= hm.LevelAt(x, y) != hm.LevelAt(cx, cy);
                    }
                if (nearRamp) continue;
                if (nearOther) edges++;
                NVector2 c = g.CellCenter(cx, cy);
                foreach (NVector2 off in new[] { NVector2.Zero, new NVector2(0.9f, 0f), new NVector2(-0.9f, 0f), new NVector2(0f, 0.9f), new NVector2(0f, -0.9f) })
                {
                    NVector2 p = c + off;
                    var ground = new Vector3(p.X, TerrainHeight.At(hm, p.X, p.Y), p.Y);
                    for (int f = 0; f < 8; f++)
                    {
                        Vector3 plane = _units.RulePlane(hm, ground, new Basis(Vector3.Up, UnitViews.Yaw(f * MathF.PI / 4f + 0.1f)), type);
                        checkedN++;
                        if (plane != Vector3.Zero && tilted++ < 5)
                            _failures.Add(string.Create(CultureInfo.InvariantCulture, $"(F) {id} at ({p.X:F2}, {p.Y:F2}), no ramp within {cellsReach} cells: tilted {plane}"));
                    }
                }
            }
        GD.Print($"(F) {id}: {checkedN} stands on open ground with no ramp in reach ({edges} cells beside another level: plateau edges and cliff feet), {tilted} tilted");
        Check(edges > 0, $"(F) {id}: no plateau edge or cliff foot checked");
    }

    // ---- (J) no jump: 1 cm steps across and along every ramp, and turning on the spot ----

    private void ContinuityRows(int type)
    {
        string id = _data.Units[type].Key;
        Heightmap hm = W.Heightmap;
        NavGrid g = W.NavGrid;
        Vector4 foot = Footprint(type);
        var seen = new HashSet<int>();
        float worstCm = 0f, worstTurn = 0f;
        NVector2 worstP = default, worstPrev = default;
        float worstDrive = 0f;
        long driveSteps = 0, drivePops = 0;
        string driveAt = "";
        Basis worstYaw = Basis.Identity;
        long steps = 0;
        string cmAt = "", turnAt = "";
        for (int cy = 0; cy < hm.Height; cy++)
            for (int cx = 0; cx < hm.Width; cx++)
            {
                if (!hm.IsRamp(cx, cy) || !seen.Add(cy * hm.Width + cx)) continue;
                (int minX, int maxX, int minY, int maxY) = Flood(cx, cy, seen);
                (NVector2 mid, NVector2 up, float half, float width) = RampShape(minX, maxX, minY, maxY);
                if (half <= 0f) continue;
                NVector2 across = new(-up.Y, up.X);
                float axis = MathF.Atan2(up.Y, up.X);
                foreach (float facing in new[] { axis, axis + MathF.PI / 2f, axis + MathF.PI / 4f, axis + 3f * MathF.PI / 4f })
                {
                    var yaw = new Basis(Vector3.Up, UnitViews.Yaw(facing));
                    // Across the ramp at five places along it, and along it at three places across it.
                    for (int line = 0; line < 8; line++)
                    {
                        NVector2 start, dir;
                        float length;
                        if (line < 5) { start = mid + up * ((line - 2) * (half + 1f) / 2f) - across * (width / 2f + 2f); dir = across; length = width + 4f; }
                        else { start = mid - up * (half + 3f) + across * ((line - 6) * 0.4f * width); dir = up; length = 2f * half + 6f; }
                        Vector3 last = Vector3.Zero;
                        bool have = false;
                        for (float d = 0f; d <= length; d += 0.01f)
                        {
                            NVector2 p = start + dir * d;
                            if (!g.WorldToCell(p, out int px, out int py) || !g.IsPassable(px, py)) { have = false; continue; }
                            var ground = new Vector3(p.X, TerrainHeight.At(hm, p.X, p.Y), p.Y);
                            Vector3 pl = _units.RulePlane(hm, ground, yaw, type);
                            Vector3 n = new Vector3(-pl.X, 1f, -pl.Y).Normalized();
                            if (have)
                            {
                                float deg = Mathf.RadToDeg(n.AngleTo(last));
                                steps++;
                                if (deg > worstCm) { worstCm = deg; worstP = p; worstPrev = p - dir * 0.01f; worstYaw = yaw; cmAt = string.Create(CultureInfo.InvariantCulture, $"({p.X:F2}, {p.Y:F2}) facing {Mathf.RadToDeg(facing - axis):F0} deg off up, {(line < 5 ? "across" : "along")} the ramp"); }
                            }
                            last = n;
                            have = true;
                        }
                    }
                }
                // Driving: lines along the machine's own facing (as a unit moves), every 15 degrees, through the ramp at five
                // offsets, 1 cm a step (M6-VH11: 15, the bug file's count; the rule's plane, measured: criterion 4).
                for (int fdeg = 0; fdeg < 360; fdeg += 15)
                {
                    float facing = fdeg * MathF.PI / 180f;
                    var yaw = new Basis(Vector3.Up, UnitViews.Yaw(facing));
                    var dir = new NVector2(MathF.Cos(facing), MathF.Sin(facing));
                    var side = new NVector2(-dir.Y, dir.X);
                    float length = 2f * half + width + 12f;
                    for (int off = -2; off <= 2; off++) // M6-VH11: five offsets, the bug file's 3.5 M steps
                    {
                        NVector2 start = mid - dir * (length / 2f) + side * (off * width / 5f);
                        Vector3 last = Vector3.Zero;
                        bool have = false;
                        for (float d = 0f; d <= length; d += 0.01f)
                        {
                            NVector2 p = start + dir * d;
                            if (!g.WorldToCell(p, out int px, out int py) || !g.IsPassable(px, py)) { have = false; continue; }
                            var ground = new Vector3(p.X, TerrainHeight.At(hm, p.X, p.Y), p.Y);
                            Vector3 pl = _units.RulePlane(hm, ground, yaw, type);
                            Vector3 n = new Vector3(-pl.X, 1f, -pl.Y).Normalized();
                            if (have)
                            {
                                float deg = Mathf.RadToDeg(n.AngleTo(last));
                                driveSteps++;
                                if (deg > worstDrive) { worstDrive = deg; driveAt = string.Create(CultureInfo.InvariantCulture, $"({p.X:F2}, {p.Y:F2}) driving at {fdeg} deg (ramp up at {Mathf.RadToDeg(axis):F0})"); }
                                if (deg >= 1f) drivePops++;
                            }
                            last = n;
                            have = true;
                        }
                    }
                }
                // Turning on the spot, 1 degree a step, at the ramp's middle, its lips and near its sides.
                foreach (NVector2 at in new[] { mid, mid + up * (half - 0.5f), mid - up * (half - 0.5f), mid + across * (0.35f * width), mid - across * (0.35f * width), mid + up * (half + 0.5f) })
                {
                    if (!g.WorldToCell(at, out int px, out int py) || !g.IsPassable(px, py)) continue;
                    var ground = new Vector3(at.X, TerrainHeight.At(hm, at.X, at.Y), at.Y);
                    Vector3 lastN = Vector3.Zero;
                    for (int k = 0; k <= 360; k++)
                    {
                        float facing = k * MathF.PI / 180f;
                        Vector3 pl = _units.RulePlane(hm, ground, new Basis(Vector3.Up, UnitViews.Yaw(facing)), type);
                        // The model's up in the world: its frame's normal turned by the yaw.
                        Vector3 n = new Basis(Vector3.Up, UnitViews.Yaw(facing)) * new Vector3(-pl.X, 1f, -pl.Y).Normalized();
                        if (k > 0)
                        {
                            float deg = Mathf.RadToDeg(n.AngleTo(lastN));
                            if (deg > worstTurn) { worstTurn = deg; turnAt = string.Create(CultureInfo.InvariantCulture, $"({at.X:F2}, {at.Y:F2}) at facing {k} deg"); }
                        }
                        lastN = n;
                    }
                }
            }
        GD.Print(string.Create(CultureInfo.InvariantCulture,
            $"(J) {id}: {steps} 1 cm steps across and along every ramp: the largest change of tilt {worstCm:F3} deg in 1 cm at {cmAt}; turning on the spot 1 deg a step: the largest change of its up {worstTurn:F3} deg at {turnAt}"));
        GD.Print(string.Create(CultureInfo.InvariantCulture,
            $"(J) {id} the rule's plane (still picture, measured) driving along its facing over every ramp, every 15 deg, 1 cm a step: {driveSteps} steps, {drivePops} of them change the tilt by 1 deg or more; the largest {worstDrive:F3} deg at {driveAt}"));
        foreach (NVector2 q in new[] { worstPrev, worstP })
        {
            var sb = new System.Text.StringBuilder();
            float gy = TerrainHeight.At(hm, q.X, q.Y);
            foreach ((float x, float z) in new[] { (foot.X, foot.Z), (foot.Y, foot.Z), (foot.X, foot.W), (foot.Y, foot.W) })
            {
                Vector3 off = worstYaw.X * x + worstYaw.Z * z;
                float rx = q.X + off.X, rz = q.Y + off.Z;
                sb.Append(string.Create(CultureInfo.InvariantCulture, $" corner ({rx:F3}, {rz:F3}) cell ({(int)(rx / 2f)}, {(int)(rz / 2f)}): reached {UnitViews.ReachedHeight(hm, q.X, q.Y, rx, rz) - gy:F3}, ground there {TerrainHeight.At(hm, rx, rz) - gy:F3};"));
            }
            GD.Print(string.Create(CultureInfo.InvariantCulture, $"(J) {id} worst step detail at ({q.X:F3}, {q.Y:F3}) cell ({(int)(q.X / 2f)}, {(int)(q.Y / 2f)}), ground {gy:F3}, plane {_units.RulePlane(hm, new Vector3(q.X, gy, q.Y), worstYaw, type)}:{sb}"));
        }
        // A flip, not a slope: a machine moves 1 cm in well under a frame, and turning 1 degree on a 31 degree ramp moves its up
        // about 0.5 degree. The rule's plane still pops where a corner's line from the centre passes a wall cell's vertex
        // (BUG-1956's cause, measured above); M6-VH11 eases the shown tilt over it, checked frame by frame in DriveRows. The
        // flip guard (10 deg) on the rule's plane stays.
        Check(worstCm < 10f, $"(J) {id}: the tilt flips {worstCm} deg in a 1 cm step at {cmAt}");
        Check(worstTurn < 2f, $"(J) {id}: the up jumps {worstTurn} deg in a 1 deg turn at {turnAt}");
    }

    // ---- (J) M6-VH11, BUG-1956: the shown tilt frame to frame ----

    /// <summary>The most the shown tilt may turn from one 1 / 60 s frame to the next at game speed 1 (M6-VH11 criterion 2).</summary>
    private const float FrameBoundDeg = 1.5f;

    // A machine driven at its data speed, a fixed 1 / 60 s frame, game speed `speed`, through every ramp: along its own facing
    // every 15 degrees at five offsets, and across each ramp at five places along it (both ways); the shown tilt is what the
    // view draws (GroundPlane eased by UnitViews.EaseTilt, the functions Sync runs), its up compared frame to frame.
    // Returns the worst change (deg); prints it with the frames, the largest gap between the shown up and the rule's.
    private float DriveRows(int type, float speed, bool check)
    {
        string id = _data.Units[type].Key;
        Heightmap hm = W.Heightmap;
        NavGrid g = W.NavGrid;
        Vector4 foot = Footprint(type);
        float metersPerSecond = _data.Units[type].SpeedPerTick * 20f;
        float frame = 1f / 60f, step = metersPerSecond * speed * frame;
        var seen = new HashSet<int>();
        long frames = 0, over1 = 0;
        float worst = 0f, worstLag = 0f;
        string worstAt = "", lagAt = "";
        for (int cy = 0; cy < hm.Height; cy++)
            for (int cx = 0; cx < hm.Width; cx++)
            {
                if (!hm.IsRamp(cx, cy) || !seen.Add(cy * hm.Width + cx)) continue;
                (int minX, int maxX, int minY, int maxY) = Flood(cx, cy, seen);
                (NVector2 mid, NVector2 up, float half, float width) = RampShape(minX, maxX, minY, maxY);
                if (half <= 0f) continue;
                NVector2 across = new(-up.Y, up.X);
                float axis = MathF.Atan2(up.Y, up.X);
                // (facing, start, length): every 15 degrees through the middle at five offsets, then across at five places.
                for (int line = 0; line < 24 * 5 + 5 * 2; line++)
                {
                    float facing;
                    NVector2 start;
                    float length;
                    if (line < 120)
                    {
                        facing = (line / 5) * 15f * MathF.PI / 180f;
                        var dir = new NVector2(MathF.Cos(facing), MathF.Sin(facing));
                        var side = new NVector2(-dir.Y, dir.X);
                        length = 2f * half + width + 12f;
                        start = mid - dir * (length / 2f) + side * ((line % 5 - 2) * width / 5f);
                    }
                    else
                    {
                        int k = line - 120;
                        float sign = k % 2 == 0 ? 1f : -1f;
                        facing = MathF.Atan2(across.Y * sign, across.X * sign);
                        length = width + 8f;
                        start = mid + up * ((k / 2 - 2) * (half + 1f) / 2f) - across * sign * (length / 2f);
                    }
                    var yaw = new Basis(Vector3.Up, UnitViews.Yaw(facing));
                    var heading = new NVector2(MathF.Cos(facing), MathF.Sin(facing));
                    bool have = false;
                    Vector3 shown = Vector3.Zero, shownUp = Vector3.Up;
                    for (float d = 0f; d <= length; d += step)
                    {
                        NVector2 p = start + heading * d;
                        if (!g.WorldToCell(p, out int px, out int py) || !g.IsPassable(px, py)) { have = false; continue; }
                        var ground = new Vector3(p.X, TerrainHeight.At(hm, p.X, p.Y), p.Y);
                        Vector3 plane = _units.RulePlane(hm, ground, yaw, type);
                        if (!have)
                        {
                            // A machine can't be off the passable ground: back on it, it is a first shown frame.
                            shown = UnitViews.SnapTilt(plane, yaw, out shownUp);
                            have = true;
                            continue;
                        }
                        Vector3 before = shownUp;
                        shown = UnitViews.EaseTilt(shown, ref shownUp, plane, yaw, false, frame * speed);
                        float deg = Mathf.RadToDeg(before.AngleTo(shownUp));
                        frames++;
                        if (deg >= 1f) over1++;
                        if (deg > worst) { worst = deg; worstAt = string.Create(CultureInfo.InvariantCulture, $"({p.X:F2}, {p.Y:F2}) facing {Mathf.RadToDeg(facing):F0} deg (ramp up at {Mathf.RadToDeg(axis):F0})"); }
                        float lag = Mathf.RadToDeg(shownUp.AngleTo(yaw * UnitViews.PlaneUp(plane)));
                        if (lag > worstLag) { worstLag = lag; lagAt = string.Create(CultureInfo.InvariantCulture, $"({p.X:F2}, {p.Y:F2}) facing {Mathf.RadToDeg(facing):F0} deg"); }
                    }
                }
            }
        GD.Print(string.Create(CultureInfo.InvariantCulture,
            $"(J) {id} driven at {metersPerSecond:F2} m/s x game speed {speed}, 1/60 s frames, every 15 deg through every ramp at five offsets and across each: {frames} frames, {over1} change the shown tilt by 1 deg or more; the largest {worst:F3} deg at {worstAt}; the shown up at most {worstLag:F2} deg off the rule's plane at {lagAt}"));
        if (check) Check(frames > 10_000 && worst < FrameBoundDeg, $"(J) {id}: the shown tilt changes {worst} deg from one frame to the next at {worstAt} (bound {FrameBoundDeg}; {frames} frames)");
        return worst;
    }

    // BUG-1956's four worst points, each driven through by the real view (Place + Sync at 1 / 60 s, game speed 1) at the data
    // speed, 3 m before to 3 m after: the drawn model's up frame to frame. `drive`: the machine moves along its facing (deg,
    // absolute); otherwise it faces `facingOffUp` deg off its ramp's up and moves across the ramp (QA's line).
    private void WorstPointRows()
    {
        // The manifest's rigid types in order; QA's points name the Ram and the Catapult by their own (a type not on the
        // manifest is skipped by name, not by a literal here: the points are BUG-1956's).
        foreach ((string label, int index, NVector2 at, bool drive, float deg) in new[]
        {
            ("Ram driving at 60", 1, new NVector2(155.22f, 77.51f), true, 60f),
            ("Ram facing 45 off up, across", 1, new NVector2(166.30f, 63.00f), false, 45f),
            ("Catapult driving at 210", 0, new NVector2(181.28f, 96.01f), true, 210f),
            ("Catapult facing 135 off up, across", 0, new NVector2(199.74f, 139.00f), false, 135f),
        })
        {
            if (index >= _rigid.Length) { Check(false, $"(J) worst point {label}: no rigid type {index}"); continue; }
            int type = _rigid[index];
            string id = _data.Units[type].Key;
            float facing;
            NVector2 dir;
            if (drive)
            {
                facing = deg * MathF.PI / 180f;
                dir = new NVector2(MathF.Cos(facing), MathF.Sin(facing));
            }
            else
            {
                if (!AcrossLineThrough(at, out NVector2 up, out NVector2 across)) { Check(false, $"(J) worst point {label} ({at.X}, {at.Y}): on no ramp's across line"); continue; }
                facing = MathF.Atan2(up.Y, up.X) + deg * MathF.PI / 180f;
                dir = across;
            }
            int slot = SpawnUnit(0, type, at);
            if (!Check(slot >= 0, $"(J) worst point {label}: no spawn")) continue;
            // The sim's own clock: each tick the machine is moved one tick's data speed along the line (prev -> now), and the
            // view syncs three 1 / 60 s frames between the two (alpha 0, 1/3, 2/3), as the match draws game speed 1.
            float perTick = _data.Units[type].SpeedPerTick;
            Place(slot, at - dir * 3f, facing);
            _units.Sync(W, 1f, 1f / 60f);
            Vector3 last = _units.ModelOf(slot)!.GlobalTransform.Basis.Y.Normalized();
            float worst = 0f, ruleWorst = 0f;
            Vector3 lastRule = Vector3.Zero;
            var yaw = new Basis(Vector3.Up, UnitViews.Yaw(facing));
            string worstAt = "";
            for (float d = 0f; d <= 6f; d += perTick)
            {
                _sim.Tick();
                U.PrevPosition[slot] = at - dir * 3f + dir * d;
                U.Position[slot] = at - dir * 3f + dir * (d + perTick);
                U.Facing[slot] = U.PrevFacing[slot] = facing;
                for (int frame = 0; frame < 3; frame++)
                {
                    float alpha = frame / 3f;
                    _units.Sync(W, alpha, 1f / 60f);
                    Vector3 now = _units.ModelOf(slot)!.GlobalTransform.Basis.Y.Normalized();
                    float change = Mathf.RadToDeg(now.AngleTo(last));
                    Vector3 g = UnitViews.GroundPoint(W, slot, alpha);
                    if (change > worst) { worst = change; worstAt = string.Create(CultureInfo.InvariantCulture, $"({g.X:F2}, {g.Z:F2})"); }
                    last = now;
                    Vector3 rule = yaw * UnitViews.PlaneUp(_units.RulePlane(W.Heightmap, g, yaw, type));
                    if (lastRule != Vector3.Zero) ruleWorst = Math.Max(ruleWorst, Mathf.RadToDeg(rule.AngleTo(lastRule)));
                    lastRule = rule;
                }
            }
            GD.Print(string.Create(CultureInfo.InvariantCulture,
                $"(J) {id} BUG-1956 worst point {label} ({at.X:F2}, {at.Y:F2}), driven 6 m through it at the data speed, 1/60 s frames: the drawn up changes at most {worst:F3} deg a frame at {worstAt} (the rule's plane {ruleWorst:F3})"));
            Check(worst < FrameBoundDeg, $"(J) {id} worst point {label}: the drawn tilt changes {worst} deg in one frame at {worstAt} (bound {FrameBoundDeg})");
            Free(slot);
        }
    }

    // The ramp whose across line (QaM6V34's five places along it) passes within 1 cm of `p`: its up and across vectors.
    private bool AcrossLineThrough(NVector2 p, out NVector2 up, out NVector2 across)
    {
        Heightmap hm = W.Heightmap;
        var seen = new HashSet<int>();
        for (int cy = 0; cy < hm.Height; cy++)
            for (int cx = 0; cx < hm.Width; cx++)
            {
                if (!hm.IsRamp(cx, cy) || !seen.Add(cy * hm.Width + cx)) continue;
                (int minX, int maxX, int minY, int maxY) = Flood(cx, cy, seen);
                (NVector2 mid, NVector2 u, float half, float width) = RampShape(minX, maxX, minY, maxY);
                if (half <= 0f) continue;
                NVector2 a = new(-u.Y, u.X);
                for (int line = 0; line < 5; line++)
                {
                    NVector2 c = mid + u * ((line - 2) * (half + 1f) / 2f);
                    float along = NVector2.Dot(p - c, u), side = NVector2.Dot(p - c, a);
                    if (Math.Abs(along) < 0.01f && Math.Abs(side) <= width / 2f + 2f) { up = u; across = a; return true; }
                }
            }
        up = across = default;
        return false;
    }

    // ---- (Z) fuzz over and beyond the map ----

    private void FuzzRows(float steepest)
    {
        Heightmap hm = W.Heightmap;
        var rng = new Random(34);
        float w = hm.Width * MapConstants.CellSize, h = hm.Height * MapConstants.CellSize;
        foreach (int type in _rigid)
        {
            Vector4 foot = Footprint(type);
            int bad = 0;
            float worst = 0f;
            for (int k = 0; k < 50_000; k++)
            {
                float x = (float)(rng.NextDouble() * (w + 20f) - 10f), y = (float)(rng.NextDouble() * (h + 20f) - 10f);
                if (k % 10 == 0) x = rng.Next(2) == 0 ? (float)rng.NextDouble() * 2f : w - (float)rng.NextDouble() * 2f; // border cells
                var ground = new Vector3(x, TerrainHeight.At(hm, x, y), y);
                Vector3 p = _units.RulePlane(hm, ground, new Basis(Vector3.Up, (float)(rng.NextDouble() * Math.Tau)), type);
                float tilt = MathF.Atan(MathF.Sqrt(p.X * p.X + p.Y * p.Y)) * 180f / MathF.PI;
                bool ok = float.IsFinite(p.X) && float.IsFinite(p.Y) && float.IsFinite(p.Z) && tilt <= steepest + 0.5f;
                worst = Math.Max(worst, tilt);
                if (!ok && bad++ < 5) _failures.Add(string.Create(CultureInfo.InvariantCulture, $"(Z) {_data.Units[type].Key} at ({x:F2}, {y:F2}): plane {p}, tilt {tilt:F2} deg"));
            }
            GD.Print(string.Create(CultureInfo.InvariantCulture, $"(Z) {_data.Units[type].Key}: 50000 random stands (border and off-map included): {bad} bad, steepest {worst:F2} deg"));
        }
    }

    // ---- (P) paused on a ramp ----

    private void PausedRows()
    {
        int type = _rigid[0];
        NVector2 at = FirstOpen();
        int slot = SpawnUnit(0, type, at);
        if (!Check(slot >= 0, "(P) no spawn")) return;
        Place(slot, at, 0.7f);
        _units.Sync(W, 1f);
        Transform3D first = _units.ModelOf(slot)!.Transform, firstNode = _units.ViewOf(slot)!.Transform;
        Vector3 firstTilt = _units.ShownTilt(slot);
        var rng = new Random(7);
        int changed = 0, nodeChanged = 0;
        float worstDeg = 0f, worstLift = 0f;
        string at1 = "";
        for (int k = 0; k < 200; k++)
        {
            float alpha = (float)rng.NextDouble();
            _units.Sync(W, alpha, k % 2 == 0 ? 0f : 1f / 60f);
            Transform3D now = _units.ModelOf(slot)!.Transform;
            if (_units.ViewOf(slot)!.Transform != firstNode) nodeChanged++;
            if (now == first) continue;
            changed++;
            float deg = Mathf.RadToDeg(now.Basis.Y.Normalized().AngleTo(first.Basis.Y.Normalized()));
            worstDeg = Math.Max(worstDeg, deg);
            worstLift = Math.Max(worstLift, Math.Abs(now.Origin.Y - first.Origin.Y));
            if (at1.Length == 0) at1 = $"alpha {alpha:R}: tilt {_units.ShownTilt(slot)} vs {firstTilt}, ground {UnitViews.GroundPoint(W, slot, alpha)} vs {UnitViews.GroundPoint(W, slot, 1f)}";
        }
        bool tilted = _units.ShownTilt(slot) != Vector3.Zero;
        GD.Print(string.Create(CultureInfo.InvariantCulture,
            $"(P) {_data.Units[type].Key} standing still on a ramp, 200 syncs at random alphas (tilted {tilted}): {changed} changed its model's transform (largest {worstDeg:G3} deg, lift {worstLift:G3} m; first {at1}); its node's transform changed in {nodeChanged}"));
        // No visible jitter: the tilt of a machine standing still never moves by a thousandth of a degree or a tenth of a mm.
        Check(tilted && worstDeg < 1e-3f && worstLift < 1e-4f, $"(P) standing still on a ramp: tilted {tilted}, {changed} syncs moved it by up to {worstDeg} deg / {worstLift} m");
        Free(slot);
    }

    // ---- (B) the map's border ----

    private void BorderRows()
    {
        Heightmap hm = W.Heightmap;
        float w = hm.Width * MapConstants.CellSize, h = hm.Height * MapConstants.CellSize;
        foreach (int type in _rigid)
        {
            int slot = SpawnUnit(0, type, FirstOpen());
            if (!Check(slot >= 0, "(B) no spawn")) continue;
            int bad = 0;
            foreach (NVector2 p in new[] { new NVector2(0f, 0f), new NVector2(w, 0f), new NVector2(0f, h), new NVector2(w, h), new NVector2(0.5f, h / 2f), new NVector2(w - 0.5f, h / 2f), new NVector2(w / 2f, 0.01f), new NVector2(w / 2f, h - 0.01f) })
                for (int f = 0; f < 8; f++)
                {
                    Place(slot, p, f * MathF.PI / 4f);
                    _units.Sync(W, 1f);
                    Transform3D t = _units.ModelOf(slot)!.GlobalTransform;
                    bool ok = float.IsFinite(t.Origin.X) && float.IsFinite(t.Origin.Y) && float.IsFinite(t.Basis.Y.Y) && t.Basis.Y.Y > 0f;
                    if (!ok && bad++ < 3) _failures.Add($"(B) {_data.Units[type].Key} at ({p.X}, {p.Y}): transform {t}");
                }
            GD.Print($"(B) {_data.Units[type].Key} on the map's corners and edges, 8 facings: {bad} bad, last tilt {_units.ShownTilt(slot)}");
            Free(slot);
        }
    }

    // ---- (C) scale 1.5 ----

    private void ScaleRows(int type)
    {
        string id = _data.Units[type].Key;
        NVector2 at = RampMiddleOfFirstOpen(out NVector2 up);
        int slot = SpawnUnit(0, type, at);
        if (!Check(slot >= 0, $"(C) {id}: no spawn")) return;
        float axis = MathF.Atan2(up.Y, up.X);
        Vector4 foot = Footprint(type);
        foreach ((string label, float facing) in new[] { ("along", axis), ("across", axis + MathF.PI / 2f), ("at 45 deg", axis + MathF.PI / 4f) })
        {
            Place(slot, at, facing);
            _units.Sync(W, 1f);
            Aabb box = _units.Models!.MeshBounds(type);
            Transform3D x = _units.ModelOf(slot)!.GlobalTransform;
            float over = 0f, under = 0f;
            foreach (float cx in new[] { box.Position.X, box.End.X })
                foreach (float cz in new[] { box.Position.Z, box.End.Z })
                {
                    Vector3 c = x * new Vector3(cx, box.Position.Y, cz);
                    float d = c.Y - TerrainHeight.At(W.Heightmap, c.X, c.Z);
                    over = Math.Max(over, d);
                    under = Math.Max(under, -d);
                }
            float tilt = Mathf.RadToDeg(x.Basis.Y.Normalized().AngleTo(Vector3.Up));
            GD.Print(string.Create(CultureInfo.InvariantCulture,
                $"(C) {id} at scale {_data.Units[type].Scale} (footprint {foot.Y - foot.X:F2} x {foot.W - foot.Z:F2} m) on the first open ramp's middle facing {label}: corners {over:F3} over / {under:F3} under, tilt {tilt:F1} deg"));
            Check(over <= CornerTolerance && under <= CornerTolerance, $"(C) {id} scale 1.5 facing {label}: corners {over:F3} over / {under:F3} under");
            Check(Math.Abs(x.Basis.Y.Length() - _data.Units[type].Scale) < 1e-3f, $"(C) {id}: drawn scale {x.Basis.Y.Length()} want {_data.Units[type].Scale}");
        }
        Free(slot);
    }

    private void CrowdRows()
    {
        NVector2 at = RampMiddleOfFirstOpen(out _);
        foreach (int type in _rigid)
        {
            var slots = new List<int>();
            for (int k = 0; k < 40; k++)
            {
                _sim.Enqueue(Command.SpawnUnit(k % 2, type, at + new NVector2((k % 8 - 4) * 2.5f, (k / 8 - 2) * 2.5f)));
            }
            var before = new bool[U.Capacity];
            for (int i = 0; i < U.Capacity; i++) before[i] = U.Alive[i];
            _sim.Tick();
            _sim.Tick();
            for (int i = 0; i < U.Capacity; i++) if (U.Alive[i] && !before[i]) slots.Add(i);
            for (int t = 0; t < 10; t++) { _sim.Tick(); _units.Sync(W, 0.5f, 1f / 60f); }
            int anim = 0, bad = 0, tilted = 0;
            foreach (int s in slots)
            {
                if (_units.AnimatorOf(s) != null || _units.ModelOf(s)!.FindChildren("*", "AnimationPlayer", true, false).Count > 0) anim++;
                Transform3D t = _units.ModelOf(s)!.GlobalTransform;
                if (!float.IsFinite(t.Origin.Y) || !(t.Basis.Y.Y > 0f)) bad++;
                if (_units.ShownTilt(s) != Vector3.Zero) tilted++;
            }
            GD.Print($"(C) a crowd of {slots.Count} {_data.Units[type].Key} at scale 1.5 about a ramp: {anim} with an animation player, {bad} not finite or flipped, {tilted} tilted");
            Check(slots.Count == 40 && anim == 0 && bad == 0, $"(C) crowd of {_data.Units[type].Key}: {slots.Count} spawned, {anim} animation players, {bad} bad");
            foreach (int s in slots) if (U.Alive[s]) U.Free(Handle(s));
            _units.Sync(W, 1f);
        }
    }

    // ---- helpers ----

    private NVector2 FirstOpen()
    {
        NavGrid g = W.NavGrid;
        Heightmap hm = W.Heightmap;
        for (int y = 4; y < g.Height - 4; y++)
            for (int x = 4; x < g.Width - 4; x++)
                if (g.IsPassable(x, y) && hm.IsRamp(x, y) && g.IsPassable(x + 1, y) && g.IsPassable(x - 1, y) && g.IsPassable(x, y + 1) && g.IsPassable(x, y - 1))
                    return g.CellCenter(x, y);
        return g.CellCenter(g.Width / 2, g.Height / 2);
    }

    private NVector2 RampMiddleOfFirstOpen(out NVector2 up)
    {
        NavGrid g = W.NavGrid;
        g.WorldToCell(FirstOpen(), out int x, out int y);
        (int minX, int maxX, int minY, int maxY) = Flood(x, y, new HashSet<int> { y * g.Width + x });
        (NVector2 mid, NVector2 u, _, _) = RampShape(minX, maxX, minY, maxY);
        up = u;
        return mid;
    }

    private (int, int, int, int) Flood(int x, int y, HashSet<int> seen)
    {
        Heightmap hm = W.Heightmap;
        int minX = x, maxX = x, minY = y, maxY = y;
        var todo = new Queue<int>();
        todo.Enqueue(y * hm.Width + x);
        seen.Add(y * hm.Width + x);
        while (todo.Count > 0)
        {
            int c = todo.Dequeue(), cx = c % hm.Width, cy = c / hm.Width;
            (minX, maxX, minY, maxY) = (Math.Min(minX, cx), Math.Max(maxX, cx), Math.Min(minY, cy), Math.Max(maxY, cy));
            foreach ((int dx, int dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            {
                int nx = cx + dx, ny = cy + dy;
                if ((uint)nx < (uint)hm.Width && (uint)ny < (uint)hm.Height && hm.IsRamp(nx, ny) && seen.Add(ny * hm.Width + nx)) todo.Enqueue(ny * hm.Width + nx);
            }
        }
        return (minX, maxX, minY, maxY);
    }

    // A ramp's middle, the unit vector up it, its half length and its width (m); half 0 when it has no slope.
    private (NVector2 Mid, NVector2 Up, float Half, float Width) RampShape(int minX, int maxX, int minY, int maxY)
    {
        Heightmap hm = W.Heightmap;
        float cs = MapConstants.CellSize;
        var mid = new NVector2((minX + maxX + 1) * cs / 2f, (minY + maxY + 1) * cs / 2f);
        Span<float> corners = stackalloc float[4];
        TerrainHeight.CellCorners(hm, (minX + maxX) / 2, (minY + maxY) / 2, corners);
        bool alongX = corners[0] != corners[1];
        bool alongY = corners[0] != corners[2];
        if (!alongX && !alongY) return (mid, NVector2.UnitX, 0f, 0f);
        float half = alongX ? (maxX - minX + 1) * cs / 2f : (maxY - minY + 1) * cs / 2f;
        float width = alongX ? (maxY - minY + 1) * cs : (maxX - minX + 1) * cs;
        NVector2 axis = alongX ? new NVector2(1f, 0f) : new NVector2(0f, 1f);
        float a = TerrainHeight.At(hm, (mid + axis * half * 0.9f).X, (mid + axis * half * 0.9f).Y);
        float b = TerrainHeight.At(hm, (mid - axis * half * 0.9f).X, (mid - axis * half * 0.9f).Y);
        return (mid, a > b ? axis : -axis, half, width);
    }

    private Transform3D BaseTransform(int type)
    {
        float s = _data.Units[type].Scale;
        return new Transform3D(Basis.Identity.Scaled(new Vector3(s, s, s)), new Vector3(0f, -(UnitViews.DrawnHeight(_data.Units[type]) / 2f), 0f));
    }

    private void Place(int slot, NVector2 at, float facing)
    {
        U.Position[slot] = U.PrevPosition[slot] = at;
        U.Facing[slot] = U.PrevFacing[slot] = facing;
    }

    private void Free(int slot)
    {
        if (!U.Alive[slot]) return;
        U.Free(Handle(slot));
        _units.Sync(W, 1f);
    }

    private EntityHandle Handle(int slot) => new(slot, U.Generation[slot]);

    private void StartMatch(GameData data)
    {
        _match = GD.Load<PackedScene>("res://scenes/Match.tscn").Instantiate<Match>();
        AddChild(_match);
        _match.Start(data, LaunchOptions.Parse(new[] { "--seed", "1", "--units", "0", "--no-bases", "--mute", "--players", "2", "--no-fog", "--no-combat" }));
        var runner = _match.GetNode<SimRunner>("SimRunner");
        runner.ProcessMode = ProcessModeEnum.Disabled;
        _sim = runner.Simulation!;
        _units = _match.GetNode<UnitViews>("World3D/UnitViews");
        _match.GetNode<RtsCamera>("RtsCamera").EdgePanEnabled = false;
        _sim.Tick();
        _sim.Tick();
    }

    private async Task EndMatch()
    {
        RemoveChild(_match);
        _match.QueueFree();
        await Frames(1);
    }

    private int SpawnUnit(int player, int type, NVector2 at)
    {
        var alive = new bool[U.Capacity];
        for (int i = 0; i < U.Capacity; i++) alive[i] = U.Alive[i];
        _sim.Enqueue(Command.SpawnUnit(player, type, at));
        _sim.Tick();
        _sim.Tick();
        for (int i = 0; i < U.Capacity; i++) if (U.Alive[i] && !alive[i]) return i;
        return -1;
    }

    private static void CopyDir(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (string f in Directory.GetFiles(from)) File.Copy(f, Path.Combine(to, Path.GetFileName(f)), true);
        foreach (string d in Directory.GetDirectories(from)) CopyDir(d, Path.Combine(to, Path.GetFileName(d)));
    }

    // Sets "scale" on every unit whose id is in `ids` in the forged copy's units files; returns how many were set.
    private static int ForgeScale(string root, List<string> ids, float scale)
    {
        int n = 0;
        foreach (string file in Directory.GetFiles(root, "units.json", SearchOption.AllDirectories))
        {
            JsonNode doc = JsonNode.Parse(File.ReadAllText(file))!;
            JsonArray? units = doc["units"]?.AsArray() ?? (doc as JsonArray);
            if (units == null) continue;
            bool touched = false;
            foreach (JsonNode? u in units)
                if (u?["id"] is JsonNode idNode && ids.Contains((string)idNode!))
                {
                    u["scale"] = scale;
                    n++;
                    touched = true;
                }
            if (touched) File.WriteAllText(file, doc.ToJsonString());
        }
        return n;
    }

    private async Task Frames(int n)
    {
        for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private bool Check(bool ok, string message)
    {
        if (!ok) _failures.Add(message);
        return ok;
    }
}
