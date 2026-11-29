using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using Godot;
using Rts.Sim;
using Rts.Sim.Combat;
using Rts.Sim.Commands;
using Rts.Sim.Data;
using Rts.Sim.Entities;
using Rts.Sim.Map;
using Rts.Sim.ViewApi;
using NVector2 = System.Numerics.Vector2;

namespace Rts.Game.Tests;

/// <summary>
/// M6-V33: a unit model with no skeleton (the Malazan Catapult and, since M6-V34, the Whirlwind Battering Ram, built by the
/// import tooling from kit parts) is drawn rigid:
/// no animation player and no clip in any state, its front along the sim's facing, its team surface in the player colour, its
/// bars over the drawn mesh's top, and fog, stealth, death and slot reuse as for a figure.
/// </summary>
/// <remarks>
/// Headless, in the scene loop: <c>&amp; $env:GODOT --headless --path game res://tests/RigidModelTest.tscn</c>; prints "RIGID MODEL
/// TEST PASS" or FAIL lines. The types are the manifest's <c>rigidModels</c> entries (no unit id literal). Rows:
/// <list type="bullet">
/// <item>(W) each is drawn as its model, rigid (no skeleton), with no animation library; every <c>models</c> entry is a skinned type.</item>
/// <item>(S) its size at scale 1 read from the mesh (M6-V34: 2.0-2.8 m long, at most 1.8 m wide, 1.0-2.2 m tall), triangles at
/// most its manifest entry's <c>maxTriangles</c> and the largest figure's; the origin on the ground under the plan's centre.</item>
/// <item>(C) standing, moving and attacking (real sim states, a target in range; M6-V34: an enemy building for a machine whose
/// attack takes buildings only) its slot has no animation player and shows no clip, and the crowd schedule never counts it.</item>
/// <item>(F) ordered east, then north: at rest its front (the model's -Z) is within 5 degrees of the sim's facing, and the kit
/// roles that mark its ends (<c>FacingMarks</c>: a bucket behind its centre, an iron head ahead) are where they belong; while it
/// turns, at alphas 0, 0.5 and 1, its node's yaw is
/// <see cref="UnitViews.Yaw"/> of <see cref="UnitViews.BlendFacing"/> (a figure's interpolation; a Heavy Infantry given the same
/// orders is checked by the same rule).</item>
/// <item>(T) for each player colour the setup offers (<see cref="UiText.ColourCount"/>), its team material draws a team texel in
/// that colour's hue (the shader's rule on the atlas, as <c>BuildingModelTest</c>'s pixel rows), every other texel the same in
/// every colour; two players' machines side by side carry different team materials; M6-V34 measures (printed) each colour's
/// team texel against the machine's nearest other tile and names the two faintest.</item>
/// <item>(B) a hurt one's hp bar sits at the drawn mesh's top times the data scale plus <see cref="CombatViews.BarGap"/> (times the
/// zoom's bar scale) over the ground, at scale 1 and at a forged scale 1.5 (the model scaled uniformly, its origin on the
/// ground plane <see cref="UnitViews.GroundPlane"/> gives: the start block's edge meets a ramp's lip, M6-V34); its selection
/// ring keeps the sim radius.</item>
/// <item>(V) fog: an enemy one out of sight is hidden and shown when seen, as a figure beside it; stealth (a forged
/// <c>stillStealth</c> on both): hidden as the figure is; death: hidden on the first sync after the tick its death event is
/// raised; slot reuse rigid, skinned, capsule, rigid: no stale mesh, material, model or player.</item>
/// <item>(X) models off, the file missing and a Git LFS pointer in its place: its capsule (the loop reads the log for ERROR).</item>
/// </list>
/// Windowed with <c>-- --shots &lt;dir&gt;</c> it saves <c>m6v34-&lt;id&gt;-colours-&lt;a&gt;-&lt;b&gt;-40m</c> / <c>-20m</c> (four players'
/// machines, each beside its faction's line unit, the faction's siege works behind), <c>m6v34-&lt;id&gt;-40m</c> (beside the other
/// rigid types, two soldiers and its siege works) and <c>m6v34-&lt;id&gt;-attack-20m</c> / <c>-40m</c> (one attacking toward the
/// camera: its firing side). The slopes are <c>RigidSlopeTest</c>'s.
/// </remarks>
public partial class RigidModelTest : Node
{
    private const string Tag = "RIGID MODEL TEST";

    private readonly List<string> _failures = new();
    private string? _shots;
    private string _scratch = "";
    private GameData _data = null!;
    private JsonNode _manifest = null!;
    private int[] _rigid = Array.Empty<int>();
    private int[] _skinned = Array.Empty<int>();
    private Match _match = null!;
    private Simulation _sim = null!;
    private UnitViews _units = null!;
    private CombatViews _combat = null!;
    private RtsCamera _camera = null!;

    private World W => _sim.World;
    private UnitStore U => _sim.World.Units;

