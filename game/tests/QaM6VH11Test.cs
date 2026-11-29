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
/// QA M6-VH11 (BUG-1956, BUG-1957): attacks on the eased tilt and the contact-point plane of a rigid model. Rigid types are the
/// manifest's <c>rigidModels</c> (no unit id literal).
/// </summary>
/// <remarks>
/// Headless, in the scene loop: <c>&amp; $env:GODOT --headless --path game res://tests/QaM6VH11Test.tscn</c>; prints
/// "QA M6-VH11 TEST PASS" or FAIL lines. M6-V35: the long measured-only sweeps run in full only with
/// <c>-- --full-sweep</c> (<see cref="FullSweepFlag"/>, the whole of QA's run, about 6 minutes alone): (D)'s frame rates and
/// game speeds other than the checked 60 fps x 1, (R)'s real-view rates other than 60 fps x 1, (Y) at 40,000 placements a
/// type instead of 8,000, and (K) / (H) at 0.25 m steps instead of 0.5. Without it every row still runs (the checked ones in full) and the scene takes under 3 minutes
/// alone, inside the scene loop's 600 s limit; it prints each section's time. Rows:
/// <list type="bullet">
/// <item>(X) the static drawing (ground + lift, yaw x TiltBasis x scale) equals the real view's model transform (so the sweeps
/// below measure what Sync draws).</item>
/// <item>(D) drive sweep through every ramp (24 facings x 5 offsets + 10 crossings) with the view's own functions (RulePlane,
/// EaseTilt) at 60 / 30 / 144 frames a second and game speeds 1, 1.5, 2 and 4: the frame-to-frame change of the shown up, the
/// largest gap between the shown up and the rule's plane and the longest time it stays over 2 deg, and how deep a vertex of
/// the eased drawing sinks while it lags (against the rule's own drawing of the same frame). Checked: 60 fps at speed 1 under
/// 1.5 deg (criterion 2); the rest measured.</item>
/// <item>(K) a scale-1.5 crest sweep (QaM6V34's (S) placements, the data scale forged in the drawing only): deepest sink,
/// float, and growth over M6-V34's outline rule at the same scale. Measured.</item>
/// <item>(H) cliffs and plateau edges: per (S) placement, vertices beyond a wall and under that cell's drawn ground (inside a
/// cliff) for the new rule and M6-V34's; measured (placements where the new one goes in and the old did not).</item>
/// <item>(R) the real view at BUG-1956's Ram worst point: 30 / 60 / 144 fps at game speeds 1, 2 and 4 (frame-to-frame,
/// measured; 60 fps x 1 checked); pushed sideways by a crowd (seeded 0-8 cm jolts across its facing every tick, 300 ticks)
/// checked under 1.5 deg a frame; stopping exactly on each of the four worst points: on the rule's plane within 0.5 s, then
/// constant 5 s; turning 6 deg a tick on a ramp's top lip: checked under 1.5 deg a frame.</item>
/// <item>(U) slot reuse: a machine freed mid-glide on a ramp, its slot taken by a figure (upright, the base transform), then by
/// the other rigid type on the ramp (the rule's plane at once); the slot's node stays a pure yaw at the ground + half height
/// while the model is tilted (bars, marks and ring ride the node).</item>
/// <item>(G) forged models: a sled (a flat-bottomed box, no wheels) and a body with one very low spike at a corner; contact
/// rectangles read from their meshes, finite planes, sink and float on the ramp's middle and top lip (measured).</item>
/// </list>
/// </remarks>
public partial class QaM6VH11Test : Node
{
    private const string Tag = "QA M6-VH11 TEST";
    private const float FrameBoundDeg = 1.5f;

    /// <summary>The command-line flag (after <c>--</c>) that runs the long measured-only sweeps in full (M6-V35).</summary>
    public const string FullSweepFlag = "--full-sweep";

    private bool _full;
    private readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();
    private double _sectionAt;

    private void Section(string name)
    {
        double now = _clock.Elapsed.TotalSeconds;
        GD.Print(string.Create(CultureInfo.InvariantCulture, $"(time) {name}: {now - _sectionAt:F1} s (total {now:F1} s)"));
        _sectionAt = now;
    }

    private readonly List<string> _failures = new();
    private GameData _data = null!;
    private int[] _rigid = Array.Empty<int>();
    private Match _match = null!;
    private Simulation _sim = null!;
    private UnitViews _units = null!;
    private readonly Dictionary<int, Vector3[]> _verts = new();

    private World W => _sim.World;
    private UnitStore U => _sim.World.Units;

