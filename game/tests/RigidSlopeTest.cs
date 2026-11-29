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
/// M6-V34 (BUG-1955): a rigid model (the manifest's <c>rigidModels</c>; no unit id literal) is tilted to the ground under the
/// four corners of its footprint (<see cref="UnitViews.GroundPlane"/>), a cliff never tips it, and nothing else tilts.
/// </summary>
/// <remarks>
/// Headless, in the scene loop: <c>&amp; $env:GODOT --headless --path game res://tests/RigidSlopeTest.tscn</c>; prints "RIGID SLOPE
/// TEST PASS" or FAIL lines. The seed-1 map's ramp is the one holding its first open ramp cell (scanned as
/// <c>QaM6V33Test</c> row (G) scans), the machine stood at the ramp's middle. Rows, per rigid type:
/// <list type="bullet">
/// <item>(R) on the ramp facing along it, across it and at 45 degrees: every contact point (M6-VH11: the corners of its contact
/// rectangle, the wheels' bottoms, <see cref="UnitModels.Contacts"/>; M6-V34 measured the mesh's ground plan) within 0.05 m of the ground under it; the front still along the sim facing; the slot's node (bars, marks,
/// cargo) upright with a pure yaw; the hp bar at the ground + line + gap and the selection ring the sim radius, each level
/// (windowed: their drawn instances).</item>
/// <item>(E) at the plateau edge row (G) uses, its front over the drop, and (K) at the foot of a cliff facing it: level (no
/// tilt), the model's transform the base's.</item>
/// <item>(L) on flat ground at two facings: the model's transform exactly the base's (scale, feet on the ground), its node's
/// exactly a yaw.</item>
/// <item>(U) a skinned figure and a capsule on the ramp: the base's transforms, nothing tilted; (Y) the machine's slot,
/// tilted on the ramp, freed and reused by a figure there: upright; reused by the next rigid type: tilted to its own
/// footprint.</item>
/// <item>(H) <see cref="UnitViews.ReachedHeight"/>: on the ramp the ground there, over the plateau's drop the plateau, swept 1 cm a
/// step across the ramp's sides and lips never a jump; and <see cref="UnitViews.GroundPlane"/>'s cost a call, 0 bytes allocated.</item>
/// <item>(D) measured, no threshold: driving from the low ground over a ramp to the plateau at game speed 1 (three frames a
/// tick), the largest change of tilt between two frames and between two ticks, and the steepest tilt. The drive and the
/// pictures use the first ramp the match camera sees whole (<c>ViewRamp</c>: no higher ground just south of it), which on
/// seed 1 is not the first open ramp's.</item>
/// </list>
/// Windowed with <c>-- --shots &lt;dir&gt;</c> it saves <c>m6v34-machines-ramp-20m</c> (the rigid types on that ramp, the first
/// facing up it, the next across it) and <c>m6v34-&lt;id&gt;-mid-ramp-20m</c> (half way up while driving).
/// </remarks>
public partial class RigidSlopeTest : Node
{
    private const string Tag = "RIGID SLOPE TEST";

    // docs/01 2026-11-28 (d) (6), the brief's criterion 6: each footprint corner within this of the ground on a ramp (m).
    private const float CornerTolerance = 0.05f;

    private readonly List<string> _failures = new();
    private string? _shots;
    private GameData _data = null!;
    private int[] _rigid = Array.Empty<int>();
    private int[] _skinned = Array.Empty<int>();
    private Match _match = null!;
    private Simulation _sim = null!;
    private UnitViews _units = null!;
    private CombatViews _combat = null!;
    private RtsCamera _camera = null!;

    // The ramp: its middle (sim m), the unit vector up it (sim), the plateau edge cell and the direction of its drop, a cliff
    // foot cell and the direction of its wall, a flat open spot.
    private NVector2 _rampMid, _rampUp, _rampLow, _rampHigh, _edge, _edgeDir, _cliff, _cliffDir, _flat;
    // The ramp the drive and the pictures use (ViewRamp: one the match camera sees), its ends 6 m out.
    private NVector2 _viewMid, _viewUp, _viewLow, _viewHigh;

    private World W => _sim.World;
    private UnitStore U => _sim.World.Units;