    public override async void _Ready()
    {
        _scratch = Path.GetFullPath(ProjectSettings.GlobalizePath($"user://rigid-model-test-{OS.GetProcessId()}"));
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
            _manifest = JsonNode.Parse(File.ReadAllText(Path.Combine(ProjectSettings.GlobalizePath("res://"), "..", "tools", "asset-manifest.json")))!;
            _rigid = TypesOf("rigidModels");
            _skinned = TypesOf("models");
            GD.Print($"rigid model types: {string.Join(", ", Array.ConvertAll(_rigid, t => _data.Units[t].Key))}; skinned: {_skinned.Length}");
            if (Check(_rigid.Length > 0, "the manifest lists no rigidModels entry"))
            {
                WhichRows();
                SizeRows();
                foreach (int type in _rigid)
                {
                    await ClipRows(type);
                    await FacingRows(type);
                    TeamRows(type);
                    await BarRows(type, _data, "data scale");
                    await BarRows(type, Forged(type, scale: 1.5, stealth: false), "forged scale 1.5");
                    await FogRows(type);
                    await StealthRow(type);
                    await DeathRow(type);
                    ReuseRow(type);
                    FallbackRows(type);
                }
                if (_shots != null) foreach (int type in _rigid) await Pictures(type);
            }
        }
        catch (Exception ex)
        {
            _failures.Add($"exception: {ex}");
        }
        UnitViews.UseModels = true;
        UnitModels.ModelRoot = "res://assets/models/";
        try { if (Directory.Exists(_scratch)) Directory.Delete(_scratch, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        foreach (string f in _failures) GD.Print($"{Tag} FAIL: {f}");
        if (_failures.Count == 0) GD.Print($"{Tag} PASS");
        SceneExit.Quit(this, _failures.Count == 0 ? 0 : 1);
    }

    // The unit types of a manifest section, in its order.
    private int[] TypesOf(string section)
    {
        var list = new List<int>();
        foreach (JsonNode? e in _manifest[section]?.AsArray() ?? new JsonArray())
        {
            int t = _data.FindUnit((string)e!["id"]!);
            if (Check(t >= 0, $"manifest {section} entry {(string)e["id"]!} is not a unit type of the data")) list.Add(t);
        }
        return list.ToArray();
    }

    // Type `type`'s rigidModels entry in the manifest, or null.
    private JsonNode? EntryOf(int type)
    {
        foreach (JsonNode? e in _manifest["rigidModels"]?.AsArray() ?? new JsonArray())
            if ((string?)e?["id"] == _data.Units[type].Key) return e;
        return null;
    }

    // ---- (W) which types, (S) the size ----

    private void WhichRows()
    {
        var models = new UnitModels(_data, new uint[] { 0xC03030 });
        foreach (int t in _rigid)
        {
            string id = _data.Units[t].Key;
            Check(models.Has(t) && models.IsRigid(t), $"(W) {id}: drawn as a model {models.Has(t)}, rigid {models.IsRigid(t)}; want a rigid model");
            Check(models.LibraryOf(t) == null, $"(W) {id}: holds an animation library");
            Check(float.IsNaN(models.TopBone(t)) && float.IsFinite(models.MeshTop(t)), $"(W) {id}: top bone {models.TopBone(t)} (want none), mesh top {models.MeshTop(t)}");
            for (int c = 0; c < UnitModels.ClipNames.Length; c++)
                Check(!models.HasClip(t, (UnitModels.Clip)c), $"(W) {id}: holds clip {UnitModels.ClipNames[c]}");
        }
        foreach (int t in _skinned) Check(models.Has(t) && !models.IsRigid(t), $"(W) {_data.Units[t].Key}: a figure drawn {(models.Has(t) ? "rigid" : "as a capsule")}");
        GD.Print($"(W) {models.ModelTypes} model types, {models.SkinnedTypes} skinned, {models.ModelTypes - models.SkinnedTypes} rigid");
        Check(models.SkinnedTypes == _skinned.Length && models.ModelTypes == _skinned.Length + _rigid.Length,
            $"(W) {models.ModelTypes} model types ({models.SkinnedTypes} skinned), the manifest lists {_skinned.Length} figures and {_rigid.Length} rigid");
    }

    private void SizeRows()
    {
        var models = new UnitModels(_data, new uint[] { 0xC03030 });
        int largest = 0;
        string largestId = "";
        foreach (int t in _skinned)
        {
            if (!models.Has(t)) continue;
            var holder = models.Instantiate(t, out MeshInstance3D m);
            int tris = Triangles(m.Mesh);
            if (tris > largest) (largest, largestId) = (tris, _data.Units[t].Key);
            holder.Free();
        }
        foreach (int t in _rigid)
        {
            string id = _data.Units[t].Key;
            if (!models.Has(t)) continue;
            Node3D root = models.Instantiate(t, out MeshInstance3D mesh);
            AddChild(root);
            // M6-V35: every mesh of the model at rest (the Catapult's arm and the stone in its bucket are nodes of their own).
            Aabb box = Bounds(mesh, root);
            int tris = Triangles(mesh.Mesh);
            foreach (Node n in root.FindChildren("*", "MeshInstance3D", true, false))
            {
                if (n == mesh) continue;
                box = box.Merge(Bounds((MeshInstance3D)n, root));
                tris += Triangles(((MeshInstance3D)n).Mesh);
            }
            // M6-V34: a machine is longer (z, front to back) than wide: 2.0-2.8 m long, at most 1.8 m wide and 2.2 m tall at
            // scale 1, and within its manifest entry's maxTriangles (was: the longest side 1.5-2.3 m, 1.0-2.5 m tall).
            float length = box.Size.Z, width = box.Size.X, height = box.Size.Y;
            int maxTris = (int?)EntryOf(t)?["maxTriangles"] ?? 0;
            GD.Print(string.Create(CultureInfo.InvariantCulture,
                $"(S) {id}: {width:F3} m wide x {length:F3} m long on the ground, {height:F3} m tall, {tris} triangles (its maxTriangles {maxTris}; the largest figure, {largestId}, {largest}); plan centre ({box.GetCenter().X:F3}, {box.GetCenter().Z:F3}), base {box.Position.Y:F3}; data radius {_data.Units[t].Radius}, scale {_data.Units[t].Scale}"));
            Check(length >= 2.0f && length <= 2.8f && width <= 1.8f && width < length, $"(S) {id}: {width:F3} m wide x {length:F3} m long, want 2.0-2.8 m long and at most 1.8 m wide");
            Check(height >= 1.0f && height <= 2.2f, $"(S) {id}: {height:F3} m tall, want 1.0-2.2 m");
            Check(tris > 0 && tris <= largest && tris <= maxTris, $"(S) {id}: {tris} triangles, its maxTriangles {maxTris}, the largest figure has {largest}");
            Check(Math.Abs(box.Position.Y) < 1e-3f && Math.Abs(box.GetCenter().X) < 1e-3f && Math.Abs(box.GetCenter().Z) < 1e-3f,
                $"(S) {id}: base {box.Position.Y} m, plan centre ({box.GetCenter().X}, {box.GetCenter().Z}); want the origin on the ground under the centre");
            Check(Math.Abs(models.MeshTop(t) - box.End.Y) < 1e-3f, $"(S) {id}: MeshTop {models.MeshTop(t)} m, the mesh reaches {box.End.Y} m");
            Check(root.FindChildren("*", "Skeleton3D", true, false).Count == 0 && root.FindChildren("*", "AnimationPlayer", true, false).Count == 0,
                $"(S) {id}: its instance holds a skeleton or an animation player");
            root.Free();
        }
    }

    private static int Triangles(Mesh mesh)
    {
        int tris = 0;
        for (int s = 0; s < mesh.GetSurfaceCount(); s++) tris += mesh.SurfaceGetArrays(s)[(int)Mesh.ArrayType.Index].AsInt32Array().Length / 3;
        return tris;
    }

    // The mesh's vertices' bounds in `root`'s frame.
    private static Aabb Bounds(MeshInstance3D mesh, Node3D root)
    {
        Transform3D x = root.GlobalTransform.AffineInverse() * mesh.GlobalTransform;
        Vector3 lo = new(float.MaxValue, float.MaxValue, float.MaxValue), hi = -lo;
        for (int s = 0; s < mesh.Mesh.GetSurfaceCount(); s++)
            foreach (Vector3 v in mesh.Mesh.SurfaceGetArrays(s)[(int)Mesh.ArrayType.Vertex].AsVector3Array())
            {
                Vector3 p = x * v;
                lo = lo.Min(p);
                hi = hi.Max(p);
            }
        return new Aabb(lo, hi - lo);
    }

    // ---- (C) no clip in any state ----

    private async Task ClipRows(int type)
    {
        string id = _data.Units[type].Key;
        int line = UnitOf(UnitSlot.Line, _data.Units[type].Faction);
        StartMatch(_data, "--players", "2", "--no-fog");
        NVector2 o = StartLayout.Block(W.NavGrid, 1, west: true, 1f)[0];
        int slot = SpawnUnit(0, type, o);
        // A target in range (past the minimum) and in the machine's sight (an unseen one can't be ordered on). M6-V34: a machine
        // whose attack takes buildings only (the data's attack.targets) is given an enemy building in sight; it drives to it.
        bool buildingsOnly = _data.Units[type].Attack.Targets == AttackTargets.Buildings;
        float range = Math.Min(_data.Units[type].Attack.MinRange + 4f, Math.Min(_data.Units[type].Attack.Range, _data.Units[type].Sight) - 4f);
        int target = buildingsOnly ? SpawnBuilding(1, BuildingOf(BuildingSlot.TownHall, _data.Units[line].Faction), o + new NVector2(0f, 8f)) : SpawnUnit(1, line, o + new NVector2(0f, range));
        int beside = SpawnUnit(0, line, o + new NVector2(-4f, 0f));
        if (!Check(slot >= 0 && target >= 0 && beside >= 0, $"(C) {id}: a spawn failed ({slot}, {target}, {beside})")) { await EndMatch(); return; }
        // Both figures hold their ground (the target would walk to the machine, the one beside it to the target).
        if (!buildingsOnly) _sim.Enqueue(Command.HoldPosition(1, Handle(target)));
        _sim.Enqueue(Command.HoldPosition(0, Handle(beside)));
        EntityHandle targetHandle = buildingsOnly ? new EntityHandle(target, W.Buildings.Generation[target]) : Handle(target);
        var seen = new HashSet<UnitState>();
        _units.Sync(W, 1f);
        Rows(slot, id, seen);
        _sim.Enqueue(Command.Move(0, Handle(slot), o + new NVector2(3f, 0f)));
        for (int i = 0; i < 40 && U.State[slot] != UnitState.Moving; i++) _sim.Tick();
        _units.Sync(W, 0.5f);
        Rows(slot, id, seen);
        for (int i = 0; i < 400 && U.State[slot] == UnitState.Moving; i++) _sim.Tick();
        _sim.Enqueue(Command.Attack(0, Handle(slot), targetHandle, buildingsOnly));
        for (int i = 0; i < 400 && U.State[slot] != UnitState.Attacking; i++) _sim.Tick();
        if (buildingsOnly)
            GD.Print($"(C) {id}: ordered to attack an enemy {_data.Buildings[W.Buildings.TypeId[target]].Key} (its attack takes buildings only; alive {W.Buildings.IsAlive(targetHandle)}): {U.State[slot]}");
        else
            GD.Print(string.Create(CultureInfo.InvariantCulture, $"(C) {id}: ordered to attack a target {NVector2.Distance(U.Position[slot], U.Position[target]):F1} m away (alive {U.Alive[target]}): {U.State[slot]}"));
        _units.Sync(W, 1f);
        Rows(slot, id, seen);
        // A few frames of the crowd schedule: the figure beside it is advanced, the machine never counted.
        for (int f = 0; f < 6; f++)
        {
            _sim.Tick();
            _units.Sync(W, 1f, 1f / 60f);
            _units.AdvanceAnimations(1.0 / 60.0, null);
            Rows(slot, id, seen);
        }
        int players = 0;
        for (int i = 0; i < U.Capacity; i++) if (U.Alive[i] && _units.AnimatorOf(i) != null) players++;
        GD.Print($"(C) {id}: states seen [{string.Join(' ', seen)}], {players} figures with a player, the crowd's last frame counted {_units.Crowd.EligibleLastFrame}");
        Check(seen.Contains(UnitState.Idle) && seen.Contains(UnitState.Moving) && seen.Contains(UnitState.Attacking), $"(C) {id}: states seen [{string.Join(' ', seen)}], want Idle, Moving and Attacking");
        Check(_units.Crowd.EligibleLastFrame == players && players > 0, $"(C) {id}: the crowd counted {_units.Crowd.EligibleLastFrame} players, {players} figures have one");
        await EndMatch();
    }

    private void Rows(int slot, string id, HashSet<UnitState> seen)
    {
        if (!U.Alive[slot]) return;
        seen.Add(U.State[slot]);
        Node3D? model = _units.ModelOf(slot);
        bool ok = model != null && _units.AnimatorOf(slot) == null && _units.ShownClip(slot) == -1
                  && model.FindChildren("*", "AnimationPlayer", true, false).Count == 0;
        Check(ok, $"(C) {id} {U.State[slot]}: model {model != null}, player {_units.AnimatorOf(slot)}, clip {_units.ShownClip(slot)}; want the model, no player, no clip");
    }

    // ---- (F) facing ----

    private async Task FacingRows(int type)
    {
        string id = _data.Units[type].Key;
        int line = UnitOf(UnitSlot.Line, _data.Units[type].Faction);
        StartMatch(_data, "--players", "2", "--no-fog", "--no-combat");
        NVector2 o = StartLayout.Block(W.NavGrid, 1, west: true, 1f)[0];
        int slot = SpawnUnit(0, type, o);
        int figure = SpawnUnit(0, line, o + new NVector2(0f, 6f));
        if (!Check(slot >= 0 && figure >= 0, $"(F) {id}: a spawn failed")) { await EndMatch(); return; }
        int turns = 0, mismatched = 0;
        foreach ((string label, NVector2 step) in new[] { ("east", new NVector2(16f, 0f)), ("north", new NVector2(0f, -16f)) })
        {
            NVector2 a = U.Position[slot], b = U.Position[figure];
            _sim.Enqueue(Command.Move(0, Handle(slot), a + step));
            _sim.Enqueue(Command.Move(0, Handle(figure), b + step));
            for (int i = 0; i < 600 && (U.State[slot] == UnitState.Moving || U.State[figure] == UnitState.Moving || i < 3); i++)
            {
                _sim.Tick();
                // While it turns: the drawn yaw is the figures' interpolation, at three places between the ticks.
                foreach (int s in new[] { slot, figure })
                {
                    if (U.PrevFacing[s] == U.Facing[s]) continue;
                    if (s == slot) turns++;
                    foreach (float alpha in new[] { 0f, 0.5f, 1f })
                    {
                        _units.Sync(W, alpha);
                        float want = UnitViews.Yaw(UnitViews.BlendFacing(U.PrevFacing[s], U.Facing[s], alpha));
                        Vector3 fwd = -_units.ViewOf(s)!.GlobalTransform.Basis.Z, wantFwd = new Basis(Vector3.Up, want) * Vector3.Forward;
                        if (fwd.AngleTo(wantFwd) > 1e-3f) mismatched++;
                    }
                }
            }
            for (int i = 0; i < 4; i++) _sim.Tick();
            _units.Sync(W, 1f);
            float facing = U.Facing[slot];
            var sim = new Vector3(MathF.Cos(facing), 0f, MathF.Sin(facing));
            Node3D model = _units.ModelOf(slot)!;
            Vector3 front = -model.GlobalTransform.Basis.Z;
            front.Y = 0f;
            float deg = Mathf.RadToDeg(front.Normalized().AngleTo(sim));
            float stepDeg = Mathf.RadToDeg(new Vector3(step.X, 0f, step.Y).Normalized().AngleTo(sim));
            // The drawn machine's own ends: a kit role that marks its back (the Catapult's bucket) lies behind its centre along
            // the facing, one that marks its front (the Battering Ram's iron head) ahead of it (M6-V34: FacingMarks).
            var marks = new List<string>();
            int found = 0;
            foreach ((string role, float sign) in FacingMarks)
            {
                float along = RoleAlong(model, _units.ModelMeshOf(slot)!, type, sim, role);
                if (float.IsNaN(along)) continue;
                found++;
                marks.Add(string.Create(CultureInfo.InvariantCulture, $"its {role} {along:F2} m along the facing from its centre"));
                Check(along * sign > 0.2f, $"(F) {id} {label}: its {role} is {along:F2} m along the facing, want {(sign > 0 ? "ahead of" : "behind")} the centre (the front leads)");
            }
            GD.Print(string.Create(CultureInfo.InvariantCulture,
                $"(F) {id} ordered {label}: at rest the model's front is {deg:F2} deg from the sim facing ({Mathf.RadToDeg(facing):F1} deg; the order's direction {stepDeg:F1} deg off it), {string.Join(", ", marks)}; state {U.State[slot]}"));
            Check(U.State[slot] != UnitState.Moving && U.PrevFacing[slot] == U.Facing[slot], $"(F) {id} {label}: not at rest ({U.State[slot]})");
            Check(deg <= 5f, $"(F) {id} {label}: the model's front is {deg:F2} deg from the sim's facing, want within 5");
            Check(stepDeg <= 30f, $"(F) {id} {label}: the sim facing is {stepDeg:F1} deg from the order's direction");
            Check(found > 0, $"(F) {id} {label}: none of the kit roles that mark a machine's front or back ({string.Join(", ", Array.ConvertAll(FacingMarks, m => m.Role))}) is on its atlas");
        }
        GD.Print($"(F) {id}: {turns} turning ticks seen, {mismatched} drawn yaws off the figures' interpolation (machine and figure, alphas 0 / 0.5 / 1)");
        Check(turns > 0, $"(F) {id}: never seen turning");
        Check(mismatched == 0, $"(F) {id}: {mismatched} drawn yaws off UnitViews.Yaw(BlendFacing(prev, current, alpha))");
        await EndMatch();
    }

    // M6-V34: kit roles (tools/asset-manifest.json rigidModels) that mark which end of a machine is which: +1 a role at its
    // front, -1 at its back. A role name, not a unit id: each machine is checked by whichever of them its atlas holds.
    private static readonly (string Role, float Sign)[] FacingMarks = { ("bucket", -1f), ("head", 1f) };

    // The mean of the model's vertices on the atlas tile named `role` (the kit's role), relative to the model's origin, along
    // `dir`; NaN without it. M6-V35: every mesh of the model (the Catapult's bucket is on its arm's node).
    private float RoleAlong(Node3D model, MeshInstance3D body, int type, Vector3 dir, string role)
    {
        UnitModels.Atlas? atlas = _units.Models!.AtlasOf(type);
        if (atlas == null) return float.NaN;
        Vector3 sum = Vector3.Zero;
        int n = 0;
        foreach (Node node in model.FindChildren("*", "MeshInstance3D", true, false))
        {
            var mesh = (MeshInstance3D)node;
            Godot.Collections.Array arrays = mesh.Mesh.SurfaceGetArrays(0);
            Vector3[] verts = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            Vector2[] uvs = arrays[(int)Mesh.ArrayType.TexUV].AsVector2Array();
            for (int i = 0; i < verts.Length && i < uvs.Length; i++)
            {
                if (atlas.TileAt(uvs[i]) != role) continue;
                sum += mesh.GlobalTransform * verts[i];
                n++;
            }
        }
        if (n == 0) return float.NaN;
        Vector3 d = sum / n - model.GlobalPosition;
        d.Y = 0f;
        return d.Dot(dir);
    }

    // ---- (T) team colour ----

    private void TeamRows(int type)
    {
        string id = _data.Units[type].Key;
        UiText ui = UiText.Shared ?? throw new InvalidOperationException("ui.json did not load");
        var rgb = new uint[UiText.ColourCount];
        for (int c = 0; c < rgb.Length; c++) rgb[c] = ui.ColourRgb(c);
        var views = new UnitViews();
        AddChild(views);
        views.Bind(_data, 8, rgb);
        UnitModels models = views.Models!;
        UnitModels.Atlas atlas = models.AtlasOf(type)!;
        ShaderMaterial first = models.TeamMaterial(type, 0)!;
        Image image = first.GetShaderParameter("albedo_texture").As<Texture2D>().GetImage();
        if (image.IsCompressed()) image.Decompress();
        image.Convert(Image.Format.Rgba8);
        int tile = image.GetWidth() / atlas.Grid.X;
        // The team triangles on the drawn mesh (one surface): those whose UVs read the team tile.
        Node3D probe = models.Instantiate(type, out MeshInstance3D mesh);
        Godot.Collections.Array arrays = mesh.Mesh.SurfaceGetArrays(0);
        int[] index = arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
        Vector2[] uv = arrays[(int)Mesh.ArrayType.TexUV].AsVector2Array();
        int teamTris = 0;
        for (int k = 0; k + 2 < index.Length; k += 3) if (atlas.TileAt(uv[index[k]]) == UnitModels.TeamMaterialName) teamTris++;
        probe.Free();
        Check(teamTris > 0, $"(T) {id}: no triangle reads the team tile");
        var plain = new Dictionary<string, Color>();
        var teamDrawn = new Color[rgb.Length];
        int ok = 0;
        for (int c = 0; c < rgb.Length; c++)
        {
            Color player = UnitViews.ColorFromRgb(rgb[c]);
            ShaderMaterial? mat = models.TeamMaterial(type, c);
            if (!Check(mat != null && mat.GetShaderParameter("team_colour").AsColor() == player && mat.GetShaderParameter("use_atlas").AsBool(),
                    $"(T) {id} colour {c}: no atlas team material in {player.ToHtml(false)}")) continue;
            foreach (KeyValuePair<string, Vector2I> t in atlas.Tiles)
            {
                Color texel = image.GetPixel(t.Value.X * tile + tile / 2, t.Value.Y * tile + tile / 2);
                Color drawn = Shade(texel, player);
                if (t.Key == UnitModels.TeamMaterialName)
                {
                    teamDrawn[c] = drawn;
                    float hueOff = HueDistance(drawn, player);
                    bool good = hueOff < 0.02f && Math.Abs(drawn.S - player.S) < 0.05f;
                    GD.Print(string.Create(CultureInfo.InvariantCulture,
                        $"(T) {id} {ui.ColourName(c)} {player.ToHtml(false)}: a team texel draws {drawn.ToHtml(false)} (hue {drawn.H * 360f:F1} deg against {player.H * 360f:F1}, saturation {drawn.S:F2} / {player.S:F2})"));
                    if (Check(good, $"(T) {id} colour {ui.ColourName(c)}: a team texel draws {drawn.ToHtml(false)}, hue {hueOff * 360f:F1} deg from {player.ToHtml(false)}")) ok++;
                }
                else if (plain.TryGetValue(t.Key, out Color was)) Check(drawn == was, $"(T) {id} colour {c}: tile {t.Key} draws {drawn.ToHtml(false)}, colour 0 drew {was.ToHtml(false)}");
                else plain[t.Key] = drawn;
            }
        }
        GD.Print($"(T) {id}: {teamTris} team triangles; the team texel takes each of {rgb.Length} colours ({ok} ok); {plain.Count} other tiles the same in every colour");
        Check(ok == rgb.Length, $"(T) {id}: {ok} of {rgb.Length} colours read on the team texel");
        // M6-V34, measured and printed: how far each colour's drawn team texel lies from the nearest of the machine's other
        // tiles (RGB 0-255, Euclidean), the two faintest named; and the closest two colours' team texels, which must differ.
        var gaps = new List<(float Gap, string Name, string Tile)>();
        for (int c = 0; c < rgb.Length; c++)
        {
            (float gap, string nearest) = (float.MaxValue, "");
            foreach (KeyValuePair<string, Color> p in plain)
            {
                float d = Rgb255Distance(teamDrawn[c], p.Value);
                if (d < gap) (gap, nearest) = (d, p.Key);
            }
            gaps.Add((gap, ui.ColourName(c), nearest));
        }
        float closestPair = float.MaxValue;
        string pair = "";
        for (int c1 = 0; c1 < rgb.Length; c1++)
            for (int c2 = c1 + 1; c2 < rgb.Length; c2++)
                if (Rgb255Distance(teamDrawn[c1], teamDrawn[c2]) < closestPair) (closestPair, pair) = (Rgb255Distance(teamDrawn[c1], teamDrawn[c2]), $"{ui.ColourName(c1)} / {ui.ColourName(c2)}");
        var listed = new List<string>();
        foreach (var g in gaps) listed.Add(string.Create(CultureInfo.InvariantCulture, $"{g.Name} {g.Gap:F0} ({g.Tile})"));
        gaps.Sort((x, y) => x.Gap.CompareTo(y.Gap));
        GD.Print(string.Create(CultureInfo.InvariantCulture,
            $"(T) {id}: team texel against its nearest other tile: {string.Join(", ", listed)}; the two faintest {gaps[0].Name} ({gaps[0].Gap:F0}) and {gaps[1].Name} ({gaps[1].Gap:F0}); the closest two colours {pair}, {closestPair:F0} apart"));
        Check(closestPair > 0f, $"(T) {id}: two colours draw the same team texel ({pair})");

        // Two players' machines side by side: each its owner's team material.
        var sim = new Simulation(new SimConfig(3, 2, 8, 4096) { Data = _data });
        NVector2 o = StartLayout.Block(sim.World.NavGrid, 1, west: true, 1f)[0];
        sim.Enqueue(Command.SpawnUnit(0, type, o));
        sim.Enqueue(Command.SpawnUnit(1, type, o + new NVector2(3f, 0f)));
        sim.Tick();
        sim.Tick();
        views.Sync(sim.World, 1f);
        int a = -1, b = -1;
        for (int i = 0; i < sim.World.Units.Capacity; i++)
            if (sim.World.Units.Alive[i] && sim.World.Units.TypeId[i] == type) { if (sim.World.Units.Owner[i] == 0) a = i; else b = i; }
        var ma = views.ModelMeshOf(a)?.GetSurfaceOverrideMaterial(models.TeamSurface(type)) as ShaderMaterial;
        var mb = views.ModelMeshOf(b)?.GetSurfaceOverrideMaterial(models.TeamSurface(type)) as ShaderMaterial;
        Color ca = ma?.GetShaderParameter("team_colour").AsColor() ?? default, cb = mb?.GetShaderParameter("team_colour").AsColor() ?? default;
        GD.Print($"(T) {id}: player 0's draws {ca.ToHtml(false)}, player 1's beside it {cb.ToHtml(false)}");
        Check(ma == models.TeamMaterial(type, 0) && mb == models.TeamMaterial(type, 1) && ca != cb, $"(T) {id}: the two players' machines draw {ca.ToHtml(false)} / {cb.ToHtml(false)}, want their own colours");
        views.Free();
    }

    // team_colour.gdshader's albedo rule in sRGB (BuildingModelTest's copy).
    private static Color Shade(Color texel, Color player)
    {
        if (texel.A > 0.625f) return new Color(texel.R, texel.G, texel.B);
        float shade = Mathf.Clamp(texel.SrgbToLinear().R * 1.25f, 0f, 1f);
        Color lin = player.SrgbToLinear();
        return new Color(lin.R * shade, lin.G * shade, lin.B * shade).LinearToSrgb();
    }

    private static float Rgb255Distance(Color a, Color b)
    {
        float r = (a.R - b.R) * 255f, g = (a.G - b.G) * 255f, bl = (a.B - b.B) * 255f;
        return MathF.Sqrt(r * r + g * g + bl * bl);
    }

    private static float HueDistance(Color a, Color b)
    {
        float d = Math.Abs(a.H - b.H);
        return Math.Min(d, 1f - d);
    }

    // ---- (B) bars and rings ----

    private async Task BarRows(int type, GameData data, string label)
    {
        string id = data.Units[type].Key;
        StartMatch(data, "--players", "2", "--no-fog", "--no-combat");
        NVector2 o = StartLayout.Block(W.NavGrid, 1, west: true, 1f)[0];
        int slot = SpawnUnit(0, type, o);
        if (!Check(slot >= 0, $"(B) {id} ({label}): no spawn")) { await EndMatch(); return; }
        U.Hp[slot] = Math.Max(1, U.Hp[slot] / 2); // hurt, in this test's own world (the view only reads it)
        _units.Sync(W, 1f);
        _combat.Sync(W, 1f);
        UnitDef def = data.Units[type];
        float meshTop = _units.Models!.MeshTop(type), scale = def.Scale;
        float line = _units.OverlayLine(type), barScale = _combat.BarLengthNow / CombatViews.BarLength;
        float ground = UnitViews.GroundPoint(W, slot, 1f).Y;
        // The bar's centre as CombatViews places it (ground + its line + BarGap x the zoom's bar scale); headless the
        // MultiMesh keeps no instance transforms, so the line it reads is checked, and windowed the drawn instance too.
        bool shown = false;
        float bar = ground + _combat.BarLineOf(type) + CombatViews.BarGap * barScale - ground;
        for (int k = 0; k < _combat.ShownBars; k++)
        {
            if (_combat.BarSlot(k) != slot) continue;
            shown = true;
            if (DisplayServer.GetName() != "headless") bar = BarCentreY(k) - ground;
        }
        Check(shown, $"(B) {id} ({label}): the hurt machine shows no hp bar");
        float want = meshTop * scale + CombatViews.BarGap * barScale;
        Node3D model = _units.ModelOf(slot)!;
        float feet = model.GlobalTransform.Origin.Y - ground;
        // M6-V34: the start block's east edge meets a ramp's lip, so the footprint's front reaches over it and the model lies
        // on that ground: its origin sits at the tilt plane's height over the centre's ground (0 on flat ground).
        Vector3 tilt = _units.ShownTilt(slot);
        float modelScale = model.Transform.Basis.X.Length();
        bool uniform = Math.Abs(model.Transform.Basis.Y.Length() - modelScale) < 1e-5f && Math.Abs(model.Transform.Basis.Z.Length() - modelScale) < 1e-5f;
        var rings = _match.GetNode<SelectionRings>("World3D/SelectionRings");
        rings.Sync(W, 1f, new[] { Handle(slot) });
        float ring = rings.ShownRadius(0);
        GD.Print(string.Create(CultureInfo.InvariantCulture,
            $"(B) {id} ({label}, scale {scale}): mesh top {meshTop:F3} m x {scale} = line {line:F3} m; hp bar centre {bar:F3} m over the ground (want {want:F3}: the line + BarGap {CombatViews.BarGap} x {barScale:F3}); "
            + $"was the capsule's {UnitViews.DrawnHeight(def):F2} m; model scale {modelScale:F2}, feet {feet:F4} m (the ground plane's height there {tilt.Z:F4}, slopes {tilt.X:F3} / {tilt.Y:F3}); ring {ring:F3} m (sim radius {U.Radius[slot]} x {SelectionRings.RadiusScale})"));
        Check(Math.Abs(line - meshTop * scale) < 1e-4f && Math.Abs(_combat.BarLineOf(type) - line) < 1e-6f, $"(B) {id} ({label}): line {line}, bars' line {_combat.BarLineOf(type)}; want the mesh top x scale {meshTop * scale}");
        Check(Math.Abs(bar - want) < 1e-3f, $"(B) {id} ({label}): hp bar at {bar:F3} m, want {want:F3} m");
        Check(uniform && Math.Abs(modelScale - scale) < 1e-5f && Math.Abs(feet - tilt.Z) < 1e-4f, $"(B) {id} ({label}): model scale {modelScale} (uniform {uniform}), feet {feet} m off the ground, want the tilt plane's {tilt.Z}");
        Check(Math.Abs(ring - U.Radius[slot] * SelectionRings.RadiusScale) < 1e-4f && Math.Abs(U.Radius[slot] - def.Radius) < 1e-6f,
            $"(B) {id} ({label}): ring {ring} m, want the sim radius {U.Radius[slot]} x {SelectionRings.RadiusScale}");
        await EndMatch();
    }

    // The y of bar k's centre: on the bars' back MultiMesh, the one whose instance k is BarLengthOf(k) long and centred
    // (the fill's is as long as the hp left).
    private float BarCentreY(int k)
    {
        foreach (Node n in _combat.FindChildren("*", "MultiMeshInstance3D", true, false))
        {
            var mi = (MultiMeshInstance3D)n;
            MultiMesh? mm = mi.Multimesh;
            if (mm == null || mm.TransformFormat != MultiMesh.TransformFormatEnum.Transform3D || k >= mm.VisibleInstanceCount) continue;
            Transform3D t = mm.GetInstanceTransform(k);
            if (Math.Abs(t.Basis.X.Length() - _combat.BarLengthOf(k)) < 1e-4f) return (mi.GlobalTransform * t).Origin.Y;
        }
        return float.NaN;
    }

    // A scratch copy of the data with `type`'s scale and / or a stand-still stealth on it and on its faction's line unit.
    private GameData Forged(int type, double scale, bool stealth)
    {
        string dataDir = ProjectSettings.GlobalizePath("res://data");
        string copy = Path.Combine(_scratch, $"data-{scale}-{stealth}");
        foreach (string dir in Directory.GetDirectories(dataDir, "*", SearchOption.AllDirectories))
            Directory.CreateDirectory(Path.Combine(copy, Path.GetRelativePath(dataDir, dir)));
        foreach (string file in Directory.GetFiles(dataDir, "*", SearchOption.AllDirectories))
            File.Copy(file, Path.Combine(copy, Path.GetRelativePath(dataDir, file)), true);
        UnitDef def = _data.Units[type];
        string faction = _data.Factions[def.Faction].Key;
        string line = _data.Units[UnitOf(UnitSlot.Line, def.Faction)].Key;
        string path = Path.Combine(copy, "factions", faction, "units.json");
        JsonNode units = JsonNode.Parse(File.ReadAllText(path))!;
        foreach (JsonNode? unit in units["units"]!.AsArray())
        {
            string key = (string)unit!["id"]!;
            if (key == def.Key && scale != 1.0) unit["scale"] = scale;
            if (stealth && (key == def.Key || key == line)) unit["stillStealth"] = new JsonObject { ["status"] = "stealthed", ["delay"] = 0.5 };
        }
        File.WriteAllText(path, units.ToJsonString());
        DataLoadResult loaded = DataLoader.LoadAll(copy);
        if (!loaded.Ok) throw new InvalidOperationException($"forged data ({scale}, stealth {stealth}) failed to load: {string.Join("; ", loaded.Errors)}");
        return loaded.Data!;
    }

    // ---- (V) fog, stealth, death, reuse ----

    private async Task FogRows(int type)
    {
        string id = _data.Units[type].Key;
        int line = UnitOf(UnitSlot.Line, _data.Units[type].Faction);
        StartMatch(_data, "--players", "2", "--no-combat");
        NVector2 o = StartLayout.Block(W.NavGrid, 1, west: true, 1f)[0];
        int scout = SpawnUnit(0, line, o);
        NVector2 far = o + new NVector2(60f, 0f);
        int machine = SpawnUnit(1, type, far);
        int figure = SpawnUnit(1, line, far + new NVector2(0f, 4f));
        if (!Check(scout >= 0 && machine >= 0 && figure >= 0, $"(V) {id}: a spawn failed")) { await EndMatch(); return; }
        for (int i = 0; i < 8; i++) _sim.Tick();
        _units.Sync(W, 1f);
        bool hidden = !_units.IsShown(machine) && !_units.ViewOf(machine)!.Visible && !W.Fog.CanSeeUnit(0, machine);
        GD.Print($"(V) {id} unseen: shown {_units.IsShown(machine)} (the figure beside it {_units.IsShown(figure)}), the fog sees it {W.Fog.CanSeeUnit(0, machine)}");
        Check(hidden && !_units.IsShown(figure), $"(V) {id} out of sight: machine shown {_units.IsShown(machine)}, figure shown {_units.IsShown(figure)}; want both hidden");
        _sim.Enqueue(Command.Move(0, Handle(scout), far + new NVector2(-8f, 2f)));
        for (int i = 0; i < 600 && !W.Fog.CanSeeUnit(0, machine); i++) _sim.Tick();
        _units.Sync(W, 1f);
        GD.Print($"(V) {id} seen: shown {_units.IsShown(machine)} (figure {_units.IsShown(figure)}), drawn {_units.ViewOf(machine)!.Visible}");
        Check(_units.IsShown(machine) && _units.ViewOf(machine)!.Visible && _units.ModelOf(machine)?.IsVisibleInTree() == true && _units.IsShown(figure) == W.Fog.CanSeeUnit(0, figure),
            $"(V) {id} in sight: machine shown {_units.IsShown(machine)}, figure {_units.IsShown(figure)}");
        await EndMatch();
    }

    private async Task StealthRow(int type)
    {
        string id = _data.Units[type].Key;
        GameData forged = Forged(type, 1.0, stealth: true);
        int line = UnitOf(UnitSlot.Line, forged.Units[type].Faction);
        StartMatch(forged, "--players", "2", "--no-combat");
        NVector2 o = StartLayout.Block(W.NavGrid, 1, west: true, 1f)[0];
        int scout = SpawnUnit(0, line, o); // a watcher (its own stealth doesn't hide it from its owner)
        int machine = SpawnUnit(1, type, o + new NVector2(6f, 0f));
        int figure = SpawnUnit(1, line, o + new NVector2(6f, 4f));
        if (!Check(scout >= 0 && machine >= 0 && figure >= 0, $"(V) {id} stealth: a spawn failed")) { await EndMatch(); return; }
        for (int i = 0; i < 4; i++) _sim.Tick();
        _units.Sync(W, 1f);
        bool before = _units.IsShown(machine) && _units.IsShown(figure);
        for (int i = 0; i < 40; i++) _sim.Tick();
        _units.Sync(W, 1f);
        bool stealthed = U.Statuses.HasStealth(machine) && U.Statuses.HasStealth(figure);
        GD.Print($"(V) {id} stealth: shown before {before}; after standing still: stealthed {stealthed}, machine shown {_units.IsShown(machine)}, figure shown {_units.IsShown(figure)}, the fog sees them {W.Fog.CanSeeUnit(0, machine)} / {W.Fog.CanSeeUnit(0, figure)}");
        Check(before, $"(V) {id} stealth: the two were not shown before they stood still");
        Check(stealthed && !_units.IsShown(machine) && !_units.ViewOf(machine)!.Visible && !_units.IsShown(figure),
            $"(V) {id} stealth: stealthed {stealthed}, machine shown {_units.IsShown(machine)}, figure shown {_units.IsShown(figure)}; want both hidden as the fog says");
        await EndMatch();
    }

    private async Task DeathRow(int type)
    {
        string id = _data.Units[type].Key;
        int line = UnitOf(UnitSlot.Line, _data.Units[type].Faction);
        StartMatch(_data, "--players", "2");
        NVector2 o = StartLayout.Block(W.NavGrid, 1, west: true, 1f)[0];
        int machine = SpawnUnit(1, type, o + new NVector2(1.6f, 0f));
        int killer = SpawnUnit(0, line, o);
        SpawnUnit(1, line, o + new NVector2(0f, 30f)); // keeps player 1 in the match after the machine
        if (!Check(machine >= 0 && killer >= 0, $"(V) {id} death: a spawn failed")) { await EndMatch(); return; }
        _units.Sync(W, 1f);
        Check(_units.IsShown(machine), $"(V) {id} death: not shown before");
        U.Hp[machine] = 1; // one blow kills it (this test's own world; the view only reads it)
        EntityHandle h = Handle(machine);
        _sim.Enqueue(Command.Attack(0, Handle(killer), h, false));
        bool died = false;
        long tick = -1;
        for (int i = 0; i < 400 && !died; i++)
        {
            _sim.Tick();
            if (DeathRaised(h)) { died = true; tick = W.TickNumber; }
            if (!died) _units.Sync(W, 1f);
        }
        _units.Sync(W, 0f);
        GD.Print($"(V) {id} death: its death event at tick {tick}; on the next sync shown {_units.IsShown(machine)}, drawn {_units.ViewOf(machine)!.Visible}");
        Check(died && !U.Alive[machine] && !_units.IsShown(machine) && !_units.ViewOf(machine)!.Visible,
            $"(V) {id} death: died {died}, alive {U.Alive[machine]}, shown {_units.IsShown(machine)}; want gone on the sync after its death event");
        await EndMatch();
    }

    // Whether the last tick raised the death event of unit `h`.
    private bool DeathRaised(EntityHandle h)
    {
        foreach (DeathEvent e in W.Deaths) if (!e.IsBuilding && e.Victim == h) return true;
        return false;
    }

    // Slot reuse rigid -> skinned -> capsule -> rigid in one slot (the store's free list is LIFO).
    private void ReuseRow(int type)
    {
        string id = _data.Units[type].Key;
        var views = new UnitViews();
        AddChild(views);
        uint[] rgb = { 0xC03030, 0x3060D0 };
        views.Bind(_data, 16, rgb);
        int capsule = 0;
        while (capsule < _data.Units.Length && views.DrawsModel(capsule)) capsule++;
        int figure = _skinned.Length > 0 ? _skinned[0] : -1;
        if (!Check(capsule < _data.Units.Length && figure >= 0, $"(V) {id} reuse: no capsule type ({capsule}) or figure ({figure})")) { views.Free(); return; }
        var sim = new Simulation(new SimConfig(3, 2, 16, 4096) { Data = _data });
        UnitStore u = sim.World.Units;
        NVector2 o = StartLayout.Block(sim.World.NavGrid, 1, west: true, 1f)[0];
        int slot = -1, owner = 0;
        var made = new List<string>();
        foreach (int kind in new[] { type, figure, capsule, type })
        {
            sim.Enqueue(Command.SpawnUnit(owner, kind, o));
            sim.Tick();
            sim.Tick();
            int s = -1;
            for (int i = 0; i < u.Capacity; i++) if (u.Alive[i] && u.TypeId[i] == kind) s = i;
            if (slot < 0) slot = s;
            if (!Check(s == slot, $"(V) {id} reuse: {_data.Units[kind].Key} took slot {s}, not {slot}")) break;
            views.Sync(sim.World, 1f);
            MeshInstance3D view = views.ViewOf(slot)!;
            Node3D? model = views.ModelOf(slot);
            int models = 0, players = 0;
            foreach (Node c in view.GetChildren()) if (c is Node3D n && n.Name.ToString().StartsWith("Model", StringComparison.Ordinal) && !n.IsQueuedForDeletion()) models++;
            if (model != null) players = model.FindChildren("*", "AnimationPlayer", true, false).Count;
            bool rigid = kind == type, skinned = kind == figure;
            ShaderMaterial? team = views.ModelMeshOf(slot)?.GetSurfaceOverrideMaterial(views.Models!.TeamSurface(kind)) as ShaderMaterial;
            bool ok = view.Visible
                      && (kind == capsule
                          ? view.Mesh == views.MeshOf(kind) && model == null && views.AnimatorOf(slot) == null && models == 0 && view.MaterialOverride == views.PlayerMaterial(owner)
                          : view.Mesh == null && model != null && model.Name == "Model" && models == 1 && view.MaterialOverride == null
                            && team == views.Models!.TeamMaterial(kind, owner)
                            && (rigid ? views.AnimatorOf(slot) == null && players == 0 && views.ShownClip(slot) == -1
                                      : skinned && views.AnimatorOf(slot) != null && players == 1 && views.AnimatorOf(slot)!.CurrentAnimation == "idle"));
            made.Add($"{_data.Units[kind].Key}: mesh {(view.Mesh == null ? "none" : "capsule")}, model {(model == null ? "none" : model.Name)} ({models} model children), players {players}, clip {views.ShownClip(slot)}, override {(view.MaterialOverride == null ? "none" : "player")}, team {(team == null ? "none" : $"player {owner}'s")}");
            Check(ok, $"(V) {id} reuse as player {owner}'s {_data.Units[kind].Key}: {made[^1]}");
            u.Free(new EntityHandle(slot, u.Generation[slot]));
            views.Sync(sim.World, 1f);
            Check(!view.Visible && !views.IsShown(slot), $"(V) {id} reuse: the freed {_data.Units[kind].Key} still drawn");
            owner = 1 - owner;
        }
        GD.Print($"(V) {id} reuse of slot {slot}: {string.Join("; ", made)}");
        views.Free();
    }

    // ---- (X) fallbacks ----

    private void FallbackRows(int type)
    {
        string id = _data.Units[type].Key;
        UnitViews.UseModels = false;
        var off = new UnitViews();
        AddChild(off);
        off.Bind(_data, 4);
        Check(!off.DrawsModel(type) && off.MeshOf(type) is CapsuleMesh, $"(X) {id}: drawn as a model with models off");
        off.Free();
        UnitViews.UseModels = true;

        // The file missing: a model root holding nothing (every type its capsule, one summary warning).
        string empty = Path.Combine(_scratch, "missing-models");
        Directory.CreateDirectory(empty);
        UnitModels.ModelRoot = empty.Replace('\\', '/') + "/";
        var missing = new UnitViews();
        AddChild(missing);
        missing.Bind(_data, 4);
        Check(!missing.DrawsModel(type) && missing.Models == null, $"(X) {id}: drawn as a model with its file missing");
        missing.Free();

        // A Git LFS pointer in its place (a clone without git lfs pull): its capsule, one warning.
        string pointed = Path.Combine(_scratch, "pointer-models");
        string model = _data.Units[type].Model;
        string file = Path.Combine(pointed, model, model[(model.LastIndexOf('/') + 1)..] + ".glb");
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, "version https://git-lfs.github.com/spec/v1\noid sha256:4d7a214614ab2935c943f9e0ff69d22eadbb8f32b1258daaa5e2ca24d17e2393\nsize 34760\n");
        UnitModels.ModelRoot = pointed.Replace('\\', '/') + "/";
        var lfs = new UnitViews();
        AddChild(lfs);
        lfs.Bind(_data, 4);
        bool capsule = !lfs.DrawsModel(type);
        var sim = new Simulation(new SimConfig(3, 2, 4, 4096) { Data = _data });
        sim.Enqueue(Command.SpawnUnit(0, type, StartLayout.Block(sim.World.NavGrid, 1, west: true, 1f)[0]));
        sim.Tick();
        sim.Tick();
        lfs.Sync(sim.World, 1f);
        int slot = -1;
        for (int i = 0; i < sim.World.Units.Capacity; i++) if (sim.World.Units.Alive[i]) slot = i;
        Check(capsule && slot >= 0 && lfs.ViewOf(slot)?.Mesh == lfs.MeshOf(type) && lfs.ModelOf(slot) == null, $"(X) {id}: an LFS pointer in its place is not drawn as its capsule");
        GD.Print($"(X) {id}: models off, the file missing and an LFS pointer each draw its capsule ({UnitViews.DrawnHeight(_data.Units[type]):F2} m)");
        lfs.Free();
        UnitModels.ModelRoot = "res://assets/models/";
    }

    // ---- pictures (windowed) ----

    private async Task Pictures(int type)
    {
        string id = _data.Units[type].Key;
        int faction = _data.Units[type].Faction;
        string key = _data.Factions[faction].Key;
        int line = UnitOf(UnitSlot.Line, faction);
        int works = BuildingOf(BuildingSlot.SiegeWorks, faction), hall = BuildingOf(BuildingSlot.TownHall, faction);
        foreach (int first in new[] { 1, 5 })
        {
            StartMatch(_data, "--players", "4", "--no-fog", "--no-combat", "--resources", "high", "--faction", "1", key, "--faction", "2", key,
                "--faction", "3", key, "--faction", "4", key, "--colour", "1", $"{first}", "--colour", "2", $"{first + 1}",
                "--colour", "3", $"{first + 2}", "--colour", "4", $"{first + 3}");
            _match.GetNode<SimRunner>("SimRunner").ProcessMode = ProcessModeEnum.Inherit; // figures animate
            NVector2 row = StartLayout.Block(W.NavGrid, 1, west: true, 1f)[0] + new NVector2(-20f, 0f);
            for (int p = 0; p < 4; p++) SpawnBuilding(p, hall, row + new NVector2(p * 14f - 10f, 60f)); // each seat alive, out of the picture
            SpawnBuilding(0, works, row + new NVector2(4.5f, -9f));
            for (int p = 0; p < 4; p++)
            {
                SpawnUnit(p, type, row + new NVector2(p * 3.2f, 0f));
                SpawnUnit(p, line, row + new NVector2(p * 3.2f + 1.3f, 2.2f));
            }
            for (int t = 0; t < 4; t++) _sim.Tick();
            _camera.SetZoom(CameraLimits.DefaultZoom);
            _camera.SetFocus(row.X + 4.8f, row.Y - 1f);
            await Shot($"{ShotPrefix}-{id}-colours-{first}-{first + 3}-40m");
            _camera.SetZoom(CameraLimits.MinZoom);
            _camera.SetFocus(row.X + 4.8f, row.Y + 1f);
            await Shot($"{ShotPrefix}-{id}-colours-{first}-{first + 3}-20m");
            await EndMatch();
        }
        // M6-V34: at the default zoom beside every other rigid type (the other machines), two of its faction's soldiers and
        // its siege works, all one player's.
        StartMatch(_data, "--players", "2", "--no-fog", "--no-combat", "--faction", "1", key, "--colour", "1", "3");
        _match.GetNode<SimRunner>("SimRunner").ProcessMode = ProcessModeEnum.Inherit;
        NVector2 at = StartLayout.Block(W.NavGrid, 1, west: true, 1f)[0] + new NVector2(-20f, 0f);
        // Each seat alive, out of the picture.
        SpawnBuilding(0, hall, at + new NVector2(0f, 90f));
        SpawnBuilding(1, BuildingOf(BuildingSlot.TownHall, 0), at + new NVector2(-30f, 90f));
        SpawnBuilding(0, works, at + new NVector2(4.5f, -9f));
        SpawnUnit(0, type, at);
        float x = 3.4f;
        foreach (int other in _rigid) if (other != type) { SpawnUnit(0, other, at + new NVector2(x, 0f)); x += 3.4f; }
        SpawnUnit(0, line, at + new NVector2(x, 0.5f));
        SpawnUnit(0, line, at + new NVector2(x + 1.2f, 1.5f));
        for (int t = 0; t < 4; t++) _sim.Tick();
        _camera.SetZoom(CameraLimits.DefaultZoom);
        _camera.SetFocus(at.X + x / 2f, at.Y - 1f);
        await Shot($"{ShotPrefix}-{id}-40m");
        await EndMatch();
        // Its firing side: one attacking a target south of it (toward the camera), so its front faces the camera. M6-V34: a
        // building when its attack takes buildings only.
        bool buildingsOnly = _data.Units[type].Attack.Targets == AttackTargets.Buildings;
        StartMatch(_data, "--players", "2", "--no-fog", "--faction", "1", key, "--faction", "2", key, "--colour", "1", "3", "--colour", "2", "4");
        NVector2 o = StartLayout.Block(W.NavGrid, 1, west: true, 1f)[0] + new NVector2(-20f, -10f);
        SpawnBuilding(0, hall, o + new NVector2(0f, -50f));
        SpawnBuilding(1, hall, o + new NVector2(-20f, -50f));
        int machine = SpawnUnit(0, type, o);
        SpawnUnit(0, line, o + new NVector2(2.2f, 0.5f));
        float range = (_data.Units[type].Attack.Range + _data.Units[type].Attack.MinRange) / 2f;
        int target = buildingsOnly ? SpawnBuilding(1, works, o + new NVector2(0f, 9f)) : SpawnUnit(1, line, o + new NVector2(0f, range));
        if (!buildingsOnly) _sim.Enqueue(Command.HoldPosition(1, Handle(target)));
        EntityHandle aim = buildingsOnly && target >= 0 ? W.Buildings.HandleOf(target) : Handle(Math.Max(target, 0));
        _sim.Enqueue(Command.Attack(0, Handle(machine), aim, buildingsOnly));
        for (int i = 0; i < 400 && U.State[machine] != UnitState.Attacking; i++) _sim.Tick();
        GD.Print($"pictures: the {id} attacking: {U.State[machine]}, facing {Mathf.RadToDeg(U.Facing[machine]):F0} deg");
        _match.GetNode<SimRunner>("SimRunner").ProcessMode = ProcessModeEnum.Inherit;
        NVector2 seen = U.Position[machine];
        _camera.SetZoom(CameraLimits.MinZoom);
        _camera.SetFocus(seen.X, seen.Y + 3f);
        await Shot($"{ShotPrefix}-{id}-attack-20m");
        _camera.SetZoom(CameraLimits.DefaultZoom);
        _camera.SetFocus(seen.X, seen.Y + 6f);
        await Shot($"{ShotPrefix}-{id}-attack-40m");
        await EndMatch();
    }

    // The pictures' file name prefix (the task that last changed them).
    private const string ShotPrefix = "m6v34";

    // ---- helpers ----

    private int UnitOf(UnitSlot slot, int faction)
    {
        for (int u = 0; u < _data.Units.Length; u++) if (_data.Units[u].Faction == faction && _data.Units[u].Slot == slot) return u;
        return -1;
    }

    private int BuildingOf(BuildingSlot slot, int faction)
    {
        for (int b = 0; b < _data.Buildings.Length; b++) if (_data.Buildings[b].Faction == faction && _data.Buildings[b].Slot == slot) return b;
        return -1;
    }

    private EntityHandle Handle(int slot) => new(slot, U.Generation[slot]);

    private void StartMatch(GameData data, params string[] extra)
    {
        _match = GD.Load<PackedScene>("res://scenes/Match.tscn").Instantiate<Match>();
        AddChild(_match);
        var args = new List<string> { "--seed", "1", "--units", "0", "--no-bases", "--mute" };
        args.AddRange(extra);
        _match.Start(data, LaunchOptions.Parse(args.ToArray()));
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
        if (type < 0) return -1;
        var alive = new bool[U.Capacity];
        for (int i = 0; i < U.Capacity; i++) alive[i] = U.Alive[i];
        _sim.Enqueue(Command.SpawnUnit(player, type, at));
        _sim.Tick();
        _sim.Tick();
        for (int i = 0; i < U.Capacity; i++) if (U.Alive[i] && !alive[i]) return i;
        return -1;
    }

    // A finished building of `type` for `player` on an open anchor near `near`, or -1.
    private int SpawnBuilding(int player, int type, NVector2 near)
    {
        if (type < 0) return -1;
        BuildingDef def = _data.Buildings[type];
        NavGrid g = W.NavGrid;
        BuildingStore b = W.Buildings;
        for (int r = 0; r <= 12; r++)
            for (int dy = -r; dy <= r; dy++)
                for (int dx = -r; dx <= r; dx++)
                {
                    if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != r) continue;
                    if (!g.WorldToCell(near + new NVector2(dx, dy) * MapConstants.CellSize, out int cx, out int cy)) continue;
                    if (cx < 3 || cy < 3 || cx + def.FootprintWidth >= g.Width - 3 || cy + def.FootprintHeight >= g.Height - 3) continue;
                    int a = cy * g.Width + cx;
                    if (!b.Fits(type, a)) continue;
                    _sim.Enqueue(Command.SpawnBuilding(player, type, PlacementGhost.AnchorPoint(g, a)));
                    _sim.Tick();
                    _sim.Tick();
                    int slot = b.SlotAt(cx, cy);
                    return slot >= 0 && b.TypeId[slot] == type ? slot : -1;
                }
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
