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
/// M6-V35 criterion 2: the machines at rest, measured the same way on the base and on the head (only the APIs both have).
/// </summary>
/// <remarks>
/// Not in the scene loop (its name does not end in Test). Headless it prints, per <c>rigidModels</c> type, the drawn triangles
/// (every mesh under the model), the bounds of every drawn vertex in the model's frame, <c>UnitModels.Contacts</c>,
/// <c>Overhang</c> and <c>MeshTop</c>. Windowed with <c>-- --shots &lt;dir&gt;</c> it also saves <c>rest-empty-20m.png</c> (the spot
/// with no machine), <c>rest-&lt;id&gt;-20m.png</c> (one idle machine on flat ground facing south, the camera at zoom 20) and
/// <c>-40m</c>, and <c>rest-corpse-*</c> (a soldier's corpse disc on the spot). <c>-- --compare &lt;dirA&gt; &lt;dirB&gt;</c> compares two such folders: the machine's pixels are those of a machine
/// shot that differ from the empty shot (in either folder) within the middle 400 x 400 px, and it prints the share of them that differ between A and B
/// (any channel by more than 0, and by more than 8 of 255).
/// </remarks>
public partial class MachineRestShot : Node
{
    private GameData _data = null!;
    private Match _match = null!;
    private Simulation _sim = null!;
    private UnitViews _units = null!;
    private World W => _sim.World;

    public override async void _Ready()
    {
        string[] args = OS.GetCmdlineUserArgs();
        int cmp = Array.IndexOf(args, "--compare");
        if (cmp >= 0 && cmp + 2 < args.Length)
        {
            Compare(args[cmp + 1], args[cmp + 2]);
            GetTree().Quit(0);
            return;
        }
        string? shots = null;
        int at = Array.IndexOf(args, "--shots");
        if (at >= 0 && at + 1 < args.Length && DisplayServer.GetName() != "headless") { shots = args[at + 1]; Directory.CreateDirectory(shots); }
        UnitViews.UseModels = true;
        GetTree().Root.Size = new Vector2I(1600, 900);
        try { await Run(shots); }
        catch (Exception ex) { GD.Print($"MACHINE REST SHOT FAIL: {ex}"); }
        SceneExit.Quit(this, 0);
    }

