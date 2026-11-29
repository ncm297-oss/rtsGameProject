using System;
using System.Collections.Generic;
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
/// M6-V35: what the machine scenes share (<c>MachineArmTest</c>, <c>MachineShotTest</c>, <c>MachineWreckTest</c>,
/// <c>MachineMotionShots</c>): a real match on the seed-1 map with the views driven by hand (each frame's tick and place
/// between ticks chosen by the scene), the machine types read from the manifest's <c>rigidModels</c> (the one whose model has a
/// swing is the Catapult; no unit id literal), spawning, placing, ramps and checks.
/// </summary>
public partial class MachineSceneBase : Node
{
    protected readonly List<string> Failures = new();
    protected GameData Data = null!;
    protected Match MatchNode = null!;
    protected SimRunner Runner = null!;
    protected Simulation Sim = null!;
    protected UnitViews Units = null!;
    protected CombatViews Combat = null!;
    protected ProjectileViews Shots = null!;
    protected RtsCamera Camera = null!;
    /// <summary>The rigid model types (the manifest's rigidModels), the one with a swing (the Catapult) and one without (the Ram).</summary>
    protected int[] Rigid = Array.Empty<int>();
    protected int Swinger = -1, Still = -1;

    protected World W => Sim.World;
    protected UnitStore U => Sim.World.Units;

    protected void LoadData()
    {
        DataLoadResult loaded = DataLoader.LoadAll(ProjectSettings.GlobalizePath("res://data"));
        if (!loaded.Ok) throw new InvalidOperationException("data failed to load");
        Data = loaded.Data!;
        JsonNode manifest = JsonNode.Parse(File.ReadAllText(Path.Combine(ProjectSettings.GlobalizePath("res://"), "..", "tools", "asset-manifest.json")))!;
        var list = new List<int>();
        foreach (JsonNode? e in manifest["rigidModels"]?.AsArray() ?? new JsonArray())
        {
            int t = Data.FindUnit((string)e!["id"]!);
            if (Check(t >= 0, $"rigidModels entry {e["id"]} is not a unit type")) list.Add(t);
        }
        Rigid = list.ToArray();
        var probe = new UnitModels(Data, new uint[] { 0xC03030 });
        foreach (int t in Rigid)
        {
            if (probe.PartsOf(t)?.Swing != null) { if (Swinger < 0) Swinger = t; }
            else if (Still < 0) Still = t;
        }
    }

    /// <summary>
    /// Starts a match (seed 1, two players, no bases); its runner stopped. Without <paramref name="drive"/> the views' runners are
    /// off (the scene draws each frame itself, <see cref="Draw"/>); with it they stay on the runner, whose frames the scene steps.
    /// <paramref name="record"/>: the runner records a replay from tick 0.
    /// </summary>
    protected void StartMatch(bool fog, bool combat = true, string[]? extra = null, bool record = false, bool drive = false)
    {
        var args = new List<string> { "--seed", "1", "--units", "0", "--no-bases", "--mute", "--players", "2" };
        if (!fog) args.Add("--no-fog");
        if (!combat) args.Add("--no-combat");
        if (extra != null) args.AddRange(extra);
        MatchNode = GD.Load<PackedScene>("res://scenes/Match.tscn").Instantiate<Match>();
        AddChild(MatchNode);
        if (record) MatchNode.GetNode<SimRunner>("SimRunner").RecordCheckpointInterval = Rts.Sim.Replays.ReplayRecorder.DefaultCheckpointInterval;
        MatchNode.Start(Data, LaunchOptions.Parse(args.ToArray()));
        Runner = MatchNode.GetNode<SimRunner>("SimRunner");
        Runner.ProcessMode = ProcessModeEnum.Disabled;
        Sim = Runner.Simulation!;
        Units = MatchNode.GetNode<UnitViews>("World3D/UnitViews");
        Combat = MatchNode.GetNode<CombatViews>("World3D/CombatViews");
        Shots = MatchNode.GetNode<ProjectileViews>("World3D/ProjectileViews");
        Camera = MatchNode.GetNode<RtsCamera>("RtsCamera");
        Camera.EdgePanEnabled = false;
        if (!drive)
        {
            Units.Runner = null;
            Combat.Runner = null;
            Shots.Runner = null;
        }
        Sim.Tick();
    }

