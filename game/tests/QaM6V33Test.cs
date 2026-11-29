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
/// QA (M6-V33): attacks on the rigid unit model (a model file with no skeleton, the manifest's <c>rigidModels</c>; no unit id
/// literal) beyond RigidModelTest's rows.
/// </summary>
/// <remarks>
/// Headless, in the scene loop: prints "QA M6-V33 TEST PASS" or FAIL lines. Rows:
/// <list type="bullet">
/// <item>(R) slot reuse in every order with a rigid type: rigid -> rigid (the instance kept), rigid -> skinned, skinned -> rigid,
/// rigid -> capsule, capsule -> rigid. After each: one model child or none, no player on a rigid model, a playing idle on a
/// skinned one, the capsule mesh only on a capsule.</item>
/// <item>(K) a crowd: 40 rigid machines among 80 figures, both sides, ordered through each other for 300 ticks with combat on;
/// every frame no rigid slot holds a player or a clip, the crowd schedule counts exactly the shown figures' players, a hurt
/// machine's bar line is its mesh top.</item>
/// <item>(M) status marks with no head bone: a Sandstorm over an enemy machine and a figure beside it; the machine's markers sit
/// on its mesh top (the same gap over the line as the figure's markers over its line), and above the drawn mesh.</item>
/// <item>(P) pause and speed: frames at rate 0, 1 and 2: the machine never gains a player, its pose is unchanged while paused.</item>
/// <item>(L) save and load mid-match: a moving machine saved at tick 40 and loaded into a fresh simulation and fresh views is
/// drawn as the same rigid model at the same place and yaw as the uninterrupted run, 60 ticks on.</item>
/// <item>(G) ground: on a ramp and on a plateau edge, how far the footprint's corners sit over or under the ground. M6-V34
/// (BUG-1955 fixed): re-stated from a printed known bug (the level model, the Catapult's wheels as literals) to a check: within
/// 0.05 m on the ramp (tilted), 0.00 at the edge (level; a corner over the drop is the cliff rule's, counted apart); windowed
/// with <c>-- --shots &lt;dir&gt;</c> it saves both.</item>
/// </list>
/// </remarks>
public partial class QaM6V33Test : Node
{
    private const string Tag = "QA M6-V33 TEST";

