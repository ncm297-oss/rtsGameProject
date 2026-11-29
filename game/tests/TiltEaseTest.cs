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
using Rts.Sim.Save;
using Rts.Sim.ViewApi;
using NVector2 = System.Numerics.Vector2;

namespace Rts.Game.Tests;

/// <summary>
/// M6-VH11 (BUG-1956, BUG-1957): the eased tilt of a rigid model (<see cref="UnitViews.EaseTilt"/>) and its contact points
/// (<see cref="UnitModels.Contacts"/>) through the real view. Rigid types are the manifest's <c>rigidModels</c> (no unit id literal).
/// </summary>
/// <remarks>
/// Headless, in the scene loop: <c>&amp; $env:GODOT --headless --path game res://tests/TiltEaseTest.tscn</c>; prints "TILT EASE TEST
/// PASS" or FAIL lines. The sim is ticked here and the view synced three 1 / 60 s frames a tick (alpha 0, 1/3, 2/3: game speed
/// 1), so the view's game clock runs as in a match. Rows, per rigid type:
/// <list type="bullet">
/// <item>(W) standing still: moved in one frame from flat ground to a ramp's middle (a gap of the whole ramp's slope), its
/// shown tilt reaches the rule's plane (<see cref="UnitViews.RulePlane"/>) exactly within 0.5 s of game time, and then neither
/// it nor the model's transform changes for 5 s.</item>
/// <item>(Q) paused: half way through that glide, the tree paused for 30 frames moves nothing; a sync with no game time passed
/// (the same tick and alpha) moves nothing.</item>
/// <item>(N) the first frame a machine is shown is the rule's plane at once, never eased from level or a stale tilt: spawned on
/// the ramp; out of the fog (seen on flat ground, hidden, moved onto the ramp unseen, seen again); a slot reused by a new
/// machine of the same type (freed on flat ground); a new view bound to a loaded save.</item>
/// <item>(L) on flat ground the model's transform is exactly the base's, also 1 s after it drove off the ramp onto it; (E) at a
/// plateau edge (front over the drop) and a cliff's foot (front to the wall), standing 1 s: level, the base's transform.</item>
/// <item>(V) never a flip: every frame of every row, the drawn up points up and leans no more than the map's steepest ground.</item>
/// <item>(A) 40 machines on ramp cells moving and turning: 120 syncs allocate 0 bytes.</item>
/// <item>(C) a forged third rigid model (made here, three wheels, a long body; a forged data copy points the first rigid type
/// at it): its contact rectangle is its own wheels' bottoms, read from its mesh with no code change, and on the ramp's middle
/// each wheel's bottom is within 0.05 m of the ground.</item>
/// </list>
/// </remarks>
public partial class TiltEaseTest : Node
{
    private const string Tag = "TILT EASE TEST";
    private const float Frame = 1f / 60f;

    private readonly List<string> _failures = new();
    private string? _shots;
    private GameData _data = null!;
    private int[] _rigid = Array.Empty<int>();
    private Match _match = null!;
    private Simulation _sim = null!;
    private UnitViews _units = null!;
    private NVector2 _rampMid, _rampUp, _flat, _edge, _edgeDir, _cliff, _cliffDir;
    private float _steepestDeg;
    private int _flips;
    private string _flipAt = "";

    private World W => _sim.World;
    private UnitStore U => _sim.World.Units;