    protected async Task EndMatch()
    {
        RemoveChild(MatchNode);
        MatchNode.QueueFree();
        await Frames(1);
    }

    /// <summary>One drawn frame of the three views at place <paramref name="alpha"/> between ticks, <paramref name="delta"/> seconds after the last.</summary>
    protected void Draw(float alpha, float delta)
    {
        Units.Sync(W, alpha, delta);
        Combat.Sync(W, alpha);
        Shots.Sync(W, alpha);
    }

    /// <summary>A tick, with what a runner's tick hook would do (the views' per-tick reads).</summary>
    protected void Tick()
    {
        Sim.Tick();
        Units.NoteGivenUpSwings(W);
        Combat.CollectDeaths(W);
        Shots.CollectTick(W);
    }

    protected int Spawn(int player, int type, NVector2 at)
    {
        var alive = new bool[U.Capacity];
        for (int i = 0; i < U.Capacity; i++) alive[i] = U.Alive[i];
        Sim.Enqueue(Command.SpawnUnit(player, type, at));
        Tick();
        Tick();
        for (int i = 0; i < U.Capacity; i++) if (U.Alive[i] && !alive[i]) return i;
        return -1;
    }

    protected void Place(int slot, NVector2 at, float facing)
    {
        U.Position[slot] = U.PrevPosition[slot] = at;
        U.Facing[slot] = U.PrevFacing[slot] = facing;
    }

    protected EntityHandle Handle(int slot) => new(slot, U.Generation[slot]);

    protected void Free(int slot)
    {
        if (!U.Alive[slot]) return;
        U.Free(Handle(slot));
        Units.Sync(W, 1f);
    }

    /// <summary>A passable cell's centre with open passable ground on one level round it (<paramref name="reach"/> cells each way) and no ramp within 12 cells, the first from the map's middle outward; skips the <paramref name="skip"/> first.</summary>
    protected NVector2 FlatSpot(int skip = 0, int reach = 3)
    {
        NavGrid g = W.NavGrid;
        var seen = new HashSet<int>();
        for (int r = 0; r < g.Width / 2; r++)
            for (int y = g.Height / 2 - r; y <= g.Height / 2 + r; y++)
                for (int x = g.Width / 2 - r; x <= g.Width / 2 + r; x++)
                {
                    if (x < reach || y < reach || x >= g.Width - reach || y >= g.Height - reach || !seen.Add(y * g.Width + x)) continue;
                    bool ok = UnitViews.RampDistance(W.Heightmap, x, y) > 12;
                    for (int dy = -reach; dy <= reach && ok; dy++)
                        for (int dx = -reach; dx <= reach && ok; dx++)
                            ok = g.IsPassable(x + dx, y + dy) && W.Heightmap.LevelAt(x + dx, y + dy) == W.Heightmap.LevelAt(x, y);
                    if (ok && skip-- <= 0) return g.CellCenter(x, y);
                }
        return g.CellCenter(g.Width / 2, g.Height / 2);
    }