    private async Task Run(string? shots)
    {
        await Frames(1);
        _data = DataLoader.LoadAll(ProjectSettings.GlobalizePath("res://data")).Data!;
        JsonNode manifest = JsonNode.Parse(File.ReadAllText(Path.Combine(ProjectSettings.GlobalizePath("res://"), "..", "tools", "asset-manifest.json")))!;
        var rigid = new List<(int Type, string Id)>();
        foreach (JsonNode? e in manifest["rigidModels"]!.AsArray()) rigid.Add((_data.FindUnit((string)e!["id"]!), (string)e["id"]!));
        _match = GD.Load<PackedScene>("res://scenes/Match.tscn").Instantiate<Match>();
        AddChild(_match);
        _match.Start(_data, LaunchOptions.Parse(new[] { "--seed", "1", "--units", "0", "--no-bases", "--mute", "--players", "2", "--no-fog", "--no-combat" }));
        var runner = _match.GetNode<SimRunner>("SimRunner");
        runner.ProcessMode = ProcessModeEnum.Disabled;
        _sim = runner.Simulation!;
        _units = _match.GetNode<UnitViews>("World3D/UnitViews");
        RtsCamera camera = _match.GetNode<RtsCamera>("RtsCamera");
        camera.EdgePanEnabled = false;
        _sim.Tick();
        NVector2 spot = FlatSpot();
        foreach ((int type, string id) in rigid)
        {
            int slot = Spawn(type, spot);
            Node3D model = _units.ModelOf(slot)!;
            int tris = 0;
            var lo = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            var hi = -lo;
            foreach (Node n in model.FindChildren("*", "MeshInstance3D", true, false))
            {
                var mi = (MeshInstance3D)n;
                if (!mi.Visible) continue;
                Transform3D toModel = Transform3D.Identity;
                for (Node? x = mi; x != null && x != model; x = x.GetParent())
                    if (x is Node3D n3) toModel = n3.Transform * toModel;
                for (int s = 0; s < mi.Mesh.GetSurfaceCount(); s++)
                {
                    Godot.Collections.Array arrays = mi.Mesh.SurfaceGetArrays(s);
                    int[] index = arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
                    Vector3[] verts = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                    tris += (index.Length > 0 ? index.Length : verts.Length) / 3;
                    foreach (Vector3 v in verts) { Vector3 p = toModel * v; lo = lo.Min(p); hi = hi.Max(p); }
                }
            }
            UnitModels m = _units.Models!;
            GD.Print(string.Create(CultureInfo.InvariantCulture, $"REST {id}: triangles {tris}; drawn bounds ({lo.X:F4}, {lo.Y:F4}, {lo.Z:F4}) - ({hi.X:F4}, {hi.Y:F4}, {hi.Z:F4}); contacts {Fmt(m.Contacts(type))}; mesh top {m.MeshTop(type):F4}"));
            GD.Print($"REST {id}: overhang {m.Overhang(type).Length}: {string.Join(" ", Array.ConvertAll(m.Overhang(type), v => string.Create(CultureInfo.InvariantCulture, $"({v.X:R}, {v.Y:R}, {v.Z:R})")))}");
            if (shots != null)
            {
                foreach (float zoom in new[] { 20f, 40f })
                {
                    camera.SetZoom(zoom);
                    camera.SetFocus(spot.X, spot.Y);
                    Image img = await Shot();
                    string path = Path.Combine(shots, $"rest-{id}-{zoom:0}m.png");
                    GD.Print($"screenshot {path} ({img.SavePng(path)})");
                }
            }
            _sim.World.Units.Free(new EntityHandle(slot, _sim.World.Units.Generation[slot]));
            _sim.Tick();
            _units.Sync(W, 1f);
        }
        // A soldier's corpse disc on the same spot (criterion 7: unchanged), given to the combat views as the sim raises a death.
        int soldier = -1;
        for (int t = 0; t < _data.Units.Length && soldier < 0; t++)
            if (_data.Units[t].Faction == 0 && _data.Units[t].Attack.Value > 0 && !rigid.Exists(r => r.Type == t)) soldier = t;
        int s1 = Spawn(soldier, spot);
        var h1 = new EntityHandle(s1, _sim.World.Units.Generation[s1]);
        _sim.World.Units.Free(h1);
        var combat = _match.GetNode<CombatViews>("World3D/CombatViews");
        combat.AddDeaths(W, new[] { new Rts.Sim.Combat.DeathEvent(h1, false, soldier, 0, 1, spot) }, W.TickNumber);
        _units.Sync(W, 1f);
        GD.Print($"REST corpse of {_data.Units[soldier].Key}: shown {combat.MarkerShown(0)}, transform {combat.MarkerTransform(0)}");
        if (shots != null)
            foreach (float zoom in new[] { 20f, 40f })
            {
                camera.SetZoom(zoom);
                camera.SetFocus(spot.X, spot.Y);
                Image img = await Shot();
                string path = Path.Combine(shots, $"rest-corpse-{zoom:0}m.png");
                GD.Print($"screenshot {path} ({img.SavePng(path)})");
            }
        // The corpse goes (its time), then the empty spot.
        for (int t = 0; t < DeathMarkers.UnitLifetimeTicks + 2; t++) _sim.Tick();
        combat.Sync(W, 1f);
        if (shots != null)
        {
            foreach (float zoom in new[] { 20f, 40f })
            {
                camera.SetZoom(zoom);
                camera.SetFocus(spot.X, spot.Y);
                Image img = await Shot();
                string path = Path.Combine(shots, $"rest-empty-{zoom:0}m.png");
                GD.Print($"screenshot {path} ({img.SavePng(path)})");
            }
        }
        GD.Print("MACHINE REST SHOT DONE");
    }

    private static string Fmt(Vector4 v) => string.Create(CultureInfo.InvariantCulture, $"({v.X:R}, {v.Y:R}, {v.Z:R}, {v.W:R})");