    public override async void _Ready()
    {
        string[] args = OS.GetCmdlineUserArgs();
        int at = Array.IndexOf(args, "--shots");
        if (at >= 0 && at + 1 < args.Length && DisplayServer.GetName() != "headless") { _shots = args[at + 1]; Directory.CreateDirectory(_shots); }
        UnitViews.UseModels = true;
        UnitModels.ModelRoot = "res://assets/models/";
        try
        {
            GetTree().Root.Size = new Vector2I(1600, 900);
            await Frames(1);
            DataLoadResult loaded = DataLoader.LoadAll(ProjectSettings.GlobalizePath("res://data"));
            if (!loaded.Ok) throw new InvalidOperationException("data failed to load");
            _data = loaded.Data!;
            JsonNode manifest = JsonNode.Parse(File.ReadAllText(Path.Combine(ProjectSettings.GlobalizePath("res://"), "..", "tools", "asset-manifest.json")))!;
            _rigid = TypesOf(manifest, "rigidModels");
            _skinned = TypesOf(manifest, "models");
            if (Check(_rigid.Length > 0 && _skinned.Length > 0, "no rigidModels or models entries"))
            {
                StartMatch();
                if (Check(FindPlaces(), "the seed-1 map has no ramp, plateau edge, cliff foot or flat spot to stand on"))
                {
                    for (int k = 0; k < _rigid.Length; k++)
                    {
                        RampRows(_rigid[k]);
                        LevelRows(_rigid[k]);
                        FlatRows(_rigid[k]);
                        ReuseRows(_rigid[k], _rigid[(k + 1) % _rigid.Length]);
                    }
                    UprightRows();
                    ReachRows();
                    if (_shots != null) await RampPicture();
                    foreach (int type in _rigid) await DriveRows(type);
                }
                await EndMatch();
            }
        }
        catch (Exception ex)
        {
            _failures.Add($"exception: {ex}");
        }
        foreach (string f in _failures) GD.Print($"{Tag} FAIL: {f}");
        if (_failures.Count == 0) GD.Print($"{Tag} PASS");
        SceneExit.Quit(this, _failures.Count == 0 ? 0 : 1);
    }

    private int[] TypesOf(JsonNode manifest, string section)
    {
        var list = new List<int>();
        foreach (JsonNode? e in manifest[section]?.AsArray() ?? new JsonArray())
        {
            int t = _data.FindUnit((string)e!["id"]!);
            if (Check(t >= 0, $"manifest {section} entry {(string)e["id"]!} is not a unit type of the data")) list.Add(t);
        }
        return list.ToArray();
    }

    // ---- the places ----