    /// <summary>Every ramp of the map: its middle, its up direction (a unit axis), half its length and its width (m).</summary>
    protected List<(NVector2 Mid, NVector2 Up, float Half, float Width)> Ramps()
    {
        Heightmap hm = W.Heightmap;
        var seen = new HashSet<int>();
        var list = new List<(NVector2, NVector2, float, float)>();
        float cs = MapConstants.CellSize;
        Span<float> corners = stackalloc float[4];
        for (int cy = 0; cy < hm.Height; cy++)
            for (int cx = 0; cx < hm.Width; cx++)
            {
                if (!hm.IsRamp(cx, cy) || !seen.Add(cy * hm.Width + cx)) continue;
                int minX = cx, maxX = cx, minY = cy, maxY = cy;
                var todo = new Queue<int>();
                todo.Enqueue(cy * hm.Width + cx);
                while (todo.Count > 0)
                {
                    int c = todo.Dequeue(), x = c % hm.Width, y = c / hm.Width;
                    (minX, maxX, minY, maxY) = (Math.Min(minX, x), Math.Max(maxX, x), Math.Min(minY, y), Math.Max(maxY, y));
                    foreach ((int dx, int dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                    {
                        int nx = x + dx, ny = y + dy;
                        if ((uint)nx < (uint)hm.Width && (uint)ny < (uint)hm.Height && hm.IsRamp(nx, ny) && seen.Add(ny * hm.Width + nx)) todo.Enqueue(ny * hm.Width + nx);
                    }
                }
                var mid = new NVector2((minX + maxX + 1) * cs / 2f, (minY + maxY + 1) * cs / 2f);
                TerrainHeight.CellCorners(hm, (minX + maxX) / 2, (minY + maxY) / 2, corners);
                bool alongX = corners[0] != corners[1], alongY = corners[0] != corners[2];
                if (!alongX && !alongY) continue;
                float half = alongX ? (maxX - minX + 1) * cs / 2f : (maxY - minY + 1) * cs / 2f;
                float width = alongX ? (maxY - minY + 1) * cs : (maxX - minX + 1) * cs;
                NVector2 axis = alongX ? new NVector2(1f, 0f) : new NVector2(0f, 1f);
                NVector2 hi = mid + axis * half * 0.9f, lo = mid - axis * half * 0.9f;
                NVector2 up = TerrainHeight.At(hm, hi.X, hi.Y) > TerrainHeight.At(hm, lo.X, lo.Y) ? axis : -axis;
                list.Add((mid, up, half, width));
            }
        return list;
    }

    /// <summary>The model-frame centre (scale 1, the swing's own frame) of the swing mesh's vertices that read atlas tile <paramref name="tile"/> (the bucket); NaN when none.</summary>
    protected Vector3 TileCentreInSwing(int slot, string tile)
    {
        Node3D? swing = Units.SwingNodeOf(slot);
        UnitModels.Atlas? atlas = Units.Models?.AtlasOf(U.TypeId[slot]);
        if (swing is not MeshInstance3D mi || atlas == null) return new Vector3(float.NaN, float.NaN, float.NaN);
        Godot.Collections.Array arrays = mi.Mesh.SurfaceGetArrays(0);
        Vector3[] v = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        Vector2[] uv = arrays[(int)Mesh.ArrayType.TexUV].AsVector2Array();
        var lo = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
        Vector3 hi = -lo;
        int n = 0;
        for (int k = 0; k < v.Length; k++)
        {
            if (atlas.TileAt(uv[k]) != tile) continue;
            lo = lo.Min(v[k]);
            hi = hi.Max(v[k]);
            n++;
        }
        return n == 0 ? new Vector3(float.NaN, float.NaN, float.NaN) : (lo + hi) / 2f;
    }

    protected async Task Frames(int n)
    {
        for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    protected async Task<Image> Shot()
    {
        await Frames(6);
        for (int i = 0; i < 3; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        return GetViewport().GetTexture().GetImage();
    }

    protected bool Check(bool ok, string message)
    {
        if (!ok) Failures.Add(message);
        return ok;
    }

    /// <summary>Prints the failures and the tag's PASS line, then quits.</summary>
    protected void Finish(string tag)
    {
        foreach (string f in Failures) GD.Print($"{tag} FAIL: {f}");
        if (Failures.Count == 0) GD.Print($"{tag} PASS");
        SceneExit.Quit(this, Failures.Count == 0 ? 0 : 1);
    }
}