    // The first passable cell, scanning from the map's middle, with no ramp within 12 cells: the machine stands level.
    private NVector2 FlatSpot()
    {
        NavGrid g = W.NavGrid;
        for (int r = 0; r < g.Width / 2; r++)
            for (int y = g.Height / 2 - r; y <= g.Height / 2 + r; y++)
                for (int x = g.Width / 2 - r; x <= g.Width / 2 + r; x++)
                {
                    if (x < 0 || y < 0 || x >= g.Width || y >= g.Height) continue;
                    bool ok = UnitViews.RampDistance(W.Heightmap, x, y) > 12;
                    for (int dy = -3; dy <= 3 && ok; dy++)
                        for (int dx = -3; dx <= 3 && ok; dx++)
                            ok = g.IsPassable(Math.Clamp(x + dx, 0, g.Width - 1), Math.Clamp(y + dy, 0, g.Height - 1));
                    if (ok) return g.CellCenter(x, y);
                }
        return g.CellCenter(g.Width / 2, g.Height / 2);
    }

    private int Spawn(int type, NVector2 at)
    {
        UnitStore u = W.Units;
        var alive = new bool[u.Capacity];
        for (int i = 0; i < u.Capacity; i++) alive[i] = u.Alive[i];
        _sim.Enqueue(Command.SpawnUnit(0, type, at));
        _sim.Tick();
        _sim.Tick();
        int slot = -1;
        for (int i = 0; i < u.Capacity; i++) if (u.Alive[i] && !alive[i]) slot = i;
        // Facing south (toward the camera's side, sim +y), still.
        u.Position[slot] = u.PrevPosition[slot] = at;
        u.Facing[slot] = u.PrevFacing[slot] = MathF.PI / 2f;
        _units.Sync(W, 1f);
        return slot;
    }

    private static void Compare(string a, string b)
    {
        foreach (string file in Directory.GetFiles(a, "rest-*-20m.png"))
        {
            string name = Path.GetFileName(file);
            if (name.StartsWith("rest-empty", StringComparison.Ordinal)) continue;
            foreach (string zoom in new[] { "20m", "40m" })
            {
                string n = name.Replace("-20m", "-" + zoom);
                if (!File.Exists(Path.Combine(b, n))) continue;
                Image ia = Image.LoadFromFile(Path.Combine(a, n)), ib = Image.LoadFromFile(Path.Combine(b, n));
                Image ea = Image.LoadFromFile(Path.Combine(a, $"rest-empty-{zoom}.png")), eb = Image.LoadFromFile(Path.Combine(b, $"rest-empty-{zoom}.png"));
                int machine = 0, diff0 = 0, diff8 = 0;
                // The middle 400 x 400 px, where the machine stands (the HUD's tick and fps text change between any two shots).
                int cx = ia.GetWidth() / 2, cy = ia.GetHeight() / 2;
                for (int y = cy - 200; y < cy + 200; y++)
                    for (int x = cx - 200; x < cx + 200; x++)
                    {
                        Color ca = ia.GetPixel(x, y), cb = ib.GetPixel(x, y);
                        if (Max(ca, ea.GetPixel(x, y)) == 0 && Max(cb, eb.GetPixel(x, y)) == 0) continue;
                        machine++;
                        int d = Max(ca, cb);
                        if (d > 0) diff0++;
                        if (d > 8) diff8++;
                    }
                GD.Print(string.Create(CultureInfo.InvariantCulture, $"COMPARE {n}: {machine} machine pixels; differ {diff0} ({100.0 * diff0 / Math.Max(1, machine):F3} %), by more than 8 / 255 {diff8} ({100.0 * diff8 / Math.Max(1, machine):F3} %)"));
            }
        }
    }

    private static int Max(Color p, Color q) => Math.Max(Math.Max(Math.Abs(p.R8 - q.R8), Math.Abs(p.G8 - q.G8)), Math.Abs(p.B8 - q.B8));

    private async Task<Image> Shot()
    {
        await Frames(8);
        for (int i = 0; i < 3; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        return GetViewport().GetTexture().GetImage();
    }

    private async Task Frames(int n)
    {
        for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }
}