    public override async void _Ready()
    {
        UnitViews.UseModels = true;
        UnitModels.ModelRoot = "res://assets/models/";
        string? forged = null;
        bool onlyY = Array.IndexOf(OS.GetCmdlineUserArgs(), "--only-y") >= 0;
        _full = Array.IndexOf(OS.GetCmdlineUserArgs(), FullSweepFlag) >= 0;
        GD.Print($"{Tag}: {(_full ? "full sweeps (" + FullSweepFlag + ")" : "the checked sweeps in full, the measured-only ones short (" + FullSweepFlag + " runs them all)")}");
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
            foreach (string id in ids) { int t = _data.FindUnit(id); if (Check(t >= 0, $"rigidModels entry {id} is not a unit type")) _rigid = Append(_rigid, t); }
            if (Check(_rigid.Length >= 2, $"want two rigid types, got {_rigid.Length}"))
            {
                StartMatch(_data);
                foreach (int type in _rigid) LoadVerts(type);
                foreach (int type in _rigid) EquivalenceRows(type);
                Section("(X)");
                foreach (int type in _rigid) RandomPlacementRows(type, onlyY || _full ? 40_000 : 8_000);
                Section("(Y)");
                // The worst placements the 400,000-placement run found (QA 2026-11-28-2357), printed in detail.
                ProbeRow(_rigid[1], new NVector2(31.66f, 168.36f), 161.9f);
                ProbeRow(_rigid[0], new NVector2(165.95f, 64.11f), 306.5f);
                ProbeRow(_rigid[0], new NVector2(152.08f, 178.00f), 140.1f);
                ProbeRow(_rigid[1], new NVector2(87.98f, 87.64f), 304.4f);
                if (!onlyY)
                foreach (int type in _rigid)
                    foreach ((int fps, float speed) in new[] { (60, 1f), (30, 1f), (144, 1f), (60, 1.5f), (60, 2f), (60, 4f) })
                        if (_full || (fps == 60 && speed == 1f)) DriveSweep(type, fps, speed, fps == 60 && speed == 1f);
                Section("(D)");
                if (!onlyY)
                {
                    foreach (int type in _rigid) CrestSweep(type, 1f);
                    foreach (int type in _rigid) CrestSweep(type, 1.5f);
                    Section("(K) (H)");
                    RealViewRows();
                    Section("(R)");
                    ReuseRows();
                }
                await EndMatch();

                if (!onlyY) forged = Path.Combine(Path.GetTempPath(), $"qa-m6vh11-data-{System.Environment.ProcessId}");
                if (forged != null) await ForgedRows(dataDir, forged, ids);
                Section("(U) (G)");
            }
        }
        catch (Exception ex)
        {
            _failures.Add($"exception: {ex}");
        }
        finally
        {
            UnitModels.ModelRoot = "res://assets/models/";
            if (forged != null && Directory.Exists(forged)) Directory.Delete(forged, true);
        }
        foreach (string f in _failures) GD.Print($"{Tag} FAIL: {f}");
        if (_failures.Count == 0) GD.Print($"{Tag} PASS");
        SceneExit.Quit(this, _failures.Count == 0 ? 0 : 1);
    }

    private static int[] Append(int[] a, int v)
    {
        var b = new int[a.Length + 1];
        a.CopyTo(b, 0);
        b[a.Length] = v;
        return b;
    }

    // ---- the static drawing ----

    // World transform of a rigid model drawn with tilt `t` (slopes, lift) at ground point `ground`, facing `facing`, data scale `s`.
    private static Transform3D Drawn(Vector3 t, Vector3 ground, float facing, float s)
    {
        var yaw = new Basis(Vector3.Up, UnitViews.Yaw(facing));
        Basis tilt = t.X == 0f && t.Y == 0f ? Basis.Identity : UnitViews.TiltBasis(t.X, t.Y);
        return new Transform3D(yaw * tilt.Scaled(new Vector3(s, s, s)), ground + new Vector3(0f, t.Z, 0f));
    }

    // The model's vertices (model frame, scale 1, unique positions).
    private void LoadVerts(int type)
    {
        int slot = SpawnUnit(0, type, FirstOpen());
        if (!Check(slot >= 0, $"verts: no spawn of type {type}")) return;
        _units.Sync(W, 1f);
        var set = new HashSet<Vector3>();
        Node3D model = _units.ModelOf(slot)!;
        float s = _data.Units[type].Scale;
        foreach (Node n in model.FindChildren("*", "MeshInstance3D", true, false))
        {
            var mi = (MeshInstance3D)n;
            Transform3D toModel = Transform3D.Identity;
            for (Node? x = mi; x != null && x != model; x = x.GetParent())
                if (x is Node3D n3) toModel = n3.Transform * toModel;
            for (int k = 0; k < mi.Mesh.GetSurfaceCount(); k++)
                foreach (Vector3 v in mi.Mesh.SurfaceGetArrays(k)[(int)Mesh.ArrayType.Vertex].AsVector3Array()) set.Add(toModel * v);
        }
        _verts[type] = new List<Vector3>(set).ToArray();
        GD.Print($"(X) {_data.Units[type].Key}: {_verts[type].Length} unique vertices; contacts {_units.Models!.Contacts(type)}, {_units.Models.Overhang(type).Length} overhang points, scale {s}");
        Free(slot);
    }

    // (X) the static drawing equals the real view's model transform at ten ramp placements.
    private void EquivalenceRows(int type)
    {
        string id = _data.Units[type].Key;
        NVector2 mid = RampMiddleOfFirstOpen(out NVector2 up);
        int slot = SpawnUnit(0, type, mid);
        if (!Check(slot >= 0, $"(X) {id}: no spawn")) return;
        float worst = 0f;
        float s = _data.Units[type].Scale;
        for (int k = 0; k < 10; k++)
        {
            NVector2 at = mid + up * (k - 5) * 0.9f;
            float facing = MathF.Atan2(up.Y, up.X) + k * 0.37f;
            Place(slot, at, facing);
            _units.Sync(W, 1f);
            Vector3 g = UnitViews.GroundPoint(W, slot, 1f);
            Transform3D real = _units.ModelOf(slot)!.GlobalTransform;
            Transform3D mine = Drawn(_units.ShownTilt(slot), g, facing, s);
            foreach (Vector3 v in _verts[type]) worst = Math.Max(worst, (real * v).DistanceTo(mine * v));
        }
        GD.Print(string.Create(CultureInfo.InvariantCulture, $"(X) {id}: the static drawing is at most {worst:F5} m from the real view's model"));
        Check(worst < 1e-3f, $"(X) {id}: the static drawing differs from the view by {worst} m");
        Free(slot);
    }

    // Deepest vertex sink under the ground joined to the centre, and how much the lowest floats (0 when one touches).
    private (float Sink, float Hover, int InWall, float WallDepth) Gaps(Vector3[] verts, Transform3D xf, NVector2 at)
    {
        Heightmap hm = W.Heightmap;
        float worst = 0f, lowest = float.MaxValue, wallDepth = 0f;
        int inWall = 0;
        foreach (Vector3 v in verts)
        {
            Vector3 p = xf * v;
            float ground = TerrainHeight.At(hm, p.X, p.Z);
            if (UnitViews.ReachedHeight(hm, at.X, at.Y, p.X, p.Z) != ground)
            {
                // Beyond a wall: inside a cliff when under the drawn ground there.
                if (p.Y < ground - 0.01f) { inWall++; wallDepth = Math.Max(wallDepth, ground - p.Y); }
                continue;
            }
            worst = Math.Max(worst, ground - p.Y);
            lowest = Math.Min(lowest, p.Y - ground);
        }
        return (worst, lowest == float.MaxValue ? 0f : Math.Max(0f, lowest), inWall, wallDepth);
    }

    private void ProbeRow(int type, NVector2 at, float facingDeg)
    {
        Heightmap hm = W.Heightmap;
        float s = _data.Units[type].Scale, facing = facingDeg * MathF.PI / 180f;
        var yaw = new Basis(Vector3.Up, UnitViews.Yaw(facing));
        var ground = new Vector3(at.X, TerrainHeight.At(hm, at.X, at.Y), at.Y);
        Vector3 now = _units.RulePlane(hm, ground, yaw, type);
        Aabb box = _units.Models!.MeshBounds(type);
        Vector3 old = UnitViews.GroundPlane(hm, ground, yaw, new Vector4(box.Position.X * s, box.End.X * s, box.Position.Z * s, box.End.Z * s), 0f);
        Transform3D xf = Drawn(now, ground, facing, s), xo = Drawn(old, ground, facing, s);
        float worst = 0f;
        Vector3 wv = Vector3.Zero, wp = Vector3.Zero;
        foreach (Vector3 v in _verts[type])
        {
            Vector3 p = xf * v;
            float gr = TerrainHeight.At(hm, p.X, p.Z);
            if (UnitViews.ReachedHeight(hm, at.X, at.Y, p.X, p.Z) != gr) continue;
            if (gr - p.Y > worst) { worst = gr - p.Y; wv = v; wp = p; }
        }
        int cx = (int)(at.X / MapConstants.CellSize), cy = (int)(at.Y / MapConstants.CellSize);
        int vx = (int)(wp.X / MapConstants.CellSize), vy = (int)(wp.Z / MapConstants.CellSize);
        GD.Print(string.Create(CultureInfo.InvariantCulture,
            $"(Y) probe {_data.Units[type].Key} at ({at.X:F2}, {at.Y:F2}) facing {facingDeg}: ground {ground.Y:F3}, cell ({cx}, {cy}) ramp {hm.IsRamp(cx, cy)} level {hm.LevelAt(cx, cy)} ramp distance {UnitViews.RampDistance(hm, cx, cy)}; plane now {now}, M6-V34 {old}; deepest vertex {wv} (model) at ({wp.X:F2}, {wp.Y:F3}, {wp.Z:F2}) sinks {worst:F3} into cell ({vx}, {vy}) ramp {hm.IsRamp(vx, vy)} level {hm.LevelAt(vx, vy)} ground {TerrainHeight.At(hm, wp.X, wp.Z):F3}; M6-V34 sinks {Gaps(_verts[type], xo, at).Sink:F3}; contacts x{s} {_units.TiltFootprint(type)}"));
    }

    // ---- (Y) seeded random placements near every ramp ----

    // `count` placements, seeded, uniform over each ramp's cells grown by 4 m (passable cells only), uniform facings: the
    // deepest sink of the drawing the rule gives (no easing) and of M6-V34's outline rule at the same placement, and the most
    // the new one sinks deeper. Measured (the (S) sweep's 0.25 m steps and four facings miss placements between them).
    private void RandomPlacementRows(int type, int count)
    {
        string id = _data.Units[type].Key;
        Heightmap hm = W.Heightmap;
        NavGrid g = W.NavGrid;
        float s = _data.Units[type].Scale;
        Vector3[] verts = _verts[type];
        Aabb box = _units.Models!.MeshBounds(type);
        var outline = new Vector4(box.Position.X * s, box.End.X * s, box.Position.Z * s, box.End.Z * s);
        var boxes = new List<(float X0, float Y0, float X1, float Y1)>();
        var seen = new HashSet<int>();
        for (int cy = 0; cy < hm.Height; cy++)
            for (int cx = 0; cx < hm.Width; cx++)
            {
                if (!hm.IsRamp(cx, cy) || !seen.Add(cy * hm.Width + cx)) continue;
                (int minX, int maxX, int minY, int maxY) = Flood(cx, cy, seen);
                float cs = MapConstants.CellSize;
                boxes.Add((minX * cs - 4f, minY * cs - 4f, (maxX + 1) * cs + 4f, (maxY + 1) * cs + 4f));
            }
        var rng = new Random(1957 + type);
        float worstNew = 0f, worstOld = 0f, worstGrowth = 0f, worstHover = 0f;
        int over20 = 0, oldOver20 = 0, grew5 = 0, n = 0;
        string newAt = "", growthAt = "";
        while (n < count)
        {
            var b = boxes[rng.Next(boxes.Count)];
            var at = new NVector2(b.X0 + (float)rng.NextDouble() * (b.X1 - b.X0), b.Y0 + (float)rng.NextDouble() * (b.Y1 - b.Y0));
            if (!g.WorldToCell(at, out int px, out int py) || !g.IsPassable(px, py)) continue;
            n++;
            float facing = (float)(rng.NextDouble() * Math.Tau);
            var yaw = new Basis(Vector3.Up, UnitViews.Yaw(facing));
            var ground = new Vector3(at.X, TerrainHeight.At(hm, at.X, at.Y), at.Y);
            Vector3 now = _units.RulePlane(hm, ground, yaw, type);
            Vector3 old = UnitViews.GroundPlane(hm, ground, yaw, outline, 0f);
            var gn = Gaps(verts, Drawn(now, ground, facing, s), at);
            float os = Gaps(verts, Drawn(old, ground, facing, s), at).Sink;
            if (gn.Sink > 0.20f) over20++;
            if (os > 0.20f) oldOver20++;
            if (gn.Sink - os > 0.05f) grew5++;
            worstHover = Math.Max(worstHover, gn.Hover);
            if (gn.Sink > worstNew) { worstNew = gn.Sink; newAt = string.Create(CultureInfo.InvariantCulture, $"({at.X:F2}, {at.Y:F2}) facing {Mathf.RadToDeg(facing):F1} (plane {now}, M6-V34 sinks {os:F3})"); }
            worstOld = Math.Max(worstOld, os);
            if (gn.Sink - os > worstGrowth) { worstGrowth = gn.Sink - os; growthAt = string.Create(CultureInfo.InvariantCulture, $"({at.X:F2}, {at.Y:F2}) facing {Mathf.RadToDeg(facing):F1} (now {gn.Sink:F3}, M6-V34 {os:F3})"); }
        }
        GD.Print(string.Create(CultureInfo.InvariantCulture,
            $"(Y) {id}: {n} seeded random placements near the ramps: the rule's drawing sinks at most {worstNew:F3} m at {newAt}, {over20} over 0.20 m; M6-V34's outline rule at most {worstOld:F3} m, {oldOver20} over 0.20 m; the new one at most {worstGrowth:F3} m deeper than M6-V34 at {growthAt}, {grew5} more than 0.05 m deeper; floats at most {worstHover:F3} m"));
    }

    // ---- (D) drive sweep ----

    private void DriveSweep(int type, int fps, float speed, bool check)
    {
        string id = _data.Units[type].Key;
        Heightmap hm = W.Heightmap;
        NavGrid g = W.NavGrid;
        Vector3[] verts = _verts[type];
        float s = _data.Units[type].Scale;
        float mps = _data.Units[type].SpeedPerTick * SimConstants.TicksPerSecond;
        Vector3[] oh = OverhangOf(type);
        float frame = 1f / fps, step = mps * speed * frame;
        var seen = new HashSet<int>();
        long frames = 0, over15 = 0, lagFrames = 0, deepFrames = 0, ruleDeepFrames = 0;
        float longestDeep = 0f, ruleMax = 0f;
        string ruleMaxAt = "";
        float worst = 0f, worstLag = 0f, longestLag = 0f, worstEasedSink = 0f, worstExcess = 0f;
        string worstAt = "", lagAt = "", longAt = "", excessAt = "";
        for (int cy = 0; cy < hm.Height; cy++)
            for (int cx = 0; cx < hm.Width; cx++)
            {
                if (!hm.IsRamp(cx, cy) || !seen.Add(cy * hm.Width + cx)) continue;
                (int minX, int maxX, int minY, int maxY) = Flood(cx, cy, seen);
                (NVector2 mid, NVector2 up, float half, float width) = RampShape(minX, maxX, minY, maxY);
                if (half <= 0f) continue;
                NVector2 across = new(-up.Y, up.X);
                for (int line = 0; line < 130; line++)
                {
                    float facing, length;
                    NVector2 start;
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
                    float lagRun = 0f, deepRun = 0f;
                    for (float d = 0f; d <= length; d += step)
                    {
                        NVector2 p = start + heading * d;
                        if (!g.WorldToCell(p, out int px, out int py) || !g.IsPassable(px, py)) { have = false; lagRun = 0f; continue; }
                        var ground = new Vector3(p.X, TerrainHeight.At(hm, p.X, p.Y), p.Y);
                        Vector3 plane = _units.RulePlane(hm, ground, yaw, type);
                        if (!have) { shown = UnitViews.SnapTilt(plane, yaw, out shownUp); have = true; continue; }
                        Vector3 before = shownUp;
                        // M6-V35 (BUG-1981): what Sync draws, the eased tilt lifted clear of the ground under its contacts.
                        shown = UnitViews.EaseTiltClear(hm, ground, yaw, shown, ref shownUp, plane, false, frame * speed, _units.TiltFootprint(type), oh);
                        float deg = Mathf.RadToDeg(before.AngleTo(shownUp));
                        frames++;
                        if (deg >= FrameBoundDeg) over15++;
                        if (deg > worst) { worst = deg; worstAt = At(p, facing); }
                        float lag = Mathf.RadToDeg(shownUp.AngleTo(yaw * UnitViews.PlaneUp(plane)));
                        if (lag > worstLag) { worstLag = lag; lagAt = At(p, facing); }
                        lagRun = lag > 2f ? lagRun + frame * speed : 0f;
                        if (lagRun > longestLag) { longestLag = lagRun; longAt = At(p, facing); }
                        if (shown != plane && (lag > 0.25f || MathF.Abs(shown.Z - plane.Z) > 0.005f))
                        {
                            lagFrames++;
                            float eased = Gaps(verts, Drawn(shown, ground, facing, s), p).Sink;
                            float rule = Gaps(verts, Drawn(plane, ground, facing, s), p).Sink;
                            worstEasedSink = Math.Max(worstEasedSink, eased);
                            if (eased > 0.20f) { deepFrames++; deepRun += frame * speed; longestDeep = Math.Max(longestDeep, deepRun); } else deepRun = 0f;
                            if (rule > 0.20f) ruleDeepFrames++;
                            if (rule > ruleMax) { ruleMax = rule; ruleMaxAt = At(p, facing) + string.Create(CultureInfo.InvariantCulture, $" plane {plane}"); }
                            if (eased - rule > worstExcess) { worstExcess = eased - rule; excessAt = At(p, facing) + string.Create(CultureInfo.InvariantCulture, $" (eased {eased:F3}, rule {rule:F3}, lag {lag:F1} deg)"); }
                        }
                        else deepRun = 0f;
                    }
                }
            }
        GD.Print(string.Create(CultureInfo.InvariantCulture,
            $"(D) {id} {fps} fps x speed {speed}: {frames} frames, {over15} at {FrameBoundDeg} deg or more; frame-to-frame worst {worst:F3} deg at {worstAt}; shown up at most {worstLag:F2} deg off the rule's plane at {lagAt}, longest over 2 deg {longestLag:F3} s of game time at {longAt}; {lagFrames} lagging frames: eased sink at most {worstEasedSink:F3} m, at most {worstExcess:F3} m deeper than the rule's own drawing at {excessAt}; {deepFrames} lagging frames sink over 0.20 m (the rule's drawing {ruleDeepFrames}), the longest run {longestDeep:F3} s; the rule's own drawing in those frames sinks at most {ruleMax:F3} m at {ruleMaxAt}"));
        if (check) Check(frames > 10_000 && worst < FrameBoundDeg, $"(D) {id} 60 fps x 1: frame-to-frame {worst} deg at {worstAt}");
    }

    // The overhang points at the data scale, as UnitViews passes them (M6-V35).
    private Vector3[] OverhangOf(int type)
    {
        Vector3[] o = _units.Models!.Overhang(type);
        var scaled = new Vector3[o.Length];
        for (int k = 0; k < o.Length; k++) scaled[k] = o[k] * _data.Units[type].Scale;
        return scaled;
    }

    private static string At(NVector2 p, float facing) => string.Create(CultureInfo.InvariantCulture, $"({p.X:F2}, {p.Y:F2}) facing {Mathf.RadToDeg(facing):F0}");

    // ---- (K) crest sweep at a scale, (H) cliffs ----

    private void CrestSweep(int type, float scaleMul)
    {
        string id = _data.Units[type].Key;
        Heightmap hm = W.Heightmap;
        NavGrid g = W.NavGrid;
        float s = _data.Units[type].Scale * scaleMul;
        Vector3[] verts = _verts[type];
        Vector4 c = _units.Models!.Contacts(type) * s;
        Vector3[] oh0 = _units.Models.Overhang(type);
        var oh = new Vector3[oh0.Length];
        for (int k = 0; k < oh.Length; k++) oh[k] = oh0[k] * s;
        Aabb box = _units.Models.MeshBounds(type);
        var outline = new Vector4(box.Position.X * s, box.End.X * s, box.Position.Z * s, box.End.Z * s);
        float steep = UnitViews.SteepestGround(hm);
        var seen = new HashSet<int>();
        int placements = 0, newInWall = 0, oldInWall = 0, newOnlyWall = 0, nonFinite = 0, tooSteep = 0;
        float worstSink = 0f, worstHover = 0f, worstDeeper = 0f, worstOldSink = 0f, worstWallNew = 0f, worstWallOld = 0f, worstWallGrowth = 0f;
        string sinkAt = "", deeperAt = "", wallAt = "";
        for (int cy = 0; cy < hm.Height; cy++)
            for (int cx = 0; cx < hm.Width; cx++)
            {
                if (!hm.IsRamp(cx, cy) || !seen.Add(cy * hm.Width + cx)) continue;
                (int minX, int maxX, int minY, int maxY) = Flood(cx, cy, seen);
                (NVector2 mid, NVector2 up, float half, float width) = RampShape(minX, maxX, minY, maxY);
                if (half <= 0f) continue;
                NVector2 across = new(-up.Y, up.X);
                float axis = MathF.Atan2(up.Y, up.X);
                for (float a = -(half + 3f); a <= half + 3f; a += _full ? 0.25f : 0.5f) // M6-V35: 0.5 m steps unless --full-sweep
                    for (int k = -2; k <= 2; k++)
                    {
                        NVector2 at = mid + up * a + across * (k * width / 5f);
                        if (!g.WorldToCell(at, out int px, out int py) || !g.IsPassable(px, py)) continue;
                        foreach (float facing in new[] { axis, axis + MathF.PI, axis + MathF.PI / 2f, axis + MathF.PI / 4f })
                        {
                            placements++;
                            var yaw = new Basis(Vector3.Up, UnitViews.Yaw(facing));
                            var ground = new Vector3(at.X, TerrainHeight.At(hm, at.X, at.Y), at.Y);
                            Vector3 now = UnitViews.GroundPlane(hm, ground, yaw, c, oh);
                            Vector3 old = UnitViews.GroundPlane(hm, ground, yaw, outline, 0f);
                            if (!float.IsFinite(now.X) || !float.IsFinite(now.Y) || !float.IsFinite(now.Z)) { nonFinite++; continue; }
                            if (MathF.Sqrt(now.X * now.X + now.Y * now.Y) > steep + 1e-4f) tooSteep++;
                            var gn = Gaps(verts, Drawn(now, ground, facing, s), at);
                            var go = Gaps(verts, Drawn(old, ground, facing, s), at);
                            string where = string.Create(CultureInfo.InvariantCulture, $"({at.X:F2}, {at.Y:F2}) {a:F2} m along, facing {Mathf.RadToDeg(facing - axis):F0} off up");
                            if (gn.Sink > worstSink) { worstSink = gn.Sink; sinkAt = where; }
                            worstOldSink = Math.Max(worstOldSink, go.Sink);
                            worstHover = Math.Max(worstHover, gn.Hover);
                            if (gn.Sink - go.Sink > worstDeeper) { worstDeeper = gn.Sink - go.Sink; deeperAt = where + string.Create(CultureInfo.InvariantCulture, $" (now {gn.Sink:F3}, M6-V34 {go.Sink:F3})"); }
                            if (gn.InWall > 0) newInWall++;
                            if (go.InWall > 0) oldInWall++;
                            if (gn.InWall > 0 && go.InWall == 0) newOnlyWall++;
                            worstWallNew = Math.Max(worstWallNew, gn.WallDepth);
                            worstWallOld = Math.Max(worstWallOld, go.WallDepth);
                            if (gn.WallDepth - go.WallDepth > worstWallGrowth) { worstWallGrowth = gn.WallDepth - go.WallDepth; wallAt = where + string.Create(CultureInfo.InvariantCulture, $" (now {gn.WallDepth:F3}, M6-V34 {go.WallDepth:F3})"); }
                        }
                    }
            }
        GD.Print(string.Create(CultureInfo.InvariantCulture,
            $"(K) {id} at data scale x{scaleMul} (scale {s}): {placements} placements, {nonFinite} not finite, {tooSteep} steeper than the map's steepest ground; deepest sink {worstSink:F3} m at {sinkAt} (M6-V34's outline rule at this scale {worstOldSink:F3}); floats at most {worstHover:F3} m; at most {worstDeeper:F3} m deeper than M6-V34 at {deeperAt}"));
        GD.Print(string.Create(CultureInfo.InvariantCulture,
            $"(H) {id} at x{scaleMul}: placements with a vertex inside a cliff (beyond a wall, under its ground): now {newInWall}, M6-V34 {oldInWall}, now only {newOnlyWall}; deepest under the cliff's top now {worstWallNew:F3} m, M6-V34 {worstWallOld:F3} m; worst growth {worstWallGrowth:F3} m at {wallAt}"));
        Check(placements > 100 && nonFinite == 0 && tooSteep == 0, $"(K) {id} x{scaleMul}: {placements} placements, {nonFinite} not finite, {tooSteep} too steep");
    }

    // ---- (R) the real view ----

    private static readonly (string Label, int Index, NVector2 At, float Deg)[] WorstPoints =
    {
        ("Ram (155.22, 77.51) at 60", 1, new NVector2(155.22f, 77.51f), 60f),
        ("Ram (166.30, 63.00) at 45", 1, new NVector2(166.30f, 63.00f), 45f),
        ("Catapult (181.28, 96.01) at 210", 0, new NVector2(181.28f, 96.01f), 210f),
        ("Catapult (199.74, 139.00) at 135", 0, new NVector2(199.74f, 139.00f), 135f),
    };

    private void RealViewRows()
    {
        // Frame rates and game speeds through the real Sync, driving through the first worst point.
        (string label, int index, NVector2 at, float deg) = WorstPoints[0];
        int type = _rigid[index];
        foreach (int fps in new[] { 30, 60, 144 })
            foreach (float speed in new[] { 1f, 2f, 4f })
            {
                if (!_full && !(fps == 60 && speed == 1f)) continue; // M6-V35: measured only; --full-sweep runs them
                float facing = deg * MathF.PI / 180f;
                var dir = new NVector2(MathF.Cos(facing), MathF.Sin(facing));
                (float worst, float lag) = DriveReal(type, at - dir * 4f, dir, facing, 8f, fps, speed, null);
                GD.Print(string.Create(CultureInfo.InvariantCulture, $"(R) {label} real view {fps} fps x speed {speed}: drawn up changes at most {worst:F3} deg a frame, at most {lag:F2} deg off the rule's plane"));
                if (fps == 60 && speed == 1f) Check(worst < FrameBoundDeg, $"(R) {label} 60 fps x 1: {worst} deg a frame");
            }

        // A crowd pushing it sideways beside a side wall: seeded jolts across its facing (at most 8 cm a tick, within 0.6 m of
        // the centre), 300 ticks; at BUG-1956's Ram point and on the first open ramp 0.6 m in from its side wall facing up it.
        NavGrid ng = W.NavGrid;
        ng.WorldToCell(FirstOpen(), out int fx, out int fy);
        (int rx0, int rx1, int ry0, int ry1) = Flood(fx, fy, new HashSet<int> { fy * ng.Width + fx });
        (NVector2 rmid, NVector2 rup, _, float rwidth) = RampShape(rx0, rx1, ry0, ry1);
        NVector2 racross = new(-rup.Y, rup.X);
        foreach ((string where, NVector2 centre, float facing, int ty) in new[]
        {
            (label, at, deg * MathF.PI / 180f, type),
            ("Ram on a ramp 0.6 m in from its side wall", rmid + racross * (rwidth / 2f - 0.6f), MathF.Atan2(rup.Y, rup.X), _rigid[1]),
            ("Catapult on a ramp 0.6 m in from its side wall", rmid - racross * (rwidth / 2f - 0.6f), MathF.Atan2(rup.Y, rup.X) + 0.3f, _rigid[0]),
        })
        {
            var side = new NVector2(-MathF.Sin(facing), MathF.Cos(facing));
            var rng = new Random(1956);
            int slot = SpawnUnit(0, ty, centre);
            if (!Check(slot >= 0, "(R) push: no spawn")) continue;
            NVector2 p = centre;
            Place(slot, p, facing);
            _units.Sync(W, 0f, 1f / 60f);
            Vector3 last = Up(slot);
            float worst = 0f, maxLean = 0f;
            for (int t = 0; t < 300; t++)
            {
                _sim.Tick();
                NVector2 next = centre + side * (float)((rng.NextDouble() * 2 - 1) * 0.6);
                if ((next - p).Length() > 0.08f) next = p + NVector2.Normalize(next - p) * 0.08f;
                if (!ng.WorldToCell(next, out int nx, out int ny) || !ng.IsPassable(nx, ny)) next = p;
                U.PrevPosition[slot] = p;
                U.Position[slot] = next;
                U.PrevFacing[slot] = U.Facing[slot] = facing;
                p = next;
                for (int f = 0; f < 3; f++)
                {
                    _units.Sync(W, f / 3f, 1f / 60f);
                    Vector3 now = Up(slot);
                    worst = Math.Max(worst, Mathf.RadToDeg(now.AngleTo(last)));
                    maxLean = Math.Max(maxLean, Mathf.RadToDeg(now.AngleTo(Vector3.Up)));
                    last = now;
                }
            }
            GD.Print(string.Create(CultureInfo.InvariantCulture, $"(R) {where} ({centre.X:F2}, {centre.Y:F2}) pushed sideways by a crowd, 300 ticks: drawn up changes at most {worst:F3} deg a frame; leans up to {maxLean:F2} deg"));
            Check(worst < FrameBoundDeg, $"(R) {where} pushed sideways: {worst} deg a frame");
            Free(slot);
        }

        // Stopping exactly on each worst point: within 0.5 s on the rule's plane, then constant for 5 s.
        foreach ((string l, int ix, NVector2 p, float d) in WorstPoints)
        {
            int ty = _rigid[ix];
            float facing = d * MathF.PI / 180f;
            var dir = new NVector2(MathF.Cos(facing), MathF.Sin(facing));
            int frames = 0, settledAt = -1, changes = 0;
            DriveReal(ty, p - dir * 3f, dir, facing, 3f, 60, 1f, slot =>
            {
                // Standing on the point: count frames to the rule's plane, then changes.
                Vector3 settled = Vector3.Zero;
                Transform3D settledModel = default;
                for (int t = 0; t < 120; t++)
                {
                    _sim.Tick();
                    Place(slot, p, facing);
                    for (int f = 0; f < 3; f++)
                    {
                        _units.Sync(W, f / 3f, 1f / 60f);
                        frames++;
                        Vector3 rule = Rule(slot, f / 3f);
                        if (settledAt < 0 && _units.ShownTilt(slot) == rule) { settledAt = frames; settled = rule; settledModel = _units.ModelOf(slot)!.Transform; }
                        else if (settledAt >= 0 && (_units.ShownTilt(slot) != settled || _units.ModelOf(slot)!.Transform != settledModel)) changes++;
                    }
                }
            });
            GD.Print(string.Create(CultureInfo.InvariantCulture, $"(R) stopped exactly on {l}: on the rule's plane after {settledAt} frames ({settledAt / 60f:F3} s), then {changes} changes in {(360 - settledAt) / 60f:F1} s"));
            Check(settledAt > 0 && settledAt <= 30 && changes == 0, $"(R) stopped on {l}: settled after {settledAt} frames, {changes} changes");
        }

        // Turning on a ramp's top lip, 6 deg a tick.
        foreach (int ty in _rigid)
        {
            NVector2 mid = RampMiddleOfFirstOpen(out NVector2 up);
            float half = RampHalfAt(mid, up);
            NVector2 lip = mid + up * (half - 0.25f);
            int slot = SpawnUnit(0, ty, lip);
            if (!Check(slot >= 0, "(R) turn: no spawn")) continue;
            float facing = MathF.Atan2(up.Y, up.X);
            Place(slot, lip, facing);
            _units.Sync(W, 0f, 1f / 60f);
            Vector3 last = Up(slot);
            float worst = 0f, worstLag = 0f;
            for (int t = 0; t < 120; t++)
            {
                _sim.Tick();
                U.PrevFacing[slot] = facing;
                facing += 6f * MathF.PI / 180f;
                U.Facing[slot] = facing;
                U.PrevPosition[slot] = U.Position[slot] = lip;
                for (int f = 0; f < 3; f++)
                {
                    _units.Sync(W, f / 3f, 1f / 60f);
                    Vector3 now = Up(slot);
                    worst = Math.Max(worst, Mathf.RadToDeg(now.AngleTo(last)));
                    last = now;
                    float bf = UnitViews.BlendFacing(U.PrevFacing[slot], U.Facing[slot], f / 3f);
                    var yaw = new Basis(Vector3.Up, UnitViews.Yaw(bf));
                    worstLag = Math.Max(worstLag, Mathf.RadToDeg(now.AngleTo(yaw * UnitViews.PlaneUp(Rule(slot, f / 3f)))));
                }
            }
            GD.Print(string.Create(CultureInfo.InvariantCulture, $"(R) {_data.Units[ty].Key} turning 6 deg a tick on a ramp's top lip ({lip.X:F2}, {lip.Y:F2}): drawn up changes at most {worst:F3} deg a frame, at most {worstLag:F2} deg off the rule's plane"));
            Check(worst < FrameBoundDeg, $"(R) {_data.Units[ty].Key} turning on the lip: {worst} deg a frame");
            Free(slot);
        }
    }

    private Vector3 Up(int slot) => _units.ModelOf(slot)!.GlobalTransform.Basis.Y.Normalized();

    // Drives a fresh machine of `type` from `from` along `dir` for `length` m at its data speed, `fps` frames a second at game
    // speed `speed` (ticks when the game clock crosses one; alpha the clock's place between ticks); then `atEnd` (slot) and
    // frees it. Returns the worst frame-to-frame change of the drawn up and the worst gap to the rule's plane (deg).
    private (float Worst, float Lag) DriveReal(int type, NVector2 from, NVector2 dir, float facing, float length, int fps, float speed, Action<int>? atEnd)
    {
        int slot = SpawnUnit(0, type, from);
        if (!Check(slot >= 0, "(R) drive: no spawn")) return (0f, 0f);
        float perTick = _data.Units[type].SpeedPerTick;
        Place(slot, from, facing);
        _units.Sync(W, 0f, 1f / fps);
        Vector3 last = Up(slot);
        float worst = 0f, lag = 0f, d = 0f;
        double clock = 0;
        var yaw = new Basis(Vector3.Up, UnitViews.Yaw(facing));
        while (d < length)
        {
            clock += speed * SimConstants.TicksPerSecond / (double)fps;
            while (clock >= 1.0)
            {
                clock -= 1.0;
                _sim.Tick();
                U.PrevPosition[slot] = from + dir * d;
                d = Math.Min(d + perTick, length);
                U.Position[slot] = from + dir * d;
                U.PrevFacing[slot] = U.Facing[slot] = facing;
            }
            float alpha = (float)clock;
            _units.Sync(W, alpha, 1f / fps);
            Vector3 now = Up(slot);
            worst = Math.Max(worst, Mathf.RadToDeg(now.AngleTo(last)));
            last = now;
            lag = Math.Max(lag, Mathf.RadToDeg(now.AngleTo(yaw * UnitViews.PlaneUp(Rule(slot, alpha)))));
        }
        atEnd?.Invoke(slot);
        Free(slot);
        return (worst, lag);
    }

    private Vector3 Rule(int slot, float alpha)
    {
        var yaw = new Basis(Vector3.Up, UnitViews.Yaw(UnitViews.BlendFacing(U.PrevFacing[slot], U.Facing[slot], alpha)));
        return _units.RulePlane(W.Heightmap, UnitViews.GroundPoint(W, slot, alpha), yaw, U.TypeId[slot]);
    }

    // ---- (U) slot reuse ----

    private void ReuseRows()
    {
        NVector2 mid = RampMiddleOfFirstOpen(out NVector2 up);
        float facing = MathF.Atan2(up.Y, up.X) + 0.5f;
        int figure = -1;
        for (int t = 0; t < _data.Units.Length; t++) if (Array.IndexOf(_rigid, t) < 0 && _units.Models != null && _units.Models.Has(t)) { figure = t; break; }
        int slot = SpawnUnit(0, _rigid[1], mid - up * 12f);
        if (!Check(slot >= 0 && figure >= 0, $"(U) spawn {slot}, figure type {figure}")) return;
        // Mid-glide: from flat ground onto the ramp, one frame.
        Place(slot, mid - up * 12f, facing);
        for (int f = 0; f < 3; f++) _units.Sync(W, f / 3f, 1f / 60f);
        _sim.Tick();
        Place(slot, mid, facing);
        _units.Sync(W, 0f, 1f / 60f);
        Vector3 rule = Rule(slot, 0f);
        bool midGlide = _units.ShownTilt(slot) != rule;
        // The node while tilted: a pure yaw at the ground + half height.
        MeshInstance3D node = _units.ViewOf(slot)!;
        Vector3 g = UnitViews.GroundPoint(W, slot, 0f);
        bool nodeOk = node.Transform.Basis == new Basis(Vector3.Up, UnitViews.Yaw(facing)) && node.Transform.Origin.IsEqualApprox(g + new Vector3(0f, UnitViews.DrawnHeight(_data.Units[_rigid[1]]) / 2f, 0f));
        // Dies mid-glide; a figure takes the slot on the ramp.
        U.Free(Handle(slot));
        _units.Sync(W, 1f / 3f, 1f / 60f);
        int fig = SpawnUnit(0, figure, mid);
        bool figOk = false, otherOk = false;
        Vector3 otherFirst = Vector3.Zero, otherRule = Vector3.Zero;
        if (Check(fig == slot, $"(U) the figure took slot {fig}, not {slot}"))
        {
            Place(fig, mid, facing);
            for (int f = 0; f < 3; f++) _units.Sync(W, f / 3f, 1f / 60f);
            float fs = _data.Units[figure].Scale;
            Transform3D mt = _units.ModelOf(fig)!.Transform;
            figOk = _units.ShownTilt(fig) == Vector3.Zero && mt.Basis.Orthonormalized().IsEqualApprox(Basis.Identity) && mt.Basis.Y.Normalized().IsEqualApprox(Vector3.Up);
            GD.Print($"(U) a figure in the slot the Ram died in mid-glide: shown tilt {_units.ShownTilt(fig)}, model transform {mt} (scale {fs})");
            U.Free(Handle(fig));
            _units.Sync(W, 1f, 1f / 60f);
            int other = SpawnUnit(0, _rigid[0], mid);
            if (Check(other == slot, $"(U) the other machine took slot {other}, not {slot}"))
            {
                Place(other, mid, facing);
                _units.Sync(W, 0.5f, 1f / 60f);
                otherFirst = _units.ShownTilt(other);
                otherRule = Rule(other, 0.5f);
                otherOk = otherRule != Vector3.Zero && otherFirst == otherRule;
                Free(other);
            }
        }
        GD.Print($"(U) Ram mid-glide {midGlide}; its node a pure yaw at ground + half height {nodeOk}; a figure in its slot upright {figOk}; the Catapult in it next shown on the rule's plane at once {otherOk} ({otherFirst} vs {otherRule})");
        Check(midGlide && nodeOk && figOk && otherOk, $"(U) mid-glide {midGlide}, node {nodeOk}, figure {figOk}, other machine {otherOk}");
    }

    // ---- (G) forged models ----

    private static readonly (Vector3 Centre, Vector3 Size)[] Sled = { (new Vector3(0f, 0.3f, 0f), new Vector3(1.2f, 0.6f, 2.4f)) };

    private static readonly (Vector3 Centre, Vector3 Size)[] Spike =
    {
        (new Vector3(0f, 0.6f, 0f), new Vector3(1.2f, 0.6f, 2.4f)),
        (new Vector3(-0.5f, 0.6f, 1.0f), new Vector3(0.05f, 1.2f, 0.05f)), // reaches 0.0, 0.3 m under the body's bottom
    };

    private async Task ForgedRows(string dataDir, string forged, List<string> ids)
    {
        const string root = "res://qa-m6vh11-forged/";
        Pack(root + "forged/qa_sled/qa_sled.glb", Sled);
        Pack(root + "forged/qa_spike/qa_spike.glb", Spike);
        CopyDir(dataDir, forged);
        int patched = 0;
        foreach (string file in Directory.GetFiles(forged, "units.json", SearchOption.AllDirectories))
        {
            JsonNode doc = JsonNode.Parse(File.ReadAllText(file))!;
            JsonArray? units = doc["units"]?.AsArray() ?? (doc as JsonArray);
            if (units == null) continue;
            bool touched = false;
            foreach (JsonNode? u in units)
            {
                if (u?["id"] is not JsonNode idNode) continue;
                string uid = (string)idNode!;
                if (uid == ids[0]) { u["model"] = "forged/qa_sled"; patched++; touched = true; }
                else if (uid == ids[1]) { u["model"] = "forged/qa_spike"; patched++; touched = true; }
            }
            if (touched) File.WriteAllText(file, doc.ToJsonString());
        }
        DataLoadResult big = DataLoader.LoadAll(forged);
        if (!Check(big.Ok && patched == 2, $"(G) forged data: loaded {big.Ok}, {patched} patched")) return;
        GameData keep = _data;
        _data = big.Data!;
        UnitModels.ModelRoot = root;
        try
        {
            StartMatch(_data);
            NVector2 mid = RampMiddleOfFirstOpen(out NVector2 up);
            float half = RampHalfAt(mid, up);
            foreach (string id in new[] { ids[0], ids[1] })
            {
                int type = _data.FindUnit(id);
                bool rigid = _units.Models != null && _units.Models.IsRigid(type);
                Vector4 c = rigid ? _units.Models!.Contacts(type) : default;
                GD.Print($"(G) forged {(id == ids[0] ? "sled" : "spike")} model: rigid {rigid}, contact rectangle {c}, mesh bounds {_units.Models?.MeshBounds(type)}, overhang {string.Join(" ", _units.Models?.Overhang(type) ?? Array.Empty<Vector3>())}");
                if (!Check(rigid, $"(G) forged {id}: not rigid")) continue;
                LoadVerts(type);
                float s = _data.Units[type].Scale;
                float worstSink = 0f, worstHover = 0f;
                bool finite = true;
                foreach (float a in new[] { 0f, half - 0.25f, half, -(half - 0.25f), -half })
                    foreach (float df in new[] { 0f, MathF.PI, MathF.PI / 2f, MathF.PI / 4f })
                    {
                        NVector2 at = mid + up * a;
                        float facing = MathF.Atan2(up.Y, up.X) + df;
                        var ground = new Vector3(at.X, TerrainHeight.At(W.Heightmap, at.X, at.Y), at.Y);
                        Vector3 pl = _units.RulePlane(W.Heightmap, ground, new Basis(Vector3.Up, UnitViews.Yaw(facing)), type);
                        finite &= float.IsFinite(pl.X) && float.IsFinite(pl.Y) && float.IsFinite(pl.Z);
                        var gp = Gaps(_verts[type], Drawn(pl, ground, facing, s), at);
                        worstSink = Math.Max(worstSink, gp.Sink);
                        worstHover = Math.Max(worstHover, gp.Hover);
                    }
                GD.Print(string.Create(CultureInfo.InvariantCulture, $"(G) forged {id}'s model on the ramp's middle, top lip and foot, four facings: finite {finite}; deepest sink {worstSink:F3} m, floats at most {worstHover:F3} m"));
                Check(finite, $"(G) forged {id}: plane not finite");
            }
            await EndMatch();
        }
        finally
        {
            _data = keep;
            UnitModels.ModelRoot = "res://assets/models/";
        }
    }

    // The forged scenes, held: the resource cache keeps only weak references.
    private readonly List<PackedScene> _packed = new();

    private void Pack(string path, (Vector3 Centre, Vector3 Size)[] parts)
    {
        var scene = new PackedScene();
        var node = new Node3D { Name = Path.GetFileNameWithoutExtension(path) };
        var mi = new MeshInstance3D { Name = "Body" };
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        st.SetMaterial(new StandardMaterial3D { ResourceName = UnitModels.TeamMaterialName, AlbedoColor = new Color(0.6f, 0.5f, 0.4f) });
        foreach ((Vector3 c, Vector3 s) in parts)
        {
            Vector3 h = s / 2f;
            Vector3[] v =
            {
                c + new Vector3(-h.X, -h.Y, -h.Z), c + new Vector3(h.X, -h.Y, -h.Z), c + new Vector3(h.X, h.Y, -h.Z), c + new Vector3(-h.X, h.Y, -h.Z),
                c + new Vector3(-h.X, -h.Y, h.Z), c + new Vector3(h.X, -h.Y, h.Z), c + new Vector3(h.X, h.Y, h.Z), c + new Vector3(-h.X, h.Y, h.Z),
            };
            int[] faces = { 0, 1, 2, 0, 2, 3, 5, 4, 7, 5, 7, 6, 4, 0, 3, 4, 3, 7, 1, 5, 6, 1, 6, 2, 3, 2, 6, 3, 6, 7, 4, 5, 1, 4, 1, 0 };
            foreach (int i in faces) st.AddVertex(v[i]);
        }
        mi.Mesh = st.Commit();
        node.AddChild(mi);
        mi.Owner = node;
        scene.Pack(node);
        node.Free();
        scene.TakeOverPath(path);
        _packed.Add(scene);
    }

    // ---- helpers ----

    private float RampHalfAt(NVector2 mid, NVector2 up)
    {
        float half = 0f;
        for (float d = 0.5f; d < 20f; d += 0.5f)
        {
            NVector2 p = mid + up * d;
            if (!W.Heightmap.IsRamp((int)(p.X / MapConstants.CellSize), (int)(p.Y / MapConstants.CellSize))) break;
            half = d + 0.5f;
        }
        return MathF.Floor(half / MapConstants.CellSize) * MapConstants.CellSize;
    }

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