    private readonly List<string> _failures = new();
    private string? _shots;
    private GameData _data = null!;
    private int[] _rigid = Array.Empty<int>();
    private int[] _skinned = Array.Empty<int>();
    private Match _match = null!;
    private Simulation _sim = null!;
    private UnitViews _units = null!;
    private CombatViews _combat = null!;
    private AbilityViews _abilities = null!;
    private RtsCamera _camera = null!;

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
                foreach (int type in _rigid)
                {
                    ReuseRows(type);
                    await CrowdRows(type);
                    await MarkRows(type);
                    await PauseRows(type);
                    SaveLoadRows(type);
                    await GroundRows(type);
                }
            }
        }
        catch (Exception ex)
        {
            _failures.Add($"exception: {ex}");
        }
        UnitViews.UseModels = true;
        UnitModels.ModelRoot = "res://assets/models/";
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
            if (t >= 0) list.Add(t);
        }
        return list.ToArray();
    }

    // ---- (R) slot reuse in every order ----

    private void ReuseRows(int rigid)
    {
        string id = _data.Units[rigid].Key;
        var views = new UnitViews();
        AddChild(views);
        views.Bind(_data, 16, new uint[] { 0xC03030, 0x3060D0 });
        int capsule = 0;
        while (capsule < _data.Units.Length && views.DrawsModel(capsule)) capsule++;
        int figure = _skinned[0];
        if (!Check(capsule < _data.Units.Length, $"(R) {id}: no capsule type")) { views.Free(); return; }
        var sim = new Simulation(new SimConfig(7, 2, 16, 4096) { Data = _data });
        UnitStore u = sim.World.Units;
        NVector2 o = StartLayout.Block(sim.World.NavGrid, 1, west: true, 1f)[0];
        int slot = -1;
        Node3D? lastRigid = null;
        var seq = new[] { rigid, rigid, figure, rigid, capsule, rigid };
        var said = new List<string>();
        for (int k = 0; k < seq.Length; k++)
        {
            int kind = seq[k];
            sim.Enqueue(Command.SpawnUnit(k % 2, kind, o));
            sim.Tick();
            sim.Tick();
            int s = -1;
            for (int i = 0; i < u.Capacity; i++) if (u.Alive[i]) s = i;
            if (slot < 0) slot = s;
            if (!Check(s == slot, $"(R) {id} step {k}: took slot {s}, not {slot}")) break;
            views.Sync(sim.World, 1f, 1f / 60f);
            views.AdvanceAnimations(1.0 / 60.0, null);
            MeshInstance3D view = views.ViewOf(slot)!;
            Node3D? model = views.ModelOf(slot);
            int models = 0;
            foreach (Node c in view.GetChildren()) if (c is Node3D n && n.Name.ToString().StartsWith("Model", StringComparison.Ordinal) && !n.IsQueuedForDeletion()) models++;
            int players = model?.FindChildren("*", "AnimationPlayer", true, false).Count ?? 0;
            string from = k == 0 ? "empty" : Kind(seq[k - 1], rigid, figure);
            string to = Kind(kind, rigid, figure);
            bool ok;
            if (kind == rigid)
            {
                ok = model != null && models == 1 && players == 0 && views.AnimatorOf(slot) == null && views.ShownClip(slot) == -1 && view.Mesh == null
                     && views.ModelMeshOf(slot)!.GetSurfaceOverrideMaterial(views.Models!.TeamSurface(kind)) == views.Models.TeamMaterial(kind, k % 2);
                if (k > 0 && seq[k - 1] == rigid) Check(ReferenceEquals(model, lastRigid), $"(R) {id} rigid -> rigid: the instance was not kept (same scene)");
                lastRigid = model;
            }
            else if (kind == figure)
                ok = model != null && models == 1 && players == 1 && views.AnimatorOf(slot) is AnimationPlayer p && p.CurrentAnimation == "idle" && view.Mesh == null;
            else
                ok = model == null && models == 0 && views.AnimatorOf(slot) == null && view.Mesh == views.MeshOf(kind);
            said.Add($"{from} -> {to}: {models} model, {players} player, clip {views.ShownClip(slot)}");
            Check(view.Visible && ok, $"(R) {id} {from} -> {to}: model {model != null} ({models} model children), players {players}, animator {views.AnimatorOf(slot) != null}, clip {views.ShownClip(slot)}, mesh {(view.Mesh == null ? "none" : "capsule")}");
            u.Free(new EntityHandle(slot, u.Generation[slot]));
            views.Sync(sim.World, 1f);
        }
        GD.Print($"(R) {id} slot {slot}: {string.Join("; ", said)}");
        views.Free();
    }

    private string Kind(int t, int rigid, int figure) => t == rigid ? "rigid" : t == figure ? "skinned" : "capsule";

    // ---- (K) a crowd ----

    private async Task CrowdRows(int rigid)
    {
        string id = _data.Units[rigid].Key;
        StartMatch("--players", "2", "--no-fog");
        NVector2 c = StartLayout.Block(W.NavGrid, 1, west: true, 1f)[0] + new NVector2(30f, 0f);
        var machines = new List<int>();
        int n = 0;
        for (int p = 0; p < 2; p++)
            for (int k = 0; k < 60; k++)
            {
                int type = k % 3 == 1 ? rigid : _skinned[(k + p * 5) % _skinned.Length];
                float side = p == 0 ? -1f : 1f;
                _sim.Enqueue(Command.SpawnUnit(p, type, c + new NVector2(side * (12f + (k / 10) * 2.2f), (k % 10 - 5) * 2.2f)));
                n++;
            }
        for (int i = 0; i < 4; i++) _sim.Tick();
        for (int i = 0; i < U.Capacity; i++) if (U.Alive[i] && U.TypeId[i] == rigid) machines.Add(i);
        Check(machines.Count == 40, $"(K) {id}: {machines.Count} machines spawned, want 40");
        // Everyone through everyone: each side marches to the other's start.
        for (int i = 0; i < U.Capacity; i++)
        {
            if (!U.Alive[i]) continue;
            NVector2 to = new(2f * c.X - U.Position[i].X, U.Position[i].Y);
            _sim.Enqueue(Command.Move(U.Owner[i], new EntityHandle(i, U.Generation[i]), to));
        }
        int bad = 0, crowdBad = 0, frames = 0, moving = 0, attacking = 0, barsOnMachines = 0;
        float line = _units.OverlayLine(rigid), top = _units.Models!.MeshTop(rigid) * _data.Units[rigid].Scale;
        Check(Math.Abs(line - top) < 1e-4f && Math.Abs(_combat.BarLineOf(rigid) - top) < 1e-4f,
            $"(K) {id}: overlay line {line}, combat bar line {_combat.BarLineOf(rigid)}, mesh top x scale {top}");
        for (int t = 0; t < 300; t++)
        {
            _sim.Tick();
            foreach (float alpha in new[] { 0.25f, 0.75f })
            {
                _units.Sync(W, alpha, 1f / 60f);
                _combat.Sync(W, alpha);
                _units.AdvanceAnimations(1.0 / 60.0, null);
                frames++;
                int players = 0;
                for (int i = 0; i < U.Capacity; i++)
                {
                    if (!U.Alive[i]) continue;
                    if (U.TypeId[i] == rigid)
                    {
                        if (U.State[i] == UnitState.Moving) moving++;
                        if (U.State[i] == UnitState.Attacking) attacking++;
                        Node3D? m = _units.ModelOf(i);
                        if ((m == null || _units.AnimatorOf(i) != null || _units.ShownClip(i) != -1 || m.FindChildren("*", "AnimationPlayer", true, false).Count != 0) && bad++ < 3)
                            Check(false, $"(K) {id} tick {W.TickNumber}: machine {i} ({U.State[i]}): model {m != null}, player {_units.AnimatorOf(i) != null}, clip {_units.ShownClip(i)}");
                    }
                    else if (_units.IsShown(i) && _units.AnimatorOf(i) is AnimationPlayer a && a.Active) players++;
                }
                if (_units.Crowd.EligibleLastFrame != players && crowdBad++ < 3)
                    Check(false, $"(K) {id} tick {W.TickNumber}: the crowd counted {_units.Crowd.EligibleLastFrame}, {players} shown figures have an active player");
                for (int k = 0; k < _combat.ShownBars; k++) if (U.TypeId[_combat.BarSlot(k)] == rigid) barsOnMachines++;
            }
        }
        int alive = 0;
        foreach (int m in machines) if (U.Alive[m]) alive++;
        GD.Print($"(K) {id}: 40 machines among {n - 40} figures, 300 ticks x 2 frames: machine-frames moving {moving}, attacking {attacking}; {barsOnMachines} machine bars drawn; {alive} machines alive; {bad} slot problems, {crowdBad} crowd count problems");
        // M6-V34: a machine whose attack takes buildings only (the Battering Ram) has nothing to attack in this crowd.
        bool attacksUnits = _data.Units[rigid].Attack.Targets != AttackTargets.Buildings;
        Check(moving > 0 && (attacking > 0 || !attacksUnits), $"(K) {id}: the machines were never seen moving ({moving}) and attacking ({attacking})");
        Check(bad == 0 && crowdBad == 0, $"(K) {id}: {bad} slot problems, {crowdBad} crowd count problems");
        await EndMatch();
    }

    // ---- (M) status marks with no head bone ----

    private async Task MarkRows(int rigid)
    {
        string id = _data.Units[rigid].Key;
        int storm = _data.FindAbility("sandstorm");
        int priest = -1;
        for (int t = 0; t < _data.Units.Length && priest < 0; t++)
            foreach (int a in _data.Units[t].Abilities) if (a == storm) { priest = t; break; }
        int figure = _skinned[0];
        if (!Check(storm >= 0 && priest >= 0, "(M) no unit casts sandstorm")) return;
        StartMatch("--players", "2", "--no-fog", "--no-combat");
        NVector2 o = StartLayout.Block(W.NavGrid, 1, west: true, 1f)[0] + new NVector2(20f, 0f);
        int machine = SpawnUnit(1, rigid, o);
        int fig = SpawnUnit(1, figure, o + new NVector2(0f, 2.5f));
        int caster = SpawnUnit(0, priest, o - new NVector2(10f, 0f));
        if (!Check(machine >= 0 && fig >= 0 && caster >= 0, $"(M) {id}: a spawn failed")) { await EndMatch(); return; }
        int slotOf = _data.Units[priest].Abilities.IndexOf(storm);
        _sim.Enqueue(Command.UseAbility(0, new EntityHandle(caster, U.Generation[caster]), slotOf, o + new NVector2(0f, 1f)));
        int seenMachine = 0, seenFigure = 0;
        float machineGap = float.NaN, figureGap = float.NaN, machineAbove = float.NaN;
        for (int t = 0; t < 200 && (seenMachine == 0 || seenFigure == 0); t++)
        {
            _sim.Tick();
            _units.Sync(W, 1f);
            _combat.Sync(W, 1f);
            _abilities.Sync(W, 1f, Vector2.Zero, false);
            for (int k = 0; k < _abilities.ShownMarkers; k++)
            {
                StatusMark m = _abilities.MarkerAt(k);
                float y = _abilities.MarkerPosition(k).Y;
                if (m.Unit == machine)
                {
                    float ground = UnitViews.GroundPoint(W, machine, 1f).Y;
                    machineGap = y - ground - _abilities.OverlayLineOf(rigid);
                    machineAbove = y - ground - _units.Models!.MeshTop(rigid) * _data.Units[rigid].Scale;
                    seenMachine++;
                }
                else if (m.Unit == fig)
                {
                    figureGap = y - UnitViews.GroundPoint(W, fig, 1f).Y - _abilities.OverlayLineOf(figure);
                    seenFigure++;
                }
            }
        }
        GD.Print(string.Create(CultureInfo.InvariantCulture,
            $"(M) {id}: under a sandstorm, machine markers {seenMachine} (over its line by {machineGap:F3} m, over its drawn top by {machineAbove:F3} m; line {_abilities.OverlayLineOf(rigid):F3}), figure markers {seenFigure} (over its line by {figureGap:F3} m)"));
        Check(seenMachine > 0 && seenFigure > 0, $"(M) {id}: markers seen on the machine {seenMachine}, the figure {seenFigure}");
        Check(Math.Abs(_abilities.OverlayLineOf(rigid) - _units.OverlayLine(rigid)) < 1e-4f, $"(M) {id}: the marks' line {_abilities.OverlayLineOf(rigid)} is not the units' overlay line {_units.OverlayLine(rigid)}");
        Check(Math.Abs(machineGap - figureGap) < 1e-3f && machineAbove > 0.1f, $"(M) {id}: machine markers {machineGap:F3} over the line (figure {figureGap:F3}), {machineAbove:F3} over its drawn top");
        await EndMatch();
    }

    // ---- (P) pause and speed ----

    private async Task PauseRows(int rigid)
    {
        string id = _data.Units[rigid].Key;
        StartMatch("--players", "2", "--no-fog", "--no-combat");
        NVector2 o = StartLayout.Block(W.NavGrid, 1, west: true, 1f)[0];
        int machine = SpawnUnit(0, rigid, o);
        int fig = SpawnUnit(0, _skinned[0], o + new NVector2(0f, 3f));
        _sim.Enqueue(Command.Move(0, new EntityHandle(machine, U.Generation[machine]), o + new NVector2(20f, 0f)));
        _sim.Enqueue(Command.Move(0, new EntityHandle(fig, U.Generation[fig]), o + new NVector2(20f, 3f)));
        for (int i = 0; i < 6; i++) _sim.Tick();
        int players = 0, localMoves = 0, pausedMoves = 0;
        _units.Sync(W, 0.5f, 0f);
        float s = _data.Units[rigid].Scale, half = UnitViews.DrawnHeight(_data.Units[rigid]) / 2f;
        foreach (float rate in new[] { 0f, 1f, 2f })
        {
            _units.Sync(W, 0.5f, 0f);
            await Frames(1);
            Transform3D last = _units.ViewOf(machine)!.GlobalTransform, lastLocal = _units.ModelOf(machine)!.Transform;
            for (int f = 0; f < 10; f++)
            {
                if (rate > 0f && f % 3 == 0) _sim.Tick();
                _units.Sync(W, rate == 0f ? 0.5f : (f % 3) / 3f, rate / 60f);
                _units.AdvanceAnimations(rate / 60.0, null);
                await Frames(1);
                Node3D m = _units.ModelOf(machine)!;
                if (_units.AnimatorOf(machine) != null || m.FindChildren("*", "AnimationPlayer", true, false).Count != 0) players++;
                // Nothing on a rigid model moves against its slot's node but its lie on the ground (M6-V34: the path east
                // crosses a ramp's lip, where the model tilts), at any rate.
                Vector3 tilt = _units.ShownTilt(machine);
                Basis lie = tilt.X == 0f && tilt.Y == 0f ? Basis.Identity : UnitViews.TiltBasis(tilt.X, tilt.Y);
                if (!m.Transform.IsEqualApprox(new Transform3D(lie.Scaled(new Vector3(s, s, s)), new Vector3(0f, tilt.Z - half, 0f)))) localMoves++;
                // Paused: the slot's node and the model's lie hold still frame to frame (the Match's own sync reads the same alpha).
                Transform3D now = _units.ViewOf(machine)!.GlobalTransform;
                if (rate == 0f && (!now.IsEqualApprox(last) || !m.Transform.IsEqualApprox(lastLocal))) pausedMoves++;
                last = now;
                lastLocal = m.Transform;
            }
        }
        GD.Print($"(P) {id}: rates 0 / 1 / 2, 10 frames each: {players} frames with a player on the machine, {localMoves} with its model moved against its node, {pausedMoves} paused frames where its node moved");
        Check(players == 0 && localMoves == 0 && pausedMoves == 0, $"(P) {id}: players {players}, model moves {localMoves}, paused moves {pausedMoves}");
        await EndMatch();
    }

    // ---- (L) save and load mid-match ----

    private void SaveLoadRows(int rigid)
    {
        string id = _data.Units[rigid].Key;
        var a = new Simulation(new SimConfig(11, 2, 32, 4096) { Data = _data });
        NVector2 o = StartLayout.Block(a.World.NavGrid, 1, west: true, 1f)[0];
        a.Enqueue(Command.SpawnUnit(0, rigid, o));
        a.Enqueue(Command.SpawnUnit(1, rigid, o + new NVector2(4f, 4f)));
        a.Tick();
        a.Tick();
        int slot = -1;
        for (int i = 0; i < a.World.Units.Capacity; i++) if (a.World.Units.Alive[i] && a.World.Units.Owner[i] == 0) slot = i;
        a.Enqueue(Command.Move(0, new EntityHandle(slot, a.World.Units.Generation[slot]), o + new NVector2(25f, -18f)));
        for (int i = 0; i < 40; i++) a.Tick();
        var stream = new MemoryStream();
        if (!Check(a.TrySave(stream, out SaveError err), $"(L) {id}: save failed {err}")) return;
        stream.Position = 0;
        if (!Check(Simulation.TryLoad(_data, stream, out Simulation? b, out SaveError lerr) && b != null, $"(L) {id}: load failed {lerr}")) return;
        var va = new UnitViews();
        var vb = new UnitViews();
        AddChild(va);
        AddChild(vb);
        uint[] rgb = { 0xC03030, 0x3060D0 };
        va.Bind(_data, a.World.Units.Capacity, rgb);
        vb.Bind(_data, b!.World.Units.Capacity, rgb);
        va.Sync(a.World, 1f);
        int problems = 0;
        for (int t = 0; t < 60; t++)
        {
            a.Tick();
            b.Tick();
            foreach (float alpha in new[] { 0f, 0.5f })
            {
                va.Sync(a.World, alpha);
                vb.Sync(b.World, alpha);
                for (int i = 0; i < a.World.Units.Capacity; i++)
                {
                    if (!a.World.Units.Alive[i]) continue;
                    Node3D? ma = va.ModelOf(i), mb = vb.ModelOf(i);
                    bool same = ma != null && mb != null && vb.AnimatorOf(i) == null && va.AnimatorOf(i) == null
                                && va.ViewOf(i)!.GlobalTransform.IsEqualApprox(vb.ViewOf(i)!.GlobalTransform)
                                && ma.GlobalTransform.IsEqualApprox(mb.GlobalTransform);
                    if (!same && problems++ < 3)
                        Check(false, $"(L) {id} tick {a.World.TickNumber} alpha {alpha}: slot {i} drawn differently after the load (models {ma != null} / {mb != null}, players {va.AnimatorOf(i) != null} / {vb.AnimatorOf(i) != null}, at {va.ViewOf(i)!.GlobalPosition} / {vb.ViewOf(i)!.GlobalPosition})");
                }
            }
        }
        GD.Print($"(L) {id}: saved at tick 42 while moving, loaded; 60 ticks on, both machines drawn the same as the uninterrupted run: {problems} problems; hashes equal {a.StateHash() == b.StateHash()}");
        Check(problems == 0, $"(L) {id}: {problems} drawn differences after the load");
        va.Free();
        vb.Free();
    }

    // ---- (G) the level model on a ramp and a plateau edge ----

    private async Task GroundRows(int rigid)
    {
        string id = _data.Units[rigid].Key;
        StartMatch("--players", "2", "--no-fog", "--no-combat");
        NavGrid g = W.NavGrid;
        Heightmap hm = W.Heightmap;
        int ramp = -1, edge = -1;
        NVector2 edgeDir = default;
        for (int y = 4; y < g.Height - 4 && (ramp < 0 || edge < 0); y++)
            for (int x = 4; x < g.Width - 4; x++)
            {
                if (!g.IsPassable(x, y)) continue;
                if (ramp < 0 && hm.IsRamp(x, y) && g.IsPassable(x + 1, y) && g.IsPassable(x - 1, y) && g.IsPassable(x, y + 1) && g.IsPassable(x, y - 1)) ramp = y * g.Width + x;
                if (edge >= 0 || hm.IsRamp(x, y)) continue;
                // A passable plateau cell whose neighbour (or the one past it) toward a side is lower ground, no ramp between.
                foreach ((int dx, int dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                    for (int r = 1; r <= 2 && edge < 0; r++)
                        if (!hm.IsRamp(x + dx * r, y + dy * r) && hm.LevelAt(x + dx * r, y + dy * r) < hm.LevelAt(x, y)
                            && g.IsPassable(x - dx, y - dy) && g.IsPassable(x - 2 * dx, y - 2 * dy))
                        {
                            edge = y * g.Width + x;
                            edgeDir = new NVector2(dx, dy);
                        }
            }
        GD.Print($"(G) {id}: ramp cell {ramp}, plateau edge cell {edge} (lower ground toward {edgeDir})");
        foreach ((string label, int cell, NVector2 face) in new[] { ("ramp", ramp, new NVector2(1f, 0f)), ("edge", edge, edgeDir) })
        {
            if (cell < 0) { GD.Print($"(G) {id}: no {label} cell on this map"); continue; }
            NVector2 p = g.CellCenter(cell % g.Width, cell / g.Width);
            int m = SpawnUnit(0, rigid, p - face * 2f);
            int f = SpawnUnit(0, _skinned[0], p - face * 2f + new NVector2(face.Y, face.X) * 2.5f);
            if (m < 0) continue;
            _sim.Enqueue(Command.Move(0, new EntityHandle(m, U.Generation[m]), p + face * 0.6f));
            for (int i = 0; i < 80 && (U.State[m] == UnitState.Moving || i < 3); i++) _sim.Tick();
            _units.Sync(W, 1f);
            Node3D model = _units.ModelOf(m)!;
            // M6-V34 (BUG-1955 fixed): re-stated from a printed known bug to a check. The points are the footprint's four
            // corners (the mesh's ground plan, where its wheels stand; was the Catapult's four wheel bottoms as literals). A
            // corner whose ground is farther from the centre's than a ramp gives (over the plateau's drop) is the cliff
            // rule's: the machine is level there, so it is counted apart, not measured. M6-VH11 (BUG-1957): re-stated to the
            // contact points, the corners of the contact rectangle (UnitModels.Contacts: the wheels' bottoms read from the
            // mesh), which the plane is now fitted to.
            float worstUnder = 0f, worstOver = 0f;
            int overDrop = 0;
            Aabb box = _units.Models!.MeshBounds(rigid);
            Vector4 rect = _units.Models.Contacts(rigid);
            float centre = UnitViews.GroundPoint(W, m, 1f).Y;
            foreach (float cx in new[] { rect.X, rect.Y })
                foreach (float cz in new[] { rect.Z, rect.W })
                {
                    Vector3 w = model.GlobalTransform * new Vector3(cx, box.Position.Y, cz);
                    float ground = TerrainHeight.At(hm, w.X, w.Z);
                    Vector3 off = w - _units.ViewOf(m)!.GlobalPosition;
                    if (Math.Abs(ground - centre) > MathF.Sqrt(off.X * off.X + off.Z * off.Z) * MapConstants.MaxRampSlope) { overDrop++; continue; }
                    float d = w.Y - ground;
                    worstOver = Math.Max(worstOver, d);
                    worstUnder = Math.Min(worstUnder, d);
                }
            NVector2 at = U.Position[m];
            Vector3 tilt = _units.ShownTilt(m);
            GD.Print(string.Create(CultureInfo.InvariantCulture,
                $"(G) {id} on a {label} at ({at.X:F1}, {at.Y:F1}) facing {Mathf.RadToDeg(U.Facing[m]):F0} deg: its contact points are at most {worstOver:F2} m over the ground and {-worstUnder:F2} m under it ({overDrop} over a drop, not measured); tilt slopes {tilt.X:F3} / {tilt.Y:F3}"));
            Check(worstOver <= 0.05f && -worstUnder <= 0.05f, $"(G) {id} on a {label}: contact points {worstOver:F3} m over / {-worstUnder:F3} m under the ground, want within 0.05");
            if (label == "edge") Check(worstOver < 0.005f && -worstUnder < 0.005f, $"(G) {id} at the plateau edge: corners {worstOver:F3} / {-worstUnder:F3}, want the level 0.00 of the base");
            if (label == "ramp") Check(tilt != Vector3.Zero, $"(G) {id} on the ramp: drawn level");
            if (_shots != null)
            {
                _camera.SetZoom(CameraLimits.MinZoom);
                _camera.SetFocus(at.X, at.Y + 1f);
                _match.GetNode<SimRunner>("SimRunner").ProcessMode = ProcessModeEnum.Inherit;
                await Shot($"m6v33-qa-{id}-{label}-20m");
                _match.GetNode<SimRunner>("SimRunner").ProcessMode = ProcessModeEnum.Disabled;
            }
            if (f >= 0) U.Free(new EntityHandle(f, U.Generation[f]));
            U.Free(new EntityHandle(m, U.Generation[m]));
            _sim.Tick();
        }
        await EndMatch();
    }

    // ---- helpers ----

    private void StartMatch(params string[] extra)
    {
        _match = GD.Load<PackedScene>("res://scenes/Match.tscn").Instantiate<Match>();
        AddChild(_match);
        var args = new List<string> { "--seed", "1", "--units", "0", "--no-bases", "--mute" };
        args.AddRange(extra);
        _match.Start(_data, LaunchOptions.Parse(args.ToArray()));
        var runner = _match.GetNode<SimRunner>("SimRunner");
        runner.ProcessMode = ProcessModeEnum.Disabled;
        _sim = runner.Simulation!;
        _units = _match.GetNode<UnitViews>("World3D/UnitViews");
        _combat = _match.GetNode<CombatViews>("World3D/CombatViews");
        _abilities = _match.GetNode<AbilityViews>("World3D/AbilityViews");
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