    public override async void _Ready()
    {
        string[] args = OS.GetCmdlineUserArgs();
        int shotsAt = Array.IndexOf(args, "--shots");
        if (shotsAt >= 0 && shotsAt + 1 < args.Length && DisplayServer.GetName() != "headless") { _shots = args[shotsAt + 1]; Directory.CreateDirectory(_shots); }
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
            if (Check(_rigid.Length > 0, "no rigidModels entries"))
            {
                StartMatch(fog: false);
                if (Check(FindPlaces(), "the seed-1 map has no ramp, flat spot, plateau edge or cliff foot"))
                {
                    _steepestDeg = Mathf.RadToDeg(MathF.Atan(UnitViews.SteepestGround(W.Heightmap)));
                    foreach (int type in _rigid)
                    {
                        await StillAndPausedRows(type);
                        FirstShownRows(type);
                        FlatRows(type);
                        LevelRows(type);
                    }
                    LoadRows(_rigid[0]);
                    AllocationRows();
                    if (_shots != null) await Pictures();
                }
                await EndMatch();
                StartMatch(fog: true);
                if (FindPlaces()) foreach (int type in _rigid) FogRows(type);
                await EndMatch();
                GD.Print(string.Create(CultureInfo.InvariantCulture, $"(V) every frame of every row: {_flips} drawn up pointing down or leaning over the map's steepest ground {_steepestDeg:F2} deg (+0.5){_flipAt}"));
                Check(_flips == 0, $"(V) {_flips} frames flipped or over the steepest ground: {_flipAt}");

                forged = Path.Combine(Path.GetTempPath(), $"m6vh11-tilt-data-{System.Environment.ProcessId}");
                await ForgedRows(dataDir, forged, ids[0]);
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

    // ---- (W) standing still, (Q) paused ----

    private async Task StillAndPausedRows(int type)
    {
        string id = _data.Units[type].Key;
        int slot = SpawnUnit(0, type, _flat);
        if (!Check(slot >= 0, $"(W) {id}: no spawn")) return;
        float facing = MathF.Atan2(_rampUp.Y, _rampUp.X) + 0.3f;
        Place(slot, _flat, facing);
        Frames3(slot);
        Check(_units.ShownTilt(slot) == Vector3.Zero, $"(W) {id}: tilted on flat ground {_units.ShownTilt(slot)}");
        // One frame later it stands on the ramp's middle: the gap is the ramp's whole slope.
        Place(slot, _rampMid, facing);
        _sim.Tick();
        Place(slot, _rampMid, facing);
        _units.Sync(W, 0f, Frame);
        Vector3 rule = Rule(slot, 0f);
        float gapDeg = Mathf.RadToDeg(UnitViews.PlaneUp(_units.ShownTilt(slot)).AngleTo(UnitViews.PlaneUp(rule)));

        // (Q) half way: the tree paused, then a sync of the same moment.
        _units.Sync(W, 1f / 3f, Frame);
        Vector3 midTilt = _units.ShownTilt(slot);
        Transform3D midModel = _units.ModelOf(slot)!.Transform;
        GetTree().Paused = true;
        await Frames(30);
        bool pausedStill = _units.ShownTilt(slot) == midTilt && _units.ModelOf(slot)!.Transform == midModel;
        GetTree().Paused = false;
        _units.Sync(W, 1f / 3f, Frame); // no game time since the last sync
        bool sameMoment = _units.ShownTilt(slot) == midTilt && _units.ModelOf(slot)!.Transform == midModel;
        bool midway = midTilt != rule && midTilt != Vector3.Zero;
        GD.Print(string.Create(CultureInfo.InvariantCulture, $"(Q) {id} half way through its glide (tilt {midTilt}, the rule {rule}): 30 paused frames moved it {!pausedStill}; a sync of the same moment moved it {!sameMoment}"));
        Check(midway && pausedStill && sameMoment, $"(Q) {id}: mid-glide {midway}, still while paused {pausedStill}, still on a sync with no game time {sameMoment}");

        // (W) settled within 0.5 s of game time (frames of 1 / 60 s since the move), then constant for 5 s.
        int frames = 2, settledAt = -1;
        _units.Sync(W, 2f / 3f, Frame);
        frames++;
        if (_units.ShownTilt(slot) == Rule(slot, 2f / 3f)) settledAt = frames;
        for (int t = 0; t < 20 && settledAt < 0; t++)
        {
            _sim.Tick();
            Place(slot, _rampMid, facing);
            for (int f = 0; f < 3 && settledAt < 0; f++)
            {
                _units.Sync(W, f / 3f, Frame);
                frames++;
                Flip(slot, $"(W) {id}");
                if (_units.ShownTilt(slot) == Rule(slot, f / 3f)) settledAt = frames;
            }
        }
        Vector3 settled = _units.ShownTilt(slot);
        Transform3D settledModel = _units.ModelOf(slot)!.Transform;
        int changes = 0;
        for (int t = 0; t < 100; t++)
        {
            _sim.Tick();
            Place(slot, _rampMid, facing);
            for (int f = 0; f < 3; f++)
            {
                _units.Sync(W, f / 3f, Frame);
                if (_units.ShownTilt(slot) != settled || _units.ModelOf(slot)!.Transform != settledModel) changes++;
            }
        }
        GD.Print(string.Create(CultureInfo.InvariantCulture, $"(W) {id} moved in one frame from flat ground onto the ramp's middle (a gap of {gapDeg:F1} deg): on the rule's plane after {settledAt} frames ({settledAt * Frame:F3} s), then {changes} changes in 5 s (300 frames)"));
        Check(settledAt > 0 && settledAt * Frame <= 0.5f + 1e-4f && changes == 0 && gapDeg > 10f, $"(W) {id}: gap {gapDeg} deg, settled after {settledAt} frames (want within 0.5 s), {changes} changes after");
        Free(slot);
    }

    // ---- (N) the first shown frame ----

    private void FirstShownRows(int type)
    {
        string id = _data.Units[type].Key;
        float facing = MathF.Atan2(_rampUp.Y, _rampUp.X) + 0.5f;
        // Spawned on the ramp.
        int slot = SpawnUnit(0, type, _rampMid);
        if (!Check(slot >= 0, $"(N) {id}: no spawn")) return;
        Place(slot, _rampMid, facing);
        _units.Sync(W, 0.5f, Frame);
        Vector3 rule = Rule(slot, 0.5f);
        GD.Print($"(N) {id} spawned on the ramp: first shown tilt {_units.ShownTilt(slot)}, the rule's plane {rule}");
        Check(rule != Vector3.Zero && _units.ShownTilt(slot) == rule, $"(N) {id} spawned: first shown {_units.ShownTilt(slot)}, want the rule's plane {rule}");
        // A slot reused by a new machine of the type: the first freed on flat ground (shown level), the next spawned on the ramp.
        Place(slot, _flat, facing);
        Frames3(slot);
        U.Free(Handle(slot));
        _units.Sync(W, 1f, Frame);
        int next = SpawnUnit(0, type, _rampMid);
        if (Check(next == slot, $"(N) {id}: the new machine took slot {next}, not the freed {slot}"))
        {
            Place(next, _rampMid, facing);
            _units.Sync(W, 0.5f, Frame);
            rule = Rule(next, 0.5f);
            GD.Print($"(N) {id} slot {slot} reused (freed level on flat ground): first shown tilt {_units.ShownTilt(next)}, the rule's plane {rule}");
            Check(rule != Vector3.Zero && _units.ShownTilt(next) == rule, $"(N) {id} reused slot: first shown {_units.ShownTilt(next)}, want the rule's plane {rule}");
        }
        if (next >= 0) Free(next);
    }

    // Out of the fog: a player-1 machine seen by a player-0 watcher on flat ground, hidden when the watcher goes, moved onto the
    // ramp unseen, then seen again by a watcher beside it.
    private void FogRows(int type)
    {
        string id = _data.Units[type].Key;
        int watcherType = WatcherType();
        float facing = MathF.Atan2(_rampUp.Y, _rampUp.X) + 0.5f;
        int slot = SpawnUnit(1, type, _flat);
        int watcher = SpawnUnit(0, watcherType, _flat + new NVector2(3f, 0f));
        if (!Check(slot >= 0 && watcher >= 0, $"(N) {id} fog: spawn failed")) return;
        Place(slot, _flat, facing);
        bool seen = TickUntil(slot, true, 12);
        U.Free(Handle(watcher));
        bool hidden = TickUntil(slot, false, 12);
        Place(slot, _rampMid, facing);
        _units.Sync(W, 0f, Frame); // still hidden: nothing drawn
        watcher = SpawnUnit(0, watcherType, _rampMid - _rampUp * 3f);
        bool shownAgain = false, exact = false;
        Vector3 first = Vector3.Zero, rule = Vector3.Zero;
        for (int t = 0; t < 12 && !shownAgain; t++)
        {
            _sim.Tick();
            Place(slot, _rampMid, facing);
            for (int f = 0; f < 3 && !shownAgain; f++)
            {
                _units.Sync(W, f / 3f, Frame);
                if (!_units.IsShown(slot)) continue;
                shownAgain = true;
                first = _units.ShownTilt(slot);
                rule = Rule(slot, f / 3f);
                exact = rule != Vector3.Zero && first == rule;
            }
        }
        GD.Print($"(N) {id} out of the fog: seen on flat ground {seen}, hidden {hidden}, moved onto the ramp unseen and seen again {shownAgain}: first shown tilt {first}, the rule's plane {rule}");
        Check(seen && hidden && shownAgain && exact, $"(N) {id} out of the fog: seen {seen}, hidden {hidden}, seen again {shownAgain}, first shown {first} want the rule's plane {rule}");
        if (watcher >= 0 && U.Alive[watcher]) U.Free(Handle(watcher));
        Free(slot);
    }

    // Ticks (three frames a tick) until slot `slot` is shown (or hidden); false after `ticks` ticks.
    private bool TickUntil(int slot, bool shown, int ticks)
    {
        for (int t = 0; t < ticks; t++)
        {
            NVector2 at = U.Position[slot];
            float facing = U.Facing[slot];
            _sim.Tick();
            Place(slot, at, facing);
            for (int f = 0; f < 3; f++) _units.Sync(W, f / 3f, Frame);
            if (_units.IsShown(slot) == shown) return true;
        }
        return false;
    }

    private int WatcherType()
    {
        for (int t = 0; t < _data.Units.Length; t++) if (Array.IndexOf(_rigid, t) < 0 && _data.Units[t].Sight > 0) return t;
        return 0;
    }

    // After a load: a save of a world holding a machine on the ramp mid-glide, loaded, and a new view bound to it.
    private void LoadRows(int type)
    {
        string id = _data.Units[type].Key;
        int slot = SpawnUnit(0, type, _flat);
        if (!Check(slot >= 0, $"(N) {id} load: no spawn")) return;
        float facing = MathF.Atan2(_rampUp.Y, _rampUp.X) + 0.5f;
        Place(slot, _flat, facing);
        Frames3(slot);
        _sim.Tick();
        Place(slot, _rampMid, facing);
        _units.Sync(W, 0f, Frame); // mid-glide in the match's view
        using var stream = new MemoryStream();
        if (!Check(_sim.TrySave(stream, out SaveError err), $"(N) {id} load: save failed {err}")) return;
        stream.Position = 0;
        if (!Check(Simulation.TryLoad(_data, stream, out Simulation? b, out SaveError lerr) && b != null, $"(N) {id} load: load failed {lerr}")) return;
        var views = new UnitViews();
        AddChild(views);
        views.Bind(_data, b!.World.Units.Capacity, new uint[] { 0xC03030, 0x3060D0 });
        views.Sync(b.World, 0.5f, Frame);
        var yaw = new Basis(Vector3.Up, UnitViews.Yaw(UnitViews.BlendFacing(b.World.Units.PrevFacing[slot], b.World.Units.Facing[slot], 0.5f)));
        Vector3 rule = views.RulePlane(b.World.Heightmap, UnitViews.GroundPoint(b.World, slot, 0.5f), yaw, type);
        GD.Print($"(N) {id} after a load (the match's view mid-glide at {_units.ShownTilt(slot)}): the new view's first shown tilt {views.ShownTilt(slot)}, the rule's plane {rule}");
        Check(rule != Vector3.Zero && views.ShownTilt(slot) == rule, $"(N) {id} after a load: first shown {views.ShownTilt(slot)}, want the rule's plane {rule}");
        RemoveChild(views);
        views.QueueFree();
        Free(slot);
    }

    // ---- (L) flat ground, (E) plateau edge and cliff foot ----

    private void FlatRows(int type)
    {
        string id = _data.Units[type].Key;
        int slot = SpawnUnit(0, type, _flat);
        if (!Check(slot >= 0, $"(L) {id}: no spawn")) return;
        Place(slot, _flat, 0.4f);
        Frames3(slot);
        bool flatExact = _units.ModelOf(slot)!.Transform == BaseTransform(type) && _units.ShownTilt(slot) == Vector3.Zero;
        // Drive from the ramp's middle down off its foot and on to the flat spot at the data speed, then stand 1 s.
        Place(slot, _rampMid, 0f);
        _units.Sync(W, 0f); // a placement: on the ramp at once
        bool tilted = _units.ShownTilt(slot) != Vector3.Zero;
        NVector2 from = _rampMid;
        float perTick = _data.Units[type].SpeedPerTick;
        // Down the ramp to 8 m past its foot, then across to the flat spot.
        NVector2 foot = _rampMid - _rampUp * 12f;
        foreach (NVector2 to in new[] { foot, _flat })
        {
            NVector2 dir = NVector2.Normalize(to - from);
            float facing = MathF.Atan2(dir.Y, dir.X);
            float length = NVector2.Distance(from, to);
            for (float d = 0f; d < length; d += perTick)
            {
                _sim.Tick();
                U.PrevPosition[slot] = from + dir * d;
                U.Position[slot] = from + dir * Math.Min(d + perTick, length);
                U.PrevFacing[slot] = U.Facing[slot] = facing;
                for (int f = 0; f < 3; f++) { _units.Sync(W, f / 3f, Frame); Flip(slot, $"(L) {id}"); }
            }
            from = to;
        }
        Place(slot, _flat, U.Facing[slot]);
        for (int t = 0; t < 20; t++) Frames3(slot);
        bool after = _units.ModelOf(slot)!.Transform == BaseTransform(type) && _units.ShownTilt(slot) == Vector3.Zero;
        GD.Print($"(L) {id} on flat ground: the base transform exactly {flatExact}; driven off the ramp (tilted on it {tilted}) and standing 1 s on flat ground: the base transform exactly {after}");
        Check(flatExact && tilted && after, $"(L) {id}: flat exact {flatExact}, tilted on the ramp {tilted}, exact 1 s after driving off it {after} (model {_units.ModelOf(slot)!.Transform}, want {BaseTransform(type)})");
        Free(slot);
    }

    private void LevelRows(int type)
    {
        string id = _data.Units[type].Key;
        foreach ((string label, NVector2 at, NVector2 dir) in new[] { ("plateau edge, front over the drop", _edge, _edgeDir), ("cliff foot, front to the wall", _cliff, _cliffDir) })
        {
            int slot = SpawnUnit(0, type, at - dir * 2f);
            if (!Check(slot >= 0, $"(E) {id} {label}: no spawn")) continue;
            Place(slot, at, MathF.Atan2(dir.Y, dir.X));
            for (int t = 0; t < 20; t++) Frames3(slot);
            bool exact = _units.ShownTilt(slot) == Vector3.Zero && _units.ModelOf(slot)!.Transform == BaseTransform(type);
            GD.Print($"(E) {id} standing 1 s at the {label}: level and the base transform exactly {exact}");
            Check(exact, $"(E) {id} at the {label}: tilt {_units.ShownTilt(slot)}, model {_units.ModelOf(slot)!.Transform}");
            Free(slot);
        }
    }

    // ---- (A) no allocation ----

    private void AllocationRows()
    {
        NavGrid g = W.NavGrid;
        var slots = new List<int>();
        var before = new bool[U.Capacity];
        for (int i = 0; i < U.Capacity; i++) before[i] = U.Alive[i];
        int placed = 0;
        for (int y = 2; y < g.Height - 2 && placed < 40; y++)
            for (int x = 2; x < g.Width - 2 && placed < 40; x++)
            {
                if (!W.Heightmap.IsRamp(x, y) || !g.IsPassable(x, y)) continue;
                _sim.Enqueue(Command.SpawnUnit(placed % 2, _rigid[placed % _rigid.Length], g.CellCenter(x, y)));
                placed++;
            }
        _sim.Tick();
        _sim.Tick();
        for (int i = 0; i < U.Capacity; i++) if (U.Alive[i] && !before[i]) slots.Add(i);
        var home = new NVector2[slots.Count];
        for (int k = 0; k < slots.Count; k++) home[k] = U.Position[slots[k]];
        // Moving and turning on their cells: a circle of 0.6 m, a degree a frame.
        void Step(int frame)
        {
            for (int k = 0; k < slots.Count; k++)
            {
                int s = slots[k];
                float a = frame * 0.05f + k;
                U.PrevPosition[s] = U.Position[s];
                U.Position[s] = home[k] + new NVector2(MathF.Cos(a), MathF.Sin(a)) * 0.6f;
                U.PrevFacing[s] = U.Facing[s];
                U.Facing[s] = a + MathF.PI / 2f;
            }
        }
        for (int f = 0; f < 30; f++) { Step(f); _units.Sync(W, (f % 3) / 3f, Frame); } // warm (the map's caches, the nodes)
        long bytes = 0;
        int tilted = 0;
        for (int f = 30; f < 150; f++)
        {
            if (f % 3 == 0) { _sim.Tick(); Step(f); }
            long start = GC.GetAllocatedBytesForCurrentThread();
            _units.Sync(W, (f % 3) / 3f, Frame);
            bytes += GC.GetAllocatedBytesForCurrentThread() - start;
        }
        foreach (int s in slots) if (_units.ShownTilt(s) != Vector3.Zero) tilted++;
        GD.Print($"(A) {slots.Count} machines on ramp cells moving and turning ({tilted} drawn tilted at the end): 120 syncs allocated {bytes} bytes");
        Check(slots.Count == 40 && tilted > 20 && bytes == 0, $"(A) {slots.Count} machines, {tilted} tilted, 120 syncs allocated {bytes} bytes");
        foreach (int s in slots) if (U.Alive[s]) U.Free(Handle(s));
        _units.Sync(W, 1f);
    }

    // ---- (C) a forged third rigid model ----

    // Three wheels (two behind, one ahead, each 0.12 x 0.5 x 0.5 m standing on the ground) under a 1.0 x 0.5 x 2.6 m body: its
    // contact rectangle is the wheels' bottoms, x [-0.61, 0.61], z [-1.05, 0.95]; the body reaches z +-1.3.
    private static readonly (Vector3 Centre, Vector3 Size)[] ForgedParts =
    {
        (new Vector3(0f, 0.6f, 0f), new Vector3(1.0f, 0.5f, 2.6f)),
        (new Vector3(-0.55f, 0.25f, 0.7f), new Vector3(0.12f, 0.5f, 0.5f)),
        (new Vector3(0.55f, 0.25f, 0.7f), new Vector3(0.12f, 0.5f, 0.5f)),
        (new Vector3(0f, 0.25f, -0.8f), new Vector3(0.12f, 0.5f, 0.5f)),
    };

    private async Task ForgedRows(string dataDir, string forged, string firstRigidId)
    {
        const string root = "res://m6vh11-forged/";
        string path = root + "forged/forged_machine/forged_machine.glb";
        var scene = new PackedScene();
        var node = new Node3D { Name = "forged_machine" };
        var mi = new MeshInstance3D { Name = "Body" };
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        st.SetMaterial(new StandardMaterial3D { ResourceName = UnitModels.TeamMaterialName, AlbedoColor = new Color(0.6f, 0.5f, 0.4f) });
        foreach ((Vector3 c, Vector3 s) in ForgedParts) AddBox(st, c, s);
        mi.Mesh = st.Commit();
        node.AddChild(mi);
        mi.Owner = node;
        scene.Pack(node);
        node.Free();
        scene.TakeOverPath(path); // the loader finds it in the resource cache: no file, no import
        CopyDir(dataDir, forged);
        int patched = 0;
        foreach (string file in Directory.GetFiles(forged, "units.json", SearchOption.AllDirectories))
        {
            JsonNode doc = JsonNode.Parse(File.ReadAllText(file))!;
            JsonArray? units = doc["units"]?.AsArray() ?? (doc as JsonArray);
            if (units == null) continue;
            foreach (JsonNode? u in units)
                if (u?["id"] is JsonNode idNode && (string)idNode! == firstRigidId) { u["model"] = "forged/forged_machine"; patched++; }
            if (patched > 0) File.WriteAllText(file, doc.ToJsonString());
            if (patched > 0) break;
        }
        DataLoadResult big = DataLoader.LoadAll(forged);
        if (!Check(big.Ok && patched == 1, $"(C) forged data: loaded {big.Ok}, {patched} entries patched")) return;
        GameData data = _data;
        _data = big.Data!;
        UnitModels.ModelRoot = root;
        try
        {
            StartMatch(fog: false);
            int type = _data.FindUnit(firstRigidId);
            UnitModels? models = _units.Models;
            bool rigid = models != null && models.IsRigid(type);
            Vector4 c = rigid ? models!.Contacts(type) : default;
            var want = new Vector4(-0.61f, 0.61f, -1.05f, 0.95f);
            bool own = rigid && Math.Abs(c.X - want.X) < 0.01f && Math.Abs(c.Y - want.Y) < 0.01f && Math.Abs(c.Z - want.Z) < 0.01f && Math.Abs(c.W - want.W) < 0.01f;
            GD.Print($"(C) a forged rigid model with three wheels: rigid {rigid}, contact rectangle {c} (want {want}: its wheels' bottoms), mesh bounds {models?.MeshBounds(type)}, {models?.Overhang(type).Length ?? 0} overhang points");
            Check(own, $"(C) forged model: rigid {rigid}, contact rectangle {c}, want {want}");
            if (rigid && FindPlaces())
            {
                int slot = SpawnUnit(0, type, _rampMid);
                if (Check(slot >= 0, "(C) forged model: no spawn"))
                {
                    float worst = 0f;
                    float axis = MathF.Atan2(_rampUp.Y, _rampUp.X);
                    foreach (float facing in new[] { axis, axis + MathF.PI / 2f, axis + MathF.PI / 4f })
                    {
                        Place(slot, _rampMid, facing);
                        _units.Sync(W, 1f);
                        Transform3D x = _units.ModelOf(slot)!.GlobalTransform;
                        for (int k = 1; k < ForgedParts.Length; k++)
                            foreach (float dx in new[] { -0.06f, 0.06f })
                                foreach (float dz in new[] { -0.25f, 0.25f })
                                {
                                    Vector3 p = x * (ForgedParts[k].Centre + new Vector3(dx, -0.25f, dz));
                                    worst = Math.Max(worst, Math.Abs(p.Y - TerrainHeight.At(W.Heightmap, p.X, p.Z)));
                                }
                    }
                    GD.Print(string.Create(CultureInfo.InvariantCulture, $"(C) the forged model on the ramp's middle facing along, across and at 45 deg: each wheel's bottom at most {worst:F3} m off the ground"));
                    Check(worst <= 0.05f, $"(C) forged model on the ramp: a wheel's bottom {worst} m off the ground");
                    Free(slot);
                }
            }
            await EndMatch();
        }
        finally
        {
            _data = data;
            UnitModels.ModelRoot = "res://assets/models/";
        }
    }

    // ---- pictures (windowed, -- --shots <dir>) ----

    // Each picture is two halves side by side: left as M6-V34 drew it (the plane through the outline's corners, no crest
    // share: set on the model by hand), right as drawn now. The crest: each machine straddling its ramp's top lip facing up it;
    // the foot: both machines straddling its foot facing up it; the side wall: the Ram at BUG-1956's worst point (155.22, 77.51)
    // driving at 60 degrees.
    private async Task Pictures()
    {
        GetTree().Root.Size = new Vector2I(1600, 900);
        RtsCamera camera = _match.GetNode<RtsCamera>("RtsCamera");
        // The ramp the camera sees whole (RigidSlopeTest's ViewRamp rule: no higher ground just south of it).
        ViewRamp();
        float axis = MathF.Atan2(_rampUp.Y, _rampUp.X);
        float half = RampHalf();
        NVector2 across = new(-_rampUp.Y, _rampUp.X);
        int ram = _rigid.Length > 1 ? _rigid[1] : _rigid[0];
        foreach ((string name, (int Type, NVector2 At, float Facing)[] machines) in new[]
        {
            ("m6vh11-crest-catapult-20m", new[] { (_rigid[0], _rampMid + _rampUp * (half - 0.25f), axis) }),
            ("m6vh11-crest-ram-20m", new[] { (ram, _rampMid + _rampUp * (half - 0.25f), axis) }),
            ("m6vh11-foot-20m", new[] { (_rigid[0], _rampMid - _rampUp * (half - 0.25f) - across * 1.6f, axis), (ram, _rampMid - _rampUp * (half - 0.25f) + across * 1.6f, axis) }),
            ("m6vh11-sidewall-20m", new[] { (ram, new NVector2(155.22f, 77.51f), 60f * MathF.PI / 180f) }),
        })
        {
            var slots = new List<int>();
            NVector2 centre = NVector2.Zero;
            foreach ((int type, NVector2 at, float facing) in machines)
            {
                int s = SpawnUnit(0, type, at);
                if (s < 0) continue;
                Place(s, at, facing);
                slots.Add(s);
                centre += at / machines.Length;
            }
            _units.Sync(W, 1f);
            camera.SetZoom(CameraLimits.MinZoom);
            camera.SetFocus(centre.X, centre.Y + 1f);
            Image now = await Shot();
            // M6-V34's drawing of the same placements, set on each model by hand.
            foreach (int s in slots)
            {
                int type = U.TypeId[s];
                var yaw = new Basis(Vector3.Up, UnitViews.Yaw(U.Facing[s]));
                Aabb box = _units.Models!.MeshBounds(type);
                float sc = _data.Units[type].Scale;
                Vector3 old = UnitViews.GroundPlane(W.Heightmap, UnitViews.GroundPoint(W, s, 1f), yaw, new Vector4(box.Position.X * sc, box.End.X * sc, box.Position.Z * sc, box.End.Z * sc), 0f);
                Basis b = old.X == 0f && old.Y == 0f ? Basis.Identity : UnitViews.TiltBasis(old.X, old.Y);
                _units.ModelOf(s)!.Transform = new Transform3D(b.Scaled(new Vector3(sc, sc, sc)), new Vector3(0f, old.Z - UnitViews.DrawnHeight(_data.Units[type]) / 2f, 0f));
            }
            Image before = await Shot();
            var both = Image.CreateEmpty(before.GetWidth() * 2, before.GetHeight(), false, before.GetFormat());
            both.BlitRect(before, new Rect2I(0, 0, before.GetWidth(), before.GetHeight()), Vector2I.Zero);
            now.Convert(before.GetFormat());
            both.BlitRect(now, new Rect2I(0, 0, now.GetWidth(), now.GetHeight()), new Vector2I(before.GetWidth(), 0));
            string path = Path.Combine(_shots!, name + ".png");
            GD.Print($"screenshot {path} ({both.SavePng(path)}): left M6-V34, right M6-VH11");
            foreach (int s in slots) Free(s);
        }
    }

    // Sets _rampMid / _rampUp to the first ramp (map order) with open ground at both ends and nothing within 30 m south of it
    // higher than its top (windowed the camera looks north); leaves them when none.
    private void ViewRamp()
    {
        NavGrid g = W.NavGrid;
        Heightmap hm = W.Heightmap;
        float cs = MapConstants.CellSize;
        var seen = new HashSet<int>();
        Span<float> corners = stackalloc float[4];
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
                var mid = new NVector2((minX + maxX + 1) * cs / 2f, (minY + maxY + 1) * cs / 2f);
                TerrainHeight.CellCorners(hm, (minX + maxX) / 2, (minY + maxY) / 2, corners);
                bool alongX = corners[0] != corners[1];
                float half = alongX ? (maxX - minX + 1) * cs / 2f : (maxY - minY + 1) * cs / 2f;
                NVector2 axis = alongX ? new NVector2(1f, 0f) : new NVector2(0f, 1f);
                NVector2 up = TerrainHeight.At(hm, (mid + axis * half * 0.9f).X, (mid + axis * half * 0.9f).Y) > TerrainHeight.At(hm, (mid - axis * half * 0.9f).X, (mid - axis * half * 0.9f).Y) ? axis : -axis;
                NVector2 low = mid - up * (half + 6f), high = mid + up * (half + 6f);
                if (!g.WorldToCell(low, out int lx, out int ly) || !g.WorldToCell(high, out int hx, out int hy) || !g.IsPassable(lx, ly) || !g.IsPassable(hx, hy)) continue;
                float top = TerrainHeight.At(hm, high.X, high.Y);
                bool clear = true;
                for (float sy = 2f; sy <= 30f && clear; sy += 2f)
                    for (float sx = -10f; sx <= 10f && clear; sx += 2f)
                        clear = TerrainHeight.At(hm, mid.X + sx, (maxY + 1) * cs + sy) <= top;
                if (!clear) continue;
                (_rampMid, _rampUp) = (mid, up);
                return;
            }
    }

    private float RampHalf()
    {
        // Out from the middle along the ramp while on its cells: the ramp's half length (whole cells).
        float half = 0f;
        for (float d = 0.5f; d < 20f; d += 0.5f)
        {
            NVector2 p = _rampMid + _rampUp * d;
            int cx = (int)(p.X / MapConstants.CellSize), cy = (int)(p.Y / MapConstants.CellSize);
            if (!W.Heightmap.IsRamp(cx, cy)) break;
            half = d + 0.5f;
        }
        return MathF.Floor(half / MapConstants.CellSize) * MapConstants.CellSize;
    }

    private async Task<Image> Shot()
    {
        await Frames(6);
        for (int i = 0; i < 3; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        return GetViewport().GetTexture().GetImage();
    }

    private static void AddBox(SurfaceTool st, Vector3 c, Vector3 s)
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

    // ---- helpers ----

    // One tick standing where it is, three frames.
    private void Frames3(int slot)
    {
        NVector2 at = U.Position[slot];
        float facing = U.Facing[slot];
        _sim.Tick();
        Place(slot, at, facing);
        for (int f = 0; f < 3; f++) { _units.Sync(W, f / 3f, Frame); Flip(slot, "standing"); }
    }

    // The rule's plane for slot `slot` at alpha `alpha` (what the view eases toward).
    private Vector3 Rule(int slot, float alpha)
    {
        var yaw = new Basis(Vector3.Up, UnitViews.Yaw(UnitViews.BlendFacing(U.PrevFacing[slot], U.Facing[slot], alpha)));
        return _units.RulePlane(W.Heightmap, UnitViews.GroundPoint(W, slot, alpha), yaw, U.TypeId[slot]);
    }

    // (V): counts a drawn up pointing down or leaning over the map's steepest ground (+0.5 deg).
    private void Flip(int slot, string row)
    {
        if (_units.ModelOf(slot) is not Node3D m || !_units.IsShown(slot)) return;
        Vector3 up = m.GlobalTransform.Basis.Y.Normalized();
        float lean = Mathf.RadToDeg(up.AngleTo(Vector3.Up));
        if (up.Y > 0f && lean <= _steepestDeg + 0.5f) return;
        if (_flips++ < 3) _flipAt += string.Create(CultureInfo.InvariantCulture, $"; {row} at ({U.Position[slot].X:F2}, {U.Position[slot].Y:F2}) up {up} lean {lean:F2}");
    }

    private Transform3D BaseTransform(int type)
    {
        float s = _data.Units[type].Scale;
        return new Transform3D(Basis.Identity.Scaled(new Vector3(s, s, s)), new Vector3(0f, -(UnitViews.DrawnHeight(_data.Units[type]) / 2f), 0f));
    }

    private bool FindPlaces()
    {
        NavGrid g = W.NavGrid;
        Heightmap hm = W.Heightmap;
        int ramp = -1, edge = -1, cliff = -1, flat = -1;
        for (int y = 4; y < g.Height - 4; y++)
            for (int x = 4; x < g.Width - 4; x++)
            {
                if (!g.IsPassable(x, y)) continue;
                if (ramp < 0 && hm.IsRamp(x, y) && g.IsPassable(x + 1, y) && g.IsPassable(x - 1, y) && g.IsPassable(x, y + 1) && g.IsPassable(x, y - 1)) ramp = y * g.Width + x;
                if (hm.IsRamp(x, y) || UnitViews.RampDistance(hm, x, y) < 4) continue;
                foreach ((int dx, int dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    // A plateau's edge: lower ground within two cells ahead (RigidSlopeTest's scan), open ground behind.
                    for (int r = 1; r <= 2 && edge < 0; r++)
                        if (hm.LevelAt(x + dx * r, y + dy * r) < hm.LevelAt(x, y) && g.IsPassable(x - dx, y - dy) && g.IsPassable(x - 2 * dx, y - 2 * dy))
                            (edge, _edgeDir) = (y * g.Width + x, new NVector2(dx, dy));
                    if (cliff < 0 && hm.LevelAt(x + dx, y + dy) > hm.LevelAt(x, y) && g.IsPassable(x - dx, y - dy) && g.IsPassable(x - 2 * dx, y - 2 * dy))
                        (cliff, _cliffDir) = (y * g.Width + x, new NVector2(dx, dy));
                }
            }
        if (ramp < 0 || edge < 0 || cliff < 0) { GD.Print($"places: ramp {ramp}, plateau edge {edge}, cliff foot {cliff}"); return false; }
        g.WorldToCell(g.CellCenter(ramp % g.Width, ramp / g.Width), out int rx, out int ry);
        var seen = new HashSet<int> { ramp };
        var todo = new Queue<int>();
        todo.Enqueue(ramp);
        int minX = rx, maxX = rx, minY = ry, maxY = ry;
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
        float cs = MapConstants.CellSize;
        _rampMid = new NVector2((minX + maxX + 1) * cs / 2f, (minY + maxY + 1) * cs / 2f);
        Span<float> corners = stackalloc float[4];
        TerrainHeight.CellCorners(hm, (minX + maxX) / 2, (minY + maxY) / 2, corners);
        bool alongX = corners[0] != corners[1];
        float half = alongX ? (maxX - minX + 1) * cs / 2f : (maxY - minY + 1) * cs / 2f;
        NVector2 axis = alongX ? new NVector2(1f, 0f) : new NVector2(0f, 1f);
        float hiA = TerrainHeight.At(hm, (_rampMid + axis * half * 0.9f).X, (_rampMid + axis * half * 0.9f).Y);
        float hiB = TerrainHeight.At(hm, (_rampMid - axis * half * 0.9f).X, (_rampMid - axis * half * 0.9f).Y);
        _rampUp = hiA > hiB ? axis : -axis;
        // The flat spot: open ground on the ramp's foot's level, no ramp within 6 cells, 8 m to 30 m from the foot, nearest first.
        NVector2 foot = _rampMid - _rampUp * (half + 8f);
        float best = float.MaxValue;
        for (int y = 4; y < g.Height - 4; y++)
            for (int x = 4; x < g.Width - 4; x++)
            {
                if (!g.IsPassable(x, y) || UnitViews.RampDistance(hm, x, y) < 6) continue;
                bool level = true;
                for (int dy = -3; dy <= 3 && level; dy++)
                    for (int dx = -3; dx <= 3 && level; dx++)
                        level = hm.LevelAt(x + dx, y + dy) == hm.LevelAt(x, y) && g.IsPassable(x + dx, y + dy);
                float d = NVector2.Distance(g.CellCenter(x, y), foot);
                if (level && d < best && TerrainHeight.At(hm, g.CellCenter(x, y).X, g.CellCenter(x, y).Y) == TerrainHeight.At(hm, foot.X, foot.Y)) (best, flat) = (d, y * g.Width + x);
            }
        if (flat < 0) { GD.Print($"places: no flat spot on the level of the ramp's foot ({foot.X}, {foot.Y})"); return false; }
        _edge = g.CellCenter(edge % g.Width, edge / g.Width);
        _cliff = g.CellCenter(cliff % g.Width, cliff / g.Width);
        _flat = g.CellCenter(flat % g.Width, flat / g.Width);
        return true;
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

    private void StartMatch(bool fog)
    {
        _match = GD.Load<PackedScene>("res://scenes/Match.tscn").Instantiate<Match>();
        AddChild(_match);
        var flags = new List<string> { "--seed", "1", "--units", "0", "--no-bases", "--mute", "--players", "2", "--no-combat" };
        if (!fog) flags.Add("--no-fog");
        _match.Start(_data, LaunchOptions.Parse(flags.ToArray()));
        var runner = _match.GetNode<SimRunner>("SimRunner");
        runner.ProcessMode = ProcessModeEnum.Disabled; // ticked here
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