    private bool FindPlaces()
    {
        NavGrid g = W.NavGrid;
        Heightmap hm = W.Heightmap;
        int ramp = -1, edge = -1, cliff = -1, flat = -1;
        // QaM6V33Test row (G)'s scan: the first open ramp cell and the first plateau edge.
        for (int y = 4; y < g.Height - 4 && (ramp < 0 || edge < 0); y++)
            for (int x = 4; x < g.Width - 4; x++)
            {
                if (!g.IsPassable(x, y)) continue;
                if (ramp < 0 && hm.IsRamp(x, y) && g.IsPassable(x + 1, y) && g.IsPassable(x - 1, y) && g.IsPassable(x, y + 1) && g.IsPassable(x, y - 1)) ramp = y * g.Width + x;
                if (edge >= 0 || hm.IsRamp(x, y)) continue;
                foreach ((int dx, int dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                    for (int r = 1; r <= 2 && edge < 0; r++)
                        if (!hm.IsRamp(x + dx * r, y + dy * r) && hm.LevelAt(x + dx * r, y + dy * r) < hm.LevelAt(x, y)
                            && g.IsPassable(x - dx, y - dy) && g.IsPassable(x - 2 * dx, y - 2 * dy))
                        {
                            edge = y * g.Width + x;
                            _edgeDir = new NVector2(dx, dy);
                        }
            }
        // A cliff's foot: an open low cell, open behind it, whose neighbour is higher ground that is no ramp.
        // A flat spot: open level ground with no ramp or other level within 3 cells.
        for (int y = 4; y < g.Height - 4 && (cliff < 0 || flat < 0); y++)
            for (int x = 4; x < g.Width - 4; x++)
            {
                if (!g.IsPassable(x, y) || hm.IsRamp(x, y)) continue;
                if (cliff < 0)
                    foreach ((int dx, int dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                        if (cliff < 0 && !hm.IsRamp(x + dx, y + dy) && hm.LevelAt(x + dx, y + dy) > hm.LevelAt(x, y)
                            && g.IsPassable(x - dx, y - dy) && g.IsPassable(x - 2 * dx, y - 2 * dy) && !hm.IsRamp(x - dx, y - dy))
                        {
                            cliff = y * g.Width + x;
                            _cliffDir = new NVector2(dx, dy);
                        }
                if (flat >= 0) continue;
                bool level = true;
                for (int dy = -3; dy <= 3 && level; dy++)
                    for (int dx = -3; dx <= 3 && level; dx++)
                        level = !hm.IsRamp(x + dx, y + dy) && hm.LevelAt(x + dx, y + dy) == hm.LevelAt(x, y) && g.IsPassable(x + dx, y + dy);
                if (level) flat = y * g.Width + x;
            }
        if (ramp < 0 || edge < 0 || cliff < 0 || flat < 0) return false;
        // The ramp holding the first open ramp cell: its cells (4-connected), its middle, and the way up it.
        var seen = new HashSet<int> { ramp };
        var todo = new Queue<int>();
        todo.Enqueue(ramp);
        int minX = int.MaxValue, maxX = int.MinValue, minY = int.MaxValue, maxY = int.MinValue;
        while (todo.Count > 0)
        {
            int c = todo.Dequeue();
            int cx = c % g.Width, cy = c / g.Width;
            (minX, maxX, minY, maxY) = (Math.Min(minX, cx), Math.Max(maxX, cx), Math.Min(minY, cy), Math.Max(maxY, cy));
            foreach ((int dx, int dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            {
                int nx = cx + dx, ny = cy + dy, n = ny * g.Width + nx;
                if ((uint)nx < (uint)g.Width && (uint)ny < (uint)g.Height && hm.IsRamp(nx, ny) && seen.Add(n)) todo.Enqueue(n);
            }
        }
        (_rampMid, _rampUp, float half) = RampShape(minX, maxX, minY, maxY);
        _rampLow = _rampMid - _rampUp * (half + 6f);
        _rampHigh = _rampMid + _rampUp * (half + 6f);
        (_viewMid, _viewUp, float viewHalf) = ViewRamp();
        if (viewHalf <= 0f) viewHalf = half;
        _viewLow = _viewMid - _viewUp * (viewHalf + 6f);
        _viewHigh = _viewMid + _viewUp * (viewHalf + 6f);
        _edge = g.CellCenter(edge % g.Width, edge / g.Width);
        _cliff = g.CellCenter(cliff % g.Width, cliff / g.Width);
        _flat = g.CellCenter(flat % g.Width, flat / g.Width);
        GD.Print(string.Create(CultureInfo.InvariantCulture,
            $"places: ramp of {seen.Count} cells (first open cell {ramp}) from ({minX}, {minY}) to ({maxX}, {maxY}), middle ({_rampMid.X:F1}, {_rampMid.Y:F1}) at {TerrainHeight.At(hm, _rampMid.X, _rampMid.Y):F2} m, up toward ({_rampUp.X}, {_rampUp.Y}); the drive's ramp middle ({_viewMid.X:F1}, {_viewMid.Y:F1}), up toward ({_viewUp.X}, {_viewUp.Y}); plateau edge ({_edge.X:F1}, {_edge.Y:F1}) dropping toward ({_edgeDir.X}, {_edgeDir.Y}); cliff foot ({_cliff.X:F1}, {_cliff.Y:F1}) walled toward ({_cliffDir.X}, {_cliffDir.Y}); flat ({_flat.X:F1}, {_flat.Y:F1})"));
        return true;
    }

    // A ramp's middle (sim m), the unit vector up it and its half length (m), from its cells' bounds.
    private (NVector2 Mid, NVector2 Up, float Half) RampShape(int minX, int maxX, int minY, int maxY)
    {
        Heightmap hm = W.Heightmap;
        float cs = MapConstants.CellSize;
        var mid = new NVector2((minX + maxX + 1) * cs / 2f, (minY + maxY + 1) * cs / 2f);
        Span<float> corners = stackalloc float[4];
        TerrainHeight.CellCorners(hm, (minX + maxX) / 2, (minY + maxY) / 2, corners);
        bool alongX = corners[0] != corners[1];
        float half = alongX ? (maxX - minX + 1) * cs / 2f : (maxY - minY + 1) * cs / 2f;
        NVector2 axis = alongX ? new NVector2(1f, 0f) : new NVector2(0f, 1f);
        float a = TerrainHeight.At(hm, (mid + axis * half * 0.9f).X, (mid + axis * half * 0.9f).Y);
        float b = TerrainHeight.At(hm, (mid - axis * half * 0.9f).X, (mid - axis * half * 0.9f).Y);
        return (mid, a > b ? axis : -axis, half);
    }

    // For the pictures and the drive (windowed the match camera looks north from the south, so higher ground south of a ramp
    // hides it): the first ramp, in map order, with open ground at both ends and nothing south of it within 30 m higher
    // than its top; the first open ramp's when none.
    private (NVector2 Mid, NVector2 Up, float Half) ViewRamp()
    {
        NavGrid g = W.NavGrid;
        Heightmap hm = W.Heightmap;
        var seen = new HashSet<int>();
        for (int y = 2; y < g.Height - 2; y++)
            for (int x = 2; x < g.Width - 2; x++)
            {
                if (!hm.IsRamp(x, y) || !seen.Add(y * g.Width + x)) continue;
                int minX = x, maxX = x, minY = y, maxY = y;
                var todo = new Queue<int>();
                todo.Enqueue(y * g.Width + x);
                while (todo.Count > 0)
                {
                    int c = todo.Dequeue(), cx = c % g.Width, cy = c / g.Width;
                    (minX, maxX, minY, maxY) = (Math.Min(minX, cx), Math.Max(maxX, cx), Math.Min(minY, cy), Math.Max(maxY, cy));
                    foreach ((int dx, int dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                    {
                        int nx = cx + dx, ny = cy + dy;
                        if ((uint)nx < (uint)g.Width && (uint)ny < (uint)g.Height && hm.IsRamp(nx, ny) && seen.Add(ny * g.Width + nx)) todo.Enqueue(ny * g.Width + nx);
                    }
                }
                (NVector2 mid, NVector2 up, float half) = RampShape(minX, maxX, minY, maxY);
                NVector2 low = mid - up * (half + 6f), high = mid + up * (half + 6f);
                if (!g.WorldToCell(low, out int lx, out int ly) || !g.WorldToCell(high, out int hx, out int hy) || !g.IsPassable(lx, ly) || !g.IsPassable(hx, hy)) continue;
                float top = TerrainHeight.At(hm, high.X, high.Y);
                bool clear = true;
                for (float sy = 2f; sy <= 30f && clear; sy += 2f)
                    for (float sx = -10f; sx <= 10f && clear; sx += 2f)
                        clear = TerrainHeight.At(hm, mid.X + sx, (maxY + 1) * MapConstants.CellSize + sy) <= top;
                if (clear) return (mid, up, half);
            }
        return (_rampMid, _rampUp, 0f);
    }

    // ---- (R) on the ramp ----

    private void RampRows(int type)
    {
        string id = _data.Units[type].Key;
        int slot = SpawnUnit(0, type, _rampMid);
        if (!Check(slot >= 0, $"(R) {id}: no spawn")) return;
        float axis = MathF.Atan2(_rampUp.Y, _rampUp.X);
        var rings = _match.GetNode<SelectionRings>("World3D/SelectionRings");
        U.Hp[slot] = Math.Max(1, U.Hp[slot] / 2); // hurt, in this test's own world: the bar shows
        foreach ((string label, float facing) in new[] { ("along", axis), ("across", axis + MathF.PI / 2f), ("at 45 deg", axis + MathF.PI / 4f) })
        {
            Place(slot, _rampMid, facing);
            _units.Sync(W, 1f);
            _combat.Sync(W, 1f);
            rings.Sync(W, 1f, new[] { Handle(slot) });
            (float over, float under) = CornerGaps(slot, type);
            Vector3 tilt = _units.ShownTilt(slot);
            Node3D model = _units.ModelOf(slot)!;
            MeshInstance3D view = _units.ViewOf(slot)!;
            float slopeDeg = Mathf.RadToDeg(model.GlobalTransform.Basis.Y.Normalized().AngleTo(Vector3.Up));
            // The heading: the model's front flattened, against the sim facing.
            Vector3 front = -model.GlobalTransform.Basis.Z;
            front.Y = 0f;
            float headingDeg = Mathf.RadToDeg(front.Normalized().AngleTo(new Vector3(MathF.Cos(facing), 0f, MathF.Sin(facing))));
            bool upright = view.Transform.Basis.Y.IsEqualApprox(Vector3.Up) && view.Transform.Basis.IsEqualApprox(new Basis(Vector3.Up, UnitViews.Yaw(facing)));
            float ground = UnitViews.GroundPoint(W, slot, 1f).Y;
            float barScale = _combat.BarLengthNow / CombatViews.BarLength;
            float wantBar = ground + _units.OverlayLine(type) + CombatViews.BarGap * barScale;
            (float barY, bool barLevel, bool ringLevel) = DrawnOverlays(slot);
            GD.Print(string.Create(CultureInfo.InvariantCulture,
                $"(R) {id} on the ramp facing {label} ({Mathf.RadToDeg(facing):F0} deg): contact points at most {over:F3} m over the ground and {under:F3} m under it; tilted {slopeDeg:F1} deg (slopes {tilt.X:F3} / {tilt.Y:F3}, lift {tilt.Z:F3}); heading {headingDeg:F2} deg off the facing; node upright {upright}; ring {rings.ShownRadius(0):F3} m; bar {(float.IsNaN(barY) ? "(headless)" : barY.ToString("F3", CultureInfo.InvariantCulture))} want {wantBar:F3}, bar level {barLevel}, ring level {ringLevel}"));
            Check(over <= CornerTolerance && under <= CornerTolerance, $"(R) {id} facing {label}: a contact point {over:F3} m over / {under:F3} m under the ground, want within {CornerTolerance}");
            Check(slopeDeg > 1f, $"(R) {id} facing {label}: drawn level ({slopeDeg:F2} deg) on a ramp");
            Check(headingDeg < 0.05f, $"(R) {id} facing {label}: its front is {headingDeg:F3} deg off the sim facing");
            Check(upright, $"(R) {id} facing {label}: the slot's node (bars, marks, cargo) is not an upright yaw: {view.Transform.Basis}");
            Check(Math.Abs(rings.ShownRadius(0) - U.Radius[slot] * SelectionRings.RadiusScale) < 1e-4f, $"(R) {id} facing {label}: ring {rings.ShownRadius(0)}, want the sim radius x {SelectionRings.RadiusScale}");
            Check(Math.Abs(_combat.BarLineOf(type) - _units.OverlayLine(type)) < 1e-6f && barLevel && ringLevel && (float.IsNaN(barY) || Math.Abs(barY - wantBar) < 1e-3f),
                $"(R) {id} facing {label}: bar line {_combat.BarLineOf(type)} (units {_units.OverlayLine(type)}), bar at {barY} want {wantBar}, bar level {barLevel}, ring level {ringLevel}");
        }
        Free(slot);
    }

    // The highest and lowest of the model's four contact points (M6-VH11: the corners of its contact rectangle, the wheels'
    // bottoms, at its lowest vertex; M6-V34 measured the outline's corners) against the ground under each (m; over >= 0,
    // under >= 0).
    private (float Over, float Under) CornerGaps(int slot, int type)
    {
        Aabb box = _units.Models!.MeshBounds(type);
        Vector4 rect = _units.Models.Contacts(type);
        Transform3D x = _units.ModelOf(slot)!.GlobalTransform;
        float over = 0f, under = 0f;
        foreach (float cx in new[] { rect.X, rect.Y })
            foreach (float cz in new[] { rect.Z, rect.W })
            {
                Vector3 c = x * new Vector3(cx, box.Position.Y, cz);
                float d = c.Y - TerrainHeight.At(W.Heightmap, c.X, c.Z);
                over = Math.Max(over, d);
                under = Math.Max(under, -d);
            }
        return (over, under);
    }

    // Windowed: the hp bar's drawn centre y and whether the bar and the ring instances are level (their up is world up);
    // headless the MultiMeshes keep no instance transforms, so (NaN, true, true).
    private (float BarY, bool BarLevel, bool RingLevel) DrawnOverlays(int slot)
    {
        if (DisplayServer.GetName() == "headless") return (float.NaN, true, true);
        float barY = float.NaN;
        bool barLevel = false, ringLevel = false;
        for (int k = 0; k < _combat.ShownBars; k++)
        {
            if (_combat.BarSlot(k) != slot) continue;
            foreach (Node n in _combat.FindChildren("*", "MultiMeshInstance3D", true, false))
            {
                MultiMesh? mm = ((MultiMeshInstance3D)n).Multimesh;
                if (mm == null || mm.TransformFormat != MultiMesh.TransformFormatEnum.Transform3D || k >= mm.VisibleInstanceCount) continue;
                Transform3D t = ((MultiMeshInstance3D)n).GlobalTransform * mm.GetInstanceTransform(k);
                if (Math.Abs(mm.GetInstanceTransform(k).Basis.X.Length() - _combat.BarLengthOf(k)) > 1e-4f) continue;
                barY = t.Origin.Y;
                // A billboard bar faces the camera: level means its long side (x) has no rise.
                barLevel = Math.Abs(t.Basis.X.Normalized().Y) < 1e-4f;
            }
        }
        var rings = _match.GetNode<SelectionRings>("World3D/SelectionRings");
        if (rings.Multimesh is MultiMesh rm && rm.VisibleInstanceCount > 0)
        {
            Transform3D t = rings.GlobalTransform * rm.GetInstanceTransform(0);
            ringLevel = Math.Abs(t.Basis.X.Normalized().Y) < 1e-4f && Math.Abs(t.Basis.Z.Normalized().Y) < 1e-4f;
        }
        return (barY, barLevel, ringLevel);
    }

    // ---- (E) plateau edge, (K) cliff foot ----

    private void LevelRows(int type)
    {
        string id = _data.Units[type].Key;
        foreach ((string label, NVector2 at, NVector2 dir) in new[] { ("plateau edge, front over the drop", _edge, _edgeDir), ("cliff foot, front to the wall", _cliff, _cliffDir) })
        {
            int slot = SpawnUnit(0, type, at - dir * 2f);
            if (!Check(slot >= 0, $"(E) {id} {label}: no spawn")) continue;
            float facing = MathF.Atan2(dir.Y, dir.X);
            Place(slot, at, facing);
            _units.Sync(W, 1f);
            Vector3 tilt = _units.ShownTilt(slot);
            bool isBase = _units.ModelOf(slot)!.Transform == BaseTransform(type);
            (float over, float under) = InnerGaps(slot, type, at, dir);
            GD.Print(string.Create(CultureInfo.InvariantCulture,
                $"(E) {id} at the {label} ({at.X:F1}, {at.Y:F1}): tilt {tilt}, the model's transform the base's {isBase}; its corners on its own side of the edge {over:F2} m over / {under:F2} m under the ground"));
            Check(tilt == Vector3.Zero && isBase, $"(E) {id} at the {label}: tilted {tilt} (want level: a cliff never tips it)");
            Check(over < 0.005f && under < 0.005f, $"(E) {id} at the {label}: corners on its own side {over:F3} over / {under:F3} under");
            Free(slot);
        }
    }

    // As CornerGaps, for the two contact points on the machine's own (back) side of an edge ahead along `dir`.
    private (float Over, float Under) InnerGaps(int slot, int type, NVector2 at, NVector2 dir)
    {
        Aabb box = _units.Models!.MeshBounds(type);
        Vector4 rect = _units.Models.Contacts(type);
        Transform3D x = _units.ModelOf(slot)!.GlobalTransform;
        float over = 0f, under = 0f;
        foreach (float cx in new[] { rect.X, rect.Y })
            foreach (float cz in new[] { rect.Z, rect.W })
            {
                Vector3 c = x * new Vector3(cx, box.Position.Y, cz);
                if ((c.X - at.X) * dir.X + (c.Z - at.Y) * dir.Y > 0f) continue; // ahead: over the drop or in the wall
                float d = c.Y - TerrainHeight.At(W.Heightmap, c.X, c.Z);
                over = Math.Max(over, d);
                under = Math.Max(under, -d);
            }
        return (over, under);
    }

    // ---- (L) flat ground ----

    private void FlatRows(int type)
    {
        string id = _data.Units[type].Key;
        int slot = SpawnUnit(0, type, _flat);
        if (!Check(slot >= 0, $"(L) {id}: no spawn")) return;
        foreach (float facing in new[] { 0.3f, 2.2f })
        {
            Place(slot, _flat, facing);
            _units.Sync(W, 1f);
            Transform3D model = _units.ModelOf(slot)!.Transform, view = _units.ViewOf(slot)!.Transform;
            bool exact = model == BaseTransform(type) && view.Basis == new Basis(Vector3.Up, UnitViews.Yaw(facing)) && _units.ShownTilt(slot) == Vector3.Zero;
            GD.Print($"(L) {id} on flat ground facing {Mathf.RadToDeg(facing):F0} deg: model {model} (the base's {model == BaseTransform(type)}), node a pure yaw {view.Basis == new Basis(Vector3.Up, UnitViews.Yaw(facing))}");
            Check(exact, $"(L) {id} on flat ground facing {facing}: model {model}, want exactly {BaseTransform(type)}; node {view.Basis}");
        }
        Free(slot);
    }

    // The transform a model gets in its slot's node before any tilt (UnitViews.SetType): the data scale, feet on the ground.
    private Transform3D BaseTransform(int type)
    {
        float s = _data.Units[type].Scale;
        return new Transform3D(Basis.Identity.Scaled(new Vector3(s, s, s)), new Vector3(0f, -(UnitViews.DrawnHeight(_data.Units[type]) / 2f), 0f));
    }

    // ---- (U) figures and capsules, (Y) slot reuse ----

    private void UprightRows()
    {
        int figure = _skinned[0];
        int capsule = 0;
        while (capsule < _data.Units.Length && _units.DrawsModel(capsule)) capsule++;
        if (!Check(capsule < _data.Units.Length, "(U) no capsule type")) return;
        float facing = MathF.Atan2(_rampUp.Y, _rampUp.X) + 0.4f;
        int f = SpawnUnit(0, figure, _rampMid + new NVector2(_rampUp.Y, _rampUp.X) * 1.5f);
        int c = SpawnUnit(0, capsule, _rampMid - new NVector2(_rampUp.Y, _rampUp.X) * 1.5f);
        if (!Check(f >= 0 && c >= 0, "(U) a spawn failed")) return;
        Place(f, _rampMid + new NVector2(_rampUp.Y, _rampUp.X) * 1.5f, facing);
        Place(c, _rampMid - new NVector2(_rampUp.Y, _rampUp.X) * 1.5f, facing);
        _units.Sync(W, 1f);
        Transform3D fm = _units.ModelOf(f)!.Transform;
        Basis cb = _units.ViewOf(c)!.Transform.Basis, fb = _units.ViewOf(f)!.Transform.Basis;
        var yaw = new Basis(Vector3.Up, UnitViews.Yaw(facing));
        GD.Print($"(U) on the ramp: the {_data.Units[figure].Key} figure's model the base's {fm == BaseTransform(figure)}, its node a pure yaw {fb == yaw}; the {_data.Units[capsule].Key} capsule's node a pure yaw {cb == yaw}");
        Check(fm == BaseTransform(figure) && fb == yaw && _units.ShownTilt(f) == Vector3.Zero, $"(U) the figure on the ramp is tilted: model {fm}, node {fb}");
        Check(cb == yaw && _units.ModelOf(c) == null, $"(U) the capsule on the ramp is tilted: node {cb}");
        Free(f);
        Free(c);
    }

    private void ReuseRows(int type, int next)
    {
        string id = _data.Units[type].Key;
        int slot = SpawnUnit(0, type, _rampMid);
        if (!Check(slot >= 0, $"(Y) {id}: no spawn")) return;
        float facing = MathF.Atan2(_rampUp.Y, _rampUp.X);
        Place(slot, _rampMid, facing);
        _units.Sync(W, 1f);
        bool wasTilted = _units.ShownTilt(slot) != Vector3.Zero;
        Free(slot);
        int figure = SpawnUnit(1, _skinned[0], _rampMid);
        bool same = figure == slot;
        if (same)
        {
            Place(figure, _rampMid, facing);
            _units.Sync(W, 1f);
        }
        bool upright = same && _units.ModelOf(figure)!.Transform == BaseTransform(_skinned[0]) && _units.ShownTilt(figure) == Vector3.Zero && _units.AnimatorOf(figure) != null;
        if (figure >= 0) Free(figure);
        int machine = SpawnUnit(0, next, _rampMid);
        bool sameAgain = machine == slot;
        float over = float.NaN, under = float.NaN;
        bool ownTilt = false;
        if (sameAgain)
        {
            Place(machine, _rampMid, facing);
            _units.Sync(W, 1f);
            (over, under) = CornerGaps(machine, next);
            // M6-VH11: the rule's plane on its own contact points and overhang (UnitViews.RulePlane).
            Vector3 want = _units.RulePlane(W.Heightmap, UnitViews.GroundPoint(W, machine, 1f), new Basis(Vector3.Up, UnitViews.Yaw(facing)), next);
            ownTilt = _units.ShownTilt(machine) == want && want != Vector3.Zero;
        }
        GD.Print(string.Create(CultureInfo.InvariantCulture,
            $"(Y) {id} tilted on the ramp ({wasTilted}), freed: slot {slot} reused by a figure ({same}): upright {upright}; then by the {_data.Units[next].Key} ({sameAgain}): its own footprint's tilt {ownTilt}, corners {over:F3} over / {under:F3} under"));
        Check(wasTilted && same && upright, $"(Y) {id}: tilted {wasTilted}, figure took the slot {same}, upright {upright}");
        Check(sameAgain && ownTilt && over <= CornerTolerance && under <= CornerTolerance, $"(Y) {id} -> {_data.Units[next].Key}: same slot {sameAgain}, own tilt {ownTilt}, corners {over} / {under}");
        if (machine >= 0) Free(machine);
    }

    // ---- (H) the ground as reached from the centre ----

    // UnitViews.ReachedHeight: on joined ground the height there; over a drop the near side's; sweeping a point across the
    // ramp's side wall (from the middle out to the side) or a cliff, the reading never jumps.
    private void ReachRows()
    {
        Heightmap hm = W.Heightmap;
        int joinedOff = 0;
        foreach (NVector2 d in new[] { new NVector2(0f, 1.3f), new NVector2(1.3f, 0f), new NVector2(-0.9f, 0.9f), new NVector2(0.7f, -1.1f) })
        {
            NVector2 p = _rampMid + d;
            if (UnitViews.ReachedHeight(hm, _rampMid.X, _rampMid.Y, p.X, p.Y) != TerrainHeight.At(hm, p.X, p.Y)) joinedOff++;
        }
        float plateau = TerrainHeight.At(hm, _edge.X, _edge.Y), dropWorst = 0f, dropGround = float.MaxValue;
        for (float s = 0f; s <= 4f; s += 0.05f)
        {
            NVector2 p = _edge + _edgeDir * s;
            dropWorst = Math.Max(dropWorst, Math.Abs(UnitViews.ReachedHeight(hm, _edge.X, _edge.Y, p.X, p.Y) - plateau));
            dropGround = Math.Min(dropGround, TerrainHeight.At(hm, p.X, p.Y));
        }
        // From the ramp's middle out across its side (and its side wall) and across the ramp's top lip, 1 cm a step.
        NVector2 across = new(_rampUp.Y, _rampUp.X);
        float worstStep = 0f, rawStep = 0f;
        foreach (NVector2 dir in new[] { across, -across, _rampUp, -_rampUp })
        {
            float last = UnitViews.ReachedHeight(hm, _rampMid.X, _rampMid.Y, _rampMid.X, _rampMid.Y), lastRaw = TerrainHeight.At(hm, _rampMid.X, _rampMid.Y);
            for (int k = 1; k <= 700; k++)
            {
                NVector2 p = _rampMid + dir * (k * 0.01f);
                float h = UnitViews.ReachedHeight(hm, _rampMid.X, _rampMid.Y, p.X, p.Y), raw = TerrainHeight.At(hm, p.X, p.Y);
                worstStep = Math.Max(worstStep, Math.Abs(h - last));
                rawStep = Math.Max(rawStep, Math.Abs(raw - lastRaw));
                (last, lastRaw) = (h, raw);
            }
        }
        GD.Print(string.Create(CultureInfo.InvariantCulture,
            $"(H) reached ground: {joinedOff} of 4 points on the ramp read off the ground there; over the plateau's drop (ground down to {dropGround:F2} m) at most {dropWorst:F3} m off the plateau's {plateau:F2}; swept 7 m out from the ramp's middle four ways, 1 cm a step: the largest step {worstStep:F4} m (the ground itself {rawStep:F2} m)"));
        Check(joinedOff == 0, $"(H) {joinedOff} points on the ramp read off the ground under them");
        Check(dropWorst == 0f && dropGround < plateau - 1f, $"(H) over the drop: {dropWorst} m off the plateau (ground down to {dropGround})");
        Check(worstStep < 0.01f && rawStep > 1f, $"(H) the reached ground jumps {worstStep} m in a 1 cm step (the ground {rawStep} m)");

        // The per-frame cost and allocation of one machine's tilt on the ramp (M6-VH11: the rule's plane on the contact points
        // with the crest's and the overhang's readings, UnitViews.RulePlane, what Sync reads for a moving machine).
        int costType = _rigid[0];
        var ground = new Vector3(_rampMid.X, TerrainHeight.At(hm, _rampMid.X, _rampMid.Y), _rampMid.Y);
        Vector3 sum = Vector3.Zero;
        for (int k = 0; k < 1000; k++) sum += _units.RulePlane(hm, ground, new Basis(Vector3.Up, k * 0.01f), costType); // warm
        var watch = new System.Diagnostics.Stopwatch(); // made before the count: the Stopwatch itself is 40 bytes
        long bytes = GC.GetAllocatedBytesForCurrentThread();
        watch.Start();
        const int calls = 100_000;
        for (int k = 0; k < calls; k++) sum += _units.RulePlane(hm, ground, new Basis(Vector3.Up, k * 0.001f), costType);
        watch.Stop();
        long allocated = GC.GetAllocatedBytesForCurrentThread() - bytes;
        GD.Print(string.Create(CultureInfo.InvariantCulture,
            $"(H) cost: {calls} RulePlane calls on the ramp (turning) in {watch.Elapsed.TotalMilliseconds:F1} ms, {watch.Elapsed.TotalMilliseconds * 1000.0 / calls:F2} us a machine a frame, {allocated} bytes allocated (checksum {sum.Length():F0})"));
        Check(allocated == 0, $"(H) RulePlane allocated {allocated} bytes over {calls} calls");
    }

    // ---- (D) driving over the ramp ----

    private async Task DriveRows(int type)
    {
        string id = _data.Units[type].Key;
        int slot = SpawnUnit(0, type, _viewLow);
        if (!Check(slot >= 0, $"(D) {id}: no spawn")) return;
        _sim.Enqueue(Command.Move(0, Handle(slot), _viewHigh));
        Vector3 lastUp = Vector3.Up, tickUp = Vector3.Up;
        float worstFrame = 0f, worstTick = 0f, steepest = 0f;
        NVector2 worstAt = default;
        int frames = 0;
        bool shot = false;
        for (int t = 0; t < 600 && (U.State[slot] == UnitState.Moving || t < 3); t++)
        {
            _sim.Tick();
            // Game speed 1 at 60 frames a second: three frames a tick.
            for (int f = 0; f < 3; f++)
            {
                _units.Sync(W, f / 3f, 1f / 60f);
                Vector3 up = _units.ModelOf(slot)!.GlobalTransform.Basis.Y.Normalized();
                float step = Mathf.RadToDeg(up.AngleTo(lastUp));
                if (step > worstFrame) (worstFrame, worstAt) = (step, U.Position[slot]);                steepest = Math.Max(steepest, Mathf.RadToDeg(up.AngleTo(Vector3.Up)));
                lastUp = up;
                frames++;
            }
            float tickStep = Mathf.RadToDeg(lastUp.AngleTo(tickUp));
            worstTick = Math.Max(worstTick, tickStep);
            tickUp = lastUp;
            // Half way up: the first tick its place along the ramp passes the ramp's middle.
            if (_shots != null && !shot && NVector2.Dot(U.Position[slot] - _viewMid, _viewUp) >= 0f)
            {
                shot = true;
                _camera.SetZoom(CameraLimits.MinZoom);
                _camera.SetFocus(U.Position[slot].X, U.Position[slot].Y + 1f);
                await Shot($"m6v34-{id}-mid-ramp-20m");
            }
        }
        float rise = TerrainHeight.At(W.Heightmap, U.Position[slot].X, U.Position[slot].Y) - TerrainHeight.At(W.Heightmap, _viewLow.X, _viewLow.Y);
        GD.Print(string.Create(CultureInfo.InvariantCulture,
            $"(D) {id} driven from ({_viewLow.X:F1}, {_viewLow.Y:F1}) over the ramp to ({U.Position[slot].X:F1}, {U.Position[slot].Y:F1}) ({rise:F1} m up), {frames} frames at game speed 1: the largest change of tilt {worstFrame:F2} deg between two frames (at ({worstAt.X:F1}, {worstAt.Y:F1})), {worstTick:F2} deg between two ticks; steepest {steepest:F1} deg"));
        Check(rise > 1f, $"(D) {id}: it did not climb the ramp ({rise:F2} m)");
        Free(slot);
    }

    private async Task RampPicture()
    {
        var slots = new List<int>();
                for (int k = 0; k < _rigid.Length; k++)
        {
            // Along the ramp, 4.2 m apart: the first facing up it (pitched), the next across it (rolled), and so on.
            NVector2 at = _viewMid + _viewUp * ((k - (_rigid.Length - 1) / 2f) * 4.2f);
            int slot = SpawnUnit(k % 2, _rigid[k], at);
            if (slot < 0) continue;
            Place(slot, at, MathF.Atan2(_viewUp.Y, _viewUp.X) + (k % 2 == 0 ? 0f : MathF.PI / 2f));
            slots.Add(slot);
        }
        _camera.SetZoom(CameraLimits.MinZoom);
        _camera.SetFocus(_viewMid.X, _viewMid.Y + 1f);
        await Shot("m6v34-machines-ramp-20m");
        foreach (int s in slots) Free(s);
    }

    // ---- helpers ----

    // Stands slot `slot` at `at` facing `facing` (this test's own world; the view only reads it): no interpolation.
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

    private void StartMatch()
    {
        _match = GD.Load<PackedScene>("res://scenes/Match.tscn").Instantiate<Match>();
        AddChild(_match);
        _match.Start(_data, LaunchOptions.Parse(new[] { "--seed", "1", "--units", "0", "--no-bases", "--mute", "--players", "2", "--no-fog", "--no-combat" }));
        var runner = _match.GetNode<SimRunner>("SimRunner");
        runner.ProcessMode = ProcessModeEnum.Disabled; // ticked here
        _sim = runner.Simulation!;
        _units = _match.GetNode<UnitViews>("World3D/UnitViews");
        _combat = _match.GetNode<CombatViews>("World3D/CombatViews");
        _camera = _match.GetNode<RtsCamera>("RtsCamera");
        _camera.EdgePanEnabled = false;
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

    private async Task Shot(string name)
    {
        await Frames(6);
        for (int i = 0; i < 3; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        Image img = GetViewport().GetTexture().GetImage();
        string path = Path.Combine(_shots!, name + ".png");
        GD.Print($"screenshot {path} ({img.SavePng(path)})");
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
